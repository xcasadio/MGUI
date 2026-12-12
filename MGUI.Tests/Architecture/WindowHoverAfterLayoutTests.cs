using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Fixture = MGUI.Tests.Architecture.DesktopFrameAllocationMeasurements.Fixture;
using Harness = MGUI.Tests.Architecture.DesktopFrameAllocationMeasurements.Harness;

namespace MGUI.Tests.Architecture;

/// <summary>
/// ADR-0044: the hovered element is computed from the bounds an element's update writes. When a layout moves the elements, the update that
/// follows it tests the hovered element again, so an element moved under a still mouse is hovered without waiting for the mouse to move.
/// </summary>
public class WindowHoverAfterLayoutTests
{
    /// <summary>A bare window at (0, 0) holding a canvas, with a visible 10 x 10 border on it at (20, 30), the mouse still at <paramref name="mouse"/>.</summary>
    private static (Harness Harness, MGCanvas Canvas, MGBorder Border) CreateCanvasWindow(Point mouse)
    {
        Harness harness = Harness.Create(Fixture.BareWindow);
        MGCanvas canvas = new(harness.Window);
        MGBorder border = new(harness.Window) { PreferredWidth = 10, PreferredHeight = 10, CanvasLeft = 20, CanvasTop = 30 };
        Assert.True(canvas.TryAddChild(border, 20, 30));
        harness.Window.SetContent(canvas);
        harness.Frame(mouse, ButtonState.Released);
        harness.Frame(mouse, ButtonState.Released);
        harness.Frame(mouse, ButtonState.Released);
        return (harness, canvas, border);
    }

    [Fact]
    public void AnElementMovedUnderAStillMouse_IsHovered_AtTheUpdateAfterTheLayout()
    {
        //  The border's place is read from a first window, so the mouse can be put where the border goes before it moves there.
        (_, _, MGBorder probeBorder) = CreateCanvasWindow(new Point(600, 340));
        Rectangle before = probeBorder.LayoutBounds;
        Point mouse = new(before.Left + 55, before.Top + 65);

        (Harness harness, _, MGBorder border) = CreateCanvasWindow(mouse);
        Assert.Equal(before, border.LayoutBounds);
        Assert.NotSame(border, harness.Window.HoveredElement);

        border.CanvasLeft = 70;
        border.CanvasTop = 90;

        //  The update that lays the border out tests the hover on the bounds of the update before; the next one sees the new bounds.
        harness.Frame(mouse, ButtonState.Released);
        Assert.Equal(new Rectangle(before.Left + 50, before.Top + 60, 10, 10), border.LayoutBounds);
        harness.Frame(mouse, ButtonState.Released);

        Assert.Same(border, harness.Window.HoveredElement);
    }

    [Fact]
    public void AnElementMovedUnderAStillMouse_ByALayoutBetweenTwoUpdates_IsHovered_AtTheUpdateAfterTheNext()
    {
        (_, _, MGBorder probeBorder) = CreateCanvasWindow(new Point(600, 340));
        Rectangle before = probeBorder.LayoutBounds;
        Point mouse = new(before.Left + 55, before.Top + 65);

        (Harness harness, _, MGBorder border) = CreateCanvasWindow(mouse);
        Assert.NotSame(border, harness.Window.HoveredElement);

        border.CanvasLeft = 70;
        border.CanvasTop = 90;
        harness.GetDesktop().ValidateLayout();

        harness.Frame(mouse, ButtonState.Released);
        harness.Frame(mouse, ButtonState.Released);

        Assert.Same(border, harness.Window.HoveredElement);
    }

    [Fact]
    public void AWindowThatIsNotLaidOut_DoesNotTestItsHoveredElementAgain_WithAStillMouse()
    {
        (Harness harness, _, _) = CreateCanvasWindow(new Point(25, 35));
        int layouts = 0;
        harness.Window.OnLayoutUpdated += (_, _) => layouts++;
        MGElement hovered = harness.Window.HoveredElement;

        harness.Frame(new Point(25, 35), ButtonState.Released);
        harness.Frame(new Point(25, 35), ButtonState.Released);

        Assert.Equal(0, layouts);
        Assert.Same(hovered, harness.Window.HoveredElement);
    }
}
