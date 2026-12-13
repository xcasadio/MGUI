namespace MGUI.Core.UI.Inspector;

/// <summary>One value shown by an <see cref="InspectorNodeKind.Property"/> node. Implemented by the host, which owns
/// reading, writing, undo and default values (ADR-0042). The typed view of the value is <see cref="IInspectorProperty{T}"/>;
/// value editors read it through that interface so that refreshing a value type does not box it.</summary>
public interface IInspectorProperty
{
    /// <summary>The type of the value, used to choose a value editor when <see cref="EditorKey"/> is null.</summary>
    Type ValueType { get; }

    /// <summary>Optional key of the value editor factory to use instead of the one registered for <see cref="ValueType"/>.</summary>
    string EditorKey { get; }

    /// <summary>True when the value can never be written; the editor shows it without letting the user change it.</summary>
    bool IsReadOnly { get; }

    /// <summary>False when the value cannot be edited in the current state of the object (a greyed out row). Read at each refresh.</summary>
    bool IsEnabled { get; }

    /// <summary>True when the property is bound to several objects whose values differ.</summary>
    bool HasMixedValues { get; }

    /// <summary>True when the value differs from a known default value; the row then shows its reset button. Read at each refresh.</summary>
    bool CanResetToDefault { get; }

    /// <summary>Writes the default value. Does nothing when <see cref="CanResetToDefault"/> is false.</summary>
    void ResetToDefault();

    /// <summary>True when the object sets this value itself instead of taking it from a parent or a definition (a material
    /// that overrides the value of its parent, a prefab override); the row then shows its label in bold. Read at each refresh.
    /// False unless the host implements it.</summary>
    bool IsOverridden => false;

    /// <summary>The error the row shows in a line under the property, or null or empty when the value has none (ADR-0045). Read again with the
    /// values at each refresh, so an error appears and disappears with the value it describes. Plain text, shown as is.
    /// Null unless the host implements it.</summary>
    string ErrorMessage => null;

    /// <summary>Display hints (range, step, multiline text). Never null.</summary>
    InspectorPropertyMetadata Metadata { get; }

    /// <summary>The value, boxed. For display fallbacks and tests only: value editors use <see cref="IInspectorProperty{T}.GetValue"/>.</summary>
    object GetBoxedValue();
}

/// <summary>Typed access to the value of an <see cref="IInspectorProperty"/>.</summary>
public interface IInspectorProperty<T> : IInspectorProperty
{
    T GetValue();

    /// <summary>Writes <paramref name="value"/>. Returns false, without throwing, when the host refuses the value.
    /// The host records one undo entry per accepted value that differs from the current one.</summary>
    bool TrySetValue(T value);
}

/// <summary>A property shown for several objects at once. Lets an editor that changes part of a value (one axis of a vector) apply the change to
/// the value of each object, instead of writing the value of the first object to all of them.</summary>
public interface IInspectorMultiTargetProperty<T> : IInspectorProperty<T>
{
    /// <summary>Replaces the value of each object by <paramref name="update"/> of that value, as one undoable change, and returns whether
    /// it was applied.</summary>
    bool TryUpdateEachValue(Func<T, T> update);
}
