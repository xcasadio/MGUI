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

    /// <summary>Fills <paramref name="output"/> with the nodes whose display name contains <paramref name="filter"/> (case ignored), their
    /// ancestors and, for a matching category or group, its whole content. The expansion state is ignored and left unchanged.
    /// Allocates nothing beyond the growth of <paramref name="output"/>.</summary>
    public void CollectMatching(List<InspectorNode> output, string filter)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.Clear();
        if (string.IsNullOrEmpty(filter))
        {
            return;
        }

        for (var index = 0; index < Roots.Count; index++)
        {
            CollectMatching(Roots[index], output, filter, false);
        }
    }

    /// <summary>True when the display name of <paramref name="node"/> contains <paramref name="filter"/>, case ignored.</summary>
    public static bool Matches(InspectorNode node, string filter)
        => !string.IsNullOrEmpty(filter) && node.DisplayName != null && node.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase);

    private static void CollectMatching(InspectorNode node, List<InspectorNode> output, string filter, bool ancestorMatches)
    {
        var matches = ancestorMatches || Matches(node, filter);
        if (!matches && !AnyDescendantMatches(node, filter))
        {
            return;
        }

        output.Add(node);
        var children = node.ChildList;
        if (children == null)
        {
            return;
        }

        for (var index = 0; index < children.Count; index++)
        {
            CollectMatching(children[index], output, filter, matches);
        }
    }

    private static bool AnyDescendantMatches(InspectorNode node, string filter)
    {
        var children = node.ChildList;
        if (children == null)
        {
            return false;
        }

        for (var index = 0; index < children.Count; index++)
        {
            if (Matches(children[index], filter) || AnyDescendantMatches(children[index], filter))
            {
                return true;
            }
        }

        return false;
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
