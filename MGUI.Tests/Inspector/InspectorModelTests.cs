using System.ComponentModel;
using MGUI.Core.UI.Inspector;

namespace MGUI.Tests.Inspector;

public class InspectorModelTests
{
    private class BaseModel
    {
        [Category("Transform")]
        public float BaseValue { get; set; }
    }

    private sealed class Model : BaseModel
    {
        [Category("Transform")]
        [DisplayName("Position X")]
        [Description("Horizontal position.")]
        [DefaultValue(1f)]
        public float PositionX { get; set; } = 1f;

        [Category("Transform|Pivot")]
        public int PivotIndex { get; set; }

        public bool Visible { get; set; }

        [Browsable(false)]
        public string Hidden { get; set; }

        [ReadOnly(true)]
        public string ReadOnlyName { get; set; }

        public string GetOnly => "x";

        public string InitOnly { get; init; }

        [DefaultValue(2)]
        public double Scale { get; set; } = 2;

        public string this[int index] => index.ToString();
    }

    private sealed class RecordingWriter : IInspectorValueWriter
    {
        public readonly List<string> Writes = new();

        public bool Write<T>(object target, string propertyName, T oldValue, T newValue, Action<T> apply)
        {
            Writes.Add($"{propertyName}:{oldValue}->{newValue}");
            apply(newValue);
            return true;
        }
    }

    [Fact]
    public void Builder_Assigns_Stable_Path_Ids_And_Depths()
    {
        InspectorBuilder builder = new();
        var transform = builder.Category("Transform");
        var advanced = transform.Group("Advanced", isExpandedByDefault: false);
        advanced.Property("Pivot", new InspectorProperty<int>(() => 3));
        InspectorTree tree = builder.Build();

        Assert.True(tree.TryFind("Transform/Advanced/Pivot", out var pivot));
        Assert.Equal(2, pivot.Depth);
        Assert.Equal(InspectorNodeKind.Property, pivot.Kind);
        Assert.Same(advanced.Node, pivot.Parent);
        Assert.False(advanced.Node.IsExpandedByDefault);
        Assert.Equal(3, tree.Count);
    }

    [Fact]
    public void Builder_Rejects_Duplicate_Siblings_And_Slashes_And_Use_After_Build()
    {
        InspectorBuilder builder = new();
        var category = builder.Category("A");
        category.Property("X", new InspectorProperty<int>(() => 0));

        Assert.Throws<ArgumentException>(() => category.Property("X", new InspectorProperty<int>(() => 0)));
        Assert.Throws<ArgumentException>(() => category.Property("Y/Z", new InspectorProperty<int>(() => 0)));
        Assert.Equal(category.Node, builder.Category("A").Node);

        builder.Build();
        Assert.Throws<InvalidOperationException>(() => builder.Category("B"));
        Assert.Throws<InvalidOperationException>(() => category.WithToolTip("late"));
    }

    [Fact]
    public void CollectVisible_Follows_The_Expansion_Store_Then_The_Defaults()
    {
        InspectorBuilder builder = new();
        var category = builder.Category("Render");
        category.Property("Color", new InspectorProperty<int>(() => 0));
        var advanced = category.Group("Advanced", isExpandedByDefault: false);
        advanced.Property("Bias", new InspectorProperty<float>(() => 0f));
        InspectorTree tree = builder.Build();

        List<InspectorNode> visible = new();
        InMemoryInspectorExpansionStore store = new();

        tree.CollectVisible(visible, store);
        Assert.Equal(new[] { "Render", "Render/Color", "Render/Advanced" }, visible.Select(x => x.Id));

        store.SetIsExpanded("Render/Advanced", true);
        tree.CollectVisible(visible, store);
        Assert.Equal(new[] { "Render", "Render/Color", "Render/Advanced", "Render/Advanced/Bias" }, visible.Select(x => x.Id));

        store.SetIsExpanded("Render", false);
        tree.CollectVisible(visible, store);
        Assert.Equal(new[] { "Render" }, visible.Select(x => x.Id));
    }

    [Fact]
    public void CollectVisible_Does_Not_Allocate_Once_The_List_Has_Grown()
    {
        InspectorBuilder builder = new();
        var category = builder.Category("C");
        for (var index = 0; index < 50; index++)
        {
            category.Property("P" + index, new InspectorProperty<int>(() => 0));
        }

        InspectorTree tree = builder.Build();
        List<InspectorNode> visible = new();
        InMemoryInspectorExpansionStore store = new();
        tree.CollectVisible(visible, store);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var iteration = 0; iteration < 100; iteration++)
        {
            tree.CollectVisible(visible, store);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void Reflection_Reads_Attributes_In_Declaration_Order()
    {
        InspectorBuilder builder = new();
        InspectorReflection.AddProperties(builder, new Model(), new InspectorReflectionOptions());
        InspectorTree tree = builder.Build();

        List<InspectorNode> visible = new();
        tree.CollectVisible(visible, null);
        Assert.Equal(new[]
        {
            "Transform", "Transform/BaseValue", "Transform/PositionX", "Transform/Pivot", "Transform/Pivot/PivotIndex",
            "Misc", "Misc/Visible", "Misc/ReadOnlyName", "Misc/GetOnly", "Misc/InitOnly", "Misc/Scale",
        }, visible.Select(x => x.Id));

        Assert.True(tree.TryFind("Transform/PositionX", out var positionX));
        Assert.Equal("Position X", positionX.DisplayName);
        Assert.Equal("Horizontal position.", positionX.ToolTip);
        Assert.False(positionX.Property.IsReadOnly);

        foreach (var readOnlyId in new[] { "Misc/ReadOnlyName", "Misc/GetOnly", "Misc/InitOnly" })
        {
            Assert.True(tree.TryFind(readOnlyId, out var node));
            Assert.True(node.Property.IsReadOnly, readOnlyId);
        }
    }

    [Fact]
    public void Reflected_Property_Reads_Writes_And_Resets_To_The_Default_Value()
    {
        Model model = new();
        RecordingWriter writer = new();
        InspectorBuilder builder = new();
        InspectorReflection.AddProperties(builder, model, new InspectorReflectionOptions { Writer = writer });
        InspectorTree tree = builder.Build();

        Assert.True(tree.TryFind("Misc/Scale", out var scaleNode));
        var scale = Assert.IsAssignableFrom<IInspectorProperty<double>>(scaleNode.Property);
        Assert.False(scale.CanResetToDefault);

        Assert.True(scale.TrySetValue(5));
        Assert.Equal(5, model.Scale);
        Assert.True(scale.CanResetToDefault);

        Assert.True(scale.TrySetValue(5));
        Assert.Single(writer.Writes);

        scale.ResetToDefault();
        Assert.Equal(2, model.Scale);
        Assert.Equal(new[] { "Scale:2->5", "Scale:5->2" }, writer.Writes);

        Assert.True(tree.TryFind("Misc/ReadOnlyName", out var readOnlyNode));
        Assert.False(((IInspectorProperty<string>)readOnlyNode.Property).TrySetValue("changed"));
        Assert.Null(model.ReadOnlyName);
    }

    [Fact]
    public void Reflection_Puts_Advanced_Properties_In_A_Collapsed_Group_With_Their_Metadata()
    {
        InspectorReflectionOptions options = new()
        {
            IsAdvanced = property => property.Name == nameof(Model.Scale),
            MetadataResolver = property => property.Name == nameof(Model.Scale)
                ? new InspectorPropertyMetadata { Minimum = 0, Maximum = 10, Step = 0.5 }
                : null,
        };

        InspectorBuilder builder = new();
        InspectorReflection.AddProperties(builder, new Model(), options);
        InspectorTree tree = builder.Build();

        Assert.True(tree.TryFind("Misc/Advanced", out var advanced));
        Assert.False(advanced.IsExpandedByDefault);
        Assert.True(tree.TryFind("Misc/Advanced/Scale", out var scale));
        Assert.True(scale.Property.Metadata.HasRange);
        Assert.Equal(0.5, scale.Property.Metadata.Step);
    }

    [Fact]
    public void Metadata_Validation_Rejects_An_Inverted_Range_And_A_Non_Positive_Step()
    {
        Assert.Throws<ArgumentException>(() => new InspectorPropertyMetadata { Minimum = 2, Maximum = 1 }.Validate());
        Assert.Throws<ArgumentException>(() => new InspectorPropertyMetadata { Step = 0 }.Validate());
    }

    [Fact]
    public void Delegate_Property_Reports_Enabled_State_And_Reset()
    {
        var value = 4;
        var enabled = false;
        var property = new InspectorProperty<int>(() => value, v => { value = v; return true; })
            .WithDefaultValue(1)
            .WithIsEnabled(() => enabled);

        Assert.False(property.IsEnabled);
        enabled = true;
        Assert.True(property.IsEnabled);
        Assert.True(property.CanResetToDefault);
        property.ResetToDefault();
        Assert.Equal(1, value);
        Assert.False(property.CanResetToDefault);
    }

    [Fact]
    public void Editor_Key_Resolver_Sets_The_Editor_Key_Of_Reflected_Properties()
    {
        InspectorReflectionOptions options = new()
        {
            EditorKeyResolver = property => property.Name == nameof(Model.Scale) ? "slider" : null,
        };

        InspectorBuilder builder = new();
        InspectorReflection.AddProperties(builder, new Model(), options);
        InspectorTree tree = builder.Build();

        Assert.True(tree.TryFind("Misc/Scale", out var scale));
        Assert.Equal("slider", scale.Property.EditorKey);
        Assert.True(tree.TryFind("Misc/Visible", out var visible));
        Assert.Null(visible.Property.EditorKey);
    }

    [Fact]
    public void Adding_Properties_Under_A_Node_Puts_The_Default_Category_Directly_And_The_Others_In_Groups()
    {
        InspectorBuilder builder = new();
        var component = builder.Category("Light");
        InspectorReflection.AddProperties(component, new Model(), new InspectorReflectionOptions());
        InspectorTree tree = builder.Build();

        Assert.Single(tree.Roots);
        Assert.True(tree.TryFind("Light/Visible", out var visible));
        Assert.Equal(InspectorNodeKind.Property, visible.Kind);
        Assert.True(tree.TryFind("Light/Transform/PositionX", out _));
        Assert.True(tree.TryFind("Light/Transform/BaseValue", out _));
        Assert.True(tree.TryFind("Light/Transform/Pivot/PivotIndex", out _));
        Assert.True(tree.TryFind("Light/Transform", out var transform));
        Assert.Equal(InspectorNodeKind.Group, transform.Kind);
    }

    [Fact]
    public void Adding_Properties_Under_A_Detached_Node_Builder_Throws()
        => Assert.Throws<ArgumentException>(() => InspectorReflection.AddProperties(default(InspectorNodeBuilder), new Model()));
}
