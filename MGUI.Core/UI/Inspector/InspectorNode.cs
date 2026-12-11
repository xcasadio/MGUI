namespace MGUI.Core.UI.Inspector;

/// <summary>The sort of an <see cref="InspectorNode"/>.</summary>
public enum InspectorNodeKind
{
    /// <summary>A top-level collapsible group (Transform, Materials...).</summary>
    Category,
    /// <summary>A nested collapsible group (Advanced...).</summary>
    Group,
    /// <summary>A label and a value editor. May have child properties, shown indented below it.</summary>
    Property,
    /// <summary>An element supplied by the host (buttons, previews, specialized editors).</summary>
    CustomRow,
    /// <summary>A heading line without a value.</summary>
    Decorator,
}

/// <summary>One node of an <see cref="InspectorTree"/>. Built by <see cref="InspectorBuilder"/> and not changed once the tree is built;
/// the expanded state lives in an <see cref="IInspectorExpansionStore"/>, not in the node.</summary>
public sealed class InspectorNode
{
    private static readonly IReadOnlyList<InspectorNode> NoChildren = Array.Empty<InspectorNode>();

    internal List<InspectorNode> ChildList;

    internal InspectorNode(InspectorNodeKind kind, InspectorNode parent, string name, string displayName)
    {
        Kind = kind;
        Parent = parent;
        Name = name;
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        Id = parent == null ? name : string.Concat(parent.Id, "/", name);
        Depth = parent == null ? 0 : parent.Depth + 1;
    }

    public InspectorNodeKind Kind { get; }
    public InspectorNode Parent { get; }

    /// <summary>The name of this node among its siblings; unique among them.</summary>
    public string Name { get; }

    /// <summary>The stable path of the node from its root (<c>Transform/Advanced/Pivot</c>): key of the collapsed state.</summary>
    public string Id { get; }

    public string DisplayName { get; }
    public string ToolTip { get; internal set; }

    /// <summary>0 for a root node, parent depth + 1 otherwise.</summary>
    public int Depth { get; }

    /// <summary>Whether the node starts expanded when the <see cref="IInspectorExpansionStore"/> knows nothing of it.</summary>
    public bool IsExpandedByDefault { get; internal set; } = true;

    /// <summary>The value of a <see cref="InspectorNodeKind.Property"/> node; null otherwise.</summary>
    public IInspectorProperty Property { get; internal set; }

    /// <summary>The element of a <see cref="InspectorNodeKind.CustomRow"/> node; null otherwise.</summary>
    public MGElement CustomElement { get; internal set; }

    /// <summary>For a <see cref="InspectorNodeKind.CustomRow"/>: true when <see cref="CustomElement"/> spans the label and value columns,
    /// false when it sits in the value column next to <see cref="DisplayName"/>.</summary>
    public bool CustomElementSpansRow { get; internal set; }

    public IReadOnlyList<InspectorNode> Children => ChildList ?? NoChildren;
    public bool HasChildren => ChildList is { Count: > 0 };

    /// <summary>Categories, groups and properties with children can be collapsed.</summary>
    public bool IsExpandable => HasChildren && Kind is InspectorNodeKind.Category or InspectorNodeKind.Group or InspectorNodeKind.Property;

    public override string ToString() => $"{Kind} {Id}";
}
