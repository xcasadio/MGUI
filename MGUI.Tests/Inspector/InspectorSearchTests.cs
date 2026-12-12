using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace MGUI.Tests.Inspector;

public class InspectorSearchTests
{
    private sealed class Values
    {
        public float Mass = 2f;
        public float Drag = 0.1f;
        public bool CastShadows = true;
        public string Name = "Cube";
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
        }

        public string[] VisibleIds()
        {
            var ids = new string[Inspector.VisibleNodes.Count];
            for (var index = 0; index < ids.Length; index++)
            {
                ids[index] = Inspector.VisibleNodes[index].Id;
            }

            return ids;
        }
    }

    private static InspectorTree BuildTree(Values values)
    {
        InspectorBuilder builder = new();
        var physics = builder.Category("Physics");
        physics.Property("Mass", new InspectorProperty<float>(() => values.Mass, v => { values.Mass = v; return true; }).WithDefaultValue(1f));
        var advanced = physics.Group("Advanced", isExpandedByDefault: false);
        advanced.Property("Drag", new InspectorProperty<float>(() => values.Drag, v => { values.Drag = v; return true; }));
        var rendering = builder.Category("Rendering");
        rendering.Property("CastShadows", new InspectorProperty<bool>(() => values.CastShadows, v => { values.CastShadows = v; return true; }), "Cast Shadows");
        rendering.Property("Name", new InspectorProperty<string>(() => values.Name));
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
    public void The_Search_Shows_The_Matches_With_Their_Ancestors_Even_In_Collapsed_Groups()
    {
        var harness = Create(BuildTree(new Values()));
        Assert.DoesNotContain("Physics/Advanced/Drag", harness.VisibleIds());

        harness.Inspector.SearchText = "drag";

        Assert.Equal(new[] { "Physics", "Physics/Advanced", "Physics/Advanced/Drag" }, harness.VisibleIds());
        Assert.True(harness.Inspector.IsFiltering);
    }

    [Fact]
    public void A_Matching_Category_Shows_Its_Whole_Content_And_Display_Names_Are_Searched()
    {
        var harness = Create(BuildTree(new Values()));

        harness.Inspector.SearchText = "RENDER";
        Assert.Equal(new[] { "Rendering", "Rendering/CastShadows", "Rendering/Name" }, harness.VisibleIds());

        harness.Inspector.SearchText = "cast sh";
        Assert.Equal(new[] { "Rendering", "Rendering/CastShadows" }, harness.VisibleIds());

        harness.Inspector.SearchText = "nothing";
        Assert.Empty(harness.VisibleIds());
    }

    [Fact]
    public void Clearing_The_Search_Restores_The_Expansion_State_Which_The_Search_Did_Not_Change()
    {
        var harness = Create(BuildTree(new Values()));
        var before = harness.VisibleIds();
        Assert.True(harness.Inspector.Tree.TryFind("Physics/Advanced", out var advanced));

        harness.Inspector.SearchText = "drag";
        harness.Inspector.ToggleExpanded(advanced);
        Assert.False(harness.Inspector.IsExpanded(advanced));
        harness.Inspector.SearchText = string.Empty;

        Assert.Equal(before, harness.VisibleIds());
        Assert.False(harness.Inspector.IsExpanded(advanced));
    }

    [Fact]
    public void Typing_In_The_Search_Box_Filters_The_Rows()
    {
        var harness = Create(BuildTree(new Values()));
        Assert.False(harness.Inspector.IsSearchBoxVisible);
        harness.Inspector.IsSearchBoxVisible = true;

        harness.Inspector.SearchBox.SetText("mass");

        Assert.Equal("mass", harness.Inspector.SearchText);
        Assert.Equal(new[] { "Physics", "Physics/Mass" }, harness.VisibleIds());
    }

    [Fact]
    public void The_Reset_Button_Writes_The_Default_Value_And_Hides_Itself()
    {
        var values = new Values();
        var harness = Create(BuildTree(values));
        Assert.True(harness.Inspector.Tree.TryFind("Physics/Mass", out var node));
        Assert.True(harness.Inspector.TryGetRow(node, out var row));
        Assert.True(row.IsResetVisible);

        harness.Click(row.ResetButton);

        Assert.Equal(1f, values.Mass);
        Assert.False(row.IsResetVisible);
    }

    [Fact]
    public void Filtering_Allocates_Nothing_Once_The_Output_List_Has_Grown()
    {
        var tree = BuildTree(new Values());
        List<InspectorNode> output = new(16);
        tree.CollectMatching(output, "a");

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var iteration = 0; iteration < 100; iteration++)
        {
            tree.CollectMatching(output, "a");
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
