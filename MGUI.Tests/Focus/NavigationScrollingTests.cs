using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;

namespace MGUI.Tests.Focus;

/// <summary>Navigation in a ScrollViewer: what the scrolling hides is still a target, and focus scrolls only as far as needed (ADR-0056).</summary>
public class NavigationScrollingTests
{
    private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 800, 600));
    private readonly MGDesktop _desktop;
    private int _time;

    public NavigationScrollingTests() => _desktop = new MGDesktop(_runtime);

    [Fact]
    public void AScrollingColumn_IsWalkedDownThenUp_WithoutSkipping()
    {
        var (window, viewer, column) = ScrollingColumn(rows: 20);

        Focus(column[0]);
        foreach (MGElement expected in column.Skip(1))
        {
            Go(NavigationDirection.Down);
            Assert.Same(expected, _desktop.FocusedKeyboardHandler);
            AssertInView(viewer, expected);
        }

        foreach (MGElement expected in Enumerable.Reverse(column).Skip(1))
        {
            Go(NavigationDirection.Up);
            Assert.Same(expected, _desktop.FocusedKeyboardHandler);
            AssertInView(viewer, expected);
        }
    }

    [Fact]
    public void Focus_OnAnElementInView_DoesNotScroll_AndOutOfViewScrollsTheLeast()
    {
        var (window, viewer, column) = ScrollingColumn(rows: 20);

        Focus(column[3]);
        Assert.Equal(0, viewer.VerticalOffset);

        Focus(column[9]);
        Assert.Equal(column[9].LayoutBounds.Bottom - viewer.ContentViewport.Bottom, viewer.VerticalOffset);

        float offset = viewer.VerticalOffset;
        Focus(column[7]);
        Assert.Equal(offset, viewer.VerticalOffset);
    }

    [Fact]
    public void Tab_WalksTheWholeColumn_InOrder()
    {
        var (window, viewer, column) = ScrollingColumn(rows: 20);

        Assert.Equal(column, _desktop.NavigationService.GetFocusableElements().Where(element => element is MGButton));
    }

    [Fact]
    public void Down_EntersAndLeavesAnInnerScrollViewer_AfterWalkingAllOfIt()
    {
        MGWindow window = new(_desktop, 0, 0, 300, 200) { WindowStyle = WindowStyle.None };
        MGScrollViewer outer = new(window);
        MGStackPanel stack = new(window, Orientation.Vertical);
        List<MGElement> column = new();
        AddButtons(window, stack, column, 8);
        MGScrollViewer inner = new(window) { PreferredHeight = 60 };
        MGStackPanel innerStack = new(window, Orientation.Vertical);
        AddButtons(window, innerStack, column, 8);
        inner.SetContent(innerStack);
        stack.TryAddChild(inner);
        AddButtons(window, stack, column, 8);
        outer.SetContent(stack);
        Show(window, outer);

        Focus(column[0]);
        foreach (MGElement expected in column.Skip(1))
        {
            Go(NavigationDirection.Down);
            Assert.Equal(column.IndexOf(expected), column.IndexOf((MGElement)_desktop.FocusedKeyboardHandler));
        }

        foreach (MGElement expected in Enumerable.Reverse(column).Skip(1))
        {
            Go(NavigationDirection.Up);
            Assert.Equal(column.IndexOf(expected), column.IndexOf((MGElement)_desktop.FocusedKeyboardHandler));
        }
    }

    [Fact]
    public void AHiddenRow_DoesNotWinOverTheElementInViewUnderTheViewer_FromOutsideIt()
    {
        MGWindow window = new(_desktop, 0, 0, 300, 200) { WindowStyle = WindowStyle.None };
        MGStackPanel root = new(window, Orientation.Vertical);
        MGScrollViewer viewer = new(window) { PreferredHeight = 60 };
        MGStackPanel rows = new(window, Orientation.Vertical);
        List<MGElement> hidden = new();
        AddButtons(window, rows, hidden, 8);
        viewer.SetContent(rows);
        root.TryAddChild(viewer);
        List<MGElement> below = new();
        AddButtons(window, root, below, 2);
        Show(window, root);

        Focus(below[1]);
        Go(NavigationDirection.Up);
        Assert.Same(below[0], _desktop.FocusedKeyboardHandler);
        Assert.Equal(0, viewer.VerticalOffset);
    }

    [Theory]
    [InlineData(260)]
    [InlineData(180)]
    public void AScrollingInspector_IsWalkedDownThenUp_WithoutSkippingARow(int height)
    {
        MGWindow window = new(_desktop, 0, 0, 400, height);
        MGInspector inspector = new(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        window.SetContent(inspector);
        InspectorBuilder builder = new();
        var category = builder.Category("Rows");
        for (int i = 0; i < 20; i++)
        {
            if (i % 2 == 0)
                category.Property($"Text{i}", new InspectorProperty<string>(() => "Value"));
            else
                category.Property($"Flag{i}", new InspectorProperty<bool>(() => true, _ => true));
        }

        inspector.Tree = builder.Build();
        _desktop.Windows.Add(window);
        Frame();
        Frame();

        List<MGElement> editors = new();
        for (int i = 0; i < 20; i++)
        {
            Assert.True(inspector.Tree.TryFind($"Rows/{(i % 2 == 0 ? "Text" : "Flag")}{i}", out var node));
            Assert.True(inspector.TryGetRow(node, out var row));
            editors.Add(_desktop.NavigationService.GetFocusableElements()
                .Single(element => element is MGCheckBox or MGTextBox && row.Root.IsSelfOrAncestorOf(element)));
        }

        Focus(editors[0]);
        foreach (MGElement expected in editors.Skip(1))
        {
            Go(NavigationDirection.Down);
            Assert.Equal(editors.IndexOf(expected), editors.IndexOf((MGElement)_desktop.FocusedKeyboardHandler));
        }

        foreach (MGElement expected in Enumerable.Reverse(editors).Skip(1))
        {
            Go(NavigationDirection.Up);
            Assert.Equal(editors.IndexOf(expected), editors.IndexOf((MGElement)_desktop.FocusedKeyboardHandler));
        }
    }

    private (MGWindow, MGScrollViewer, List<MGElement>) ScrollingColumn(int rows)
    {
        MGWindow window = new(_desktop, 0, 0, 300, 120) { WindowStyle = WindowStyle.None };
        MGScrollViewer viewer = new(window);
        MGStackPanel stack = new(window, Orientation.Vertical);
        List<MGElement> column = new();
        AddButtons(window, stack, column, rows);
        viewer.SetContent(stack);
        Show(window, viewer);
        return (window, viewer, column);
    }

    private static void AddButtons(MGWindow window, MGStackPanel stack, List<MGElement> column, int count)
    {
        for (int i = 0; i < count; i++)
        {
            MGButton button = new(window) { PreferredWidth = 100, PreferredHeight = 20, HorizontalAlignment = HorizontalAlignment.Left };
            stack.TryAddChild(button);
            column.Add(button);
        }
    }

    private void Show(MGWindow window, MGElement content)
    {
        window.SetContent(content);
        Show(window);
    }

    private void Show(MGWindow window)
    {
        _desktop.Windows.Add(window);
        Frame();
        Frame();
    }

    private void Focus(MGElement element)
    {
        _desktop.QueueFocusedKeyboardHandler(element, KeyboardFocusSource.Keyboard);
        Frame();
        Frame();
        Assert.Same(element, _desktop.FocusedKeyboardHandler);
    }

    private void Go(NavigationDirection direction)
    {
        _desktop.NavigationService.NavigateTo(direction, KeyboardFocusSource.Keyboard);
        Frame();
        Frame();
    }

    private static void AssertInView(MGScrollViewer viewer, MGElement element)
    {
        int top = element.LayoutBounds.Top - (int)Math.Round(viewer.VerticalOffset);
        Assert.InRange(top, viewer.ContentViewport.Top, viewer.ContentViewport.Bottom - element.LayoutBounds.Height);
    }

    private void Frame()
    {
        MouseState mouse = new(798, 598, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_time += 16), TimeSpan.FromMilliseconds(16), mouse, new KeyboardState()));
        _desktop.Update();
    }
}
