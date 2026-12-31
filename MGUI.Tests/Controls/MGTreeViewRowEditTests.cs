using System;
using System.Linq;
using MGUI.Core.UI;
using MGUI.Core.UI.Styling;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Xunit;

namespace MGUI.Tests.Controls;

/// <summary>
/// Editing the rows of an <see cref="MGTreeView"/> one at a time: a row is inserted at its place, and the list of visible rows that
/// keyboard navigation reads is right after any edit while being rebuilt only when it is read.
/// </summary>
public class MGTreeViewRowEditTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_Root_Row_Is_Inserted_At_Its_Place(int index)
    {
        Harness harness = Harness.Create();
        MGTreeViewItem a = harness.Item("A");
        MGTreeViewItem b = harness.Item("B");
        harness.TreeView.AddItem(a);
        harness.TreeView.AddItem(b);
        MGTreeViewItem inserted = harness.Item("X");

        harness.TreeView.InsertItem(index, inserted);
        harness.Show();

        var list = new System.Collections.Generic.List<MGTreeViewItem> { a, b };
        list.Insert(index, inserted);
        Assert.Equal(list, harness.TreeView.Items);
        Assert.Equal(list, harness.TreeView.ItemsPanel.Children);
        Assert.Equal(list, harness.TreeView.VisibleItems);
        Assert.Equal(list, harness.TreeView.Items.OrderBy(item => item.ActualLayoutBounds.Y));
        Assert.Same(harness.TreeView, inserted.OwnerTreeView);
        Assert.Equal(0, inserted.Level);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_Child_Row_Is_Inserted_At_Its_Place(int index)
    {
        Harness harness = Harness.Create();
        MGTreeViewItem parent = harness.Item("P");
        MGTreeViewItem a = harness.Item("A");
        MGTreeViewItem b = harness.Item("B");
        parent.AddItem(a);
        parent.AddItem(b);
        harness.TreeView.AddItem(parent);
        parent.IsExpanded = true;
        MGTreeViewItem inserted = harness.Item("X");

        parent.InsertItem(index, inserted);
        harness.Show();

        var list = new System.Collections.Generic.List<MGTreeViewItem> { a, b };
        list.Insert(index, inserted);
        Assert.Equal(list, parent.Items);
        Assert.Equal(list, parent.ChildrenPanel.Children);
        Assert.Equal(new[] { parent }.Concat(list), harness.TreeView.VisibleItems);
        Assert.Equal(list, parent.Items.OrderBy(item => item.ActualLayoutBounds.Y));
        Assert.Same(parent, inserted.ParentItem);
        Assert.Same(harness.TreeView, inserted.OwnerTreeView);
        Assert.Equal(1, inserted.Level);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void An_Index_Out_Of_Range_Is_Refused_And_Changes_Nothing(int index)
    {
        Harness harness = Harness.Create();
        MGTreeViewItem parent = harness.Item("P");
        MGTreeViewItem child = harness.Item("C");
        parent.AddItem(child);
        harness.TreeView.AddItem(parent);
        MGTreeViewItem other = harness.Item("O");

        Assert.Throws<ArgumentOutOfRangeException>(() => parent.InsertItem(index, other));
        Assert.Throws<ArgumentOutOfRangeException>(() => harness.TreeView.InsertItem(index, other));

        Assert.Equal(new[] { child }, parent.Items);
        Assert.Equal(new[] { parent }, harness.TreeView.Items);
        Assert.Null(other.ParentItem);
        Assert.Null(other.OwnerTreeView);
    }

    [Fact]
    public void A_Child_Moved_To_An_Index_Of_Its_Own_Parent_Counts_The_Index_Without_Itself()
    {
        Harness harness = Harness.Create();
        MGTreeViewItem parent = harness.Item("P");
        MGTreeViewItem a = harness.Item("A");
        MGTreeViewItem b = harness.Item("B");
        parent.AddItem(a);
        parent.AddItem(b);
        harness.TreeView.AddItem(parent);

        parent.InsertItem(1, a);

        Assert.Equal(new[] { b, a }, parent.Items);
        Assert.Throws<ArgumentOutOfRangeException>(() => parent.InsertItem(2, a));
        Assert.Equal(new[] { b, a }, parent.Items);
    }

    [Fact]
    public void A_Circular_Insert_Is_Refused()
    {
        Harness harness = Harness.Create();
        MGTreeViewItem parent = harness.Item("P");
        MGTreeViewItem child = harness.Item("C");
        parent.AddItem(child);

        Assert.Throws<InvalidOperationException>(() => parent.InsertItem(0, parent));
        Assert.Throws<InvalidOperationException>(() => child.InsertItem(0, parent));
        Assert.Throws<ArgumentNullException>(() => parent.InsertItem(0, null));
        Assert.Throws<ArgumentNullException>(() => harness.TreeView.InsertItem(0, null));
        Assert.Equal(new[] { child }, parent.Items);
    }

    [Fact]
    public void A_Row_Removed_Under_A_Node_Is_Skipped_By_The_Keyboard_Arrows()
    {
        Harness harness = Harness.Create();
        MGTreeViewItem parent = harness.Item("P");
        MGTreeViewItem a = harness.Item("A");
        MGTreeViewItem b = harness.Item("B");
        parent.AddItem(a);
        parent.AddItem(b);
        harness.TreeView.AddItem(parent);
        parent.IsExpanded = true;
        harness.Show();
        Assert.Equal(new[] { parent, a, b }, harness.TreeView.VisibleItems);

        parent.RemoveItem(a);

        Assert.Equal(new[] { parent, b }, harness.TreeView.VisibleItems);
        Assert.Same(b, harness.TreeView.GetNextVisibleItem(parent));
        Assert.Same(parent, harness.TreeView.GetPreviousVisibleItem(b));
        harness.TreeView.SelectItem(parent);
        Assert.True(harness.TreeView.TryHandleNavigationAction(UINavigationAction.MoveDown));
        Assert.Same(b, harness.TreeView.SelectedItem);
    }

    [Fact]
    public void Collapsing_Through_The_Property_Refreshes_The_Visible_Rows()
    {
        Harness harness = Harness.Create();
        MGTreeViewItem parent = harness.Item("P");
        MGTreeViewItem child = harness.Item("C");
        parent.AddItem(child);
        harness.TreeView.AddItem(parent);
        parent.IsExpanded = true;
        Assert.Equal(new[] { parent, child }, harness.TreeView.VisibleItems);

        parent.IsExpanded = false;

        Assert.Equal(new[] { parent }, harness.TreeView.VisibleItems);
    }

    [Fact]
    public void Many_Additions_Read_The_List_Again_Once()
    {
        Harness harness = Harness.Create();
        MGTreeViewItem parent = harness.Item("P");
        harness.TreeView.AddItem(parent);
        parent.IsExpanded = true;
        _ = harness.TreeView.VisibleItems;
        int before = harness.TreeView.VisibleItemsRebuildCount;

        for (int i = 0; i < 80; i++)
        {
            harness.TreeView.AddItem(harness.Item($"R{i}"));
            parent.AddItem(harness.Item($"C{i}"));
        }

        Assert.Equal(before, harness.TreeView.VisibleItemsRebuildCount);
        Assert.Equal(161, harness.TreeView.VisibleItems.Count);
        _ = harness.TreeView.VisibleItems;
        Assert.Equal(before + 1, harness.TreeView.VisibleItemsRebuildCount);
    }

    [Fact]
    public void The_Triangle_Follows_The_First_Child_In_And_The_Last_Child_Out()
    {
        Harness harness = Harness.Create();
        MGTreeViewItem parent = harness.Item("P");
        harness.TreeView.AddItem(parent);
        harness.Show();
        MGToggleButton triangle = parent.TraverseVisualTree<MGToggleButton>().First();
        Assert.Equal(Visibility.Hidden, triangle.Visibility);
        MGTreeViewItem child = harness.Item("C");

        parent.InsertItem(0, child);
        Assert.Equal(Visibility.Visible, triangle.Visibility);

        parent.RemoveItem(child);
        Assert.Equal(Visibility.Hidden, triangle.Visibility);
    }

    private sealed class Harness
    {
        public MGDesktop Desktop { get; }
        public MGWindow Window { get; }
        public MGTreeView TreeView { get; }

        private Harness(MGDesktop desktop, MGWindow window, MGTreeView treeView)
        {
            Desktop = desktop;
            Window = window;
            TreeView = treeView;
        }

        public static Harness Create()
        {
            GraphTestRuntime runtime = new(new Rectangle(0, 0, 640, 480));
            MGDesktop desktop = new(runtime);
            MGWindow window = new(desktop, 0, 0, 300, 400)
            {
                WindowStyle = WindowStyle.None,
                Padding = new MonoGame.Extended.Thickness(0),
            };
            MGTreeView treeView = new(window);
            window.SetContent(treeView);
            return new Harness(desktop, window, treeView);
        }

        public MGTreeViewItem Item(string header) => new(Window) { Header = header };

        public void Show()
        {
            Desktop.Windows.Add(Window);
            Desktop.Update();
            Desktop.Update();
        }
    }
}
