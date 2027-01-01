using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.DragDrop;
using MonoGame.Extended;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Tests.DragDrop;

/// <summary>When a drop target is inside another one, the inner one takes what is dropped on it (ADR-0072).</summary>
public class NestedDropTargetTests
{
    private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 800, 600));
    private readonly MGDesktop _desktop;
    private readonly MGStackPanel _outer;
    private readonly MGButton _inner;
    private readonly List<MGElement> _dropped = new();
    private int _elapsedMs;
    private Point _lastMouse;

    public NestedDropTargetTests()
    {
        _desktop = new MGDesktop(_runtime);
        MGWindow window = new(_desktop, 0, 0, 200, 200);
        _outer = new MGStackPanel(window, Orientation.Vertical);
        _inner = new MGButton(window) { PreferredHeight = 40 };
        _outer.TryAddChild(_inner);
        window.SetContent(_outer);
        _desktop.Windows.Add(window);
        foreach (MGElement target in new MGElement[] { _outer, _inner })
        {
            target.AllowDrop = true;
            target.Drop += (_, _) => _dropped.Add(target);
        }

        Frame(new Point(1, 1), ButtonState.Released);
        Frame(new Point(1, 1), ButtonState.Released);
    }

    [Fact]
    public void ADropOnTheInnerTarget_GoesToIt()
    {
        DragTo(_inner.ActualLayoutBounds.Center);

        Assert.Same(_inner, Assert.Single(_dropped));
    }

    [Fact]
    public void ADropBesideTheInnerTarget_AfterCrossingIt_GoesToTheOuterOne()
    {
        Rectangle inner = _inner.ActualLayoutBounds;

        DragTo(inner.Center, new Point(inner.Center.X, inner.Bottom + 20));

        Assert.Same(_outer, Assert.Single(_dropped));
    }

    [Fact]
    public void AnInnerTargetMovedFromUnderThePointer_NoLongerTakesTheDrop()
    {
        Point point = StartDragOverTheInnerTarget();

        MoveTheInnerTargetDown();
        Frame(point + new Point(1, 0), ButtonState.Pressed);
        Frame(point + new Point(1, 0), ButtonState.Released);
        Frame(point + new Point(1, 0), ButtonState.Released);

        Assert.Same(_outer, Assert.Single(_dropped));
    }

    [Fact]
    public void AReleaseWithoutAMove_DoesNotDropOnATargetThatLeftThePointer()
    {
        Point point = StartDragOverTheInnerTarget();

        MoveTheInnerTargetDown();
        Frame(point, ButtonState.Released);
        Frame(point, ButtonState.Released);

        Assert.DoesNotContain(_inner, _dropped);
    }

    private Point StartDragOverTheInnerTarget()
    {
        Point start = new(700, 500);
        Point point = _inner.ActualLayoutBounds.Center;
        Frame(start, ButtonState.Released);
        Frame(start, ButtonState.Pressed);
        _desktop.DragDropManager.DoDragDrop(_outer, new DragDropData("item"));
        Frame(point + new Point(-2, 0), ButtonState.Pressed);
        Frame(point, ButtonState.Pressed);
        Assert.Same(_inner, _desktop.DragDropManager.CurrentDropTarget);
        return point;
    }

    // As a scroll does: the target moves, the pointer stays.
    private void MoveTheInnerTargetDown()
    {
        _inner.Margin = new Thickness(0, 80, 0, 0);
        Point point = _inner.ActualLayoutBounds.Center;
        Frame(new Point(_lastMouse.X, _lastMouse.Y), ButtonState.Pressed);
        Frame(new Point(_lastMouse.X, _lastMouse.Y), ButtonState.Pressed);
        Assert.NotEqual(point, _inner.ActualLayoutBounds.Center);
    }

    private void DragTo(params Point[] path)
    {
        Point start = new(700, 500);
        Frame(start, ButtonState.Released);
        Frame(start, ButtonState.Pressed);
        _desktop.DragDropManager.DoDragDrop(_outer, new DragDropData("item"));
        foreach (Point point in path)
        {
            Frame(point + new Point(-2, 0), ButtonState.Pressed);
            Frame(point, ButtonState.Pressed);
        }

        Frame(path[^1], ButtonState.Released);
        Frame(path[^1], ButtonState.Released);
    }

    private void Frame(Point mouse, ButtonState left)
    {
        _lastMouse = mouse;
        _elapsedMs += 16;
        _runtime.ApplyFrame(new UpdateBaseArgs(
            TimeSpan.FromMilliseconds(_elapsedMs),
            TimeSpan.FromMilliseconds(16),
            new MouseState(mouse.X, mouse.Y, 0, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            new KeyboardState()));
        _desktop.Update();
    }
}
