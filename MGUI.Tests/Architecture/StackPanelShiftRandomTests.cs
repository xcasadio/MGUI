using System;
using System.Collections.Generic;
using System.Linq;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using Thickness = MonoGame.Extended.Thickness;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace MGUI.Tests.Architecture;

/// <summary>
/// Trees of elements drawn from a fixed seed, changed at random: the layout that shifts elements and keeps measurements ends with the
/// rectangles of a layout in full. The twin in full is a desktop that uses layout transitions, which turns both off.
/// </summary>
public class StackPanelShiftRandomTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Random_Trees_Shifted_Or_Arranged_In_Full_End_With_The_Same_Rectangles_And_Hover(bool anyKind)
    {
        for (int seed = 1; seed <= 60; seed++)
        {
            Twin shifted = new(seed, false, anyKind), full = new(seed, true, anyKind);
            for (int step = 0; step < 40; step++)
            {
                Point mouse = Step(shifted, full, anyKind);
                List<(MGElement E, bool Arranged)> a = shifted.Elements(), b = full.Elements();

                Assert.True(a.Count == b.Count, $"seed {seed} step {step} at {mouse}: {a.Count} elements against {b.Count}");
                for (int i = 0; i < a.Count; i++)
                {
                    if (a[i].Arranged)
                    {
                        Assert.True(Describe(a[i].E) == Describe(b[i].E), $"seed {seed} step {step}:\n{Describe(a[i].E)}\n{Describe(b[i].E)}");
                    }
                }

                Assert.Equal(b.FindIndex(x => x.E == full.W.HoveredElement), a.FindIndex(x => x.E == shifted.W.HoveredElement));
            }
        }
    }

    //  Seed 181 is the case where a shifted grid kept other column widths than a computation from scratch.
    [Fact]
    public void Random_Trees_End_As_A_Computation_From_Scratch()
    {
        for (int seed = 1; seed <= 200; seed++)
        {
            Twin shifted = new(seed, false, false), full = new(seed, true, false);
            int steps = seed == 181 ? 10 : 1 + seed % 14;
            for (int step = 0; step < steps; step++)
            {
                Step(shifted, full, false);
            }

            string[] laidOut = Snapshot(shifted);
            shifted.W.InvalidateLayoutTree();
            for (int i = 0; i < 3; i++)
            {
                shifted.Frame(Point.Zero);
            }

            Assert.True(Snapshot(shifted).SequenceEqual(laidOut), $"seed {seed}");
        }
    }

    private static string[] Snapshot(Twin twin) => twin.Elements().Where(x => x.Arranged).Select(x => Describe(x.E)).ToArray();

    //  The same gestures on both, then two frames with the pointer at the same place.
    private static Point Step(Twin shifted, Twin full, bool anyKind)
    {
        int ops = 1 + shifted.R.Next(3);
        full.R.Next(3);
        for (int i = 0; i < ops; i++)
        {
            shifted.Op(anyKind);
            full.Op(anyKind);
        }

        Point mouse = new(shifted.R.Next(320), shifted.R.Next(400));
        full.R.Next(320);
        full.R.Next(400);
        shifted.Frame(mouse);
        full.Frame(mouse);
        shifted.Frame(mouse);
        full.Frame(mouse);
        return mouse;
    }

    private static string Describe(MGElement e)
    {
        var s = $"{e.GetType().Name} A{e.AllocatedBounds} R{e.RenderBounds} L{e.LayoutBounds} S{e.StretchedContentBounds} C{e.AlignedContentBounds} X{e.ActualLayoutBounds} v{e.IsLayoutValid}";
        if (e is MGGrid g && e.AlignedContentBounds != Rectangle.Empty) s += string.Join(";", g.Columns.Select(c => c.Left + "/" + c.Width)) + "|" + string.Join(";", g.Rows.Select(r => r.Top + "/" + r.Height));
        return s;
    }

    private sealed class Twin
    {
        public readonly GraphTestRuntime Rt = new(new Rectangle(0, 0, 640, 480));
        public readonly MGDesktop D;
        public readonly MGWindow W;
        public readonly Random R;
        public readonly MGStackPanel Root;
        public readonly List<MGStackPanel> Stacks = new();
        public readonly List<MGElement> All = new();
        public readonly List<MGTreeViewItem> Rows = new();
        public MGTreeView Tree;
        private int _f;
        private int _n;

        public Twin(int seed, bool inFull, bool anyKind)
        {
            R = new Random(seed);
            D = new MGDesktop(Rt);
            if (inFull) D.MarkHasLayoutTransitions();
            W = new MGWindow(D, R.Next(3) * 7, R.Next(3) * 11, 320, 400) { WindowStyle = WindowStyle.None, Padding = new Thickness(R.Next(2) * 3) };
            D.Windows.Add(W);
            Root = new MGStackPanel(W, Orientation.Vertical) { Spacing = R.Next(4) };
            Stacks.Add(Root); All.Add(Root);
            if (R.Next(2) == 0) W.SetContent(Root);
            else { var sv = new MGScrollViewer(W); sv.SetContent(Root); W.SetContent(sv); }
            for (int i = 0; i < 6; i++) Root.TryAddChild(Make(2, anyKind));
            Tree = new MGTreeView(W) { PreferredHeight = R.Next(2) == 0 ? 120 : null };
            Root.TryAddChild(Tree);
            for (int i = 0; i < 6; i++) { var r = Row(); Tree.AddItem(r); if (R.Next(2) == 0) { r.AddItem(Row()); r.IsExpanded = R.Next(2) == 0; } }
        }

        private T Deco<T>(T e) where T : MGElement
        {
            if (R.Next(2) == 0) e.Margin = new Thickness(R.Next(4), R.Next(4), R.Next(4), R.Next(4));
            if (R.Next(3) == 0) e.Padding = new Thickness(R.Next(4), R.Next(4), R.Next(4), R.Next(12));
            if (R.Next(3) == 0) e.HorizontalAlignment = (HorizontalAlignment)R.Next(4);
            if (R.Next(3) == 0) e.VerticalAlignment = (VerticalAlignment)R.Next(4);
            if (R.Next(4) == 0) e.HorizontalContentAlignment = (HorizontalAlignment)R.Next(4);
            if (R.Next(4) == 0) e.VerticalContentAlignment = (VerticalAlignment)R.Next(4);
            if (R.Next(5) == 0) e.MinHeight = R.Next(30);
            if (R.Next(6) == 0) e.MaxWidth = 20 + R.Next(100);
            if (R.Next(8) == 0) e.PreferredHeight = R.Next(40);
            if (R.Next(10) == 0) e.Visibility = (Visibility)R.Next(3);
            All.Add(e);
            return e;
        }

        private string Txt() => string.Join(" ", Enumerable.Range(0, 1 + R.Next(9)).Select(_ => "w" + _n++));

        public MGTreeViewItem Row()
        {
            var h = new MGStackPanel(W, Orientation.Horizontal) { Spacing = 4 };
            h.TryAddChild(new MGTextBlock(W, Txt()) { WrapText = R.Next(3) == 0 });
            var r = new MGTreeViewItem(W) { Header = h };
            Rows.Add(r); All.Add(r);
            return r;
        }

        public MGElement Make(int depth, bool anyKind)
        {
            int k = R.Next(depth > 0 ? (anyKind ? 15 : 10) : 6);
            switch (k)
            {
                case 0: case 1: return Deco(new MGTextBlock(W, Txt()) { WrapText = R.Next(2) == 0 });
                case 2: return Deco(new MGRectangle(W, 1 + R.Next(30), 1 + R.Next(30), Color.Red, 1, Color.Blue));
                case 3: return Deco(new MGSpacer(W, R.Next(20), R.Next(20)));
                case 4: return Deco(new MGSeparator(W, (Orientation)R.Next(2)));
                case 5: return Deco(new MGBorder(W) { BorderThickness = new Thickness(R.Next(4)) });
                case 6: case 7:
                {
                    var s = Deco(new MGStackPanel(W, R.Next(3) == 0 ? Orientation.Horizontal : Orientation.Vertical) { Spacing = R.Next(5), BorderThickness = new Thickness(R.Next(3)) });
                    Stacks.Add(s);
                    for (int i = R.Next(4); i >= 0; i--) s.TryAddChild(Make(depth - 1, anyKind));
                    return s;
                }
                case 8:
                {
                    var d = Deco(new MGDockPanel(W));
                    for (int i = R.Next(3); i >= 0; i--) d.TryAddChild(Make(depth - 1, anyKind), (Dock)R.Next(4));
                    return d;
                }
                case 9:
                {
                    var g = Deco(new MGGrid(W));
                    int rows = 1 + R.Next(3), cols = 1 + R.Next(3);
                    for (int i = 0; i < rows; i++) g.AddRow(R.Next(2) == 0 ? GridLength.Auto : GridLength.CreatePixelLength(5 + R.Next(30)));
                    for (int i = 0; i < cols; i++) g.AddColumn(R.Next(2) == 0 ? GridLength.Auto : GridLength.CreateWeightedLength(1 + R.Next(3)));
                    for (int i = 0; i < rows * cols; i++) if (R.Next(3) != 0) g.TryAddChild(i / cols, i % cols, Make(depth - 1, anyKind));
                    return g;
                }
                case 10: { var b = Deco(new MGButton(W, _ => { })); b.SetContent(Make(depth - 1, anyKind)); return b; }
                case 11: { var b = Deco(new MGGroupBox(W, new MGTextBlock(W, "H"))); b.SetContent(Make(depth - 1, anyKind)); return b; }
                case 12: { var b = Deco(new MGExpander(W)); b.SetContent(Make(depth - 1, anyKind)); return b; }
                case 13: { var b = Deco(new MGScrollViewer(W)); b.SetContent(Make(depth - 1, anyKind)); return b; }
                default: { var b = Deco(new MGBorder(W) { BorderThickness = new Thickness(R.Next(3)) }); b.SetContent(Make(depth - 1, anyKind)); return b; }
            }
        }

        public string Op(bool anyKind)
        {
            var s = Stacks[R.Next(Stacks.Count)];
            var e = All[R.Next(All.Count)];
            int k = R.Next(15);
            switch (k)
            {
                case 0: case 1: { var i = R.Next(s.Children.Count + 1); s.TryInsertChild(i, Make(1, anyKind)); return $"insert {i}"; }
                case 2: case 3: if (s.Children.Count > 0) { var c = s.Children[R.Next(Math.Min(2, s.Children.Count))]; if (c != Tree) s.TryRemoveChild(c); } return "remove";
                case 4: e.Visibility = (Visibility)R.Next(3); return $"visibility {e.GetType().Name} {e.Visibility}";
                case 5: e.Margin = new Thickness(R.Next(5), R.Next(5), R.Next(5), R.Next(5)); return "margin";
                case 6: e.PreferredHeight = R.Next(3) == 0 ? null : R.Next(50); return "prefH";
                case 7: { var t = All.OfType<MGTextBlock>().ToList(); if (t.Count > 0) t[R.Next(t.Count)].Text = Txt(); return "text"; }
                case 8: s.Spacing = R.Next(6); return "spacing";
                case 9: { var i = R.Next(Tree.Items.Count + 1); Tree.InsertItem(i, Row()); return "row in"; }
                case 10: if (Tree.Items.Count > 1) Tree.RemoveItem(Tree.Items[R.Next(2)]); return "row out";
                case 11: { var r = Rows[R.Next(Rows.Count)]; r.IsExpanded = !r.IsExpanded; return "expand"; }
                case 12: Tree.ScrollViewer.VerticalOffset = R.Next(80); return "scroll";
                case 13: { int x = R.Next(30), y = R.Next(30); W.Left = x; W.Top = y; return $"window {x},{y}"; }
                default:
                    // a child changes its stack without being laid out in between
                    if (s.Children.Count > 0)
                    {
                        var c = s.Children[0]; var t = Stacks[R.Next(Stacks.Count)];
                        if (c != Tree && !c.IsSelfOrAncestorOf(t) && s.TryRemoveChild(c)) t.TryInsertChild(0, c);
                    }
                    return "move";
            }
        }

        public void Frame(Point p)
        {
            var m = new MouseState(p.X, p.Y, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
            _f++;
            Rt.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(16 * _f), TimeSpan.FromMilliseconds(16), m, new KeyboardState()));
            D.Update();
        }

        public List<(MGElement E, bool Arranged)> Elements()
        {
            var l = new List<(MGElement, bool)>();
            void Walk(MGElement e, bool a)
            {
                l.Add((e, a));
                bool ca = a && e.IsLayoutValid && e.LayoutBounds.Width > 0 && e.LayoutBounds.Height > 0;
                foreach (var c in e.GetVisualTreeChildren(true, true)) Walk(c, ca);
                foreach (var c in Comp(e)) Walk(c, ca);
            }
            Walk(W, true);
            return l;
        }

        private static IEnumerable<MGElement> Comp(MGElement e)
            => ((System.Collections.IEnumerable)typeof(MGElement).GetProperty("Components", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(e)!)
                .Cast<MGComponentBase>().Select(c => c.BaseElement);
    }

    private static string D(MGElement e)
    {
        var s = $"{e.GetType().Name} A{e.AllocatedBounds} R{e.RenderBounds} L{e.LayoutBounds} S{e.StretchedContentBounds} C{e.AlignedContentBounds} X{e.ActualLayoutBounds} v{e.IsLayoutValid}";
        if (e is MGGrid g && e.AlignedContentBounds != Rectangle.Empty) s += string.Join(";", g.Columns.Select(c => c.Left + "/" + c.Width)) + "|" + string.Join(";", g.Rows.Select(r => r.Top + "/" + r.Height));
        return s;
    }
}
