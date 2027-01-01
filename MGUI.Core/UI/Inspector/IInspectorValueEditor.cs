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

    /// <summary>Why the text the user last typed was not applied (an unreadable number), or null. The row shows it under the
    /// property, after the property's own error (ADR-0046). Cleared by the next applied value and when the editor is unbound.</summary>
    string InputErrorMessage => null;
}

/// <summary>Lets the row that shows an editor know at once that its <see cref="IInspectorValueEditor.InputErrorMessage"/> changed:
/// the host does not refresh the inspector after a text that was not applied.</summary>
internal interface IInspectorInputErrorSource
{
    Action InputErrorChanged { set; }
}

/// <summary>An editor whose row puts the name above the value when the value column is narrower than <see cref="MinimumValueWidth"/>
/// (ADR-0074).</summary>
internal interface IInspectorStackableValueEditor
{
    /// <summary>The narrowest value column that shows every field of the editor, in pixels. Read when a width changes, never per frame.</summary>
    int MinimumValueWidth { get; }
}

/// <summary>An editor that may have a popup open in the window when the inspector drops it.</summary>
internal interface IInspectorPopupOwner
{
    void ClosePopup();
}
