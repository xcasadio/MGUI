using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.DataBinding;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;
using Thickness = MonoGame.Extended.Thickness;
using XamlBorder = MGUI.Core.UI.XAML.Border;
using XamlSetter = MGUI.Core.UI.XAML.Setter;
using XamlStyle = MGUI.Core.UI.XAML.Style;

namespace MGUI.Tests.Architecture;

/// <summary>A cache of MGUI keyed by a type never keeps the plugin that declares the type: once the plugin is no longer used, its collectible
/// <see cref="AssemblyLoadContext"/> is unloaded while the desktop, the inspector and the static caches live on.<para/>
/// The plugin is this very assembly, loaded a second time into a collectible context: its types are distinct from the ones the tests see.</summary>
[Collection(DataBindingRegistryCollection.Name)]
public class CollectibleTypeCacheTests
{
    public enum PluginMode { First, Second }

    public sealed class PluginValue { public override string ToString() => "value"; }

    public sealed class PluginModel : INotifyPropertyChanged
    {
        private string _Text = "text";
        private PluginMode _Mode;

        public event PropertyChangedEventHandler PropertyChanged;

        public string Text { get => _Text; set { _Text = value; PropertyChanged?.Invoke(this, new(nameof(Text))); } }
        public PluginMode Mode { get => _Mode; set { _Mode = value; PropertyChanged?.Invoke(this, new(nameof(Mode))); } }
        public PluginValue Value { get; } = new();
        public int Number { get; set; }
        public object DataContext { get; set; }
    }

    public sealed class PluginThrowingModel
    {
        public PluginMode Mode => throw new InvalidOperationException("getter");
    }

    public sealed class PluginHost : MGBorder
    {
        public PluginHost(MGWindow window) : base(window) => SetContent(new MGTextBlock(window, "text"));
    }

    public sealed class PluginBorderDefinition : XamlBorder;

    /// <summary>A binding target, or source, that belongs to the host.</summary>
    public sealed class HostModel : INotifyPropertyChanged
    {
        private string _Text = "Second";

        public event PropertyChangedEventHandler PropertyChanged;

        public string Text { get => _Text; set { _Text = value; PropertyChanged?.Invoke(this, new(nameof(Text))); } }
        public object Any { get; set; }
        public object DataContext { get; set; }
    }

    private sealed class Harness
    {
        public GraphTestRuntime Runtime { get; } = new(new Rectangle(0, 0, 1280, 720));
        public MGDesktop Desktop { get; }
        public MGWindow Window { get; }

        public Harness()
        {
            Desktop = new(Runtime);
            Window = new(Desktop, 20, 30, 600, 500);
            Desktop.Windows.Add(Window);
        }

        public void Click(MGElement element)
            => Click(element.Parent.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, element.LayoutBounds).Center);

        public void Click(Point position)
        {
            Frame(MouseAt(position, ButtonState.Released));
            Frame(MouseAt(position, ButtonState.Pressed));
            Frame(MouseAt(position, ButtonState.Released));
        }

        private static MouseState MouseAt(Point position, ButtonState left)
            => new(position.X, position.Y, 0, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);

        public void Frame(MouseState mouse = default)
        {
            Runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(16), TimeSpan.FromMilliseconds(16), mouse, default));
            Desktop.Update();
            Desktop.Draw(new GraphNoOpDrawTransaction(Runtime, DrawSettings.Default));
        }
    }

    [Fact]
    public void An_Unused_Plugin_Is_Unloaded()
        => AssertUnloadsAfter(plugin => Assert.NotSame(typeof(PluginModel), Create(plugin, nameof(PluginModel)).GetType()));

    [Fact]
    public void A_Drawn_Content_Host_Type_Is_Collected()
    {
        Harness harness = new();
        AssertUnloadsAfter(plugin =>
        {
            harness.Window.SetContent((MGElement)Create(plugin, nameof(PluginHost), harness.Window));
            harness.Frame();
            harness.Window.SetContent(new MGTextBlock(harness.Window, "other"));
            harness.Frame();
        });
        GC.KeepAlive(harness);
    }

    [Theory]
    [InlineData(nameof(PluginMode))]
    [InlineData(nameof(PluginValue))]
    public void A_Type_With_A_Generated_Inspector_Editor_Is_Collected(string typeName)
    {
        InspectorEditorRegistry registry = InspectorEditorRegistry.CreateDefault();
        AssertUnloadsAfter(plugin =>
        {
            Type type = PluginType(plugin, typeName);
            IInspectorProperty property = (IInspectorProperty)typeof(CollectibleTypeCacheTests)
                .GetMethod(nameof(CreateProperty), BindingFlags.NonPublic | BindingFlags.Static).MakeGenericMethod(type).Invoke(null, null);
            Assert.Same(registry.Resolve(property), registry.Resolve(property));
        });
        GC.KeepAlive(registry);
    }

    private static IInspectorProperty CreateProperty<T>() => new InspectorProperty<T>(() => default);

    [Fact]
    public void A_Type_Read_By_The_Default_Inspector_Options_Is_Collected()
        => AssertUnloadsAfter(plugin =>
        {
            InspectorBuilder builder = new();
            InspectorReflection.AddProperties(builder, Create(plugin, nameof(PluginModel)));
            Assert.True(builder.Build().Count > 4);
        });

    [Fact]
    public void A_Type_Shown_By_An_Open_Inspector_Is_Collected_After_The_Tree_Changes()
    {
        Harness harness = new();
        MGInspector inspector = new(harness.Window);
        harness.Window.SetContent(inspector);
        AssertUnloadsAfter(plugin =>
        {
            InspectorBuilder builder = new();
            InspectorReflection.AddProperties(builder, Create(plugin, nameof(PluginModel)), new InspectorReflectionOptions());
            inspector.Tree = builder.Build();
            harness.Frame();
            Assert.NotEmpty(inspector.VisibleRows);
            inspector.Tree = InspectorTree.Empty;
            harness.Frame();
            Assert.True(inspector.PooledEditorCount > 0);
        });
        GC.KeepAlive(inspector);
    }

    [Fact]
    public void A_Type_Whose_Inspector_Editor_Has_The_Focus_Is_Collected_After_The_Tree_Changes()
    {
        Harness harness = new();
        MGInspector inspector = new(harness.Window);
        harness.Window.SetContent(inspector);
        AssertUnloadsAfter(plugin =>
        {
            FocusEnumEditor(harness, inspector, Create(plugin, nameof(PluginModel)));
            Assert.Single(harness.Window.NestedWindows);
            inspector.Tree = InspectorTree.Empty;
            Assert.Null(harness.Desktop.FocusedKeyboardHandler);
            Assert.Null(harness.Desktop.QueuedFocusedKeyboardHandler);
            Assert.Empty(harness.Desktop.State.WindowFocusHistory);
            Assert.Empty(harness.Window.NestedWindows);

            // The mouse tracker keeps the handler of the last click of a button until the next one (ADR-0034).
            harness.Click(new Point(300, 400));
            harness.Frame();
        });
        GC.KeepAlive(inspector);
    }

    [Fact]
    public void An_Ordinary_Inspector_Editor_Keeps_The_Focus_When_The_Tree_Changes()
    {
        Harness harness = new();
        MGInspector inspector = new(harness.Window);
        harness.Window.SetContent(inspector);
        MGElement comboBox = FocusEnumEditor(harness, inspector, new PluginModel());

        inspector.Tree = InspectorTree.Empty;

        Assert.Same(comboBox, harness.Desktop.FocusedKeyboardHandler);
        Assert.Same(comboBox, harness.Desktop.State.WindowFocusHistory[harness.Window]);
    }

    private static MGElement FocusEnumEditor(Harness harness, MGInspector inspector, object model)
    {
        InspectorBuilder builder = new();
        InspectorReflection.AddProperties(builder, model, new InspectorReflectionOptions());
        inspector.Tree = builder.Build();
        harness.Frame();
        harness.Frame();
        MGElement comboBox = inspector.VisibleRows.Single(row => row.Node.Property?.ValueType.IsEnum == true).Editor.Element;
        harness.Click(comboBox);
        Assert.Same(comboBox, harness.Desktop.FocusedKeyboardHandler);
        return comboBox;
    }

    [Fact]
    public void A_Type_Whose_Getter_Throws_While_Its_Row_Is_Built_Is_Collected()
    {
        Harness harness = new();
        MGInspector inspector = new(harness.Window);
        harness.Window.SetContent(inspector);
        AssertUnloadsAfter(plugin =>
        {
            InspectorBuilder builder = new();
            InspectorReflection.AddProperties(builder, Create(plugin, nameof(PluginThrowingModel)), new InspectorReflectionOptions());
            InspectorTree tree = builder.Build();
            Assert.Equal("getter", Assert.Throws<InvalidOperationException>(() => inspector.Tree = tree).Message);
            inspector.Tree = InspectorTree.Empty;
            harness.Frame();
        });
        GC.KeepAlive(inspector);
    }

    [Fact]
    public void An_Editor_Whose_Getter_Throws_While_Its_Row_Is_Built_Goes_Back_To_The_Pool_Unbound()
    {
        Harness harness = new();
        MGInspector inspector = new(harness.Window);
        harness.Window.SetContent(inspector);
        InspectorBoolEditor editor = null;
        inspector.EditorRegistry.Register<bool>(window => editor = new InspectorBoolEditor(window));
        InvalidOperationException thrown = new("getter");
        InspectorBuilder builder = new();
        builder.Category("All").Property("Flag", new InspectorProperty<bool>(() => throw thrown));
        InspectorTree tree = builder.Build();

        Assert.Same(thrown, Assert.Throws<InvalidOperationException>(() => inspector.Tree = tree));

        Assert.Null(editor.Property);
        Assert.Null(editor.Element.Parent);
        Assert.Equal(1, inspector.PooledEditorCount);
    }

    [Fact]
    public void A_Type_Shown_By_A_Property_Grid_Is_Collected()
        => AssertUnloadsAfter(plugin =>
        {
            Type type = PluginType(plugin, nameof(PluginModel));
            Assert.NotEmpty(MGPropertyGridDescriptorCache.GetDescriptors(type));
            Assert.Same(MGPropertyGridDescriptorCache.GetDescriptors(type), MGPropertyGridDescriptorCache.GetDescriptors(type));
        });

    //  Same property type on both sides: the compiled getter, setter and copy.
    [Fact]
    public void A_Bound_Source_Type_Is_Collected()
        => AssertUnloadsAfter(plugin =>
        {
            object source = Create(plugin, nameof(PluginModel));
            HostModel target = new() { DataContext = source };
            Bind(target, "Text", "Text", () => SetProperty(source, "Text", "changed"));
            Assert.Equal("changed", target.Text);
        });

    [Fact]
    public void A_Bound_Target_Type_Is_Collected()
        => AssertUnloadsAfter(plugin =>
        {
            HostModel source = new();
            object target = Create(plugin, nameof(PluginModel));
            SetProperty(target, "DataContext", source);
            Bind(target, "Text", "Text", () => source.Text = "changed");
            Assert.Equal("changed", target.GetType().GetProperty("Text").GetValue(target));
        });

    //  A property type assignable to the other one: no copy delegate, no converter. A conversion is left out: it asks TypeDescriptor for the
    //  converter of the plugin type, and TypeDescriptor keeps every type it is asked about (.NET 9).
    [Fact]
    public void A_Property_Type_Assigned_To_A_Base_Type_By_A_Binding_Is_Collected()
        => AssertUnloadsAfter(plugin =>
        {
            object source = Create(plugin, nameof(PluginModel));
            HostModel target = new() { DataContext = source };
            Bind(target, "Any", "Value", () => { });
            Assert.Equal("value", target.Any.ToString());
        });

    [Fact]
    public void A_Xaml_Definition_Type_Whose_Styles_Were_Refreshed_Is_Collected()
    {
        Harness harness = new();
        harness.Desktop.Resources.AddImplicitStyle(new XamlStyle
        {
            TargetType = MGElementType.Border,
            Setters = new List<XamlSetter> { new() { Property = "Padding", Value = "7" }, new() { Property = "BorderThickness", Value = "3" } },
        });
        AssertUnloadsAfter(plugin =>
        {
            XamlBorder definition = (XamlBorder)Create(plugin, nameof(PluginBorderDefinition));
            definition.ProcessStyles(harness.Desktop.Resources);
            MGBorder border = definition.ToElement<MGBorder>(harness.Window, null);
            harness.Window.SetContent(border);
            Assert.True(border.RefreshStyles().StyledElements > 0);
            Assert.Equal(new Thickness(7), border.Padding);
            Assert.Equal(new Thickness(3), border.BorderThickness);
            harness.Window.SetContent(new MGTextBlock(harness.Window, "other"));
            harness.Frame();
        });
        GC.KeepAlive(harness);
    }

    private static void Bind(object target, string targetPath, string sourcePath, Action change)
    {
        DataBinding binding = DataBindingManager.AddBinding(new BindingConfig(targetPath, sourcePath), target);
        try
        {
            change();
        }
        finally
        {
            DataBindingManager.RemoveBinding(binding);
        }
    }

    private static Type PluginType(Assembly plugin, string name) => plugin.GetType($"{typeof(CollectibleTypeCacheTests).FullName}+{name}", true);

    private static object Create(Assembly plugin, string name, params object[] arguments) => Activator.CreateInstance(PluginType(plugin, name), arguments);

    private static void SetProperty(object instance, string name, object value) => instance.GetType().GetProperty(name).SetValue(instance, value);

    private static void AssertUnloadsAfter(Action<Assembly> use)
    {
        WeakReference context = UseAndUnload(use);
        for (int i = 0; i < 20 && context.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(context.IsAlive, "The plugin context is still loaded.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference UseAndUnload(Action<Assembly> use)
    {
        AssemblyLoadContext context = new("plugin", isCollectible: true);
        try
        {
            use(context.LoadFromAssemblyPath(typeof(CollectibleTypeCacheTests).Assembly.Location));
        }
        finally
        {
            context.Unload();
        }

        return new WeakReference(context);
    }
}
