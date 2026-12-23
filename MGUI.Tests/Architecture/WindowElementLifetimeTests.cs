using System.Runtime.CompilerServices;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Shared.Helpers;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using MonoGame.Extended;
using Thickness = MonoGame.Extended.Thickness;

namespace MGUI.Tests.Architecture;

/// <summary>An element that left the tree of its window, or never entered it, is collected while that window stays open: nothing that lives as long as the window
/// keeps it (ADR-0050).</summary>
[Collection(DataBindingRegistryCollection.Name)]
public class WindowElementLifetimeTests
{
    private sealed class Harness
    {
        public GraphTestRuntime Runtime { get; } = new(new Rectangle(0, 0, 1280, 720));
        public MGDesktop Desktop { get; }
        public MGWindow Window { get; }
        public MGStackPanel Panel { get; }

        public Harness()
        {
            Desktop = new(Runtime);
            Window = new(Desktop, 20, 30, 400, 300);
            Panel = new(Window, Orientation.Vertical);
            Window.SetContent(Panel);
            Desktop.Windows.Add(Window);
        }

        public void Frame()
        {
            Runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(16), TimeSpan.FromMilliseconds(16), default, default));
            Desktop.Update();
            Desktop.Draw(new GraphNoOpDrawTransaction(Runtime, DrawSettings.Default));
        }
    }

    private static void CollectGarbage()
    {
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        GC.Collect();
    }

    private static MGElement Create(string kind, MGWindow window)
    {
        switch (kind)
        {
            case "TextBlock": return new MGTextBlock(window, "text");
            case "Subtree":
                MGBorder border = new(window);
                MGStackPanel panel = new(window, Orientation.Horizontal);
                panel.TryAddChild(new MGTextBlock(window, "text"));
                panel.TryAddChild(new MGButton(window, _ => { }));
                border.SetContent(panel);
                return border;
            case "Grid":
                MGGrid grid = new(window);
                grid.AddRow(GridLength.CreateWeightedLength(1));
                grid.AddColumn(GridLength.CreateWeightedLength(1));
                grid.TryAddChild(0, 0, new MGTextBlock(window, "cell"));
                return grid;
            case "NamedImage": return new MGImage(window, "NoSuchTexture");
            case "TextBox": return new MGTextBox(window) { Text = "text" };
            case "CheckBox": return new MGCheckBox(window);
            case "Slider": return new MGSlider(window, 0, 10, 5);
            case "NumericUpDown": return new MGNumericUpDown(window);
            case "ScrollViewer":
                MGScrollViewer viewer = new(window);
                viewer.SetContent(new MGTextBlock(window, "scrolled"));
                return viewer;
            case "Expander": return new MGExpander(window);
            case "TabControl":
                MGTabControl tabs = new(window);
                tabs.AddTab("one", new MGTextBlock(window, "one"));
                return tabs;
            case "ListBox":
                MGListBox<string> listBox = new(window);
                listBox.SetItemsSource(new List<string> { "a", "b" });
                return listBox;
            case "ListView": return new MGListView<string>(window);
            case "TreeView":
                MGTreeView tree = new(window);
                return tree;
            case "ComboBox":
                MGComboBox<string> comboBox = new(window);
                comboBox.SetItemsSource(new List<string> { "a", "b" });
                return comboBox;
            case "ToolTipHost":
                MGTextBlock toolTipHost = new(window, "host");
                MGToolTip toolTip = new(window, toolTipHost, 50, 20);
                toolTip.SetContent(new MGTextBlock(toolTip, "tooltip"));
                toolTipHost.ToolTip = toolTip;
                return toolTipHost;
            case "ContextMenuHost":
                MGTextBlock menuHost = new(window, "host");
                MGContextMenu menu = new(window);
                menu.AddButton("item", _ => menuHost.Text = "clicked");
                menuHost.ContextMenu = menu;
                return menuHost;
            case "PropertyGrid": return new MGPropertyGrid(window);
            case "ColorPicker": return new MGColorPicker(window);
            case "ColorField": return new MGColorField(window);
            case "XamlDesigner": return new MGXAMLDesigner(window);
            default: throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }
    }

    public static TheoryData<string> Kinds => new()
    {
        "TextBlock", "Subtree", "Grid", "NamedImage", "TextBox", "CheckBox", "Slider", "NumericUpDown", "ScrollViewer", "Expander", "TabControl", "ListBox", "ListView",
        "TreeView", "ComboBox", "ToolTipHost", "ContextMenuHost", "PropertyGrid", "ColorPicker", "ColorField", "XamlDesigner"
    };

    /// <summary>The element and everything below it.</summary>
    private static List<WeakReference> ReferencesTo(MGElement element)
        => element.TraverseVisualTree(true, true, true, true).Select(x => new WeakReference(x)).ToList();

    private static void AssertCollected(List<WeakReference> references)
    {
        CollectGarbage();
        List<string> alive = references.Where(x => x.IsAlive).Select(x => x.Target?.ToString() ?? "?").ToList();
        Assert.True(alive.Count == 0, $"{alive.Count} of {references.Count} elements are still alive: {string.Join(", ", alive.Take(5))}");
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void AnElementRemovedFromAnOpenWindow_IsCollected(string kind)
    {
        Harness harness = new();
        List<WeakReference> references = AddThenRemove(harness, kind);
        harness.Frame();
        AssertCollected(references);
        GC.KeepAlive(harness);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> AddThenRemove(Harness harness, string kind)
    {
        MGElement element = Create(kind, harness.Window);
        Assert.True(harness.Panel.TryAddChild(element));
        harness.Frame();
        harness.Frame();
        List<WeakReference> references = ReferencesTo(element);
        Assert.True(harness.Panel.TryRemoveChild(element));
        harness.Frame();
        return references;
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void AnElementCreatedForAWindowButNeverAttached_IsCollected(string kind)
    {
        Harness harness = new();
        List<WeakReference> references = CreateOnly(harness, kind);
        AssertCollected(references);
        GC.KeepAlive(harness);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> CreateOnly(Harness harness, string kind) => ReferencesTo(Create(kind, harness.Window));

    [Fact]
    public void TheRowsOfAListRebuiltManyTimes_AreCollected_AndTheWindowKeepsNoTraceOfThem()
    {
        Harness harness = new();
        MGListBox<string> listBox = new(harness.Window);
        harness.Panel.TryAddChild(listBox);
        Rebuild(harness, listBox);
        CollectGarbage();
        int entries = harness.Window.FollowingElementEntryCount;

        List<WeakReference> references = new();
        for (int i = 0; i < 20; i++)
        {
            references.AddRange(Rebuild(harness, listBox));
        }

        Rebuild(harness, listBox);
        AssertCollected(references);

        harness.Window.WindowDataContext = "context";
        Assert.InRange(harness.Window.FollowingElementEntryCount, 1, entries);
        GC.KeepAlive(harness);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> Rebuild(Harness harness, MGListBox<string> listBox)
    {
        listBox.SetItemsSource(Enumerable.Range(0, 50).Select(x => $"item {x}").ToList());
        harness.Frame();
        return listBox.ListBoxItems.SelectMany(x => ReferencesTo(x.ContentPresenter)).ToList();
    }

    [Fact]
    public void TheItemsOfAContextMenuRebuiltByItsFactory_AreCollected()
    {
        Harness harness = new();
        MGContextMenu menu = new(harness.Window)
        {
            ItemsFactory = m =>
            {
                m.AddButton("button", _ => { });
                m.AddCheckBox("toggle", true);
                m.AddRadioButton("radio", "group");
                m.AddSeparator();
            }
        };
        List<WeakReference> references = OpenAndClose(harness, menu);
        OpenAndClose(harness, menu);
        AssertCollected(references);
        GC.KeepAlive(harness);
        GC.KeepAlive(menu);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> OpenAndClose(Harness harness, MGContextMenu menu)
    {
        Assert.True(harness.Desktop.TryOpenContextMenu(menu, new Point(10, 10)));
        harness.Frame();
        List<WeakReference> references = menu.Items.SelectMany(ReferencesTo).ToList();
        Assert.True(menu.TryCloseContextMenu());
        harness.Frame();
        return references;
    }

    [Fact]
    public void ANotificationOfTheWindow_AllocatesNothing_EvenWhenItDropsCollectedElements()
    {
        Harness harness = new();
        for (int i = 0; i < 200; i++)
        {
            harness.Panel.TryAddChild(new MGTextBlock(harness.Window, "text"));
            _ = new MGTextBlock(harness.Window, "dropped");
        }

        harness.Frame();
        MGWindow window = harness.Window;
        object one = "one", two = "two";
        void Notify()
        {
            window.WindowDataContext = one;
            window.WindowDataContext = two;
            window.Left++;
            window.ValidateWindowSizeAndPosition();
        }

        Notify();
        for (int i = 0; i < 200; i++)
        {
            _ = new MGTextBlock(window, "dropped");
        }

        CollectGarbage();
        int entries = window.FollowingElementEntryCount;
        long before = AllocationWindow.Start();
        Notify();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(window.FollowingElementEntryCount < entries);
        Assert.Equal(0, bytes);
    }

    [Fact]
    public void AListOfWeakElements_KeepsItsOrder_WhileItIsEnumeratedChangedAndCompacted()
    {
        WeakElementList<string> list = new();
        List<string> kept = Enumerable.Range(0, 100).Select(x => new string($"kept {x}")).ToList();
        foreach (string item in kept)
        {
            AddDropped(list);
            list.Add(item);
        }

        CollectGarbage();
        List<string> outer = new();
        int inner = 0;
        foreach (string item in list)
        {
            outer.Add(item);
            if (outer.Count <= 40)
            {
                AddDropped(list);
                list.Add(item);
                foreach (string _ in list)
                {
                    inner++;
                }
            }
        }

        Assert.Equal(kept, outer);
        Assert.True(inner >= Enumerable.Range(101, 40).Sum());
        CollectGarbage();
        List<string> after = new();
        foreach (string item in list)
        {
            after.Add(item);
        }

        Assert.Equal(kept.Concat(kept.Take(40)), after);
        Assert.Equal(140, list.EntryCount);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddDropped(WeakElementList<string> list) => list.Add(new string('x', 3));
}
