using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Shared.Input.Mouse;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;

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

    private static Harness Create(InspectorTree tree, MGTheme.BuiltInTheme? theme = null)
    {
        Harness harness = new()
        {
            Runtime = new GraphTestRuntime(new Rectangle(0, 0, 480, 400)),
        };
        harness.Desktop = new MGDesktop(harness.Runtime);
        if (theme.HasValue)
        {
            harness.Desktop.Resources.DefaultTheme = new MGTheme(theme.Value, harness.Desktop.DefaultFontFamily);
        }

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
    public void The_Dark_Theme_Draws_Cells_Without_Border_Or_Background_And_Gray_Lines_Under_Headers_And_Rows()
    {
        var harness = Create(BuildTree(new Values()), MGTheme.BuiltInTheme.Dark);

        var header = harness.Row("Transform");
        Assert.Equal(new Thickness(0, 0, 0, 1), header.Root.BorderThickness);
        Assert.Equal(new Color(70, 70, 70), Assert.IsType<MGSolidFillBrush>(Assert.IsType<MGUniformBorderBrush>(header.Root.BorderBrush).Brush).Color);
        AssertTransparentCell(header.ArrowSlot);

        var name = harness.Row("Transform/Name");
        AssertTransparentCell(name.ArrowSlot);
        AssertTransparentCell(name.ValueHost);
        AssertTransparentCell(name.ResetSlot);
        Assert.Equal(new Thickness(0, 0, 0, 1), name.Root.BorderThickness);
        var separator = Assert.IsType<MGUniformBorderBrush>(name.Root.BorderBrush);
        Assert.Equal(new Color(70, 70, 70), Assert.IsType<MGSolidFillBrush>(separator.Brush).Color);

        static void AssertTransparentCell(MGBorder cell)
        {
            Assert.Equal(new Thickness(0), cell.BorderThickness);
            Assert.Equal(Color.Transparent, Assert.IsType<MGSolidFillBrush>(cell.BackgroundBrush.NormalValue).Color);
        }
    }

    [Fact]
    public void The_Dark_Theme_Keeps_Gray_Separators_For_The_Property_Grid()
    {
        var settings = new MGTheme(MGTheme.BuiltInTheme.Dark, new MGDesktop(new GraphTestRuntime(new Rectangle(0, 0, 100, 100))).DefaultFontFamily).PropertyGrid;

        Assert.Equal(new Color(63, 63, 63), Assert.IsType<MGSolidFillBrush>(settings.RowSeparatorBrush).Color);
        Assert.Equal(new Color(70, 70, 70), Assert.IsType<MGSolidFillBrush>(settings.InspectorRowSeparatorBrush).Color);
    }

    /// <summary>A property whose value comes from a parent unless the object overrides it.</summary>
    private sealed class OverridableProperty : IInspectorProperty<string>
    {
        public string Parent = "Inherited";
        public string Local;

        public Type ValueType => typeof(string);
        public string EditorKey => null;
        public bool IsReadOnly => false;
        public bool IsEnabled => true;
        public bool HasMixedValues => false;
        public bool CanResetToDefault => Local != null;
        public bool IsOverridden => Local != null;
        public InspectorPropertyMetadata Metadata => InspectorPropertyMetadata.None;
        public void ResetToDefault() => Local = null;
        public object GetBoxedValue() => GetValue();
        public string GetValue() => Local ?? Parent;

        public bool TrySetValue(string value)
        {
            Local = value;
            return true;
        }
    }

    [Fact]
    public void An_Overridden_Property_Shows_Its_Label_In_Bold_Until_It_Is_Reset()
    {
        OverridableProperty property = new();
        InspectorBuilder builder = new();
        builder.Category("Surface").Property("Albedo", property);
        builder.Category("Other").Property("Plain", new InspectorProperty<string>(() => "x"));
        var harness = Create(builder.Build());

        var row = harness.Row("Surface/Albedo");
        Assert.False(row.IsOverriddenShown);
        Assert.False(harness.Row("Other/Plain").IsOverriddenShown);

        property.TrySetValue("Red");
        harness.Inspector.RefreshValues();
        Assert.True(row.IsOverriddenShown);
        Assert.True(row.IsResetVisible);

        property.ResetToDefault();
        harness.Inspector.RefreshValues();
        Assert.False(row.IsOverriddenShown);
        Assert.Null(property.Local);
    }

    [Fact]
    public void Labels_Draw_Their_Name_As_Written_And_Are_Bold_Through_The_Text_Block()
    {
        OverridableProperty property = new();
        InspectorBuilder builder = new();
        var category = builder.Category("Surface", "Surface [2]");
        category.Property("Albedo", property, "Albedo [b]");
        category.Header("Note", "[color=Red]Note");
        var harness = Create(builder.Build());

        void AssertLabel(string id, string text, bool isBold)
        {
            harness.Frame();
            var label = harness.Row(id).Label;
            GraphNoOpDrawTransaction transaction = new(harness.Runtime, DrawSettings.Default);
            label.DrawSelf(new ElementDrawArgs(new DrawBaseArgs(TimeSpan.Zero, transaction, 1f),
                new VisualState(PrimaryVisualState.Normal, SecondaryVisualState.None), Point.Zero), label.LayoutBounds);

            //  The drawn pieces put back together: the whole name, and nothing else (no tag).
            Assert.Equal(text, string.Concat(transaction.DrawTextCalls.Select(x => x.Text)));
            Assert.Equal(isBold, label.IsBold);
        }

        AssertLabel("Surface/Albedo", "Albedo [b]", false);

        property.TrySetValue("Red");
        harness.Inspector.RefreshValues();
        AssertLabel("Surface/Albedo", "Albedo [b]", true);

        property.ResetToDefault();
        harness.Inspector.RefreshValues();
        AssertLabel("Surface/Albedo", "Albedo [b]", false);
        AssertLabel("Surface", "Surface [2]", true);
        AssertLabel("Surface/Note", "[color=Red]Note", true);
    }

    [Fact]
    public void Themes_Without_Inspector_Settings_Keep_The_Cell_Borders()
    {
        var harness = Create(BuildTree(new Values()), MGTheme.BuiltInTheme.Dark_Blue);

        Assert.Equal(new Thickness(1), harness.Row("Transform").Root.BorderThickness);
        Assert.Equal(new Thickness(1), harness.Row("Transform/Name").ArrowSlot.BorderThickness);
        Assert.Equal(new Thickness(1), harness.Row("Transform/Name").ResetSlot.BorderThickness);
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
        Assert.False(shadow.Label.IsEnabled);
        Assert.True(shadow.Splitter.DerivedIsEnabled);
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
