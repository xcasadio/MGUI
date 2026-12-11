namespace MGUI.Core.UI.Inspector;

/// <summary>Builds an <see cref="InspectorTree"/>, in the manner of the Unreal detail layout builder: categories, then groups,
/// properties, custom rows and headings inside them. Node names must be unique among siblings; a duplicate is a developer error
/// and throws.</summary>
public sealed class InspectorBuilder
{
    private readonly List<InspectorNode> _Roots = new();
    private readonly Dictionary<string, InspectorNode> _NodesById = new(StringComparer.Ordinal);
    private bool _IsBuilt;

    /// <summary>Returns the builder of the category <paramref name="name"/>, created on first use. Categories keep their first-use order.</summary>
    public InspectorNodeBuilder Category(string name, string displayName = null)
    {
        ThrowIfBuilt();
        ValidateName(name);
        if (_NodesById.TryGetValue(name, out var existing))
        {
            return new InspectorNodeBuilder(this, existing);
        }

        InspectorNode node = new(InspectorNodeKind.Category, null, name, displayName);
        _Roots.Add(node);
        _NodesById.Add(node.Id, node);
        return new InspectorNodeBuilder(this, node);
    }

    /// <summary>Freezes the nodes into a tree. The builder cannot be used afterwards.</summary>
    public InspectorTree Build()
    {
        ThrowIfBuilt();
        _IsBuilt = true;
        return new InspectorTree(_Roots, _NodesById);
    }

    internal InspectorNode AddChild(InspectorNode parent, InspectorNodeKind kind, string name, string displayName)
    {
        ThrowIfBuilt();
        ValidateName(name);
        InspectorNode node = new(kind, parent, name, displayName);
        if (_NodesById.ContainsKey(node.Id))
        {
            throw new ArgumentException($"An inspector node named '{name}' already exists under '{parent.Id}'.", nameof(name));
        }

        (parent.ChildList ??= new List<InspectorNode>()).Add(node);
        _NodesById.Add(node.Id, node);
        return node;
    }

    internal bool TryGetNode(string id, out InspectorNode node) => _NodesById.TryGetValue(id, out node);

    internal void ThrowIfBuilt()
    {
        if (_IsBuilt)
        {
            throw new InvalidOperationException("The inspector tree is already built.");
        }
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("An inspector node name cannot be empty.", nameof(name));
        }

        if (name.Contains('/'))
        {
            throw new ArgumentException($"An inspector node name cannot contain '/': '{name}'.", nameof(name));
        }
    }
}

/// <summary>Adds children to one node of an <see cref="InspectorBuilder"/>. Each method returns the builder of the new child;
/// keep this builder to add siblings.</summary>
public readonly struct InspectorNodeBuilder
{
    private readonly InspectorBuilder _Builder;

    internal InspectorNodeBuilder(InspectorBuilder builder, InspectorNode node)
    {
        _Builder = builder;
        Node = node;
    }

    public InspectorNode Node { get; }

    /// <summary>Returns the builder of the nested group <paramref name="name"/>, created on first use.</summary>
    public InspectorNodeBuilder Group(string name, string displayName = null, bool isExpandedByDefault = true)
    {
        ThrowIfLeaf("a group");
        if (Node.Kind == InspectorNodeKind.Property)
        {
            throw new InvalidOperationException($"A group cannot be added under the property '{Node.Id}'.");
        }

        if (_Builder.TryGetNode(string.Concat(Node.Id, "/", name), out var existing) && existing.Kind == InspectorNodeKind.Group)
        {
            return new InspectorNodeBuilder(_Builder, existing);
        }

        InspectorNode node = _Builder.AddChild(Node, InspectorNodeKind.Group, name, displayName);
        node.IsExpandedByDefault = isExpandedByDefault;
        return new InspectorNodeBuilder(_Builder, node);
    }

    /// <summary>Adds a property. Its own children, if any, are shown indented below it.</summary>
    public InspectorNodeBuilder Property(string name, IInspectorProperty property, string displayName = null, string toolTip = null)
    {
        ThrowIfLeaf("a property");
        ArgumentNullException.ThrowIfNull(property);
        InspectorNode node = _Builder.AddChild(Node, InspectorNodeKind.Property, name, displayName);
        node.Property = property;
        node.ToolTip = toolTip;
        return new InspectorNodeBuilder(_Builder, node);
    }

    /// <summary>Adds an element of the host. <paramref name="spansRow"/>: across both columns, or in the value column next to the label.</summary>
    public InspectorNodeBuilder CustomRow(string name, MGElement element, string displayName = null, bool spansRow = true, string toolTip = null)
    {
        ThrowIfLeaf("a custom row");
        ArgumentNullException.ThrowIfNull(element);
        InspectorNode node = _Builder.AddChild(Node, InspectorNodeKind.CustomRow, name, displayName);
        node.CustomElement = element;
        node.CustomElementSpansRow = spansRow;
        node.ToolTip = toolTip;
        return new InspectorNodeBuilder(_Builder, node);
    }

    /// <summary>Adds a heading line.</summary>
    public InspectorNodeBuilder Header(string name, string displayName = null)
    {
        ThrowIfLeaf("a header");
        InspectorNode node = _Builder.AddChild(Node, InspectorNodeKind.Decorator, name, displayName);
        return new InspectorNodeBuilder(_Builder, node);
    }

    /// <summary>Sets the tooltip of this node.</summary>
    public InspectorNodeBuilder WithToolTip(string toolTip)
    {
        _Builder?.ThrowIfBuilt();
        Node.ToolTip = toolTip;
        return this;
    }

    /// <summary>Sets whether this node starts expanded when the expansion store does not know it.</summary>
    public InspectorNodeBuilder ExpandedByDefault(bool isExpanded)
    {
        _Builder?.ThrowIfBuilt();
        Node.IsExpandedByDefault = isExpanded;
        return this;
    }

    private void ThrowIfLeaf(string what)
    {
        if (_Builder == null)
        {
            throw new InvalidOperationException("This inspector node builder is not attached to a builder.");
        }

        if (Node.Kind is InspectorNodeKind.CustomRow or InspectorNodeKind.Decorator)
        {
            throw new InvalidOperationException($"Cannot add {what} under the {Node.Kind} '{Node.Id}'.");
        }
    }
}
