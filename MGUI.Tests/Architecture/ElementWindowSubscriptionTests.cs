using System.Reflection;
using System.Runtime.CompilerServices;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;

namespace MGUI.Tests.Architecture;

/// <summary>ADR-0051: an element follows the data context and the moves of its window without being kept alive by it.</summary>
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

    /// <summary>More elements than the sweep threshold, some of them collected, with a handler of the application in the middle.</summary>
    [Fact]
    public void Handlers_AreCalledInTheOrderTheySubscribed_AcrossSweeps()
    {
        var (_, window, _) = CreateWindow();
        List<int> calls = [];
        List<MGElement> kept = [];
        const int count = 1000;
        for (var i = 0; i < count; i++)
        {
            var index = i;
            MGSpacer element = new(window, 1, 1);
            element.DataContextChanged += (_, _) => calls.Add(index);
            kept.Add(element);
            CreateDroppedElements(window, 1);
            if (i == count / 2)
            {
                window.WindowDataContextChanged += (_, _) => calls.Add(-1);
            }

            if (i % 250 == 0)
            {
                CollectGarbage();
            }
        }

        window.WindowDataContext = "context";

        var expected = Enumerable.Range(0, count).ToList();
        expected.Insert(count / 2 + 1, -1);
        Assert.Equal(expected, calls);
        GC.KeepAlive(kept);
    }

    [Fact]
    public void AWindowThatNeverMoves_KeepsABoundedNumberOfSubscriptions()
    {
        var (_, window, _) = CreateWindow();
        for (var i = 0; i < 40; i++)
        {
            CreateDroppedElements(window, 250);
            CollectGarbage();
        }

        //  10,000 elements were created and none is kept: at most one threshold's worth of subscriptions, plus those created since the last collection.
        Assert.InRange(CountHandlers(window, nameof(MGWindow.OnWindowPositionChanged)), 1, 600);
        Assert.InRange(CountHandlers(window, nameof(MGWindow.WindowDataContextChanged)), 1, 600);
    }

    private static int CountHandlers(MGWindow window, string eventName)
        => ((Delegate)typeof(MGWindow).GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window))?.GetInvocationList().Length ?? 0;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CreateDroppedElements(MGWindow window, int count)
    {
        for (var i = 0; i < count; i++)
        {
            _ = new MGSpacer(window, 1, 1);
        }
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
