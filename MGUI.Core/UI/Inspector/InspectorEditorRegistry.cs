using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using XnaColor = Microsoft.Xna.Framework.Color;
using XnaVector2 = Microsoft.Xna.Framework.Vector2;
using XnaVector3 = Microsoft.Xna.Framework.Vector3;
using XnaVector4 = Microsoft.Xna.Framework.Vector4;

namespace MGUI.Core.UI.Inspector;

/// <summary>Creates a value editor for a window.</summary>
public delegate IInspectorValueEditor InspectorValueEditorFactory(MGWindow window);

/// <summary>Which value editor an <see cref="MGInspector"/> creates for a property: the factory registered for the property's
/// <see cref="IInspectorProperty.EditorKey"/> and value type, else the one registered for the value type alone, else a drop-down for an
/// enumeration, else the value as read-only text (<see cref="InspectorReadOnlyTextEditor{T}"/>). Each inspector has its own registry, filled with the defaults
/// (<see cref="CreateDefault"/>); the host adds its own editors (asset pickers...) to it.</summary>
public sealed class InspectorEditorRegistry
{
    /// <summary>Editor key that shows an XNA or System.Numerics <c>Vector3</c> or <c>Vector4</c> as a color.</summary>
    public const string ColorEditorKey = "color";

    private static readonly MethodInfo CreateEnumEditorMethod =
        typeof(InspectorEditorRegistry).GetMethod(nameof(CreateEnumEditor), BindingFlags.NonPublic | BindingFlags.Static);
    private static readonly MethodInfo CreateReadOnlyTextEditorMethod =
        typeof(InspectorEditorRegistry).GetMethod(nameof(CreateReadOnlyTextEditor), BindingFlags.NonPublic | BindingFlags.Static);

    private readonly Dictionary<(string Key, Type Type), InspectorValueEditorFactory> _Factories = new();
    // Weak keys: showing a type of a plugin does not keep the plugin loaded.
    private readonly ConditionalWeakTable<Type, InspectorValueEditorFactory> _GeneratedFactories = new();

    /// <summary>A registry with the default editors: <see cref="bool"/>, the integer and floating point types, <see cref="string"/>,
    /// enumerations, XNA <see cref="XnaColor"/>, XNA and System.Numerics vectors (and the same vectors as colors with <see cref="ColorEditorKey"/>).</summary>
    public static InspectorEditorRegistry CreateDefault()
    {
        InspectorEditorRegistry registry = new();
        registry.Register<bool>(window => new InspectorBoolEditor(window));
        registry.RegisterNumber<sbyte>();
        registry.RegisterNumber<byte>();
        registry.RegisterNumber<short>();
        registry.RegisterNumber<ushort>();
        registry.RegisterNumber<int>();
        registry.RegisterNumber<uint>();
        registry.RegisterNumber<long>();
        registry.RegisterNumber<ulong>();
        registry.RegisterNumber<float>();
        registry.RegisterNumber<double>();
        registry.RegisterNumber<decimal>();
        registry.Register<string>(window => new InspectorStringEditor(window));
        registry.Register<XnaColor>(window => new InspectorColorEditor<XnaColor>(window));

        registry.Register<XnaVector2>(window => new InspectorVectorEditor<XnaVector2>(window, 2, InspectorVectorAxes.Get, InspectorVectorAxes.With));
        registry.Register<XnaVector3>(window => new InspectorVectorEditor<XnaVector3>(window, 3, InspectorVectorAxes.Get, InspectorVectorAxes.With));
        registry.Register<XnaVector4>(window => new InspectorVectorEditor<XnaVector4>(window, 4, InspectorVectorAxes.Get, InspectorVectorAxes.With));
        registry.Register<Vector2>(window => new InspectorVectorEditor<Vector2>(window, 2, InspectorVectorAxes.Get, InspectorVectorAxes.With));
        registry.Register<Vector3>(window => new InspectorVectorEditor<Vector3>(window, 3, InspectorVectorAxes.Get, InspectorVectorAxes.With));
        registry.Register<Vector4>(window => new InspectorVectorEditor<Vector4>(window, 4, InspectorVectorAxes.Get, InspectorVectorAxes.With));

        registry.Register<XnaColor>(ColorEditorKey, window => new InspectorColorEditor<XnaColor>(window));
        registry.Register<XnaVector3>(ColorEditorKey, window => new InspectorColorEditor<XnaVector3>(window));
        registry.Register<XnaVector4>(ColorEditorKey, window => new InspectorColorEditor<XnaVector4>(window));
        registry.Register<Vector3>(ColorEditorKey, window => new InspectorColorEditor<Vector3>(window));
        registry.Register<Vector4>(ColorEditorKey, window => new InspectorColorEditor<Vector4>(window));
        return registry;
    }

    /// <summary>Registers the editor of the values of type <typeparamref name="T"/>, replacing any previous one.</summary>
    public void Register<T>(InspectorValueEditorFactory factory) => Register(typeof(T), null, factory);

    /// <summary>Registers the editor used for the properties of type <typeparamref name="T"/> whose editor key is <paramref name="editorKey"/>.</summary>
    public void Register<T>(string editorKey, InspectorValueEditorFactory factory) => Register(typeof(T), editorKey, factory);

    public void Register(Type valueType, string editorKey, InspectorValueEditorFactory factory)
    {
        ArgumentNullException.ThrowIfNull(valueType);
        ArgumentNullException.ThrowIfNull(factory);
        _Factories[(editorKey ?? string.Empty, valueType)] = factory;
    }

    /// <summary>The factory for <paramref name="property"/>; never null (falls back to read-only text).</summary>
    public InspectorValueEditorFactory Resolve(IInspectorProperty property)
    {
        ArgumentNullException.ThrowIfNull(property);
        var type = property.ValueType;
        if (property.EditorKey != null && _Factories.TryGetValue((property.EditorKey, type), out var keyed))
        {
            return keyed;
        }

        if (_Factories.TryGetValue((string.Empty, type), out var factory))
        {
            return factory;
        }

        if (!_GeneratedFactories.TryGetValue(type, out factory))
        {
            var method = type.IsEnum ? CreateEnumEditorMethod : CreateReadOnlyTextEditorMethod;
            factory = (InspectorValueEditorFactory)method.MakeGenericMethod(type).Invoke(null, null);
            _GeneratedFactories.Add(type, factory);
        }

        return factory;
    }

    private void RegisterNumber<T>() where T : struct, INumber<T>
        => Register<T>(window => new InspectorNumberEditor<T>(window));

    private static InspectorValueEditorFactory CreateEnumEditor<T>() where T : struct, Enum
        => window => new InspectorEnumEditor<T>(window);

    private static InspectorValueEditorFactory CreateReadOnlyTextEditor<T>()
        => window => new InspectorReadOnlyTextEditor<T>(window);
}
