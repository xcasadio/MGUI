using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Tests.Inspector;

/// <summary>The error line a property row shows under its value (ADR-0045).</summary>
public class InspectorErrorMessageTests
{
    private const string Message = "Mass must be positive";

    private sealed class Values
    {
        public float Mass = 2f;
        public float Drag = 0.1f;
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
        physics.Property("Drag", new InspectorProperty<float>(() => values.Drag));
        builder.Category("Rendering").Property("Name", new InspectorProperty<string>(() => "Cube"));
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
    public void The_Error_Appears_And_Disappears_With_The_Value_After_RefreshValues()
    {
        Values values = new();
        var harness = Create(BuildTree(values));
        var mass = harness.Row("Physics/Mass");
        Assert.Null(mass.ErrorMessage);
        Assert.Equal(Visibility.Collapsed, mass.ErrorText.Visibility);

        values.Error = Message;
        harness.Inspector.RefreshValues();
        harness.Frame();
        Assert.Equal(Message, mass.ErrorMessage);
        Assert.Equal(Visibility.Visible, mass.ErrorText.Visibility);
        Assert.Equal(Message, mass.ErrorText.Text);

        values.Error = string.Empty;
        harness.Inspector.RefreshValues();
        harness.Frame();
        Assert.Null(mass.ErrorMessage);
        Assert.Equal(Visibility.Collapsed, mass.ErrorText.Visibility);
    }

    [Fact]
    public void A_Property_Without_Error_Keeps_Its_Row_Height_And_The_Error_Adds_A_Line_To_Its_Row_Only()
    {
        Values values = new();
        var harness = Create(BuildTree(values));
        var mass = harness.Row("Physics/Mass");
        var drag = harness.Row("Physics/Drag");
        var baseHeight = mass.Root.LayoutBounds.Height;
        var dragHeight = drag.Root.LayoutBounds.Height;
        Assert.Equal(baseHeight, dragHeight);

        values.Error = Message;
        harness.Inspector.RefreshValues();
        harness.Frame();
        harness.Frame();
        Assert.True(mass.Root.LayoutBounds.Height > baseHeight, "the error line adds height");
        Assert.Equal(dragHeight, drag.Root.LayoutBounds.Height);
        Assert.Equal(dragHeight, harness.Row("Rendering/Name").Root.LayoutBounds.Height);

        values.Error = null;
        harness.Inspector.RefreshValues();
        harness.Frame();
        harness.Frame();
        Assert.Equal(baseHeight, mass.Root.LayoutBounds.Height);
    }

    [Fact]
    public void The_Error_Line_Starts_In_The_Value_Column()
    {
        Values values = new() { Error = Message };
        var harness = Create(BuildTree(values));
        var mass = harness.Row("Physics/Mass");

        Assert.Equal(Visibility.Visible, mass.ErrorText.Visibility);
        Assert.True(mass.ErrorText.LayoutBounds.Left >= harness.Inspector.EffectiveLabelColumnWidth);
        Assert.True(mass.ErrorText.LayoutBounds.Left <= mass.ValueHost.Parent.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Layout, mass.ValueHost.LayoutBounds).Left);
    }

    [Fact]
    public void RefreshValues_Does_Not_Allocate_When_The_Error_Did_Not_Change()
    {
        Values values = new() { Error = Message };
        var harness = Create(BuildTree(values));
        harness.Inspector.RefreshValues();

        var before = AllocationWindow.Start();
        for (var iteration = 0; iteration < 100; iteration++)
        {
            harness.Inspector.RefreshValues();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void A_New_String_With_The_Same_Text_Does_Not_Touch_The_Line()
    {
        Values values = new() { Error = Message };
        InspectorBuilder builder = new();
        builder.Category("Physics").Property("Mass", new InspectorProperty<float>(() => values.Mass).WithErrorMessage(() => new string(values.Error.AsSpan())));
        var harness = Create(builder.Build());
        var mass = harness.Row("Physics/Mass");
        var shown = mass.ErrorMessage;

        harness.Inspector.RefreshValues();

        Assert.Same(shown, mass.ErrorMessage);
    }

    [Fact]
    public void The_Search_Keeps_The_Error_Line_With_Its_Matching_Property()
    {
        Values values = new() { Error = Message };
        var harness = Create(BuildTree(values));

        harness.Inspector.SearchText = "mass";
        harness.Frame();
        harness.Frame();

        Assert.Equal(new[] { "Physics", "Physics/Mass" }, harness.Inspector.VisibleNodes.Select(node => node.Id).ToArray());
        var mass = harness.Row("Physics/Mass");
        Assert.Equal(Visibility.Visible, mass.ErrorText.Visibility);
        Assert.Equal(Message, mass.ErrorText.Text);

        values.Error = null;
        harness.Inspector.RefreshValues();
        Assert.Equal(Visibility.Collapsed, mass.ErrorText.Visibility);
    }

    [Fact]
    public void The_Themes_Give_The_Error_Line_Its_Color()
    {
        var dark = new MGTheme(MGTheme.BuiltInTheme.Dark, new MGDesktop(new GraphTestRuntime(new Rectangle(0, 0, 100, 100))).DefaultFontFamily).PropertyGrid;
        var light = new MGTheme(MGTheme.BuiltInTheme.Light_Gray, new MGDesktop(new GraphTestRuntime(new Rectangle(0, 0, 100, 100))).DefaultFontFamily).PropertyGrid;
        Assert.Equal(new Color(255, 107, 107), dark.InspectorErrorColor);
        Assert.Equal(new Color(178, 34, 34), light.InspectorErrorColor);
    }
}
