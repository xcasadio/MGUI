using System.Globalization;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;

namespace MGUI.Tests.Inspector;

/// <summary>Numbers are rounded at rest and shown in full while their field has the focus; the display never writes (ADR-0075).</summary>
public class InspectorNumberDisplayTests
{
    private sealed class Harness
    {
        public GraphTestRuntime Runtime;
        public MGDesktop Desktop;
        public MGWindow Window;
        public MGInspector Inspector;

        public float Yaw = 45.000004f;
        public Vector3 Position = new(-6.1237245f, 4.999999f, 0.41500002f);
        public int Writes;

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

        public void Settle()
        {
            Frame();
            Frame();
            Frame();
        }

        public void Press(Keys key)
        {
            _Keyboard = new KeyboardState(key);
            Frame();
            _Keyboard = new KeyboardState();
            Settle();
        }

        public void Click(Point position)
        {
            _Mouse = position;
            Frame();
            _LeftButton = ButtonState.Pressed;
            Frame();
            _LeftButton = ButtonState.Released;
            Settle();
        }

        public void Focus(MGTextBox textBox)
        {
            Desktop.QueueFocusedKeyboardHandler(textBox, KeyboardFocusSource.Programmatic);
            Settle();
        }

        public InspectorRow Row(string id)
        {
            Assert.True(Inspector.Tree.TryFind(id, out var node), id);
            Assert.True(Inspector.TryGetRow(node, out var row), id);
            return row;
        }

        public InspectorNumberEditor<float> YawEditor => (InspectorNumberEditor<float>)Row("Camera/Yaw").Editor;
        public InspectorVectorEditor<Vector3> PositionEditor => (InspectorVectorEditor<Vector3>)Row("Camera/Position").Editor;
        public string YawText => YawEditor.Field.TextBox.Text;
        public string Axis(int axis) => PositionEditor.AxisField(axis).TextBox.Text;
    }

    private static Harness Create(Action<InspectorNodeBuilder> more = null)
    {
        Harness harness = new() { Runtime = new GraphTestRuntime(new Rectangle(0, 0, 800, 600)) };
        harness.Desktop = new MGDesktop(harness.Runtime);
        harness.Window = new MGWindow(harness.Desktop, 0, 0, 600, 500);
        harness.Inspector = new MGInspector(harness.Window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        harness.Window.SetContent(harness.Inspector);
        harness.Desktop.Windows.Add(harness.Window);

        InspectorBuilder builder = new();
        var camera = builder.Category("Camera");
        camera.Property("Yaw", new InspectorProperty<float>(() => harness.Yaw, v => { harness.Writes++; harness.Yaw = v; return true; }));
        camera.Property("Position", new InspectorProperty<Vector3>(() => harness.Position, v => { harness.Writes++; harness.Position = v; return true; }));
        more?.Invoke(camera);
        harness.Inspector.Tree = builder.Build();
        harness.Settle();
        return harness;
    }

    [Theory]
    [InlineData(-6.1237245f, "-6.12372")]
    [InlineData(4.999999f, "5")]
    [InlineData(45.000004f, "45")]
    [InlineData(0.41500002f, "0.415")]
    [InlineData(0.00001234f, "1.234E-05")]
    [InlineData(1234567f, "1234567")]
    [InlineData(100000.5f, "100000.5")]
    [InlineData(12345678f, "12345678")]
    [InlineData(16777213f, "16777213")]
    [InlineData(-123456789f, "-123456792")]
    [InlineData(0f, "0")]
    [InlineData(float.PositiveInfinity, "Infinity")]
    public void A_Number_Is_Rounded_At_Rest_And_Never_Shows_As_Zero(float value, string expected)
    {
        var harness = Create();
        harness.Yaw = value;
        harness.Inspector.RefreshValues();

        Assert.Equal(expected, harness.YawText);
        Assert.Equal(0, harness.Writes);
    }

    [Fact]
    public void Each_Axis_Is_Rounded_And_Integers_Are_Not()
    {
        var count = 1234567;
        var harness = Create(camera => camera.Property("Count", new InspectorProperty<int>(() => count)));

        Assert.Equal("-6.12372", harness.Axis(0));
        Assert.Equal("5", harness.Axis(1));
        Assert.Equal("0.415", harness.Axis(2));
        Assert.Equal("1234567", ((InspectorNumberEditor<int>)harness.Row("Camera/Count").Editor).Field.TextBox.Text);
    }

    [Fact]
    public void A_Focused_Field_Shows_The_Whole_Value_And_Rounds_It_Again_Without_Writing()
    {
        var harness = Create();
        var bits = BitConverter.SingleToInt32Bits(harness.Yaw);

        harness.Focus(harness.YawEditor.Field.TextBox);
        Assert.Equal(45.000004f.ToString(CultureInfo.InvariantCulture), harness.YawText);
        Assert.False(harness.YawEditor.IsEditing);
        harness.Focus(harness.PositionEditor.AxisField(1).TextBox);

        Assert.Equal("45", harness.YawText);
        Assert.Equal("4.999999", harness.Axis(1));
        Assert.Equal("-6.12372", harness.Axis(0));
        Assert.Equal(0, harness.Writes);
        Assert.Equal(bits, BitConverter.SingleToInt32Bits(harness.Yaw));
    }

    [Fact]
    public void Tab_Clicks_Enter_And_A_Pending_Commit_Write_Nothing()
    {
        var harness = Create();
        var editor = harness.PositionEditor;
        var textBox = editor.AxisField(0).TextBox;
        var start = textBox.Parent.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, textBox.LayoutBounds);

        harness.Click(start.Center);
        Assert.Equal("-6.1237245", harness.Axis(0));
        harness.Press(Keys.Enter);
        editor.CommitPendingEdit();
        harness.Press(Keys.Tab);
        Assert.Equal("-6.12372", harness.Axis(0));
        Assert.Equal("4.999999", harness.Axis(1));
        harness.Press(Keys.Tab);
        harness.Press(Keys.Tab);
        editor.CommitPendingEdit();
        harness.Yaw = harness.Yaw;
        harness.Inspector.RefreshValues();

        Assert.Equal(0, harness.Writes);
        Assert.Equal(new Vector3(-6.1237245f, 4.999999f, 0.41500002f), harness.Position);
    }

    [Fact]
    public void A_Typed_Value_Is_Written_And_Rounded_When_The_Field_Is_Left()
    {
        var harness = Create();
        var textBox = harness.YawEditor.Field.TextBox;
        harness.Focus(textBox);

        textBox.SetText("45");
        harness.Press(Keys.Enter);
        Assert.Equal(45f, harness.Yaw);
        textBox.SetText("1.23456789");
        harness.Press(Keys.Enter);
        Assert.Equal(1.23456789f.ToString(CultureInfo.InvariantCulture), harness.YawText);
        harness.Focus(harness.PositionEditor.AxisField(0).TextBox);

        Assert.Equal("1.23457", harness.YawText);
        Assert.Equal(1.23456789f, harness.Yaw);
        Assert.Equal(2, harness.Writes);
    }

    [Fact]
    public void A_Refused_Text_Is_Replaced_By_The_Value_And_Writes_Nothing()
    {
        var harness = Create();
        var textBox = harness.YawEditor.Field.TextBox;
        harness.Focus(textBox);

        textBox.SetText("abc");
        harness.Focus(harness.PositionEditor.AxisField(0).TextBox);

        Assert.Equal("45", harness.YawText);
        Assert.NotNull(harness.Row("Camera/Yaw").ErrorMessage);
        Assert.Equal(0, harness.Writes);
    }

    [Fact]
    public void A_Value_Changed_By_The_Host_While_Focused_Shows_In_Full()
    {
        var harness = Create();
        harness.Focus(harness.YawEditor.Field.TextBox);

        harness.Yaw = 12.000001f;
        harness.Inspector.RefreshValues();

        Assert.Equal(12.000001f.ToString(CultureInfo.InvariantCulture), harness.YawText);
        Assert.Equal(0, harness.Writes);
    }

    [Fact]
    public void A_Caret_Put_At_The_End_Stays_At_The_End_Of_The_Whole_Value()
    {
        var harness = Create();
        var textBox = harness.YawEditor.Field.TextBox;
        var bounds = textBox.Parent.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, textBox.LayoutBounds);

        harness.Click(new Point(bounds.Right - 6, bounds.Center.Y));

        Assert.Equal(harness.YawText.Length, textBox.Caret.Position.Value.IndexInOriginalText);
    }

    [Fact]
    public void A_French_Culture_Changes_Neither_The_Text_Nor_The_Value()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var harness = Create();
            Assert.Equal("-6.12372", harness.Axis(0));

            harness.Focus(harness.PositionEditor.AxisField(0).TextBox);
            Assert.Equal("-6.1237245", harness.Axis(0));
            harness.Focus(harness.YawEditor.Field.TextBox);

            Assert.Equal(0, harness.Writes);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Not_A_Number_Is_Shown_As_Such_And_Never_Written()
    {
        var harness = Create();
        harness.Yaw = float.NaN;
        harness.Inspector.RefreshValues();

        harness.Focus(harness.YawEditor.Field.TextBox);
        Assert.Equal("NaN", harness.YawText);
        harness.Focus(harness.PositionEditor.AxisField(0).TextBox);

        Assert.Equal("NaN", harness.YawText);
        Assert.Equal(0, harness.Writes);
    }

    [Fact]
    public void Undo_Never_Brings_Back_A_Rounded_Text()
    {
        var harness = Create();
        var textBox = harness.YawEditor.Field.TextBox;
        for (var pass = 0; pass < 2; pass++)
        {
            harness.Focus(textBox);
            Assert.False(textBox.TryUndo());
            Assert.Equal("45.000004", textBox.Text);
            harness.Focus(harness.PositionEditor.AxisField(0).TextBox);
        }

        Assert.Equal(0, harness.Writes);
    }

    [Fact]
    public void A_Read_Only_Field_Shows_The_Whole_Value_And_Writes_Nothing()
    {
        var harness = Create(camera => camera.Property("Fixed", new InspectorProperty<float>(() => 45.000004f)));
        var editor = (InspectorNumberEditor<float>)harness.Row("Camera/Fixed").Editor;
        Assert.True(editor.Field.TextBox.IsReadonly);
        Assert.Equal("45", editor.Field.TextBox.Text);

        harness.Focus(editor.Field.TextBox);
        Assert.Equal("45.000004", editor.Field.TextBox.Text);
        harness.Focus(harness.YawEditor.Field.TextBox);

        Assert.Equal("45", editor.Field.TextBox.Text);
    }

    [Fact]
    public void Mixed_Values_Stay_Mixed_Under_The_Focus()
    {
        var value = 1.5f;
        var harness = Create(camera => camera.Property("Mixed", new InspectorProperty<float>(() => value, v => { value = v; return true; })
            .WithMixedValues(() => true)));
        var editor = (InspectorNumberEditor<float>)harness.Row("Camera/Mixed").Editor;

        harness.Focus(editor.Field.TextBox);

        Assert.Equal(InspectorValueEditor<float>.MixedValueText, editor.Field.TextBox.Text);
    }
}
