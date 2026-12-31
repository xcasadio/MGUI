using System;
using System.Collections.Generic;
using System.Linq;
using MGUI.Core.UI;
using MGUI.Core.UI.Animation;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Shared.Assets;
using MGUI.Shared.Input.Mouse;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace MGUI.Tests.Architecture;

/// <summary>
/// A laid out child of a <see cref="MGStackPanel"/> that only slides is translated instead of arranged again, and ends with exactly the
/// rectangles a computation from scratch gives it. Every other case is arranged in full.
/// </summary>
public class StackPanelShiftTests
{
    [Fact]
    public void Removing_The_First_Of_1000_Rows_Arranges_None_Of_The_Following_Ones()
    {
        Harness harness = Harness.Create();
        MGTreeView tree = harness.Tree();
        List<MGTreeViewItem> rows = Enumerable.Range(0, 1000).Select(index => harness.Row($"Row {index}")).ToList();
        foreach (MGTreeViewItem row in rows)
        {
            tree.AddItem(row);
        }

        harness.Settle();
        List<MGElement> following = rows.Skip(1).SelectMany(Subtree).ToList();
        int[] passes = following.Select(element => element.LayoutPassCount).ToArray();
        int[] measures = following.Select(element => element.MeasurePassCount).ToArray();
        int top = rows[1].LayoutBounds.Top;

        tree.RemoveItem(rows[0]);
        harness.Settle();

        Assert.Equal(rows[0].LayoutBounds.Top, rows[1].LayoutBounds.Top);
        Assert.True(rows[1].LayoutBounds.Top < top);
        Assert.Equal(passes, following.Select(element => element.LayoutPassCount));
        Assert.Equal(measures, following.Select(element => element.MeasurePassCount));
        harness.AssertSameAsFromScratch();
    }

    [Fact]
    public void Inserting_A_Row_At_The_Top_Shifts_The_Following_Ones_To_The_Same_Rectangles()
    {
        Harness harness = Harness.Create();
        MGTreeView tree = harness.Tree();
        List<MGTreeViewItem> rows = Enumerable.Range(0, 5).Select(index => harness.Row($"Row {index}")).ToList();
        foreach (MGTreeViewItem row in rows)
        {
            tree.AddItem(row);
        }

        harness.Settle();
        int passes = rows[3].LayoutPassCount;

        tree.InsertItem(0, harness.Row("New"));
        harness.Settle();

        Assert.Equal(passes, rows[3].LayoutPassCount);
        harness.AssertSameAsFromScratch();
    }

    [Fact]
    public void Rows_With_Every_Kind_Of_Content_End_Where_A_Computation_From_Scratch_Puts_Them()
    {
        Harness harness = Harness.Create();
        MGStackPanel stack = new(harness.Window, Orientation.Vertical) { Spacing = 3 };
        harness.Window.SetContent(stack);
        MGTextBlock first = new(harness.Window, "First");
        stack.TryAddChild(first);
        stack.TryAddChild(new MGTextBlock(harness.Window, "A text that wraps over several lines because it is rather long to fit on one line of this window") { WrapText = true });
        stack.TryAddChild(new MGImage(harness.Window, new FakeImage(), Stretch: Stretch.Uniform) { PreferredWidth = 24, PreferredHeight = 24 });
        MGGrid grid = new(harness.Window);
        grid.AddRow(GridLength.Auto);
        grid.AddColumn(GridLength.Auto);
        grid.AddColumn(GridLength.CreateWeightedLength(1));
        grid.TryAddChild(0, 0, new MGTextBlock(harness.Window, "Cell"));
        grid.TryAddChild(0, 1, new MGRectangle(harness.Window, 10, 10, Color.Red, 1, Color.Blue));
        stack.TryAddChild(grid);
        MGTreeView tree = new(harness.Window);
        MGTreeViewItem parent = harness.Row("Parent");
        parent.AddItem(harness.Row("Child"));
        parent.IsExpanded = true;
        MGTreeViewItem closed = harness.Row("Closed");
        closed.AddItem(harness.Row("Hidden child"));
        tree.AddItem(parent);
        tree.AddItem(closed);
        stack.TryAddChild(tree);
        stack.TryAddChild(new MGBorder(harness.Window) { HorizontalAlignment = HorizontalAlignment.Stretch, PreferredHeight = 12 });
        stack.TryAddChild(new MGSpacer(harness.Window, 10, 8));
        stack.TryAddChild(new MGSeparator(harness.Window, Orientation.Horizontal));
        harness.Settle();
        MGElement last = stack.Children[^1];
        int top = grid.LayoutBounds.Top;
        int gridPasses = grid.LayoutPassCount;
        int lastPasses = last.LayoutPassCount;

        stack.TryRemoveChild(first);
        harness.Settle();

        Assert.True(grid.LayoutBounds.Top < top);
        //  A grid is arranged in full, the others are shifted.
        Assert.True(grid.LayoutPassCount > gridPasses);
        Assert.Equal(lastPasses, last.LayoutPassCount);
        harness.AssertSameAsFromScratch();
    }

    [Fact]
    public void Collapsed_Rows_Of_A_Tree_Are_Shifted_With_Their_Hidden_Children()
    {
        Harness harness = Harness.Create();
        MGTreeView tree = harness.Tree();
        MGTreeViewItem first = harness.Row("First");
        MGTreeViewItem closed = harness.Row("Closed");
        MGTreeViewItem child = harness.Row("Child");
        closed.AddItem(child);
        closed.IsExpanded = true;
        tree.AddItem(first);
        tree.AddItem(closed);
        harness.Settle();
        closed.IsExpanded = false;
        harness.Settle();

        tree.RemoveItem(first);
        harness.Settle();
        harness.AssertSameAsFromScratch();
        closed.IsExpanded = true;
        harness.Settle();

        harness.AssertSameAsFromScratch();
    }

    [Fact]
    public void Rows_Of_A_Scrolled_Tree_Are_Shifted_To_The_Same_Rectangles()
    {
        Harness harness = Harness.Create();
        MGTreeView tree = harness.Tree();
        List<MGTreeViewItem> rows = Enumerable.Range(0, 60).Select(index => harness.Row($"Row {index}")).ToList();
        foreach (MGTreeViewItem row in rows)
        {
            tree.AddItem(row);
        }

        harness.Settle();
        tree.ScrollViewer.VerticalOffset = 300;
        harness.Settle();
        int passes = rows[40].LayoutPassCount;

        tree.RemoveItem(rows[2]);
        harness.Settle();

        Assert.Equal(passes, rows[40].LayoutPassCount);
        harness.AssertSameAsFromScratch();
    }

    [Fact]
    public void A_Shifted_Row_Is_Clicked_And_Hovered_At_Its_New_Place()
    {
        Harness harness = Harness.Create();
        MGTreeView tree = harness.Tree();
        List<MGTreeViewItem> rows = Enumerable.Range(0, 4).Select(index => harness.Row($"Row {index}")).ToList();
        foreach (MGTreeViewItem row in rows)
        {
            tree.AddItem(row);
        }

        harness.Settle();
        tree.RemoveItem(rows[0]);
        harness.Settle();

        Point onThird = rows[2].ActualLayoutBounds.Center;
        harness.Click(onThird);

        Assert.Same(rows[2], tree.SelectedItem);
        Assert.True(rows[2] == harness.Window.HoveredElement || rows[2].IsSelfOrAncestorOf(harness.Window.HoveredElement));
    }

    [Fact]
    public void A_Child_That_Changed_Size_Or_Is_Invalid_Is_Arranged_In_Full()
    {
        Harness harness = Harness.Create();
        MGStackPanel stack = harness.Stack(out MGBorder first, out MGBorder second, out MGBorder third);
        harness.Settle();
        int secondPasses = second.LayoutPassCount;
        int thirdPasses = third.LayoutPassCount;

        second.PreferredHeight = 30;
        stack.TryRemoveChild(first);
        harness.Settle();

        Assert.True(second.LayoutPassCount > secondPasses);
        Assert.Equal(thirdPasses, third.LayoutPassCount);
        harness.AssertSameAsFromScratch();
    }

    [Fact]
    public void A_Desktop_That_Uses_A_Layout_Transition_Arranges_In_Full()
    {
        Harness harness = Harness.Create();
        MGStackPanel stack = harness.Stack(out MGBorder first, out MGBorder second, out _);
        second.LayoutTransition = new UILayoutTransition { Duration = TimeSpan.FromMilliseconds(100) };
        harness.Settle();
        int passes = second.LayoutPassCount;

        stack.TryRemoveChild(first);
        harness.Settle();

        Assert.True(second.LayoutPassCount > passes);
    }

    [Fact]
    public void A_Child_With_A_Layout_Updated_Subscriber_Is_Arranged_In_Full()
    {
        Harness harness = Harness.Create();
        MGStackPanel stack = harness.Stack(out MGBorder first, out MGBorder second, out MGBorder third);
        int updates = 0;
        second.OnLayoutUpdated += (_, _) => updates++;
        harness.Settle();
        int before = updates;
        int thirdPasses = third.LayoutPassCount;

        stack.TryRemoveChild(first);
        harness.Settle();

        Assert.True(updates > before);
        Assert.Equal(thirdPasses, third.LayoutPassCount);
        harness.AssertSameAsFromScratch();
    }

    [Fact]
    public void A_Child_Of_A_Kind_That_Is_Not_Proven_Is_Arranged_In_Full()
    {
        Harness harness = Harness.Create();
        MGStackPanel stack = harness.Stack(out MGBorder first, out _, out _);
        MGGroupBox box = new(harness.Window, new MGTextBlock(harness.Window, "Header"));
        box.SetContent(new MGTextBlock(harness.Window, "Body"));
        stack.TryAddChild(box);
        harness.Settle();
        int passes = box.LayoutPassCount;

        stack.TryRemoveChild(first);
        harness.Settle();

        Assert.True(box.LayoutPassCount > passes);
        harness.AssertSameAsFromScratch();
    }

    [Fact]
    public void A_Horizontal_Stack_Shifts_Its_Following_Children()
    {
        Harness harness = Harness.Create();
        MGStackPanel stack = new(harness.Window, Orientation.Horizontal) { Spacing = 2 };
        harness.Window.SetContent(stack);
        MGTextBlock first = new(harness.Window, "One");
        MGTextBlock second = new(harness.Window, "Two");
        stack.TryAddChild(first);
        stack.TryAddChild(second);
        stack.TryAddChild(new MGTextBlock(harness.Window, "Three"));
        harness.Settle();
        int left = second.LayoutBounds.Left;
        int passes = second.LayoutPassCount;

        stack.TryRemoveChild(first);
        harness.Settle();

        Assert.True(second.LayoutBounds.Left < left);
        Assert.Equal(passes, second.LayoutPassCount);
        harness.AssertSameAsFromScratch();
    }

    private static IEnumerable<MGElement> Subtree(MGElement element)
        => element.TraverseVisualTree<MGElement>(true, true, false, false, MGElement.TreeTraversalMode.Preorder);

    private sealed class FakeImage : IUIImageResource
    {
        public int Width => 16;
        public int Height => 16;
        public bool IsDisposed => false;
    }

    private sealed class Harness
    {
        private readonly GraphTestRuntime _runtime;
        private int _frame;

        public MGDesktop Desktop { get; }
        public MGWindow Window { get; }

        private Harness(GraphTestRuntime runtime, MGDesktop desktop, MGWindow window)
        {
            _runtime = runtime;
            Desktop = desktop;
            Window = window;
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
            desktop.Windows.Add(window);
            return new Harness(runtime, desktop, window);
        }

        public MGTreeView Tree()
        {
            MGTreeView tree = new(Window);
            Window.SetContent(tree);
            return tree;
        }

        public MGTreeViewItem Row(string name)
        {
            MGStackPanel header = new(Window, Orientation.Horizontal) { Spacing = 4 };
            header.TryAddChild(new MGImage(Window, new FakeImage(), Stretch: Stretch.Uniform) { PreferredWidth = 16, PreferredHeight = 16 });
            header.TryAddChild(new MGTextBlock(Window, name));
            return new MGTreeViewItem(Window) { Header = header };
        }

        public MGStackPanel Stack(out MGBorder first, out MGBorder second, out MGBorder third)
        {
            MGStackPanel stack = new(Window, Orientation.Vertical);
            Window.SetContent(stack);
            first = new MGBorder(Window) { PreferredHeight = 20 };
            second = new MGBorder(Window) { PreferredHeight = 20 };
            third = new MGBorder(Window) { PreferredHeight = 20 };
            stack.TryAddChild(first);
            stack.TryAddChild(second);
            stack.TryAddChild(third);
            return stack;
        }

        public void Settle()
        {
            Frame(Point.Zero);
            Frame(Point.Zero);
        }

        public void Click(Point position)
        {
            Frame(position);
            Frame(position, ButtonState.Pressed);
            Frame(position);
        }

        private void Frame(Point position, ButtonState left = ButtonState.Released)
        {
            MouseState mouse = new(position.X, position.Y, 0, left, ButtonState.Released, ButtonState.Released,
                ButtonState.Released, ButtonState.Released);
            _frame++;
            _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16), mouse, new KeyboardState()));
            Desktop.Update();
        }

        /// <summary>Records every rectangle of every element of the window, arranges the whole tree again from nothing, and compares.</summary>
        public void AssertSameAsFromScratch()
        {
            List<MGElement> elements = Subtree(Window).ToList();
            string[] shifted = elements.Select(Describe).ToArray();

            Window.InvalidateLayoutTree();
            Settle();

            Assert.Equal(elements.Select(Describe), shifted);
        }

        private static string Describe(MGElement element)
            => $"{element.GetType().Name} {element.AllocatedBounds} {element.RenderBounds} {element.LayoutBounds} " +
               $"{element.StretchedContentBounds} {element.AlignedContentBounds} {element.ActualLayoutBounds}";
    }
}
