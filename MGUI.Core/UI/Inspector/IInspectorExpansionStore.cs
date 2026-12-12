namespace MGUI.Core.UI.Inspector;

/// <summary>Where the expanded or collapsed state of inspector nodes is kept, keyed by <see cref="InspectorNode.Id"/>.
/// The host supplies its own store to persist it between sessions (ADR-0042); <see cref="InMemoryInspectorExpansionStore"/> is the default.</summary>
public interface IInspectorExpansionStore
{
    bool TryGetIsExpanded(string nodeId, out bool isExpanded);
    void SetIsExpanded(string nodeId, bool isExpanded);
}

/// <summary>Keeps the expanded state in memory for the lifetime of the store.</summary>
public sealed class InMemoryInspectorExpansionStore : IInspectorExpansionStore
{
    private readonly Dictionary<string, bool> _States = new(StringComparer.Ordinal);

    public int Count => _States.Count;

    public bool TryGetIsExpanded(string nodeId, out bool isExpanded)
    {
        if (nodeId == null)
        {
            isExpanded = false;
            return false;
        }

        return _States.TryGetValue(nodeId, out isExpanded);
    }

    public void SetIsExpanded(string nodeId, bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(nodeId);
        _States[nodeId] = isExpanded;
    }

    /// <summary>Copies the known states, for a host that saves them.</summary>
    public void CopyTo(IDictionary<string, bool> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        foreach (var pair in _States)
        {
            destination[pair.Key] = pair.Value;
        }
    }
}
