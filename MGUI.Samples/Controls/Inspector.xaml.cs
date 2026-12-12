using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using System;
using System.ComponentModel;

namespace MGUI.Samples.Controls
{
    /// <summary>Shows <see cref="MGInspector"/> (ADR-0042): a tree built by hand for the transform and rendering values, and by reflection
    /// for the physics values.</summary>
    public class InspectorSamples : SampleBase
    {
        private readonly SampleObject Cube;
        private readonly SampleObject Light;
        private SampleObject ActiveObject;
        private bool LayerIsMixed;

        private MGTheme DarkBlueTheme { get; }
        private MGTheme DarkTheme { get; }
        private MGInspector Inspector { get; }
        private MGTextBlock StatusLabel { get; }

        public InspectorSamples(ContentManager Content, MGDesktop Desktop)
            : base(Content, Desktop, $"{nameof(Controls)}", "Inspector.xaml")
        {
            Cube = new SampleObject("Cube", new Vector3(0, 1, 0), SampleShape.Cube, Color.CornflowerBlue);
            Light = new SampleObject("Spot Light", new Vector3(4, 6, -2), SampleShape.Cone, Color.Gold) { CastShadows = false };
            DarkBlueTheme = new(MGTheme.BuiltInTheme.Dark_Blue, Desktop.DefaultFontFamily);
            DarkTheme = new(MGTheme.BuiltInTheme.Dark, Desktop.DefaultFontFamily);

            Inspector = new MGInspector(Window)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            Window.GetElementByName<MGBorder>("InspectorHost").SetContent(Inspector);
            StatusLabel = Window.GetElementByName<MGTextBlock>("StatusLabel");

            Window.GetElementByName<MGButton>("SwapObjectButton").OnLeftClicked += (sender, e) => Select(ReferenceEquals(ActiveObject, Cube) ? Light : Cube);
            Window.GetElementByName<MGToggleButton>("MixedToggle").OnCheckStateChanged += (sender, e) => LayerIsMixed = e.NewValue;
            Window.GetElementByName<MGToggleButton>("SearchToggle").OnCheckStateChanged += (sender, e) => ShowSearchBox(e.NewValue);
            Window.GetElementByName<MGButton>("UseDarkBlueThemeButton").OnLeftClicked += (sender, e) => Window.GetResources().DefaultTheme = DarkBlueTheme;
            Window.GetElementByName<MGButton>("UseDarkThemeButton").OnLeftClicked += (sender, e) => Window.GetResources().DefaultTheme = DarkTheme;
            Window.OnEndUpdate += (sender, e) => Inspector.RefreshValues();

            Window.GetResources().DefaultTheme = DarkBlueTheme;
            Select(Cube);
        }

        private void ShowSearchBox(bool isVisible)
        {
            Inspector.IsSearchBoxVisible = isVisible;
            if (!isVisible)
            {
                Inspector.SearchBox.SetText(string.Empty);
            }
        }

        private void Select(SampleObject target)
        {
            ActiveObject = target;
            Inspector.Tree = BuildTree(target);
            StatusLabel.Text = $"Selected: {target.Name}";
        }

        private InspectorTree BuildTree(SampleObject target)
        {
            InspectorBuilder builder = new();

            var transform = builder.Category("Transform");
            transform.Property("Name", Writable(() => target.Name, value => target.Name = value), toolTip: "Name shown in the scene tree.");
            transform.Property("Position", Writable(() => target.Position, value => target.Position = value).WithDefaultValue(Vector3.Zero));
            transform.Property("Rotation", Writable(() => target.Rotation, value => target.Rotation = value).WithDefaultValue(Vector3.Zero));
            transform.Property("Scale", Writable(() => target.Scale, value => target.Scale = value).WithDefaultValue(Vector3.One));

            var rendering = builder.Category("Rendering");
            rendering.Property("Shape", Writable(() => target.Shape, value => target.Shape = value).WithDefaultValue(SampleShape.Cube));
            rendering.Property("Tint", Writable(() => target.Tint, value => target.Tint = value).WithDefaultValue(Color.White));
            rendering.Property("CastShadows", Writable(() => target.CastShadows, value => target.CastShadows = value), "Cast Shadows");
            rendering.Property("ShadowDistance",
                Writable(() => target.ShadowDistance, value => target.ShadowDistance = value)
                    .WithIsEnabled(() => target.CastShadows)
                    .WithDefaultValue(50f)
                    .WithMetadata(new InspectorPropertyMetadata { Minimum = 0, Maximum = 200 }),
                "Shadow Distance", "0 to 200. Greyed out while Cast Shadows is off.");
            rendering.Header("MaterialHeader", "Material");
            rendering.Property("Albedo", Writable(() => target.Albedo, value => target.Albedo = value).WithEditorKey(InspectorEditorRegistry.ColorEditorKey));
            rendering.Property("Notes", Writable(() => target.Notes, value => target.Notes = value).WithMetadata(new InspectorPropertyMetadata { IsMultiline = true }));

            var advanced = rendering.Group("Advanced", isExpandedByDefault: false);
            advanced.Property("Layer", Writable(() => target.Layer, value => target.Layer = value).WithMixedValues(() => LayerIsMixed),
                toolTip: "Use the Mixed Layer button to show a mixed value.");
            advanced.Property("Id", new InspectorProperty<Guid>(() => target.Id), toolTip: "Read-only: no editor is registered for Guid.");
            advanced.Property("UvScale", Writable(() => target.UvScale, value => target.UvScale = value), "UV Scale");

            var resetButton = new MGButton(Window, button => target.ResetTransform());
            resetButton.SetContent("Reset Transform");
            rendering.CustomRow("Actions", resetButton, "Actions", spansRow: false);

            InspectorReflection.AddProperties(builder, target.Physics, new InspectorReflectionOptions { DefaultCategory = "Physics" });
            return builder.Build();
        }

        private static InspectorProperty<T> Writable<T>(Func<T> getter, Action<T> setter)
            => new(getter, value =>
            {
                setter(value);
                return true;
            });

        public enum SampleShape
        {
            Cube,
            Sphere,
            Capsule,
            Cone,
        }

        private sealed class SampleObject
        {
            public SampleObject(string name, Vector3 position, SampleShape shape, Color tint)
            {
                Name = name;
                Position = position;
                Shape = shape;
                Tint = tint;
            }

            public string Name;
            public Vector3 Position;
            public Vector3 Rotation;
            public Vector3 Scale = Vector3.One;
            public SampleShape Shape;
            public Color Tint;
            public bool CastShadows = true;
            public float ShadowDistance = 50f;
            public Vector3 Albedo = new(0.8f, 0.8f, 0.8f);
            public string Notes = "Several lines\nare allowed here.";
            public int Layer = 3;
            public readonly Guid Id = Guid.NewGuid();
            public System.Numerics.Vector2 UvScale = new(1, 1);
            public SamplePhysics Physics { get; } = new();

            public void ResetTransform()
            {
                Position = Vector3.Zero;
                Rotation = Vector3.Zero;
                Scale = Vector3.One;
            }
        }

        private sealed class SamplePhysics
        {
            [Description("Mass in kilograms.")]
            [DefaultValue(1f)]
            public float Mass { get; set; } = 2.5f;

            [DisplayName("Use Gravity")]
            public bool UseGravity { get; set; } = true;

            [Category("Physics|Damping")]
            public float LinearDamping { get; set; } = 0.05f;

            [Category("Physics|Damping")]
            public float AngularDamping { get; set; } = 0.1f;

            [ReadOnly(true)]
            public int ContactCount { get; set; } = 0;

            [Browsable(false)]
            public object InternalHandle { get; set; }
        }
    }
}
