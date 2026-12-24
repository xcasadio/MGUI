using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace MGUI.Core.UI.Inspector;

/// <summary>Writes a value chosen in the inspector. The host implements it to record an undo entry around the apply callback of
/// <see cref="Write{T}"/>; without a writer the value is applied directly.</summary>
public interface IInspectorValueWriter
{
    /// <summary>Applies <paramref name="newValue"/> by calling <paramref name="apply"/>, and returns whether it was applied.
    /// <paramref name="apply"/> is created once per property, not per call.</summary>
    bool Write<T>(object target, string propertyName, T oldValue, T newValue, Action<T> apply);
}

/// <summary>How <see cref="InspectorReflection"/> reads a type. Keep one instance per use: it caches what it reads per type.</summary>
public sealed class InspectorReflectionOptions
{
    public static readonly InspectorReflectionOptions Default = new();

    // Weak keys: reading a type of a plugin does not keep the plugin loaded.
    private readonly ConditionalWeakTable<Type, InspectorReflection.ReflectedMember[]> _Cache = new();

    /// <summary>Category of a property without <see cref="CategoryAttribute"/>.</summary>
    public string DefaultCategory { get; init; } = "Misc";

    /// <summary>Name of the collapsed group that holds the properties for which <see cref="IsAdvanced"/> returns true.</summary>
    public string AdvancedGroupName { get; init; } = "Advanced";

    /// <summary>Optional: whether a public property is shown. <see cref="BrowsableAttribute"/>(false) properties are never shown.</summary>
    public Func<PropertyInfo, bool> Include { get; init; }

    /// <summary>Optional: whether a property goes into the advanced group.</summary>
    public Func<PropertyInfo, bool> IsAdvanced { get; init; }

    /// <summary>Optional: display hints of a property (range, step...).</summary>
    public Func<PropertyInfo, InspectorPropertyMetadata> MetadataResolver { get; init; }

    /// <summary>Optional: the <see cref="IInspectorProperty.EditorKey"/> of a property (an asset picker for an id, a color for a vector...), or null
    /// for the editor registered for its value type.</summary>
    public Func<PropertyInfo, string> EditorKeyResolver { get; init; }

    /// <summary>Optional: writes the values. Default: the property setter is called directly.</summary>
    public IInspectorValueWriter Writer { get; init; }

    internal InspectorReflection.ReflectedMember[] GetMembers(Type type)
    {
        if (!_Cache.TryGetValue(type, out var members))
        {
            members = InspectorReflection.ReadMembers(type, this);
            _Cache.Add(type, members);
        }

        return members;
    }
}

/// <summary>Fills an <see cref="InspectorBuilder"/> with the public properties of an object, read from their
/// <see cref="System.ComponentModel"/> attributes: <see cref="CategoryAttribute"/> (a <c>|</c> nests a group, as in Unreal),
/// <see cref="DisplayNameAttribute"/>, <see cref="DescriptionAttribute"/> (tooltip), <see cref="BrowsableAttribute"/>,
/// <see cref="ReadOnlyAttribute"/> and <see cref="DefaultValueAttribute"/> (reset to default). Reflection runs once per type and
/// options instance; reading a value afterwards goes through typed delegates and does not box.</summary>
public static class InspectorReflection
{
    private static readonly MethodInfo CreateFactoryMethod =
        typeof(InspectorReflection).GetMethod(nameof(CreateFactory), BindingFlags.NonPublic | BindingFlags.Static);

    /// <summary>Adds the properties of <paramref name="target"/> to <paramref name="builder"/>, in declaration order (base types first).</summary>
    public static void AddProperties(InspectorBuilder builder, object target, InspectorReflectionOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(target);
        if (target.GetType().IsValueType)
        {
            throw new ArgumentException("The inspector edits objects, not boxed values.", nameof(target));
        }

        options ??= InspectorReflectionOptions.Default;
        var members = options.GetMembers(target.GetType());
        for (var index = 0; index < members.Length; index++)
        {
            var member = members[index];
            // A node name cannot contain '/', the separator of node ids: the name escapes it, the display name keeps it.
            AddMember(builder.Category(ToNodeName(member.Category), member.Category), member, target, options);
        }
    }

    /// <summary>Adds the properties of <paramref name="target"/> under <paramref name="parent"/> (a category or a group of the host, such as one
    /// group per component): the properties of <see cref="InspectorReflectionOptions.DefaultCategory"/> directly, the others in one group per
    /// category.</summary>
    public static void AddProperties(InspectorNodeBuilder parent, object target, InspectorReflectionOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (parent.Node == null)
        {
            throw new ArgumentException("The inspector node builder is not attached to a builder.", nameof(parent));
        }

        if (target.GetType().IsValueType)
        {
            throw new ArgumentException("The inspector edits objects, not boxed values.", nameof(target));
        }

        options ??= InspectorReflectionOptions.Default;
        var members = options.GetMembers(target.GetType());
        for (var index = 0; index < members.Length; index++)
        {
            var member = members[index];
            var categoryParent = string.Equals(member.Category, options.DefaultCategory, StringComparison.Ordinal)
                ? parent
                : parent.Group(ToNodeName(member.Category), member.Category);
            AddMember(categoryParent, member, target, options);
        }
    }

    private static void AddMember(InspectorNodeBuilder parent, ReflectedMember member, object target, InspectorReflectionOptions options)
    {
        if (member.Group != null)
        {
            parent = parent.Group(ToNodeName(member.Group), member.Group);
        }

        if (member.IsAdvanced)
        {
            parent = parent.Group(options.AdvancedGroupName, isExpandedByDefault: false);
        }

        parent.Property(member.Name, member.Factory(target, options.Writer), member.DisplayName, member.ToolTip);
    }

    // U+2215 DIVISION SLASH: looks like '/' and keeps 'A/B' apart from 'A_B'.
    private static string ToNodeName(string text) => text.Replace('/', '\u2215');

    internal sealed class ReflectedMember
    {
        public string Name;
        public string DisplayName;
        public string ToolTip;
        public string Category;
        public string Group;
        public bool IsAdvanced;
        public Func<object, IInspectorValueWriter, IInspectorProperty> Factory;
    }

    internal static ReflectedMember[] ReadMembers(Type type, InspectorReflectionOptions options)
    {
        List<Type> hierarchy = new();
        for (var current = type; current != null && current != typeof(object); current = current.BaseType)
        {
            hierarchy.Insert(0, current);
        }

        List<PropertyInfo> ordered = new();
        Dictionary<string, int> indexByName = new(StringComparer.Ordinal);
        foreach (var declaringType in hierarchy)
        {
            var declared = declaringType.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
            Array.Sort(declared, static (left, right) => left.MetadataToken.CompareTo(right.MetadataToken));
            foreach (var property in declared)
            {
                if (indexByName.TryGetValue(property.Name, out var existingIndex))
                {
                    ordered[existingIndex] = property; // an override or a 'new' property replaces the base one in place
                }
                else
                {
                    indexByName.Add(property.Name, ordered.Count);
                    ordered.Add(property);
                }
            }
        }

        List<ReflectedMember> members = new();
        foreach (var property in ordered)
        {
            if (property.GetIndexParameters().Length > 0 || property.GetMethod is not { IsPublic: true })
            {
                continue;
            }

            if (property.GetCustomAttribute<BrowsableAttribute>()?.Browsable == false || options.Include?.Invoke(property) == false)
            {
                continue;
            }

            var categoryText = property.GetCustomAttribute<CategoryAttribute>()?.Category;
            string category = options.DefaultCategory;
            string group = null;
            if (!string.IsNullOrWhiteSpace(categoryText))
            {
                var separator = categoryText.IndexOf('|');
                category = separator < 0 ? categoryText.Trim() : categoryText[..separator].Trim();
                group = separator < 0 ? null : categoryText[(separator + 1)..].Replace('|', ' ').Trim();
                if (string.IsNullOrEmpty(group))
                {
                    group = null;
                }
            }

            var isReadOnly = property.SetMethod is not { IsPublic: true }
                             || IsInitOnly(property.SetMethod)
                             || property.GetCustomAttribute<ReadOnlyAttribute>()?.IsReadOnly == true;
            var defaultAttribute = property.GetCustomAttribute<DefaultValueAttribute>();
            var metadata = options.MetadataResolver?.Invoke(property)?.Validate() ?? InspectorPropertyMetadata.None;
            var editorKey = options.EditorKeyResolver?.Invoke(property);

            var factory = (Func<object, IInspectorValueWriter, IInspectorProperty>)CreateFactoryMethod
                .MakeGenericMethod(type, property.PropertyType)
                .Invoke(null, new object[] { property, isReadOnly, defaultAttribute != null, defaultAttribute?.Value, metadata, editorKey });

            var displayName = property.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName;
            members.Add(new ReflectedMember
            {
                Name = property.Name,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? property.Name : displayName,
                ToolTip = property.GetCustomAttribute<DescriptionAttribute>()?.Description,
                Category = category,
                Group = group,
                IsAdvanced = options.IsAdvanced?.Invoke(property) == true,
                Factory = factory,
            });
        }

        return members.ToArray();
    }

    private static bool IsInitOnly(MethodInfo setter)
    {
        var modifiers = setter.ReturnParameter.GetRequiredCustomModifiers();
        return Array.IndexOf(modifiers, typeof(IsExternalInit)) >= 0;
    }

    private static Func<object, IInspectorValueWriter, IInspectorProperty> CreateFactory<TTarget, T>(
        PropertyInfo property, bool isReadOnly, bool hasDefault, object defaultValue, InspectorPropertyMetadata metadata, string editorKey)
        where TTarget : class
    {
        var getter = (Func<TTarget, T>)Delegate.CreateDelegate(typeof(Func<TTarget, T>), property.GetMethod);
        var setter = isReadOnly ? null : (Action<TTarget, T>)Delegate.CreateDelegate(typeof(Action<TTarget, T>), property.SetMethod);
        var hasTypedDefault = TryConvertDefault(defaultValue, out T typedDefault) && hasDefault;
        var name = property.Name;
        return (target, writer) => new ReflectedInspectorProperty<TTarget, T>(
            (TTarget)target, name, getter, setter, hasTypedDefault, typedDefault, metadata, writer, editorKey);
    }

    private static bool TryConvertDefault<T>(object value, out T result)
    {
        if (value is T typed)
        {
            result = typed;
            return true;
        }

        if (value == null)
        {
            result = default;
            return !typeof(T).IsValueType || Nullable.GetUnderlyingType(typeof(T)) != null;
        }

        try
        {
            if (typeof(T).IsEnum)
            {
                result = (T)Enum.ToObject(typeof(T), value);
                return true;
            }

            if (value is IConvertible && typeof(IConvertible).IsAssignableFrom(typeof(T)))
            {
                result = (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
                return true;
            }
        }
        catch (Exception exception) when (exception is InvalidCastException or FormatException or OverflowException or ArgumentException)
        {
            throw new ArgumentException($"The default value '{value}' cannot be converted to {typeof(T).Name}.", exception);
        }

        result = default;
        return false;
    }
}

internal sealed class ReflectedInspectorProperty<TTarget, T> : IInspectorProperty<T>
    where TTarget : class
{
    private static readonly EqualityComparer<T> Comparer = EqualityComparer<T>.Default;

    private readonly TTarget _Target;
    private readonly string _Name;
    private readonly Func<TTarget, T> _Getter;
    private readonly Action<TTarget, T> _Setter;
    private readonly Action<T> _Apply;
    private readonly bool _HasDefault;
    private readonly T _Default;
    private readonly IInspectorValueWriter _Writer;

    public ReflectedInspectorProperty(TTarget target, string name, Func<TTarget, T> getter, Action<TTarget, T> setter,
        bool hasDefault, T defaultValue, InspectorPropertyMetadata metadata, IInspectorValueWriter writer, string editorKey)
    {
        EditorKey = editorKey;
        _Target = target;
        _Name = name;
        _Getter = getter;
        _Setter = setter;
        _HasDefault = hasDefault;
        _Default = defaultValue;
        _Writer = writer;
        Metadata = metadata ?? InspectorPropertyMetadata.None;
        if (setter != null)
        {
            _Apply = value => _Setter(_Target, value);
        }
    }

    public Type ValueType => typeof(T);
    public string EditorKey { get; }
    public bool IsReadOnly => _Setter == null;
    public bool IsEnabled => true;
    public bool HasMixedValues => false;
    public bool CanResetToDefault => _HasDefault && _Setter != null && !Comparer.Equals(_Getter(_Target), _Default);
    public InspectorPropertyMetadata Metadata { get; }

    public T GetValue() => _Getter(_Target);

    public bool TrySetValue(T value)
    {
        if (_Setter == null)
        {
            return false;
        }

        var current = _Getter(_Target);
        if (Comparer.Equals(current, value))
        {
            return true;
        }

        if (_Writer == null)
        {
            _Apply(value);
            return true;
        }

        return _Writer.Write(_Target, _Name, current, value, _Apply);
    }

    public void ResetToDefault()
    {
        if (CanResetToDefault)
        {
            TrySetValue(_Default);
        }
    }

    public object GetBoxedValue() => _Getter(_Target);
}
