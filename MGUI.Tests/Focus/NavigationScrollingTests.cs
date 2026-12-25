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

        for (int i = 3; i < 9; i++)
            Go(NavigationDirection.Down);
        Assert.Same(column[9], _desktop.FocusedKeyboardHandler);
        Assert.Equal(column[9].LayoutBounds.Bottom - viewer.ContentViewport.Bottom, viewer.VerticalOffset);

        float offset = viewer.VerticalOffset;
        Go(NavigationDirection.Up);
        Go(NavigationDirection.Up);
        Assert.Same(column[7], _desktop.FocusedKeyboardHandler);
        Assert.Equal(offset, viewer.VerticalOffset);
    }

    [Fact]
    public void Tab_OnlyListsWhatIsInView_TheArrowsListEverything()
    {
        var (window, viewer, column) = ScrollingColumn(rows: 20);

        List<MGElement> inView = column.Where(x => x.LayoutBounds.Top < viewer.ContentViewport.Bottom).ToList();
        Assert.Equal(inView, _desktop.NavigationService.GetFocusableElements().Where(element => element is MGButton));
        Assert.Equal(column, _desktop.NavigationService.GetDirectionalNavigationTargets().Where(element => element is MGButton));
    }

    [Fact]
    public void Tab_FromTheLastElementInView_WrapsToTheFirst_AsWithoutScrolling()
    {
        var (window, viewer, column) = ScrollingColumn(rows: 20);
        int inView = _desktop.NavigationService.GetFocusableElements().Count(element => element is MGButton);

        Focus(column[0]);
        for (int i = 1; i < inView; i++)
        {
            Tab();
            Assert.Same(column[i], _desktop.FocusedKeyboardHandler);
        }
    }

    [Fact]
    public void Tab_FromAnElementScrolledOutOfView_GoesToTheElementAfterItsPlace()
    {
        var (window, viewer, column) = ScrollingColumn(rows: 20);
        Focus(column[1]);
        Scroll(viewer, viewer.MaxVerticalOffset);

        Tab();

        Assert.Same(column.First(x => x.LayoutBounds.Bottom - viewer.VerticalOffset > viewer.ContentViewport.Top), _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void AProgrammaticFocus_DoesNotReachWhatIsOutOfView()
    {
        var (window, viewer, column) = ScrollingColumn(rows: 20);

        _desktop.QueueFocusedKeyboardHandler(column[15], KeyboardFocusSource.Programmatic);
        Frame();

        Assert.NotSame(column[15], _desktop.FocusedKeyboardHandler);
        Assert.Equal(0, viewer.VerticalOffset);
    }

    [Theory]
    [InlineData(Keys.Enter)]
    [InlineData(Keys.Space)]
    [InlineData(null)]
    public void AnElementScrolledOutOfView_IsOnlyBroughtBack_ThenActivates(Keys? key)
    {
        var (window, viewer, column) = ScrollingColumn(rows: 20);
        int clicks = Count((MGButton)column[1]);
        Focus(column[1]);
        Scroll(viewer, viewer.MaxVerticalOffset);
        Assert.Same(column[1], _desktop.FocusedKeyboardHandler);

        Activate(key);
        Assert.Equal(clicks, _clicks);
        Assert.Same(column[1], _desktop.FocusedKeyboardHandler);
        AssertInView(viewer, column[1]);

        Activate(key);
        Assert.Equal(clicks + 1, _clicks);
    }

    [Fact]
    public void Wheel_OutAndBack_KeepsTheFocus()
    {
        var (window, viewer, column) = ScrollingColumn(rows: 20);
        Focus(column[1]);

        Scroll(viewer, viewer.MaxVerticalOffset);
        Scroll(viewer, 0);

        Assert.Same(column[1], _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void ATextBoxOutOfView_DoesNotCaptureGameplayInput_AndReceivesNoText()
    {
        MGWindow window = new(_desktop, 0, 0, 300, 120) { WindowStyle = WindowStyle.None };
        MGScrollViewer viewer = new(window);
        MGStackPanel stack = new(window, Orientation.Vertical);
        MGTextBox text = new(window) { PreferredWidth = 100 };
        stack.TryAddChild(text);
        AddButtons(window, stack, new(), 20);
        viewer.SetContent(stack);
        Show(window, viewer);
        Focus(text);
        Assert.True(_desktop.ShouldCaptureGameplayInput());
        string before = text.Text;

        Scroll(viewer, viewer.MaxVerticalOffset);

        Assert.Same(text, _desktop.FocusedKeyboardHandler);
        Assert.False(_desktop.ShouldCaptureGameplayInput());
        Press(Keys.A);
        Assert.Equal(before, text.Text);

        Scroll(viewer, 0);
        Assert.True(_desktop.ShouldCaptureGameplayInput());
    }

    [Theory]
    [InlineData(200)]
    [InlineData(300)]
    public void WithAnAnimatedScroll_TheGamepadKeepsGoingForward(int milliseconds)
    {
        var (window, viewer, column) = ScrollingColumn(rows: 20);
        viewer.ScrollAnimationDuration = TimeSpan.FromMilliseconds(milliseconds);
        Focus(column[0]);

        foreach (MGElement expected in column.Skip(1))
        {
            Pad(Buttons.DPadDown);
            Assert.Equal(column.IndexOf(expected), column.IndexOf((MGElement)_desktop.FocusedKeyboardHandler));
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ARowOfWhichOnlyAnEdgeIsInView_IsATarget(int visiblePixels)
    {
        MGWindow window = new(_desktop, 0, 0, 300, 3 * 28 + visiblePixels) { WindowStyle = WindowStyle.None, Padding = new(0) };
        MGScrollViewer viewer = new(window) { Padding = new(0) };
        MGStackPanel stack = new(window, Orientation.Vertical) { Spacing = 0 };
        List<MGElement> column = new();
        for (int i = 0; i < 8; i++)
        {
            MGButton button = new(window) { PreferredWidth = 100, PreferredHeight = 20 };
            MGBorder row = new(window) { Padding = new(4), BorderThickness = new(0) };
            row.SetContent(button);
            stack.TryAddChild(row);
            column.Add(button);
        }

        viewer.SetContent(stack);
        Show(window, viewer);

        Focus(column[2]);
        Go(NavigationDirection.Down);

        Assert.Equal(3, column.IndexOf((MGElement)_desktop.FocusedKeyboardHandler));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheContentOfAnUnselectedTab_KeepsNoFocusAndNoActivation(bool inAScrollViewer)
    {
        MGWindow window = new(_desktop, 0, 0, 400, 200) { WindowStyle = WindowStyle.None };
        MGTabControl tabs = new(window);
        MGStackPanel first = new(window, Orientation.Vertical);
        MGStackPanel second = new(window, Orientation.Vertical);
        List<MGElement> hidden = new(), shown = new();
        AddButtons(window, first, hidden, 3);
        AddButtons(window, second, shown, 3);
        tabs.AddTab("One", first);
        tabs.AddTab("Two", second);
        if (inAScrollViewer)
        {
            MGScrollViewer viewer = new(window);
            MGStackPanel stack = new(window, Orientation.Vertical);
            stack.TryAddChild(tabs);
            AddButtons(window, stack, new(), 12);
            viewer.SetContent(stack);
            Show(window, viewer);
        }
        else
        {
            Show(window, tabs);
        }

        Count((MGButton)hidden[1]);
        Focus(hidden[1]);
        Assert.True(tabs.TrySelectTabAtIndex(1));
        Frame();
        Frame();

        Assert.NotSame(hidden[1], _desktop.FocusedKeyboardHandler);
        Activate(Keys.Enter);
        Activate(null);
        Assert.Equal(0, _clicks);
        Assert.DoesNotContain(_desktop.NavigationService.GetFocusableElements(), hidden.Contains);
        Assert.DoesNotContain(_desktop.NavigationService.GetDirectionalNavigationTargets(), hidden.Contains);

        Focus(shown[0]);
        for (int i = 0; i < 20; i++)
        {
            Go(i < 10 ? NavigationDirection.Down : NavigationDirection.Up);
            Assert.DoesNotContain((MGElement)_desktop.FocusedKeyboardHandler, hidden);
        }
    }

    [Fact]
    public void AMenuOfATitleAList_OkAndCancel_IsWalkedDownThenUpWithTheGamepad()
    {
        MGWindow window = new(_desktop, 0, 0, 300, 220) { WindowStyle = WindowStyle.None };
        MGStackPanel root = new(window, Orientation.Vertical);
        root.TryAddChild(new MGTextBlock(window, "Title"));
        MGScrollViewer viewer = new(window) { PreferredHeight = 70 };
        MGStackPanel rows = new(window, Orientation.Vertical);
        List<MGElement> column = new();
        AddButtons(window, rows, column, 8);
        viewer.SetContent(rows);
        root.TryAddChild(viewer);
        AddButtons(window, root, column, 2);
        Show(window, root);

        Focus(column[0]);
        foreach (MGElement expected in column.Skip(1))
        {
            Pad(Buttons.DPadDown);
            Assert.Equal(column.IndexOf(expected), column.IndexOf((MGElement)_desktop.FocusedKeyboardHandler));
        }

        foreach (MGElement expected in Enumerable.Reverse(column).Skip(1))
        {
            Pad(Buttons.DPadUp);
            Assert.Equal(column.IndexOf(expected), column.IndexOf((MGElement)_desktop.FocusedKeyboardHandler));
        }
    }

    [Fact]
    public void TwoListsSideBySide_EachKeepsItsOwnColumn()
    {
        MGWindow window = new(_desktop, 0, 0, 300, 120) { WindowStyle = WindowStyle.None };
        MGStackPanel root = new(window, Orientation.Horizontal);
        List<MGElement> left = new(), right = new();
        foreach (List<MGElement> column in new[] { left, right })
        {
            MGScrollViewer viewer = new(window);
            MGStackPanel rows = new(window, Orientation.Vertical);
            AddButtons(window, rows, column, 12);
            viewer.SetContent(rows);
            root.TryAddChild(viewer);
        }

        Show(window, root);

        Focus(left[0]);
        for (int i = 1; i < 14; i++)
        {
            Go(NavigationDirection.Down);
            Assert.Equal(Math.Min(i, 11), left.IndexOf((MGElement)_desktop.FocusedKeyboardHandler));
        }

        Go(NavigationDirection.Right);
        Assert.Contains((MGElement)_desktop.FocusedKeyboardHandler, right);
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
            editors.Add(_desktop.NavigationService.GetDirectionalNavigationTargets()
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

    private int _clicks;

    private int Count(MGButton button)
    {
        button.Command = _ => { _clicks++; return true; };
        return _clicks;
    }

    private void Scroll(MGScrollViewer viewer, float offset)
    {
        viewer.VerticalOffset = offset;
        Frame();
        Frame();
    }

    private void Press(params Keys[] keys)
    {
        Frame(new KeyboardState(keys));
        Frame();
        Frame();
    }

    private void Tab() => Press(Keys.Tab);

    private void Pad(Buttons button)
    {
        _desktop.InputTracker.GamePad.StateOverride = new GamePadState(Vector2.Zero, Vector2.Zero, 0f, 0f, button);
        Frame();
        _desktop.InputTracker.GamePad.StateOverride = new GamePadState(Vector2.Zero, Vector2.Zero, 0f, 0f, Array.Empty<Buttons>());
        Frame();
    }

    private void Activate(Keys? key)
    {
        if (key is Keys pressed)
            Press(pressed);
        else
            Pad(Buttons.A);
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

    private void Frame() => Frame(new KeyboardState());

    private void Frame(KeyboardState keyboard)
    {
        MouseState mouse = new(798, 598, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_time += 16), TimeSpan.FromMilliseconds(16), mouse, keyboard));
        _desktop.Update();
    }
}
