using Microsoft.Xna.Framework;
using System.ComponentModel;
using System.Diagnostics;
using MGUI.Core.UI.DataBinding.Converters;
using MGUI.Core.UI.Styling;

namespace MGUI.Core.UI;

[TypeConverter(typeof(StringToToolTipTypeConverter))]
public class MGToolTip : MGWindow
{
    public MGElement Host { get; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _ShowOnDisabled;
    /// <summary>True if this <see cref="MGToolTip"/> can be shown on an <see cref="MGElement"/> where <see cref="MGElement.IsEnabled"/>==false.<para/>
    /// Default value: false</summary>
    public bool ShowOnDisabled
    {
        get => _ShowOnDisabled;
        set
        {
            if (_ShowOnDisabled != value)
            {
                _ShowOnDisabled = value;
                NotifyPropertyChanged(nameof(ShowOnDisabled));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Point _DrawOffset;
    /// <summary>An offset from the current mouse cursor position to draw this <see cref="MGToolTip"/> at.<para/>
    /// Default value: <see cref="MGTheme.ToolTipOffset"/></summary>
    public Point DrawOffset
    {
        get => _DrawOffset;
        set
        {
            if (_DrawOffset != value)
            {
                _DrawOffset = value;
                NotifyPropertyChanged(nameof(DrawOffset));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private TimeSpan? _ShowDelayOverride;
    /// <summary>The amount of time that the mouse must hover a particular <see cref="MGElement"/> before its <see cref="MGElement.ToolTip"/> can be shown.<para/>
    /// If not null, this value takes precedence over <see cref="MGDesktop.ToolTipShowDelay"/>.<para/>
    /// See also: <see cref="ActualShowDelay"/>, <see cref="MGDesktop.ToolTipShowDelay"/></summary>
    public TimeSpan? ShowDelayOverride
    {
        get => _ShowDelayOverride;
        set
        {
            if (_ShowDelayOverride != value)
            {
                _ShowDelayOverride = value;
                NotifyPropertyChanged(nameof(ShowDelayOverride));
                NotifyPropertyChanged(nameof(ActualShowDelay));
            }
        }
    }

    public TimeSpan ActualShowDelay => ShowDelayOverride ?? GetDesktop().ToolTipShowDelay;

    /// <summary>Without an explicit <paramref name="Theme"/>, the tooltip inherits the theme of <paramref name="Window"/>'s resource scope and follows its changes.</summary>
    public MGToolTip(MGWindow Window, MGElement Host, int Width, int Height, MGTheme Theme = null)
        : base(Window.Desktop, Theme, Window, MGElementType.ToolTip, 0, 0, Width, Height)
    {
        using (BeginInitializing())
        {
            this.Host = Host;
            DefaultControlTemplateName = MGControlTemplateCatalog.ToolTipTemplateName;
            ShowOnDisabled = false;
            ShowDelayOverride = null;
            IsUserResizable = false;
            IsTitleBarVisible = false;
            IsCloseButtonVisible = false;
            //  Excluded from window click-activation (decision utilisateur, Docs/input-window-activation-design.md section 3.a):
            //  a tooltip is a popup, not an interactive window whose click should reorder nested windows.
            ActivatesOnClick = false;

#if NEVER
                Host.OnLayoutBoundsChanged += (sender, e) =>
                {
                    //this.Left = (int)e.NewValue.BottomLeft.X;
                    //this.Top = (int)e.NewValue.BottomLeft.Y;
                };

                Window.ToolTipOpened += (sender, e) =>
                {
                    if (e == this)
                    {
                        //this.Left = (int)Host.LayoutBounds.Center.X;
                        //this.Top = (int)Host.LayoutBounds.Center.Y;
                    }
                };
#endif
        }
    }

    public void DrawAtDefaultPosition(ElementDrawArgs DA) => DrawAtMousePosition(DA, DrawOffset.X, DrawOffset.Y);
    public void DrawAtMousePosition(ElementDrawArgs DA, int XOffset = 5, int YOffset = 5)
    {
        var Position = GetDrawPosition(InputTracker.Mouse.CurrentPosition, new Point(XOffset, YOffset));
        Draw(DA with { Offset = DA.Offset + Position });
    }

    internal Point GetDrawPosition(Point MousePosition, Point Offset)
    {
        if (Scale <= 0 || !float.IsFinite(Scale))
        {
            return MousePosition + Offset;
        }

        var Bounds = Desktop.ValidScreenBounds;
        var Width = (int)Math.Ceiling(RenderBounds.Width * Scale);
        var Height = (int)Math.Ceiling(RenderBounds.Height * Scale);
        var X = FitAxis(MousePosition.X, Offset.X, Width, Bounds.Left, Bounds.Right);
        var Y = FitAxis(MousePosition.Y, Offset.Y, Height, Bounds.Top, Bounds.Bottom);
        return new Point(
            GetAxisDrawOffset(X, Left, RenderBounds.Left, Bounds.Left),
            GetAxisDrawOffset(Y, Top, RenderBounds.Top, Bounds.Top));
    }

    private int GetAxisDrawOffset(int Position, int WindowOrigin, int RenderOrigin, int Min)
    {
        int Result = (int)Math.Floor((Position - WindowOrigin) / Scale - (RenderOrigin - WindowOrigin));
        if (WindowOrigin + (RenderOrigin + Result - WindowOrigin) * Scale < Min)
        {
            Result++;
        }

        return Result;
    }

    private static int FitAxis(int Mouse, int Offset, int Size, int Min, int Max)
    {
        if (Size >= Max - Min)
        {
            return Min;
        }

        var Position = Mouse + Offset;
        if (Position + Size > Max)
        {
            Position = Mouse - Offset - Size;
        }

        return Math.Clamp(Position, Min, Max - Size);
    }

    /// <summary>Draws an exiting tooltip at its frozen position, adjusted if the visible area has changed.</summary>
    internal void DrawAtFrozenPosition(ElementDrawArgs DA, Point Position)
    {
        if (Scale > 0 && float.IsFinite(Scale))
        {
            Point Origin = new(
                (int)(Left + (RenderBounds.Left + Position.X - Left) * Scale),
                (int)(Top + (RenderBounds.Top + Position.Y - Top) * Scale));
            Position = GetDrawPosition(Origin, Point.Zero);
        }

        Draw(DA with { Offset = DA.Offset + Position });
    }
}