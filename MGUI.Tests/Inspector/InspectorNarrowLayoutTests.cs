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

        private Point _Mouse = new(-50, -50);
        private ButtonState _LeftButton = ButtonState.Released;
        private KeyboardState _Keyboard;

        public void Frame()
        {
            _ElapsedMs += 16;
            Runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_ElapsedMs), TimeSpan.FromMilliseconds(16),
                new MouseState(_Mouse.X, _Mouse.Y, 0, _LeftButton, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                _Keyboard));
            Desktop.Update();
        }

        public void Mouse(Point position, ButtonState leftButton = ButtonState.Released)
        {
            _Mouse = position;
            _LeftButton = leftButton;
            Frame();
            Frame();
        }

        /// <summary>Presses at <paramref name="start"/> and moves by steps, the button held: a drag needs the mouse to keep moving.</summary>
        public void Drag(Point start, int deltaX)
        {
            Mouse(start);
            Mouse(start, ButtonState.Pressed);
            var step = Math.Sign(deltaX) * 10;
            for (var moved = step; Math.Abs(moved) < Math.Abs(deltaX); moved += step)
            {
                Mouse(new Point(start.X + moved, start.Y), ButtonState.Pressed);
            }

            Mouse(new Point(start.X + deltaX, start.Y), ButtonState.Pressed);
        }

        public void Tab()
        {
            _Keyboard = new KeyboardState(Keys.Tab);
            Frame();
            _Keyboard = new KeyboardState();
            Frame();
            Frame();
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
        Assert.False(row.Splitter.IsLineShownAtRest);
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
                var textBox = editor.AxisField(0).TextBox;
                var content = textBox.LayoutBounds.Width - textBox.HorizontalPadding - textBox.BorderThickness.Width
                    - textBlock.HorizontalMarginAndPadding;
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

        var start = ScreenCenter(row.Splitter);
        harness.Drag(start, 290);
        Assert.Equal(450, harness.Inspector.LabelColumnWidth);
        Assert.False(row.IsStacked);

        harness.Mouse(new Point(start.X + 290, start.Y));
        harness.Settle();
        Assert.True(row.IsStacked);
    }

    [Fact]
    public void A_Stacked_Row_Keeps_A_Splitter_Where_The_Column_Is()
    {
        var harness = Create(NarrowWidth);
        var row = harness.Row("Transform/Position");
        var other = harness.Row("Transform/Name");

        Assert.Equal(Visibility.Visible, row.Splitter.Visibility);
        Assert.False(row.Splitter.IsLineShownAtRest);
        Assert.True(other.Splitter.IsLineShownAtRest);
        Assert.Equal(other.Splitter.LayoutBounds.Left, row.Splitter.LayoutBounds.Left);
        Assert.True(row.Splitter.LayoutBounds.Bottom <= row.ValueHost.LayoutBounds.Top);

        harness.Resize(WideWidth);
        Assert.True(row.Splitter.IsLineShownAtRest);
        Assert.Equal(other.Splitter.LayoutBounds.Left, row.Splitter.LayoutBounds.Left);
    }

    [Theory]
    [InlineData(WideWidth)]
    [InlineData(NarrowWidth)]
    public void The_Splitter_Stays_At_The_Column_When_Text_Is_Sized_From_Its_Content(int width)
    {
        //  What a theme with DefaultTextBlockAutoWidthFromContent does to every text block, as the theme of the editor.
        var harness = Create(width);
        var row = harness.Row("Transform/Name");
        row.Label.AutoWidthFromContent = true;
        harness.Resize(width + 1);

        Assert.Equal(row.ValueHost.LayoutBounds.Left - MGInspector.SplitterWidth, row.Splitter.LayoutBounds.Left);
    }

    [Fact]
    public void A_Cut_Name_Does_Not_Push_The_Splitter_Off_The_Column()
    {
        var harness = Create(WideWidth, BuildLongNameTree(null));
        var row = harness.Row("Shadows/Distance");
        row.Label.AutoWidthFromContent = true;

        //  One pixel at a time: the cut name fills its room to less than a pixel at some of these widths.
        for (var column = 150; column <= 200; column++)
        {
            harness.Inspector.LabelColumnWidth = column;
            harness.Frame();
            harness.Frame();
            Assert.EndsWith("\u2026", row.Label.Text);
            Assert.True(row.ValueHost.LayoutBounds.Left - MGInspector.SplitterWidth == row.Splitter.LayoutBounds.Left,
                $"column {column}: splitter at {row.Splitter.LayoutBounds.Left}, values at {row.ValueHost.LayoutBounds.Left}");
            Assert.Equal(MGInspector.SplitterWidth, row.Splitter.LayoutBounds.Width);
        }
    }

    [Fact]
    public void The_Column_Is_Dragged_From_A_Stacked_Row_When_Every_Row_Is_Stacked()
    {
        InspectorBuilder builder = new();
        var value = new Vector3(1, 2, 3);
        builder.Category("Transform").Property("Position", new InspectorProperty<Vector3>(() => value, v => { value = v; return true; }));
        var harness = Create(WideWidth, builder.Build());
        harness.Inspector.LabelColumnWidth = 450;
        harness.Settle();
        var row = harness.Row("Transform/Position");
        Assert.True(row.IsStacked);

        var start = ScreenCenter(row.Splitter);
        harness.Drag(start, -290);
        harness.Mouse(new Point(start.X - 290, start.Y));
        harness.Settle();

        Assert.Equal(160, harness.Inspector.LabelColumnWidth);
        Assert.False(row.IsStacked);
    }

    [Fact]
    public void A_Drag_Whose_Release_The_Row_Never_Sees_Ends_At_The_Next_Update()
    {
        InspectorBuilder builder = new();
        var value = new Vector3(1, 2, 3);
        var category = builder.Category("Transform");
        category.Property("Position", new InspectorProperty<Vector3>(() => value, v => { value = v; return true; }));
        for (var index = 0; index < 20; index++)
        {
            category.Property("Other" + index, new InspectorProperty<string>(() => "y"));
        }

        var harness = Create(WideWidth, builder.Build());
        harness.Window.WindowHeight = 120;
        harness.Settle();
        var row = harness.Row("Transform/Position");
        var start = ScreenCenter(row.Splitter);
        harness.Drag(start, 30);
        Assert.True(row.Splitter.IsDragging);

        //  The wheel takes the row out of the view before the button is released: the row is no longer updated.
        harness.Inspector.ScrollViewer.VerticalOffset = 1000;
        harness.Settle();
        harness.Mouse(new Point(start.X + 30, start.Y));
        harness.Resize(NarrowWidth);

        Assert.True(row.IsStacked);
    }

    [Fact]
    public void A_Theme_Change_Cuts_Names_With_The_New_Font()
    {
        var harness = Create(NarrowWidth, BuildLongNameTree(null));
        var row = harness.Row("Shadows/Distance");
        //  The same theme twice, so that only the size of the font differs: nothing else may move the width of the rows.
        harness.Desktop.Resources.DefaultTheme = new MGTheme(MGTheme.BuiltInTheme.Dark, harness.Desktop.DefaultFontFamily);
        harness.Settle();
        var before = row.Label.Text;

        var theme = new MGTheme(MGTheme.BuiltInTheme.Dark, harness.Desktop.DefaultFontFamily);
        theme.FontSettings.DefaultFontSize *= 2;
        harness.Desktop.Resources.DefaultTheme = theme;
        harness.Settle();

        Assert.True(row.Label.Text.Length < before.Length, row.Label.Text);
        Assert.True(row.Label.MeasureText(row.Label.Text, false, false).X <= harness.Inspector.EffectiveLabelColumnWidth - MGInspector.ArrowSlotWidth);
    }

    [Fact]
    public void Tab_Visits_The_Same_Fields_In_The_Same_Order_In_Both_Shapes()
    {
        static List<string> Visit(int width)
        {
            var harness = Create(width);
            var position = (InspectorVectorEditor<Vector3>)harness.Row("Transform/Position").Editor;
            var name = (InspectorStringEditor)harness.Row("Transform/Name").Editor;
            harness.Desktop.QueueFocusedKeyboardHandler(position.AxisField(0).TextBox, KeyboardFocusSource.Programmatic);
            harness.Settle();

            List<string> visited = new();
            for (var step = 0; step < 3; step++)
            {
                harness.Tab();
                var focused = harness.Desktop.FocusedKeyboardHandler;
                var axis = Enumerable.Range(0, 3).Where(i => ReferenceEquals(position.AxisField(i).TextBox, focused)).Select(i => "Axis" + i);
                visited.Add(axis.FirstOrDefault() ?? (ReferenceEquals(name.Field.TextBox, focused) ? "Name" : "Other"));
            }

            return visited;
        }

        var wide = Visit(WideWidth);
        Assert.Equal(new[] { "Axis1", "Axis2", "Name" }, wide);
        Assert.Equal(wide, Visit(NarrowWidth));
    }

    [Fact]
    public void A_Stacked_Row_Keeps_The_Disabled_State_Mixed_Values_And_The_Reset_Button()
    {
        var value = new Vector3(1, 2, 3);
        var enabled = false;
        InspectorBuilder builder = new();
        var category = builder.Category("Transform");
        category.Property("Position", new InspectorProperty<Vector3>(() => value, v => { value = v; return true; })
            .WithDefaultValue(Vector3.Zero).WithIsEnabled(() => enabled));
        category.Property("Mixed", new InspectorProperty<Vector3>(() => value, v => { value = v; return true; }).WithMixedValues(() => true));
        var harness = Create(NarrowWidth, builder.Build());

        var row = harness.Row("Transform/Position");
        Assert.True(row.IsStacked);
        Assert.False(row.ValueHost.IsEnabled);
        Assert.False(row.Label.IsEnabled);
        //  The column can still be dragged from a disabled row.
        Assert.True(row.Splitter.DerivedIsEnabled);

        var mixed = (InspectorVectorEditor<Vector3>)harness.Row("Transform/Mixed").Editor;
        Assert.True(harness.Row("Transform/Mixed").IsStacked);
        Assert.Equal(InspectorValueEditor<Vector3>.MixedValueText, mixed.AxisField(2).TextBox.Text);

        enabled = true;
        harness.Inspector.RefreshValues();
        harness.Settle();
        Assert.True(row.ResetButton.Visibility == Visibility.Visible);
        Assert.Equal(row.ValueHost.LayoutBounds.Right, row.ResetSlot.LayoutBounds.Left);
    }

    [Fact]
    public void Two_And_Four_Axes_Take_Two_Levels_And_Colours_Do_Not()
    {
        var size = new Vector2(1, 2);
        var rotation = new Vector4(1, 2, 3, 4);
        var tint = new Vector3(1, 0, 0);
        InspectorBuilder builder = new();
        var category = builder.Category("Surface");
        category.Property("Size", new InspectorProperty<Vector2>(() => size));
        category.Property("Rotation", new InspectorProperty<Vector4>(() => rotation));
        category.Property("Tint", new InspectorProperty<Vector3>(() => tint).WithEditorKey("color"));
        category.Property("Colour", new InspectorProperty<Color>(() => Color.Red));
        var harness = Create(240, builder.Build());

        Assert.True(harness.Row("Surface/Size").IsStacked);
        Assert.True(harness.Row("Surface/Rotation").IsStacked);
        Assert.False(harness.Row("Surface/Tint").IsStacked);
        Assert.False(harness.Row("Surface/Colour").IsStacked);
    }

    [Fact]
    public void Refreshing_Stacked_Rows_And_Cut_Names_Allocates_Nothing()
    {
        var harness = Create(NarrowWidth, BuildLongNameTree(null));
        var stacked = Create(NarrowWidth);
        harness.Inspector.RefreshValues();
        stacked.Inspector.RefreshValues();

        var before = AllocationWindow.Start();
        for (var index = 0; index < 100; index++)
        {
            harness.Inspector.RefreshValues();
            stacked.Inspector.RefreshValues();
            harness.Row("Shadows/Distance").ApplyColumns(true);
            stacked.Row("Transform/Position").ApplyColumns(true);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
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

    private static Point ScreenCenter(MGElement element)
        => element.Parent.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, element.LayoutBounds).Center;
}
