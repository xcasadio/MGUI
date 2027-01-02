using MGUI.Core.UI;
using MGUI.Shared.Helpers;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Orientation = MGUI.Core.UI.Orientation;

namespace MGUI.Tests.Controls;

/// <summary>
/// A press that starts somewhere else and is released over a control must not act on it: releasing a splitter drag over a slider must not
/// write its value.
/// </summary>
public class ForeignPressReleaseTests
{
    /// <summary>A point of the window that no control of these tests covers.</summary>
    private static readonly Point Elsewhere = new(380, 280);

    [Theory]
    [InlineData(Orientation.Horizontal)]
    [InlineData(Orientation.Vertical)]
    public void Slider_ReleaseOfAForeignPress_WritesNothing(Orientation orientation)
    {
        var (harness, slider) = Create(window => new MGSlider(window, 0, 100, 10, false, null, null, orientation));

        harness.PressAndRelease(Elsewhere, PointOfTrack(slider, 0.75f));

        Assert.Equal(10, slider.Value);
    }

    [Theory]
    [InlineData(Orientation.Horizontal)]
    [InlineData(Orientation.Vertical)]
    public void Slider_ClickOnTheTrack_WritesTheValue(Orientation orientation)
    {
        var (harness, slider) = Create(window => new MGSlider(window, 0, 100, 10, false, null, null, orientation));

        harness.Click(PointOfTrack(slider, 0.75f));

        Assert.InRange(slider.Value, 60, 90);
    }

    [Fact]
    public void Slider_PressOnTheTrackReleasedFurtherAlongIt_WritesTheReleasedValue()
    {
        var (harness, slider) = Create(window => new MGSlider(window, 0, 100, 10));

        harness.PressAndRelease(PointOfTrack(slider, 0.4f), PointOfTrack(slider, 0.75f));

        Assert.InRange(slider.Value, 60, 90);
    }

    [Fact]
    public void Slider_ThumbDraggedOutsideAndReleasedThere_FollowsTheDrag()
    {
        var (harness, slider) = Create(window => new MGSlider(window, 0, 100, 10));
        Point thumb = PointOfTrack(slider, 0.1f);

        harness.PressAndRelease(thumb, new Point(Elsewhere.X, Elsewhere.Y));

        Assert.Equal(100, slider.Value);
    }

    private static Point PointOfTrack(MGSlider slider, float ratio)
    {
        var bounds = slider.LayoutBounds;
        return slider.Orientation == Orientation.Horizontal
            ? new Point(bounds.Left + (int)(bounds.Width * ratio), bounds.Center.Y)
            : new Point(bounds.Center.X, bounds.Top + (int)(bounds.Height * ratio));
    }

    private static (Harness, T) Create<T>(Func<MGWindow, T> createControl) where T : MGElement
    {
        Harness harness = new();
        T control = createControl(harness.Window);
        control.HorizontalAlignment = HorizontalAlignment.Left;
        control.VerticalAlignment = VerticalAlignment.Top;
        if (control is MGSlider slider)
        {
            slider.PreferredWidth = slider.Orientation == Orientation.Horizontal ? 200 : 40;
            slider.PreferredHeight = slider.Orientation == Orientation.Horizontal ? 30 : 200;
        }

        harness.Window.SetContent(control);
        harness.Settle();
        return (harness, control);
    }

    private sealed class Harness
    {
        private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 640, 360));
        private int _elapsedMs;
        private Point _mouse = new(-50, -50);
        private ButtonState _leftButton = ButtonState.Released;

        public MGDesktop Desktop { get; }
        public MGWindow Window { get; }

        public Harness()
        {
            Desktop = new MGDesktop(_runtime);
            Window = new MGWindow(Desktop, 0, 0, 400, 300) { WindowStyle = WindowStyle.None };
            Desktop.Windows.Add(Window);
        }

        public void Settle()
        {
            Frame();
            Frame();
            Desktop.Draw();
            Frame();
        }

        public void Click(Point position) => PressAndRelease(position, position);

        public void PressAndRelease(Point press, Point release)
        {
            Mouse(press, ButtonState.Released);
            Mouse(press, ButtonState.Pressed);
            //  A first small move starts the drag while the mouse is still over what was pressed.
            Mouse(new Point(press.X + Math.Clamp(release.X - press.X, -6, 6), press.Y + Math.Clamp(release.Y - press.Y, -6, 6)), ButtonState.Pressed);
            Mouse(release, ButtonState.Pressed);
            Mouse(release, ButtonState.Released);
        }

        private void Mouse(Point position, ButtonState leftButton)
        {
            _mouse = position;
            _leftButton = leftButton;
            Frame();
            Frame();
        }

        private void Frame()
        {
            _elapsedMs += 16;
            _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_elapsedMs), TimeSpan.FromMilliseconds(16),
                new MouseState(_mouse.X, _mouse.Y, 0, _leftButton, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                default));
            Desktop.Update();
        }
    }
}
