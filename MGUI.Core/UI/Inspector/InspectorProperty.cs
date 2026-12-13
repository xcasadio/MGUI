namespace MGUI.Core.UI.Inspector;

/// <summary>An <see cref="IInspectorProperty{T}"/> made of delegates, for hosts that build their properties by hand.
/// The delegates are created once, when the inspector tree is built, and are called on refresh without allocating
/// (provided they do not allocate themselves).</summary>
public sealed class InspectorProperty<T> : IInspectorProperty<T>
{
    private static readonly EqualityComparer<T> Comparer = EqualityComparer<T>.Default;

    private readonly Func<T> _Getter;
    private readonly Func<T, bool> _Setter;
    private readonly Func<bool> _IsEnabled;
    private readonly Func<bool> _HasMixedValues;
    private readonly Func<string> _ErrorMessage;
    private readonly bool _HasDefaultValue;
    private readonly T _DefaultValue;

    /// <param name="getter">Reads the value. Required.</param>
    /// <param name="setter">Writes the value and returns whether it was accepted; null makes the property read-only.</param>
    public InspectorProperty(Func<T> getter, Func<T, bool> setter = null)
    {
        _Getter = getter ?? throw new ArgumentNullException(nameof(getter));
        _Setter = setter;
    }

    private InspectorProperty(InspectorProperty<T> source, Func<bool> isEnabled, bool hasDefaultValue, T defaultValue,
        string editorKey, InspectorPropertyMetadata metadata, Func<bool> hasMixedValues, Func<string> errorMessage)
    {
        _ErrorMessage = errorMessage;
        _Getter = source._Getter;
        _Setter = source._Setter;
        _IsEnabled = isEnabled;
        _HasMixedValues = hasMixedValues;
        _HasDefaultValue = hasDefaultValue;
        _DefaultValue = defaultValue;
        EditorKey = editorKey;
        Metadata = metadata ?? InspectorPropertyMetadata.None;
    }

    /// <summary>Returns a copy whose row is greyed out while <paramref name="isEnabled"/> returns false.</summary>
    public InspectorProperty<T> WithIsEnabled(Func<bool> isEnabled)
        => new(this, isEnabled, _HasDefaultValue, _DefaultValue, EditorKey, Metadata, _HasMixedValues, _ErrorMessage);

    /// <summary>Returns a copy that can be reset to <paramref name="defaultValue"/>.</summary>
    public InspectorProperty<T> WithDefaultValue(T defaultValue)
        => new(this, _IsEnabled, true, defaultValue, EditorKey, Metadata, _HasMixedValues, _ErrorMessage);

    /// <summary>Returns a copy that uses the value editor registered under <paramref name="editorKey"/>.</summary>
    public InspectorProperty<T> WithEditorKey(string editorKey)
        => new(this, _IsEnabled, _HasDefaultValue, _DefaultValue, editorKey, Metadata, _HasMixedValues, _ErrorMessage);

    /// <summary>Returns a copy with display hints.</summary>
    public InspectorProperty<T> WithMetadata(InspectorPropertyMetadata metadata)
        => new(this, _IsEnabled, _HasDefaultValue, _DefaultValue, EditorKey, metadata?.Validate(), _HasMixedValues, _ErrorMessage);

    /// <summary>Returns a copy that shows a mixed value while <paramref name="hasMixedValues"/> returns true (several objects selected whose
    /// values differ); the getter then returns the value of the first object.</summary>
    public InspectorProperty<T> WithMixedValues(Func<bool> hasMixedValues)
        => new(this, _IsEnabled, _HasDefaultValue, _DefaultValue, EditorKey, Metadata, hasMixedValues, _ErrorMessage);

    /// <summary>Returns a copy whose row shows the text <paramref name="errorMessage"/> returns under the property, nothing while it returns null
    /// or an empty string. Called at each refresh: return the same string while the error does not change, to keep the refresh free of allocation.</summary>
    public InspectorProperty<T> WithErrorMessage(Func<string> errorMessage)
        => new(this, _IsEnabled, _HasDefaultValue, _DefaultValue, EditorKey, Metadata, _HasMixedValues, errorMessage);

    public Type ValueType => typeof(T);
    public string EditorKey { get; }
    public bool IsReadOnly => _Setter == null;
    public bool IsEnabled => _IsEnabled == null || _IsEnabled();
    public string ErrorMessage => _ErrorMessage?.Invoke();
    public bool HasMixedValues => _HasMixedValues != null && _HasMixedValues();
    public bool CanResetToDefault => _HasDefaultValue && !IsReadOnly && !Comparer.Equals(_Getter(), _DefaultValue);
    public InspectorPropertyMetadata Metadata { get; } = InspectorPropertyMetadata.None;

    public T GetValue() => _Getter();

    public bool TrySetValue(T value)
        => _Setter != null && _Setter(value);

    public void ResetToDefault()
    {
        if (CanResetToDefault)
        {
            _Setter(_DefaultValue);
        }
    }

    public object GetBoxedValue() => _Getter();
}
