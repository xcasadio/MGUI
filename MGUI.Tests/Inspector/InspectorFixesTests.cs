using System.ComponentModel;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Tests.Inspector;

/// <summary>Fixes of the phase 1 review (CasaEngine plan open points O6, O7, O9).</summary>
public class InspectorFixesTests
{
    private enum Priority
    {
        High = 2,
        Medium = 1,
        Low = 0,
        Default = 1,
    }

    private struct Cell
    {
        public int X;
        public int Y;
    }

    private sealed class Values
    {
        public float Ratio = 0.5f;
        public float Free = 3f;
        public Vector3 Position = new(1, 2, 3);
        public Cell Cell = new() { X = 1, Y = 2 };
        public string Name = "Cube";
    }

    private sealed class SlashAndUnderscore
    {
        [Category("A/B")]
        public float First { get; set; }

        [Category("A_B")]
        public float Second { get; set; }
    }

    /// <summary>A host that shows another tree when Name changes, from inside the setter (a value that changes which properties are shown).</summary>
    private sealed class RebuildingHost
    {
        public MGInspector Inspector;
        public Values Target;
        public bool RebuildOnlyOnChange;
        public int Depth;
        public int MaxDepth;

        public InspectorTree Build(Values target)
        {
            InspectorBuilder builder = new();
            builder.Category("All").Property("Name", new InspectorProperty<string>(() => target.Name, value =>
            {
                Depth++;
                MaxDepth = Math.Max(MaxDepth, Depth);
                try
                {
                    var changed = target.Name != value;
                    target.Name = value;
                    if (!RebuildOnlyOnChange || changed)
                    {
                        Inspector.Tree = Build(target);
                    }

                    return true;
                }
                finally
                {
                    Depth--;
                }
            }));
            return builder.Build();
        }
    }

    private sealed class Slashed
    {
        [Category("Render/Light|Shadow/Cascade")]
        public float Bias { get; set; } = 0.1f;
    }

    /// <summary>Two objects edited at once.</summary>
    private sealed class TwoPositions : IInspectorMultiTargetProperty<Vector3>
    {
        public Vector3 First = new(1, 2, 3);
        public Vector3 Second = new(4, 5, 6);

        public Type ValueType => typeof(Vector3);
        public string EditorKey => null;
        public bool IsReadOnly => false;
        public bool IsEnabled => true;
        public bool HasMixedValues => First != Second;
        public bool CanResetToDefault => false;
        public void ResetToDefault() { }
        public InspectorPropertyMetadata Metadata => InspectorPropertyMetadata.None;
        public object GetBoxedValue() => First;
        public Vector3 GetValue() => First;

        public bool TrySetValue(Vector3 value)
        {
            First = value;
            Second = value;
            return true;
        }

        public bool TryUpdateEachValue(Func<Vector3, Vector3> update)
        {
            First = update(First);
            Second = update(Second);
            return true;
        }
    }

    private sealed class Harness
    {
        public GraphTestRuntime Runtime;
        public MGDesktop Desktop;
        public MGInspector Inspector;
        private int _ElapsedMs;

        public void Frame(Point? mouse = null, bool pressed = false, KeyboardState keyboard = default)
        {
            _ElapsedMs += 16;
            var position = mouse ?? new Point(-50, -50);
            Runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(_ElapsedMs), TimeSpan.FromMilliseconds(16),
                new MouseState(position.X, position.Y, 0, pressed ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released,
                    ButtonState.Released, ButtonState.Released, ButtonState.Released),
                keyboard));
            Desktop.Update();
        }

        public void Press(params Keys[] keys)
        {
            Frame(keyboard: new KeyboardState(keys));
            Frame();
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
        all.Property("Ratio", Writable(() => values.Ratio, v => values.Ratio = v).WithMetadata(new InspectorPropertyMetadata { Minimum = 0, Maximum = 1 }));
        all.Property("Free", Writable(() => values.Free, v => values.Free = v));
        all.Property("Position", Writable(() => values.Position, v => values.Position = v)
            .WithMetadata(new InspectorPropertyMetadata { Minimum = -10, Maximum = 10 }));
        all.Property("Cell", Writable(() => values.Cell, v => values.Cell = v));
        all.Property("Name", Writable(() => values.Name, v => values.Name = v));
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

    [Theory]
    [InlineData("NaN")]
    [InlineData("nan")]
    [InlineData("-NaN")]
    public void NaN_Is_Refused_By_Number_Fields_And_Vector_Axes(string text)
    {
        var values = new Values();
        var harness = Create(BuildTree(values));

        var ratio = (InspectorNumberEditor<float>)harness.Editor("All/Ratio");
        ratio.Field.TextBox.SetText(text);
        ratio.Field.CommitText();
        Assert.Equal(0.5f, values.Ratio);
        Assert.Equal("0.5", ratio.Field.TextBox.Text);

        var free = (InspectorNumberEditor<float>)harness.Editor("All/Free");
        free.Field.TextBox.SetText(text);
        free.Field.CommitText();
        Assert.Equal(3f, values.Free);

        var position = (InspectorVectorEditor<Vector3>)harness.Editor("All/Position");
        position.AxisField(0).TextBox.SetText(text);
        position.AxisField(0).CommitText();
        Assert.Equal(new Vector3(1, 2, 3), values.Position);
        Assert.Equal("1", position.AxisField(0).TextBox.Text);
    }

    [Fact]
    public void Infinity_Is_Still_Clamped_To_The_Range()
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        var ratio = (InspectorNumberEditor<float>)harness.Editor("All/Ratio");

        ratio.Field.TextBox.SetText("Infinity");
        ratio.Field.CommitText();

        Assert.Equal(1f, values.Ratio);
    }

    [Fact]
    public void A_Struct_Without_IEquatable_Is_Refreshed_Without_Allocating()
    {
        var harness = Create(BuildTree(new Values()));
        Assert.IsType<InspectorReadOnlyTextEditor<Cell>>(harness.Editor("All/Cell"));
        harness.Inspector.RefreshValues();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var iteration = 0; iteration < 100; iteration++)
        {
            harness.Inspector.RefreshValues();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void The_Value_Comparer_Sees_A_Change_Of_A_Struct_Without_IEquatable()
    {
        var comparer = InspectorValueComparer<Cell>.Instance;
        Assert.True(comparer.Equals(new Cell { X = 1, Y = 2 }, new Cell { X = 1, Y = 2 }));
        Assert.False(comparer.Equals(new Cell { X = 1, Y = 2 }, new Cell { X = 1, Y = 3 }));
        Assert.Same(EqualityComparer<Vector3>.Default, InspectorValueComparer<Vector3>.Instance);
        Assert.Same(EqualityComparer<string>.Default, InspectorValueComparer<string>.Instance);
    }

    [Fact]
    public void Enumerations_Are_Listed_In_Declaration_Order_Without_Repeated_Values()
    {
        Assert.Equal(new[] { Priority.High, Priority.Medium, Priority.Low }, InspectorEnumEditor<Priority>.ListedValues);
    }

    [Fact]
    public void A_Slash_In_A_Category_Is_Kept_In_The_Display_Name()
    {
        InspectorBuilder builder = new();
        InspectorReflection.AddProperties(builder, new Slashed());
        var tree = builder.Build();

        Assert.True(tree.TryFind("Render\u2215Light/Shadow\u2215Cascade/Bias", out var bias));
        Assert.Equal("Shadow/Cascade", bias.Parent.DisplayName);
        Assert.Equal("Render/Light", bias.Parent.Parent.DisplayName);
    }

    [Fact]
    public void Text_Being_Typed_Is_Committed_To_Its_Object_When_The_Tree_Changes()
    {
        var first = new Values();
        var harness = Create(BuildTree(first));
        var name = (InspectorStringEditor)harness.Editor("All/Name");
        harness.Click(name.Field.TextBox);
        name.Field.TextBox.SetText("Sphere");
        Assert.True(name.IsEditing);

        var second = new Values { Name = "Light" };
        harness.Inspector.Tree = BuildTree(second);

        Assert.Equal("Sphere", first.Name);
        Assert.Equal("Light", second.Name);
    }

    [Fact]
    public void A_Host_Can_Commit_The_Text_Being_Typed_Before_It_Changes_The_Object()
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        var name = (InspectorStringEditor)harness.Editor("All/Name");
        harness.Click(name.Field.TextBox);
        name.Field.TextBox.SetText("Sphere");

        harness.Inspector.CommitPendingEdit();

        Assert.Equal("Sphere", values.Name);
        harness.Inspector.CommitPendingEdit();
        Assert.Equal("Sphere", values.Name);
    }

    [Fact]
    public void A_Slash_And_An_Underscore_Give_Two_Categories()
    {
        InspectorBuilder builder = new();
        InspectorReflection.AddProperties(builder, new SlashAndUnderscore());

        Assert.Equal(2, builder.Build().Roots.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Host_That_Sets_The_Tree_In_A_Setter_Commits_Once_On_Enter(bool rebuildOnlyOnChange)
    {
        var host = CreateRebuildingHost(rebuildOnlyOnChange, out var harness);
        var name = (InspectorStringEditor)harness.Editor("All/Name");
        harness.Click(name.Field.TextBox);
        name.Field.TextBox.SetText("Sphere");

        harness.Press(Keys.Enter);

        Assert.Equal("Sphere", host.Target.Name);
        Assert.Equal(1, host.MaxDepth);
    }

    [Fact]
    public void A_Property_Draft_Keeps_Redo_At_The_Original_Value_Until_Enter()
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        var field = ((InspectorStringEditor)harness.Editor("All/Name")).Field.TextBox;
        harness.Click(field);
        Assert.True(harness.Desktop.IsFocusedInspectorPropertyFieldIdle);
        Assert.True(harness.Desktop.ShouldCaptureGameplayInput());

        harness.Press(Keys.End);
        harness.Press(Keys.X);
        Assert.Equal("Cubex", field.Text);
        Assert.False(harness.Desktop.IsFocusedInspectorPropertyFieldIdle);
        harness.Press(Keys.LeftControl, Keys.Z);
        Assert.Equal("Cube", field.Text);
        Assert.False(harness.Desktop.IsFocusedInspectorPropertyFieldIdle);
        harness.Press(Keys.LeftControl, Keys.LeftShift, Keys.Z);
        Assert.Equal("Cubex", field.Text);
        Assert.Equal("Cube", values.Name);

        harness.Press(Keys.Back);
        Assert.Equal("Cube", field.Text);
        harness.Press(Keys.LeftControl, Keys.Z);
        Assert.Equal("Cubex", field.Text);
        harness.Press(Keys.LeftControl, Keys.Y);
        Assert.Equal("Cube", field.Text);
        harness.Press(Keys.Enter);
        Assert.Same(field, harness.Desktop.FocusedKeyboardHandler);
        Assert.True(harness.Desktop.IsFocusedInspectorPropertyFieldIdle);
        Assert.False(field.TryUndo());
        Assert.False(field.TryRedo());
    }

    [Fact]
    public void A_Host_Refresh_And_A_Focus_Change_Do_Not_Reuse_An_Old_Draft()
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        var field = ((InspectorStringEditor)harness.Editor("All/Name")).Field;
        harness.Click(field.TextBox);
        harness.Press(Keys.End);
        harness.Press(Keys.X);
        field.RestoreShownText();
        Assert.Equal("Cube", field.TextBox.Text);
        Assert.True(harness.Desktop.IsFocusedInspectorPropertyFieldIdle);

        harness.Press(Keys.End);
        harness.Press(Keys.Y);
        var number = ((InspectorNumberEditor<float>)harness.Editor("All/Free")).Field.TextBox;
        harness.Click(number);
        Assert.Equal("Cubey", values.Name);
        Assert.False(field.TextBox.TryUndo());
        Assert.Same(number, harness.Desktop.FocusedKeyboardHandler);
        Assert.True(harness.Desktop.IsFocusedInspectorPropertyFieldIdle);

        harness.Press(Keys.LeftControl, Keys.A);
        harness.Press(Keys.X);
        harness.Press(Keys.Enter);
        Assert.Equal("3", number.Text);
        Assert.True(harness.Desktop.IsFocusedInspectorPropertyFieldIdle);
        Assert.False(number.TryUndo());
        Assert.False(number.TryRedo());

        harness.Press(Keys.End);
        harness.Press(Keys.D4);
        harness.Inspector.Tree = InspectorTree.Empty;
        Assert.False(number.TryUndo());
        Assert.False(number.TryRedo());
    }

    [Fact]
    public void A_History_Rebuild_Keeps_Keyboard_Input_On_The_Same_Property_Row()
    {
        var before = new Values();
        var after = new Values { Free = 4 };
        var harness = Create(BuildTree(after));
        var field = ((InspectorNumberEditor<float>)harness.Editor("All/Free")).Field.TextBox;
        harness.Click(field);

        // The host restores the document before the desktop handles the same shortcut.
        harness.Inspector.Tree = BuildTree(before);
        harness.Press(Keys.LeftControl, Keys.Z);
        Assert.Same(field, harness.Desktop.FocusedKeyboardHandler);
        Assert.Same(field, ((InspectorNumberEditor<float>)harness.Editor("All/Free")).Field.TextBox);
        Assert.Equal("3", field.Text);
        harness.Press(Keys.LeftControl, Keys.A);
        harness.Press(Keys.D5);
        Assert.Equal("5", field.Text);
        var other = ((InspectorNumberEditor<float>)harness.Editor("All/Ratio")).Field.TextBox;
        Assert.Equal("0.5", other.Text);
        harness.Press(Keys.LeftControl, Keys.Z);
        harness.Press(Keys.Enter);

        harness.Inspector.Tree = BuildTree(after);
        harness.Press(Keys.LeftControl, Keys.Y);
        Assert.Same(field, harness.Desktop.FocusedKeyboardHandler);
        Assert.Same(field, ((InspectorNumberEditor<float>)harness.Editor("All/Free")).Field.TextBox);
        Assert.Equal("4", field.Text);

        InspectorBuilder remaining = new();
        remaining.Category("All").Property("Ratio", Writable(() => after.Ratio, value => after.Ratio = value));
        harness.Inspector.Tree = remaining.Build();
        Assert.Null(harness.Desktop.FocusedKeyboardHandler);
    }

    /// <summary>A property whose host throws, while the editor is bound or when the value is read.</summary>
    private sealed class ThrowingProperty : IInspectorProperty<float>
    {
        public bool ThrowsOnBind;
        public InvalidOperationException Exception { get; } = new("host");

        public Type ValueType => typeof(float);
        public string EditorKey => null;
        public bool IsReadOnly => ThrowsOnBind ? throw Exception : false;
        public bool IsEnabled => true;
        public bool HasMixedValues => false;
        public bool CanResetToDefault => false;
        public void ResetToDefault() { }
        public InspectorPropertyMetadata Metadata => InspectorPropertyMetadata.None;
        public object GetBoxedValue() => GetValue();
        public float GetValue() => throw Exception;
        public bool TrySetValue(float value) => throw Exception;
    }

    private static InspectorTree BuildSingle(string name, IInspectorProperty property)
    {
        InspectorBuilder builder = new();
        builder.Category("All").Property(name, property);
        return builder.Build();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Focused_Editor_Whose_Property_Throws_While_Rebound_Never_Types_Into_Another_Property(bool throwsOnBind)
    {
        var values = new Values();
        var harness = Create(BuildSingle("Free", Writable(() => values.Free, value => values.Free = value)));
        var field = ((InspectorNumberEditor<float>)harness.Editor("All/Free")).Field.TextBox;
        harness.Click(field);
        Assert.True(harness.Desktop.IsFocusedInspectorPropertyFieldIdle);

        ThrowingProperty throwing = new() { ThrowsOnBind = throwsOnBind };
        var throwingTree = BuildSingle("Free", throwing);
        Assert.Same(throwing.Exception, Assert.Throws<InvalidOperationException>(() => harness.Inspector.Tree = throwingTree));
        Assert.Equal(1, harness.Inspector.PooledEditorCount);

        // The check box takes the automatic focus that a key press gives when nothing is focused.
        var flag = false;
        InspectorBuilder other = new();
        var all = other.Category("All");
        all.Property("Flag", Writable(() => flag, value => flag = value));
        all.Property("Ratio", Writable(() => values.Ratio, value => values.Ratio = value));
        harness.Inspector.Tree = other.Build();
        harness.Frame();
        Assert.Same(field, ((InspectorNumberEditor<float>)harness.Editor("All/Ratio")).Field.TextBox);
        Assert.Null(harness.Desktop.FocusedKeyboardHandler);
        harness.Press(Keys.LeftControl, Keys.A);
        harness.Press(Keys.D5);
        harness.Press(Keys.Enter);

        Assert.Equal(0.5f, values.Ratio);
        Assert.Equal(3f, values.Free);
        Assert.NotSame(field, harness.Desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void Search_Keeps_Its_Own_Shift_Z_Behavior()
    {
        var harness = Create(BuildTree(new Values()));
        harness.Inspector.IsSearchBoxVisible = true;
        var search = harness.Inspector.SearchBox;
        search.SetText("A");
        harness.Frame();
        harness.Click(search);
        harness.Press(Keys.LeftControl, Keys.A);
        harness.Press(Keys.X);
        Assert.Equal("x", search.Text);
        Assert.False(harness.Desktop.IsFocusedInspectorPropertyFieldIdle);
        Assert.True(harness.Desktop.ShouldCaptureGameplayInput());
        harness.Press(Keys.LeftControl, Keys.LeftShift, Keys.Z);
        Assert.Equal("A", search.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Host_That_Sets_The_Tree_In_A_Setter_Can_Change_The_Selection_While_Text_Is_Typed(bool rebuildOnlyOnChange)
    {
        var host = CreateRebuildingHost(rebuildOnlyOnChange, out var harness);
        var first = host.Target;
        var name = (InspectorStringEditor)harness.Editor("All/Name");
        harness.Click(name.Field.TextBox);
        name.Field.TextBox.SetText("Sphere");

        var second = new Values { Name = "Light" };
        host.Target = second;
        var secondTree = host.Build(second);
        harness.Inspector.Tree = secondTree;

        Assert.Equal("Sphere", first.Name);
        Assert.Equal("Light", second.Name);
        Assert.Same(secondTree, harness.Inspector.Tree);
        Assert.Equal(1, host.MaxDepth);
        var editor = (InspectorStringEditor)harness.Editor("All/Name");
        Assert.Equal("Light", editor.Field.TextBox.Text);
        Assert.Equal(0, harness.Inspector.PooledEditorCount);
    }

    private static RebuildingHost CreateRebuildingHost(bool rebuildOnlyOnChange, out Harness harness)
    {
        var host = new RebuildingHost { Target = new Values(), RebuildOnlyOnChange = rebuildOnlyOnChange };
        harness = Create(InspectorTree.Empty);
        host.Inspector = harness.Inspector;
        harness.Inspector.Tree = host.Build(host.Target);
        harness.Frame();
        return host;
    }

    [Fact]
    public void Editing_One_Axis_Of_A_Mixed_Vector_Keeps_The_Other_Axes_Of_Each_Object()
    {
        var property = new TwoPositions();
        InspectorBuilder builder = new();
        builder.Category("All").Property("Position", property);
        var harness = Create(builder.Build());
        var position = (InspectorVectorEditor<Vector3>)harness.Editor("All/Position");
        Assert.Equal(InspectorValueEditor<Vector3>.MixedValueText, position.AxisField(1).TextBox.Text);

        position.AxisField(1).TextBox.SetText("9");
        position.AxisField(1).CommitText();

        Assert.Equal(new Vector3(1, 9, 3), property.First);
        Assert.Equal(new Vector3(4, 9, 6), property.Second);
    }

    [Theory]
    [InlineData(MGTheme.BuiltInTheme.Dark)]
    [InlineData(MGTheme.BuiltInTheme.Dark_Blue)]
    [InlineData(MGTheme.BuiltInTheme.Light_Gray)]
    public void The_Color_Field_Text_Stays_Readable_On_Its_Strip(MGTheme.BuiltInTheme theme)
    {
        var runtime = new GraphTestRuntime(new Rectangle(0, 0, 320, 200));
        var desktop = new MGDesktop(runtime);
        desktop.Resources.DefaultTheme = new MGTheme(theme, desktop.DefaultFontFamily);
        var window = new MGWindow(desktop, 0, 0, 300, 180);
        var field = new MGColorField(window);

        // The strip and its text follow the theme together, so one is light and the other dark.
        Assert.True(Math.Abs(Luminance(field.TextStripBackgroundColor) - Luminance(field.TextStripForegroundColor)) > 0.6f);
    }

    private static float Luminance(Color color) => (0.2126f * color.R + 0.7152f * color.G + 0.0722f * color.B) / 255f;
}
