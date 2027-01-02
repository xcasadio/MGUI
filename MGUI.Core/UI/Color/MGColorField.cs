using Microsoft.Xna.Framework;
using MonoGame.Extended;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Shared.Input.Mouse;
using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;
using System.Diagnostics;

namespace MGUI.Core.UI;

public partial class MGColorField : MGElement
{
    public MGColorFieldModel Model { get; }
    public MGColorPickerPopup Popup { get; }
    private IColorPickService _colorPickService = UnsupportedColorPickService.Instance;
    private const int TextStripPadding = 4;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _cachedDisplayText = string.Empty;

    public ColorValue? Value
    {
        get => Model.Value;
        set
        {
            _ = Model.TrySetValue(value);
            NotifyPropertyChanged(nameof(Value));
        }
    }

    public ColorValue? DefaultValue
    {
        get => Model.DefaultValue;
        set
        {
            if (Model.DefaultValue != value)
            {
                Model.DefaultValue = value;
                NotifyPropertyChanged(nameof(DefaultValue));
            }
        }
    }

    public bool AllowNull
    {
        get => Model.AllowNull;
        set
        {
            if (Model.AllowNull != value)
            {
                Model.AllowNull = value;
                NotifyPropertyChanged(nameof(AllowNull));
            }
        }
    }

    public bool IsMixed
    {
        get => Model.IsMixed;
        set
        {
            if (Model.IsMixed != value)
            {
                Model.IsMixed = value;
                NotifyPropertyChanged(nameof(IsMixed));
            }
        }
    }

    public bool IsReadOnly
    {
        get => Model.IsReadOnly;
        set
        {
            if (Model.IsReadOnly != value)
            {
                Model.IsReadOnly = value;
                NotifyPropertyChanged(nameof(IsReadOnly));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _showTextInput;
    public bool ShowTextInput
    {
        get => _showTextInput;
        set
        {
            if (_showTextInput != value)
            {
                _showTextInput = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(ShowTextInput));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool? _showFieldTextInputOverride;
    public bool ShowFieldTextInput
    {
        get => _showFieldTextInputOverride ?? ShowTextInput;
        set
        {
            if (_showFieldTextInputOverride != value)
            {
                _showFieldTextInputOverride = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(ShowFieldTextInput));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _showAlpha;
    public bool ShowAlpha
    {
        get => _showAlpha;
        set
        {
            if (_showAlpha != value)
            {
                _showAlpha = value;
                NotifyPropertyChanged(nameof(ShowAlpha));
            }
        }
    }

    public bool ShowEyeDropper { get; set; }
    public IColorPickService ColorPickService
    {
        get => _colorPickService;
        set
        {
            var actual = value ?? UnsupportedColorPickService.Instance;
            if (ReferenceEquals(_colorPickService, actual))
            {
                return;
            }

            _colorPickService.ColorPicked -= OnColorPicked;
            _colorPickService.ColorPickCancelled -= OnColorPickCancelled;
            _colorPickService = actual;
            _colorPickService.ColorPicked += OnColorPicked;
            _colorPickService.ColorPickCancelled += OnColorPickCancelled;
            Popup.Picker.ColorPickService = actual;
            NotifyPropertyChanged(nameof(ColorPickService));
            NotifyPropertyChanged(nameof(IsEyeDropperAvailable));
        }
    }

    public bool IsEyeDropperAvailable => ShowEyeDropper && ColorPickService.IsSupported;
    public bool IsHdr { get; set; }
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private ColorValueFormat _displayFormat = ColorValueFormat.HexRgba;
    public ColorValueFormat DisplayFormat
    {
        get => _displayFormat;
        set
        {
            if (_displayFormat != value)
            {
                _displayFormat = value;
                RefreshDisplayText();
                NotifyPropertyChanged(nameof(DisplayFormat));
            }
        }
    }
    public ColorEditCommitMode CommitMode { get; set; } = ColorEditCommitMode.ExplicitOkCancel;
    public int FieldWidth { get; set; } = 168;
    public int FieldHeight { get; set; } = 24;
    public int SwatchSize { get; set; } = 18;
    public int ResetButtonWidth { get; set; } = 18;
    public int EyeDropperButtonWidth { get; set; } = 18;
    public int InnerPadding { get; set; } = 3;
    public int Spacing { get; set; } = 4;
    public int CheckerboardCellSize { get; set; } = 4;
    public Color BorderColor { get; set; } = Color.Black;
    private Color? _BackgroundColor;
    /// <summary>Background of the field. Unless set, the background of the text inputs of the theme.</summary>
    public Color BackgroundColor
    {
        get => _BackgroundColor ?? ThemeInputColor ?? Color.White;
        set => _BackgroundColor = value;
    }

    private Color? _TextStripBackgroundColor;
    /// <summary>Background of the strip that shows the value as text. Unless set, the background of the text inputs of the theme.</summary>
    public Color TextStripBackgroundColor
    {
        get => _TextStripBackgroundColor ?? ThemeInputColor ?? new Color(248, 248, 248);
        set => _TextStripBackgroundColor = value;
    }

    private Color? _TextStripInvalidBackgroundColor;
    /// <summary>Background of the text strip while the typed text is invalid. Unless set, the background of the text inputs of the theme
    /// tinted red.</summary>
    public Color TextStripInvalidBackgroundColor
    {
        get => _TextStripInvalidBackgroundColor
            ?? (ThemeInputColor is Color Input ? Color.Lerp(Input, Color.Red, 0.25f) : new Color(255, 225, 225));
        set => _TextStripInvalidBackgroundColor = value;
    }

    private Color? _TextStripForegroundColor;
    /// <summary>Color of the value text. Unless set, the text color a text block has here when the theme gives its text inputs a
    /// background, and a dark color on the light fallback background.</summary>
    public Color TextStripForegroundColor
    {
        get => _TextStripForegroundColor
            ?? (ThemeInputColor.HasValue
                ? DerivedDefaultTextForeground ?? GetTheme().TextBlockFallbackForeground.GetValue(false).GetValue(PrimaryVisualState.Normal)
                : new Color(24, 24, 24));
        set => _TextStripForegroundColor = value;
    }

    /// <summary>The plain colour behind the text inputs of the theme, or null when the theme gives them none.</summary>
    private Color? ThemeInputColor
        => GetTheme().PeekBackgroundBrush(MGElementType.TextBox)?.NormalValue is MGSolidFillBrush Solid ? Solid.Color : null;

    private Color ButtonFillColor
        => ThemeInputColor is Color Input ? Color.Lerp(Input, TextStripForegroundColor, 0.12f) : new Color(235, 235, 235);

    private Color OutlineColor
        => ThemeInputColor is Color Input ? Color.Lerp(Input, TextStripForegroundColor, 0.3f) : new Color(180, 180, 180);

    private Color GlyphColor => ThemeInputColor.HasValue ? TextStripForegroundColor : BorderColor;

    public Color DisabledOverlayColor { get; set; } = new(160, 160, 160, 90);
    public Color NullFillColor { get; set; } = new(245, 245, 245);
    public Color MixedFillColor { get; set; } = new(150, 150, 150);
    public Color CheckerboardLightColor { get; set; } = new(210, 210, 210);
    public Color CheckerboardDarkColor { get; set; } = new(130, 130, 130);

    public event EventHandler<ColorFieldValueChangedEventArgs> ValueChanged;
    public event EventHandler PopupOpened;
    public event EventHandler PopupClosed;

    public MGColorField(MGWindow window)
        : this(window, new ColorValue(1f, 1f, 1f, 1f), new ColorPickerOptions())
    {
    }

    public MGColorField(MGWindow window, ColorValue? value, ColorPickerOptions options)
        : base(window, MGElementType.ColorField)
    {
        options ??= new ColorPickerOptions();
        Model = new MGColorFieldModel(value)
        {
            AllowNull = options.AllowNull,
        };

        Popup = new MGColorPickerPopup(window, options);
        using (BeginInitializing())
        {
            ShowTextInput = options.ShowTextInput;
            ShowAlpha = options.ShowAlpha;
            ShowEyeDropper = options.ShowEyeDropper;
            ColorPickService = options.ColorPickService;
            IsHdr = options.IsHdr;
            DisplayFormat = options.DisplayFormat;
            CommitMode = options.CommitMode;
            IsFocusable = true;
            HorizontalAlignment = HorizontalAlignment.Left;
            VerticalAlignment = VerticalAlignment.Center;

            Model.ValueChanged += (sender, e) =>
            {
                RefreshDisplayText();
                NotifyPropertyChanged(nameof(Value));
                ValueChanged?.Invoke(this, e);
            };
            Popup.EditCommitted += (sender, e) =>
        {
            if (!Popup.PreviewWhileEditing)
            {
                _ = Model.TrySetValue(e.NewValue);
            }
        };
        Popup.PopupOpened += (_, _) =>
        {
            _valueBeforePick = Value;
            _mixedBeforePick = IsMixed;
        };
        Popup.Previewed += (_, e) => _ = Model.TrySetValue(e.PreviewValue);
        Popup.Committing += (_, e) =>
        {
            //  A choice that ends on the colour it started from is no change: an unset or mixed field stays so.
            if (e.NewValue == Popup.StartValue)
            {
                RestoreValueBeforePick();
            }
            else
            {
                _ = Model.TrySetValue(e.NewValue);
            }
        };
        Popup.Cancelling += (_, _) => RestoreValueBeforePick();
            Popup.PopupOpened += (sender, e) => PopupOpened?.Invoke(this, e);
            Popup.PopupClosed += (sender, e) => PopupClosed?.Invoke(this, e);
            MouseHandler.LMBPressedInside += (sender, e) => _pressedAt = e.PressedAt;
            MouseHandler.LMBReleasedInside += OnReleasedInside;
        }

        RefreshDisplayText();
    }

    public override Thickness MeasureSelfOverride(Size AvailableSize, out Thickness sharedSize)
    {
        sharedSize = new(0);
        return new(FieldWidth, FieldHeight, 0, 0);
    }

    public override void DrawSelf(ElementDrawArgs DA, Rectangle layoutBounds)
    {
        var bounds = ApplyAlignment(layoutBounds, HorizontalAlignment, VerticalAlignment, new Size(FieldWidth, FieldHeight));
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        DA.DT.FillRectangle(DA.Offset.ToVector2(), bounds, BackgroundColor * DA.Opacity);
        DrawSwatch(DA, GetSwatchBounds(bounds));
        if (ShowFieldTextInput)
        {
            DrawTextStrip(DA, GetTextBounds(bounds));
        }

        if (DefaultValue.HasValue)
        {
            DrawResetButton(DA, GetResetBounds(bounds));
        }

        if (IsEyeDropperAvailable)
        {
            DrawEyeDropperButton(DA, GetEyeDropperBounds(bounds));
        }

        DrawRectangleBorder(DA, bounds, BorderColor);
        if (IsReadOnly || !DerivedIsEnabled)
        {
            DA.DT.FillRectangle(DA.Offset.ToVector2(), bounds, DisabledOverlayColor * DA.Opacity);
        }
    }

    public override bool TryHandleNavigationAction(UINavigationAction action)
    {
        if (Popup.IsOpen)
        {
            return Popup.TryHandleNavigationAction(action);
        }

        if (IsEditingText)
        {
            //  The key of the text box, which the desktop also offers to the field as a navigation.
            return action switch
            {
                UINavigationAction.Submit => CommitTextEdit() || true,
                UINavigationAction.Cancel => CancelTextEditAction(),
                _ => base.TryHandleNavigationAction(action),
            };
        }

        return action switch
        {
            UINavigationAction.Submit when CanOpenPopup => OpenPopup(),
            UINavigationAction.Cancel when Popup.IsOpen => Popup.CancelAndClose(),
            _ => base.TryHandleNavigationAction(action),
        };
    }

    private bool CancelTextEditAction()
    {
        CancelTextEdit();
        return true;
    }

    public string GetDisplayText()
        => _cachedDisplayText;

    public bool ResetToDefault()
        => Model.ResetToDefault();

    public void SetMixedValue(ColorValue? displayedValue = null)
    {
        Model.SetMixedValue(displayedValue);
        RefreshDisplayText();
        NotifyPropertyChanged(nameof(Value));
        NotifyPropertyChanged(nameof(IsMixed));
    }

    public void ClearMixedValue()
    {
        Model.ClearMixedValue();
        RefreshDisplayText();
        NotifyPropertyChanged(nameof(IsMixed));
    }

    public bool OpenPopup()
    {
        if (!CanOpenPopup)
        {
            return false;
        }

        if (IsEditingText && !CommitTextEdit())
        {
            CancelTextEdit();
        }

        var startValue = Value ?? DefaultValue ?? new ColorValue(0f, 0f, 0f, ShowAlpha ? 0f : 1f);
        Popup.Picker.ShowAlpha = ShowAlpha;
        Popup.Picker.ShowEyeDropper = ShowEyeDropper;
        Popup.Picker.ColorPickService = ColorPickService;
        Popup.Picker.ShowTextInput = ShowTextInput;
        Popup.Picker.DisplayFormat = DisplayFormat;
        Popup.Picker.CommitMode = ColorEditCommitMode.ExplicitOkCancel;
        Popup.OpenRelativeTo(this, startValue);
        return true;
    }

    private bool CanOpenPopup => !IsReadOnly && DerivedIsEnabled && !Popup.IsOpen;

    /// <summary>False by default (see <see cref="MGColorPickerPopup.PreviewWhileEditing"/>). True: <see cref="Value"/> follows the
    /// picker while it is open, a click outside keeps the colour and Escape puts the previous one back.</summary>
    public bool PreviewWhileEditing
    {
        get => Popup.PreviewWhileEditing;
        set => Popup.PreviewWhileEditing = value;
    }

    private ColorValue? _valueBeforePick;
    private bool _mixedBeforePick;

    private void RestoreValueBeforePick()
    {
        if (_mixedBeforePick)
        {
            SetMixedValue(_valueBeforePick);
        }
        else if (Value != _valueBeforePick && !Model.TrySetValue(_valueBeforePick))
        {
            Model.SetValueFromSource(_valueBeforePick);
        }
    }

    /// <summary>When the button went down on this control.</summary>
    private TimeSpan? _pressedAt;

    private void OnReleasedInside(object sender, BaseMouseReleasedEventArgs e)
    {
        //  Only a press this control received is a click of it (ADR-0079).
        if (_pressedAt != e.PressedArgs.PressedAt)
        {
            return;
        }

        e.SetHandledBy(this, false);
        var layoutPoint = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
        var bounds = ApplyAlignment(LayoutBounds, HorizontalAlignment, VerticalAlignment, new Size(FieldWidth, FieldHeight));
        if (IsEyeDropperAvailable && GetEyeDropperBounds(bounds).Contains(layoutPoint))
        {
            _ = BeginEyeDropperPick();
            return;
        }

        if (DefaultValue.HasValue && GetResetBounds(bounds).Contains(layoutPoint))
        {
            _ = ResetToDefault();
            return;
        }

        if (IsTextEditable && ShowFieldTextInput && GetTextBounds(bounds).Contains(layoutPoint))
        {
            _ = BeginTextEdit();
            return;
        }

        _ = OpenPopup();
    }

    private Rectangle GetSwatchBounds(Rectangle bounds)
    {
        var padding = Math.Max(0, InnerPadding);
        var size = Math.Max(0, Math.Min(SwatchSize, bounds.Height - padding * 2));
        return new Rectangle(bounds.X + padding, bounds.Y + (bounds.Height - size) / 2, size, size);
    }

    private Rectangle GetResetBounds(Rectangle bounds)
    {
        var padding = Math.Max(0, InnerPadding);
        return new(bounds.Right - padding - ResetButtonWidth, bounds.Y + padding, ResetButtonWidth, Math.Max(0, bounds.Height - padding * 2));
    }

    private Rectangle GetEyeDropperBounds(Rectangle bounds)
    {
        var padding = Math.Max(0, InnerPadding);
        var right = DefaultValue.HasValue ? GetResetBounds(bounds).Left - Math.Max(0, Spacing) : bounds.Right - padding;
        return new(right - EyeDropperButtonWidth, bounds.Y + padding, EyeDropperButtonWidth, Math.Max(0, bounds.Height - padding * 2));
    }

    private Rectangle GetTextBounds(Rectangle bounds)
    {
        var swatch = GetSwatchBounds(bounds);
        var padding = Math.Max(0, InnerPadding);
        var left = swatch.Right + Spacing;
        var right = IsEyeDropperAvailable ? GetEyeDropperBounds(bounds).Left - Spacing : DefaultValue.HasValue ? GetResetBounds(bounds).Left - Spacing : bounds.Right - padding;
        return new Rectangle(left, bounds.Y + padding, Math.Max(0, right - left), Math.Max(0, bounds.Height - padding * 2));
    }

    private void DrawSwatch(ElementDrawArgs DA, Rectangle bounds)
    {
        if (Model.IsMixed)
        {
            DA.DT.FillRectangle(DA.Offset.ToVector2(), bounds, MixedFillColor * DA.Opacity);
            DrawMixedGlyph(DA, bounds);
        }
        else if (!Value.HasValue)
        {
            DA.DT.FillRectangle(DA.Offset.ToVector2(), bounds, NullFillColor * DA.Opacity);
            DrawNullGlyph(DA, bounds);
        }
        else
        {
            DrawCheckerboard(DA, bounds);
            DA.DT.FillRectangle(DA.Offset.ToVector2(), bounds, ColorControlDrawing.ToDrawColor(Value.Value) * DA.Opacity);
        }

        DrawRectangleBorder(DA, bounds, BorderColor);
    }

    private void DrawTextStrip(ElementDrawArgs DA, Rectangle bounds)
    {
        var fill = Popup.Picker.TextInput.HasValidationError ? TextStripInvalidBackgroundColor : TextStripBackgroundColor;
        DA.DT.FillRectangle(DA.Offset.ToVector2(), bounds, fill * DA.Opacity);
        DrawTextStripValue(DA, bounds);
        DrawRectangleBorder(DA, bounds, Popup.Picker.TextInput.HasValidationError ? Color.Red : OutlineColor);
    }

    private void DrawTextStripValue(ElementDrawArgs DA, Rectangle bounds)
    {
        if (string.IsNullOrEmpty(_cachedDisplayText) || bounds.Width <= TextStripPadding * 2 || bounds.Height <= 0)
        {
            return;
        }

        var fontFamily = GetTheme().FontSettings.DefaultFontFamily ?? GetDesktop().DefaultFontFamily;
        var fontSize = GetTheme().FontSettings.DefaultFontSize;
        var textEngine = GetTextEngine();
        var resolved = textEngine.ResolveFont(new FontSpec(fontFamily, fontSize, CustomFontStyles.Normal));
        if (!resolved.IsAvailable)
        {
            return;
        }

        // Text is drawn at the scale it is measured with; LineHeight is already at that scale (ADR-0023).
        var drawScale = resolved.ExactScale;
        if (Math.Abs(drawScale) <= float.Epsilon)
        {
            return;
        }

        var textHeight = Math.Max(0f, resolved.LineHeight);
        float visualX = bounds.X + TextStripPadding;
        var visualY = bounds.Y + Math.Max(0f, (bounds.Height - textHeight) / 2f);
        var drawPosition = new Vector2(visualX, visualY) + (resolved.DrawOrigin * drawScale) + DA.Offset.ToVector2();
        DA.DT.DrawTextViaEngine(resolved, _cachedDisplayText, drawPosition, TextStripForegroundColor * DA.Opacity, resolved.DrawOrigin, drawScale);
    }

    private void RefreshDisplayText()
    {
        _cachedDisplayText = Model.GetDisplayText(DisplayFormat);
    }

    private void DrawResetButton(ElementDrawArgs DA, Rectangle bounds)
    {
        DA.DT.FillRectangle(DA.Offset.ToVector2(), bounds, ButtonFillColor * DA.Opacity);
        var thickness = 2;
        Rectangle horizontal = new(bounds.X + 4, bounds.Center.Y - thickness / 2, Math.Max(0, bounds.Width - 8), thickness);
        DA.DT.FillRectangle(DA.Offset.ToVector2(), horizontal, GlyphColor * DA.Opacity);
        DrawRectangleBorder(DA, bounds, OutlineColor);
    }

    public bool BeginEyeDropperPick()
    {
        if (IsReadOnly || !DerivedIsEnabled || !IsEyeDropperAvailable)
        {
            return false;
        }

        var currentValue = Value ?? DefaultValue ?? new ColorValue(0f, 0f, 0f, ShowAlpha ? 0f : 1f);
        return ColorPickService.BeginPick(new ColorPickRequest
        {
            PreserveAlpha = !ShowAlpha,
            PickFromMGUIOnly = true,
            PickFromScreen = false,
            OutputColorSpace = currentValue.ColorSpace,
            CurrentValue = currentValue,
        });
    }

    private void DrawEyeDropperButton(ElementDrawArgs DA, Rectangle bounds)
    {
        DA.DT.FillRectangle(DA.Offset.ToVector2(), bounds, ButtonFillColor * DA.Opacity);
        var stroke = GlyphColor * DA.Opacity;
        Rectangle stem = new(bounds.X + 4, bounds.Center.Y - 1, Math.Max(0, bounds.Width - 8), 2);
        Rectangle bulb = new(bounds.X + 3, bounds.Center.Y - 4, 5, 5);
        DA.DT.FillRectangle(DA.Offset.ToVector2(), stem, stroke);
        DA.DT.FillRectangle(DA.Offset.ToVector2(), bulb, stroke);
        DrawRectangleBorder(DA, bounds, OutlineColor);
    }

    private void DrawNullGlyph(ElementDrawArgs DA, Rectangle bounds)
    {
        var stroke = BorderColor * DA.Opacity;
        var thickness = 2;
        DA.DT.FillRectangle(DA.Offset.ToVector2(), new Rectangle(bounds.X + 3, bounds.Center.Y - thickness / 2, Math.Max(0, bounds.Width - 6), thickness), stroke);
    }

    private void DrawMixedGlyph(ElementDrawArgs DA, Rectangle bounds)
    {
        var stroke = Color.White * DA.Opacity;
        var thickness = 2;
        DA.DT.FillRectangle(DA.Offset.ToVector2(), new Rectangle(bounds.X + 3, bounds.Y + 4, Math.Max(0, bounds.Width - 6), thickness), stroke);
        DA.DT.FillRectangle(DA.Offset.ToVector2(), new Rectangle(bounds.X + 3, bounds.Center.Y - thickness / 2, Math.Max(0, bounds.Width - 6), thickness), stroke);
        DA.DT.FillRectangle(DA.Offset.ToVector2(), new Rectangle(bounds.X + 3, bounds.Bottom - 6, Math.Max(0, bounds.Width - 6), thickness), stroke);
    }

    private void OnColorPicked(object sender, ColorPickedEventArgs e)
    {
        var currentValue = Value ?? DefaultValue ?? new ColorValue(0f, 0f, 0f, ShowAlpha ? 0f : 1f);
        var actual = ShowAlpha ? e.Value : e.Value.WithAlpha(currentValue.A);
        _ = Model.TrySetValue(actual);
    }

    private void OnColorPickCancelled(object sender, EventArgs e)
    {
    }

    private void DrawCheckerboard(ElementDrawArgs DA, Rectangle bounds)
        => ColorControlDrawing.DrawCheckerboard(DA, bounds, CheckerboardCellSize, CheckerboardLightColor, CheckerboardDarkColor);

    private void DrawRectangleBorder(ElementDrawArgs DA, Rectangle bounds, Color color)
        => ColorControlDrawing.DrawBorder(DA, bounds, 1, color);
}