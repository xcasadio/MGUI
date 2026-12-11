namespace MGUI.Core.UI.Inspector;

/// <summary>The nodes shown by an inspector for one selection, built by <see cref="InspectorBuilder"/>.</summary>
public sealed class InspectorTree
{
    public static readonly InspectorTree Empty = new InspectorBuilder().Build();

    private readonly IReadOnlyDictionary<string, InspectorNode> _NodesById;

    internal InspectorTree(List<InspectorNode> roots, IReadOnlyDictionary<string, InspectorNode> nodesById)
    {
        Roots = roots;
        _NodesById = nodesById;
    }

    public IReadOnlyList<InspectorNode> Roots { get; }

    /// <summary>Number of nodes in the tree, at every depth.</summary>
    public int Count => _NodesById.Count;

    public bool TryFind(string id, out InspectorNode node)
    {
        if (id == null)
        {
            node = null;
            return false;
        }

        return _NodesById.TryGetValue(id, out node);
    }

    /// <summary>Whether <paramref name="node"/> is expanded: the state kept by <paramref name="store"/>, otherwise its default.</summary>
    public static bool IsExpanded(InspectorNode node, IInspectorExpansionStore store)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (store != null && store.TryGetIsExpanded(node.Id, out var isExpanded))
        {
            return isExpanded;
        }

        return node.IsExpandedByDefault;
    }

    /// <summary>Clears <paramref name="output"/>, then adds, in display order, every node whose ancestors are all expanded.
    /// Allocates nothing once <paramref name="output"/> has grown to the tree size.</summary>
    public void CollectVisible(List<InspectorNode> output, IInspectorExpansionStore store)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.Clear();
        for (var index = 0; index < Roots.Count; index++)
        {
            CollectVisible(Roots[index], output, store);
        }
    }

    private static void CollectVisible(InspectorNode node, List<InspectorNode> output, IInspectorExpansionStore store)
    {
        output.Add(node);
        if (!node.HasChildren || !IsExpanded(node, store))
        {
            return;
        }

        var children = node.ChildList;
        for (var index = 0; index < children.Count; index++)
        {
            CollectVisible(children[index], output, store);
        }
    }
}
