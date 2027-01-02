using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Tests.Inspector;

public class InspectorEditorTests
{
    private enum Shape
    {
        Cube,
        Sphere,
        Capsule,
    }

    private sealed class Values
    {
        public bool Visible = true;
        public int Count = 3;
        public float Speed = 1.5f;
        public string Name = "Cube";
        public Shape Shape = Shape.Cube;
        public Color Tint = Color.Red;
        public Vector3 Position = new(1, 2, 3);
        public Vector3 Albedo = new(0.5f, 0.5f, 0.5f);
        public System.Numerics.Vector2 Size = new(4, 5);
        public long Ticks = 7;
        public bool CountIsMixed;
    }

    private sealed class Harness
    {
        public GraphTestRuntime Runtime;
        public MGDesktop Desktop;
        public MGInspector Inspector;
        private int _ElapsedMs;

        public void Frame(Point? mouse = null, bool pressed = false)
        {
            _ElapsedMs += 16;
            var position = mouse ?? new Point(-50, -50);
            Runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_ElapsedMs), TimeSpan.FromMilliseconds(16),
                new MouseState(position.X, position.Y, 0, pressed ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released,
                    ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState()));
            Desktop.Update();
        }

        public void Click(MGElement element)
        {
            var center = element.Parent.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, element.LayoutBounds).Center;
            Frame(center);
            Frame(center, true);
            Frame(center);
            Frame(center);
        }

        public IInspectorValueEditor Editor(string id)
        {
            Assert.True(Inspector.Tree.TryFind(id, out var node), id);
            Assert.True(Inspector.TryGetRow(node, out var row), id);
            return row.Editor;
        }
    }

    private static InspectorProperty<T> Writable<T>(Func<T> getter, Action<T> setter)
        => new(getter, value => { setter(value); return true; });

    private static InspectorTree BuildTree(Values values)
    {
        InspectorBuilder builder = new();
        var all = builder.Category("All");
        all.Property("Visible", Writable(() => values.Visible, v => values.Visible = v));
        all.Property("Count", Writable(() => values.Count, v => values.Count = v)
            .WithMetadata(new InspectorPropertyMetadata { Minimum = 0, Maximum = 10 })
            .WithMixedValues(() => values.CountIsMixed));
        all.Property("Speed", Writable(() => values.Speed, v => values.Speed = v));
        all.Property("Name", Writable(() => values.Name, v => values.Name = v));
        all.Property("Shape", Writable(() => values.Shape, v => values.Shape = v));
        all.Property("Tint", Writable(() => values.Tint, v => values.Tint = v));
        all.Property("Position", Writable(() => values.Position, v => values.Position = v));
        all.Property("Albedo", Writable(() => values.Albedo, v => values.Albedo = v).WithEditorKey(InspectorEditorRegistry.ColorEditorKey));
        all.Property("Size", Writable(() => values.Size, v => values.Size = v));
        all.Property("Ticks", new InspectorProperty<long>(() => values.Ticks));
        all.Property("Bounds", new InspectorProperty<Rectangle>(() => new Rectangle(1, 2, 3, 4)));
        return builder.Build();
    }

    private static Harness Create(InspectorTree tree)
    {
        Harness harness = new() { Runtime = new GraphTestRuntime(new Rectangle(0, 0, 640, 600)) };
        harness.Desktop = new MGDesktop(harness.Runtime);
        var window = new MGWindow(harness.Desktop, 0, 0, 560, 560);
        harness.Inspector = new MGInspector(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        window.SetContent(harness.Inspector);
        harness.Desktop.Windows.Add(window);
        harness.Inspector.Tree = tree;
        harness.Frame();
        harness.Frame();
        return harness;
    }

    [Fact]
    public void The_Default_Registry_Picks_An_Editor_Per_Value_Type()
    {
        var harness = Create(BuildTree(new Values()));

        Assert.IsType<InspectorBoolEditor>(harness.Editor("All/Visible"));
        Assert.IsType<InspectorNumberEditor<int>>(harness.Editor("All/Count"));
        Assert.IsType<InspectorNumberEditor<float>>(harness.Editor("All/Speed"));
        Assert.IsType<InspectorStringEditor>(harness.Editor("All/Name"));
        Assert.IsType<InspectorEnumEditor<Shape>>(harness.Editor("All/Shape"));
        Assert.IsType<InspectorColorEditor<Color>>(harness.Editor("All/Tint"));
        Assert.IsType<InspectorVectorEditor<Vector3>>(harness.Editor("All/Position"));
        Assert.IsType<InspectorColorEditor<Vector3>>(harness.Editor("All/Albedo"));
        Assert.IsType<InspectorVectorEditor<System.Numerics.Vector2>>(harness.Editor("All/Size"));
        Assert.IsType<InspectorNumberEditor<long>>(harness.Editor("All/Ticks"));
        Assert.IsType<InspectorReadOnlyTextEditor<Rectangle>>(harness.Editor("All/Bounds"));
        Assert.Equal(new Rectangle(1, 2, 3, 4).ToString(), ((InspectorReadOnlyTextEditor<Rectangle>)harness.Editor("All/Bounds")).Text);
    }

    [Fact]
    public void A_Host_Editor_Registered_For_A_Key_Wins_Over_The_Type_Editor()
    {
        var values = new Values();
        InspectorBuilder builder = new();
        builder.Category("All").Property("Name", Writable(() => values.Name, v => values.Name = v).WithEditorKey("asset"));
        var harness = Create(InspectorTree.Empty);
        var registry = InspectorEditorRegistry.CreateDefault();
        registry.Register<string>("asset", window => new InspectorTextValueEditor(window));
        harness.Inspector.EditorRegistry = registry;
        harness.Inspector.Tree = builder.Build();

        Assert.IsType<InspectorTextValueEditor>(harness.Editor("All/Name"));
    }

    [Fact]
    public void Editors_Show_The_Values_And_Write_Through_The_Property()
    {
        var values = new Values();
        var harness = Create(BuildTree(values));

        var visible = (InspectorBoolEditor)harness.Editor("All/Visible");
        Assert.True(visible.CheckBox.IsChecked);
        visible.CheckBox.IsChecked = false;
        Assert.False(values.Visible);

        var speed = (InspectorNumberEditor<float>)harness.Editor("All/Speed");
        Assert.Equal("1.5", speed.Field.TextBox.Text);
        speed.Field.TextBox.SetText("2.25");
        speed.Field.CommitText();
        Assert.Equal(2.25f, values.Speed);

        var name = (InspectorStringEditor)harness.Editor("All/Name");
        name.Field.TextBox.SetText("Sphere");
        name.Field.CommitText();
        Assert.Equal("Sphere", values.Name);

        var shape = (InspectorEnumEditor<Shape>)harness.Editor("All/Shape");
        Assert.Equal(Shape.Cube, shape.ComboBox.SelectedItem);
        shape.ComboBox.SelectedIndex = 2;
        Assert.Equal(Shape.Capsule, values.Shape);

        var position = (InspectorVectorEditor<Vector3>)harness.Editor("All/Position");
        Assert.Equal("2", position.AxisField(1).TextBox.Text);
        position.AxisField(1).TextBox.SetText("8");
        position.AxisField(1).CommitText();
        Assert.Equal(new Vector3(1, 8, 3), values.Position);
    }

    [Theory]
    [InlineData("0,25", 0.25f)]
    [InlineData("0.25", 0.25f)]
    [InlineData("-0,5", -0.5f)]
    [InlineData("1,234.5", 1234.5f)]
    [InlineData("1,234,567", 1234567f)]
    public void A_Single_Comma_Is_A_Decimal_Separator_For_Fractional_Numbers(string text, float expected)
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        var speed = (InspectorNumberEditor<float>)harness.Editor("All/Speed");
        var position = (InspectorVectorEditor<Vector3>)harness.Editor("All/Position");

        speed.Field.TextBox.SetText(text);
        speed.Field.CommitText();
        position.AxisField(1).TextBox.SetText(text);
        position.AxisField(1).CommitText();

        Assert.Equal(expected, values.Speed);
        Assert.Equal(expected, values.Position.Y);
        Assert.Equal(expected.ToString(System.Globalization.CultureInfo.InvariantCulture), speed.Field.TextBox.Text);
    }

    [Fact]
    public void A_Comma_That_Writes_The_Current_Value_Is_Shown_Again_With_A_Point()
    {
        var harness = Create(BuildTree(new Values()));
        var speed = (InspectorNumberEditor<float>)harness.Editor("All/Speed");

        speed.Field.TextBox.SetText("1,5");
        speed.Field.CommitText();
        harness.Inspector.RefreshValues();

        Assert.Equal("1.5", speed.Field.TextBox.Text);
    }

    [Theory]
    [InlineData("1,5,5")]
    [InlineData("12,34.5")]
    public void A_Vector_Axis_Refuses_The_Commas_A_Number_Field_Refuses(string text)
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        var position = (InspectorVectorEditor<Vector3>)harness.Editor("All/Position");
        var before = values.Position;

        position.AxisField(1).TextBox.SetText(text);
        position.AxisField(1).CommitText();

        Assert.Equal(before, values.Position);
        Assert.Equal($"'{text}' is not a number.", position.InputErrorMessage);
    }

    [Fact]
    public void An_Integer_Field_Refuses_A_Decimal_Comma_Instead_Of_Reading_A_Bigger_Number()
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        var count = (InspectorNumberEditor<int>)harness.Editor("All/Count");
        int before = values.Count;

        count.Field.TextBox.SetText("0,7");
        count.Field.CommitText();

        Assert.Equal(before, values.Count);
        Assert.Equal("'0,7' is not a number.", count.InputErrorMessage);
    }

    [Fact]
    public void Invalid_Text_Is_Refused_And_Numbers_Are_Clamped_To_The_Metadata_Range()
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        var count = (InspectorNumberEditor<int>)harness.Editor("All/Count");

        count.Field.TextBox.SetText("abc");
        count.Field.CommitText();
        Assert.Equal(3, values.Count);
        Assert.Equal("3", count.Field.TextBox.Text);

        count.Field.TextBox.SetText("42");
        count.Field.CommitText();
        Assert.Equal(10, values.Count);
        Assert.Equal("10", count.Field.TextBox.Text);
    }

    [Fact]
    public void Mixed_Values_Show_A_Dash_Until_A_Value_Is_Written()
    {
        var values = new Values { CountIsMixed = true };
        var harness = Create(BuildTree(values));
        var count = (InspectorNumberEditor<int>)harness.Editor("All/Count");

        Assert.Equal(InspectorValueEditor<int>.MixedValueText, count.Field.TextBox.Text);

        count.Field.TextBox.SetText("3");
        count.Field.CommitText();
        values.CountIsMixed = false;
        harness.Inspector.RefreshValues();
        Assert.Equal("3", count.Field.TextBox.Text);
    }

    [Fact]
    public void A_Refresh_Does_Not_Overwrite_The_Text_Being_Typed_And_Losing_The_Focus_Commits_It()
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        var speed = (InspectorNumberEditor<float>)harness.Editor("All/Speed");

        harness.Click(speed.Field.TextBox);
        speed.Field.TextBox.SetText("4");
        Assert.True(speed.IsEditing);
        values.Speed = 7f;
        harness.Inspector.RefreshValues();
        Assert.Equal("4", speed.Field.TextBox.Text);

        harness.Click(((InspectorNumberEditor<int>)harness.Editor("All/Count")).Field.TextBox);
        Assert.False(speed.IsEditing);
        Assert.Equal(4f, values.Speed);
    }

    [Fact]
    public void Read_Only_Properties_Get_Read_Only_Editors()
    {
        var harness = Create(BuildTree(new Values()));
        var ticks = (InspectorNumberEditor<long>)harness.Editor("All/Ticks");

        Assert.True(ticks.Field.TextBox.IsReadonly);
        Assert.False(((InspectorNumberEditor<int>)harness.Editor("All/Count")).Field.TextBox.IsReadonly);
    }

    [Fact]
    public void Editors_Are_Reused_When_The_Next_Tree_Has_The_Same_Types()
    {
        var harness = Create(BuildTree(new Values()));
        var speed = harness.Editor("All/Speed");

        harness.Inspector.Tree = BuildTree(new Values { Speed = 9f });

        Assert.Same(speed, harness.Editor("All/Speed"));
        Assert.Equal("9", ((InspectorNumberEditor<float>)speed).Field.TextBox.Text);
        Assert.Equal(0, harness.Inspector.PooledEditorCount);
    }

    [Fact]
    public void Refreshing_Unchanged_Typed_Values_Does_Not_Allocate()
    {
        var harness = Create(BuildTree(new Values()));
        harness.Inspector.RefreshValues();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var iteration = 0; iteration < 100; iteration++)
        {
            harness.Inspector.RefreshValues();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
