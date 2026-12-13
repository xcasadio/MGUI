using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Tests.Inspector;

/// <summary>The message a row shows under its value when the typed text is not a number (ADR-0046).</summary>
public class InspectorInputErrorTests
{
    private sealed class Values
    {
        public float Mass = 2f;
        public Vector3 Position = new(1, 2, 3);
        public string Error;
    }

    private sealed class Harness
    {
        public GraphTestRuntime Runtime;
        public MGDesktop Desktop;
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

        public InspectorRow Row(string id)
        {
            Assert.True(Inspector.Tree.TryFind(id, out var node), id);
            Assert.True(Inspector.TryGetRow(node, out var row), id);
            return row;
        }
    }

    private static InspectorTree BuildTree(Values values)
    {
        InspectorBuilder builder = new();
        var physics = builder.Category("Physics");
        physics.Property("Mass", new InspectorProperty<float>(() => values.Mass, v => { values.Mass = v; return true; })
            .WithErrorMessage(() => values.Error));
        physics.Property("Position", new InspectorProperty<Vector3>(() => values.Position, v => { values.Position = v; return true; }));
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
    public void An_Unreadable_Number_Shows_A_Message_At_Once_And_The_Next_Applied_Value_Clears_It()
    {
        Values values = new();
        var harness = Create(BuildTree(values));
        var row = harness.Row("Physics/Mass");
        var editor = (InspectorNumberEditor<float>)row.Editor;

        editor.Field.TextBox.SetText("abc");
        editor.Field.CommitText();

        // No RefreshValues: the host does not refresh after a text that was not applied.
        Assert.Equal(2f, values.Mass);
        Assert.Equal("2", editor.Field.TextBox.Text);
        Assert.Equal("'abc' is not a number.", editor.InputErrorMessage);
        Assert.Equal("'abc' is not a number.", row.ErrorMessage);
        Assert.Equal(Visibility.Visible, row.ErrorText.Visibility);

        editor.Field.TextBox.SetText("5");
        editor.Field.CommitText();
        Assert.Equal(5f, values.Mass);
        Assert.Null(editor.InputErrorMessage);
        Assert.Null(row.ErrorMessage);
        Assert.Equal(Visibility.Collapsed, row.ErrorText.Visibility);
    }

    [Fact]
    public void An_Unreadable_Axis_Shows_A_Message_And_An_Applied_Axis_Clears_It()
    {
        Values values = new();
        var harness = Create(BuildTree(values));
        var row = harness.Row("Physics/Position");
        var editor = (InspectorVectorEditor<Vector3>)row.Editor;

        editor.AxisField(0).TextBox.SetText("x");
        editor.AxisField(0).CommitText();
        Assert.Equal(new Vector3(1, 2, 3), values.Position);
        Assert.Equal("'x' is not a number.", row.ErrorMessage);

        editor.AxisField(2).TextBox.SetText("7");
        editor.AxisField(2).CommitText();
        Assert.Equal(new Vector3(1, 2, 7), values.Position);
        Assert.Null(row.ErrorMessage);
    }

    [Fact]
    public void The_Property_Error_Comes_First_And_Each_Message_Goes_Away_On_Its_Own()
    {
        Values values = new() { Error = "Mass must be positive" };
        var harness = Create(BuildTree(values));
        var row = harness.Row("Physics/Mass");
        var editor = (InspectorNumberEditor<float>)row.Editor;
        Assert.Equal("Mass must be positive", row.ErrorMessage);

        editor.Field.TextBox.SetText("abc");
        editor.Field.CommitText();
        Assert.Equal("Mass must be positive\n'abc' is not a number.", row.ErrorMessage);

        values.Error = null;
        harness.Inspector.RefreshValues();
        Assert.Equal("'abc' is not a number.", row.ErrorMessage);
    }

    [Fact]
    public void Unbinding_The_Editor_Clears_The_Message_And_A_New_Tree_Shows_None()
    {
        Values values = new();
        var harness = Create(BuildTree(values));
        var editor = (InspectorNumberEditor<float>)harness.Row("Physics/Mass").Editor;

        editor.Field.TextBox.SetText("abc");
        editor.Field.CommitText();
        Assert.NotNull(editor.InputErrorMessage);

        // A new tree releases the rows; the pooled editor is unbound, then may be bound again to the new row.
        harness.Inspector.Tree = BuildTree(values);
        harness.Frame();
        Assert.Null(editor.InputErrorMessage);
        var row = harness.Row("Physics/Mass");
        Assert.Null(row.ErrorMessage);
        Assert.Equal(Visibility.Collapsed, row.ErrorText.Visibility);
    }
}
