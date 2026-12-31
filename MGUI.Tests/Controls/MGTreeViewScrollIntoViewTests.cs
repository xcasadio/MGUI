using System;
using System.Collections.Generic;
using System.Linq;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace MGUI.Tests.Controls;

/// <summary>
/// <see cref="MGTreeView.ScrollIntoView"/> in a tree that does not start at the top of its window: a row already in view stays where it
/// is, and a row out of view comes into view, also when rows change in the same frame.
/// </summary>
public class MGTreeViewScrollIntoViewTests
{
    [Fact]
    public void Selecting_A_Row_In_View_Again_After_Additions_Keeps_The_View()
    {
        Harness harness = Harness.Create();
        harness.Tree.SelectItem(harness.Rows[60]);
        harness.Settle();
        float offset = harness.Tree.ScrollViewer.VerticalOffset;

        for (int i = 0; i < 4; i++)
        {
            harness.Tree.AddItem(harness.Row($"New {i}"));
            harness.Tree.SelectItem(harness.Rows[60]);
            harness.Settle();
        }

        Assert.Equal(offset, harness.Tree.ScrollViewer.VerticalOffset);
    }

    [Theory]
    [InlineData(100, 10)]
    [InlineData(10, 100)]
    [InlineData(100, 99)]
    [InlineData(20, 21)]
    public void A_Selected_Row_Is_In_View(int from, int to)
    {
        Harness harness = Harness.Create();
        harness.Tree.SelectItem(harness.Rows[from]);
        harness.Settle();

        harness.Tree.SelectItem(harness.Rows[to]);
        harness.Settle();

        harness.AssertInView(harness.Rows[to]);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(150)]
    public void A_Row_Selected_In_The_Frame_Its_Place_Changes_Is_In_View(int removed)
    {
        Harness harness = Harness.Create();
        harness.Tree.SelectItem(harness.Rows[199]);
        harness.Settle();

        for (int i = 0; i < removed; i++)
        {
            harness.Tree.RemoveItem(harness.Rows[i]);
        }

        harness.Tree.SelectItem(harness.Rows[removed + 5]);
        harness.Settle();

        harness.AssertInView(harness.Rows[removed + 5]);
    }

    [Fact]
    public void A_Row_Added_And_Selected_In_The_Same_Frame_Is_In_View()
    {
        Harness harness = Harness.Create();
        MGTreeViewItem added = harness.Row("Added");
        harness.Tree.AddItem(added);

        harness.Tree.SelectItem(added);
        harness.Settle();

        harness.AssertInView(added);
    }

    private sealed class Harness
    {
        private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 640, 480));
        private int _frame;

        public MGDesktop Desktop { get; }
        public MGWindow Window { get; }
        public MGTreeView Tree { get; }
        public List<MGTreeViewItem> Rows { get; }

        private Harness()
        {
            Desktop = new MGDesktop(_runtime);
            Window = new MGWindow(Desktop, 0, 0, 300, 400) { WindowStyle = WindowStyle.None };
            Desktop.Windows.Add(Window);
            MGDockPanel panel = new(Window);
            panel.TryAddChild(new MGBorder(Window) { PreferredHeight = 70 }, Dock.Top);
            Tree = new MGTreeView(Window);
            panel.TryAddChild(Tree, Dock.Top);
            Window.SetContent(panel);
            Rows = Enumerable.Range(0, 200).Select(index => Row($"Row {index}")).ToList();
            foreach (MGTreeViewItem row in Rows)
            {
                Tree.AddItem(row);
            }
        }

        public static Harness Create()
        {
            Harness harness = new();
            harness.Settle();
            return harness;
        }

        public MGTreeViewItem Row(string name) => new(Window) { Header = new MGTextBlock(Window, name) };

        public void AssertInView(MGTreeViewItem row)
        {
            Rectangle view = Tree.ScrollViewer.ContentViewport;
            int top = row.LayoutBounds.Top - (int)Math.Round(Tree.ScrollViewer.VerticalOffset);
            Assert.InRange(top, view.Top, view.Bottom - row.LayoutBounds.Height);
        }

        public void Settle()
        {
            for (int i = 0; i < 3; i++)
            {
                _frame++;
                _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16), default(MouseState), new KeyboardState()));
                Desktop.Update();
            }
        }
    }
}
