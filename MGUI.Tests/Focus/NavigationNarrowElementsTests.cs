using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;

namespace MGUI.Tests.Focus;

/// <summary>Up and Down do not pass over an element because it is narrower than its neighbours (ADR-0055).</summary>
public class NavigationNarrowElementsTests
{
    [Fact]
    public void Down_TakesTheNearestElementInLine_EvenWhenItsCentreIsFarAcross()
    {
        Rectangle current = new(100, 0, 300, 20);
        Rectangle[] candidates = { new(100, 25, 16, 16), new(100, 100, 300, 20) };

        Assert.Equal(0, MGDesktop.FindDirectionalNavigationTarget(current, candidates, NavigationDirection.Down));
    }

    [Fact]
    public void Down_BetweenElementsOfOneRowInLine_TakesTheNearestCentre()
    {
        Rectangle current = new(100, 0, 300, 20);
        Rectangle[] candidates = { new(100, 30, 60, 20), new(230, 30, 60, 20) };

        Assert.Equal(1, MGDesktop.FindDirectionalNavigationTarget(current, candidates, NavigationDirection.Down));
    }

    [Fact]
    public void Down_OutOfLine_StillComparesTheDistanceBetweenCentres()
    {
        Rectangle current = new(0, 0, 50, 20);
        Rectangle[] candidates = { new(300, 10, 50, 20), new(60, 60, 50, 20) };

        Assert.Equal(1, MGDesktop.FindDirectionalNavigationTarget(current, candidates, NavigationDirection.Down));
    }

    [Fact]
    public void AColumnOfMixedWidths_IsWalkedDownThenUp_WithoutSkipping()
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 800, 600));
        MGDesktop desktop = new(runtime);
        MGWindow window = new(desktop, 0, 0, 500, 400) { WindowStyle = WindowStyle.None };
        MGStackPanel stack = new(window, Orientation.Vertical);
        int[] widths = { 400, 16, 16, 400, 120, 16, 400 };
        List<MGElement> column = new();
        foreach (int width in widths)
        {
            MGButton button = new(window) { PreferredWidth = width, PreferredHeight = 20, HorizontalAlignment = HorizontalAlignment.Left };
            stack.TryAddChild(button);
            column.Add(button);
        }

        window.SetContent(stack);
        desktop.Windows.Add(window);
        Frame(runtime, desktop, 16);
        Frame(runtime, desktop, 32);

        AssertWalk(runtime, desktop, column);
    }

    [Fact]
    public void TheCheckBoxesOfAnInspector_AreReached()
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 480, 600));
        MGDesktop desktop = new(runtime);
        MGWindow window = new(desktop, 0, 0, 400, 500);
        MGInspector inspector = new(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        window.SetContent(inspector);
        desktop.Windows.Add(window);

        InspectorBuilder builder = new();
        var category = builder.Category("Query");
        category.Property("Mask", new InspectorProperty<string>(() => "Ground, Door"));
        category.Property("Enabled", new InspectorProperty<bool>(() => true, _ => true));
        category.Property("Debug", new InspectorProperty<bool>(() => false, _ => true));
        category.Property("Name", new InspectorProperty<string>(() => "Agent"));
        inspector.Tree = builder.Build();
        Frame(runtime, desktop, 16);
        Frame(runtime, desktop, 32);

        List<MGElement> editors = desktop.NavigationService.GetFocusableElements()
            .Where(element => element is MGCheckBox or MGTextBox && element.ActualLayoutBounds.Height > 0)
            .OrderBy(element => element.ActualLayoutBounds.Center.Y)
            .ToList();
        Assert.Equal(2, editors.Count(element => element is MGCheckBox));

        AssertWalk(runtime, desktop, editors);
    }

    private static void AssertWalk(GraphTestRuntime runtime, MGDesktop desktop, List<MGElement> column)
    {
        int time = 48;
        desktop.QueueFocusedKeyboardHandler(column[0], KeyboardFocusSource.Keyboard);
        Frame(runtime, desktop, time);
        Assert.Same(column[0], desktop.FocusedKeyboardHandler);

        foreach (MGElement expected in column.Skip(1))
        {
            desktop.NavigationService.NavigateTo(NavigationDirection.Down, KeyboardFocusSource.Keyboard);
            Frame(runtime, desktop, time += 16);
            Assert.Same(expected, desktop.FocusedKeyboardHandler);
        }

        foreach (MGElement expected in Enumerable.Reverse(column).Skip(1))
        {
            desktop.NavigationService.NavigateTo(NavigationDirection.Up, KeyboardFocusSource.Keyboard);
            Frame(runtime, desktop, time += 16);
            Assert.Same(expected, desktop.FocusedKeyboardHandler);
        }
    }

    private static void Frame(GraphTestRuntime runtime, MGDesktop desktop, int totalElapsedMs)
    {
        MouseState mouse = new(798, 598, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(totalElapsedMs), TimeSpan.FromMilliseconds(16), mouse, new KeyboardState()));
        desktop.Update();
    }
}
