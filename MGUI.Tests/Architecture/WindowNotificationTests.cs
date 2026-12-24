using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Shared.Helpers;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using MonoGame.Extended;

namespace MGUI.Tests.Architecture;

/// <summary>What the elements of a window receive when the data context, the position or the scale of that window changes: which ones, in which order and
/// how many times. The elements are those created for the window, attached to its tree or not (ADR-0050).</summary>
[Collection(DataBindingRegistryCollection.Name)]
public class WindowNotificationTests
{
    private static (GraphTestRuntime Runtime, MGDesktop Desktop, MGWindow Window) NewWindow()
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 1280, 720));
        MGDesktop desktop = new(runtime);
        MGWindow window = new(desktop, 20, 30, 400, 300);
        desktop.Windows.Add(window);
        return (runtime, desktop, window);
    }

    private static void Update(GraphTestRuntime runtime, MGDesktop desktop)
    {
        runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(16), TimeSpan.FromMilliseconds(16), default, default));
        desktop.Update();
    }

    private static void Move(MGWindow window, int x, int y)
    {
        window.Left += x;
        window.Top += y;
        window.ValidateWindowSizeAndPosition();
    }

    private static T Logged<T>(T element, string name, List<string> log) where T : MGElement
    {
        element.DataContextChanged += (_, _) => log.Add(name);
        return element;
    }

    [Fact]
    public void DataContextChange_ReachesTheElementsInCreationOrder_OnceEach_ThenTheWindow()
    {
        var (_, _, window) = NewWindow();
        List<string> log = new();
        Logged(window, "window", log);
        MGTextBlock last = Logged(new MGTextBlock(window, "a"), "first created, last child", log);
        MGStackPanel panel = Logged(new MGStackPanel(window, Orientation.Vertical), "panel", log);
        MGTextBlock detached = Logged(new MGTextBlock(window, "b"), "never attached", log);
        MGTextBlock overridden = Logged(new MGTextBlock(window, "c"), "overridden", log);
        MGTextBlock first = Logged(new MGTextBlock(window, "d"), "last created, first child", log);
        overridden.DataContextOverride = "own";
        panel.TryAddChild(first);
        panel.TryAddChild(overridden);
        panel.TryAddChild(last);
        window.SetContent(panel);
        log.Clear();

        window.WindowDataContext = "context";

        Assert.Equal(new[] { "first created, last child", "panel", "never attached", "last created, first child", "window" }, log);
        Assert.Equal("context", detached.DataContext);
        Assert.Equal("own", overridden.DataContext);
    }

    [Fact]
    public void DataContextChange_ReachesTheElementsOfNestedWindowsPopupsToolTipsAndMenus_Once()
    {
        var (_, _, window) = NewWindow();
        List<string> log = new();
        MGWindow nested = new(window, 0, 0, 100, 100);
        nested.SetContent(Logged(new MGTextBlock(nested, "n"), "nested", log));
        window.AddNestedWindow(nested);
        MGTextBlock host = Logged(new MGTextBlock(window, "h"), "host", log);
        window.SetContent(host);
        MGToolTip toolTip = new(window, host, 50, 20);
        toolTip.SetContent(Logged(new MGTextBlock(toolTip, "t"), "tooltip", log));
        host.ToolTip = toolTip;
        MGContextMenu menu = new(window);
        MGContextMenuButton item = menu.AddButton("item", _ => { });
        Logged(item, "menu item", log);
        host.ContextMenu = menu;
        MGWindow independent = new(window, 0, 0, 100, 100) { WindowDataContext = "own" };
        independent.SetContent(Logged(new MGTextBlock(independent, "i"), "independent", log));
        log.Clear();

        window.WindowDataContext = "context";

        Assert.Equal(new[] { "nested", "host", "tooltip", "menu item" }, log);
        Assert.Equal("context", item.DataContext);
        Assert.Equal("own", independent.DataContext);
    }

    [Fact]
    public void ANestedWindowThatClosed_NoLongerFollowsItsParent()
    {
        var (_, _, window) = NewWindow();
        List<string> log = new();
        MGWindow nested = new(window, 0, 0, 100, 100);
        nested.SetContent(Logged(new MGTextBlock(nested, "n"), "nested", log));
        window.AddNestedWindow(nested);
        Assert.True(nested.TryCloseWindow());

        window.WindowDataContext = "context";

        Assert.Empty(log);
    }

    [Fact]
    public void AnElementCreatedBeforeItIsAttached_OrDetachedThenAttachedAgain_HasTheRightContextAndBounds()
    {
        var (runtime, desktop, window) = NewWindow();
        MGStackPanel panel = new(window, Orientation.Vertical);
        MGBorder element = new(window);
        MGTextBlock child = new(window, "child");
        element.SetContent(child);
        List<string> log = new();
        Logged(child, "child", log);
        window.WindowDataContext = "one";
        Assert.Equal("one", child.DataContext);
        window.SetContent(panel);
        panel.TryAddChild(element);
        Update(runtime, desktop);
        Rectangle attached = child.LayoutBounds;
        Assert.NotEqual(Rectangle.Empty, attached);

        Assert.True(panel.TryRemoveChild(element));
        window.WindowDataContext = "two";
        Move(window, 15, 25);
        Assert.Equal(new[] { "child", "child" }, log);
        Assert.Equal(attached.GetTranslated(new Point(15, 25)), child.LayoutBounds);

        panel.TryAddChild(element);
        Update(runtime, desktop);
        Assert.Equal("two", child.DataContext);
        Assert.Equal(attached.GetTranslated(new Point(15, 25)), child.LayoutBounds);
        window.WindowDataContext = "three";
        Assert.Equal(3, log.Count);
    }

    [Fact]
    public void MovingAWindow_TranslatesEachOfItsElementsOnce_AndTheDefinitionsOfItsGrids()
    {
        var (runtime, desktop, window) = NewWindow();
        MGGrid grid = new(window);
        grid.AddRow(GridLength.CreateWeightedLength(1));
        grid.AddColumn(GridLength.CreateWeightedLength(1));
        grid.AddColumn(GridLength.CreateWeightedLength(1));
        MGTextBlock text = new(window, "text");
        grid.TryAddChild(0, 1, text);
        window.SetContent(grid);
        MGWindow nested = new(window, 40, 50, 100, 100);
        MGTextBlock nestedText = new(nested, "nested");
        nested.SetContent(nestedText);
        window.AddNestedWindow(nested);
        Update(runtime, desktop);
        Rectangle before = text.LayoutBounds, nestedBefore = nestedText.LayoutBounds;
        int left = grid.Columns[1].Left, top = grid.Rows[0].Top;
        int moves = 0, nestedMoves = 0;
        text.OnLayoutBoundsChanged += (_, _) => moves++;
        nestedText.OnLayoutBoundsChanged += (_, _) => nestedMoves++;

        Move(window, 7, 9);
        window.ValidateWindowSizeAndPosition();

        Assert.Equal(1, moves);
        Assert.Equal(before.GetTranslated(new Point(7, 9)), text.LayoutBounds);
        Assert.Equal(left + 7, grid.Columns[1].Left);
        Assert.Equal(top + 9, grid.Rows[0].Top);
        Assert.Equal(0, nestedMoves);
        Assert.Equal(nestedBefore, nestedText.LayoutBounds);

        Update(runtime, desktop);
        Assert.Equal(1, moves);
        Assert.Equal(before.GetTranslated(new Point(7, 9)), text.LayoutBounds);
    }

    [Fact]
    public void MovingAWindow_TranslatesTheContentOfItsContextMenusOnce_AndNotTheirPosition()
    {
        var (runtime, desktop, window) = NewWindow();
        MGTextBlock host = new(window, "host");
        window.SetContent(host);
        MGContextMenu menu = new(window);
        MGContextMenuButton item = menu.AddButton("item", _ => { });
        host.ContextMenu = menu;
        Update(runtime, desktop);
        Assert.True(desktop.TryOpenContextMenu(menu, new Point(100, 100)));
        Update(runtime, desktop);
        Rectangle before = item.LayoutBounds;
        int left = menu.Left;
        int moves = 0;
        item.OnLayoutBoundsChanged += (_, _) => moves++;

        Move(window, 7, 9);

        Assert.Equal(1, moves);
        Assert.Equal(before.GetTranslated(new Point(7, 9)), item.LayoutBounds);
        Assert.Equal(left, menu.Left);
    }

    [Fact]
    public void ScalingAWindow_ScalesTheDropdownOfItsComboBoxes()
    {
        var (_, _, window) = NewWindow();
        MGComboBox<string> comboBox = new(window);
        window.SetContent(comboBox);

        window.Scale = 1.5f;

        Assert.Equal(1.5f, comboBox.Dropdown.Scale);
    }

    [Fact]
    public void AHandlerMayChangeTheTree_CreateElements_AndChangeTheContextAgain_DuringANotification()
    {
        var (_, _, window) = NewWindow();
        List<string> log = new();
        MGStackPanel panel = new(window, Orientation.Vertical);
        MGTextBlock trigger = new(window, "trigger");
        MGTextBlock follower = new(window, "follower");
        panel.TryAddChild(trigger);
        panel.TryAddChild(follower);
        window.SetContent(panel);
        bool done = false;
        trigger.DataContextChanged += (_, _) =>
        {
            log.Add($"trigger {trigger.DataContext}");
            if (!done)
            {
                done = true;
                Assert.True(panel.TryRemoveChild(follower));
                for (int i = 0; i < 100; i++)
                {
                    int index = i;
                    MGTextBlock created = new(window, "created");
                    if (index == 0)
                    {
                        created.DataContextChanged += (_, _) => log.Add($"created {created.DataContext}");
                    }

                    panel.TryAddChild(created);
                }

                window.WindowDataContext = "two";
            }
        };
        follower.DataContextChanged += (_, _) => log.Add($"follower {follower.DataContext}");

        window.WindowDataContext = "one";

        //  The elements created by a handler are not part of the notification in progress, but of the next one, nested here.
        Assert.Equal(new[] { "trigger one", "trigger two", "follower two", "created two", "follower two" }, log);
    }

    private static MGElement HeaderOf(MGWrappedContextMenuItem item)
        => (MGElement)typeof(MGWrappedContextMenuItem)
            .GetProperty("HeaderPresenter", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(item)!;

    [Fact]
    public void AnItemOfAContextMenu_FollowsTheMenu_AndCatchesUpWhenItIsAddedAgain()
    {
        var (_, desktop, window) = NewWindow();
        MGContextMenu menu = new(window);
        MGContextMenuButton item = menu.AddButton("item", _ => { });
        int computed = 0;
        item.ComputeIsVisible = () => { computed++; return true; };
        Assert.True(desktop.TryOpenContextMenu(menu, new Point(10, 10)));
        Assert.Equal(1, computed);
        menu.HeaderSize = new Size(20, 21);
        Assert.Equal(20, HeaderOf(item).PreferredWidth);

        MGButton wrapper = item.ContentWrapper;
        Assert.True(menu.Items.Remove(item));
        menu.HeaderSize = new Size(30, 31);
        menu.ButtonWrapperTemplate = m => new MGButton(m);
        menu.Items.Add(item);

        Assert.Equal(30, HeaderOf(item).PreferredWidth);
        Assert.Equal(31, HeaderOf(item).PreferredHeight);
        Assert.NotSame(wrapper, item.ContentWrapper);
        Assert.Equal(2, computed);
        Assert.True(menu.TryCloseContextMenu());
        Assert.True(desktop.TryOpenContextMenu(menu, new Point(10, 10)));
        Assert.Equal(3, computed);
    }

    [Fact]
    public void AnItemRemovedFromAContextMenu_ThenAddedAgainWhileTheMenuOpens_ComputesItsVisibilityForThatOpening()
    {
        var (_, desktop, window) = NewWindow();
        MGContextMenu menu = new(window);
        menu.AddButton("other", _ => { });
        MGContextMenuButton item = menu.AddButton("item", _ => { });
        item.ComputeIsVisible = () => false;
        Assert.True(menu.Items.Remove(item));
        menu.ContextMenuOpening += (_, _) => menu.Items.Add(item);

        Assert.True(desktop.TryOpenContextMenu(menu, new Point(10, 10)));

        Assert.Equal(Visibility.Collapsed, item.Visibility);
    }

    /// <summary>The file watcher of the designer raises its events on a thread of the pool, where no element may be created: the window lists its elements without a lock.</summary>
    [Fact]
    public void AChangeOfTheFileOfAXamlDesigner_IsAppliedByItsNextUpdate_NotByTheThreadOfTheWatcher()
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"mgui-designer-{Guid.NewGuid():N}.xaml");
        System.IO.File.WriteAllText(path, "<TextBlock Text=\"from file\" />");
        try
        {
            var (runtime, desktop, window) = NewWindow();
            MGXAMLDesigner designer = new(window);
            window.SetContent(designer);
            designer.FromFilePath = path;
            Assert.True(designer.TabControlComponent.TrySelectTabAtIndex(1));
            Assert.True(designer.IsReadingInputFromFile);
            Update(runtime, desktop);
            MGElement before = designer.MarkupPresenter.Content;
            int entries = window.FollowingElementEntryCount;

            RaiseChangedFromAnotherThread(designer, path);
            Assert.Same(before, designer.MarkupPresenter.Content);
            Assert.Equal(entries, window.FollowingElementEntryCount);

            Update(runtime, desktop);
            MGElement after = designer.MarkupPresenter.Content;
            Assert.NotSame(before, after);
            Update(runtime, desktop);
            Assert.Same(after, designer.MarkupPresenter.Content);

            designer.FromFileAutoRefreshCheckBox.IsChecked = false;
            RaiseChangedFromAnotherThread(designer, path);
            Update(runtime, desktop);
            Assert.Same(after, designer.MarkupPresenter.Content);
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    private static void RaiseChangedFromAnotherThread(MGXAMLDesigner designer, string path)
    {
        const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        object watcher = typeof(MGXAMLDesigner).GetProperty("FileWatcher", Flags)!.GetValue(designer)!;
        System.IO.FileSystemEventArgs args = new(System.IO.WatcherChangeTypes.Changed, System.IO.Path.GetDirectoryName(path)!, System.IO.Path.GetFileName(path));
        Thread thread = new(() => typeof(System.IO.FileSystemWatcher).GetMethod("OnChanged", Flags)!.Invoke(watcher, new object[] { args }));
        thread.Start();
        thread.Join();
    }
}
