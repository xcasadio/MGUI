namespace MGUI.Core.UI.Inspector;

/// <summary>The value column of a property row of an <see cref="MGInspector"/>. One editor instance is bound to one property at a time
/// and can be re-bound to another property of the same value type when the selection changes (ADR-0042).</summary>
public interface IInspectorValueEditor
{
    /// <summary>The element shown in the value column. Created once, with the editor.</summary>
    MGElement Element { get; }

    /// <summary>True while the user is typing a value: refreshes leave the editor alone until the edit ends.</summary>
    bool IsEditing { get; }

    /// <summary>The property shown, or null when unbound.</summary>
    IInspectorProperty Property { get; }

    /// <summary>Shows <paramref name="property"/>. Throws when the editor cannot show its value type.</summary>
    void Bind(IInspectorProperty property);

    /// <summary>Writes what the user is typing, if anything, as Enter would. The inspector calls it before it changes its tree, so that
    /// text typed for the previous selection is not lost. May call the host (the property setter).</summary>
    void CommitPendingEdit();

    /// <summary>Releases the property; the editor can then be bound to another one. Never calls the host: pending text is dropped
    /// (see <see cref="CommitPendingEdit"/>).</summary>
    void Unbind();

    /// <summary>Reads the value and updates the display when it changed, or always when <paramref name="force"/> is true.
    /// Must not allocate when the value did not change.</summary>
    void Refresh(bool force);
}
