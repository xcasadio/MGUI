using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Shared.Input.Mouse;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Tests.Inspector;

public class InspectorControlTests
{
    private const int WindowWidth = 400;

    private sealed class Harness
    {
        public GraphTestRuntime Runtime;
        public MGDesktop Desktop;
        public MGWindow Window;
        public MGInspector Inspector;
        public int ElapsedMs;
        public Point Mouse = new(-50, -50);

        public void Frame(MouseButton? pressed = null)
        {
            ElapsedMs += 16;
            Runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(ElapsedMs), TimeSpan.FromMilliseconds(16),
                new MouseState(Mouse.X, Mouse.Y, 0, pressed == MouseButton.Left ? ButtonState.Pressed : ButtonState.Released,
                    ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState()));
            Desktop.Update();
        }

        public InspectorRow Row(string id)
        {
            Assert.True(Inspector.Tree.TryFind(id, out var node), id);
            Assert.True(Inspector.TryGetRow(node, out var row), id);
            return row;
        }

        public Point ScreenCenter(MGElement element)
        {
            var bounds = element.Parent.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, element.LayoutBounds);
            return bounds.Center;
        }
    }

    private sealed class Values
    {
        public string Name = "Cube";
        public string Tag = "Untagged";
        public string Shadow = "On";
        public bool ShadowEnabled = true;
    }

    private static InspectorTree BuildTree(Values values)
    {
        InspectorBuilder builder = new();
        var transform = builder.Category("Transform");
        transform.Property("Name", new InspectorProperty<string>(() => values.Name, v => { values.Name = v; return true; }).WithDefaultValue("Cube"));
        transform.Property("Tag", new InspectorProperty<string>(() => values.Tag));
        var advanced = transform.Group("Advanced", isExpandedByDefault: false);
        advanced.Property("Shadow", new InspectorProperty<string>(() => values.Shadow).WithIsEnabled(() => values.ShadowEnabled));
        builder.Category("Lighting").Header("Probes");
        return builder.Build();
    }

    private static Harness Create(InspectorTree tree)
    {
        Harness harness = new()
        {
            Runtime = new GraphTestRuntime(new Rectangle(0, 0, 480, 400)),
        };
        harness.Desktop = new MGDesktop(harness.Runtime);
        harness.Window = new MGWindow(harness.Desktop, 0, 0, WindowWidth, 360);
        harness.Inspector = new MGInspector(harness.Window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        harness.Window.SetContent(harness.Inspector);
        harness.Desktop.Windows.Add(harness.Window);
        harness.Inspector.Tree = tree;
        harness.Frame();
        harness.Frame();
        return harness;
    }

    [Fact]
    public void Lists_The_Nodes_Whose_Ancestors_Are_Expanded()
    {
        var harness = Create(BuildTree(new Values()));

        Assert.Equal(new[] { "Transform", "Transform/Name", "Transform/Tag", "Transform/Advanced", "Lighting", "Lighting/Probes" },
            harness.Inspector.VisibleNodes.Select(x => x.Id));
        Assert.False(harness.Inspector.Tree.TryFind("Transform/Advanced/Shadow", out var shadow) && harness.Inspector.TryGetRow(shadow, out _),
            "the row of a node inside a collapsed group is created on its first expansion");
    }

    [Fact]
    public void Every_Property_Row_Shares_The_Splitter_Column_Whatever_Its_Depth()
    {
        var harness = Create(BuildTree(new Values()));
        harness.Inspector.Tree.TryFind("Transform/Advanced", out var advanced);
        harness.Inspector.SetExpanded(advanced, true);
        harness.Frame();
        harness.Frame();

        var nameSplitter = harness.Row("Transform/Name").Splitter;
        var shadowSplitter = harness.Row("Transform/Advanced/Shadow").Splitter;
        Assert.Equal(harness.ScreenCenter(nameSplitter).X, harness.ScreenCenter(shadowSplitter).X);

        var before = harness.ScreenCenter(nameSplitter).X;
        harness.Inspector.LabelColumnWidth = harness.Inspector.EffectiveLabelColumnWidth + 40;
        harness.Frame();
        harness.Frame();

        Assert.Equal(before + 40, harness.ScreenCenter(nameSplitter).X);
        Assert.Equal(harness.ScreenCenter(nameSplitter).X, harness.ScreenCenter(shadowSplitter).X);
    }

    [Fact]
    public void The_Label_Column_Is_Clamped_To_A_Fraction_Of_The_Width()
    {
        var harness = Create(BuildTree(new Values()));
        harness.Inspector.LabelColumnWidth = 5000;
        harness.Frame();

        var width = harness.Inspector.LayoutBounds.Width;
        Assert.True(width > 0);
        Assert.Equal((int)(width * harness.Inspector.MaximumLabelColumnFraction), harness.Inspector.EffectiveLabelColumnWidth);
        Assert.Equal(5000, harness.Inspector.LabelColumnWidth);

        harness.Inspector.LabelColumnWidth = 1;
        harness.Frame();
        Assert.Equal((int)(width * harness.Inspector.MinimumLabelColumnFraction), harness.Inspector.EffectiveLabelColumnWidth);
    }

    [Fact]
    public void Clicking_A_Category_Header_Collapses_It_And_The_Store_Keeps_It_For_The_Next_Tree()
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        var header = harness.Row("Transform").Root;

        harness.Mouse = harness.ScreenCenter(header);
        harness.Frame();
        harness.Frame(MouseButton.Left);
        harness.Frame();

        Assert.Equal(new[] { "Transform", "Lighting", "Lighting/Probes" }, harness.Inspector.VisibleNodes.Select(x => x.Id));
        Assert.True(harness.Inspector.ExpansionStore.TryGetIsExpanded("Transform", out var isExpanded));
        Assert.False(isExpanded);

        harness.Inspector.Tree = BuildTree(values);
        Assert.Equal(new[] { "Transform", "Lighting", "Lighting/Probes" }, harness.Inspector.VisibleNodes.Select(x => x.Id));
    }

    [Fact]
    public void Dragging_The_Splitter_Changes_The_Label_Column_Width()
    {
        var harness = Create(BuildTree(new Values()));
        var start = harness.Inspector.EffectiveLabelColumnWidth;
        var splitter = harness.Row("Transform/Name").Splitter;
        var raised = 0;
        harness.Inspector.LabelColumnWidthChanged += (_, _) => raised++;

        harness.Mouse = harness.ScreenCenter(splitter);
        harness.Frame();
        harness.Frame(MouseButton.Left);
        for (var step = 1; step <= 6; step++)
        {
            harness.Mouse = new Point(harness.Mouse.X + 5, harness.Mouse.Y);
            harness.Frame(MouseButton.Left);
        }

        harness.Frame();

        Assert.False(splitter.IsDragging);
        Assert.InRange(harness.Inspector.LabelColumnWidth, start + 20, start + 30);
        Assert.True(raised > 0);
    }

    [Fact]
    public void Refresh_Greys_Out_Disabled_Rows_And_Shows_The_Reset_Button_Of_Modified_Values()
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        harness.Inspector.Tree.TryFind("Transform/Advanced", out var advanced);
        harness.Inspector.SetExpanded(advanced, true);
        harness.Frame();

        var name = harness.Row("Transform/Name");
        var shadow = harness.Row("Transform/Advanced/Shadow");
        Assert.False(name.IsResetVisible);
        Assert.True(shadow.IsRowEnabled);

        values.Name = "Sphere";
        values.ShadowEnabled = false;
        harness.Inspector.RefreshValues();

        Assert.True(name.IsResetVisible);
        Assert.Equal("Sphere", ((InspectorStringEditor)name.Editor).Field.TextBox.Text);
        Assert.False(shadow.IsRowEnabled);
        Assert.False(shadow.LabelArea.IsEnabled);
    }

    [Fact]
    public void Refresh_Does_Not_Allocate_When_Nothing_Changed()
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

    [Fact]
    public void A_New_Tree_Releases_The_Editors_Of_The_Previous_One()
    {
        var harness = Create(BuildTree(new Values()));
        var editor = harness.Row("Transform/Name").Editor;
        Assert.NotNull(editor.Property);

        harness.Inspector.Tree = InspectorTree.Empty;

        Assert.Null(editor.Property);
        Assert.Empty(harness.Inspector.VisibleNodes);
    }
}
