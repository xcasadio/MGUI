using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;

namespace MGUI.Tests.Inspector;

/// <summary>A double click on the splitter fits the label column to the longest name (ADR-0075).</summary>
public class InspectorColumnAutoFitTests
{
    private const string LongName = "Maximum visible distance";
    private const string LongerName = "Maximum visible distance of the shadows cast by this object and by every object around it";

    private sealed class Harness
    {
        public GraphTestRuntime Runtime;
        public MGDesktop Desktop;
        public MGWindow Window;
        public MGInspector Inspector;
        public int Changes;
        private int _ElapsedMs;
        private Point _Mouse = new(-50, -50);
        private ButtonState _LeftButton = ButtonState.Released;

        public void Frame()
        {
            _ElapsedMs += 16;
            Runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_ElapsedMs), TimeSpan.FromMilliseconds(16),
                new MouseState(_Mouse.X, _Mouse.Y, 0, _LeftButton, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                default));
            Desktop.Update();
        }

        public void Settle()
        {
            Frame();
            Frame();
            Frame();
        }

        /// <summary>A double click whose second press moves by <paramref name="moved"/> pixels before the release.</summary>
        public void DoubleClick(MGElement element, int moved = 0)
        {
            _Mouse = element.Parent.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, element.LayoutBounds).Center;
            Frame();
            for (var click = 0; click < 2; click++)
            {
                _LeftButton = ButtonState.Pressed;
                Frame();
                if (click == 1 && moved != 0)
                {
                    _Mouse.X += moved;
                    Frame();
                }

                _LeftButton = ButtonState.Released;
                Frame();
            }

            Settle();
        }

        public InspectorRow Row(string id)
        {
            Assert.True(Inspector.Tree.TryFind(id, out var node), id);
            Assert.True(Inspector.TryGetRow(node, out var row), id);
            return row;
        }

        /// <summary>The column that holds <paramref name="name"/> whole on the row.</summary>
        public int ColumnFor(InspectorRow row, string name)
            => row.LabelArea.Margin.Left + MGInspector.ArrowSlotWidth + row.Label.HorizontalPadding
                + (int)Math.Ceiling(row.Label.MeasureText(name, row.Label.IsBold, false).X);
    }

    private static InspectorProperty<string> Text() => new(() => "x");

    private static Harness Create(InspectorTree tree, int width = 600, int height = 500)
    {
        Harness harness = new() { Runtime = new GraphTestRuntime(new Rectangle(0, 0, 900, 600)) };
        harness.Desktop = new MGDesktop(harness.Runtime);
        harness.Window = new MGWindow(harness.Desktop, 0, 0, width, height);
        harness.Inspector = new MGInspector(harness.Window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        harness.Window.SetContent(harness.Inspector);
        harness.Desktop.Windows.Add(harness.Window);
        harness.Inspector.Tree = tree;
        harness.Inspector.LabelColumnWidthChanged += (_, _) => harness.Changes++;
        harness.Settle();
        return harness;
    }

    private static InspectorTree Tree(string name, params string[] others)
    {
        InspectorBuilder builder = new();
        var category = builder.Category("Shadows", "A category title far longer than any of the names of its rows");
        category.Property("Short", Text());
        category.Property("Distance", Text(), name);
        for (var index = 0; index < others.Length; index++)
        {
            category.Property("Other" + index, Text(), others[index]);
        }

        return builder.Build();
    }

    [Fact]
    public void A_Double_Click_Widens_The_Column_To_The_Longest_Name()
    {
        var harness = Create(Tree(LongName));
        harness.Inspector.LabelColumnWidth = 130;
        harness.Settle();
        var row = harness.Row("Shadows/Distance");
        Assert.EndsWith("\u2026", row.Label.Text);
        harness.Changes = 0;

        harness.DoubleClick(harness.Row("Shadows/Short").Splitter);

        Assert.Equal(harness.ColumnFor(row, LongName), harness.Inspector.LabelColumnWidth);
        Assert.Equal(LongName, row.Label.Text);
        Assert.Equal(1, harness.Changes);
        Assert.False(row.Splitter.IsDragging);
    }

    [Fact]
    public void A_Double_Click_That_Moves_By_A_Pixel_Still_Fits_The_Column()
    {
        var harness = Create(Tree(LongName));
        harness.Inspector.LabelColumnWidth = 130;
        harness.Settle();
        var row = harness.Row("Shadows/Distance");
        harness.Changes = 0;

        harness.DoubleClick(row.Splitter, 1);

        Assert.Equal(harness.ColumnFor(row, LongName), harness.Inspector.LabelColumnWidth);
        Assert.Equal(1, harness.Changes);
        Assert.False(row.Splitter.IsDragging);
    }

    [Fact]
    public void A_Double_Click_Narrows_A_Column_Wider_Than_Every_Name()
    {
        var harness = Create(Tree(LongName));
        harness.Inspector.LabelColumnWidth = 400;
        harness.Settle();
        var row = harness.Row("Shadows/Distance");

        harness.DoubleClick(row.Splitter);

        Assert.Equal(harness.ColumnFor(row, LongName), harness.Inspector.LabelColumnWidth);
        Assert.Equal(LongName, row.Label.Text);
    }

    [Fact]
    public void A_Name_Longer_Than_The_Upper_Bound_Stops_At_The_Bound()
    {
        var harness = Create(Tree(LongerName), 300);
        var row = harness.Row("Shadows/Distance");

        harness.DoubleClick(row.Splitter);

        Assert.Equal((int)(harness.Inspector.LayoutBounds.Width * harness.Inspector.MaximumLabelColumnFraction),
            harness.Inspector.EffectiveLabelColumnWidth);
        Assert.EndsWith("\u2026", row.Label.Text);
    }

    [Fact]
    public void Rows_Out_Of_The_Scroll_View_Count()
    {
        var others = Enumerable.Range(0, 20).Select(i => "Row " + i).Append(LongName).ToArray();
        var harness = Create(Tree("Name", others), 600, 120);

        harness.DoubleClick(harness.Row("Shadows/Short").Splitter);

        Assert.Equal(harness.ColumnFor(harness.Row("Shadows/Other20"), LongName), harness.Inspector.LabelColumnWidth);
    }

    [Fact]
    public void Filtered_And_Folded_Rows_Do_Not_Count()
    {
        InspectorBuilder builder = new();
        var category = builder.Category("Shadows");
        category.Property("Short", Text());
        category.Group("Advanced", isExpandedByDefault: false).Property("Distance", Text(), LongName);
        var harness = Create(builder.Build());
        var row = harness.Row("Shadows/Short");

        harness.DoubleClick(row.Splitter);
        //  The group title has no value column: only the short name counts, and the lower bound applies.
        Assert.Equal(harness.ColumnFor(row, "Short"), harness.Inspector.LabelColumnWidth);

        var filtered = Create(Tree("Name", LongName));
        filtered.Inspector.SearchText = "Short";
        filtered.Settle();
        var shortRow = filtered.Row("Shadows/Short");
        filtered.DoubleClick(shortRow.Splitter);
        Assert.Equal(filtered.ColumnFor(shortRow, "Short"), filtered.Inspector.LabelColumnWidth);
    }

    [Fact]
    public void A_Name_Above_Its_Values_Does_Not_Widen_The_Column()
    {
        var value = new Vector3(1, 2, 3);
        InspectorBuilder builder = new();
        var category = builder.Category("Transform");
        category.Property("Position", new InspectorProperty<Vector3>(() => value, v => { value = v; return true; }), LongName);
        category.Property("Short", Text());
        var harness = Create(builder.Build(), 300);
        var position = harness.Row("Transform/Position");
        Assert.True(position.IsStacked);
        var row = harness.Row("Transform/Short");

        harness.DoubleClick(row.Splitter);

        Assert.Equal(harness.ColumnFor(row, "Short"), harness.Inspector.LabelColumnWidth);
    }

    [Fact]
    public void A_Double_Click_With_Every_Row_On_Two_Levels_Changes_Nothing()
    {
        var value = new Vector3(1, 2, 3);
        InspectorBuilder builder = new();
        builder.Category("Transform").Property("Position", new InspectorProperty<Vector3>(() => value, v => { value = v; return true; }));
        var harness = Create(builder.Build(), 240);
        var row = harness.Row("Transform/Position");
        Assert.True(row.IsStacked);
        harness.Changes = 0;

        harness.DoubleClick(row.Splitter);

        Assert.Equal(MGInspector.DefaultLabelColumnWidth, harness.Inspector.LabelColumnWidth);
        Assert.Equal(0, harness.Changes);
    }
}
