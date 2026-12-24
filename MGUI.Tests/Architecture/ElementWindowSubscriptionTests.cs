using System.Runtime.CompilerServices;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;

namespace MGUI.Tests.Architecture;

/// <summary>ADR-0050: an element follows the data context and the moves of its window without being kept alive by it.</summary>
public class ElementWindowSubscriptionTests
{
    [Fact]
    public void ARemovedElement_IsCollected_WhileItsWindowLives()
    {
        var (desktop, window, panel) = CreateWindow();

        var (row, data) = AddAndRemoveRow(desktop, window, panel);
        CollectGarbage();

        Assert.False(row.IsAlive, "The removed element is still alive.");
        Assert.False(data.IsAlive, "The data of the removed element is still alive.");
        GC.KeepAlive(window);
    }

    [Fact]
    public void AnAttachedElement_StillFollowsTheDataContextAndTheMovesOfItsWindow()
    {
        var (desktop, window, panel) = CreateWindow();
        MGTextBlock row = new(window, "row");
        Assert.True(panel.TryAddChild(row));
        desktop.Update();
        CollectGarbage();

        List<object> received = [];
        List<string> notified = [];
        row.DataContextChanged += (_, e) => received.Add(e);
        row.PropertyChanged += (_, e) => notified.Add(e.PropertyName);
        window.WindowDataContext = "context";

        Assert.Equal(["context"], received);
        Assert.Contains(nameof(MGElement.DataContext), notified);
        Assert.Equal("context", row.DataContext);

        var before = row.LayoutBounds;
        Assert.NotEqual(Rectangle.Empty, before);
        window.RaiseMoved(new Point(10, 20), new Point(40, 25));
        Assert.Equal(new Rectangle(before.X + 30, before.Y + 5, before.Width, before.Height), row.LayoutBounds);
    }

    [Fact]
    public void AnElementWithItsOwnDataContext_IgnoresTheOneOfItsWindow()
    {
        var (_, window, _) = CreateWindow();
        MGTextBlock row = new(window, "row") { DataContextOverride = "own" };
        var received = 0;
        row.DataContextChanged += (_, _) => received++;

        window.WindowDataContext = "context";

        Assert.Equal(0, received);
        Assert.Equal("own", row.DataContext);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Row, WeakReference Data) AddAndRemoveRow(MGDesktop desktop, MGWindow window, MGStackPanel panel)
    {
        object data = new();
        MGTextBlock row = new(window, "row") { Tag = data };
        Assert.True(panel.TryAddChild(row));
        desktop.Update();
        Assert.True(panel.TryRemoveChild(row));
        desktop.Update();
        return (new(row), new(data));
    }

    private static void CollectGarbage()
    {
        for (var i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    private static (MGDesktop Desktop, MovableWindow Window, MGStackPanel Panel) CreateWindow()
    {
        MGDesktop desktop = new(new GraphTestRuntime(new Rectangle(0, 0, 640, 360)));
        MovableWindow window = new(desktop);
        MGStackPanel panel = new(window, Orientation.Vertical);
        window.SetContent(panel);
        desktop.Windows.Add(window);
        desktop.Update();
        return (desktop, window, panel);
    }

    private sealed class MovableWindow(MGDesktop desktop) : MGWindow(desktop, 10, 20, 400, 260)
    {
        public void RaiseMoved(Point previous, Point current) => InvokeWindowPositionChanged(previous, current);
    }
}
