using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;

namespace MGUI.Tests.Inspector;

public class InspectorNarrowLayoutTests
{
    private const int WideWidth = 600;
    private const int NarrowWidth = 300;

    private sealed class Harness
    {
        public GraphTestRuntime Runtime;
        public MGDesktop Desktop;
        public MGWindow Window;
        public MGInspector Inspector;
        private int _ElapsedMs;

        public void Frame()
        {
            _ElapsedMs += 16;
            Runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_ElapsedMs), TimeSpan.FromMilliseconds(16),
                new MouseState(-50, -50, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState()));
            Desktop.Update();
        }

        public void Resize(int width)
        {
            Window.WindowWidth = width;
            Settle();
        }

        /// <summary>The rows take the shape of a new width at the update that follows its layout, then are laid out.</summary>
        public void Settle()
        {
            Frame();
            Frame();
            Frame();
        }

        public InspectorRow Row(string id)
        {
            Assert.True(Inspector.Tree.TryFind(id, out var node), id);
            Assert.True(Inspector.TryGetRow(node, out var row), id);
            return row;
        }
    }

    private static InspectorTree BuildTree()
    {
        var position = new Vector3(-6.5f, -3.25f, 0.415f);
        var name = "Cube";
        InspectorBuilder builder = new();
        var transform = builder.Category("Transform");
        transform.Property("Position", new InspectorProperty<Vector3>(() => position, v => { position = v; return true; }));
        transform.Property("Name", new InspectorProperty<string>(() => name, v => { name = v; return true; }));
        var group = transform.Group("Nested");
        group.Property("Offset", new InspectorProperty<Vector3>(() => position, v => { position = v; return true; }));
        return builder.Build();
    }

    private static Harness Create(int width, InspectorTree tree = null)
    {
        Harness harness = new() { Runtime = new GraphTestRuntime(new Rectangle(0, 0, 800, 600)) };
        harness.Desktop = new MGDesktop(harness.Runtime);
        harness.Window = new MGWindow(harness.Desktop, 0, 0, width, 500);
        harness.Inspector = new MGInspector(harness.Window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        harness.Window.SetContent(harness.Inspector);
        harness.Desktop.Windows.Add(harness.Window);
        harness.Inspector.Tree = tree ?? BuildTree();
        harness.Settle();
        return harness;
    }

    [Fact]
    public void A_Wide_Inspector_Keeps_The_Name_And_The_Vector_On_One_Line()
    {
        var harness = Create(WideWidth);

        var row = harness.Row("Transform/Position");
        Assert.False(row.IsStacked);
        Assert.True(row.ValueHost.LayoutBounds.Left > row.LabelArea.LayoutBounds.Right - 1);
        Assert.Equal(Visibility.Visible, row.Splitter.Visibility);
    }

    [Fact]
    public void A_Narrow_Inspector_Puts_The_Name_Above_The_Values_On_The_Full_Width()
    {
        var harness = Create(NarrowWidth);

        var row = harness.Row("Transform/Position");
        Assert.True(row.IsStacked);
        Assert.Equal(Visibility.Collapsed, row.Splitter.Visibility);
        Assert.True(row.ValueHost.LayoutBounds.Top >= row.LabelArea.LayoutBounds.Bottom);
        Assert.True(row.ValueHost.LayoutBounds.Width > NarrowWidth - 60, row.ValueHost.LayoutBounds.Width.ToString());
        //  The values start where the name starts, after the arrow slot.
        Assert.Equal(row.LabelArea.LayoutBounds.Left + MGInspector.ArrowSlotWidth, row.ValueHost.LayoutBounds.Left);

        //  The reset column stays on the right of the values.
        Assert.Equal(row.ValueHost.LayoutBounds.Right, row.ResetSlot.LayoutBounds.Left);
        Assert.True(row.ResetSlot.LayoutBounds.Top >= row.LabelArea.LayoutBounds.Bottom);

        Assert.False(harness.Row("Transform/Name").IsStacked);
        Assert.Equal(Visibility.Visible, harness.Row("Transform/Name").Splitter.Visibility);

        var nested = harness.Row("Transform/Nested/Offset");
        Assert.True(nested.IsStacked);
        Assert.Equal(row.ValueHost.LayoutBounds.Left + harness.Inspector.IndentWidth, nested.ValueHost.LayoutBounds.Left);
    }

    [Fact]
    public void Widening_Again_Returns_To_One_Line()
    {
        var harness = Create(NarrowWidth);

        harness.Resize(WideWidth);
        var row = harness.Row("Transform/Position");
        Assert.False(row.IsStacked);
        Assert.Equal(Visibility.Visible, row.Splitter.Visibility);
        Assert.True(row.ValueHost.LayoutBounds.Left > row.LabelArea.LayoutBounds.Right - 1);

        harness.Resize(NarrowWidth);
        Assert.True(row.IsStacked);
    }

    [Fact]
    public void Each_Axis_Keeps_The_Room_Of_Five_Characters_On_One_Line()
    {
        var harness = Create(WideWidth);
        var row = harness.Row("Transform/Position");
        var editor = Assert.IsType<InspectorVectorEditor<Vector3>>(row.Editor);
        var textBlock = editor.AxisField(0).TextBox.TextBlockComponent.Element;
        var needed = (int)Math.Ceiling(textBlock.MeasureText("-3.25", false, false).X);

        var stacked = false;
        for (var width = WideWidth; width >= 200; width -= 5)
        {
            harness.Resize(width);
            stacked |= row.IsStacked;
            if (!row.IsStacked)
            {
                var content = editor.AxisField(0).TextBox.LayoutBounds.Width;
                Assert.True(content >= needed, $"width {width}: {content} < {needed}");
            }
        }

        Assert.True(stacked);
    }

    [Fact]
    public void A_Vertical_Scroll_Bar_Does_Not_Change_The_Shape()
    {
        //  The decision counts the scroll bar, shown or not: the taller rows that make it appear cannot flip the shape back.
        var harness = Create(WideWidth);
        var row = harness.Row("Transform/Position");
        var firstStacked = 0;
        for (var width = WideWidth; width >= 200 && firstStacked == 0; width--)
        {
            harness.Resize(width);
            if (row.IsStacked)
            {
                firstStacked = width;
            }
        }

        harness.Window.WindowHeight = 60;
        harness.Resize(firstStacked + 1);
        Assert.False(row.IsStacked);
        harness.Resize(firstStacked);
        Assert.True(row.IsStacked);
        harness.Frame();
        Assert.True(row.IsStacked);
    }

    [Fact]
    public void A_Change_Of_Shape_Keeps_The_Edit_In_Progress()
    {
        var harness = Create(WideWidth);
        var editor = (InspectorVectorEditor<Vector3>)harness.Row("Transform/Position").Editor;
        var textBox = editor.AxisField(1).TextBox;
        harness.Desktop.QueueFocusedKeyboardHandler(textBox, KeyboardFocusSource.Programmatic);
        harness.Frame();
        textBox.SetText("12.5");
        var caret = textBox.Caret.Position;

        harness.Resize(NarrowWidth);

        Assert.True(harness.Row("Transform/Position").IsStacked);
        Assert.Same(textBox, harness.Desktop.FocusedKeyboardHandler);
        Assert.Equal("12.5", textBox.Text);
        Assert.Equal(caret, textBox.Caret.Position);
    }

    [Fact]
    public void No_Row_Changes_Shape_While_A_Splitter_Is_Dragged()
    {
        var harness = Create(WideWidth);
        var row = harness.Row("Transform/Position");

        harness.Inspector.SetSplitterDragging(true);
        harness.Inspector.LabelColumnWidth = 450;
        harness.Frame();
        harness.Frame();
        Assert.False(row.IsStacked);

        harness.Inspector.SetSplitterDragging(false);
        Assert.True(row.IsStacked);
    }

    private const string LongName = "Maximum visible distance of the shadows cast by this object";

    private static InspectorTree BuildLongNameTree(string description)
    {
        InspectorBuilder builder = new();
        var category = builder.Category("Shadows");
        var property = new InspectorProperty<string>(() => "x");
        category.Property("Distance", property, LongName, description);
        category.Property("Short", new InspectorProperty<string>(() => "y"));
        return builder.Build();
    }

    private static string ToolTipText(MGElement element) => ((MGTextBlock)element.ToolTip.Content).Text;

    [Fact]
    public void A_Name_That_Does_Not_Fit_Ends_With_An_Ellipsis_And_Shows_In_Full_In_Its_Tooltip()
    {
        var harness = Create(NarrowWidth, BuildLongNameTree(null));

        var row = harness.Row("Shadows/Distance");
        var shown = row.Label.Text;
        Assert.EndsWith("\u2026", shown);
        Assert.StartsWith(shown[..^1], LongName);
        var available = harness.Inspector.EffectiveLabelColumnWidth - MGInspector.ArrowSlotWidth;
        Assert.True(row.Label.MeasureText(shown, false, false).X <= available);
        Assert.Equal(LongName, ToolTipText(row.Label));
        Assert.Equal("Short", harness.Row("Shadows/Short").Label.Text);
        Assert.Null(harness.Row("Shadows/Short").Label.ToolTip);
    }

    [Fact]
    public void A_Widened_Label_Column_Gives_The_Whole_Name_Back()
    {
        var harness = Create(1200, BuildLongNameTree(null));
        var row = harness.Row("Shadows/Distance");
        Assert.EndsWith("\u2026", row.Label.Text);

        harness.Inspector.LabelColumnWidth = 800;
        harness.Frame();

        Assert.Equal(LongName, row.Label.Text);
        Assert.Null(row.Label.ToolTip);
    }

    [Fact]
    public void A_Cut_Name_Keeps_Its_Description_In_The_Tooltip()
    {
        var harness = Create(NarrowWidth, BuildLongNameTree("In world units."));

        Assert.Equal(LongName + "\nIn world units.", ToolTipText(harness.Row("Shadows/Distance").Label));
    }

    [Fact]
    public void The_Error_Line_Of_A_Stacked_Row_Starts_Under_The_Values()
    {
        var harness = Create(NarrowWidth);
        var row = harness.Row("Transform/Position");
        var editor = (InspectorVectorEditor<Vector3>)row.Editor;

        editor.AxisField(0).TextBox.SetText("x");
        editor.AxisField(0).CommitText();
        harness.Frame();
        harness.Frame();

        Assert.NotNull(row.ErrorMessage);
        Assert.Equal(row.ValueHost.LayoutBounds.Left, row.ErrorText.LayoutBounds.Left);
    }
}
