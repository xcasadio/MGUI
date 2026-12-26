using Microsoft.Xna.Framework;
using MGUI.Shared.Helpers;
using System.ComponentModel;
using System.Diagnostics;
using MonoGame.Extended;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Input.Mouse;
using MGUI.Shared.Input.Keyboard;
using MGUI.Shared.Rendering;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Core.UI.Shapes;
using MGUI.Core.UI.Styling;
using MGUI.Core.Tooling;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;

namespace MGUI.Core.UI;

public class CancelEventArgs<T> : CancelEventArgs
{
    public T Data { get; }

    public CancelEventArgs(T Data)
        : base(false)
    {
        this.Data = Data;
    }
}

public class MGWindow : MGSingleContentHost
{
    public const string BorderPartName = "PART_Border";
    public const string TitleBarPartName = "PART_TitleBar";
    public const string TitleBarTextPartName = "PART_TitleBarText";
    public const string CloseButtonPartName = "PART_CloseButton";
    public const string ResizeGripPartName = "PART_ResizeGrip";

    protected internal override IEnumerable<MGControlTemplatePartRequirement> GetRequiredControlTemplateParts()
    {
        yield return new(BorderPartName, typeof(MGBorder));
        yield return new(TitleBarPartName, typeof(MGDockPanel));
        yield return new(TitleBarTextPartName, typeof(MGTextBlock));
        yield return new(CloseButtonPartName, typeof(MGButton));
        yield return new(ResizeGripPartName, typeof(MGResizeGrip), false);
    }

    protected internal override void ApplyControlTemplate(bool IsThemeRefresh)
    {
        //  A theme change may replace the title bar, its text and the close button: what they held is read before they go.
        var previousTitle = TitleText;
        var previousTitleBar = TitleBarElement;
        var previousTitleText = TitleBarTextBlockElement;
        var previousCloseButton = CloseButtonElement;

        _valuesBeforeThemeChange = ReadTitleBarValues();
        var previousBaseline = _titleBarBaseline;

        base.ApplyControlTemplate(IsThemeRefresh);

        CarryTitleBarToNewParts(previousTitle, previousTitleBar, previousTitleText, previousCloseButton);
        if (!ReferenceEquals(previousBaseline, _titleBarBaseline))
        {
            //  New parts: their values are read again, the theme change still has to reach them.
            _valuesBeforeThemeChange = ReadTitleBarValues();
        }

        var requiredParts = GetRequiredControlTemplateParts()
            .Select(x => x.Name)
            .ToHashSet(StringComparer.Ordinal);

        if (!requiredParts.Contains(TitleBarPartName))
        {
            if (TitleBarComponent != null)
            {
                RemoveComponent(TitleBarComponent);
                TitleBarComponent = null;
            }

            TitleBarElement = null;
            TitleBarTextBlockElement = null;
            CloseButtonElement = null;
        }

        if (!requiredParts.Contains(ResizeGripPartName))
        {
            if (ResizeGripComponent != null)
            {
                RemoveComponent(ResizeGripComponent);
                ResizeGripComponent = null;
            }

            ResizeGripElement = null;
        }
    }

    public MGDesktop Desktop { get; }
    public MGElement DefaultFocusElement { get; set; }

    #region Position / Size
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Point TopLeft
    {
        get => new(Left, Top);
        set
        {
            Left = value.X;
            Top = value.Y;
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _Left;
    public int Left
    {
        get => _Left;
        set
        {
            if (_Left != value)
            {
                _Left = value;
                NotifyPropertyChanged(nameof(Left));
                NotifyPropertyChanged(nameof(TopLeft));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _Top;
    public int Top
    {
        get => _Top;
        set
        {
            if (_Top != value)
            {
                _Top = value;
                NotifyPropertyChanged(nameof(Top));
                NotifyPropertyChanged(nameof(TopLeft));
            }
        }
    }

    /// <summary>Note: This event is not invoked immediately after <see cref="Left"/> or <see cref="Top"/> changes.<br/>
    /// It is invoked during the Update tick to improve performance by only allowing it to notify once per tick.</summary>
    public event EventHandler<EventArgs<(int Left, int Top)>> OnWindowPositionChanged;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _WindowWidth;
    public int WindowWidth
    {
        get => _WindowWidth;
        set
        {
            var ActualValue = Math.Clamp(value, MinWidth ?? 0, MaxWidth ?? int.MaxValue);
            if (_WindowWidth != ActualValue)
            {
                _WindowWidth = ActualValue;
                LayoutChanged(this, true);
                UpdateScaleTransforms();
                RecentSizeToContentSettings = null;
                NotifyPropertyChanged(nameof(WindowWidth));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _WindowHeight;
    public int WindowHeight
    {
        get => _WindowHeight;
        set
        {
            var ActualValue = Math.Clamp(value, MinHeight ?? 0, MaxHeight ?? int.MaxValue);
            if (_WindowHeight != ActualValue)
            {
                _WindowHeight = ActualValue;
                LayoutChanged(this, true);
                UpdateScaleTransforms();
                RecentSizeToContentSettings = null;
                NotifyPropertyChanged(nameof(WindowHeight));
            }
        }
    }

    /// <summary>Note: This event is not invoked immediately after <see cref="WindowWidth"/> or <see cref="WindowHeight"/> changes.<br/>
    /// It is invoked during the Update tick to improve performance by only allowing it to notify once per tick.</summary>
    public event EventHandler<EventArgs<(int Width, int Height)>> OnWindowSizeChanged;

    #region Screen Placement
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private HorizontalAlignment? _ScreenHorizontalAlignment;
    /// <summary>Where this window sits horizontally within its desktop's <see cref="MGDesktop.ValidScreenBounds"/>,
    /// or null to leave <see cref="Left"/> alone.<para/>
    /// <see cref="ScreenMargin"/> is the inset from the chosen edge, and an aligned window is kept inside the space that
    /// margin leaves. A window can therefore never be wider than the view it lives in -- which matters in a split-screen
    /// view, where each viewport is only a fraction of the back buffer. <see cref="MGElement.MinWidth"/> still wins if
    /// the view is narrower than that.<para/>
    /// Re-applied every frame, so a window follows a view that changes size.<para/>
    /// Not to be confused with <see cref="MGElement.HorizontalAlignment"/>, which describes this window's CONTENT and
    /// which a root window keeps at <see cref="HorizontalAlignment.Stretch"/>.<para/>
    /// See also: <see cref="ApplyScreenPlacement"/></summary>
    public HorizontalAlignment? ScreenHorizontalAlignment
    {
        get => _ScreenHorizontalAlignment;
        set
        {
            if (_ScreenHorizontalAlignment != value)
            {
                _ScreenHorizontalAlignment = value;
                NotifyPropertyChanged(nameof(ScreenHorizontalAlignment));
                ApplyScreenPlacement();
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private VerticalAlignment? _ScreenVerticalAlignment;
    /// <summary>Where this window sits vertically within its desktop's <see cref="MGDesktop.ValidScreenBounds"/>,
    /// or null to leave <see cref="Top"/> alone. Mirrors <see cref="ScreenHorizontalAlignment"/> in every respect.</summary>
    public VerticalAlignment? ScreenVerticalAlignment
    {
        get => _ScreenVerticalAlignment;
        set
        {
            if (_ScreenVerticalAlignment != value)
            {
                _ScreenVerticalAlignment = value;
                NotifyPropertyChanged(nameof(ScreenVerticalAlignment));
                ApplyScreenPlacement();
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Thickness _ScreenMargin;
    /// <summary>The inset between this window and the edges of the view it is aligned to, used by
    /// <see cref="ScreenHorizontalAlignment"/> and <see cref="ScreenVerticalAlignment"/>. Zero by default.<para/>
    /// Deliberately NOT <see cref="MGElement.Margin"/>, which on a root window already means something else: it insets
    /// the window's own CONTENT, like a second padding. Reusing it would have quietly shrunk every placed window's
    /// content by the amount it was inset from the screen.</summary>
    public Thickness ScreenMargin
    {
        get => _ScreenMargin;
        set
        {
            if (!_ScreenMargin.Equals(value))
            {
                _ScreenMargin = value;
                NotifyPropertyChanged(nameof(ScreenMargin));
                ApplyScreenPlacement();
            }
        }
    }

    /// <summary>True when this window is placed relative to its desktop in at least one axis.</summary>
    public bool HasScreenPlacement => ScreenHorizontalAlignment.HasValue || ScreenVerticalAlignment.HasValue;

    /// <summary>Positions and, where needed, shrinks this window to satisfy <see cref="ScreenHorizontalAlignment"/> and
    /// <see cref="ScreenVerticalAlignment"/>. Does nothing when neither is set, or before this window has a desktop.<para/>
    /// Called on every desktop update tick, so it must stay cheap and must be safe to repeat: it is, since it computes
    /// the same answer from the same inputs and assigning an unchanged <see cref="Left"/> is a no-op.</summary>
    public void ApplyScreenPlacement()
    {
        if (!HasScreenPlacement)
        {
            return;
        }

        var Desktop = GetDesktop();
        if (Desktop == null)
        {
            return;
        }

        var Bounds = Desktop.ValidScreenBounds;
        var Insets = ScreenMargin;

        if (ScreenHorizontalAlignment.HasValue)
        {
            var Available = Math.Max(0, Bounds.Width - Insets.Left - Insets.Right);

            if (ScreenHorizontalAlignment.Value == HorizontalAlignment.Stretch || WindowWidth > Available)
            {
                WindowWidth = Available;
            }

            Left = ScreenHorizontalAlignment.Value switch
            {
                HorizontalAlignment.Left or HorizontalAlignment.Stretch => Bounds.Left + Insets.Left,
                HorizontalAlignment.Right => Bounds.Right - Insets.Right - WindowWidth,
                HorizontalAlignment.Center => Bounds.Left + Insets.Left + (Available - WindowWidth) / 2,
                _ => Left
            };
        }

        if (ScreenVerticalAlignment.HasValue)
        {
            var Available = Math.Max(0, Bounds.Height - Insets.Top - Insets.Bottom);

            if (ScreenVerticalAlignment.Value == VerticalAlignment.Stretch || WindowHeight > Available)
            {
                WindowHeight = Available;
            }

            Top = ScreenVerticalAlignment.Value switch
            {
                VerticalAlignment.Top or VerticalAlignment.Stretch => Bounds.Top + Insets.Top,
                VerticalAlignment.Bottom => Bounds.Bottom - Insets.Bottom - WindowHeight,
                VerticalAlignment.Center => Bounds.Top + Insets.Top + (Available - WindowHeight) / 2,
                _ => Top
            };
        }
    }
    #endregion Screen Placement

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int PreviousLeft;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int PreviousTop;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int PreviousWidth;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int PreviousHeight;

    protected void InvokeWindowPositionChanged(Point PreviousPosition, Point NewPosition)
    {
        var Offset = NewPosition - PreviousPosition;
        foreach (var Element in _FollowingElements)
        {
            Element.OnWindowMoved(this, Offset);
        }

        OnWindowPositionChanged?.Invoke(this, new((PreviousPosition.X, PreviousPosition.Y), (NewPosition.X, NewPosition.Y)));
    }

    /// <summary>Fires the <see cref="OnWindowPositionChanged"/> and/or <see cref="OnWindowSizeChanged"/> events if necessary.<para/>
    /// This method is automatically invoked at the beginning of <see cref="MGElement.Update(ElementUpdateArgs)"/>,<br/>
    /// but in rare cases you may want to manually invoke this after changing <see cref="Left"/>, <see cref="Top"/>, <see cref="WindowWidth"/>, or <see cref="WindowHeight"/> to make changes take effect immediately.</summary>
    public void ValidateWindowSizeAndPosition()
    {
        if (PreviousLeft != Left || PreviousTop != Top)
        {
            try
            {
                UpdateScaleTransforms();
                InvokeWindowPositionChanged(new(PreviousLeft, PreviousTop), new(Left, Top));
            }
            finally
            {
                PreviousLeft = Left;
                PreviousTop = Top;
            }
        }

        if (PreviousWidth != WindowWidth || PreviousHeight != WindowHeight)
        {
            try
            {
                UpdateScaleTransforms();
#if NEVER
                    UpdateRenderTarget();
#endif
                OnWindowSizeChanged?.Invoke(this, new((PreviousWidth, PreviousHeight), (WindowWidth, WindowHeight)));
            }
            finally
            {
                PreviousWidth = WindowWidth;
                PreviousHeight = WindowHeight;
            }
        }
    }

    internal static (MonoGame.Extended.Size MinSize, MonoGame.Extended.Size MaxSize) GetEffectiveSizeConstraints(int MinWidth, int MinHeight, int MaxWidth, int MaxHeight)
    {
        var ActualMaxWidth = Math.Max(0, MaxWidth);
        var ActualMaxHeight = Math.Max(0, MaxHeight);
        var ActualMinWidth = Math.Clamp(MinWidth, 0, ActualMaxWidth);
        var ActualMinHeight = Math.Clamp(MinHeight, 0, ActualMaxHeight);
        return (new(ActualMinWidth, ActualMinHeight), new(ActualMaxWidth, ActualMaxHeight));
    }

    public Size ComputeContentSize(int MinWidth = 100, int MinHeight = 100, int MaxWidth = 1920, int MaxHeight = 1080)
    {
        var (MinSize, MaxSize) = GetEffectiveSizeConstraints(
            MinWidth,
            MinHeight,
            Math.Min(GetDesktop().ValidScreenBounds.Width, MaxWidth),
            Math.Min(GetDesktop().ValidScreenBounds.Height, MaxHeight));
        UpdateMeasurement(MaxSize, out _, out var FullSize, out _, out _);
        var Size = FullSize.Size.Clamp(MinSize, MaxSize);
        return Size;
    }

    private readonly record struct SizeToContentSettings(SizeToContent Type, int MinWidth, int MinHeight, int? MaxWidth, int? MaxHeight);
    private SizeToContentSettings? RecentSizeToContentSettings = null;

    /// <summary>Resizes this <see cref="MGWindow"/> to satisfy the given constraints.</summary>
    /// <param name="UpdateLayoutImmediately">If true, the layout of child content is refreshed immediately rather than waiting until the next update tick.</param>
    /// <returns>The computed size that this <see cref="MGWindow"/> will be changed to.</returns>
    public Size ApplySizeToContent(SizeToContent Value, int MinWidth = 50, int MinHeight = 50, int? MaxWidth = 1920, int? MaxHeight = 1080, bool UpdateLayoutImmediately = true)
    {
        //  Sizing to content in a dimension contradicts a preferred size in that dimension, and this call is
        //  the later and more explicit of the two, so it wins. Without this, a window that declared its size
        //  -- in XAML, Width and Height are the aliases of PreferredWidth and PreferredHeight -- could never
        //  grow afterwards: the measurement below would keep handing back the declared size. That made both
        //  this method and the XAML SizeToContent attribute silent no-ops on such a window.
        if (Value is SizeToContent.Width or SizeToContent.WidthAndHeight)
        {
            PreferredWidth = null;
        }

        if (Value is SizeToContent.Height or SizeToContent.WidthAndHeight)
        {
            PreferredHeight = null;
        }

        var (MinSize, MaxSize) = GetEffectiveSizeConstraints(
            MinWidth,
            MinHeight,
            Math.Min(GetDesktop().ValidScreenBounds.Width - Left, MaxWidth ?? int.MaxValue),
            Math.Min(GetDesktop().ValidScreenBounds.Height - Top, MaxHeight ?? int.MaxValue));
        var AvailableSize = GetActualAvailableSize(new Size(WindowWidth, WindowHeight), Value).Clamp(MinSize, MaxSize);
        UpdateMeasurement(AvailableSize, out _, out var FullSize, out _, out _);
        var Size = FullSize.Size.Clamp(MinSize, MaxSize);
        WindowWidth = Size.Width;
        WindowHeight = Size.Height;
        LayoutChanged(this, true);

        if (UpdateLayoutImmediately)
        {
            ValidateWindowSizeAndPosition();
            UpdateLayout(new Rectangle(Left, Top, WindowWidth, WindowHeight));
        }

        RecentSizeToContentSettings = new(Value, MinWidth, MinHeight, MaxWidth, MaxHeight);

        return Size;
    }

    protected static Size GetActualAvailableSize(Size Size, SizeToContent SizeToContent)
    {
        var ActualAvailableWidth = SizeToContent switch
        {
            SizeToContent.Manual => Size.Width,
            SizeToContent.Width => int.MaxValue,
            SizeToContent.Height => Size.Width,
            SizeToContent.WidthAndHeight => int.MaxValue,
            _ => throw new NotImplementedException($"Unrecognized {nameof(SizeToContent)}: {SizeToContent}")
        };

        var ActualAvailableHeight = SizeToContent switch
        {
            SizeToContent.Manual => Size.Height,
            SizeToContent.Width => Size.Height,
            SizeToContent.Height => int.MaxValue,
            SizeToContent.WidthAndHeight => int.MaxValue,
            _ => throw new NotImplementedException($"Unrecognized {nameof(SizeToContent)}: {SizeToContent}")
        };

        Size ActualAvailableSize = new(ActualAvailableWidth, ActualAvailableHeight);

        return ActualAvailableSize;
    }

    #region Scale
    private float _Scale = 1.0f;
    /// <summary>Scales this <see cref="MGWindow"/> from the window's center point.<para/>
    /// Default value: 1.0f</summary>
    public float Scale
    {
        get => _Scale;
        set
        {
            if (_Scale != value)
            {
                var Previous = Scale;
                _Scale = value;
                UpdateScaleTransforms();
#if NEVER
                    UpdateRenderTarget();
#endif
                NotifyPropertyChanged(nameof(Scale));
                NotifyPropertyChanged(nameof(IsWindowScaled));
                foreach (var Element in _FollowingElements)
                {
                    Element.OnWindowScaleChanged(this);
                }

                ScaleChanged?.Invoke(this, new(Previous, Scale));
            }
        }
    }

    /// <summary>Invoked when <see cref="Scale"/> changes.</summary>
    public event EventHandler<EventArgs<float>> ScaleChanged;

    public bool IsWindowScaled => !Scale.IsAlmostEqual(1.0f);

    /// <summary>A <see cref="Matrix"/> that converts coordinates that haven't accounted for <see cref="Scale"/> to coordinates that have.<para/>
    /// If <see cref="Scale"/> is 1.0f, this value is <see cref="Matrix.Identity"/><para/>
    /// See also: <see cref="ScaledScreenSpaceToUnscaledScreenSpace"/></summary>
    protected internal Matrix UnscaledScreenSpaceToScaledScreenSpace { get; private set; }

    /// <summary>A <see cref="Matrix"/> that converts coordinates in screen space to coordinates that haven't accounted for <see cref="Scale"/>.<para/>
    /// If <see cref="Scale"/> is 1.0f, this value is <see cref="Matrix.Identity"/><para/>
    /// See also: <see cref="UnscaledScreenSpaceToScaledScreenSpace"/></summary>
    protected internal Matrix ScaledScreenSpaceToUnscaledScreenSpace { get; private set; }

    private void UpdateScaleTransforms()
    {
        if (IsWindowScaled)
        {
            var ScaleOrigin = TopLeft.ToVector2(); //TopLeft.ToVector2() + new Vector2(WindowWidth / 2, WindowHeight / 2); // Center of window
            UnscaledScreenSpaceToScaledScreenSpace =
                Matrix.CreateTranslation(new Vector3(-ScaleOrigin, 0)) *
                Matrix.CreateScale(Scale) *
                Matrix.CreateTranslation(new Vector3(ScaleOrigin, 0));
            ScaledScreenSpaceToUnscaledScreenSpace = Matrix.Invert(UnscaledScreenSpaceToScaledScreenSpace);
        }
        else
        {
            UnscaledScreenSpaceToScaledScreenSpace = Matrix.Identity;
            ScaledScreenSpaceToUnscaledScreenSpace = Matrix.Identity;
        }
    }

    #endregion Scale

    #region Resizing
    /// <summary>Provides direct access to the resizer grip that appears in the bottom-right corner of this textbox when <see cref="IsUserResizable"/> is true.</summary>
    public MGComponent<MGResizeGrip> ResizeGripComponent { get; private set; }
    private MGResizeGrip ResizeGripElement { get; set; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsUserResizable;
    /// <summary>If true, a <see cref="MGResizeGrip"/> will be visible in the bottom-right corner of the window, allowing the user to click+drag it to adjust this <see cref="MGWindow"/>'s <see cref="WindowWidth"/>/<see cref="WindowHeight"/><para/>
    /// Default value: true (except in special-cases such as <see cref="MGComboBox{TItemType}.Dropdown"/> window or for <see cref="MGToolTip"/>s)</summary>
    public bool IsUserResizable
    {
        get => _IsUserResizable;
        set
        {
            if (_IsUserResizable != value)
            {
                _IsUserResizable = value;
                if (ResizeGripElement != null)
                {
                    ResizeGripElement.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                }
                NotifyPropertyChanged(nameof(IsUserResizable));
            }
            else
            {
                if (ResizeGripElement != null)
                {
                    ResizeGripElement.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }
    }
    #endregion Resizing
    #endregion Position / Size

    #region Border
    /// <summary>Provides direct access to this element's border.</summary>
    public MGComponent<MGBorder> BorderComponent { get; private set; }
    private MGBorder BorderElement { get; set; }
    public override MGBorder GetBorder() => BorderElement;

    public IBorderBrush BorderBrush
    {
        get => BorderElement.BorderBrush;
        set => BorderElement.BorderBrush = value;
    }

    public Thickness BorderThickness
    {
        get => BorderElement.BorderThickness;
        set => BorderElement.BorderThickness = value;
    }

    public MGCornerRadius CornerRadius
    {
        get => BorderElement.CornerRadius;
        set => BorderElement.CornerRadius = value;
    }
    #endregion Border

    #region Nested Windows
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly List<MGWindow> _ModalWindows;
    public IReadOnlyList<MGWindow> ModalWindows => _ModalWindows;

    /// <summary>A child <see cref="MGWindow"/> of this <see cref="MGWindow"/>, which blocks all input handling on this <see cref="MGWindow"/></summary>
    public MGWindow ModalWindow
    {
        get => _ModalWindows.LastOrDefault();
        set => SetModalWindow(value);
    }

    private void SetModalWindow(MGWindow value)
    {
        if (_ModalWindows.Count == 1 && ReferenceEquals(_ModalWindows[0], value))
        {
            return;
        }

        var previousTopModal = ModalWindow;
        var previousModalWindows = _ModalWindows.ToList();

        _ModalWindows.Clear();
        if (value != null)
        {
            _ModalWindows.Add(value);
        }

        SynchronizeModalState(previousModalWindows, previousTopModal);
    }

    public void PushModalWindow(MGWindow modalWindow)
    {
        if (modalWindow == null)
        {
            throw new ArgumentNullException(nameof(modalWindow));
        }

        if (_ModalWindows.Contains(modalWindow))
        {
            throw new ArgumentException("Cannot add the same modal window multiple times.", nameof(modalWindow));
        }

        if (modalWindow == this)
        {
            throw new ArgumentException("Cannot add a window as a modal child of itself.", nameof(modalWindow));
        }

        var previousTopModal = ModalWindow;
        var previousModalWindows = _ModalWindows.ToList();
        _ModalWindows.Add(modalWindow);
        SynchronizeModalState(previousModalWindows, previousTopModal);
    }

    public bool RemoveModalWindow(MGWindow modalWindow)
    {
        if (modalWindow == null || !_ModalWindows.Contains(modalWindow))
        {
            return false;
        }

        var previousTopModal = ModalWindow;
        var previousModalWindows = _ModalWindows.ToList();
        _ModalWindows.Remove(modalWindow);
        SynchronizeModalState(previousModalWindows, previousTopModal);
        return true;
    }

    private void SynchronizeModalState(IReadOnlyList<MGWindow> previousModalWindows, MGWindow previousTopModal)
    {
        IReadOnlyList<MGWindow> currentModalWindows = _ModalWindows.ToList();
        var currentTopModal = ModalWindow;

        foreach (var removedModal in previousModalWindows.Where(x => !currentModalWindows.Contains(x)))
        {
            Desktop.NotifyWindowClosed(removedModal);
            removedModal.NotifyPropertyChanged(nameof(IsModalWindow));
        }

        foreach (var addedModal in currentModalWindows.Where(x => !previousModalWindows.Contains(x)))
        {
            Desktop.NotifyWindowOpened(addedModal);
            addedModal.NotifyPropertyChanged(nameof(IsModalWindow));
            addedModal.PlayEnterExitEntryForWindow();
        }

        Desktop.SyncModalStack(this, currentModalWindows);

        NotifyPropertyChanged(nameof(ModalWindows));
        NotifyPropertyChanged(nameof(ModalWindow));
        NotifyPropertyChanged(nameof(HasModalWindow));

        if (!ReferenceEquals(previousTopModal, currentTopModal))
        {
            previousTopModal?.NotifyPropertyChanged(nameof(IsModalWindow));
            currentTopModal?.NotifyPropertyChanged(nameof(IsModalWindow));
        }
    }
    /// <summary>True if a modal window is being displayed overtop of this window.</summary>
    public bool HasModalWindow => _ModalWindows.Count > 0;
    /// <summary>True if this window instance is the modal window of its parent window.</summary>
    public bool IsModalWindow => ParentWindow?.ModalWindow == this;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly List<MGWindow> _NestedWindows;
    //  The nested windows in the order Update and Draw walk them, rebuilt every frame in lists kept between frames; the flags tell a nested Update
    //  or Draw of this same window (called by one of its nested windows) to take a list of its own.
    private readonly List<MGWindow> _NestedUpdateOrderBuffer = new();
    private bool _IsNestedUpdateOrderBufferInUse;
    private readonly List<MGWindow> _NestedDrawOrderBuffer = new();
    private bool _IsNestedDrawOrderBufferInUse;
    /// <summary>The last element represents the <see cref="MGWindow"/> that will be 
    /// drawn last (I.E., rendered overtop of everything else), and updated first (I.E., has the first chance to handle inputs)<br/>
    /// except in cases where a Topmost window is prioritized (See: <see cref="IsTopmost"/>)<para/>
    /// This list does not include <see cref="ModalWindow"/>, which is always prioritized over all <see cref="NestedWindows"/></summary>
    public IReadOnlyList<MGWindow> NestedWindows => _NestedWindows;
    /// <summary>Adds <paramref name="NestedWindow"/> to <see cref="NestedWindows"/> and plays its entry when it has one (ADR-0011 decision 6,
    /// Y7). A window already in the list whose exit is currently playing (see <see cref="MGElement.IsPlayingEnterExitExit"/> -- ANY exit, not
    /// only <see cref="MGWindow.IsClosing"/>'s narrower removal-bound one, Y12) is not a duplicate-add error: its exit is cancelled (superseded,
    /// no restore) and its entry replayed from the current values instead, which is what makes reopening the combo box dropdown or the color
    /// picker popup during their exit work -- including one that was actually closing, which leaves it with no stale
    /// <see cref="MGWindow.IsClosing"/> once its exit is cancelled (<see cref="MGElement.CancelActiveEnterExitExit"/> clears the pending
    /// completion that backs it).</summary>
    public void AddNestedWindow(MGWindow NestedWindow)
    {
        if (NestedWindow == null)
        {
            throw new ArgumentNullException(nameof(NestedWindow));
        }

        if (_NestedWindows.Contains(NestedWindow))
        {
            if (!NestedWindow.IsPlayingEnterExitExit)
            {
                throw new ArgumentException("Cannot add the same nested window to a parent window multiple times.");
            }

            NestedWindow.PlayEnterExitEntryForWindow();
            return;
        }

        if (NestedWindow == this)
        {
            throw new ArgumentException("Cannot add a window as a nested window to itself as this would create an infinite recursive dependency.");
        }

        _NestedWindows.Add(NestedWindow);
        Desktop.NotifyWindowOpened(NestedWindow);
        NestedWindow.PlayEnterExitEntryForWindow();
    }

    /// <summary>Removes <paramref name="NestedWindow"/> from <see cref="NestedWindows"/> at once, or -- when it has an exit
    /// (<see cref="MGWindow.SuppressWindowEnterExit"/> false and <see cref="Animation.UIEnterExitSettings.HasExit"/> true) -- defers the
    /// removal to the end of that exit (ADR-0011 decision 6, Y7): <see cref="NestedWindows"/> keeps it until then, with no
    /// <see cref="MGWindow.WindowClosed"/> and no extra <see cref="MGDesktop.NotifyWindowClosed"/> (same observable effect as an immediate
    /// removal, just later). When an exit is already playing (<see cref="MGElement.IsPlayingEnterExitExit"/> -- ANY exit, including a plain
    /// <see cref="Visibility"/> write, Y6, that is not itself removal-driven) this chains the removal onto that exit's completion instead of
    /// starting a new one (P2, Y7-R1 fix), so the window is never left stranded in <see cref="NestedWindows"/>. Returns true whenever the
    /// window was present and the removal (or its deferral) was accepted, exactly like the plain list removal this replaces for a window with
    /// no exit.</summary>
    public bool RemoveNestedWindow(MGWindow NestedWindow)
    {
        if (NestedWindow == null || !_NestedWindows.Contains(NestedWindow))
        {
            return false;
        }

        if (NestedWindow.IsPlayingEnterExitExit)
        {
            //  Already playing an exit: accepted, no restart. That exit may have been started by a previous RemoveNestedWindow call,
            //  its own TryCloseWindow -- both already remove it on completion -- or a plain Visibility write (Y6), which only applies
            //  the pending Visibility and would otherwise leave the window in NestedWindows forever (P2, Y7-R1 fix). Chaining this
            //  removal onto whichever completion is already pending covers all three: List.Remove is a harmless no-op if it runs twice.
            NestedWindow.AppendPendingExitCompletion(() => _NestedWindows.Remove(NestedWindow));
            return true;
        }

        if (!NestedWindow.SuppressWindowEnterExit && NestedWindow.TryPlayEnterExitExitForWindow(() => _NestedWindows.Remove(NestedWindow)))
        {
            return true;
        }

        return _NestedWindows.Remove(NestedWindow);
    }

    /// <summary>True for a window that never plays an exit on removal, whatever <see cref="EnterExit"/> says (ADR-0011 decision 6, Y7):
    /// overridden by <see cref="Docking.Controls.MGFloatingDockWindow"/>, whose re-dock path already re-parents its content before removing
    /// the window.</summary>
    internal virtual bool SuppressWindowEnterExit => false;

    /// <summary>Moves the given <paramref name="NestedWindow"/> to the end of <see cref="NestedWindows"/> list.<br/>
    /// It will typically be rendered overtop of all other <see cref="NestedWindows"/>, unless another nested window is Topmost (See: <see cref="IsTopmost"/>).<para/>
    /// If there is a <see cref="ModalWindow"/>, then the <see cref="ModalWindow"/> will be rendered overtop of the front-most <paramref name="NestedWindow"/></summary>
    /// <param name="NestedWindow"></param>
    /// <returns>True if the <paramref name="NestedWindow"/> was brought to the front. False if it was not a valid element in <see cref="NestedWindows"/>.</returns>
    public bool BringToFront(MGWindow NestedWindow)
    {
        if (!_NestedWindows.Contains(NestedWindow))
        {
            return false;
        }
        else
        {
            if (_NestedWindows.IndexOf(NestedWindow) != _NestedWindows.Count - 1)
            {
                _NestedWindows.Remove(NestedWindow);
                _NestedWindows.Add(NestedWindow);
            }
            return true;
        }
    }

    /// <summary>Moves the given <paramref name="NestedWindow"/> to the start of <see cref="NestedWindows"/> list.<br/>
    /// It will typically be rendered underneath of all other <see cref="NestedWindows"/>, unless it is Topmost (See: <see cref="IsTopmost"/>)</summary>
    /// <param name="NestedWindow"></param>
    /// <returns>True if the <paramref name="NestedWindow"/> was moved to the back. False if it was not a valid element in <see cref="NestedWindows"/>.</returns>
    public bool BringToBack(MGWindow NestedWindow)
    {
        if (!_NestedWindows.Contains(NestedWindow))
        {
            return false;
        }
        else
        {
            if (_NestedWindows.IndexOf(NestedWindow) != 0)
            {
                _NestedWindows.Remove(NestedWindow);
                _NestedWindows.Insert(0, NestedWindow);
            }
            return true;
        }
    }

    public IEnumerable<MGWindow> RecurseNestedWindows(bool IncludeSelf, TreeTraversalMode TraversalMode = TreeTraversalMode.Postorder)
    {
        if (IncludeSelf && TraversalMode == TreeTraversalMode.Preorder)
        {
            yield return this;
        }

        foreach (var Nested in NestedWindows)
        {
            foreach (var Item in Nested.RecurseNestedWindows(true, TraversalMode))
            {
                yield return Item;
            }
        }

        if (IncludeSelf && TraversalMode == TreeTraversalMode.Postorder)
        {
            yield return this;
        }
    }
    #endregion Nested Windows

    #region Title Bar
    /// <summary>Provides direct access to the dockpanel component that displays this window's title-bar content.<para/>
    /// See also: <see cref="IsTitleBarVisible"/>, <see cref="TitleBarTextBlockElement"/></summary>
    public MGComponent<MGDockPanel> TitleBarComponent { get; private set; }
    private MGDockPanel TitleBarElement { get; set; }

    /// <summary>The textblock element that contains this window's <see cref="TitleText"/> in the title-bar.</summary>
    public MGTextBlock TitleBarTextBlockElement { get; private set; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _TitleText;

    /// <summary>This property is functionally equivalent to <see cref="TitleBarTextBlockElement"/>'s <see cref="MGTextBlock.Text"/> property.<para/>
    /// See also: <see cref="IsTitleBarVisible"/></summary>
    public string TitleText
    {
        get => TitleBarTextBlockElement?.Text ?? _TitleText;
        set
        {
            if (TitleText != value)
            {
                _TitleText = value;
                if (TitleBarTextBlockElement != null)
                {
                    TitleBarTextBlockElement.Text = value;
                }
                NotifyPropertyChanged(nameof(TitleText));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsTitleBarVisible;

    /// <summary>True if the title bar should be visible at the top of this <see cref="MGWindow"/><para/>
    /// Default value: true for most types of <see cref="MGWindow"/>, false for <see cref="MGToolTip"/></summary>
    public bool IsTitleBarVisible
    {
        get => TitleBarElement?.Visibility == Visibility.Visible || (TitleBarElement == null && _IsTitleBarVisible);
        set
        {
            var ActualValue = value ? Visibility.Visible : Visibility.Collapsed;
            if (_IsTitleBarVisible != value)
            {
                _IsTitleBarVisible = value;
                if (TitleBarElement != null)
                {
                    TitleBarElement.Visibility = ActualValue;
                }
                RefreshTitleBarLayoutParticipation();
                NotifyPropertyChanged(nameof(IsTitleBarVisible));
            }
            else
            {
                if (TitleBarElement != null)
                {
                    TitleBarElement.Visibility = ActualValue;
                }

                RefreshTitleBarLayoutParticipation();
            }
        }
    }

    private void RefreshTitleBarLayoutParticipation()
    {
        if (TitleBarComponent != null)
        {
            TitleBarComponent.ConsumesTopSpace = _IsTitleBarVisible;
        }
    }

    #region Close
    public MGButton CloseButtonElement { get; private set; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsCloseButtonVisible;

    public bool IsCloseButtonVisible
    {
        get => CloseButtonElement?.Visibility == Visibility.Visible || (CloseButtonElement == null && _IsCloseButtonVisible);
        set
        {
            var ActualValue = value ? Visibility.Visible : Visibility.Collapsed;
            if (_IsCloseButtonVisible != value)
            {
                _IsCloseButtonVisible = value;
                if (CloseButtonElement != null)
                {
                    CloseButtonElement.Visibility = ActualValue;
                }
                NotifyPropertyChanged(nameof(IsCloseButtonVisible));
            }
            else
            {
                if (CloseButtonElement != null)
                {
                    CloseButtonElement.Visibility = ActualValue;
                }
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _CanCloseWindow = true;
    public bool CanCloseWindow
    {
        get => _CanCloseWindow;
        set
        {
            if (_CanCloseWindow != value)
            {
                _CanCloseWindow = value;
                NotifyPropertyChanged(nameof(CanCloseWindow));
            }
        }
    }

    /// <summary>What the template gave the title bar parts, recorded when they are new: whatever differs from it later was put there
    /// by the window or the application, and moves to the parts that replace them (ADR-0059).</summary>
    private sealed record TitleBarBaseline(MGDockPanel TitleBar, MGElement[] Children, MGTextBlock TitleText, MGButton CloseButton,
        TitleBarValues Values);

    /// <summary>The settings of the title bar parts that move to new parts when the window or the application changed them.</summary>
    private readonly record struct TitleBarValues(Visibility TitleTextVisibility, HorizontalAlignment TextAlignment, int FontSize,
        bool AllowsInlineFormatting, Visibility CloseButtonVisibility, MGElement CloseButtonContent, Func<MGButton, bool> CloseButtonCommand,
        string CloseButtonCommandName);

    private TitleBarBaseline _titleBarBaseline;
    private TitleBarValues? _valuesBeforeThemeChange;

    private TitleBarValues? ReadTitleBarValues()
        => TitleBarTextBlockElement == null || CloseButtonElement == null
            ? null
            : new TitleBarValues(TitleBarTextBlockElement.Visibility, TitleBarTextBlockElement.TextAlignment, TitleBarTextBlockElement.FontSize,
                TitleBarTextBlockElement.AllowsInlineFormatting, CloseButtonElement.Visibility, CloseButtonElement.Content,
                CloseButtonElement.Command, CloseButtonElement.CommandName);

    /// <summary>A value the theme changed, on a part nobody had touched, is still the template's: the baseline follows it (ADR-0059).</summary>
    private protected override void OnThemeChangeCompleted()
    {
        if (_titleBarBaseline == null || _valuesBeforeThemeChange is not { } before || ReadTitleBarValues() is not { } now)
        {
            return;
        }

        var recorded = _titleBarBaseline.Values;
        _titleBarBaseline = _titleBarBaseline with
        {
            Values = new TitleBarValues(
                Follow(recorded.TitleTextVisibility, before.TitleTextVisibility, now.TitleTextVisibility),
                Follow(recorded.TextAlignment, before.TextAlignment, now.TextAlignment),
                Follow(recorded.FontSize, before.FontSize, now.FontSize),
                Follow(recorded.AllowsInlineFormatting, before.AllowsInlineFormatting, now.AllowsInlineFormatting),
                Follow(recorded.CloseButtonVisibility, before.CloseButtonVisibility, now.CloseButtonVisibility),
                Follow(recorded.CloseButtonContent, before.CloseButtonContent, now.CloseButtonContent),
                Follow(recorded.CloseButtonCommand, before.CloseButtonCommand, now.CloseButtonCommand),
                Follow(recorded.CloseButtonCommandName, before.CloseButtonCommandName, now.CloseButtonCommandName))
        };
    }

    private static T Follow<T>(T recorded, T before, T now)
        => EqualityComparer<T>.Default.Equals(before, recorded) ? now : recorded;

    private void CarryTitleBarToNewParts(string previousTitle, MGDockPanel previousTitleBar, MGTextBlock previousTitleText, MGButton previousCloseButton)
    {
        if (TitleBarElement == null || TitleBarTextBlockElement == null || CloseButtonElement == null)
        {
            return;
        }

        var previous = _titleBarBaseline;
        if (previous != null && ReferenceEquals(previous.TitleBar, TitleBarElement) && ReferenceEquals(previous.TitleText, TitleBarTextBlockElement)
            && ReferenceEquals(previous.CloseButton, CloseButtonElement))
        {
            return;
        }

        _titleBarBaseline = new(TitleBarElement, TitleBarElement.Children.ToArray(), TitleBarTextBlockElement, CloseButtonElement,
            ReadTitleBarValues().Value);

        if (previous == null)
        {
            return;
        }

        if (previousTitle != null && !ReferenceEquals(previousTitleText, TitleBarTextBlockElement))
        {
            _TitleText = previousTitle;
            TitleBarTextBlockElement.Text = previousTitle;
        }

        if (previousTitleText != null && ReferenceEquals(previousTitleText, previous.TitleText) && !ReferenceEquals(previousTitleText, TitleBarTextBlockElement))
        {
            if (previousTitleText.Visibility != previous.Values.TitleTextVisibility)
            {
                TitleBarTextBlockElement.Visibility = previousTitleText.Visibility;
            }

            if (previousTitleText.TextAlignment != previous.Values.TextAlignment)
            {
                TitleBarTextBlockElement.TextAlignment = previousTitleText.TextAlignment;
            }

            if (previousTitleText.FontSize != previous.Values.FontSize)
            {
                TitleBarTextBlockElement.FontSize = previousTitleText.FontSize;
            }

            if (previousTitleText.AllowsInlineFormatting != previous.Values.AllowsInlineFormatting)
            {
                TitleBarTextBlockElement.AllowsInlineFormatting = previousTitleText.AllowsInlineFormatting;
            }
        }

        if (previousCloseButton != null && ReferenceEquals(previousCloseButton, previous.CloseButton)
            && !ReferenceEquals(previousCloseButton, CloseButtonElement))
        {
            if (previousCloseButton.Visibility != previous.Values.CloseButtonVisibility)
            {
                CloseButtonElement.Visibility = previousCloseButton.Visibility;
            }

            var content = previousCloseButton.Content;
            if (!ReferenceEquals(content, previous.Values.CloseButtonContent))
            {
                previousCloseButton.SetContent(null as MGElement);
                CloseButtonElement.SetContent(content);
            }

            if (previousCloseButton.Command != previous.Values.CloseButtonCommand)
            {
                CloseButtonElement.Command = previousCloseButton.Command;
            }

            if (previousCloseButton.CommandName != previous.Values.CloseButtonCommandName)
            {
                CloseButtonElement.CommandName = previousCloseButton.CommandName;
            }
        }

        if (previousTitleBar != null && ReferenceEquals(previousTitleBar, previous.TitleBar) && !ReferenceEquals(previousTitleBar, TitleBarElement))
        {
            MoveAddedTitleBarContent(previousTitleBar, previous.Children);
        }
    }

    private void MoveAddedTitleBarContent(MGDockPanel previousTitleBar, MGElement[] templateChildren)
    {
        var added = previousTitleBar.Children.Where(x => !templateChildren.Contains(x)).ToList();
        if (added.Count == 0)
        {
            return;
        }

        using (previousTitleBar.AllowChangingContentTemporarily())
        using (TitleBarElement.AllowChangingContentTemporarily())
        {
            foreach (var child in added)
            {
                var dock = previousTitleBar.GetDock(child);
                previousTitleBar.TryRemoveChild(child);
                TitleBarElement.TryAddChild(child, dock);
            }
        }
    }

    /// <summary>The window closes on its own close button, whatever template provides <see cref="CloseButtonPartName"/> (ADR-0058).</summary>
    private void BindCloseButton(MGButton previous, MGButton current)
    {
        if (previous != null)
        {
            previous.OnLeftClicked -= OnCloseButtonClicked;
        }

        if (current != null)
        {
            current.OnLeftClicked -= OnCloseButtonClicked;
            current.OnLeftClicked += OnCloseButtonClicked;
        }
    }

    private void OnCloseButtonClicked(object sender, BaseMouseReleasedEventArgs e)
    {
        //  A command of the button that handled the click has decided what it does (the button runs it before this).
        if (!e.IsHandled)
        {
            e.SetHandledBy((MGButton)sender, false);
            TryCloseWindow();
        }
    }

    protected internal override void AttachControlTemplateStructure(MGControlTemplateStructure Structure)
    {
        BorderElement = Structure.Parts[BorderPartName] as MGBorder;
        TitleBarElement = Structure.Parts[TitleBarPartName] as MGDockPanel;
        TitleBarTextBlockElement = Structure.Parts[TitleBarTextPartName] as MGTextBlock;
        //  A new block has no text: written directly, since the TitleText setter would see the value as already set.
        if (_TitleText != null && TitleBarTextBlockElement != null)
        {
            TitleBarTextBlockElement.Text = _TitleText;
        }
        var previousCloseButton = CloseButtonElement;
        CloseButtonElement = Structure.Parts[CloseButtonPartName] as MGButton;
        BindCloseButton(previousCloseButton, CloseButtonElement);
        ResizeGripElement = Structure.Parts.TryGetValue(ResizeGripPartName, out var resizeGrip) ? resizeGrip as MGResizeGrip : null;

        var needsBorderNotifications = BorderComponent == null || !ReferenceEquals(BorderComponent.Element, BorderElement);
        EnsureComponentBinding(() => BorderComponent, value => BorderComponent = value, BorderElement, MGComponentBase.Create);
        if (needsBorderNotifications)
        {
            BorderElement.OnBorderBrushChanged += (sender, e) => { NotifyPropertyChanged(nameof(BorderBrush)); };
            BorderElement.OnBorderThicknessChanged += (sender, e) => { NotifyPropertyChanged(nameof(BorderThickness)); };
            BorderElement.OnCornerRadiusChanged += (sender, e) => { NotifyPropertyChanged(nameof(CornerRadius)); };
        }

        EnsureComponentBinding(() => TitleBarComponent, value => TitleBarComponent = value, TitleBarElement,
            element => new(element, true, false, true, true, false, false, false,
                (AvailableBounds, ComponentSize) => ApplyAlignment(AvailableBounds, HorizontalAlignment.Stretch, VerticalAlignment.Top, ComponentSize.Size)));

        EnsureComponentBinding(() => ResizeGripComponent, value => ResizeGripComponent = value, ResizeGripElement, MGComponentBase.Create);

        TitleBarElement.DrawBackgroundEnabled = false;
        TitleBarElement.CanChangeContent = false;
        IsTitleBarVisible = _IsTitleBarVisible;
        RefreshTitleBarLayoutParticipation();
        IsCloseButtonVisible = _IsCloseButtonVisible;
        IsUserResizable = _IsUserResizable;
    }

    /// <summary>True only while the exit currently playing is one that ends by REMOVING this window (ADR-0011 decision 6, Y7; narrowed in
    /// Y12): a close accepted by <see cref="TryCloseWindow"/>, or a removal deferred by <see cref="RemoveNestedWindow"/> (the combo box
    /// dropdown and the color picker popup close that way). The window still draws (with its internal enter/exit draw transform, if any)
    /// until it is removed. Note that this is
    /// NOT the same as "an exit is playing" -- a window fading out through a plain <see cref="Visibility"/> write (Y6) plays an exit too, but
    /// is not closing, and stays <see langword="false"/> here for the whole run; input suppression and occlusion
    /// (<see cref="OccludesUnscaledPosition"/>) key on that broader "exit is playing" state instead
    /// (<see cref="MGElement.IsPlayingEnterExitExit"/>), not on this property, so a window merely fading out is already non-interactive by the
    /// time this would matter. True as soon as <see cref="TryCloseWindow"/> accepts a deferred close, or <see cref="RemoveNestedWindow"/>
    /// defers a removal -- whether that starts a fresh exit or attaches to a <see cref="Visibility"/>-driven exit already playing -- and the
    /// window remains in whichever list holds it
    /// (<see cref="NestedWindows"/>, <see cref="ModalWindows"/>, <see cref="MGDesktop.Windows"/>) until the close finishes. False again the
    /// moment the close finishes, is cancelled, or the window is superseded (e.g. reopened mid-exit by <see cref="AddNestedWindow"/>) -- never
    /// left stuck raised. False for a window with no <see cref="EnterExit"/> exit, which closes exactly as before Y7.</summary>
    public bool IsClosing => IsPlayingRemovalBoundExit;

    /// <summary>Closes this window: guards on <see cref="CanCloseWindow"/> and the cancelable <see cref="WindowClosing"/> exactly as before
    /// Y7. Without an exit (<see cref="EnterExit"/> null, no <see cref="Animation.UIEnterExitSettings.HasExit"/>, or
    /// <see cref="SuppressWindowEnterExit"/>), the window is removed at once, unchanged from before Y7. With an exit: a second call while
    /// <see cref="IsClosing"/> is already true does nothing (returns false); otherwise keyboard focus leaves the window at once, its own
    /// nested windows are removed at once without their own exit (their animations are cancelled later, when this window's own removal
    /// notifies <see cref="MGDesktop.NotifyWindowClosed"/>, through <see cref="Animation.UIAnimationManager.CancelOwnedByWindow"/>'s ancestor
    /// rule). If no exit is playing yet, a fresh one starts; if a <see cref="Visibility"/>-driven exit (Y6) is already playing on this window,
    /// the close is attached to that SAME run instead of restarting or doubling it (Y12) -- either way, only once the run ends is the window
    /// actually removed -- <see cref="MGDesktop.NotifyWindowClosed"/> and <see cref="WindowClosed"/> following that removal, exactly as they
    /// did immediately before Y7.</summary>
    public bool TryCloseWindow()
    {
        if (!CanCloseWindow || IsClosing)
        {
            return false;
        }

        if ((ParentWindow != null && (ParentWindow.NestedWindows.Contains(this) || ParentWindow.ModalWindows.Contains(this)))
            || (ParentWindow == null && Desktop.Windows.Contains(this)))
        {
            if (WindowClosing != null)
            {
                CancelEventArgs ClosingArgs = new();
                WindowClosing.Invoke(this, ClosingArgs);
                if (ClosingArgs.Cancel)
                {
                    return false;
                }
            }

            void FinishClosing()
            {
                var IsClosed = false;
                if (ParentWindow != null && ParentWindow.ModalWindows.Contains(this))
                {
                    IsClosed = ParentWindow.RemoveModalWindow(this);
                }
                if (ParentWindow != null && ParentWindow.NestedWindows.Contains(this))
                {
                    //  Internal immediate path (not the public RemoveNestedWindow, which would itself defer to an exit): this
                    //  window's own exit, if any, has already ended by the time FinishClosing runs.
                    IsClosed = ParentWindow._NestedWindows.Remove(this);
                }
                else if (ParentWindow == null && Desktop.Windows.Contains(this))
                {
                    IsClosed = Desktop.Windows.Remove(this);
                }

                if (IsClosed)
                {
                    Desktop.NotifyWindowClosed(this);
                    WindowClosed?.Invoke(this, EventArgs.Empty);
                }
            }

            if (!SuppressWindowEnterExit && (IsPlayingEnterExitExit || HasEffectiveWindowExit))
            {
                //  Focus leaves at once (idempotent: MGDesktop.NotifyWindowClosed's later call to the same navigation method is a
                //  no-op once focus has already left), and this window's own nested windows are removed at once without their own
                //  exit -- a direct list removal, not the deferring public RemoveNestedWindow.
                Desktop.NavigationService.NotifyWindowClosed(this);
                foreach (var nested in _NestedWindows.ToList())
                {
                    _NestedWindows.Remove(nested);
                }

                if (IsPlayingEnterExitExit)
                {
                    //  A Visibility-driven exit (Y6) is already playing on this window: attach the close to it instead of
                    //  restarting or doubling the run (Y12), exactly like RemoveNestedWindow already does for the same situation
                    //  (Y7-R1 fix). This is also what flips IsClosing (IsPlayingRemovalBoundExit) to true from this point on.
                    AppendPendingExitCompletion(FinishClosing);
                }
                else
                {
                    TryPlayEnterExitExitForWindow(FinishClosing);
                }
                return true;
            }

            FinishClosing();
            return true;
        }

        return false;
    }

    public event EventHandler<CancelEventArgs> WindowClosing;
    public event EventHandler<EventArgs> WindowClosed;
    #endregion Close
    #endregion Title Bar

    #region RadioButton Groups
    private Dictionary<string, MGRadioButtonGroup> RadioButtonGroups { get; }
    public bool HasRadioButtonGroup(string Name) => RadioButtonGroups.ContainsKey(Name);
    public MGRadioButtonGroup GetOrCreateRadioButtonGroup(string Name)
    {
        if (RadioButtonGroups.TryGetValue(Name, out var ExistingGroup))
        {
            return ExistingGroup;
        }
        else
        {
            MGRadioButtonGroup NewGroup = new(this, Name);
            RadioButtonGroups.Add(Name, NewGroup);
            return NewGroup;
        }
    }
    #endregion RadioButton Groups

    #region Named ToolTips
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Dictionary<string, MGToolTip> _NamedToolTips { get; }
    /// <summary>This dictionary is commonly used by <see cref="MGTextBlock"/> to reference <see cref="MGToolTip"/>s by a string key value.<para/>
    /// See also:<br/><see cref="AddNamedToolTip(string, MGToolTip)"/><br/><see cref="RemoveNamedToolTip(string)"/><para/>
    /// EX: If you create an <see cref="MGTextBlock"/> and set its text to:
    /// <code>[ToolTip=ABC]This text has a ToolTip[/ToolTip] but this text doesn't</code>
    /// then the ToolTip with the name "ABC" will be shown when hovering over the substring "This text has a ToolTip"</summary>
    [Obsolete("Use Desktop.Resources.NamedToolTips (or Desktop.Resources.AddNamedToolTip) to register shared ToolTips at the desktop level.")]
    public IReadOnlyDictionary<string, MGToolTip> NamedToolTips => _NamedToolTips;

    [Obsolete("Use Desktop.Resources.AddNamedToolTip(name, tooltip) instead.")]
    public void AddNamedToolTip(string Name, MGToolTip ToolTip) => _NamedToolTips.Add(Name, ToolTip);
    [Obsolete("Use Desktop.Resources.RemoveNamedToolTip(name) instead.")]
    public void RemoveNamedToolTip(string Name) => _NamedToolTips.Remove(Name);

    /// <summary>Searches both the window-local <see cref="NamedToolTips"/> and the desktop <see cref="MGResources.NamedToolTips"/> for a tooltip with the given name.</summary>
    internal bool TryGetNamedToolTip(string Name, out MGToolTip ToolTip)
    {
        if (Name != null && _NamedToolTips.TryGetValue(Name, out ToolTip))
        {
            return true;
        }

        return GetResources().TryGetNamedToolTip(Name, out ToolTip);
    }
    #endregion Named ToolTips

    /// <summary>A <see cref="MouseHandler"/> that is updated just before <see cref="MGElement.MouseHandler"/> is updated.<para/>
    /// This allows subscribing to mouse events that can get handled just before the <see cref="MGWindow"/>'s input handling can occur.</summary>
    public MouseHandler WindowMouseHandler { get; }
    /// <summary>A <see cref="KeyboardHandler"/> owned by this <see cref="MGWindow"/> instance. Since <see cref="MGElement"/> only
    /// reports <see cref="IKeyboardHandlerHost.HasKeyboardFocus"/> as true when the desktop's
    /// <see cref="MGDesktop.FocusedKeyboardHandler"/> is this exact element, and a window itself never becomes the focused
    /// keyboard handler, this handler never receives <see cref="KeyboardHandler.Pressed"/>/<see cref="KeyboardHandler.Released"/>/
    /// <see cref="KeyboardHandler.KeyRepeat"/> - it is effectively inert.</summary>
    [Obsolete("WindowKeyboardHandler never receives events because an MGWindow never holds keyboard focus itself " +
              "(see MGElement's explicit IKeyboardHandlerHost.HasKeyboardFocus implementation). Use PreviewKeyboardHandler instead: it is " +
              "pumped every tick before this window's content children are updated, seeing the tick's keys whether keyboard focus is on the " +
              "window or on any descendant. Kept for source compatibility since external code may already subscribe to it.")]
    public KeyboardHandler WindowKeyboardHandler { get; }
    /// <summary>A window-scoped "preview" <see cref="KeyboardHandler"/>, pumped every Update tick
    /// BEFORE this window's content children are updated - the window-scoped equivalent of <see cref="MGDesktop.HighPriorityKeyboardHandler"/>.<para/>
    /// Because it is pumped before the children, a subscriber sees the tick's keys regardless of whether keyboard focus is on this
    /// window or on any descendant of it (e.g. a focused <see cref="MGTextBox"/>). This is a preview, not a fallback for keys left
    /// unconsumed by descendants - it never bubbles keys back up after the children have had a chance to handle them.<para/>
    /// A subscriber that must not steal text-entry keys should check <see cref="MGDesktop.FocusedKeyboardHandler"/> against
    /// <see cref="ITextEntryHost"/> (e.g. return early while it is an <see cref="ITextEntryHost"/>) before acting on a key.<para/>
    /// Replaces <see cref="WindowKeyboardHandler"/>, which never receives events.</summary>
    public KeyboardHandler PreviewKeyboardHandler { get; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _AllowsClickThrough = false;
    /// <summary>If true, mouse clicks overtop of this <see cref="MGWindow"/> that weren't handled by any child elements will remain unhandled,<br/>
    /// allowing content underneath this <see cref="MGWindow"/> to handle the mouse event.<para/>
    /// Default value: false<para/>
    /// This property is ignored if <see cref="IsModalWindow"/> is true.</summary>
    public bool AllowsClickThrough
    {
        get => _AllowsClickThrough;
        set
        {
            if (_AllowsClickThrough != value)
            {
                _AllowsClickThrough = value;
                NotifyPropertyChanged(nameof(AllowsClickThrough));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _ActivatesOnClick = true;
    /// <summary>If true, pressing the left mouse button inside this <see cref="MGWindow"/> brings it to the front
    /// (<see cref="MGDesktop.BringToFront(MGWindow)"/> / <see cref="MGWindow.BringToFront(MGWindow)"/>) and moves keyboard
    /// focus into it, resolved the same way as an existing focus resumption (<see cref="MGDesktop.ResolveAutoFocusTarget(MGElement, bool)"/>
    /// with <c>preferWindowDefault: false</c>): the last-focused element in this window, then <see cref="DefaultFocusElement"/>,
    /// then the first focusable element that is not an <see cref="ITextEntryHost"/> - falling back to the first focusable
    /// element of any kind only when every candidate is one, so a click on a window's empty body does not land in a text
    /// box while another control could take it (see Docs/decisions/0014-keyboard-focus-navigation-single-rule.md).
    /// If the click itself already focused an element (e.g. clicking a focusable control),
    /// that focus takes precedence. If resolution finds no valid target, the current focus is left unchanged.<para/>
    /// Has no effect while blocked by an active modal window or modal overlay (<see cref="MGDesktop.IsBlockedByModalOrOverlay(MGElement)"/>).<para/>
    /// Default value: true<para/>
    /// Popup-like <see cref="MGWindow"/> subtypes that own nested windows of their own (<see cref="MGContextMenu"/>, <see cref="MGToolTip"/>,
    /// the <see cref="MGComboBox{TItemType}"/> dropdown, <see cref="MGColorPickerPopup"/>) set this to false so that clicking
    /// inside them does not reorder their own nested windows.</summary>
    public bool ActivatesOnClick
    {
        get => _ActivatesOnClick;
        set
        {
            if (_ActivatesOnClick != value)
            {
                _ActivatesOnClick = value;
                NotifyPropertyChanged(nameof(ActivatesOnClick));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsDraggable = true;
    /// <summary>True if this <see cref="MGWindow"/> can be moved by dragging the title bar.<para/>
    /// Warning: You may need to set <see cref="IsTitleBarVisible"/> to true to utilize this feature.</summary>
    public bool IsDraggable
    {
        get => _IsDraggable;
        set
        {
            if (_IsDraggable != value)
            {
                _IsDraggable = value;
                NotifyPropertyChanged(nameof(IsDraggable));
            }
        }
    }

    #region Collapse
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _CollapseOnTitleBarDoubleClick;
    /// <summary>True if double-clicking the title bar (outside the close button) toggles <see cref="IsCollapsed"/>.<para/>
    /// Default value: false</summary>
    public bool CollapseOnTitleBarDoubleClick
    {
        get => _CollapseOnTitleBarDoubleClick;
        set
        {
            if (_CollapseOnTitleBarDoubleClick != value)
            {
                _CollapseOnTitleBarDoubleClick = value;
                NotifyPropertyChanged(nameof(CollapseOnTitleBarDoubleClick));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsCollapsed;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _IsCollapsePending;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _ExpandedWindowHeight;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _ExpandedIsUserResizable;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Visibility _ExpandedContentVisibility = Visibility.Visible;

    /// <summary>True while the window is shaded down to its title bar: the content is hidden, resizing is disabled and
    /// <see cref="WindowHeight"/> is reduced to the title bar height. Setting it back to false restores the previous height,
    /// content visibility and <see cref="IsUserResizable"/>.<para/>
    /// Requires <see cref="IsTitleBarVisible"/>. When the title bar has not been laid out yet, the collapse is applied on the next update.<para/>
    /// See also: <see cref="CollapseOnTitleBarDoubleClick"/></summary>
    public bool IsCollapsed
    {
        get => _IsCollapsed;
        set
        {
            if (_IsCollapsed == value)
            {
                return;
            }

            if (value)
            {
                if (!IsTitleBarVisible)
                {
                    return;
                }

                _ExpandedWindowHeight = WindowHeight;
                _ExpandedIsUserResizable = IsUserResizable;
                _ExpandedContentVisibility = Content?.Visibility ?? Visibility.Visible;
                _IsCollapsed = true;
                if (Content != null)
                {
                    Content.Visibility = Visibility.Collapsed;
                }
                IsUserResizable = false;
                _IsCollapsePending = !TryApplyCollapsedHeight();
            }
            else
            {
                _IsCollapsed = false;
                _IsCollapsePending = false;
                if (Content != null)
                {
                    Content.Visibility = _ExpandedContentVisibility;
                }
                IsUserResizable = _ExpandedIsUserResizable;
                WindowHeight = _ExpandedWindowHeight;
            }

            NotifyPropertyChanged(nameof(IsCollapsed));
        }
    }

    /// <summary>Shrinks the window to its title bar. Returns false when the title bar has no layout yet (retried on the next update).</summary>
    private bool TryApplyCollapsedHeight()
    {
        if (TitleBarElement == null || TitleBarElement.LayoutBounds.Height <= 0)
        {
            return false;
        }

        var collapsedHeight = TitleBarElement.LayoutBounds.Bottom - LayoutBounds.Top + BorderThickness.Bottom;
        if (collapsedHeight <= 0)
        {
            return false;
        }

        //Bypass the MinHeight clamp of the WindowHeight setter: a collapsed window is legitimately smaller than its MinHeight.
        if (_WindowHeight != collapsedHeight)
        {
            _WindowHeight = collapsedHeight;
            LayoutChanged(this, true);
            UpdateScaleTransforms();
            RecentSizeToContentSettings = null;
            NotifyPropertyChanged(nameof(WindowHeight));
        }

        return true;
    }

    public override void UpdateSelf(ElementUpdateArgs UA)
    {
        base.UpdateSelf(UA);
        if (_IsCollapsePending && _IsCollapsed)
        {
            _IsCollapsePending = !TryApplyCollapsedHeight();
        }
    }

    private void MakeCollapsible()
    {
        MouseHandler.LMBDoubleClickedInside += (sender, e) =>
        {
            if (!CollapseOnTitleBarDoubleClick || !IsTitleBarVisible || TitleBarElement == null)
            {
                return;
            }

            var LayoutSpacePosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
            if (TitleBarElement.LayoutBounds.ContainsInclusive(LayoutSpacePosition)
                && (CloseButtonElement == null || !CloseButtonElement.LayoutBounds.ContainsInclusive(LayoutSpacePosition)))
            {
                IsCollapsed = !IsCollapsed;
                e.SetHandledBy(this, false);
            }
        };
    }
    #endregion Collapse

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGTheme _Theme;
    /// <summary>Explicit theme of this window's resource scope. If null, the window inherits the theme of its parent scope (its owner window for
    /// nested windows and popups, otherwise the desktop) and follows that scope's theme changes.<para/>
    /// Default value: null<para/>
    /// See also:<br/><see cref="MGElement.GetTheme()"/><br/><see cref="MGDesktop.Theme"/></summary>
    public MGTheme Theme
    {
        get => _Theme;
        set
        {
            if (_Theme != value)
            {
                _Theme = value;
                var Resources = EnsureResourceScope(UIResourceScope.Window);
                if (value == null)
                {
                    Resources.ClearDefaultThemeOverride();
                }
                else
                {
                    Resources.DefaultTheme = value;
                }
                NotifyPropertyChanged(nameof(Theme));
            }
        }
    }

    private bool _IsTopmost;
    /// <summary>If true, this <see cref="MGWindow"/> will always be updated first (so that it has first-chance to receive and handle inputs)
    /// and drawn last (so that it appears overtop of all other <see cref="MGWindow"/>s).<para/>
    /// This property is only respected within the window's scope.<br/>
    /// If this window is topmost, but is also a nested window of a non-topmost window, it will only be on top of it's siblings (the other nested windows of its parent)<para/>
    /// If multiple windows are topmost, their draw/update priority depends on their index in <see cref="MGDesktop.Windows"/> and <see cref="NestedWindows"/><para/>
    /// <see cref="ModalWindow"/>s will still take priority even over topmost windows.</summary>
    public bool IsTopmost
    {
        get => _IsTopmost;
        set
        {
            if (_IsTopmost != value)
            {
                _IsTopmost = value;
                NotifyPropertyChanged(nameof(IsTopmost));
            }
        }
    }

    private MGElement PressedElementAtBeginUpdate { get; set; }
    private MGElement HoveredElementAtBeginUpdate { get; set; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGElement _PressedElement;
    /// <summary>The inner-most element of the visual tree that the mouse was hovering at the moment that the left mouse button was pressed.<br/>
    /// Null if the left mouse button is currently released or the mouse wasn't hovering an element when the button was pressed down.<para/>
    /// See also: <see cref="HoveredElement"/>, <see cref="PressedElementChanged"/></summary>
    public MGElement PressedElement
    {
        get => _PressedElement;
        private set
        {
            if (_PressedElement != value)
            {
                _PressedElement = value;
                NotifyPropertyChanged(nameof(PressedElement));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGElement _HoveredElement;
    /// <summary>The inner-most element of the visual tree that the mouse is currently hovering, if any.<para/>
    /// If the mouse is hovering several sibling elements (such as children of an <see cref="MGOverlayPanel"/>, or elements placed inside the same cell of an <see cref="MGGrid"/>)<br/>
    /// then this property prioritizes the topmost element.<para/>
    /// See also: <see cref="PressedElement"/>, <see cref="HoveredElementChanged"/></summary>
    public MGElement HoveredElement
    {
        get => _HoveredElement;
        private set
        {
            if (_HoveredElement != value)
            {
                _HoveredElement = value;
                NotifyPropertyChanged(nameof(HoveredElement));
            }
        }
    }

    /// <summary>Invoked after <see cref="PressedElement"/> changes, but is intentionally deferred until the end of the current update tick so that <see cref="MGElement.VisualState"/> 
    /// values are properly synced with the <see cref="PressedElement"/></summary>
    public event EventHandler<EventArgs<MGElement>> PressedElementChanged;
    /// <summary>Invoked after <see cref="HoveredElement"/> changes, but is intentionally deferred until the end of the current update tick so that <see cref="MGElement.VisualState"/> 
    /// values are properly synced with the <see cref="HoveredElement"/></summary>
    public event EventHandler<EventArgs<MGElement>> HoveredElementChanged;

    internal bool InvalidatePressedAndHoveredElements { get; set; } = false;

    /// <summary>Set by <see cref="MGDesktop.Update"/> (or a nested window's parent) before each <see cref="Update(ElementUpdateArgs)"/> call.<para/>
    /// True if a higher z-order window is currently visually occluding this window at the current mouse position (mirrors the desktop's
    /// existing tooltip-occlusion check, generalized to <see cref="HoveredElement"/>/<see cref="PressedElement"/> per the 2026-09-02 cross-window
    /// hover occlusion decision - option (b), documented in Docs/input-architecture.md). While true, this window must not light up <see cref="HoveredElement"/>/
    /// <see cref="PressedElement"/> for the occluded position, EXCEPT while this window already owns an active mouse-drag capture, which must
    /// keep following its owner regardless of occlusion.</summary>
    internal bool IsOccludedAtMousePos { get; set; }

    //  Occlusion transitions: HoveredElement is only recomputed on mouse movement / layout changes, so when an occluder (higher desktop
    //  window or nested window) stops covering the mouse position without the mouse moving (e.g. a dropdown closed by clicking an item),
    //  the null forced during the occlusion must be refreshed exactly once.
    private bool _WasOccludedAtMousePos;
    private bool _WasOccludedByNestedWindowAtMousePos;
    private bool _RefreshHoveredElementAfterNestedOcclusion;

    /// <summary>Z-order-aware occlusion test used by <see cref="MGElement"/>'s mouse hit-test (<c>IMouseViewport.IsInside</c>): true if the given
    /// unscaled screen position is covered by a window drawn over this window's content - its own <see cref="ModalWindow"/> or
    /// <see cref="NestedWindows"/>, sibling nested windows drawn above it, higher desktop windows, or the active context menu.
    /// Click-through and hidden windows never occlude. The test is position-dependent (not merely "the mouse is over an occluder")
    /// so that Entered/Exited transitions are detected at the occluder's edge.</summary>
    internal bool IsUnscaledPositionOccluded(Vector2 UnscaledScreenPosition)
    {
        if (ModalWindow != null && ModalWindow.OccludesUnscaledPosition(UnscaledScreenPosition))
        {
            return true;
        }

        for (var i = 0; i < _NestedWindows.Count; i++)
        {
            if (_NestedWindows[i].OccludesUnscaledPosition(UnscaledScreenPosition))
            {
                return true;
            }
        }

        return IsUnscaledPositionOccludedFromAbove(UnscaledScreenPosition);
    }

    /// <summary>True if this window itself covers the position: visible, not click-through, not playing its exit
    /// (<see cref="MGElement.IsPlayingEnterExitExit"/>, ADR-0011 decision 6, Y7 -- an exiting window occludes nothing, so a click on its area
    /// reaches the element below and it no longer suppresses its parent's hover -- keyed on ANY exit, not only the narrower
    /// <see cref="IsClosing"/>, Y12: a window fading out through a plain <see cref="Visibility"/> write stops occluding just the same), and its
    /// bounds contain the position.</summary>
    internal bool OccludesUnscaledPosition(Vector2 UnscaledScreenPosition)
        => Visibility == Visibility.Visible && !AllowsClickThrough && !IsPlayingEnterExitExit && ActualLayoutBounds.ContainsInclusive(UnscaledScreenPosition);

    /// <summary>Occlusion by windows outside this window's own popup stack: for a nested window, the parent's modal window and the sibling
    /// nested windows drawn above it, then recursively the parent's own occluders; for a root window, the desktop windows drawn above it.
    /// Auxiliary windows that are not part of their parent's <see cref="NestedWindows"/> (modal window, tooltip, context menu) are drawn
    /// above that stack, so only the parent's external occluders apply to them.</summary>
    private bool IsUnscaledPositionOccludedFromAbove(Vector2 UnscaledScreenPosition)
        => IsUnscaledPositionOccludedFromAbove(UnscaledScreenPosition, this);

    /// <param name="Origin">The window whose content is being hit-tested: this window, or an auxiliary descendant (context menu, submenu,
    /// tooltip) that delegated to its parent chain. Carried up the recursion so that the desktop never treats the active context menu as an
    /// occluder of its own content.</param>
    private bool IsUnscaledPositionOccludedFromAbove(Vector2 UnscaledScreenPosition, MGWindow Origin)
    {
        if (ParentWindow == null)
        {
            return Desktop.IsUnscaledPositionOccludedAbove(this, Origin, UnscaledScreenPosition);
        }

        var Siblings = ParentWindow.NestedWindows;
        var MyIndex = -1;
        for (var i = 0; i < Siblings.Count; i++)
        {
            if (Siblings[i] == this)
            {
                MyIndex = i;
                break;
            }
        }

        if (MyIndex >= 0)
        {
            if (ParentWindow.ModalWindow != null && ParentWindow.ModalWindow.OccludesUnscaledPosition(UnscaledScreenPosition))
            {
                return true;
            }

            for (var i = 0; i < Siblings.Count; i++)
            {
                var Sibling = Siblings[i];
                if (Sibling != this && IsDrawnAbove(Sibling, i, this, MyIndex) && Sibling.OccludesUnscaledPosition(UnscaledScreenPosition))
                {
                    return true;
                }
            }
        }

        return ParentWindow.IsUnscaledPositionOccludedFromAbove(UnscaledScreenPosition, Origin);
    }

    /// <summary>Draw order within one window list (desktop windows or one parent's nested windows): topmost windows are drawn over
    /// non-topmost ones; within the same group, later list entries are drawn later, i.e. above.</summary>
    internal static bool IsDrawnAbove(MGWindow Candidate, int CandidateIndex, MGWindow Reference, int ReferenceIndex)
        => Candidate.IsTopmost != Reference.IsTopmost ? Candidate.IsTopmost : CandidateIndex > ReferenceIndex;

    /// <summary>If true, this <see cref="MGWindow"/>'s layout will be recomputed at the start of the next update tick.</summary>
    public bool QueueLayoutRefresh { get; set; }

    internal MGElement GetActiveMouseDragCaptureOwner()
    {
        if (MouseHandler?.Tracker.CurrentState.LeftButton != Microsoft.Xna.Framework.Input.ButtonState.Pressed)
        {
            return null;
        }

        var current = PressedElement;
        while (current != null)
        {
            if (current is IActiveMouseDragCapture capture && capture.IsActiveMouseDragCapture)
            {
                return current;
            }

            current = current.Parent;
        }

        return null;
    }

    private bool HasActiveMouseDragCapture() => GetActiveMouseDragCaptureOwner() != null;

    #region Data Context
    private object _WindowDataContext;
    /// <summary>The default <see cref="MGElement.DataContext"/> for all elements that do not explicitly define a <see cref="MGElement.DataContextOverride"/>.<para/>
    /// If not specified, this value is automatically inherited from the <see cref="MGElement.ParentWindow"/> if there is one.</summary>
    public object WindowDataContext
    {
        get => _WindowDataContext ?? ParentWindow?.WindowDataContext;
        set
        {
            if (_WindowDataContext != value)
            {
                _WindowDataContext = value;
                NotifyPropertyChanged(nameof(WindowDataContext));
                NotifyPropertyChanged(nameof(DataContextOverride));
                NotifyPropertyChanged(nameof(DataContext));
                InvokeWindowDataContextChanged();
                InvokeDataContextChanged();
                //  Changing the DataContext may have changed the sizes of elements on this window, so attempt to resize the window to its contents
                //RevalidateSizeToContent(false);
            }
        }
    }

    public override object DataContextOverride
    { 
        get => WindowDataContext;
        set => WindowDataContext = value;
    }

    public event EventHandler<object> WindowDataContextChanged;

    /// <summary>The elements created for this window, itself first, and the windows whose <see cref="MGElement.ParentWindow"/> it is. Weak, because an element may be dropped long before
    /// its window (ADR-0050).</summary>
    private readonly WeakElementList<MGElement> _FollowingElements = new();

    /// <summary>The number of entries of the elements that follow this window, those collected but not dropped yet included.</summary>
    internal int FollowingElementEntryCount => _FollowingElements.EntryCount;

    /// <summary>Makes <paramref name="Element"/> receive the notifications of this window (see <see cref="MGElement.OnWindowDataContextChanged"/> and the next methods) for as long as it lives.</summary>
    internal void AddFollowingElement(MGElement Element) => _FollowingElements.Add(Element);

    private void InvokeWindowDataContextChanged()
    {
        foreach (var Element in _FollowingElements)
        {
            Element.OnWindowDataContextChanged(this);
        }

        WindowDataContextChanged?.Invoke(this, WindowDataContext);
    }

    /// <summary>True from the construction of a nested window until it closes: it then inherits the changes of its parent's <see cref="WindowDataContext"/>.</summary>
    private bool _FollowsParentDataContext;

    internal override void OnWindowDataContextChanged(MGWindow Source)
    {
        if (Source == this)
        {
            base.OnWindowDataContextChanged(Source);
        }
        //  Nested windows inherit their WindowDataContext from the parent if they don't have their own explicit value
        else if (_FollowsParentDataContext && _WindowDataContext == null)
        {
            NotifyPropertyChanged(nameof(WindowDataContext));
            NotifyPropertyChanged(nameof(DataContextOverride));
            NotifyPropertyChanged(nameof(DataContext));
            InvokeWindowDataContextChanged();
            RevalidateSizeToContent(false);
        }
    }

    internal override void OnWindowMoved(MGWindow Source, Point Offset)
    {
        if (Source == this)
        {
            base.OnWindowMoved(Source, Offset);
        }
    }

    private void RevalidateSizeToContent(bool UpdateImmediately)
    {
        if (RecentSizeToContentSettings.HasValue)
        {
            ApplySizeToContent(RecentSizeToContentSettings.Value.Type, RecentSizeToContentSettings.Value.MinWidth, RecentSizeToContentSettings.Value.MinHeight,
                RecentSizeToContentSettings.Value.MaxWidth, RecentSizeToContentSettings.Value.MaxHeight, UpdateImmediately);
        }
    }
    #endregion Data Context

    #region Constructors
    /// <summary>Initializes a root-level window.</summary>
    public MGWindow(MGDesktop Desktop, int Left, int Top, int Width, int Height, MGTheme Theme = null)
        : this(Desktop, Theme, null, MGElementType.Window, Left, Top, Width, Height)
    {

    }

    /// <summary>Initializes a nested window (such as a popup). You should still call <see cref="AddNestedWindow(MGWindow)"/> (or set <see cref="ModalWindow"/>) afterwards.</summary>
    public MGWindow(MGWindow Window, int Left, int Top, int Width, int Height, MGTheme Theme = null)
        : this(Window.Desktop, Theme, Window, MGElementType.Window, Left, Top, Width, Height)
    {
        if (Window == null)
        {
            throw new ArgumentNullException(nameof(Window));
        }
    }

    /// <exception cref="InvalidOperationException">Thrown if you attempt to change <see cref="MGElement.HorizontalAlignment"/> or <see cref="MGElement.VerticalAlignment"/> on this <see cref="MGWindow"/></exception>
    protected MGWindow(MGDesktop Desktop, MGTheme WindowTheme, MGWindow ParentWindow, MGElementType ElementType, int Left, int Top, int Width, int Height)
        : base(Desktop, WindowTheme, ParentWindow, ElementType)
    {
        if (ParentWindow == null && !WindowElementTypes.Contains(ElementType))
        {
            throw new InvalidOperationException($"All {nameof(MGElement)}s must either belong to an {nameof(MGWindow)} or be a root-level {nameof(MGWindow)} instance.");
        }

        using (BeginInitializing())
        {
            this.Desktop = Desktop ?? throw new ArgumentNullException(nameof(Desktop));
            _ = EnsureResourceScope(UIResourceScope.Window);
            Theme = WindowTheme;

            var ActualTheme = GetTheme();

            WindowMouseHandler = InputTracker.Mouse.CreateHandler(this, null);
#pragma warning disable CS0618 // WindowKeyboardHandler is [Obsolete]; MGWindow itself must still create/pump it unchanged for source compatibility with existing subscribers.
            WindowKeyboardHandler = InputTracker.Keyboard.CreateHandler(this, null);
#pragma warning restore CS0618
            //  Owned by a dedicated host (not `this`) that keeps IKeyboardHandlerHost.HasKeyboardFocus's default (always true) -
            //  see WindowPreviewKeyboardHandlerHost - so this handler sees every key of the tick regardless of desktop focus.
            PreviewKeyboardHandler = InputTracker.Keyboard.CreateHandler(new WindowPreviewKeyboardHandlerHost(), null);
            MouseHandler.DragStartCondition = DragStartCondition.Both;

            RadioButtonGroups = new();
            _ModalWindows = new();
            _NestedWindows = new();
            _NamedToolTips = new();

            this.Left = Left;
            PreviousLeft = Left;
            this.Top = Top;
            PreviousTop = Top;

            WindowWidth = Width;
            PreviousWidth = Width;
            WindowHeight = Height;
            PreviousHeight = Height;

            MinWidth = 50;
            SetMinHeight(50, UIValueResolutionSource.Default(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            MaxWidth = 4000;
            MaxHeight = 2000;

            _IsUserResizable = true;
            _IsTitleBarVisible = true;
            _IsCloseButtonVisible = true;
            DefaultControlTemplateName = MGControlTemplateCatalog.WindowTemplateName;
            TitleText = null;
            IsTitleBarVisible = true;
            IsCloseButtonVisible = true;
            IsUserResizable = true;

            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;

            OnHorizontalAlignmentChanged += (sender, e) =>
            {
                if (ElementType == MGElementType.Window && e.NewValue != HorizontalAlignment.Stretch)
                {
                    var Error = $"The {nameof(HorizontalAlignment)} of a root-level window element must always be set to: " +
                                $"{nameof(HorizontalAlignment)}.{nameof(HorizontalAlignment.Stretch)}";
                    throw new InvalidOperationException(Error);
                }
            };
            OnVerticalAlignmentChanged += (sender, e) =>
            {
                if (ElementType == MGElementType.Window && e.NewValue != VerticalAlignment.Stretch)
                {
                    var Error = $"The {nameof(VerticalAlignment)} of a root-level window element must always be set to: " +
                                $"{nameof(VerticalAlignment)}.{nameof(VerticalAlignment.Stretch)}";
                    throw new InvalidOperationException(Error);
                }
            };

            ElementsByName = new();
            OnDirectOrNestedContentAdded += Element_Added;
            OnDirectOrNestedContentRemoved += Element_Removed;

            //  Ensure all mouse events that haven't already been handled by a child element of this window are handled, so that the mouse events won't fall-through to underneath this window
            //  ADR-0011 decision 6 (Y7): an exiting window (IsPlayingEnterExitExit -- ANY exit, not only the narrower IsClosing, Y12) never
            //  consumes a mouse event over its own bounds, so a click on a closing non-modal window's area, OR one merely fading out through a
            //  plain Visibility write, reaches the element below it -- even while it is still IsModalWindow, since a click INSIDE such a window
            //  is not meaningfully interactive either. Outside-of-bounds handling (below) is untouched: a closing modal must keep blocking its
            //  parent until it is actually removed (HasModalWindow is unaffected by IsPlayingEnterExitExit).
            MouseHandler.PressedInside += (sender, e) =>
            {
                if (!IsPlayingEnterExitExit && (!AllowsClickThrough || IsModalWindow))
                {
                    e.SetHandledBy(this, false);
                }
            };
            MouseHandler.ReleasedInside += (sender, e) =>
            {
                if (!IsPlayingEnterExitExit && (!AllowsClickThrough || IsModalWindow))
                {
                    e.SetHandledBy(this, false);
                }
            };
            MouseHandler.DragStart += (sender, e) =>
            {
                if (!IsPlayingEnterExitExit && (!AllowsClickThrough || IsModalWindow))
                {
                    e.SetHandledBy(this, false);
                }
            };
            MouseHandler.Scrolled += (sender, e) =>
            {
                if (!IsPlayingEnterExitExit && (!AllowsClickThrough || IsModalWindow))
                {
                    e.SetHandledBy(this, false);
                }
            };
            MouseHandler.PressedOutside += (sender, e) =>
            {
                if (IsModalWindow)
                {
                    e.SetHandledBy(this, false);
                }
            };
            MouseHandler.ReleasedOutside += (sender, e) =>
            {
                if (IsModalWindow)
                {
                    e.SetHandledBy(this, false);
                }
            };
            MouseHandler.DragStartOutside += (sender, e) =>
            {
                if (IsModalWindow)
                {
                    e.SetHandledBy(this, false);
                }
            };

            //  Window activation on click (decision utilisateur, Docs/input-window-activation-design.md section 3.a):
            //  bring this window to front and move keyboard focus into it, guarded by the existing modal guard so it
            //  stays inert behind an active modal window / modal overlay. Cross-window occlusion is already handled
            //  upstream: a press over a point occluded by a higher window is consumed by that higher window's own
            //  catch-all handlers above (e.SetHandledBy) before this window's MouseHandler ever sees it, so this
            //  handler naturally never fires for an occluded press - no extra IsOccludedAtMousePos check is needed here.
            MouseHandler.LMBPressedInside += (sender, e) =>
            {
                if (!ActivatesOnClick || Desktop.IsBlockedByModalOrOverlay(this) || IsPlayingEnterExitExit)
                {
                    return;
                }

                if (ParentWindow != null)
                {
                    ParentWindow.BringToFront(this);
                }
                else
                {
                    Desktop.BringToFront(this);
                }

                //  If the click itself already focused an element (e.g. a focusable control was clicked, queuing its
                //  own focus via MGElement.IsFocusable's auto-focus-on-click, which already ran since content children
                //  are updated before this window's own MouseHandler), that focus wins over the resolved target below.
                if (Desktop.QueuedFocusedKeyboardHandler == null)
                {
                    var autoFocusTarget = Desktop.ResolveAutoFocusTarget(this, false);
                    autoFocusTarget?.Focus(KeyboardFocusSource.Pointer);
                }
            };

            if (ParentWindow != null)
            {
                _FollowsParentDataContext = true;
                ParentWindow.AddFollowingElement(this);
                WindowClosed += (_, __) => _FollowsParentDataContext = false;
            }

            MakeDraggable();
            MakeCollapsible();
        }
    }
    #endregion Constructors

    #region End of draw of the submenus
    //  The context menus created in this window draw their active submenu at the end of this window's draw, over its content. They used to subscribe to OnEndDraw of this window for it,
    //  which made every draw of the window build the event arguments; the window now draws them from the hook that runs just before OnEndDraw (so, as before, before the subscribers
    //  that came after the menus). The menus are referenced weakly: a dropped menu is not kept for as long as the window (ADR-0050).
    private WeakElementList<MGContextMenu> _EndDrawSubmenuHosts;

    internal void AddEndDrawSubmenuHost(MGContextMenu menu) => (_EndDrawSubmenuHosts ??= new()).Add(menu);

    internal override void EndDrawInternal(ElementDrawArgs DA)
    {
        var hosts = _EndDrawSubmenuHosts;
        if (hosts != null)
        {
            foreach (var host in hosts)
            {
                host.DrawActiveSubmenus(DA);
            }
        }
    }
    #endregion End of draw of the submenus

    #region Layout between update and draw
    /// <summary>True when <see cref="ValidateLayout"/> laid this window out since its last update: that update then computes its hovered
    /// element again, as it does after a layout of its own.</summary>
    internal bool LaidOutSinceLastUpdate { get; private set; }

    /// <summary>True when the last update tested the hovered element on bounds that a layout had made out of date (ADR-0044): the elements' bounds are
    /// written by their own update, after the layout, so the next update tests the hovered element again on the bounds of the new layout.</summary>
    private bool _RefreshHoveredElementAfterLayout;

    /// <summary>Validates this window's size and position, then lays it out if its layout is invalid. Returns whether it was laid out.</summary>
    private bool ValidateOwnLayout()
    {
        ValidateWindowSizeAndPosition();

        if (IsLayoutValid && !QueueLayoutRefresh)
        {
            return false;
        }

        QueueLayoutRefresh = false;
        if (RecentSizeToContentSettings.HasValue)
        {
            RevalidateSizeToContent(true);
        }
        else
        {
            UpdateLayout(new(this.Left, this.Top, WindowWidth, WindowHeight));
        }

        return true;
    }

    /// <summary>
    /// Lays out this window, its modal window and its nested windows when their layout is invalid, as their next update would, without
    /// processing any input (see <see cref="MGDesktop.ValidateLayout"/>). A window laid out here computes its hovered element again at its
    /// next update, as one laid out by that update does.
    /// </summary>
    internal void ValidateLayout()
    {
        if (ValidateOwnLayout())
        {
            LaidOutSinceLastUpdate = true;
        }

        ModalWindow?.ValidateLayout();
        for (var i = 0; i < _NestedWindows.Count; i++)
        {
            _NestedWindows[i].ValidateLayout();
        }
    }
    #endregion Layout between update and draw

    #region Update hooks
    //  What this window used to do in handlers it subscribed to its own update events (an event subscription makes every Update create an
    //  ElementUpdateEventArgs): the same code, at the same point of Update, still before the handlers other code subscribed.
    internal override void BeginUpdateInternal(ElementUpdateArgs UA)
    {
        PressedElementAtBeginUpdate = PressedElement;
        HoveredElementAtBeginUpdate = HoveredElement;

        var hasActiveDragCapture = HasActiveMouseDragCapture();
        var suppressHoveredElementUpdate = !MouseHandler.Tracker.MouseLeftButtonReleasedRecently && hasActiveDragCapture;
        var occlusionEnded = (_WasOccludedAtMousePos && !IsOccludedAtMousePos) || _RefreshHoveredElementAfterNestedOcclusion;
        _WasOccludedAtMousePos = IsOccludedAtMousePos;
        _RefreshHoveredElementAfterNestedOcclusion = false;
        //  A layout done by ValidateLayout since the last update counts as a layout of this update: the hovered element is computed again.
        var laidOutBetweenUpdates = LaidOutSinceLastUpdate;
        LaidOutSinceLastUpdate = false;
        //  A layout done by the last update, or before it by ValidateLayout, moved the elements after that update had tested the hovered element on their
        //  former bounds: the test is done again now, on the bounds the elements' update wrote after the layout (ADR-0044).
        var refreshAfterLayout = _RefreshHoveredElementAfterLayout;
        var shouldUpdateHoveredElement = !suppressHoveredElementUpdate
                                         && (MouseHandler.Tracker.MouseMovedRecently || !IsLayoutValid || QueueLayoutRefresh || laidOutBetweenUpdates || refreshAfterLayout
                                             || InvalidatePressedAndHoveredElements || occlusionEnded);

        bool laidOut;
        using (UIPerformanceProbe.BeginDesktopPhase("Window.ValidateAndLayout"))
        {
            laidOut = ValidateOwnLayout();
        }

        //  The test below reads the bounds of the last update: after a layout, they are out of date until this update's elements write them again.
        _RefreshHoveredElementAfterLayout = laidOut || laidOutBetweenUpdates;

        if (shouldUpdateHoveredElement)
        {
            using (UIPerformanceProbe.BeginDesktopPhase("Window.HoveredElement"))
            {
                HoveredElement = GetTopmostHoveredElement(UA);
            }
        }

        //  Cross-window hover occlusion (option b, decision utilisateur 2026-09-02, documented in Docs/input-architecture.md "Fenetres superposees"):
        //  a window that is visually covered by a higher window at the current mouse position must not light up HoveredElement,
        //  unless it already owns an active mouse-drag capture, which must keep following its owner regardless of occlusion.
        if (IsOccludedAtMousePos && !hasActiveDragCapture)
        {
            HoveredElement = null;
        }

        using (UIPerformanceProbe.BeginDesktopPhase("Window.PressedElement"))
        {
            if (MouseHandler.Tracker.MouseLeftButtonPressedRecently)
            {
                //  Same occlusion rule as HoveredElement above: a brand-new press over an occluded window must not light up PressedElement.
                //  An already-in-progress drag is untouched here since this branch only runs on the exact press tick.
                PressedElement = IsOccludedAtMousePos ? null : GetTopmostHoveredElement(UA);
            }
            else if (MouseHandler.Tracker.MouseLeftButtonReleasedRecently)
            {
                PressedElement = null;
            }
        }
    }

    internal override void BeginUpdateContentsInternal(ElementUpdateArgs UA)
    {
        var UpdateArgs = UA.ChangeOffset(Origin);

        //  Pumped here, before this window's content children are updated below (OnBeginUpdateContents fires
        //  before UpdateContents, see MGElement.Update), so a subscriber genuinely previews the tick's keys
        //  regardless of whether keyboard focus is on this window or on any descendant (e.g. a focused MGTextBox).
        using (UIPerformanceProbe.BeginDesktopPhase("Window.PreviewKeyboardHandler"))
        {
            PreviewKeyboardHandler.ManualUpdate();
        }

        using (UIPerformanceProbe.BeginDesktopPhase("Window.NestedWindows"))
        {
            //  ModalWindow is intentionally updated BEFORE NestedWindows so that it can mark mouse/keyboard
            //  events as handled first. Since event args are shared objects, once ModalWindow sets IsHandled=true,
            //  the subsequent NestedWindow updates will see the event as already handled and skip processing it.
            //  This ensures the ModalWindow effectively blocks all input to NestedWindows.
            //  For nested ModalWindows (e.g., a NestedWindow that itself has a ModalWindow), the recursive
            //  call to Nested.Update() will apply the same ordering inside each nested window.
            ModalWindow?.Update(UpdateArgs);

            //  Track ToolTip occlusion for nested windows, mirroring the logic in MGDesktop.Update().
            //  When a nested window is being hovered, windows beneath it should not be able to override the active ToolTip.
            var isNestedWindowOccludedAtMousePos = ModalWindow != null && ModalWindow.VisualState.IsPressedOrHovered;
            //  The walk goes over a copy of the nested windows, in a list kept between frames (a nested Update of this same window takes its own).
            var ownsNestedUpdateOrderBuffer = !_IsNestedUpdateOrderBufferInUse;
            List<MGWindow> nestedUpdateOrder = ownsNestedUpdateOrderBuffer ? _NestedUpdateOrderBuffer : new List<MGWindow>(_NestedWindows.Count);
            _IsNestedUpdateOrderBufferInUse = true;
            try
            {
                MGDesktop.FillUpdateOrder(_NestedWindows, nestedUpdateOrder);
                for (var i = 0; i < nestedUpdateOrder.Count; i++)
                {
                    var Nested = nestedUpdateOrder[i];
                    var previousQueuedToolTip = GetDesktop().QueuedToolTip;
                    Nested.Update(UpdateArgs);
                    //  If a higher-priority nested window is occluding the mouse, prevent this window from overriding the ToolTip
                    if (isNestedWindowOccludedAtMousePos)
                    {
                        GetDesktop().QueuedToolTip = previousQueuedToolTip;
                    }
                    else if (Nested.VisualState.IsPressedOrHovered && !Nested.AllowsClickThrough && !Nested.IsPlayingEnterExitExit)
                    {
                        //  ADR-0011 decision 6 (Y7): a nested window playing its exit (ANY exit, not only the narrower IsClosing,
                        //  Y12) no longer suppresses this window's own hover, even though it is still geometrically hovered
                        //  (Nested.Update above still runs it).
                        isNestedWindowOccludedAtMousePos = true;
                    }
                }
            }
            finally
            {
                if (ownsNestedUpdateOrderBuffer)
                {
                    nestedUpdateOrder.Clear();
                    _IsNestedUpdateOrderBufferInUse = false;
                }
            }

            //  Nested-window occlusion of this window's own content (same rule as the desktop's cross-window occlusion, option b,
            //  documented in Docs/input-architecture.md "Fenetres superposees"): when the modal window or a non-click-through nested window (e.g. a ComboBox dropdown)
            //  is hovered at the mouse position, the content beneath it must not light up HoveredElement/PressedElement - unless this
            //  window already owns an active mouse-drag capture, which keeps following its owner. This runs before UpdateContents,
            //  so the children see the suppressed state on this same tick.
            if (isNestedWindowOccludedAtMousePos && !HasActiveMouseDragCapture())
            {
                HoveredElement = null;
                if (MouseHandler.Tracker.MouseLeftButtonPressedRecently)
                {
                    PressedElement = null;
                }
            }

            //  Once the nested occluder is gone, HoveredElement must be recomputed on the next tick even if the mouse did not move.
            if (_WasOccludedByNestedWindowAtMousePos && !isNestedWindowOccludedAtMousePos)
            {
                _RefreshHoveredElementAfterNestedOcclusion = true;
            }
            _WasOccludedByNestedWindowAtMousePos = isNestedWindowOccludedAtMousePos;
        }

        //  Pre-emptively handle mouse release events if user was dragging this window
        //  so that the child content doesn't also react to the mouse release
        //  (such as if you end the mouse drag by releasing the mouse overtop of a button)
        if (IsDraggingWindowPosition)
        {
            MouseHandler.Tracker.CurrentButtonReleasedEvents[MouseButton.Left]?.SetHandledBy(this, false);
        }
    }

    internal override void EndUpdateContentsInternal(ElementUpdateArgs UA)
    {
        using (UIPerformanceProbe.BeginDesktopPhase("Window.WindowHandlers"))
        {
            WindowMouseHandler.ManualUpdate();
#pragma warning disable CS0618 // WindowKeyboardHandler is [Obsolete]; MGWindow itself must still pump it unchanged (it delivers nothing) for source compatibility with existing subscribers.
            WindowKeyboardHandler.ManualUpdate();
#pragma warning restore CS0618
        }
    }

    internal override void EndUpdateInternal(ElementUpdateArgs UA)
    {
        //  These 2 events are intentionally deferred because they affect MGElement.VisualState,
        //  and subscribing code probably wants to access the most up-to-date MGElement.VisualState values.
        if (PressedElementAtBeginUpdate != PressedElement)
        {
            PressedElementChanged?.Invoke(this, new(PressedElementAtBeginUpdate, PressedElement));
        }

        if (HoveredElementAtBeginUpdate != HoveredElement)
        {
            HoveredElementChanged?.Invoke(this, new(HoveredElementAtBeginUpdate, HoveredElement));
        }
    }
    #endregion Update hooks

    #region Drag Window Position
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool IsDraggingWindowPosition = false;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Point? DragWindowPositionOffset = null;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool IsDrawingDraggedWindowPreview = false;

    /// <summary>Intended to be called once during initialization. Subscribes to the appropriate events to allow the user to move this <see cref="MGWindow"/> by clicking and dragging the window's Title bar.</summary>
    private void MakeDraggable()
    {
        MouseHandler.DragStart += (sender, e) =>
        {
            if (e.IsLMB && IsDraggable && e.Condition == DragStartCondition.MouseMovedAfterPress && IsTitleBarVisible)
            {
                var LayoutSpacePosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
                if (TitleBarElement.LayoutBounds.ContainsInclusive(LayoutSpacePosition) && !CloseButtonElement.LayoutBounds.ContainsInclusive(LayoutSpacePosition))
                {
                    IsDraggingWindowPosition = true;
                    DragWindowPositionOffset = Point.Zero;
                    e.SetHandledBy(this, false);
                    //Debug.WriteLine($"{nameof(MGWindow)}: Drag Start at: {e.Position}");
                }
            }
        };

        MouseHandler.Dragged += (sender, e) =>
        {
            if (e.IsLMB && IsDraggingWindowPosition)
            {
                var Scalar = 1.0f / Scale;
                Point Delta = new((int)(e.PositionDelta.X * Scalar), (int)(e.PositionDelta.Y * Scalar));
                DragWindowPositionOffset = Delta;
            }
        };

        MouseHandler.DragEnd += (sender, e) =>
        {
            try
            {
                if (e.IsLMB && IsDraggingWindowPosition && DragWindowPositionOffset.HasValue)
                {
                    Point Delta = new((int)(DragWindowPositionOffset.Value.X * Scale), (int)(DragWindowPositionOffset.Value.Y * Scale));

                    Left += Delta.X;
                    Top += Delta.Y;

                    foreach (var Nested in _NestedWindows)
                    {
                        Nested.Left += Delta.X;
                        Nested.Top += Delta.Y;
                    }

                    foreach (var modalWindow in _ModalWindows)
                    {
                        modalWindow.Left += Delta.X;
                        modalWindow.Top += Delta.Y;
                    }

                    MouseHandler.Tracker.CurrentButtonReleasedEvents[MouseButton.Left]?.SetHandledBy(this, false);

                    //  Reposition the window so that the title bar is fully on screen
                    {
                        //  Immediately update the layout to refresh child positions
                        ValidateWindowSizeAndPosition();
                        UpdateLayout(new Rectangle(Left, Top, WindowWidth, WindowHeight));

                        var TitleBarLayoutBounds = TitleBarElement.LayoutBounds;
                        var TitleBarScreenBounds = ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, TitleBarLayoutBounds);

                        var ValidScreenBounds = Desktop.ValidScreenBounds;
                        var ValidLayoutBounds = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, ValidScreenBounds);

                        //  Shift the window up so the bottom of the title bar is above the bottom of the desktop bounds
                        if (TitleBarScreenBounds.Bottom > ValidScreenBounds.Bottom)
                        {
                            Top -= Math.Abs(TitleBarScreenBounds.Bottom - ValidScreenBounds.Bottom);
                        }
                        //  Shift the window down so the top of the title bar is below the top of the desktop bounds
                        else if (TitleBarScreenBounds.Top < ValidScreenBounds.Top)
                        {
                            Top += Math.Abs(ValidScreenBounds.Top - TitleBarScreenBounds.Top);
                        }

                        //  Shift the window left so the right of the title bar is left of the rightmost desktop bounds
                        if (TitleBarScreenBounds.Right > ValidScreenBounds.Right)
                        {
                            Left -= Math.Abs(TitleBarScreenBounds.Right - ValidScreenBounds.Right);
                        }
                        //  Shift the window right so the left of the title bar is right of the leftmost desktop bounds
                        else if (TitleBarScreenBounds.Left < ValidScreenBounds.Left)
                        {
                            Left += Math.Abs(ValidScreenBounds.Left - TitleBarScreenBounds.Left);
                        }
                    }

                    //Debug.WriteLine($"{nameof(MGWindow)}: Drag End at: {e.EndPosition}");
                }
            }
            finally
            {
                IsDraggingWindowPosition = false;
                DragWindowPositionOffset = null;
            }
        };
    }
    #endregion Drag Window Position

    #region Indexed Elements
    private Dictionary<string, MGElement> ElementsByName { get; }

    public MGElement GetElementByName(string Name) => ElementsByName[Name];
    public T GetElementByName<T>(string Name) where T : MGElement => ElementsByName[Name] as T;

    public new bool TryGetElementByName(string Name, out MGElement Element) => ElementsByName.TryGetValue(Name, out Element);
    public bool TryGetElementByName<T>(string Name, out T Element) where T : MGElement
    {
        if (TryGetElementByName(Name, out var Result))
        {
            Element = Result as T;
            return Element != null;
        }
        else
        {
            Element = default;
            return false;
        }
    }

    /// <summary>Indexes <paramref name="Element"/> under <paramref name="Name"/>, or throws an
    /// <see cref="MGDuplicateElementNameException"/> that explains which of the two mistakes was made. Never reached with a key the
    /// index already holds, so <see cref="Dictionary{TKey, TValue}.Add"/>'s own "same key has already been added" message, which names
    /// the key and nothing else, no longer surfaces (ADR-0013).</summary>
    private void IndexElementName(string Name, MGElement Element)
    {
        if (ElementsByName.TryGetValue(Name, out var Existing))
        {
            throw new MGDuplicateElementNameException(Name, Existing, Element);
        }

        ElementsByName.Add(Name, Element);
    }

    /// <summary>Drops the entry under <paramref name="Name"/> only when it is <paramref name="Element"/>'s own. Removing by key alone
    /// would evict a different, still-attached element that legitimately holds that name -- which happens as soon as one element
    /// carries a name the index never gave it, for instance after a rename this window refused.</summary>
    private void UnindexElementName(string Name, MGElement Element)
    {
        if (ElementsByName.TryGetValue(Name, out var Indexed) && ReferenceEquals(Indexed, Element))
        {
            ElementsByName.Remove(Name);
        }
    }

    private void Element_Added(object sender, MGElement e)
    {
        if (e.Name != null)
        {
            IndexElementName(e.Name, e);
        }

        if (e.ToolTip != null)
        {
            var TT = e.ToolTip;
            foreach (var Element in TT.TraverseVisualTree(true, false, false, false, TreeTraversalMode.Preorder))
            {
                Element_Added(TT, Element);
            }
        }

        if (e.ContextMenu != null)
        {
            var CM = e.ContextMenu;
            foreach (var Element in CM.TraverseVisualTree(true, false, false, false, TreeTraversalMode.Preorder))
            {
                Element_Added(CM, Element);
            }
        }

        e.ToolTipChanged += Element_ToolTipChanged;
        e.ContextMenuChanged += Element_ContextMenuChanged;
        e.OnNameChanged += Element_NameChanged;
    }

    private void Element_Removed(object sender, MGElement e)
    {
        if (e.Name != null)
        {
            UnindexElementName(e.Name, e);
        }

        if (e.ToolTip != null)
        {
            var TT = e.ToolTip;
            foreach (var Element in TT.TraverseVisualTree(true, false, false, false, TreeTraversalMode.Preorder))
            {
                Element_Removed(TT, Element);
            }
        }

        if (e.ContextMenu != null)
        {
            var CM = e.ContextMenu;
            foreach (var Element in CM.TraverseVisualTree(true, false, false, false, TreeTraversalMode.Preorder))
            {
                Element_Removed(CM, Element);
            }
        }

        e.ToolTipChanged -= Element_ToolTipChanged;
        e.ContextMenuChanged -= Element_ContextMenuChanged;
        e.OnNameChanged -= Element_NameChanged;
    }

    private void Element_NameChanged(object sender, EventArgs<string> e)
    {
        var Element = sender as MGElement;

        //  The new name is acquired before the old one is given up, so a rename this index refuses leaves it exactly as it was:
        //  IndexElementName throws before anything has been removed, and the element keeps its previous name and its entry.
        if (e.NewValue != null)
        {
            IndexElementName(e.NewValue, Element);
        }

        if (e.PreviousValue != null)
        {
            UnindexElementName(e.PreviousValue, Element);
        }
    }

    private void Element_ToolTipChanged(object sender, EventArgs<MGToolTip> e) => Element_NestedElementChanged(e.PreviousValue, e.NewValue);
    private void Element_ContextMenuChanged(object sender, EventArgs<MGContextMenu> e) => Element_NestedElementChanged(e.PreviousValue, e.NewValue);

    private void Element_NestedElementChanged(MGSingleContentHost Previous, MGSingleContentHost New)
    {
        if (Previous != null)
        {
            Previous.OnDirectOrNestedContentAdded -= Element_Added;
            Previous.OnDirectOrNestedContentRemoved -= Element_Removed;

            foreach (var Element in Previous.TraverseVisualTree(true, false, false, false, TreeTraversalMode.Preorder))
            {
                Element_Removed(Previous, Element);
            }
        }

        if (New != null)
        {
            New.OnDirectOrNestedContentAdded += Element_Added;
            New.OnDirectOrNestedContentRemoved += Element_Removed;

            foreach (var Element in New.TraverseVisualTree(true, false, false, false, TreeTraversalMode.Preorder))
            {
                Element_Added(New, Element);
            }
        }
    }
    #endregion Indexed Elements

    private VisualStateFillBrush PreviousBackgroundBrush = null;

    /// <summary>Provenance name of the transparent background sub-slots written by <see cref="WindowStyle.None"/>, so that <see cref="WindowStyle.Default"/>
    /// removes exactly those and keeps a background that the application or the XAML wrote afterwards.</summary>
    internal const string ChromelessBackgroundName = "Window.ChromelessBackground";

    private static readonly UIValueSlot[] ChromelessBackgroundSlots = { UIValueSlot.Normal, UIValueSlot.Selected, UIValueSlot.Disabled, UIValueSlot.Focused };

    /// <summary>The local background sub-slot contributions that <see cref="WindowStyle.None"/> replaced, indexed like <see cref="ChromelessBackgroundSlots"/>.</summary>
    private UIResolvedValue<IFillBrush>[] LocalBackgroundSlotsReplacedByChromelessStyle;

    private void MakeBackgroundChromeless()
    {
        PreviousBackgroundBrush = BackgroundBrush.Copy();
        LocalBackgroundSlotsReplacedByChromelessStyle = new UIResolvedValue<IFillBrush>[ChromelessBackgroundSlots.Length];
        for (var i = 0; i < ChromelessBackgroundSlots.Length; i++)
        {
            TryGetResolvedContribution(UIPilotProperty.Background, ChromelessBackgroundSlots[i], UIValueSourceKind.LocalValue, out LocalBackgroundSlotsReplacedByChromelessStyle[i]);
        }

        SetBackgroundAll(SolidFillBrushes.Transparent, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw, ChromelessBackgroundName));
    }

    /// <summary>Undoes <see cref="MakeBackgroundChromeless"/>: removes its transparent sub-slots, restoring the local sub-slots they replaced. While the
    /// background under them is still the theme default of the <see cref="MGElement"/> constructor, a container from the current theme is put back at that
    /// same source, so the window keeps following theme changes (ADR-0005, 12 September 2026); otherwise the container held before
    /// <see cref="WindowStyle.None"/> is restored as a local value.</summary>
    private void RestoreBackgroundAfterChromelessStyle()
    {
        for (var i = 0; i < ChromelessBackgroundSlots.Length; i++)
        {
            var Slot = ChromelessBackgroundSlots[i];
            if (!TryGetResolvedContribution(UIPilotProperty.Background, Slot, UIValueSourceKind.LocalValue, out UIResolvedValue<IFillBrush> Current)
                || Current.Source.Name != ChromelessBackgroundName)
            {
                continue;
            }

            if (LocalBackgroundSlotsReplacedByChromelessStyle != null && LocalBackgroundSlotsReplacedByChromelessStyle[i].IsSet)
            {
                var Replaced = LocalBackgroundSlotsReplacedByChromelessStyle[i];
                SetBackgroundSlot(Slot, Replaced.Value, Replaced.Source);
            }
            else
            {
                ClearPilotSource(UIPilotProperty.Background, Slot, UIValueSourceKind.LocalValue);
            }
        }

        LocalBackgroundSlotsReplacedByChromelessStyle = null;

        if (ResolvedValues.TryGetWinner(UIPilotProperty.Background, UIValueSlot.Whole, out UIResolvedValue<VisualStateFillBrush> Whole)
            && Whole.Source.Kind == UIValueSourceKind.DefaultValue && Whole.Source.Name == ThemeBackgroundDefaultName)
        {
            //  The transparent values stay on that container once their contributions are removed: a container from the current theme replaces it.
            SetBackground(GetTheme().GetBackgroundBrush(ElementType), Whole.Source);
        }
        else
        {
            SetBackground(PreviousBackgroundBrush ?? BackgroundBrush, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw));
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private WindowStyle _WindowStyle = WindowStyle.Default;
    public WindowStyle WindowStyle
    {
        get => _WindowStyle;
        set
        {
            if (WindowStyle != value)
            {
                _WindowStyle = value;

                switch (_WindowStyle)
                {
                    case WindowStyle.Default:
                        IsTitleBarVisible = true;
                        IsCloseButtonVisible = true;
                        IsUserResizable = true;
                        SetPadding(GetTheme().Window.Padding, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
                        SetBorderThicknessTagged(GetTheme().Window.BorderThickness, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
                        RestoreBackgroundAfterChromelessStyle();
                        break;
                    case WindowStyle.None:
                        IsTitleBarVisible = false;
                        IsCloseButtonVisible = false;
                        IsUserResizable = false;
                        SetPadding(GetTheme().Window.ChromelessPadding, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
                        SetBorderThicknessTagged(GetTheme().Window.ChromelessBorderThickness, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
                        MakeBackgroundChromeless();
                        //  WindowStyle.None sets AllowsClickThrough=false by default so that
                        //  chrome-less windows still block mouse events.
                        //  XAML can legitimately override this afterwards via the AllowsClickThrough property
                        //  (e.g. HUD overlays that need click-through in empty areas).
                        AllowsClickThrough = false;
                        break;
                    default: throw new NotImplementedException($"Unrecognized {nameof(WindowStyle)}: {value}");
                }

                NotifyPropertyChanged(nameof(WindowStyle));
            }
        }
    }

    public void Draw(DrawBaseArgs BA) => Draw(new ElementDrawArgs(BA, VisualState, Point.Zero));

    public event EventHandler<ElementDrawArgs> OnBeginDrawNestedWindows;
    public event EventHandler<ElementDrawArgs> OnEndDrawNestedWindows;

    private bool HasScaledParentWindow()
    {
        var Current = ParentWindow;
        while (Current != null)
        {
            if (Current.IsWindowScaled)
            {
                return true;
            }

            Current = Current.ParentWindow;
        }

        return false;
    }

    /// <summary>Draws this window, composing its internal enter/exit draw transform (Y7, <see cref="EnterExitWindowTransformOrNull"/>) with
    /// whatever transform it would otherwise use -- <see cref="Matrix.Identity"/>, or <see cref="UnscaledScreenSpaceToScaledScreenSpace"/>
    /// for a scaled window -- around the ENTIRE draw, including nested windows, the modal window and the modal dim overlay (ADR-0011
    /// decision 6): a scale/slide entry or exit is visible on the whole popup stack this window displays, not just its own content. Pushes
    /// no transform at all when the enter/exit transform is the identity, so a window that never runs one costs nothing extra here.</summary>
    public override void Draw(ElementDrawArgs DA)
    {
        var enterExitTransform = EnterExitWindowTransformOrNull;
        if (enterExitTransform != null && !enterExitTransform.IsIdentity)
        {
            var pivot = ActualLayoutBounds.Center.ToVector2();
            var composed = enterExitTransform.ToMatrix(pivot) * DA.DT.CurrentSettings.Transform;
            using (DA.DT.SetTransformTemporary(composed))
            {
                DrawWindowAndPopupStack(DA);
            }
        }
        else
        {
            DrawWindowAndPopupStack(DA);
        }
    }

    private void DrawWindowAndPopupStack(ElementDrawArgs DA)
    {
        if (!IsWindowScaled && !HasScaledParentWindow())
        {
            base.Draw(DA);
        }
        else
        {
#if true
            //  Composed with the ambient transform (which may already carry this window's own enter/exit transform, set above), not a
            //  plain replace, so the two never fight over which one applies to this window's own content (ADR-0011 decision 6, Y7).
            using (DA.DT.SetTransformTemporary(UnscaledScreenSpaceToScaledScreenSpace * DA.DT.CurrentSettings.Transform))
            {
                base.Draw(DA);
            }
#else
                using (DA.DT.SetRenderTargetTemporary(RenderTarget, Color.Transparent))
                {
                    ElementDrawArgs Translated = DA with { Offset = DA.Offset - TopLeft };
                    base.Draw(Translated);
                }

                Rectangle LayoutSpaceBounds = new(Left, Top, WindowWidth, WindowHeight);
                Rectangle Destination = ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, LayoutSpaceBounds);
                DA.DT.DrawTextureTo(RenderTarget, null, Destination);
#endif
        }

        OnBeginDrawNestedWindows?.Invoke(this, DA);

        //  Draw a transparent black overlay if there is a Modal window overtop of this window
        if (HasModalWindow)
        {
            DA.DT.FillRectangle(DA.Offset.ToVector2(), LayoutBounds, Color.Black * 0.5f);
        }

        //  The walk goes over a copy of the nested windows, in a list kept between frames (a nested Draw of this same window takes its own).
        var ownsNestedDrawOrderBuffer = !_IsNestedDrawOrderBufferInUse;
        List<MGWindow> nestedDrawOrder = ownsNestedDrawOrderBuffer ? _NestedDrawOrderBuffer : new List<MGWindow>(_NestedWindows.Count);
        _IsNestedDrawOrderBufferInUse = true;
        try
        {
            MGDesktop.FillDrawOrder(_NestedWindows, nestedDrawOrder);
            for (var i = 0; i < nestedDrawOrder.Count; i++)
            {
                nestedDrawOrder[i].Draw(DA);
            }
        }
        finally
        {
            if (ownsNestedDrawOrderBuffer)
            {
                nestedDrawOrder.Clear();
                _IsNestedDrawOrderBufferInUse = false;
            }
        }

        ModalWindow?.Draw(DA);

        if (!IsDrawingDraggedWindowPreview && IsDraggingWindowPosition && DragWindowPositionOffset.HasValue && DragWindowPositionOffset.Value != Point.Zero)
        {
            try
            {
                IsDrawingDraggedWindowPreview = true;
                var TempOpacity = DA.Opacity * 0.25f;
                var TempOffset = DA.Offset + DragWindowPositionOffset.Value;
                Draw(DA.SetOpacity(TempOpacity) with { Offset = TempOffset });
            }
            finally { IsDrawingDraggedWindowPreview = false; }
        }

        OnEndDrawNestedWindows?.Invoke(this, DA);
    }

    public override void DrawBackground(ElementDrawArgs DA, Rectangle LayoutBounds)
    {
        base.DrawBackground(DA, LayoutBounds);

        if (!IsTitleBarVisible || TitleBarElement == null || TitleBarElement.Visibility != Visibility.Visible)
        {
            return;
        }

        MGBoxShape windowShape = new(LayoutBounds, BorderThickness, CornerRadius);
        var normalizedWindowShape = windowShape.Normalize();
        var hostBounds = normalizedWindowShape.InnerBounds;
        var titleBarBounds = Rectangle.Intersect(hostBounds, TitleBarElement.LayoutBounds);
        if (titleBarBounds.Width <= 0 || titleBarBounds.Height <= 0)
        {
            return;
        }

        var titleBarShape = MGBoxShapeRegionHelper.CreateSubShape(hostBounds, normalizedWindowShape.InnerCornerRadius, titleBarBounds);
        var titleBarGeometry = MGBoxGeometryBuilder.Build(titleBarShape);
        TitleBarElement.BackgroundBrush.GetUnderlay(TitleBarElement.VisualState.Primary)?.Draw(DA, TitleBarElement, titleBarShape, titleBarGeometry);
        TitleBarElement.BackgroundBrush.GetFillOverlay(TitleBarElement.VisualState.Secondary)?.Draw(DA, TitleBarElement, titleBarShape, titleBarGeometry);
    }
}