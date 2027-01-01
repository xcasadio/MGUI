using Microsoft.Xna.Framework;
using System.ComponentModel;
using MGUI.Shared.Helpers;
using MGUI.Core.UI.Text;
using System.Collections.ObjectModel;
using System.Diagnostics;
using MonoGame.Extended;
using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;
using MGUI.Shared.Rendering;
using MGUI.Shared.Input.Mouse;
using MGUI.Core.UI.Responsive;
using MGUI.Core.UI.Styling;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Animation;
using MGUI.Core.UI.Animation.Easing;
using MGUI.Core.UI.Animation.Targets;

namespace MGUI.Core.UI;

public class MGTextBlock : MGElement, ITextMeasurer
{
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _AutoWidthFromContent;
    public bool AutoWidthFromContent
    {
        get => _AutoWidthFromContent;
        set
        {
            if (_AutoWidthFromContent != value)
            {
                _AutoWidthFromContent = value;
                InvokeLayoutChanged();
                NotifyPropertyChanged(nameof(AutoWidthFromContent));
            }
        }
    }

    protected internal override bool IgnorePreferredWidthDuringMeasure => AutoWidthFromContent;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _FontFamily;
    /// <summary>To set this value, use <see cref="TrySetFont(string, int)"/></summary>
    public string FontFamily { get => _FontFamily; set => _ = TrySetFont(value, FontSize); }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _FontSize;
    /// <summary>To set this value, use <see cref="TrySetFont(string, int)"/> or <see cref="TrySetFontSize(int)"/></summary>
    public int FontSize { get => _FontSize; set => _ = TrySetFontSize(value); }

    /// <summary>
    /// Cached space-character width from <see cref="RF_Regular"/>.
    /// Consumed by <see cref="MGUI.Core.UI.Text.TextRenderInfo"/> for default caret sizing.
    /// </summary>
    internal float SpaceWidth { get; private set; }

    // ── ITextMeasurementEngine-backed resolved fonts (one per style variant) ─────────────
    /// <summary>Shortcut to the active <see cref="ITextMeasurementEngine"/> from the parent Desktop.</summary>
    private ITextMeasurementEngine TextEngine => GetTextEngine();

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool? _UseResponsiveTextScale;
    public bool? UseResponsiveTextScale
    {
        get => _UseResponsiveTextScale;
        set
        {
            if (_UseResponsiveTextScale != value)
            {
                _UseResponsiveTextScale = value;
                RefreshTextEngine();
                NotifyPropertyChanged(nameof(UseResponsiveTextScale));
            }
        }
    }

    private bool IsResponsiveTextScaleEnabled => UseResponsiveTextScale ?? IsResponsiveLayoutEnabled;
    private float ResponsiveTextScaleFactor => IsResponsiveTextScaleEnabled ? GetDesktop().ResponsiveMetrics.TextScaleFactor : 1.0f;
    private float EffectiveLinePadding => IsResponsiveTextScaleEnabled ? LinePadding * ResponsiveTextScaleFactor : LinePadding;
    internal int EffectiveFontSize => Math.Max(1, UIResponsiveMath.ScaleInt(_FontSize, ResponsiveTextScaleFactor));

    internal ResolvedFont RF_Regular    { get; private set; }
    internal ResolvedFont RF_Bold       { get; private set; }
    internal ResolvedFont RF_Italic     { get; private set; }
    internal ResolvedFont RF_BoldItalic { get; private set; }

    /// <summary>Returns the <see cref="ResolvedFont"/> corresponding to the given style flags.</summary>
    internal ResolvedFont GetResolvedFont(bool IsBold, bool IsItalic)
    {
        if (!IsBold && !IsItalic)
        {
            return RF_Regular;
        }

        if (IsBold && IsItalic)
        {
            return RF_BoldItalic;
        }

        if (IsBold)
        {
            return RF_Bold;
        }

        return RF_Italic;
    }

    public bool TrySetFontSize(int FontSize) => TrySetFont(FontFamily, FontSize);
    public bool TrySetFont(string FontFamily, int FontSize)
    {
        if (this.FontFamily != FontFamily || this.FontSize != FontSize)
        {
            var PreviousFontFamily = this.FontFamily;
            var PreviousFontSize = this.FontSize;

            // Validate that the requested font exists before committing the change
            var effectiveFontSize = Math.Max(1, UIResponsiveMath.ScaleInt(FontSize, ResponsiveTextScaleFactor));
            var validationFont = TextEngine.ResolveFont(new FontSpec(FontFamily, effectiveFontSize, CustomFontStyles.Normal));
            if (!validationFont.IsAvailable || validationFont.IsFallback)
            {
                return false;
            }

            KeepLinesOfTheCurrentFont();

            _FontFamily = FontFamily;
            _FontSize = FontSize;

            // Resolve text-measurement handles for all 4 style variants
            var engine = TextEngine;
            RF_Regular    = engine.ResolveFont(new FontSpec(_FontFamily, EffectiveFontSize, CustomFontStyles.Normal));
            RF_Bold       = engine.ResolveFont(new FontSpec(_FontFamily, EffectiveFontSize, CustomFontStyles.Bold));
            RF_Italic     = engine.ResolveFont(new FontSpec(_FontFamily, EffectiveFontSize, CustomFontStyles.Italic));
            RF_BoldItalic = engine.ResolveFont(new FontSpec(_FontFamily, EffectiveFontSize, CustomFontStyles.Bold | CustomFontStyles.Italic));

            SpaceWidth = RF_Regular.SpaceWidth;

            InvokeLayoutChanged();

            if (PreviousFontFamily != this.FontFamily)
            {
                NotifyPropertyChanged(nameof(FontFamily));
            }

            if (PreviousFontSize != this.FontSize)
            {
                NotifyPropertyChanged(nameof(FontSize));
            }

            return true;
        }
        else
        {
            return true;
        }
    }

    /// <summary>Requests a layout pass only when <see cref="OnThemeChanged"/> is about to change the font: this text block still uses the previous
    /// theme's default font family (or size) and the incoming theme's default differs (backlog task 7). Evaluated before <see cref="OnThemeChanged"/>,
    /// so <see cref="FontFamily"/> and <see cref="FontSize"/> are still the values from before the refresh; a theme change that keeps the default font stays Draw.</summary>
    protected internal override UIInvalidationKind GetThemeInvalidation(MGTheme PreviousTheme, MGTheme CurrentTheme)
    {
        var PreviousDefaultFontFamily = PreviousTheme?.FontSettings.DefaultFontFamily ?? GetDesktop().DefaultFontFamily;
        var CurrentDefaultFontFamily = CurrentTheme?.FontSettings.DefaultFontFamily ?? GetDesktop().DefaultFontFamily;
        var PreviousDefaultFontSize = PreviousTheme?.FontSettings.DefaultFontSize ?? FontSize;
        var CurrentDefaultFontSize = CurrentTheme?.FontSettings.DefaultFontSize ?? FontSize;

        var Invalidation = UIInvalidationKind.Draw;
        if (string.Equals(FontFamily, PreviousDefaultFontFamily, StringComparison.Ordinal))
        {
            Invalidation |= UIThemeValueInvalidation.ForChange("FontSettings.DefaultFontFamily", PreviousDefaultFontFamily, CurrentDefaultFontFamily, StringComparer.Ordinal);
        }

        if (FontSize == PreviousDefaultFontSize)
        {
            Invalidation |= UIThemeValueInvalidation.ForChange("FontSettings.DefaultFontSize", PreviousDefaultFontSize, CurrentDefaultFontSize);
        }

        return Invalidation;
    }

    protected internal override void OnThemeChanged(MGTheme PreviousTheme, MGTheme CurrentTheme)
    {
        var PreviousDefaultFontFamily = PreviousTheme?.FontSettings.DefaultFontFamily ?? GetDesktop().DefaultFontFamily;
        var CurrentDefaultFontFamily = CurrentTheme?.FontSettings.DefaultFontFamily ?? GetDesktop().DefaultFontFamily;
        var PreviousDefaultFontSize = PreviousTheme?.FontSettings.DefaultFontSize ?? FontSize;
        var CurrentDefaultFontSize = CurrentTheme?.FontSettings.DefaultFontSize ?? FontSize;

        var UsesThemeFontFamily = string.Equals(FontFamily, PreviousDefaultFontFamily, StringComparison.Ordinal);
        var UsesThemeFontSize = FontSize == PreviousDefaultFontSize;
        if (UsesThemeFontFamily || UsesThemeFontSize)
        {
            _ = TrySetFont(UsesThemeFontFamily ? CurrentDefaultFontFamily : FontFamily, UsesThemeFontSize ? CurrentDefaultFontSize : FontSize);
        }

        NotifyPropertyChanged(nameof(ActualForeground));
    }

    /// <summary>
    /// Re-resolves all four font-style handles from the currently active <see cref="ITextMeasurementEngine"/>
    /// and invalidates both the layout and the self-measurement cache.<para/>
    /// Called by <see cref="MGDesktop.RecalculateTextLayouts"/> after a runtime engine switch so
    /// that new engine metrics (e.g. different scale factors) are reflected immediately.
    /// </summary>
    internal void RefreshTextEngine()
    {
        KeepLinesOfTheCurrentFont();

        var engine = TextEngine;
        RF_Regular    = engine.ResolveFont(new FontSpec(_FontFamily, EffectiveFontSize, CustomFontStyles.Normal));
        RF_Bold       = engine.ResolveFont(new FontSpec(_FontFamily, EffectiveFontSize, CustomFontStyles.Bold));
        RF_Italic     = engine.ResolveFont(new FontSpec(_FontFamily, EffectiveFontSize, CustomFontStyles.Italic));
        RF_BoldItalic = engine.ResolveFont(new FontSpec(_FontFamily, EffectiveFontSize, CustomFontStyles.Bold | CustomFontStyles.Italic));
        SpaceWidth    = RF_Regular.SpaceWidth;
        InvokeLayoutChanged(); // clears RecentSelfMeasurements + fires LayoutChanged
    }

    #region Font Style
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsBold;
    public bool IsBold
    {
        get => _IsBold;
        set
        {
            if (_IsBold != value)
            {
                _IsBold = value;
                if (!IsTextNullOrEmpty)
                {
                    UpdateRuns();
                    InvokeLayoutChanged();
                }
                NotifyPropertyChanged(nameof(IsBold));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsItalic;
    public bool IsItalic
    {
        get => _IsItalic;
        set
        {
            if (_IsItalic != value)
            {
                _IsItalic = value;
                if (!IsTextNullOrEmpty)
                {
                    UpdateRuns();
                    InvokeLayoutChanged();
                }
                NotifyPropertyChanged(nameof(IsItalic));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsUnderlined;
    public bool IsUnderlined
    {
        get => _IsUnderlined;
        set
        {
            if (_IsUnderlined != value)
            {
                _IsUnderlined = value;
                if (!IsTextNullOrEmpty)
                {
                    UpdateRuns();
                    UpdateLines();
                }
                NotifyPropertyChanged(nameof(IsUnderlined));
            }
        }
    }

    private MGTextRunUnderlineConfig DefaultUnderlineSettings => new MGTextRunUnderlineConfig(IsUnderlined);
    private MGTextRunShadowConfig DefaultShadowSettings => 
        IsShadowed ? new MGTextRunShadowConfig(ShadowColor ?? GetTheme().FontSettings.DefaultFontShadowColor, ShadowOffset?.ToVector2() ?? GetTheme().FontSettings.DefaultFontShadowOffset.ToVector2()) : default;

    private MGTextRunConfig DefaultTextRunSettings => new(IsBold, IsItalic, 1, null, DefaultUnderlineSettings, default, DefaultShadowSettings);
    #endregion Font Style

    #region Shadow
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsShadowed;
    public bool IsShadowed
    {
        get => _IsShadowed;
        set
        {
            if (_IsShadowed != value)
            {
                _IsShadowed = value;
                if (!IsTextNullOrEmpty)
                {
                    UpdateRuns();
                    UpdateLines();
                }
                NotifyPropertyChanged(nameof(IsShadowed));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Point? _ShadowOffset;
    /// <summary>Only relevant if <see cref="IsShadowed"/> is true.<br/>
    /// Determines the offset applied to <see cref="Text"/> when drawing the shadow.<br/>
    /// If null, uses <see cref="ThemeFontSettings.DefaultFontShadowOffset"/> from <see cref="MGTheme.FontSettings"/><para/>
    /// Warning - shadowed text does not affect the layout bounds of this <see cref="MGTextBlock"/>.<br/>
    /// Using a large <see cref="ShadowOffset"/> value may result in parts of the shadow being clipped to <see cref="MGElement.ActualLayoutBounds"/>.</summary>
    public Point? ShadowOffset
    {
        get => _ShadowOffset;
        set
        {
            if (_ShadowOffset != value)
            {
                _ShadowOffset = value;
                if (!IsTextNullOrEmpty)
                {
                    UpdateRuns();
                    UpdateLines();
                }
                NotifyPropertyChanged(nameof(ShadowOffset));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Color? _ShadowColor;
    /// <summary>Only relevant if <see cref="IsShadowed"/> is true.<br/>
    /// If null, uses <see cref="ThemeFontSettings.DefaultFontShadowColor"/> from <see cref="MGTheme.FontSettings"/></summary>
    public Color? ShadowColor
    {
        get => _ShadowColor;
        set
        {
            if (_ShadowColor != value)
            {
                _ShadowColor = value;
                if (!IsTextNullOrEmpty)
                {
                    UpdateRuns();
                    UpdateLines();
                }
                NotifyPropertyChanged(nameof(ShadowColor));
            }
        }
    }
    #endregion Shadow

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private VisualStateSetting<Color?> _Foreground;
    /// <summary>The foreground color to use when rendering the text.<br/>
    /// If the text is formatted with color codes (such as '[color=Red]Hello World[/color]'), the color specified in the <see cref="MGTextRun"/> will take precedence.<para/>
    /// If the value for the current <see cref="MGElement.VisualState"/> is null, will attempt to resolve the value from <see cref="MGElement.DerivedDefaultTextForeground"/>, or <see cref="MGTheme.TextBlockFallbackForeground"/> if no value is specified.<para/>
    /// See also:<br/><see cref="MGElement.DefaultTextForeground"/><br/><see cref="MGElement.DerivedDefaultTextForeground"/><br/><see cref="ActualForeground"/><br/>
    /// <see cref="MGTheme.TextBlockFallbackForeground"/><br/><see cref="MGWindow.Theme"/><br/><see cref="MGDesktop.Theme"/></summary>
    public VisualStateSetting<Color?> Foreground
    {
        get => _Foreground;
        set => SetForeground(value, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw));
    }

    public Color ActualForeground => Foreground.GetValue(VisualState.Primary) ?? DerivedDefaultTextForeground ?? GetTheme().TextBlockFallbackForeground.GetValue(false).GetValue(VisualState.Primary);

    #region Foreground container pilot (ADR-0005/S6)
    /// <summary>True while a tagged <see cref="Foreground"/> sub-slot write (<see cref="SetForegroundSlot"/>) is
    /// physically writing <see cref="_Foreground"/>'s sub-field, so <see cref="HandleForegroundContainerPropertyChanged"/>
    /// (subscribed to every container this element holds) ignores that change instead of re-recording it as a
    /// <c>LocalValue</c> contribution. Mirrors <c>MGElement</c>'s <c>_SuppressBackgroundContainerNotify</c> /
    /// <c>_SuppressDefaultTextForegroundContainerNotify</c> for this third container pilot.</summary>
    private bool _SuppressForegroundContainerNotify;

    /// <summary>Tagged write of <see cref="Foreground"/> (ADR-0005/S6): records <paramref name="source"/>'s
    /// Whole-slot contribution (reference equality, matching the container's lack of value equality) and, if it
    /// becomes the winner, swaps the physical container via <see cref="ApplyForegroundEffective"/>.<para/>
    /// R1: a Whole write first drops every sub-slot contribution recorded at the exact same precedence as
    /// <paramref name="source"/>. See <c>MGElement.SetBackground</c>/<c>SetDefaultTextForeground</c> for the full
    /// rationale -- this mirrors them exactly for this container.</summary>
    internal void SetForeground(VisualStateSetting<Color?> value, UIValueResolutionSource source)
    {
        UnsetForegroundSubSlotsAtPrecedence(source.Precedence);

        ResolvedValues.Set(UIPilotProperty.Foreground, UIValueSlot.Whole, value, source, System.Collections.Generic.ReferenceEqualityComparer.Instance, out var effectiveChanged, out UIResolvedValue<VisualStateSetting<Color?>> effective);
        if (effectiveChanged)
            ApplyForegroundEffective(effective.Value);
    }

    /// <summary>Tagged write of one <see cref="Color"/>? sub-slot (<see cref="UIValueSlot.Normal"/>,
    /// <see cref="UIValueSlot.Selected"/>, <see cref="UIValueSlot.Disabled"/> or <see cref="UIValueSlot.Focused"/>) (R3).
    /// This container has no <see cref="UIValueSlot.FocusedColor"/> sub-slot. See <see cref="MGElement.SetBackgroundSlot"/>
    /// (gated on <c>effectiveChanged || effective.Source.Kind == source.Kind</c>, not <c>effectiveChanged</c> alone).</summary>
    internal void SetForegroundSlot(UIValueSlot slot, Color? value, UIValueResolutionSource source)
    {
        ValidateForegroundSlot(slot);

        ResolvedValues.Set(UIPilotProperty.Foreground, slot, value, source, EqualityComparer<Color?>.Default, out var effectiveChanged, out var effective);
        if ((effectiveChanged || effective.Source.Kind == source.Kind) && IsForegroundSubSlotApplicable(effective.Source.Precedence))
            ApplyForegroundSlotPhysical(slot, effective.Value);
    }

    /// <summary>Tagged write of all four sub-slots (<see cref="VisualStateSetting{TDataType}.SetAll"/>'s pilot
    /// equivalent), one <see cref="SetForegroundSlot"/> call per slot.</summary>
    internal void SetForegroundAll(Color? value, UIValueResolutionSource source)
    {
        SetForegroundSlot(UIValueSlot.Normal, value, source);
        SetForegroundSlot(UIValueSlot.Selected, value, source);
        SetForegroundSlot(UIValueSlot.Disabled, value, source);
        SetForegroundSlot(UIValueSlot.Focused, value, source);
    }

    private static void ValidateForegroundSlot(UIValueSlot slot)
    {
        if (slot != UIValueSlot.Normal && slot != UIValueSlot.Selected && slot != UIValueSlot.Disabled && slot != UIValueSlot.Focused)
            throw new ArgumentOutOfRangeException(nameof(slot), slot, $"{nameof(SetForegroundSlot)} only accepts {UIValueSlot.Normal}, {UIValueSlot.Selected}, {UIValueSlot.Disabled}, or {UIValueSlot.Focused}.");
    }

    /// <summary>R1: removes every Foreground sub-slot contribution (all four sub-slots) whose precedence equals
    /// <paramref name="precedence"/>, immediately before a same-precedence Whole write replaces the container
    /// that held them.</summary>
    private void UnsetForegroundSubSlotsAtPrecedence(UIValuePrecedence precedence)
    {
        if (ResolvedEntryCount == 0)
            return;

        UnsetForegroundSlotAtPrecedence(UIValueSlot.Normal, precedence);
        UnsetForegroundSlotAtPrecedence(UIValueSlot.Selected, precedence);
        UnsetForegroundSlotAtPrecedence(UIValueSlot.Disabled, precedence);
        UnsetForegroundSlotAtPrecedence(UIValueSlot.Focused, precedence);
    }

    private void UnsetForegroundSlotAtPrecedence(UIValueSlot slot, UIValuePrecedence precedence)
    {
        foreach (var kind in ResolvedValues.Contributions(UIPilotProperty.Foreground, slot).ToArray())
        {
            if (ResolvedValues.TryGetContribution<Color?>(UIPilotProperty.Foreground, slot, kind, out var contribution) && contribution.Source.Precedence == precedence)
                ResolvedValues.Unset<Color?>(UIPilotProperty.Foreground, slot, kind, EqualityComparer<Color?>.Default, out _, out _);
        }
    }

    /// <summary>R4: clears the contribution of <paramref name="kind"/> for one Foreground sub-slot.</summary>
    private void ClearForegroundPilotSource(UIValueSlot slot, UIValueSourceKind kind)
    {
        switch (slot)
        {
            case UIValueSlot.Whole:
                if (ResolvedValues.Unset(UIPilotProperty.Foreground, slot, kind, System.Collections.Generic.ReferenceEqualityComparer.Instance, out var wholeChanged, out UIResolvedValue<VisualStateSetting<Color?>> whole) && wholeChanged)
                    ApplyForegroundEffective(whole.Value);
                break;
            case UIValueSlot.Normal:
            case UIValueSlot.Selected:
            case UIValueSlot.Disabled:
            case UIValueSlot.Focused:
                if (ResolvedValues.Unset(UIPilotProperty.Foreground, slot, kind, EqualityComparer<Color?>.Default, out var slotChanged, out var slotValue)
                    && slotChanged && slotValue.IsSet && IsForegroundSubSlotApplicable(slotValue.Source.Precedence))
                {
                    ApplyForegroundSlotPhysical(slot, slotValue.Value);
                }
                break;
        }
    }

    /// <summary>The body of the pre-ADR-0005 <see cref="Foreground"/> setter (reference-equality guard,
    /// assignment, two notifications), plus (R2) subscription management and sub-slot re-application.</summary>
    private void ApplyForegroundEffective(VisualStateSetting<Color?> value)
    {
        if (_Foreground != value)
        {
            if (_Foreground != null)
                _Foreground.PropertyChanged -= HandleForegroundContainerPropertyChanged;

            _Foreground = value;

            if (_Foreground != null)
                _Foreground.PropertyChanged += HandleForegroundContainerPropertyChanged;

            NotifyPropertyChanged(nameof(Foreground));
            NotifyPropertyChanged(nameof(ActualForeground));

            ReapplyForegroundSubSlots();
        }
    }

    /// <summary>R2's re-application onto the just-swapped container.</summary>
    private void ReapplyForegroundSubSlots()
    {
        if (ResolvedEntryCount == 0 || _Foreground == null)
            return;

        if (!ResolvedValues.TryGetWinner<VisualStateSetting<Color?>>(UIPilotProperty.Foreground, UIValueSlot.Whole, out var whole) || !whole.IsSet)
            return;

        var effectivePrecedence = whole.Source.Precedence;

        _SuppressForegroundContainerNotify = true;
        try
        {
            if (ResolvedValues.TryGetWinner<Color?>(UIPilotProperty.Foreground, UIValueSlot.Normal, out var normal) && normal.IsSet && normal.Source.Precedence >= effectivePrecedence)
                _Foreground.NormalValue = normal.Value;
            if (ResolvedValues.TryGetWinner<Color?>(UIPilotProperty.Foreground, UIValueSlot.Selected, out var selected) && selected.IsSet && selected.Source.Precedence >= effectivePrecedence)
                _Foreground.SelectedValue = selected.Value;
            if (ResolvedValues.TryGetWinner<Color?>(UIPilotProperty.Foreground, UIValueSlot.Disabled, out var disabled) && disabled.IsSet && disabled.Source.Precedence >= effectivePrecedence)
                _Foreground.DisabledValue = disabled.Value;
            if (ResolvedValues.TryGetWinner<Color?>(UIPilotProperty.Foreground, UIValueSlot.Focused, out var focused) && focused.IsSet && focused.Source.Precedence >= effectivePrecedence)
                _Foreground.FocusedValue = focused.Value;
        }
        finally
        {
            _SuppressForegroundContainerNotify = false;
        }
    }

    private void ApplyForegroundSlotPhysical(UIValueSlot slot, Color? value)
    {
        if (_Foreground == null)
            return;

        _SuppressForegroundContainerNotify = true;
        try
        {
            switch (slot)
            {
                case UIValueSlot.Normal: _Foreground.NormalValue = value; break;
                case UIValueSlot.Selected: _Foreground.SelectedValue = value; break;
                case UIValueSlot.Disabled: _Foreground.DisabledValue = value; break;
                case UIValueSlot.Focused: _Foreground.FocusedValue = value; break;
            }
        }
        finally
        {
            _SuppressForegroundContainerNotify = false;
        }
    }

    private bool IsForegroundSubSlotApplicable(UIValuePrecedence precedence)
        => !TryGetForegroundEffectivePrecedence(out var effective) || precedence >= effective;

    private bool TryGetForegroundEffectivePrecedence(out UIValuePrecedence precedence)
    {
        if (ResolvedValues.TryGetWinner<VisualStateSetting<Color?>>(UIPilotProperty.Foreground, UIValueSlot.Whole, out var whole) && whole.IsSet)
        {
            precedence = whole.Source.Precedence;
            return true;
        }

        precedence = default;
        return false;
    }

    /// <summary>R6: reads a Foreground sub-slot for diagnostics, dormancy-aware like
    /// <c>MGElement.TryGetResolvedBackgroundSubSlotValue</c>.</summary>
    private bool TryGetResolvedForegroundSubSlotValue<T>(UIValueSlot slot, out UIResolvedValue<T> value)
    {
        if (ResolvedValues.TryGetWinner<T>(UIPilotProperty.Foreground, slot, out var winner)
            && winner.IsSet && IsForegroundSubSlotApplicable(winner.Source.Precedence))
        {
            value = winner;
            return true;
        }

        if (_Foreground != null && ResolvedValues.TryGetWinner<VisualStateSetting<Color?>>(UIPilotProperty.Foreground, UIValueSlot.Whole, out var whole) && whole.IsSet)
        {
            object physical = slot switch
            {
                UIValueSlot.Normal => _Foreground.NormalValue,
                UIValueSlot.Selected => _Foreground.SelectedValue,
                UIValueSlot.Disabled => _Foreground.DisabledValue,
                UIValueSlot.Focused => _Foreground.FocusedValue,
                _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null),
            };
            value = new UIResolvedValue<T>((T)physical, whole.Source);
            return true;
        }

        value = UIResolvedValue<T>.Unset();
        return false;
    }

    /// <summary>Handles a non-tagged write to the container this element currently holds (e.g. application code
    /// doing <c>textBlock.Foreground.NormalValue = x</c>) (R5).</summary>
    private void HandleForegroundContainerPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (_SuppressForegroundContainerNotify || _Foreground == null)
            return;

        switch (e.PropertyName)
        {
            case nameof(VisualStateSetting<Color?>.NormalValue):
                ResolvedValues.Set(UIPilotProperty.Foreground, UIValueSlot.Normal, _Foreground.NormalValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), EqualityComparer<Color?>.Default, out _, out _);
                break;
            case nameof(VisualStateSetting<Color?>.SelectedValue):
                ResolvedValues.Set(UIPilotProperty.Foreground, UIValueSlot.Selected, _Foreground.SelectedValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), EqualityComparer<Color?>.Default, out _, out _);
                break;
            case nameof(VisualStateSetting<Color?>.DisabledValue):
                ResolvedValues.Set(UIPilotProperty.Foreground, UIValueSlot.Disabled, _Foreground.DisabledValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), EqualityComparer<Color?>.Default, out _, out _);
                break;
            case nameof(VisualStateSetting<Color?>.FocusedValue):
                ResolvedValues.Set(UIPilotProperty.Foreground, UIValueSlot.Focused, _Foreground.FocusedValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), EqualityComparer<Color?>.Default, out _, out _);
                break;
            default:
                break;
        }
    }

    /// <summary>Extends <see cref="MGElement.ClearPilotSource"/> with the Foreground container (this type's own
    /// pilot); every other property falls back to the base implementation.</summary>
    internal override void ClearPilotSource(UIPilotProperty property, UIValueSlot slot, UIValueSourceKind kind)
    {
        if (property == UIPilotProperty.Foreground)
        {
            ClearForegroundPilotSource(slot, kind);
        }
        else
        {
            base.ClearPilotSource(property, slot, kind);
        }
    }

    /// <summary>Diagnostic override (ADR-0005/S6) for <see cref="UIPilotProperty.Foreground"/>: mirrors
    /// <see cref="ActualForeground"/>'s fall-back chain (container winner -> <see cref="MGElement.DerivedDefaultTextForeground"/>
    /// -> theme fallback) instead of the generic store lookup, so the diagnostic and the physical value never
    /// disagree. Every other pilot (and every other <c>T</c> on this key, which never occurs in practice since
    /// <see cref="UIPilotProperty.Foreground"/> is always <see cref="Color"/>?) falls back to the base implementation.</summary>
    internal override bool TryGetResolvedPilotValue<T>(UIPilotProperty property, UIValueSlot slot, out UIResolvedValue<T> value)
    {
        if (property == UIPilotProperty.Foreground && typeof(T) == typeof(Color?))
        {
            if (TryGetResolvedForegroundSubSlotOrWholeValue(slot, out var containerValue) && containerValue.Value.HasValue)
            {
                value = (UIResolvedValue<T>)(object)containerValue;
                return true;
            }

            var derived = DerivedDefaultTextForeground;
            if (derived.HasValue)
            {
                UIResolvedValue<Color?> inherited = new(derived, UIValueResolutionSource.Inherited(UIInvalidationKind.Draw));
                value = (UIResolvedValue<T>)(object)inherited;
                return true;
            }

            var themeFallback = GetTheme().TextBlockFallbackForeground.GetValue(false).GetValue(VisualState.Primary);
            UIResolvedValue<Color?> themeValue = new(themeFallback, UIValueResolutionSource.Theme(UIInvalidationKind.Draw));
            value = (UIResolvedValue<T>)(object)themeValue;
            return true;
        }

        return base.TryGetResolvedPilotValue(property, slot, out value);
    }

    /// <summary>Reads the Foreground container's winner for <paramref name="slot"/>: the Whole slot reads the
    /// container's own winner directly, any other slot goes through <see cref="TryGetResolvedForegroundSubSlotValue{T}"/>'s
    /// dormancy-aware lookup (R6).</summary>
    private bool TryGetResolvedForegroundSubSlotOrWholeValue(UIValueSlot slot, out UIResolvedValue<Color?> value)
    {
        if (slot == UIValueSlot.Whole)
        {
            if (ResolvedValues.TryGetWinner<VisualStateSetting<Color?>>(UIPilotProperty.Foreground, UIValueSlot.Whole, out var whole) && whole.IsSet)
            {
                var physical = whole.Value?.GetValue(VisualState.Primary);
                value = new UIResolvedValue<Color?>(physical, whole.Source);
                return true;
            }

            value = UIResolvedValue<Color?>.Unset();
            return false;
        }

        return TryGetResolvedForegroundSubSlotValue(slot, out value);
    }
    #endregion Foreground container pilot (ADR-0005/S6)

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private double? _TextProgress;
    /// <summary>Determines what percentage of the <see cref="Text"/> is currently being rendered.<br/>
    /// If <see langword="null"/>, all <see cref="Text"/> will be drawn.<para/>
    /// Min value: 0.0 (0%)<br/>Max value: 1.0 (100%)<para/>
    /// Default value: <see langword="null"/><para/>
    /// See also: <see cref="TextCharactersPerSecond"/><para/>
    /// While <see cref="TextCharactersPerSecond"/> drives the reveal, the value is written by an animation engine run on
    /// <c>TextBlock.TextProgress</c> (<see cref="ApplyAnimatedTextProgress"/>). A direct write here (application code, not the run
    /// itself) seeks that reveal instead of cancelling it for good: 0 replays it from the start, a fraction below 1 continues the
    /// reveal from that point (remaining duration retargeted, no backward jump), <see langword="null"/> shows the whole text and
    /// stops the run, 1 holds the text complete and stops the run.</summary>
    public double? TextProgress
    {
        get => _TextProgress;
        set
        {
            if (_TextProgress != value)
            {
                _TextProgress = value;
                NotifyPropertyChanged(nameof(TextProgress));

                if (!_IsApplyingAnimatedTextProgress)
                {
                    SyncTextProgressAnimation();
                }
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private double? _TextCharactersPerSecond;
    /// <summary>Determines how many characters in this <see cref="MGTextBlock"/>'s <see cref="Text"/> should appear per second.<para/>
    /// If not <see langword="null"/>, this will automatically update <see cref="TextProgress"/>.<br/>
    /// This property is typically used to make text appear slowly over time, such as to mimic an NPC speaking. (Note: People typically speak at a rate of about 17 CPS)<para/>
    /// Default value: <see langword="null"/><para/>
    /// See also: <see cref="TextProgress"/><para/>
    /// The reveal runs on the animation engine (<see cref="SyncTextProgressAnimation"/>), following <see cref="MGDesktop.Animations"/>'
    /// clock (pause and <c>TimeScale</c> apply). Setting a null or non-positive speed cancels the run and shows the whole text (as before);
    /// enabling a speed for the first time (from a null speed) starts the reveal at 0; changing an already-active speed keeps the current
    /// progress and just retargets the remaining duration (no jump, no restart). A speed change after the reveal has completed
    /// (<see cref="TextProgress"/> already 1) keeps it at 1: it does not restart the reveal. Replay it with <see cref="TextProgress"/>
    /// set to 0, or with a <see cref="Text"/> change.</summary>
    public double? TextCharactersPerSecond
    {
        get => _TextCharactersPerSecond;
        set
        {
            if (_TextCharactersPerSecond != value)
            {
                var HadValue = _TextCharactersPerSecond.HasValue;
                _TextCharactersPerSecond = value;
                NotifyPropertyChanged(nameof(TextCharactersPerSecond));

                if (!value.HasValue || value.Value <= 0)
                {
                    TextProgress = null;
                }
                else if (!HadValue)
                {
                    TextProgress = 0.0;
                }
                //  else: a speed change while already revealing keeps the current progress; SyncTextProgressAnimation retargets the
                //  remaining duration from where it is (no jump).

                SyncTextProgressAnimation();
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _MaxVisibleCharacters;
    /// <summary>The largest number of characters drawn, a whole number (MGUI ADR-0052), the model of <c>TMP_Text.maxVisibleCharacters</c>.<br/>
    /// If <see langword="null"/>, it sets no limit. A negative value draws no character.<para/>
    /// The characters are those <see cref="TextProgress"/> counts: the characters of the text runs, neither the tags, nor the line breaks, nor the images.
    /// With <see cref="TextProgress"/> set too, the smaller count is drawn. Only the drawing changes: the text keeps the layout of its whole content,
    /// so a character drawn stays where it is whatever the limit, and setting it invalidates no layout.<para/>
    /// Default value: <see langword="null"/></summary>
    public int? MaxVisibleCharacters
    {
        get => _MaxVisibleCharacters;
        set
        {
            if (_MaxVisibleCharacters != value)
            {
                _MaxVisibleCharacters = value;
                NotifyPropertyChanged(nameof(MaxVisibleCharacters));
            }
        }
    }

    /// <summary>True when <see cref="DrawSelf"/> may stop before the end of the text: <see cref="TextProgress"/> is set, or <see cref="MaxVisibleCharacters"/> is below the
    /// number of characters. A <see cref="MaxVisibleCharacters"/> that covers every character draws the whole text, images after the last character included, as no limit does.</summary>
    private bool IsDrawLimited => TextProgress.HasValue || (_MaxVisibleCharacters is int MaxVisible && MaxVisible < NumCharacters);

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private TextRevealRun _TextRevealAnimation;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsApplyingAnimatedTextProgress;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsTextRevealSyncPending;

    /// <summary>The name of the animation that <see cref="TextCharactersPerSecond"/> runs on <c>TextBlock.TextProgress</c>
    /// (visible in the element debug view).</summary>
    internal const string TextRevealAnimationName = "TextBlock.TextReveal";

    /// <summary>The run behind the typewriter reveal: a forced restore (element detached, window closed,
    /// <see cref="UIAnimationCollection.Clear"/>) keeps the current progress like a pause does; real progress is never rewound.</summary>
    private sealed class TextRevealRun : UIPropertyAnimation<double>
    {
        public TextRevealRun()
            : base(UIBuiltInAnimationTargets.Paths.TextBlockTextProgress) { }

        protected internal override void OnRestoreBaseValue() { }
    }

    /// <summary>Writes <see cref="TextProgress"/> on behalf of the reveal animation: such a write never cancels or retargets the
    /// run that is currently writing it.</summary>
    internal void ApplyAnimatedTextProgress(double progress)
    {
        _IsApplyingAnimatedTextProgress = true;
        try
        {
            TextProgress = progress;
        }
        finally
        {
            _IsApplyingAnimatedTextProgress = false;
        }
    }

    private void CancelTextRevealAnimation()
    {
        if (_TextRevealAnimation != null && _TextRevealAnimation.IsActive)
        {
            _TextRevealAnimation.Cancel();
        }
    }

    /// <summary>Starts, retargets or cancels the run that drives <see cref="TextProgress"/> from its current value to 1.0 over the
    /// remaining share of the reveal (the engine replaces the per-frame increment previously done in <see cref="UpdateSelf"/>).
    /// Linear, the end value stays at 1.0 (whole text drawn), a replaced or cancelled run keeps the current progress. Also the seek
    /// entry point for a direct <see cref="TextProgress"/> write: a value of 0 replays the reveal, a fraction below 1 continues it
    /// from there. Nothing runs (cancels instead) while the text block is outside a tree, while it has no characters, while
    /// <see cref="TextCharactersPerSecond"/> is null or non-positive, or while <see cref="TextProgress"/> is <see langword="null"/>
    /// or already at/above 1.0 (whole text shown, or reveal held complete).</summary>
    private void SyncTextProgressAnimation()
    {
        if (_IsApplyingAnimatedTextProgress)
        {
            _IsTextRevealSyncPending = true;
            return;
        }

        var Speed = TextCharactersPerSecond;
        var Progress = TextProgress;
        var ShouldRun = Parent != null && Speed is double S && S > 0.0 && NumCharacters > 0 && Progress is double P && P < 1.0;
        if (!ShouldRun)
        {
            CancelTextRevealAnimation();
            return;
        }

        if (GetDesktop()?.Animations == null)
        {
            // No desktop yet: UpdateSelf resolves the pending sync on the first frame.
            _IsTextRevealSyncPending = true;
            return;
        }

        var From = Progress.Value;
        var RemainingCharacters = (1.0 - From) * NumCharacters;
        var RemainingSeconds = RemainingCharacters / Speed.Value;
        _IsTextRevealSyncPending = false;

        //  The run of the previous synchronisation is started over instead of a new one being built (a restart allocates nothing): it is
        //  cancelled first (KeepCurrent, like the replacement the engine does for a new run on the same path), so it leaves and re-enters the
        //  engine's active list as a new run would. A new run is built when that cannot be done identically: the first time, during a tick of the
        //  engine (a finished run still sits in the active list until the tick ends, and would keep its place in it), or when the run still belongs
        //  to the engine of another desktop.
        var Manager = GetDesktop().Animations;
        var Run = _TextRevealAnimation;
        if (Run == null || Manager.IsTicking || (Run.IsActive && !ReferenceEquals(Run.Manager, Manager)))
        {
            Run = _TextRevealAnimation = new TextRevealRun
            {
                To = 1.0,
                Easing = UIEasing.Linear,
                Name = TextRevealAnimationName,
                FillBehavior = UIAnimationFillBehavior.HoldEnd,
                CancelBehavior = UIAnimationCancelBehavior.KeepCurrent,
                InheritsBaseValue = false,
            };
        }
        else
        {
            Run.Cancel();
        }

        Run.From = From;
        Run.Duration = TimeSpan.FromSeconds(RemainingSeconds);
        Animations.Start(Run);
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _AllowsInlineFormatting = true;
    /// <summary>If true, <see cref="Text"/> can contain formatting codes such as "[bold]...[/bold]" or "[color=green]...[/color]" etc.<br/>
    /// If false, all formatting codes within <see cref="Text"/> will be treated as literal strings instead of affecting how the text is rendered.<para/>
    /// Default value: true</summary>
    public bool AllowsInlineFormatting
    {
        get => _AllowsInlineFormatting;
        set
        {
            if (_AllowsInlineFormatting != value)
            {
                _AllowsInlineFormatting = value;
                UpdateRuns();
                InvokeLayoutChanged();
                NotifyPropertyChanged(nameof(AllowsInlineFormatting));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private ReadOnlyCollection<MGTextRun> _ExplicitRuns;
    /// <summary>If set, these runs are rendered directly instead of parsing <see cref="Text"/>.
    /// This provides a compact programmatic seam for annotated text without requiring a document model.</summary>
    public ReadOnlyCollection<MGTextRun> ExplicitRuns
    {
        get => _ExplicitRuns;
        private set
        {
            if (!ReferenceEquals(_ExplicitRuns, value))
            {
                _ExplicitRuns = value;
                NotifyPropertyChanged(nameof(ExplicitRuns));
            }
        }
    }

    public bool HasExplicitRuns => ExplicitRuns != null;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _Text;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _HasStableTextFootprint;
    /// <summary>
    /// True when callers have explicitly reserved enough layout space for expected text updates.
    /// Stable footprint text may use <see cref="MGTextInvalidationMode.ContentOnly"/> or
    /// <see cref="MGTextInvalidationMode.ReflowLocal"/> without forcing parent layout; ordinary labels should keep the default false value.
    /// </summary>
    public bool HasStableTextFootprint
    {
        get => _HasStableTextFootprint;
        set
        {
            if (_HasStableTextFootprint != value)
            {
                _HasStableTextFootprint = value;
                NotifyPropertyChanged(nameof(HasStableTextFootprint));
            }
        }
    }

    //  The characters of the text live in one of two places. A string setter keeps its string in _Text. A span setter copies the characters into
    //  _TextBuffer (a buffer that grows by doubling and is never shrunk) and _Text then only caches the string that the Text getter built from them.
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private char[] _TextBuffer;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _TextLength;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsTextBuffered;

    /// <summary>The text. Reading it builds a string when the text was set from a span (<see cref="SetText(ReadOnlySpan{char})"/>), then keeps that string until the text changes:
    /// code that draws or measures the text does not read it, so a text that is never read never allocates a string.</summary>
    public string Text
    {
        get
        {
            if (_IsTextBuffered && _Text == null)
            {
                _Text = new string(_TextBuffer, 0, _TextLength);
            }

            return _Text;
        }
        set => SetText(value, MGTextInvalidationMode.RelayoutParent);
    }

    private bool IsTextNullOrEmpty => _IsTextBuffered ? _TextLength == 0 : string.IsNullOrEmpty(_Text);

    /// <summary>The characters of <see cref="Text"/> (empty if it is null), without building a string.</summary>
    private ReadOnlySpan<char> CurrentTextSpan => _IsTextBuffered ? new ReadOnlySpan<char>(_TextBuffer, 0, _TextLength) : _Text.AsSpan();

    private bool IsCurrentText(string Value)
        => _IsTextBuffered ? Value != null && CurrentTextSpan.SequenceEqual(Value) : _Text == Value;

    private bool IsCurrentText(ReadOnlySpan<char> Value)
        => _IsTextBuffered ? CurrentTextSpan.SequenceEqual(Value) : _Text != null && Value.SequenceEqual(_Text);

    private void StoreText(ReadOnlySpan<char> Value)
    {
        if (_TextBuffer == null || _TextBuffer.Length < Value.Length)
        {
            var Length = Math.Max(_TextBuffer?.Length ?? 0, 16);
            while (Length < Value.Length)
            {
                Length *= 2;
            }

            _TextBuffer = new char[Length];
        }

        Value.CopyTo(_TextBuffer);
        _TextLength = Value.Length;
        _IsTextBuffered = true;
        _Text = null;
    }

    /// <param name="SuppressLayoutChanged">If true, <see cref="Text"/> will be set without calling <see cref="InvokeLayoutChanged"/><para/>
    /// Intended to be used for performance purposes when changing the text value, without actually changing the text layout.<br/>
    /// For example, changing text from: "Hello World" to "Hello [bg=Red]World[/bg]" does not affect the rendered text's layout/size.</param>
    public void SetText(string Value, bool SuppressLayoutChanged = false)
        => SetTextCore(Value, GetLegacyTextInvalidationMode(SuppressLayoutChanged), true);

    /// <summary>Sets <see cref="Text"/> and applies the requested text invalidation contract.</summary>
    public void SetText(string Value, MGTextInvalidationMode InvalidationMode)
        => SetTextCore(Value, InvalidationMode, false);

    /// <summary>Sets <see cref="Text"/> from characters that are not in a <see cref="string"/>, such as a number formatted with <c>float.TryFormat</c> into a reused
    /// buffer, and requests a layout of the parent like the <see cref="Text"/> setter does.<para/>
    /// The characters are copied into a buffer of this text block, so the span is free to be reused as soon as the call returns. When
    /// <see cref="AllowsInlineFormatting"/> is false and there are no <see cref="ExplicitRuns"/>, nothing is allocated once the buffers have grown, provided nothing listens to
    /// <c>PropertyChanged</c>: <see cref="Text"/>, <see cref="Runs"/> and <see cref="Lines"/> are only built when read.
    /// Setting the characters the text block already shows does nothing.</summary>
    public void SetText(ReadOnlySpan<char> Value)
        => SetTextCore(Value, MGTextInvalidationMode.RelayoutParent, false);

    /// <summary>Sets <see cref="Text"/> from characters that are not in a <see cref="string"/> (see <see cref="SetText(ReadOnlySpan{char})"/>) and applies the requested text
    /// invalidation contract, which resolves like <see cref="SetText(string, MGTextInvalidationMode)"/>: <see cref="MGTextInvalidationMode.ContentOnly"/> and
    /// <see cref="MGTextInvalidationMode.ReflowLocal"/> keep the layout of the parent only when <see cref="HasStableTextFootprint"/> is true, the layout width is known
    /// and the new text measures the same.</summary>
    public void SetText(ReadOnlySpan<char> Value, MGTextInvalidationMode InvalidationMode)
        => SetTextCore(Value, InvalidationMode, false);

    private void SetTextCore(string Value, MGTextInvalidationMode RequestedInvalidationMode, bool AllowLegacyLocalInvalidation)
    {
        var HadExplicitRuns = HasExplicitRuns;
        if (!IsCurrentText(Value) || HadExplicitRuns)
        {
            _Text = Value;
            _IsTextBuffered = false;
            CommitTextChange(HadExplicitRuns, RequestedInvalidationMode, AllowLegacyLocalInvalidation);
        }
    }

    private void SetTextCore(ReadOnlySpan<char> Value, MGTextInvalidationMode RequestedInvalidationMode, bool AllowLegacyLocalInvalidation)
    {
        var HadExplicitRuns = HasExplicitRuns;
        if (!IsCurrentText(Value) || HadExplicitRuns)
        {
            StoreText(Value);
            CommitTextChange(HadExplicitRuns, RequestedInvalidationMode, AllowLegacyLocalInvalidation);
        }
    }

    private void CommitTextChange(bool HadExplicitRuns, MGTextInvalidationMode RequestedInvalidationMode, bool AllowLegacyLocalInvalidation)
    {
        if (HadExplicitRuns)
        {
            ExplicitRuns = null;
        }

        ApplyTextMutation(RequestedInvalidationMode, AllowLegacyLocalInvalidation);

        NotifyPropertyChanged(nameof(Text));

        //  An actual Text change restarts the reveal at 0 with the new length (ApplyTextMutation already refreshed
        //  NumCharacters via UpdateRuns); setting the identical string does not reach this branch, so it never restarts.
        if (TextCharactersPerSecond.HasValue)
        {
            TextProgress = 0.0;
        }
        SyncTextProgressAnimation();
    }

    /// <summary>Replaces parsed <see cref="Text"/> content with explicit runs.
    /// This is intended for compact chat/log/debug annotations without introducing a full document editor.</summary>
    public void SetTextRuns(IEnumerable<MGTextRun> Value, bool SuppressLayoutChanged = false)
        => SetTextRunsCore(Value, GetLegacyTextInvalidationMode(SuppressLayoutChanged), true);

    /// <summary>Replaces parsed <see cref="Text"/> content with explicit runs and applies the requested text invalidation contract.</summary>
    public void SetTextRuns(IEnumerable<MGTextRun> Value, MGTextInvalidationMode InvalidationMode)
        => SetTextRunsCore(Value, InvalidationMode, false);

    private void SetTextRunsCore(IEnumerable<MGTextRun> Value, MGTextInvalidationMode RequestedInvalidationMode, bool AllowLegacyLocalInvalidation)
    {
        ExplicitRuns = Value?.ToList().AsReadOnly();
        ApplyTextMutation(RequestedInvalidationMode, AllowLegacyLocalInvalidation);
    }

    public void ClearTextRuns(bool SuppressLayoutChanged = false)
        => ClearTextRunsCore(GetLegacyTextInvalidationMode(SuppressLayoutChanged), true);

    public void ClearTextRuns(MGTextInvalidationMode InvalidationMode)
        => ClearTextRunsCore(InvalidationMode, false);

    private void ClearTextRunsCore(MGTextInvalidationMode RequestedInvalidationMode, bool AllowLegacyLocalInvalidation)
    {
        if (!HasExplicitRuns)
        {
            return;
        }

        ExplicitRuns = null;
        ApplyTextMutation(RequestedInvalidationMode, AllowLegacyLocalInvalidation);
    }

    private static MGTextInvalidationMode GetLegacyTextInvalidationMode(bool SuppressLayoutChanged)
        => SuppressLayoutChanged ? MGTextInvalidationMode.ReflowLocal : MGTextInvalidationMode.RelayoutParent;

    private void ApplyTextMutation(MGTextInvalidationMode RequestedInvalidationMode, bool AllowLegacyLocalInvalidation)
    {
        var HasPreviousDesiredSize = TryGetCurrentLayoutDesiredTextSize(out var PreviousDesiredSize);

        UpdateRuns();
        var ResolvedInvalidationMode = ResolveTextInvalidationMode(RequestedInvalidationMode, AllowLegacyLocalInvalidation);
        if (ResolvedInvalidationMode == MGTextInvalidationMode.RelayoutParent)
        {
            InvokeLayoutChanged();
            return;
        }

        UpdateLines();
        if (!HasPreviousDesiredSize || !TryGetCurrentLayoutDesiredTextSize(out var CurrentDesiredSize) ||
            !AreTextDesiredSizesEqual(PreviousDesiredSize, CurrentDesiredSize) || !CachedTextMeasurementsStillMatch())
        {
            InvokeLayoutChanged();
        }
    }

    private MGTextInvalidationMode ResolveTextInvalidationMode(MGTextInvalidationMode RequestedInvalidationMode, bool AllowLegacyLocalInvalidation)
    {
        switch (RequestedInvalidationMode)
        {
            case MGTextInvalidationMode.ContentOnly:
            case MGTextInvalidationMode.ReflowLocal:
                if (!AllowLegacyLocalInvalidation && !HasStableTextFootprint)
                {
                    return MGTextInvalidationMode.RelayoutParent;
                }

                return HasKnownTextLayoutWidth()
                    ? RequestedInvalidationMode
                    : MGTextInvalidationMode.RelayoutParent;

            case MGTextInvalidationMode.RelayoutParent:
                return MGTextInvalidationMode.RelayoutParent;

            default:
                throw new ArgumentOutOfRangeException(nameof(RequestedInvalidationMode), RequestedInvalidationMode, null);
        }
    }

    private bool HasKnownTextLayoutWidth()
        => LayoutBounds.Width > 0 && HasLines && LastLineParseWidth == GetTextLineParseWidth();

    private bool TryGetCurrentLayoutDesiredTextSize(out Thickness DesiredSize)
    {
        if (!HasKnownTextLayoutWidth())
        {
            DesiredSize = default;
            return false;
        }

        if (_ArePlainLinesKnown)
        {
            DesiredSize = MeasureDesiredTextSize(PlainLines);
        }
        else if (_AreFormattedLinesKnown)
        {
            DesiredSize = MeasureDesiredTextSize(_FormattedLines);
        }
        else
        {
            DesiredSize = MeasureDesiredTextSize(Lines);
        }

        return true;
    }

    private bool CachedTextMeasurementsStillMatch()
    {
        foreach (var Measurement in RecentSelfMeasurements)
        {
            if (!TryMeasureDesiredTextSize(Measurement.AvailableSize, out var CurrentDesiredSize) ||
                !AreTextDesiredSizesEqual(Measurement.RequestedSize, CurrentDesiredSize))
            {
                return false;
            }
        }

        return true;
    }

    private bool TryMeasureDesiredTextSize(Size TextContentSize, out Thickness DesiredSize)
    {
        if (_ArePlainRunsKnown)
        {
            //  Plain text: the lines go into a reused layout and nothing else is built (no runs, no MGTextLine).
            PlainMeasureLines.Build(this, CurrentTextSpan, TextContentSize.Width, WrapText, IgnoreEmptySpaceLines, _PlainSettings, false);
            DesiredSize = MeasureDesiredTextSize(PlainMeasureLines);
            return true;
        }

        if (_AreFormattedRunsKnown)
        {
            //  Formatted text: same, over the scanned runs.
            _FormattedMeasureLines ??= new FormattedTextLayout();
            _FormattedMeasureLines.Build(this, _FormattedRuns, TextContentSize.Width, WrapText, IgnoreEmptySpaceLines, false);
            DesiredSize = MeasureDesiredTextSize(_FormattedMeasureLines);
            return true;
        }

        return TryMeasureDesiredTextSize(TextContentSize, Runs, out DesiredSize);
    }

    /// <summary>The legacy measure, kept callable as is: it builds the runs' lines with <see cref="MGTextLine.ParseLines(ITextMeasurer, double, bool, IEnumerable{MGTextRun}, bool)"/>.</summary>
    internal bool TryMeasureDesiredTextSize(Size TextContentSize, IReadOnlyList<MGTextRun> TextRuns, out Thickness DesiredSize)
    {
        if (TextRuns == null)
        {
            DesiredSize = default;
            return false;
        }

        var ParsedLines = MGTextLine.ParseLines(this, TextContentSize.Width, WrapText, TextRuns, IgnoreEmptySpaceLines).ToList();
        DesiredSize = MeasureDesiredTextSize(ParsedLines);
        return true;
    }

    /// <summary>Same computation as <see cref="MeasureDesiredTextSize(IReadOnlyList{MGTextLine})"/>, over the lines of a plain text.</summary>
    private Thickness MeasureDesiredTextSize(PlainTextLayout TextLines)
    {
        var MeasuredLineCount = TextLines.LineCount;
        if (MaxLines.HasValue && MeasuredLineCount > MaxLines.Value)
        {
            MeasuredLineCount = Math.Max(0, MaxLines.Value);
        }

        float Width = 0;
        float Height = 0;
        for (var i = 0; i < MeasuredLineCount; i++)
        {
            var Line = TextLines.GetLine(i);
            Width = Math.Max(Width, Line.Width);
            Height += Line.TotalHeight;
        }

        if (MeasuredLineCount > 1)
        {
            Height += EffectiveLinePadding * (MeasuredLineCount - 1);
        }

        if (MinLines > MeasuredLineCount)
        {
            Height += (MinLines - MeasuredLineCount) * (RF_Regular.LineHeight + EffectiveLinePadding);
        }

        return new Thickness((int)Math.Ceiling(Width), (int)Math.Ceiling(Height), 0, 0);
    }

    /// <summary>Same computation as <see cref="MeasureDesiredTextSize(IReadOnlyList{MGTextLine})"/>, over the lines of a formatted text.</summary>
    private Thickness MeasureDesiredTextSize(FormattedTextLayout TextLines)
    {
        var MeasuredLineCount = TextLines.LineCount;
        if (MaxLines.HasValue && MeasuredLineCount > MaxLines.Value)
        {
            MeasuredLineCount = Math.Max(0, MaxLines.Value);
        }

        float Width = 0;
        float Height = 0;
        for (var i = 0; i < MeasuredLineCount; i++)
        {
            var Line = TextLines.GetLine(i);
            Width = Math.Max(Width, Line.Width);
            Height += Line.TotalHeight;
        }

        if (MeasuredLineCount > 1)
        {
            Height += EffectiveLinePadding * (MeasuredLineCount - 1);
        }

        if (MinLines > MeasuredLineCount)
        {
            Height += (MinLines - MeasuredLineCount) * (RF_Regular.LineHeight + EffectiveLinePadding);
        }

        return new Thickness((int)Math.Ceiling(Width), (int)Math.Ceiling(Height), 0, 0);
    }

    private Thickness MeasureDesiredTextSize(IReadOnlyList<MGTextLine> TextLines)
    {
        var MeasuredLineCount = TextLines?.Count ?? 0;
        if (MaxLines.HasValue && MeasuredLineCount > MaxLines.Value)
        {
            MeasuredLineCount = Math.Max(0, MaxLines.Value);
        }

        float Width = 0;
        float Height = 0;
        for (var i = 0; i < MeasuredLineCount; i++)
        {
            var Line = TextLines[i];
            Width = Math.Max(Width, Line.LineWidth);
            Height += Line.LineTotalHeight;
        }

        if (MeasuredLineCount > 1)
        {
            Height += EffectiveLinePadding * (MeasuredLineCount - 1);
        }

        if (MinLines > MeasuredLineCount)
        {
            Height += (MinLines - MeasuredLineCount) * (RF_Regular.LineHeight + EffectiveLinePadding);
        }

        return new Thickness((int)Math.Ceiling(Width), (int)Math.Ceiling(Height), 0, 0);
    }

    private static bool AreTextDesiredSizesEqual(Thickness First, Thickness Second)
        => First.Left == Second.Left && First.Top == Second.Top && First.Right == Second.Right && First.Bottom == Second.Bottom;

    private bool _IsTrackingMouseClicks;
    private EventHandler<BaseMouseReleasedEventArgs> _ReleasedInsideHandler;
    private bool IsTrackingMouseClicks
    {
        get => _IsTrackingMouseClicks;
        set
        {
            if (_IsTrackingMouseClicks != value)
            {
                _IsTrackingMouseClicks = value;

                //  One delegate for the life of the text block: a text that gains and loses actions does not allocate a delegate each time.
                _ReleasedInsideHandler ??= Mouse_ReleasedInside;
                if (IsTrackingMouseClicks)
                {
                    MouseHandler.ReleasedInside += _ReleasedInsideHandler;
                }
                else if (_MouseHandler != null)
                {
                    MouseHandler.ReleasedInside -= _ReleasedInsideHandler;
                }
            }
        }
    }

    private void Mouse_ReleasedInside(object sender, BaseMouseReleasedEventArgs e)
    {
        if (e.IsLMB)
        {
            //  Handle the '[Action]' inlined formatting code
            //  EX: Text="[Action=Action1]Click here[/Action] but not here"
            //  Then clicking the substring "Click here" should invoke the command named "Action1" (in MGResources.Commands)
            if (ActionBounds.Any)
            {
                var MousePosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, InputTracker.Mouse.CurrentPosition);
                if (TryInvokeActionAt(MousePosition))
                {
                    e.SetHandledBy(this, false);
                }
            }
        }
    }

    /// <summary>Invokes the command of the first action whose bounds (as of the last draw) contain <paramref name="MousePosition"/>, a position in <see cref="CoordinateSpace.Layout"/> space.</summary>
    /// <returns>True if a command was invoked.</returns>
    internal bool TryInvokeActionAt(Point MousePosition)
    {
        for (var NameIndex = 0; NameIndex < ActionBounds.NameCount; NameIndex++)
        {
            var CommandName = ActionBounds.GetName(NameIndex);
            if (GetResources().TryGetCommand(CommandName, out var Command))
            {
                var NameBounds = ActionBounds.GetBounds(NameIndex);
                for (var BoundsIndex = 0; BoundsIndex < NameBounds.Count; BoundsIndex++)
                {
                    if (NameBounds[BoundsIndex].Contains(MousePosition))
                    {
                        Command(this);
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private ReadOnlyCollection<MGTextRun> SanitizeRuns(IEnumerable<MGTextRun> SourceRuns)
    {
        var Desktop = GetDesktop();
        List<MGTextRun> Temp = new();

        foreach (var Run in SourceRuns ?? Enumerable.Empty<MGTextRun>())
        {
            var CurrentRun = Run;

            //  If a TextRunImage didn't specify destination dimensions, use the default size of the image
            if (Run.RunType == TextRunType.Image && Run is MGTextRunImage ImageRun &&
                ImageRun.TargetWidth <= 0 && ImageRun.TargetHeight <= 0)
            {
                (var DefaultWidth, var DefaultHeight) = Desktop.Resources.GetTextureDimensions(ImageRun.SourceName);
                CurrentRun = new MGTextRunImage(ImageRun.SourceName, DefaultWidth ?? 0, DefaultHeight ?? 0, ImageRun.ToolTipId, ImageRun.ActionId);
            }

            Temp.Add(CurrentRun);
        }

        return Temp.AsReadOnly();
    }

    /// <summary>True when the text is laid out by <see cref="PlainTextLayout"/> instead of runs and <see cref="MGTextLine"/>s: plain text (no inline formatting) and no explicit runs.</summary>
    private bool UsesPlainTextPath => !_AllowsInlineFormatting && !HasExplicitRuns && !_ForceLegacyTextPath;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _ForceLegacyTextPath;
    /// <summary>Test seam: when true, plain text goes through the runs and <see cref="MGTextLine.ParseLines(ITextMeasurer, double, bool, IEnumerable{MGTextRun}, bool)"/>
    /// like formatted text does, so a test can compare both implementations on the same text.</summary>
    internal bool ForceLegacyTextPath
    {
        get => _ForceLegacyTextPath;
        set
        {
            if (_ForceLegacyTextPath != value)
            {
                _ForceLegacyTextPath = value;
                UpdateRuns();
            }
        }
    }

    /// <summary>True when the runs of the text are read by <see cref="FormattedTextScanner"/> instead of the tokenizer and the parser: formatted text (inline formatting allowed) and no explicit runs.
    /// A text the scanner cannot read (see <see cref="FormattedTextScanner.TryScan"/>: an image with no size in a block that has no desktop) goes through the legacy code, which reads the same language.</summary>
    private bool UsesFormattedTextPath => _AllowsInlineFormatting && !HasExplicitRuns && !_ForceLegacyTextPath;

    private void UpdateRuns()
    {
        if (UsesPlainTextPath)
        {
            UpdatePlainRuns();
            return;
        }

        if (UsesFormattedTextPath && UpdateFormattedRuns())
        {
            return;
        }

        if (HasExplicitRuns)
        {
            Runs = SanitizeRuns(ExplicitRuns);
        }
        else if (AllowsInlineFormatting)
        {
            var ParsedRuns = MGTextRun.ParseRuns(Text, DefaultTextRunSettings);
            Runs = SanitizeRuns(ParsedRuns);
        }
        else
        {
            var Tokens = FTTokenizer.TokenizeLineBreaks(Text, true).ToList();
            Runs = MGTextRun.ParseRuns(Tokens, DefaultTextRunSettings).ToList().AsReadOnly();
        }

        _ArePlainRunsKnown = false;
        _AreFormattedRunsKnown = false;
        IsTrackingMouseClicks = Runs.Any(x => x.HasAction);
        AreLinesDirty = true;

        NotifyPropertyChanged(nameof(Runs));
        NumCharacters = Runs.Where(x => x is MGTextRunText).Cast<MGTextRunText>().Sum(x => x.IsBlock ? 1 : x.Text.Length);
    }

    /// <summary>The formatted text counterpart of <see cref="UpdateRuns"/>: the runs are scanned into reused buffers and the public <see cref="Runs"/> are only built if somebody reads them.</summary>
    /// <returns>False if the scanner cannot read the text (the legacy code then does): nothing was changed.</returns>
    private bool UpdateFormattedRuns()
    {
        _FormattedScanner ??= new FormattedTextScanner();
        _FormattedScratch ??= new FormattedTextRuns();
        if (!_FormattedScanner.TryScan(CurrentTextSpan, DefaultTextRunSettings, GetDesktop(), _FormattedScratch))
        {
            return false;
        }

        //  The scan went to the scratch buffers, so that a text the scanner cannot read leaves the runs as they were. They now become the runs.
        (_FormattedRuns, _FormattedScratch) = (_FormattedScratch, _FormattedRuns);
        _Runs = null;
        _ArePlainRunsKnown = false;
        _AreFormattedRunsKnown = true;
        IsTrackingMouseClicks = _FormattedRuns.HasAction;
        AreLinesDirty = true;

        NotifyPropertyChanged(nameof(Runs));
        NumCharacters = _FormattedRuns.TextLength;
        return true;
    }

    /// <summary>The plain text counterpart of <see cref="UpdateRuns"/>: the runs are not built, only what the layout needs (the settings the runs would carry and the
    /// number of characters); <see cref="Runs"/> builds them if somebody reads them.</summary>
    private void UpdatePlainRuns()
    {
        _PlainSettings = DefaultTextRunSettings;
        _Runs = null;
        _ArePlainRunsKnown = true;
        _AreFormattedRunsKnown = false;
        IsTrackingMouseClicks = false; // plain runs have no action
        AreLinesDirty = true;

        NotifyPropertyChanged(nameof(Runs));

        //  The characters of the text runs: every character but the ones of the line breaks
        var Characters = CurrentTextSpan;
        var Count = 0;
        for (var i = 0; i < Characters.Length; i++)
        {
            if (Characters[i] != '\r' && Characters[i] != '\n')
            {
                Count++;
            }
        }

        NumCharacters = Count;
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private ReadOnlyCollection<MGTextRun> _Runs;
    /// <summary>The runs of <see cref="Text"/>. For a plain text (see <see cref="AllowsInlineFormatting"/>) they are built when read, then the same instances are returned until the text changes.</summary>
    public ReadOnlyCollection<MGTextRun> Runs
    {
        get
        {
            if (_Runs == null && _ArePlainRunsKnown)
            {
                var Tokens = FTTokenizer.TokenizeLineBreaks(Text, true).ToList();
                _Runs = MGTextRun.ParseRuns(Tokens, _PlainSettings).ToList().AsReadOnly();
            }
            else if (_Runs == null && _AreFormattedRunsKnown)
            {
                _Runs = _FormattedRuns.Materialize();
            }

            return _Runs;
        }
        private set => _Runs = value;
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private ReadOnlyCollection<MGTextLine> _Lines;
    /// <summary>The lines of the text, or null until they are computed. For a plain text they are built when read, from the text they were computed for, then the same instances are returned until the lines are computed again.</summary>
    public ReadOnlyCollection<MGTextLine> Lines
    {
        get
        {
            if (_Lines == null && _ArePlainLinesKnown)
            {
                var Tokens = FTTokenizer.TokenizeLineBreaks(new string(PlainLines.Source), true).ToList();
                var LineRuns = MGTextRun.ParseRuns(Tokens, PlainLines.Settings).ToList();
                _Lines = MGTextLine.ParseLines(this, PlainLines.ParseWidth, PlainLines.WrapText, LineRuns, IgnoreEmptySpaceLines).ToList().AsReadOnly();
            }
            else if (_Lines == null && _AreFormattedLinesKnown)
            {
                //  The runs the lines were computed for, built as public runs, laid out by the legacy code.
                var LineRuns = _FormattedLines.Source.Materialize();
                _Lines = MGTextLine.ParseLines(this, _FormattedLines.ParseWidth, _FormattedLines.WrapText, LineRuns, IgnoreEmptySpaceLines).ToList().AsReadOnly();
            }

            return _Lines;
        }
        private set => _Lines = value;
    }

    /// <summary>Builds the lines of a plain text that nobody has read yet, before the fonts change: <see cref="Lines"/> keeps the lines that were
    /// computed, measured with the fonts they were computed with, until the next <see cref="UpdateLines"/>. Building them on a later read would
    /// measure them with the new fonts. It allocates, once per font change.<para/>
    /// After a switch of text engine the previous engine is already gone when this runs: lines read between the switch and the next layout are
    /// then measured by the new engine.</summary>
    private void KeepLinesOfTheCurrentFont()
    {
        if (_Lines == null && (_ArePlainLinesKnown || _AreFormattedLinesKnown))
        {
            _ = Lines;
        }
    }

    //  The plain text path (see UsesPlainTextPath). Runs and lines are two independent states: each one is in the representation of the path in effect when it was computed.
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _ArePlainRunsKnown;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _ArePlainLinesKnown;

    //  The formatted text path (see UsesFormattedTextPath): the runs of the text are in _FormattedRuns, and _FormattedScratch is the buffer the next text is scanned into.
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _AreFormattedRunsKnown;
    /// <summary>Test seam: true when the runs of the current text were read by the allocation-free scanner (false when the legacy code read them).</summary>
    internal bool AreFormattedRunsKnown => _AreFormattedRunsKnown;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private FormattedTextScanner _FormattedScanner;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private FormattedTextRuns _FormattedRuns;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private FormattedTextRuns _FormattedScratch;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _AreFormattedLinesKnown;
    /// <summary>The lines of the formatted text, computed by <see cref="UpdateLines"/> for the layout width: what <see cref="Lines"/> are when the formatted lines are known.</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private FormattedTextLayout _FormattedLines;
    /// <summary>Scratch layout of the measure steps, which must not change <see cref="_FormattedLines"/>.</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private FormattedTextLayout _FormattedMeasureLines;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGTextRunConfig _PlainSettings;
    /// <summary>The lines of the plain text, computed by <see cref="UpdateLines"/> for the layout width: what <see cref="Lines"/> are when the plain lines are known.</summary>
    private readonly PlainTextLayout PlainLines = new();
    /// <summary>Scratch layout of the measure steps, which must not change <see cref="PlainLines"/>.</summary>
    private readonly PlainTextLayout PlainMeasureLines = new();

    /// <summary>True once lines were computed, whatever their representation (<see cref="Lines"/> is not null).</summary>
    private bool HasLines => _ArePlainLinesKnown || _AreFormattedLinesKnown || _Lines != null;

    /// <summary>The internal layout of a plain text whose lines are known, or null (formatted text, explicit runs, or no lines yet). When it is not null, <see cref="Lines"/> are the
    /// lines of the same text, built from it when read: a reader that needs the original index of each character (<see cref="TextRenderInfo"/>) takes them from the layout instead
    /// (<see cref="PlainTextLayout.AppendOriginalIndices"/>), without building the public lines.</summary>
    internal PlainTextLayout KnownPlainLines => _ArePlainLinesKnown ? PlainLines : null;

    /// <summary>The internal layout of a formatted text whose lines are known, or null. Same contract as <see cref="KnownPlainLines"/>.</summary>
    internal FormattedTextLayout KnownFormattedLines => _AreFormattedLinesKnown ? _FormattedLines : null;

    private int NumCharacters { get; set; }
    private bool AreLinesDirty { get; set; } = true;
    private int LastLineParseWidth { get; set; } = -1;

    /// <summary>Counts the times the lines were computed again.</summary>
    internal int LinesVersion { get; private set; }

    internal void UpdateLines()
    {
        var LineParseWidth = GetTextLineParseWidth();
        if (!AreLinesDirty && HasLines && LineParseWidth == LastLineParseWidth)
        {
            return;
        }

        if (_ArePlainRunsKnown)
        {
            PlainLines.Build(this, CurrentTextSpan, LineParseWidth, WrapText, IgnoreEmptySpaceLines, _PlainSettings, true);
            _Lines = null;
            _ArePlainLinesKnown = true;
            _AreFormattedLinesKnown = false;
        }
        else if (_AreFormattedRunsKnown)
        {
            _FormattedLines ??= new FormattedTextLayout();
            _FormattedLines.Build(this, _FormattedRuns, LineParseWidth, WrapText, IgnoreEmptySpaceLines, true);
            _Lines = null;
            _ArePlainLinesKnown = false;
            _AreFormattedLinesKnown = true;
        }
        else
        {
            Lines = MGTextLine.ParseLines(this, LineParseWidth, WrapText, Runs, IgnoreEmptySpaceLines).ToList().AsReadOnly();
            _ArePlainLinesKnown = false;
            _AreFormattedLinesKnown = false;
        }

        LinesVersion++;
        LastLineParseWidth = LineParseWidth;
        AreLinesDirty = false;
        NotifyPropertyChanged(nameof(Lines));
    }

    private int GetTextLineParseWidth()
        => Math.Max(0, LayoutBounds.Width - HorizontalPadding);

    internal float GetRenderedTextHeight(IReadOnlyList<MGTextLine> lines)
    {
        if (lines == null || lines.Count == 0)
        {
            return 0;
        }

        return lines.Sum(x => x.LineTotalHeight) + EffectiveLinePadding * Math.Max(0, lines.Count - 1);
    }

    /// <summary>Same computation as <see cref="GetRenderedTextHeight(IReadOnlyList{MGTextLine})"/> over the lines of a plain text (<c>Enumerable.Sum</c> over floats adds in a double).</summary>
    private float GetRenderedTextHeight(PlainTextLayout lines)
    {
        if (lines.LineCount == 0)
        {
            return 0;
        }

        double Sum = 0;
        for (var i = 0; i < lines.LineCount; i++)
        {
            Sum += lines.GetLine(i).TotalHeight;
        }

        return (float)Sum + EffectiveLinePadding * Math.Max(0, lines.LineCount - 1);
    }

    /// <summary>Same computation as <see cref="GetRenderedTextHeight(IReadOnlyList{MGTextLine})"/> over the lines of a formatted text.</summary>
    private float GetRenderedTextHeight(FormattedTextLayout lines)
    {
        if (lines.LineCount == 0)
        {
            return 0;
        }

        double Sum = 0;
        for (var i = 0; i < lines.LineCount; i++)
        {
            Sum += lines.GetLine(i).TotalHeight;
        }

        return (float)Sum + EffectiveLinePadding * Math.Max(0, lines.LineCount - 1);
    }

    internal Rectangle GetPaddedLayoutBounds(Rectangle layoutBounds)
    {
        var padding = ResolvedPadding;
        return new Rectangle(layoutBounds.Left + padding.Left, layoutBounds.Top + padding.Top,
            Math.Max(0, layoutBounds.Width - padding.Left - padding.Right),
            Math.Max(0, layoutBounds.Height - padding.Top - padding.Bottom));
    }

    internal float GetRenderedTextStartY(Rectangle layoutBounds, IReadOnlyList<MGTextLine> lines)
    {
        return GetRenderedTextStartY(layoutBounds, GetRenderedTextHeight(lines));
    }

    /// <summary>Same value as <see cref="GetRenderedTextStartY(Rectangle, IReadOnlyList{MGTextLine})"/> for the lines of a plain text.</summary>
    internal float GetRenderedTextStartY(Rectangle layoutBounds, PlainTextLayout lines)
    {
        return GetRenderedTextStartY(layoutBounds, GetRenderedTextHeight(lines));
    }

    /// <summary>Same value as <see cref="GetRenderedTextStartY(Rectangle, IReadOnlyList{MGTextLine})"/> for the lines of a formatted text.</summary>
    internal float GetRenderedTextStartY(Rectangle layoutBounds, FormattedTextLayout lines)
    {
        return GetRenderedTextStartY(layoutBounds, GetRenderedTextHeight(lines));
    }

    internal float GetRenderedTextStartY(Rectangle layoutBounds, float renderedTextHeight)
    {
        var paddedBounds = GetPaddedLayoutBounds(layoutBounds);
        if (renderedTextHeight <= 0)
        {
            return paddedBounds.Top;
        }

        var alignedBounds = ApplyAlignment(paddedBounds, HorizontalAlignment.Stretch, VerticalContentAlignment,
            new Size(paddedBounds.Width, Math.Min(paddedBounds.Height, (int)Math.Ceiling(renderedTextHeight))));
        return alignedBounds.Top;
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _WrapText;
    public bool WrapText
    {
        get => _WrapText;
        set
        {
            if (_WrapText != value)
            {
                _WrapText = value;
                InvokeLayoutChanged();
                NotifyPropertyChanged(nameof(WrapText));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private float _LinePadding;
    /// <summary>Additional vertical space between each line of text</summary>
    public float LinePadding
    {
        get => _LinePadding;
        set
        {
            if (_LinePadding != value)
            {
                _LinePadding = value;
                InvokeLayoutChanged();
                NotifyPropertyChanged(nameof(LinePadding));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _MinLines;
    /// <summary>The minimum # of lines to display, regardless of how many lines the actual text content requires.<para/>
    /// Default value: 0<para/>
    /// See also: <see cref="MaxLines"/></summary>
    public int MinLines
    {
        get => _MinLines;
        set
        {
            if (_MinLines != value)
            {
                _MinLines = value;
                InvokeLayoutChanged();
                NotifyPropertyChanged(nameof(MinLines));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _MaxLines;
    /// <summary>The maximum # of lines to display, regardless of how many lines the actual text content requires.<br/>
    /// Use null to indicate there is no maximum.<para/>
    /// Default value: null<para/>
    /// See also: <see cref="MinLines"/></summary>
    public int? MaxLines
    {
        get => _MaxLines;
        set
        {
            if (_MaxLines != value)
            {
                _MaxLines = value;
                InvokeLayoutChanged();
                NotifyPropertyChanged(nameof(MaxLines));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private HorizontalAlignment _TextAlignment;
    public HorizontalAlignment TextAlignment
    {
        get => _TextAlignment;
        set
        {
            if (_TextAlignment != value)
            {
                _TextAlignment = value;
                NotifyPropertyChanged(nameof(TextAlignment));
            }
        }
    }

    /// <param name="FontSize">If null, uses the font size specified by <see cref="ThemeFontSettings.DefaultFontSize"/>.<para/>
    /// See also:<br/><see cref="MGWindow.Theme"/><br/><see cref="MGDesktop.Theme"/><br/><see cref="MGTheme.FontSettings"/></param>
    public MGTextBlock(MGWindow Window, string Text, Color? Foreground = null, int? FontSize = null, bool AllowsInlineFormatting = true)
        : base(Window, MGElementType.TextBlock)
    {
        using (BeginInitializing())
        {
            var Desktop = GetDesktop();
            var Theme = GetTheme();
            WrapText = Theme.DefaultTextBlockWrapText;
            AutoWidthFromContent = Theme.DefaultTextBlockAutoWidthFromContent;
            if (!TrySetFont(Theme.FontSettings.DefaultFontFamily ?? Desktop.DefaultFontFamily, FontSize ?? GetTheme().FontSettings.DefaultFontSize))
            {
                throw new ArgumentException("Default font not found.");
            }

            this.AllowsInlineFormatting = AllowsInlineFormatting;
            IsBold = false;
            IsItalic = false;
            IsUnderlined = false;
            this.Text = Text;
            MinLines = 0;
            MaxLines = null;
            SetForeground(new VisualStateSetting<Color?>(Foreground, Foreground, Foreground), UIValueResolutionSource.Default(UIInvalidationKind.Draw));
            LinePadding = 2;
            TextAlignment = HorizontalAlignment.Left;
            SetPadding(new(1,1,1,1), UIValueResolutionSource.Default(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            VerticalContentAlignment = VerticalAlignment.Center;
            TextProgress = null;
            TextCharactersPerSecond = null;

            //  The reveal run only exists while the text block is in a tree (a detached element is not updated); joining a
            //  tree with a pending reveal (re)starts it, mirroring MGProgressButton's Duration run.
            OnParentChanged += (sender, e) =>
            {
                if (e.NewValue != null)
                {
                    SyncTextProgressAnimation();
                }
            };

            OnLayoutUpdated += (sender, e) => { UpdateLines(); };
        }
    }

    public override string ToString() => $"{base.ToString()}: \"{Text?.Truncate(100)}\"";

    /// <summary>
    /// Measures the rendered size of <paramref name="Text"/> using the active <see cref="ITextMeasurementEngine"/>.
    /// Delegates to <see cref="ITextMeasurementEngine.MeasureText(ResolvedFont, string)"/> (whole-string) so that kerning is accounted
    /// for correctly.
    /// </summary>
    public Vector2 MeasureText(string Text, bool IsBold, bool IsItalic)
    {
        if (string.IsNullOrEmpty(Text))
        {
            return Vector2.Zero;
        }

        var resolved = GetResolvedFont(IsBold, IsItalic);
        if (resolved?.NativeFont == null)
        {
            return Vector2.Zero;
        }

        var measured = TextEngine.MeasureText(resolved, Text);
        // LineHeight from the engine may be 0 for some backends; fall back to resolved value.
        return new Vector2(measured.X, measured.Y > 0 ? measured.Y : resolved.LineHeight);
    }

    /// <summary>Same measure as <see cref="MeasureText(string, bool, bool)"/> for characters that are not in a string: the result is the one the string overload gives for the same characters.</summary>
    internal Vector2 MeasureText(ReadOnlySpan<char> Text, bool IsBold, bool IsItalic)
    {
        if (Text.IsEmpty)
        {
            return Vector2.Zero;
        }

        var resolved = GetResolvedFont(IsBold, IsItalic);
        if (resolved?.NativeFont == null)
        {
            return Vector2.Zero;
        }

        var measured = TextEngine.MeasureText(resolved, Text);
        return new Vector2(measured.X, measured.Y > 0 ? measured.Y : resolved.LineHeight);
    }

    private readonly List<ElementMeasurement> RecentSelfMeasurements = new();
    private void CacheSelfMeasurement(ElementMeasurement Value)
    {
        while (RecentSelfMeasurements.Count > MeasurementCacheSize)
            RecentSelfMeasurements.RemoveAt(RecentSelfMeasurements.Count - 1);
        if (!RecentSelfMeasurements.Contains(Value))
        {
            RecentSelfMeasurements.Insert(0, Value);
        }
    }

    private bool TryGetCachedSelfMeasurement(Size AvailableSize, out Thickness? Result)
    {
        foreach (var Measurement in RecentSelfMeasurements)
        {
            //  Not sure what logic is appropriate for this
            //  The thought process is, if we measured this textblock already with a larger available size,
            //      we should be able to re-use the measurement as long as the new available size is still >= whatever was previously requested.
            var IsMatch = false;
            if (Measurement.AvailableSize == AvailableSize)
            {
                IsMatch = true;
            }
            else if (Measurement.AvailableSize.Width == AvailableSize.Width)
            {
                IsMatch = AvailableSize.Height >= Measurement.RequestedSize.Height;
            }
            else if (Measurement.IsAvailableSizeGreaterThanOrEqual(AvailableSize))
            {
                IsMatch = Measurement.IsRequestedSizeLessThanOrEqual(AvailableSize);
            }

            if (IsMatch)
            {
                Result = Measurement.RequestedSize;
                return true;
            }
        }

        Result = null;
        return false;
    }

    protected override void LayoutChanged(MGElement Source, bool NotifyParent)
    {
        AreLinesDirty = true;
        RecentSelfMeasurements?.Clear();
        base.LayoutChanged(Source, NotifyParent);
    }

    private void InvokeLayoutChanged()
        => LayoutChanged(this, true);

    /// <summary>If true, lines that consist of only a single whitespace character will be ignored when rendering wrapped text content.</summary>
    private const bool IgnoreEmptySpaceLines = true;

    public override Thickness MeasureSelfOverride(Size AvailableSize, out Thickness SharedSize)
    {
        var PaddedSize = AvailableSize.Subtract(PaddingSize, 0, 0);

        Size RemainingSize = new(
            Math.Max(0, PreferredWidth.HasValue ? PreferredWidth.Value - HorizontalPadding : PaddedSize.Width),
            Math.Max(0, PreferredHeight.HasValue ? PreferredHeight.Value - VerticalPadding : PaddedSize.Height)
        );

        SharedSize = new(0);
        if (TryGetCachedSelfMeasurement(RemainingSize, out var CachedMeasurement))
        {
            return CachedMeasurement.Value;
        }

        var Measurement = TryMeasureDesiredTextSize(RemainingSize, out var DesiredSize) ? DesiredSize : new(0);

        ElementMeasurement SelfMeasurement = new(RemainingSize, Measurement, SharedSize, new(0));
        CacheSelfMeasurement(SelfMeasurement);
        return Measurement;
    }

    /// <summary>
    /// For each name of a named delegate to invoke when clicking within any of its bounds: the bounds of the text content that the named action corresponds to. Usually 1 rectangle, but might be multiple if the bound text spans multiple lines.<br/>
    /// Refilled by each draw; the lists of the names are reused from one draw to the next (<see cref="TextBoundsTracker"/>).
    /// </summary>
    private readonly TextBoundsTracker ActionBounds = new();

    /// <summary>
    /// For each name of a ToolTip to reference: the bounds of the text content that the tooltip is applied to. Usually 1 rectangle, but might be multiple if the text spans multiple lines.<br/>
    /// Refilled by each draw; the lists of the names are reused from one draw to the next (<see cref="TextBoundsTracker"/>).
    /// </summary>
    private readonly TextBoundsTracker ToolTipBounds = new();

    protected override bool TryGetToolTip(out MGToolTip ToolTip)
    {
        if (ToolTipBounds.Any)
        {
            try
            {
                var MousePosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, InputTracker.Mouse.CurrentPosition);

                for (var NameIndex = 0; NameIndex < ToolTipBounds.NameCount; NameIndex++)
                {
                    var ToolTipName = ToolTipBounds.GetName(NameIndex);
                    if (ParentWindow.TryGetNamedToolTip(ToolTipName, out ToolTip))
                    {
                        var NameBounds = ToolTipBounds.GetBounds(NameIndex);
                        for (var BoundsIndex = 0; BoundsIndex < NameBounds.Count; BoundsIndex++)
                        {
                            if (NameBounds[BoundsIndex].Contains(MousePosition))
                            {
                                return true;
                            }
                        }
                    }
                }
            }
            finally { ToolTipBounds.Clear(); }
        }

        ToolTip = null;
        return false;
    }

    public override void UpdateSelf(ElementUpdateArgs UA)
    {
        //  The reveal run is driven by the animation engine (SyncTextProgressAnimation); a sync requested before a desktop was
        //  reachable, or from inside the run's own write, is resolved here, after this frame's manager tick (same pattern as
        //  MGProgressButton.SyncDurationAnimation).
        if (_IsTextRevealSyncPending)
        {
            _IsTextRevealSyncPending = false;
            SyncTextProgressAnimation();
        }

        base.UpdateSelf(UA);

        if (ActionBounds.Any)
        {
            ActionBounds.Clear();
        }
    }

    public override void DrawSelf(ElementDrawArgs DA, Rectangle LayoutBounds)
    {
        var Desktop = GetDesktop();
        IUIDrawContext DT = DA.DT;
        var Opacity = DA.Opacity;
        var DefaultForeground = ActualForeground;

        var Transform = Matrix.CreateTranslation(new Vector3(DA.Offset.ToVector2(), 0));
        var ImageSizeScalar = 1.0f;

        ActionBounds.Clear();
        ToolTipBounds.Clear();

        var RemainingCharacters = TextProgress.HasValue ? (int)(TextProgress.Value * NumCharacters) : NumCharacters;
        if (_MaxVisibleCharacters is int MaxVisible)
        {
            RemainingCharacters = Math.Min(RemainingCharacters, Math.Max(0, MaxVisible));
        }

        //  A MaxVisibleCharacters that draws no character draws nothing, not even an image that comes before the first character. A TextProgress of 0 keeps
        //  the draw it always had (the frozen journal of TextRevealDifferentialTests).
        if (_MaxVisibleCharacters is int Limit && Limit <= 0 && NumCharacters > 0)
        {
            return;
        }

        var padding = ResolvedPadding;
        var paddedBounds = GetPaddedLayoutBounds(LayoutBounds);

        //  Plain text is drawn from its plain lines, without building the public Lines. A text that has a background is not modeled there
        //  (the settings of a plain text come from DefaultTextRunSettings, which has none): it takes the loop below, which builds the public lines.
        if (_ArePlainLinesKnown && !PlainLines.Settings.HasBackground)
        {
            DrawPlainLines(DA, LayoutBounds, paddedBounds, DefaultForeground, Transform, RemainingCharacters);
            return;
        }

        //  Formatted text is drawn from its formatted lines, also without building the public Lines.
        if (_AreFormattedLinesKnown)
        {
            DrawFormattedLines(DA, LayoutBounds, paddedBounds, DefaultForeground, Transform, ImageSizeScalar, RemainingCharacters);
            return;
        }

        var CurrentY = GetRenderedTextStartY(LayoutBounds, Lines);

        foreach (var Line in Lines)
        {
            Rectangle LineBounds = new(paddedBounds.Left, (int)CurrentY, paddedBounds.Width, (int)Line.LineTotalHeight);
            float CurrentX = ApplyAlignment(LineBounds, TextAlignment, VerticalContentAlignment, new Size((int)Line.LineWidth, (int)Line.LineTotalHeight)).Left;
            float TextYPosition = ApplyAlignment(LineBounds, TextAlignment, VerticalContentAlignment, new Size((int)Line.LineWidth, (int)Line.LineTextHeight)).Y;

            foreach (var Run in Line.Runs)
            {
                RectangleF RunBounds; // The bounds of the MGTextRun, in CoordinateSpace.Layout space

                if (Run.RunType == TextRunType.Image && Run is MGTextRunImage ImageRun)
                {
                    var ImgWidth = ImageRun.TargetWidth;
                    var ImgHeight = ImageRun.TargetHeight;
                    var YPosition = ApplyAlignment(LineBounds, HorizontalAlignment.Center, VerticalContentAlignment, new Size(ImgWidth, ImgHeight)).Top;
                    var Position = new Vector2((int)CurrentX, YPosition).TransformBy(Transform).ToPoint();
                    Desktop.Resources.TryDrawTexture(DT, ImageRun.SourceName, Position, (int)(ImgWidth * ImageSizeScalar), (int)(ImgHeight * ImageSizeScalar), DA.Opacity);
                    RunBounds = new(CurrentX, YPosition, ImgWidth, ImgHeight);
                    CurrentX += ImgWidth;
                }
                else if (Run.RunType == TextRunType.Text && Run is MGTextRunText TextRun)
                {
                    var IsBold   = TextRun.Settings.IsBold;
                    var IsItalic = TextRun.Settings.IsItalic;
                    var resolved   = GetResolvedFont(IsBold, IsItalic);
                    // Text is drawn at the scale it is measured with (ADR-0023).
                    var drawScale = resolved.ExactScale;

                    var ActualOpacity = Opacity * TextRun.Settings.Opacity;
                    var Foreground = (TextRun.Settings.Foreground ?? DefaultForeground) * ActualOpacity;

                    //  A run cut by the limit is drawn from a slice of its text, without building a string; a whole run keeps the string overloads.
                    //  A block is one character: whole or not at all (ADR-0061).
                    if (TextRun.IsBlock && IsDrawLimited && RemainingCharacters <= 0)
                    {
                        break;
                    }

                    var RunText = TextRun.Text;
                    var IsCut = IsDrawLimited && !TextRun.IsBlock && RemainingCharacters < RunText.Length;
                    var ActualText = IsCut ? RunText.AsSpan(0, RemainingCharacters) : RunText.AsSpan();

                    var TextSize = IsCut ? MeasureText(ActualText, IsBold, IsItalic) : MeasureText(RunText, IsBold, IsItalic);
                    var RunWidth = Math.Max(TextRun.BlockWidth, TextSize.X);
                    Vector2 visualDrawPosition = new(TextRun.IsBlock ? CurrentX + RunWidth - TextSize.X : CurrentX, TextYPosition);
                    var engineAdjustedDrawPosition = visualDrawPosition + (resolved.DrawOrigin * drawScale);

                    //  Draw background
                    if (TextRun.Settings.HasBackground)
                    {
                        var BackgroundBrush = TextRun.Settings.Background.Brush;
                        var BackgroundPadding = TextRun.Settings.Background.Padding;

                        var BackgroundDestination = new Rectangle((int)CurrentX, (int)TextYPosition, (int)RunWidth, (int)Line.LineTextHeight)
                            .GetExpanded(BackgroundPadding);
                        BackgroundBrush.Draw(DA.SetOpacity(ActualOpacity), this, BackgroundDestination);
                    }

                    //  Draw underline
                    var UnderlineSettings = TextRun.Settings.Underline;
                    if (TextRun.Settings.Underline.IsEnabled)
                    {
                        var UnderlineHeight = UnderlineSettings.Height;
                        var UnderlineYOffset = UnderlineSettings.VerticalOffset;
                        var Destination = new RectangleF(CurrentX, TextYPosition + Line.LineTextHeight - 2 + UnderlineYOffset, RunWidth, UnderlineHeight);
                        //.CreateTransformedF(Transform); // IFillBrush.Draw will already account for ElementDrawArgs.Offset
                        DrawUnderline(DA, TextRun.Settings.Underline.Brush, Foreground, ActualOpacity, Destination.RoundUp());
                        //DT.FillRectangle(Vector2.Zero, Destination, Foreground);
                    }

                    var Position = engineAdjustedDrawPosition.TransformBy(Transform);
                    if (TextRun.Settings.IsShadowed)
                    {
                        //  Draw text twice, once for the shadow, then again for itself
                        var ShadowColor = (TextRun.Settings.Shadow.ShadowColor ?? DefaultForeground) * ActualOpacity;
                        var ShadowOffset = TextRun.Settings.Shadow.ShadowOffset ?? new(1, 1);

                        DrawRunText(DT, resolved, RunText, ActualText, IsCut, Position + ShadowOffset, ShadowColor, drawScale);
                        DrawRunText(DT, resolved, RunText, ActualText, IsCut, Position,                Foreground,  drawScale);
                    }
                    else
                    {
                        DrawRunText(DT, resolved, RunText, ActualText, IsCut, Position, Foreground, drawScale);
                    }

                    RunBounds = new(CurrentX, TextYPosition, RunWidth, TextSize.Y);
                    CurrentX += RunWidth;

                    RemainingCharacters -= TextRun.IsBlock ? 1 : ActualText.Length;
                    if (IsDrawLimited && RemainingCharacters <= 0)
                    {
                        break;
                    }
                }
                else
                {
                    throw new NotImplementedException($"{nameof(MGTextBlock)}.{nameof(DrawSelf)} does not support rendering {nameof(MGTextRun)}s of type={nameof(TextRunType)}.{Run.RunType}");
                }

                //  Keep track of which parts of the textblock content have their own tooltip or delegate to invoke when clicking in the bounds
                if (Run.HasToolTip || Run.HasAction)
                {
                    var RoundedRunBounds = RunBounds.RoundUp();

                    if (Run.HasToolTip)
                    {
                        ToolTipBounds.Add(Run.ToolTipId, RoundedRunBounds);
                    }

                    if (Run.HasAction)
                    {
                        ActionBounds.Add(Run.ActionId, RoundedRunBounds);
                    }
                }
            }

            CurrentY += Line.LineTotalHeight + EffectiveLinePadding;

            if (IsDrawLimited && RemainingCharacters <= 0)
            {
                break;
            }
        }
    }

    /// <summary>Draws the text of a run of the loop over <see cref="Lines"/>: its slice when the limit cuts it (no string is built), its string otherwise.</summary>
    private static void DrawRunText(IUIDrawContext DT, ResolvedFont Font, string RunText, ReadOnlySpan<char> Slice, bool IsCut, Vector2 Position, Color Color, float Scale)
    {
        if (IsCut)
        {
            DT.DrawTextViaEngine(Font, Slice, Position, Color, Font.DrawOrigin, Scale);
        }
        else
        {
            DT.DrawTextViaEngine(Font, RunText, Position, Color, Font.DrawOrigin, Scale);
        }
    }

    /// <summary>Draws the underline of a run: with its own brush if it has one, else with <paramref name="Foreground"/>, the color the text of the run is drawn with
    /// (it already carries <paramref name="ActualOpacity"/>, which is therefore applied once, as it is to the text).</summary>
    private void DrawUnderline(ElementDrawArgs DA, IFillBrush Brush, Color Foreground, float ActualOpacity, Rectangle Bounds)
    {
        var BrushArgs = DA.SetOpacity(ActualOpacity);
        if (Brush != null)
        {
            Brush.Draw(BrushArgs, this, Bounds);
            return;
        }

        if (Foreground != Color.Transparent)
        {
            BrushArgs.Context.FillRectangle(BrushArgs.Offset.ToVector2(), Bounds, Foreground);
        }
    }

    /// <summary>The body of <see cref="DrawSelf"/> for a formatted text, from <see cref="_FormattedLines"/>: the same positions, colors, scale, shadow, backgrounds, underlines, images,
    /// <see cref="TextProgress"/> truncation and tracking of tooltips and actions as the loop over <see cref="Lines"/>, without building any object.</summary>
    private void DrawFormattedLines(ElementDrawArgs DA, Rectangle LayoutBounds, Rectangle paddedBounds, Color DefaultForeground, Matrix Transform, float ImageSizeScalar, int RemainingCharacters)
    {
        var Desktop = GetDesktop();
        IUIDrawContext DT = DA.DT;
        var Opacity = DA.Opacity;
        var Layout = _FormattedLines;
        var Runs = Layout.Source;
        var CurrentY = GetRenderedTextStartY(LayoutBounds, GetRenderedTextHeight(Layout));

        for (var LineIndex = 0; LineIndex < Layout.LineCount; LineIndex++)
        {
            var Line = Layout.GetLine(LineIndex);
            Rectangle LineBounds = new(paddedBounds.Left, (int)CurrentY, paddedBounds.Width, (int)Line.TotalHeight);
            float CurrentX = ApplyAlignment(LineBounds, TextAlignment, VerticalContentAlignment, new Size((int)Line.Width, (int)Line.TotalHeight)).Left;
            float TextYPosition = ApplyAlignment(LineBounds, TextAlignment, VerticalContentAlignment, new Size((int)Line.Width, (int)Line.TextHeight)).Y;

            for (var PieceIndex = 0; PieceIndex < Line.PieceCount; PieceIndex++)
            {
                var Piece = Layout.GetPiece(Line.FirstPiece + PieceIndex);
                RectangleF RunBounds; // The bounds of the piece, in CoordinateSpace.Layout space
                string ToolTipId;
                string ActionId;

                if (Piece.RunIndex >= 0 && Runs[Piece.RunIndex].Kind == ScannedRunKind.Image)
                {
                    ref var ImageRun = ref Runs[Piece.RunIndex];
                    ToolTipId = ImageRun.ToolTipId;
                    ActionId = ImageRun.ActionId;
                    var ImgWidth = ImageRun.ImageWidth;
                    var ImgHeight = ImageRun.ImageHeight;
                    var YPosition = ApplyAlignment(LineBounds, HorizontalAlignment.Center, VerticalContentAlignment, new Size(ImgWidth, ImgHeight)).Top;
                    var Position = new Vector2((int)CurrentX, YPosition).TransformBy(Transform).ToPoint();
                    Desktop.Resources.TryDrawTexture(DT, ImageRun.ImageSource, Position, (int)(ImgWidth * ImageSizeScalar), (int)(ImgHeight * ImageSizeScalar), DA.Opacity);
                    RunBounds = new(CurrentX, YPosition, ImgWidth, ImgHeight);
                    CurrentX += ImgWidth;
                }
                else
                {
                    //  A text piece (the empty run of an empty line has the settings of an empty text run and no tooltip or action)
                    MGTextRunConfig RunSettings;
                    var BlockWidth = 0;
                    if (Piece.RunIndex >= 0)
                    {
                        ref var TextRun = ref Runs[Piece.RunIndex];
                        RunSettings = TextRun.Settings;
                        BlockWidth = TextRun.BlockWidth;
                        ToolTipId = TextRun.ToolTipId;
                        ActionId = TextRun.ActionId;
                    }
                    else
                    {
                        RunSettings = EmptyLineRunSettings;
                        ToolTipId = null;
                        ActionId = null;
                    }

                    var IsBold = RunSettings.IsBold;
                    var IsItalic = RunSettings.IsItalic;
                    var resolved = GetResolvedFont(IsBold, IsItalic);
                    // Text is drawn at the scale it is measured with (ADR-0023).
                    var drawScale = resolved.ExactScale;

                    var ActualOpacity = Opacity * RunSettings.Opacity;
                    var Foreground = (RunSettings.Foreground ?? DefaultForeground) * ActualOpacity;

                    //  A block is one character: whole or not at all (ADR-0061).
                    var IsBlock = BlockWidth > 0;
                    if (IsBlock && IsDrawLimited && RemainingCharacters <= 0)
                    {
                        break;
                    }

                    var ActualText = Layout.GetPieceText(Piece);
                    if (IsDrawLimited && !IsBlock && RemainingCharacters < Piece.Length)
                    {
                        ActualText = ActualText.Slice(0, RemainingCharacters);
                    }

                    var TextSize = MeasureText(ActualText, IsBold, IsItalic);
                    var RunWidth = Math.Max(BlockWidth, TextSize.X);
                    Vector2 visualDrawPosition = new(IsBlock ? CurrentX + RunWidth - TextSize.X : CurrentX, TextYPosition);
                    var engineAdjustedDrawPosition = visualDrawPosition + (resolved.DrawOrigin * drawScale);

                    //  Draw background
                    if (RunSettings.HasBackground)
                    {
                        var BackgroundBrush = RunSettings.Background.Brush;
                        var BackgroundPadding = RunSettings.Background.Padding;

                        var BackgroundDestination = new Rectangle((int)CurrentX, (int)TextYPosition, (int)RunWidth, (int)Line.TextHeight)
                            .GetExpanded(BackgroundPadding);
                        BackgroundBrush.Draw(DA.SetOpacity(ActualOpacity), this, BackgroundDestination);
                    }

                    //  Draw underline
                    var UnderlineSettings = RunSettings.Underline;
                    if (UnderlineSettings.IsEnabled)
                    {
                        var UnderlineHeight = UnderlineSettings.Height;
                        var UnderlineYOffset = UnderlineSettings.VerticalOffset;

                        var Destination = new RectangleF(CurrentX, TextYPosition + Line.TextHeight - 2 + UnderlineYOffset, RunWidth, UnderlineHeight);
                        DrawUnderline(DA, UnderlineSettings.Brush, Foreground, ActualOpacity, Destination.RoundUp());
                    }

                    var Position = engineAdjustedDrawPosition.TransformBy(Transform);
                    if (RunSettings.IsShadowed)
                    {
                        //  Draw text twice, once for the shadow, then again for itself
                        var ShadowColor = (RunSettings.Shadow.ShadowColor ?? DefaultForeground) * ActualOpacity;
                        var ShadowOffset = RunSettings.Shadow.ShadowOffset ?? new(1, 1);

                        DT.DrawTextViaEngine(resolved, ActualText, Position + ShadowOffset, ShadowColor, resolved.DrawOrigin, drawScale);
                        DT.DrawTextViaEngine(resolved, ActualText, Position,               Foreground,  resolved.DrawOrigin, drawScale);
                    }
                    else
                    {
                        DT.DrawTextViaEngine(resolved, ActualText, Position, Foreground, resolved.DrawOrigin, drawScale);
                    }

                    RunBounds = new(CurrentX, TextYPosition, RunWidth, TextSize.Y);
                    CurrentX += RunWidth;

                    RemainingCharacters -= IsBlock ? 1 : ActualText.Length;
                    if (IsDrawLimited && RemainingCharacters <= 0)
                    {
                        break;
                    }
                }

                //  Keep track of which parts of the textblock content have their own tooltip or delegate to invoke when clicking in the bounds
                if (!string.IsNullOrEmpty(ToolTipId) || !string.IsNullOrEmpty(ActionId))
                {
                    var RoundedRunBounds = RunBounds.RoundUp();

                    if (!string.IsNullOrEmpty(ToolTipId))
                    {
                        ToolTipBounds.Add(ToolTipId, RoundedRunBounds);
                    }

                    if (!string.IsNullOrEmpty(ActionId))
                    {
                        ActionBounds.Add(ActionId, RoundedRunBounds);
                    }
                }
            }

            CurrentY += Line.TotalHeight + EffectiveLinePadding;

            if (IsDrawLimited && RemainingCharacters <= 0)
            {
                break;
            }
        }
    }

    /// <summary>The settings of the empty run that <see cref="MGTextLine.ParseLines(ITextMeasurer, double, bool, IEnumerable{MGTextRun}, bool)"/> puts in an empty line.</summary>
    private static readonly MGTextRunConfig EmptyLineRunSettings = new(false);

    /// <summary>The body of <see cref="DrawSelf"/> for a plain text, from <see cref="PlainLines"/>: the same positions, colors, scale, shadow and <see cref="TextProgress"/> truncation as
    /// the loop over <see cref="Lines"/>, without building any object. A plain run has no image, no action, no tooltip and no background (the caller checked), so
    /// there is nothing to track in <see cref="ActionBounds"/> and <see cref="ToolTipBounds"/>.</summary>
    private void DrawPlainLines(ElementDrawArgs DA, Rectangle LayoutBounds, Rectangle paddedBounds, Color DefaultForeground, Matrix Transform, int RemainingCharacters)
    {
        IUIDrawContext DT = DA.DT;
        var Opacity = DA.Opacity;
        var Settings = PlainLines.Settings;
        var CurrentY = GetRenderedTextStartY(LayoutBounds, GetRenderedTextHeight(PlainLines));

        for (var LineIndex = 0; LineIndex < PlainLines.LineCount; LineIndex++)
        {
            var Line = PlainLines.GetLine(LineIndex);
            Rectangle LineBounds = new(paddedBounds.Left, (int)CurrentY, paddedBounds.Width, (int)Line.TotalHeight);
            float CurrentX = ApplyAlignment(LineBounds, TextAlignment, VerticalContentAlignment, new Size((int)Line.Width, (int)Line.TotalHeight)).Left;
            float TextYPosition = ApplyAlignment(LineBounds, TextAlignment, VerticalContentAlignment, new Size((int)Line.Width, (int)Line.TextHeight)).Y;

            for (var PieceIndex = 0; PieceIndex < Line.PieceCount; PieceIndex++)
            {
                var Piece = PlainLines.GetPiece(Line.FirstPiece + PieceIndex);
                var RunSettings = Piece.Length == 0 ? EmptyLineRunSettings : Settings;

                var IsBold = RunSettings.IsBold;
                var IsItalic = RunSettings.IsItalic;
                var resolved = GetResolvedFont(IsBold, IsItalic);
                // Text is drawn at the scale it is measured with (ADR-0023).
                var drawScale = resolved.ExactScale;

                var ActualOpacity = Opacity * RunSettings.Opacity;
                var Foreground = (RunSettings.Foreground ?? DefaultForeground) * ActualOpacity;

                var ActualText = PlainLines.GetPieceText(Piece);
                if (IsDrawLimited && RemainingCharacters < Piece.Length)
                {
                    ActualText = ActualText.Slice(0, RemainingCharacters);
                }

                var TextSize = MeasureText(ActualText, IsBold, IsItalic);
                Vector2 visualDrawPosition = new(CurrentX, TextYPosition);
                var engineAdjustedDrawPosition = visualDrawPosition + (resolved.DrawOrigin * drawScale);

                //  Draw underline
                var UnderlineSettings = RunSettings.Underline;
                if (UnderlineSettings.IsEnabled)
                {
                    var UnderlineHeight = UnderlineSettings.Height;
                    var UnderlineYOffset = UnderlineSettings.VerticalOffset;
                    var Destination = new RectangleF(CurrentX, TextYPosition + Line.TextHeight - 2 + UnderlineYOffset, TextSize.X, UnderlineHeight);
                    DrawUnderline(DA, UnderlineSettings.Brush, Foreground, ActualOpacity, Destination.RoundUp());
                }

                var Position = engineAdjustedDrawPosition.TransformBy(Transform);
                if (RunSettings.IsShadowed)
                {
                    //  Draw text twice, once for the shadow, then again for itself
                    var ShadowColor = (RunSettings.Shadow.ShadowColor ?? DefaultForeground) * ActualOpacity;
                    var ShadowOffset = RunSettings.Shadow.ShadowOffset ?? new(1, 1);

                    DT.DrawTextViaEngine(resolved, ActualText, Position + ShadowOffset, ShadowColor, resolved.DrawOrigin, drawScale);
                    DT.DrawTextViaEngine(resolved, ActualText, Position,               Foreground,  resolved.DrawOrigin, drawScale);
                }
                else
                {
                    DT.DrawTextViaEngine(resolved, ActualText, Position, Foreground, resolved.DrawOrigin, drawScale);
                }

                CurrentX += TextSize.X;

                RemainingCharacters -= ActualText.Length;
                if (IsDrawLimited && RemainingCharacters <= 0)
                {
                    break;
                }
            }

            CurrentY += Line.TotalHeight + EffectiveLinePadding;

            if (IsDrawLimited && RemainingCharacters <= 0)
            {
                break;
            }
        }
    }
}
