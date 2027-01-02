using Microsoft.Xna.Framework;
using MGUI.Shared.Helpers;
using MGUI.Core.UI.Styling;

namespace MGUI.Core.UI;

public sealed class MGColorPickerPopup
{
    private readonly MGWindow OwnerWindow;
    private bool IsClosingFromPickerEvent;

    public MGWindow PopupWindow { get; }
    public MGColorPicker Picker { get; }
    public bool IsOpen { get; private set; }
    public ColorValue Value { get; private set; }
    public ColorValue InitialValue { get; private set; }
    public int PopupWidth { get; set; } = 280;
    public int PopupHeight { get; set; } = 220;
    public bool CloseOnOutsideRelease { get; set; } = true;

    /// <summary>False by default: the choice stays in the popup until Enter commits it, and a release outside cancels it. True:
    /// the owner field takes the colour while it is chosen, a release outside keeps it and a cancel puts the previous one back.</summary>
    public bool PreviewWhileEditing { get; set; }

    /// <summary>False by default: the picker keeps its size, whatever the size of the window. True: the square and the sliders grow
    /// with the window (<see cref="MGColorPicker.FillsAvailableSpace"/>), which can be made from the size of its content up to the
    /// edge of the screen.</summary>
    public bool CanResizePicker
    {
        get => Picker.FillsAvailableSpace;
        set => Picker.FillsAvailableSpace = value;
    }

    /// <summary>With <see cref="CanResizePicker"/>: the size the window takes when it opens, brought between its smallest and largest
    /// sizes. Null: the smallest one.</summary>
    public Point? PreferredSize { get; set; }

    /// <summary>With <see cref="CanResizePicker"/>: the width left free between the window and the right edge of the screen when it
    /// opens, so that its corner can be dragged outwards next to that edge. Zero by default.</summary>
    public int ResizeRoom { get; set; }

    /// <summary>Raised before the popup opens, so that an owner can set <see cref="PreferredSize"/>.</summary>
    public event EventHandler PopupOpening;

    /// <summary>When the press that started to resize the window went down.</summary>
    private TimeSpan? _resizePressedAt;

    /// <summary>The value the picker shows when the popup opens.</summary>
    internal ColorValue StartValue { get; private set; }

    /// <summary>With <see cref="PreviewWhileEditing"/>: the colour changed, the popup still open.</summary>
    internal event EventHandler<ColorValueChangingEventArgs> Previewed;

    /// <summary>With <see cref="PreviewWhileEditing"/>: the choice is about to be kept; raised before <see cref="PopupClosed"/>.</summary>
    internal event EventHandler<ColorValueChangedEventArgs> Committing;

    /// <summary>With <see cref="PreviewWhileEditing"/>: the choice is about to be dropped; raised before <see cref="PopupClosed"/>.</summary>
    internal event EventHandler Cancelling;

    public event EventHandler PopupOpened;
    public event EventHandler PopupClosed;
    public event EventHandler<ColorValueChangedEventArgs> EditCommitted;
    public event EventHandler EditCancelled;

    public MGColorPickerPopup(MGWindow ownerWindow)
        : this(ownerWindow, new ColorPickerOptions())
    {
    }

    public MGColorPickerPopup(MGWindow ownerWindow, ColorPickerOptions options)
    {
        OwnerWindow = ownerWindow ?? throw new ArgumentNullException(nameof(ownerWindow));
        var popupOptions = CreatePopupOptions(options);
        PopupWidth = 280;
        PopupHeight = 220;

        //  No theme argument: the popup's Window scope inherits the owner window's scope, so it follows that scope's theme changes.
        PopupWindow = new MGWindow(ownerWindow, 0, 0, PopupWidth, PopupHeight)
        {
            IsTitleBarVisible = false,
            IsCloseButtonVisible = false,
        };
        //  Excluded from window click-activation (decision utilisateur, Docs/input-window-activation-design.md section 3.a):
        //  the color picker popup is a nested popup window; clicking inside it must not reorder nested windows.
        PopupWindow.ActivatesOnClick = false;

        Picker = new MGColorPicker(PopupWindow, popupOptions)
        {
            CommitMode = ColorEditCommitMode.ExplicitOkCancel,
        };
        Picker.EditCommitted += OnPickerEditCommitted;
        Picker.EditCancelled += OnPickerEditCancelled;
        Picker.ValueChanging += (_, e) =>
        {
            if (IsOpen && PreviewWhileEditing && !IsClosingFromPickerEvent)
            {
                Previewed?.Invoke(this, e);
            }
        };

        PopupWindow.SetContent(Picker);
        PopupWindow.CanChangeContent = false;
        PopupWindow.WindowMouseHandler.ReleasedOutside += OnPopupReleasedOutside;
        if (PopupWindow.ResizeGripComponent != null)
        {
            PopupWindow.ResizeGripComponent.Element.MouseHandler.DragStart += (_, e) => _resizePressedAt = e.StartedAt;
        }
        Value = popupOptions.InitialValue;
        InitialValue = popupOptions.InitialValue;
    }

    public void OpenRelativeTo(MGElement anchor, ColorValue value)
    {
        if (anchor == null)
        {
            throw new ArgumentNullException(nameof(anchor));
        }

        var preferredTopLeft = anchor.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, anchor.LayoutBounds.BottomLeft());
        Open(preferredTopLeft, value);
    }

    public void Open(Point preferredTopLeftScreen, ColorValue value)
    {
        if (IsOpen)
        {
            CancelAndClose();
        }

        InitialValue = value;
        Value = value;
        PopupOpening?.Invoke(this, EventArgs.Empty);
        //  A popup that does not resize keeps the size limits of its window.
        if (CanResizePicker)
        {
            PopupWindow.MinWidth = null;
            PopupWindow.SetMinHeight(null, LocalLayoutValue);
            PopupWindow.MaxWidth = null;
            PopupWindow.MaxHeight = null;
        }

        PopupWindow.WindowWidth = PopupWidth;
        PopupWindow.WindowHeight = PopupHeight;
        Picker.Value = value;
        Picker.PreviousValue = value;
        Picker.CommitMode = ColorEditCommitMode.ExplicitOkCancel;
        Picker.BeginEdit();
        StartValue = Picker.Value;
        FitToContent();

        if (CanResizePicker)
        {
            ResizeAndPositionPopup(preferredTopLeftScreen);
        }
        else
        {
            PositionPopup(preferredTopLeftScreen);
        }

        OwnerWindow.AddNestedWindow(PopupWindow);
        OwnerWindow.GetDesktop().PushFocusScope(PopupWindow, OwnerWindow.GetDesktop().FocusedKeyboardHandler);
        Picker.Focus(KeyboardFocusSource.Programmatic);
        IsOpen = true;
        PopupOpened?.Invoke(this, EventArgs.Empty);
    }

    public bool CommitAndClose()
    {
        if (!IsOpen)
        {
            return false;
        }

        IsClosingFromPickerEvent = true;
        try
        {
            return Picker.CommitEdit();
        }
        finally
        {
            IsClosingFromPickerEvent = false;
            if (IsOpen)
            {
                CloseAfterCommit(new ColorValueChangedEventArgs(InitialValue, Picker.Value));
            }
        }
    }

    public bool CancelAndClose()
    {
        if (!IsOpen)
        {
            return false;
        }

        IsClosingFromPickerEvent = true;
        try
        {
            _ = Picker.CancelEdit();
        }
        finally
        {
            IsClosingFromPickerEvent = false;
            if (IsOpen)
            {
                CloseAfterCancel();
            }
        }

        return true;
    }

    public bool TryHandleNavigationAction(UINavigationAction action)
    {
        if (!IsOpen)
        {
            return false;
        }

        return action switch
        {
            UINavigationAction.Submit => CommitAndClose(),
            UINavigationAction.Cancel => CancelAndClose(),
            _ => Picker.TryHandleNavigationAction(action),
        };
    }

    internal static Rectangle GetFittedPopupBounds(Point preferredTopLeft, int width, int height, Rectangle viewport, float scale)
    {
        var actualScale = scale > 0f ? scale : 1f;
        var desiredScreenWidth = Math.Min(viewport.Width, (int)Math.Ceiling(Math.Max(0, width) * actualScale));
        var desiredScreenHeight = Math.Min(viewport.Height, (int)Math.Ceiling(Math.Max(0, height) * actualScale));
        var maxLeft = Math.Max(viewport.Left, viewport.Right - desiredScreenWidth);
        var left = Math.Clamp(preferredTopLeft.X, viewport.Left, maxLeft);

        var top = preferredTopLeft.Y;
        if (top + desiredScreenHeight > viewport.Bottom)
        {
            top = preferredTopLeft.Y - desiredScreenHeight;
        }

        top = Math.Clamp(top, viewport.Top, Math.Max(viewport.Top, viewport.Bottom - desiredScreenHeight));
        return new Rectangle(left, top, width, height);
    }

    private static ColorPickerOptions CreatePopupOptions(ColorPickerOptions options)
    {
        options ??= new ColorPickerOptions();
        return new ColorPickerOptions
        {
            InitialValue = options.InitialValue,
            ShowAlpha = options.ShowAlpha,
            ShowEyeDropper = options.ShowEyeDropper,
            IsHdr = options.IsHdr,
            AllowNull = options.AllowNull,
            ShowTextInput = options.ShowTextInput,
            ShowIntensity = options.ShowIntensity,
            UseExposureSlider = options.UseExposureSlider,
            ShowToneMappedPreview = options.ShowToneMappedPreview,
            ShowTemperature = options.ShowTemperature,
            ShowLightDarkPreview = options.ShowLightDarkPreview,
            ShowContrastWarning = options.ShowContrastWarning,
            ContrastTextColor = options.ContrastTextColor,
            MinimumContrastRatio = options.MinimumContrastRatio,
            MinIntensity = options.MinIntensity,
            MaxIntensity = options.MaxIntensity,
            MinKelvin = options.MinKelvin,
            MaxKelvin = options.MaxKelvin,
            PickerMode = options.PickerMode,
            DisplayFormat = options.DisplayFormat,
            CommitMode = ColorEditCommitMode.ExplicitOkCancel,
            StorageColorSpace = options.StorageColorSpace,
            DisplayColorSpace = options.DisplayColorSpace,
            Constraints = options.Constraints,
            EditTransaction = options.EditTransaction,
            ColorPickService = options.ColorPickService,
        };
    }

    //  PopupWidth and PopupHeight are the smallest size: a picker with more rows (alpha, intensity, text) is not cut.
    private void FitToContent()
    {
        var viewport = OwnerWindow.GetDesktop().ValidScreenBounds;
        var size = PopupWindow.ComputeContentSize(PopupWidth, PopupHeight, Math.Max(PopupWidth, viewport.Width), Math.Max(PopupHeight, viewport.Height));
        PopupWindow.WindowWidth = size.Width;
        PopupWindow.WindowHeight = size.Height;
    }

    private static UIValueResolutionSource LocalLayoutValue
        => UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange);

    //  The fitted size is the smallest one; the window then stays on the screen from where it opens.
    private void ResizeAndPositionPopup(Point preferredTopLeftScreen)
    {
        var viewport = OwnerWindow.GetDesktop().ValidScreenBounds;
        var scale = PopupWindow.Scale > 0f ? PopupWindow.Scale : 1f;
        var smallest = new Point(PopupWindow.WindowWidth, PopupWindow.WindowHeight);
        PopupWindow.MinWidth = smallest.X;
        PopupWindow.SetMinHeight(smallest.Y, LocalLayoutValue);
        var wanted = PreferredSize ?? smallest;
        PopupWindow.WindowWidth = Math.Clamp(wanted.X, smallest.X, Math.Max(smallest.X, (int)(viewport.Width / scale)));
        PopupWindow.WindowHeight = Math.Clamp(wanted.Y, smallest.Y, Math.Max(smallest.Y, (int)(viewport.Height / scale)));
        PositionPopup(preferredTopLeftScreen);
        var rightmost = viewport.Right - (int)Math.Ceiling((PopupWindow.WindowWidth + ResizeRoom) * scale);
        PopupWindow.Left = Math.Max(viewport.Left, Math.Min(PopupWindow.Left, rightmost));
        PopupWindow.MaxWidth = Math.Max(PopupWindow.WindowWidth, (int)((viewport.Right - PopupWindow.Left) / scale));
        PopupWindow.MaxHeight = Math.Max(PopupWindow.WindowHeight, (int)((viewport.Bottom - PopupWindow.Top) / scale));
    }

    private void PositionPopup(Point preferredTopLeftScreen)
    {
        var bounds = GetFittedPopupBounds(preferredTopLeftScreen, PopupWindow.WindowWidth, PopupWindow.WindowHeight, OwnerWindow.GetDesktop().ValidScreenBounds, PopupWindow.Scale);
        PopupWindow.Left = bounds.Left;
        PopupWindow.Top = bounds.Top;
    }

    private void OnPickerEditCommitted(object sender, ColorValueChangedEventArgs e)
    {
        if (IsOpen && !IsClosingFromPickerEvent)
        {
            CloseAfterCommit(e);
        }
    }

    private void OnPickerEditCancelled(object sender, EventArgs e)
    {
        if (IsOpen && !IsClosingFromPickerEvent)
        {
            CloseAfterCancel();
        }
    }

    private void OnPopupReleasedOutside(object sender, MGUI.Shared.Input.Mouse.BaseMouseReleasedEventArgs e)
    {
        if (!IsOpen || !CloseOnOutsideRelease)
        {
            return;
        }

        //  A drag of the resize grip is no click outside, even when the window has shrunk from under its press.
        if (_resizePressedAt == e.PressedArgs.PressedAt)
        {
            return;
        }

        if (!IsInPopup(e.Position))
        {
            if (PreviewWhileEditing)
            {
                //  A drag that started on a slider of the picker is not a click outside.
                if (IsInPopup(e.PressedArgs.Position))
                {
                    return;
                }

                _ = CommitAndClose();
            }
            else
            {
                _ = CancelAndClose();
            }

            e.SetHandledBy(PopupWindow, false);
        }
    }

    private bool IsInPopup(Point screenPosition)
        => PopupWindow.RenderBounds.ContainsInclusive(
            PopupWindow.ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, screenPosition));

    private void CloseAfterCommit(ColorValueChangedEventArgs e)
    {
        Value = e.NewValue;
        if (PreviewWhileEditing)
        {
            Committing?.Invoke(this, e);
        }

        CloseWindow();
        EditCommitted?.Invoke(this, e);
    }

    private void CloseAfterCancel()
    {
        Value = InitialValue;
        if (PreviewWhileEditing)
        {
            Cancelling?.Invoke(this, EventArgs.Empty);
        }

        CloseWindow();
        EditCancelled?.Invoke(this, EventArgs.Empty);
    }

    private void CloseWindow()
    {
        if (!IsOpen)
        {
            return;
        }

        OwnerWindow.RemoveNestedWindow(PopupWindow);
        OwnerWindow.GetDesktop().PopFocusScope(PopupWindow);
        IsOpen = false;
        PopupClosed?.Invoke(this, EventArgs.Empty);
    }
}