using MGUI.Core.UI.Animation;
using MGUI.Core.UI.Animation.Easing;
using MGUI.Core.UI.Animation.States;
using MGUI.Core.UI.DataBinding;
using MGUI.Core.UI.Styling;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.DataBinding;
using MGUI.Core.UI.DataBinding.Converters;
using XNAColor = Microsoft.Xna.Framework.Color;
using MGUI.Core.UI.Responsive;

namespace MGUI.Core.UI.XAML;

[TypeConverter(typeof(ElementStringConverter))]
public abstract class Element : XAMLBindableBase
{
    public abstract MGElementType ElementType { get; }

    /// <summary>Tracks the names of properties that were explicitly assigned in XAML by the parser (i.e., the property setter was called during <c>XamlServices.Parse</c>).<br/>
    /// Used by <see cref="ProcessStyles(MGResources)"/> to distinguish an intentional XAML assignment from a C#-level default.<para/>
    /// <b>Note:</b> Only non-nullable value-type properties (<c>bool</c>, <c>int</c>, enums, …) need to register here, because
    /// nullable and reference-type properties already use <c>null</c> as a reliable "not-set" sentinel.</summary>
    internal HashSet<string> ExplicitlySetProperties { get; } = new();

    /// <summary>ADR-0005/S7: records, per XAML property name, the last style kind (<see cref="UIValueSourceKind.ImplicitStyle"/>
    /// or <see cref="UIValueSourceKind.ExplicitStyle"/>) that <see cref="ProcessStyles(MGResources)"/> used to set that
    /// property on this DTO. Allocated lazily -- stays <see langword="null"/> until the first style setter touches this
    /// instance. A property absent from this dictionary (or never populated) was set directly from a XAML attribute, so
    /// <see cref="ResolveXamlSource(string, UIInvalidationKind)"/> falls back to <see cref="UIValueSourceKind.LocalValue"/>
    /// for it. When a named style is applied after an implicit one touched the same property, the named style's entry
    /// overwrites the implicit one (matches the actual physical value, which was also overwritten).</summary>
    internal Dictionary<string, UIValueSourceKind> StyleProvenance { get; private set; }

    /// <summary>ADR-0005/S7: returns the <see cref="UIValueResolutionSource"/> that a tagged transfer of
    /// <paramref name="propertyName"/> from this XAML DTO to its underlying <see cref="MGElement"/> should be recorded
    /// under, based on whether <see cref="ProcessStyles(MGResources)"/> populated it via an implicit style, a named
    /// (explicit) style, or neither (a direct XAML attribute / C# default, i.e. <see cref="UIValueSourceKind.LocalValue"/>).</summary>
    internal UIValueResolutionSource ResolveXamlSource(string propertyName, UIInvalidationKind kind)
    {
        if (TemplateProvenance != null)
        {
            //  The colon keeps these names apart from the catalog's own keys ("Window.TitleBar.Padding"), which use letters and dots only:
            //  ControlTemplateLoader.BuildStructure collects the declared values of a template by the prefix "<template>:".
            return UIValueResolutionSource.Template(kind, $"{TemplateProvenance}:{Name ?? TemplateElementName ?? ElementType.ToString()}.{propertyName}");
        }

        if (StyleProvenance != null && StyleProvenance.TryGetValue(propertyName, out var sourceKind))
        {
            if (sourceKind == UIValueSourceKind.ExplicitStyle)
            {
                return UIValueResolutionSource.ExplicitStyle(kind, propertyName);
            }
            else if (sourceKind == UIValueSourceKind.ImplicitStyle)
            {
                return UIValueResolutionSource.ImplicitStyle(kind, propertyName);
            }
        }

        return UIValueResolutionSource.LocalValue(kind, propertyName);
    }

    /// <summary>Backlog task 15: the name of the <see cref="ControlTemplateDefinition"/> whose structure this DTO describes, stamped by
    /// <see cref="ControlTemplateLoader"/> on the root, the detached roots, their descendants and their nested <see cref="Border"/> facades. While set,
    /// <see cref="ResolveXamlSource(string, UIInvalidationKind)"/> records the pilot attributes of this DTO as <see cref="UIValueSourceKind.Template"/>
    /// values named <c>"&lt;template&gt;:&lt;element name&gt;.&lt;property&gt;"</c>, the values of the template, instead of <see cref="UIValueSourceKind.LocalValue"/>,
    /// the values of the application. Null for every DTO parsed outside a control template.</summary>
    internal string TemplateProvenance { get; private set; }

    /// <summary>Backlog task 15: the element name a nested <see cref="Border"/> facade reports in the names of its template values, the name of the
    /// composite DTO that exposes it (a <c>BorderThickness</c> declared on <c>PART_CloseButton</c> is transferred by the button's nested Border DTO).</summary>
    internal string TemplateElementName { get; private set; }

    /// <summary>The XAML node this DTO was created from, stamped by <see cref="XAMLParser.ParseDefinition{TDefinition}(XamlDocumentSource, MGResources, XamlLoaderMode, bool, bool)"/>
    /// after the reader/writer loop completes. Null for a DTO produced by <see cref="XAMLParser.ParseObjectDefinition{TDefinition}(XamlDocumentSource, XamlLoaderMode, bool, bool)"/>
    /// (control template parts, theme content) and for a DTO created by a <see cref="TypeConverter"/> (for example <see cref="ElementStringConverter"/>
    /// turning a <c>Content="text"</c> attribute into a <see cref="TextBlock"/>), since neither path goes through that loop.<para/>
    /// The setter is <see langword="internal"/> so that a XAML document can never set this property itself: an attribute literally named
    /// <c>SourcePosition</c> has no public setter to bind to and is rejected by the loader like any other unknown member.</summary>
    [Browsable(false)]
    public XamlSourcePosition? SourcePosition { get; internal set; }

    /// <summary>Backlog task 15: stamps <paramref name="templateName"/> as the <see cref="TemplateProvenance"/> of this DTO and of every DTO it holds:
    /// its children (<see cref="GetChildren"/>) and the elements its public properties hold outside of them, directly (the nested <see cref="Border"/>
    /// facade of the composite DTOs, whose own <see cref="ApplyDerivedSettings"/> transfers <c>BorderBrush</c> and <c>BorderThickness</c>, the header of an
    /// expander or a tab, the dropdown parts of a combo box, a tooltip or a context menu) or through the helper objects of the XAML namespace held in
    /// lists (the header of a <see cref="ListViewColumn"/>).</summary>
    internal void MarkAsTemplateStructure(string templateName)
    {
        if (!string.IsNullOrWhiteSpace(templateName))
        {
            MarkAsTemplateStructure(templateName, new HashSet<object>(ReferenceEqualityComparer.Instance));
        }
    }

    private void MarkAsTemplateStructure(string templateName, HashSet<object> visited)
    {
        if (!visited.Add(this))
        {
            return;
        }

        TemplateProvenance = templateName;
        foreach (var child in GetChildren())
        {
            child?.MarkAsTemplateStructure(templateName, visited);
        }

        MarkHeldElements(this, templateName, visited, Name ?? ElementType.ToString());
    }

    /// <summary>Walks the public instance properties of <paramref name="node"/>, a DTO or a helper object of the XAML namespace, for the elements they
    /// hold outside <see cref="GetChildren"/>. Properties typed <see cref="object"/>, dictionaries and strings are not followed.</summary>
    private static void MarkHeldElements(object node, string templateName, HashSet<object> visited, string ownerName)
    {
        foreach (var property in node.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            var propertyType = property.PropertyType;
            if (typeof(Element).IsAssignableFrom(propertyType))
            {
                if (property.GetValue(node) is Element held)
                {
                    if (held.Name == null && propertyType == typeof(Border) && property.Name == nameof(Button.Border) && node is Element)
                    {
                        held.TemplateElementName = ownerName;
                    }

                    held.MarkAsTemplateStructure(templateName, visited);
                }
            }
            else if (propertyType != typeof(string) && propertyType != typeof(object)
                                                    && typeof(System.Collections.IEnumerable).IsAssignableFrom(propertyType) && !typeof(System.Collections.IDictionary).IsAssignableFrom(propertyType)
                                                    && property.GetValue(node) is System.Collections.IEnumerable items)
            {
                foreach (var item in items)
                {
                    if (item is Element element)
                    {
                        element.MarkAsTemplateStructure(templateName, visited);
                    }
                    else if (item != null && IsXamlHelper(item.GetType()) && visited.Add(item))
                    {
                        MarkHeldElements(item, templateName, visited, null);
                    }
                }
            }
        }
    }

    private static bool IsXamlHelper(Type type)
        => type.IsClass && type != typeof(string) && string.Equals(type.Namespace, typeof(Element).Namespace, StringComparison.Ordinal);

    /// <summary>ADR-0005/S7: records that <paramref name="propertyName"/> was just set on this DTO by a style of the
    /// given <paramref name="kind"/> (<see cref="UIValueSourceKind.ImplicitStyle"/> or <see cref="UIValueSourceKind.ExplicitStyle"/>),
    /// and, when <paramref name="propertyName"/> is <c>BorderBrush</c> or <c>BorderThickness</c> and this DTO exposes a
    /// public "<c>Border Border { get; set; }</c>" facade (the shape used by <see cref="Button"/> and most
    /// composite controls to delegate their border to a nested <see cref="Border"/> DTO), propagates the same provenance
    /// onto that nested <see cref="Border"/> DTO's own <see cref="StyleProvenance"/> -- because it is the nested DTO's
    /// <see cref="ApplyDerivedSettings"/>, not this one's, that eventually calls <see cref="ResolveXamlSource(string, UIInvalidationKind)"/>
    /// for those two properties. Composite controls whose border facades use a different name (e.g. <c>ListBox.OuterBorderBrush</c>)
    /// or delegate to a differently-typed/-named nested object (e.g. <c>Spoiler.UnspoiledBorderBrush</c>
    /// delegating to a nested <c>Button</c>) are not covered by this propagation and keep resolving as <see cref="UIValueSourceKind.LocalValue"/>.</summary>
    private void RecordStyleProvenance(string propertyName, UIValueSourceKind kind)
    {
        StyleProvenance ??= new Dictionary<string, UIValueSourceKind>();
        StyleProvenance[propertyName] = kind;

        if (propertyName is "BorderBrush" or "BorderThickness")
        {
            var BorderProperty = GetType().GetProperty("Border", BindingFlags.Public | BindingFlags.Instance);
            if (BorderProperty != null && BorderProperty.PropertyType == typeof(Border) &&
                BorderProperty.GetValue(this) is Border NestedBorder)
            {
                NestedBorder.StyleProvenance ??= new Dictionary<string, UIValueSourceKind>();
                NestedBorder.StyleProvenance[propertyName] = kind;
            }
        }
    }

    /// <summary>If false, implicit and named styles inherited from ancestor XAML elements are not propagated to this node.
    /// Local styles declared directly on this node still apply when this node is processed.</summary>
    [Browsable(false)]
    public bool InheritsParentStyles { get; set; } = true;

    public string Name { get; set; }

    [Category("Layout")]
    public Thickness? Margin { get; set; }
    [Category("Layout")]
    public Thickness? Padding { get; set; }

    [Category("Layout")]public HorizontalAlignment? HorizontalAlignment { get; set; }
    [Category("Layout")]public VerticalAlignment? VerticalAlignment { get; set; }
    [Category("Layout")]public HorizontalAlignment? HorizontalContentAlignment { get; set; }
    [Category("Layout")]public VerticalAlignment? VerticalContentAlignment { get; set; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [Browsable(false)]
    public HorizontalAlignment? HA { get => HorizontalAlignment; set => HorizontalAlignment = value; }
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [Browsable(false)]
    public VerticalAlignment? VA { get => VerticalAlignment; set => VerticalAlignment = value; }
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [Browsable(false)]
    public HorizontalAlignment? HCA { get => HorizontalContentAlignment; set => HorizontalContentAlignment = value; }
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [Browsable(false)]
    public VerticalAlignment? VCA { get => VerticalContentAlignment; set => VerticalContentAlignment = value; }

    [Category("Layout")]
    public int? MinWidth { get; set; }
    [Category("Layout")]
    public int? MinHeight { get; set; }
    [Category("Layout")]
    public int? MaxWidth { get; set; }
    [Category("Layout")]
    public int? MaxHeight { get; set; }

    [Category("Layout")]
    public bool? UseResponsiveLayout { get; set; }
    [Category("Layout")]
    public bool? ScaleSpacingWithResponsive { get; set; }
    [Category("Layout")]
    public bool? ScaleDimensionsWithResponsive { get; set; }

    [Browsable(false)]
    public int? PreferredWidth { get; set; }
    [Browsable(false)]
    public int? PreferredHeight { get; set; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [Category("Layout")]
    public int? Width { get => PreferredWidth; set => PreferredWidth = value; }
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [Category("Layout")]
    public int? Height { get => PreferredHeight; set => PreferredHeight = value; }

    public ToolTip ToolTip { get; set; }
    public ContextMenu ContextMenu { get; set; }

    [Category("Behavior")]
    public bool? CanHandleInputsWhileHidden { get; set; }
    [Category("Behavior")]
    public bool? IsHitTestVisible { get; set; }

    [Category("Behavior")]
    public bool? IsSelected { get; set; }
    [Category("Behavior")]
    public bool? IsEnabled { get; set; }

    [Category("Appearance")]
    public Thickness? BackgroundRenderPadding { get; set; }
    [Category("Appearance")]
    public FillBrush Background { get; set; }
    [Category("Appearance")]
    public FillBrush Overlay { get; set; }
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [Browsable(false)]
    public FillBrush BG { get => Background; set => Background = value; }
    [Category("Appearance")]
    public FillBrush DisabledBackground { get; set; }
    [Category("Appearance")]
    public FillBrush SelectedBackground { get; set; }
    /// <summary>The background while the element shows the keyboard or gamepad focus. When it is null, <see cref="Background"/> is drawn, and the theme's
    /// when that is null too. Not to be confused with <see cref="BackgroundFocusedColor"/>, the color laid over the background under the mouse.</summary>
    [Category("Appearance")]
    public FillBrush FocusedBackground { get; set; }
    [Category("Appearance")]
    public XAMLColor? BackgroundFocusedColor { get; set; }

    [Category("Appearance")]
    public XAMLColor? TextForeground { get; set; }
    [Category("Appearance")]
    public XAMLColor? DisabledTextForeground { get; set; }
    [Category("Appearance")]
    public XAMLColor? SelectedTextForeground { get; set; }

    [Category("Appearance")]
    public Visibility? Visibility { get; set; }

    [Category("Layout")]
    public bool? ClipToBounds { get; set; }

    [Category("Appearance")]
    public float? Opacity { get; set; }

    [Category("Appearance")]
    public float? RenderScale { get; set; }

    /// <summary>The render-only transform of the element (ADR-0006): <c>&lt;Button.RenderTransform&gt;&lt;RenderTransform Scale="1.05" Origin="0.5,0.5" /&gt;&lt;/Button.RenderTransform&gt;</c>.</summary>
    [Category("Appearance")]
    public RenderTransform RenderTransform { get; set; }

    private string _renderTransformTranslation;
    /// <summary>Bindable counterpart of <see cref="RenderTransform"/>'s <c>Translation</c> (ADR-0020 of MGUI): a literal <c>"x,y"</c> or a single
    /// number, applied to <see cref="MGElement.RenderTransform"/> after the <see cref="RenderTransform"/> DTO, or an <c>{MGBinding}</c> that pushes
    /// straight into <c>RenderTransform.Translation</c> (see <see cref="BindingPathMappings"/>). Distinct from <see cref="RenderScale"/>, which is
    /// the state-driven scale.</summary>
    [Category("Appearance")]
    public string RenderTransformTranslation
    {
        get => _renderTransformTranslation;
        set => _renderTransformTranslation = AnimationXamlParser.ValidateVector2(value, $"{nameof(Element)}.{nameof(RenderTransformTranslation)}");
    }

    private string _renderTransformScale;
    /// <summary>Bindable counterpart of <see cref="RenderTransform"/>'s <c>Scale</c> (ADR-0020 of MGUI): a literal <c>"x,y"</c> or a single number,
    /// applied to <see cref="MGElement.RenderTransform"/> after the <see cref="RenderTransform"/> DTO, or an <c>{MGBinding}</c> that pushes
    /// straight into <c>RenderTransform.Scale</c> (see <see cref="BindingPathMappings"/>). Distinct from <see cref="RenderScale"/>, which is the
    /// state-driven scale.</summary>
    [Category("Appearance")]
    public string RenderTransformScale
    {
        get => _renderTransformScale;
        set => _renderTransformScale = AnimationXamlParser.ValidateVector2(value, $"{nameof(Element)}.{nameof(RenderTransformScale)}");
    }

    /// <summary>The transitions attached to the element (ADR-0006): <c>&lt;Button.Transitions&gt;&lt;Transition Property="Opacity" Duration="0.2" Easing="CubicOut" /&gt;&lt;/Button.Transitions&gt;</c>.</summary>
    [Category("Appearance")]
    public List<Transition> Transitions { get; set; } = new();

    private string _layoutTransitionDuration;
    /// <summary>How long this element's layout transition (ADR-0011 decision 5) glide takes, accepting the same formats as
    /// <see cref="Transition.Duration"/> (seconds, milliseconds or a <see cref="TimeSpan"/>). A zero or absent value leaves
    /// <see cref="MGElement.LayoutTransition"/> null, exactly like never setting it; usable in a style <c>Setter</c>.</summary>
    [Category("Layout")]
    public string LayoutTransitionDuration
    {
        get => _layoutTransitionDuration;
        set
        {
            if (!AnimationXamlParser.TryParseDuration(value, out _))
            {
                throw new InvalidOperationException($"Cannot convert '{value}' to a layout transition duration: use seconds (0.15), milliseconds (150ms) or a TimeSpan (0:0:0.15).");
            }

            _layoutTransitionDuration = value;
        }
    }

    private string _layoutTransitionEasing;
    /// <summary>The easing function of this element's layout transition (ADR-0011 decision 5), a name known to <see cref="UIEasing"/>. Null
    /// (the default) means linear; usable in a style <c>Setter</c>.</summary>
    [Category("Layout")]
    public string LayoutTransitionEasing
    {
        get => _layoutTransitionEasing;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && !UIEasing.TryGet(value, out _))
            {
                throw new InvalidOperationException($"Cannot convert '{value}' to an easing function. Known names: {string.Join(", ", UIEasing.Names)}.");
            }

            _layoutTransitionEasing = value;
        }
    }

    /// <summary>Whether this element's layout transition (ADR-0011 decision 5) also animates a size change (Y5:
    /// <see cref="Animation.UILayoutTransition.AnimateSize"/>). Null or false (the default) leaves size changes alone, exactly like Y4;
    /// usable in a style <c>Setter</c>. Alone, without a positive <see cref="LayoutTransitionDuration"/>, this has no effect.</summary>
    [Category("Layout")]
    public bool? LayoutTransitionAnimatesSize { get; set; }

    /// <summary>The predefined entry effect of this element's <see cref="MGElement.EnterExit"/> (ADR-0011 decision 6, Y6). Null (the default)
    /// leaves it at <see cref="UIEnterExitEffect.None"/>; usable in a style <c>Setter</c>.</summary>
    [Category("Appearance")]
    public UIEnterExitEffect? EnterEffect { get; set; }

    /// <summary>The predefined exit effect of this element's <see cref="MGElement.EnterExit"/> (ADR-0011 decision 6, Y6). Null (the default)
    /// leaves it at <see cref="UIEnterExitEffect.None"/>; usable in a style <c>Setter</c>.</summary>
    [Category("Appearance")]
    public UIEnterExitEffect? ExitEffect { get; set; }

    private string _enterDuration;
    /// <summary>Length of the predefined entry effect (ADR-0011 decision 6, Y6), accepting the same formats as
    /// <see cref="Transition.Duration"/> (seconds, milliseconds or a <see cref="TimeSpan"/>). Null (the default) leaves
    /// <see cref="UIEnterExitSettings.EnterDuration"/> at its own default (200 milliseconds); usable in a style <c>Setter</c>.</summary>
    [Category("Appearance")]
    public string EnterDuration
    {
        get => _enterDuration;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && !AnimationXamlParser.TryParseDuration(value, out _))
            {
                throw new InvalidOperationException($"Cannot convert '{value}' to an enter duration: use seconds (0.15), milliseconds (150ms) or a TimeSpan (0:0:0.15).");
            }

            _enterDuration = value;
        }
    }

    private string _exitDuration;
    /// <summary>Length of the predefined exit effect (ADR-0011 decision 6, Y6), same formats as <see cref="EnterDuration"/>. Null (the
    /// default) leaves <see cref="UIEnterExitSettings.ExitDuration"/> at its own default (150 milliseconds); usable in a style
    /// <c>Setter</c>.</summary>
    [Category("Appearance")]
    public string ExitDuration
    {
        get => _exitDuration;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && !AnimationXamlParser.TryParseDuration(value, out _))
            {
                throw new InvalidOperationException($"Cannot convert '{value}' to an exit duration: use seconds (0.15), milliseconds (150ms) or a TimeSpan (0:0:0.15).");
            }

            _exitDuration = value;
        }
    }

    private string _enterEasing;
    /// <summary>The easing function of the predefined entry effect (ADR-0011 decision 6, Y6), a name known to <see cref="UIEasing"/>. Null
    /// (the default) leaves <see cref="UIEnterExitSettings.EnterEasing"/> at its own default (<see cref="UIEasing.CubicOut"/>); usable in a
    /// style <c>Setter</c>.</summary>
    [Category("Appearance")]
    public string EnterEasing
    {
        get => _enterEasing;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && !UIEasing.TryGet(value, out _))
            {
                throw new InvalidOperationException($"Cannot convert '{value}' to an easing function. Known names: {string.Join(", ", UIEasing.Names)}.");
            }

            _enterEasing = value;
        }
    }

    private string _exitEasing;
    /// <summary>The easing function of the predefined exit effect (ADR-0011 decision 6, Y6), same format as <see cref="EnterEasing"/>. Null
    /// (the default) leaves <see cref="UIEnterExitSettings.ExitEasing"/> at its own default (<see cref="UIEasing.CubicIn"/>); usable in a
    /// style <c>Setter</c>.</summary>
    [Category("Appearance")]
    public string ExitEasing
    {
        get => _exitEasing;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && !UIEasing.TryGet(value, out _))
            {
                throw new InvalidOperationException($"Cannot convert '{value}' to an easing function. Known names: {string.Join(", ", UIEasing.Names)}.");
            }

            _exitEasing = value;
        }
    }

    /// <summary>The <c>Scale</c>/<c>FadeScale</c> entry/exit start scale of this element's <see cref="MGElement.EnterExit"/> (ADR-0011
    /// decision 6, Y6). Null (the default) leaves <see cref="UIEnterExitSettings.ScaleFrom"/> at its own default (0.9); usable in a style
    /// <c>Setter</c>.</summary>
    [Category("Appearance")]
    public float? EnterExitScaleFrom { get; set; }

    /// <summary>The fixed pixel distance of every <c>Slide*</c> entry/exit effect of this element's <see cref="MGElement.EnterExit"/>
    /// (ADR-0011 decision 6, Y6). Null (the default) leaves <see cref="UIEnterExitSettings.SlideDistance"/> at its own default (24); usable in
    /// a style <c>Setter</c>.</summary>
    [Category("Appearance")]
    public float? EnterExitSlideDistance { get; set; }

    /// <summary>The named visual states of the element (ADR-0007, decisions 3 and 5): <c>&lt;Button.VisualStates&gt;&lt;VisualStateDefinition Name="Hover"&gt;&lt;Setter Property="RenderTransform.Scale" Value="1.05" /&gt;&lt;/VisualStateDefinition&gt;&lt;/Button.VisualStates&gt;</c>.</summary>
    [Category("Appearance")]
    public List<VisualStateDefinition> VisualStates { get; set; } = new();

    /// <summary>The transitions the applied styles give this element (implicit styles, then named styles, in order) with the style kind that
    /// declared each one (carried onto <see cref="UITransition.Provenance"/> so <see cref="MGElement.RefreshStyles"/> can tell a
    /// style-owned transition from the element's own), null when none; see <see cref="ProcessStyles(MGResources)"/>.</summary>
    internal List<(Transition Dto, UIValueSourceKind Kind)> StyleTransitions { get; private set; }

    /// <summary>The visual states the applied styles give this element, with the style kind that declared each one (carried onto
    /// <see cref="UIVisualState.Provenance"/>), null when none; see <see cref="ProcessStyles(MGResources)"/>.</summary>
    internal List<(VisualStateDefinition Dto, UIValueSourceKind Kind)> StyleVisualStates { get; private set; }

    /// <summary>Used by <see cref="DockPanel"/>'s children</summary>
    [Category("Attached")]
    public Dock Dock
    {
        get => _dock;
        set { _dock = value; ExplicitlySetProperties.Add(nameof(Dock)); }
    }
    private Dock _dock = Dock.Top;

    /// <summary>Used by <see cref="Grid"/>'s children</summary>
    [Browsable(false)]
    public int GridRow
    {
        get => _gridRow;
        set { _gridRow = value; ExplicitlySetProperties.Add(nameof(GridRow)); }
    }
    private int _gridRow = 0;
    /// <summary>Used by <see cref="Grid"/>'s children</summary>
    [Browsable(false)]
    public int GridColumn
    {
        get => _gridColumn;
        set { _gridColumn = value; ExplicitlySetProperties.Add(nameof(GridColumn)); }
    }
    private int _gridColumn = 0;
    /// <summary>Used by <see cref="Grid"/>'s children</summary>
    [Browsable(false)]
    public int GridRowSpan
    {
        get => _gridRowSpan;
        set { _gridRowSpan = value; ExplicitlySetProperties.Add(nameof(GridRowSpan)); }
    }
    private int _gridRowSpan = 1;
    /// <summary>Used by <see cref="Grid"/>'s children</summary>
    [Browsable(false)]
    public int GridColumnSpan
    {
        get => _gridColumnSpan;
        set { _gridColumnSpan = value; ExplicitlySetProperties.Add(nameof(GridColumnSpan)); }
    }
    private int _gridColumnSpan = 1;
    /// <summary>Used by <see cref="Grid"/>'s children</summary>
    [Category("Attached")]
    public bool GridAffectsMeasure
    {
        get => _gridAffectsMeasure;
        set { _gridAffectsMeasure = value; ExplicitlySetProperties.Add(nameof(GridAffectsMeasure)); }
    }
    private bool _gridAffectsMeasure = true;

    /// <summary>Used by <see cref="OverlayPanel"/>'s children</summary>
    [Category("Attached")]
    public Thickness Offset { get; set; } = new();
    /// <summary>Used by <see cref="OverlayPanel"/> and <see cref="ResponsiveRoot"/> children.</summary>
    [Category("Attached")]
    public ResponsiveAnchor? ResponsiveAnchor { get; set; }
    /// <summary>Used by <see cref="OverlayPanel"/>'s children and by <see cref="Overlay"/>s.</summary>
    [Category("Attached")]
    public double? ZIndex { get; set; } = null;
    /// <summary>Used by <see cref="Canvas"/>'s children.</summary>
    [Category("Attached")]
    public int? CanvasLeft { get; set; }
    /// <summary>Used by <see cref="Canvas"/>'s children.</summary>
    [Category("Attached")]
    public int? CanvasTop { get; set; }
    /// <summary>Used by <see cref="Canvas"/>'s children.</summary>
    [Category("Attached")]
    public int? CanvasRight { get; set; }
    /// <summary>Used by <see cref="Canvas"/>'s children.</summary>
    [Category("Attached")]
    public int? CanvasBottom { get; set; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [Category("Attached")]
    public int Row { get => GridRow; set => GridRow = value; }
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [Category("Attached")]
    public int Column { get => GridColumn; set => GridColumn = value; }
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [Category("Attached")]
    public int RowSpan { get => GridRowSpan; set => GridRowSpan = value; }
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    [Category("Attached")]
    public int ColumnSpan { get => GridColumnSpan; set => GridColumnSpan = value; }

    /// <summary>If true, this object can have <see cref="Setter"/>s applied to its properties.<para/>
    /// Default value: true</summary>
    [Category("Appearance")]
    public bool IsStyleable
    {
        get => _isStyleable;
        set { _isStyleable = value; ExplicitlySetProperties.Add(nameof(IsStyleable)); }
    }
    private bool _isStyleable = true;
    [Category("Appearance")]
    public List<Style> Styles { get; set; } = new();
    /// <summary>The names of the named <see cref="Style"/>s that should be applied to this <see cref="Element"/>.<br/>
    /// Use a comma to delimit multiple names, such as: "Style1,Style2<br/>
    /// to apply <see cref="Style"/> with <see cref="Style.Name"/>="Style1" and <see cref="Style"/> with <see cref="Style.Name"/>="Style2" to this <see cref="Element"/><para/>
    /// See also: <see cref="Style.Name"/></summary>
    [Category("Appearance")]
    public string StyleNames { get; set; }

    [Category("Appearance")]
    public string ControlTemplate { get; set; }

    [Category("Attached")]
    public Dictionary<string, object> AttachedProperties { get; set; } = new();

    [Category("Attached")]
    public object Tag { get; set; }

    /// <param name="ApplyBaseSettings">If not null, this action will be invoked before <see cref="ApplySettings(MGElement, MGElement, bool)"/> executes.</param>
    public T ToElement<T>(MGWindow Window, MGElement Parent, Action<T> ApplyBaseSettings = null) 
        where T : MGElement
    {
        var Element = CreateElementInstance(Window, Parent) as T;
        ApplyBaseSettings?.Invoke(Element);
        ApplySettings(Parent, Element, true);
        return Element;
    }

    /// <param name="IncludeContent">Recommended value: true. If true, the child XAML content, if any, will also be processed.</param>
    protected internal void ApplySettings(MGElement Parent, MGElement Element, bool IncludeContent)
    {
        using (Element.BeginInitializing())
        {
            ApplyBaseSettings(Parent, Element, true);
            ApplyDerivedSettings(Parent, Element, IncludeContent);
        }
    }

    internal void ApplyBaseSettings(MGElement Parent, MGElement Element, bool IncludeBindings)
    {
        using (Element.BeginInitializing())
        {
            var Desktop = Element.GetDesktop();

            //  Relay the XAML source position (if any) to the created MGElement so that tooling (UIToolingService.TryGetXamlSourcePosition)
            //  can relate it back to the document node it was declared from. Every element kind goes through ApplyBaseSettings, root Window included.
            if (SourcePosition.HasValue)
            {
                Element.Metadata[MGUI.Core.Tooling.UIToolingService.XamlSourcePositionMetadataKey] = SourcePosition.Value;
            }

            //  Backlog task 10: the element keeps the styles resolved for its definition, so that MGElement.RefreshStyles can resolve them again
            if (StyleScope != null)
            {
                Element.StyleScope = StyleScope;
            }

            if (Name != null)
            {
                Element.Name = Name;
            }

            if (!string.IsNullOrWhiteSpace(ControlTemplate))
            {
                Element.ControlTemplateName = ControlTemplate;
            }

            if (Margin.HasValue)
            {
                Element.SetMargin(Margin.Value.ToThickness(), ResolveXamlSource(nameof(Margin), UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            }

            if (Padding.HasValue)
            {
                Element.SetPadding(Padding.Value.ToThickness(), ResolveXamlSource(nameof(Padding), UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            }

            if (HorizontalAlignment.HasValue)
            {
                Element.HorizontalAlignment = HorizontalAlignment.Value;
            }

            if (VerticalAlignment.HasValue)
            {
                Element.VerticalAlignment = VerticalAlignment.Value;
            }

            if (HorizontalContentAlignment.HasValue)
            {
                Element.HorizontalContentAlignment = HorizontalContentAlignment.Value;
            }

            if (VerticalContentAlignment.HasValue)
            {
                Element.VerticalContentAlignment = VerticalContentAlignment.Value;
            }

            if (MinWidth.HasValue)
            {
                Element.MinWidth = MinWidth.Value;
            }

            if (MinHeight.HasValue)
            {
                Element.SetMinHeight(MinHeight.Value, ResolveXamlSource(nameof(MinHeight), UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            }

            if (MaxWidth.HasValue)
            {
                Element.MaxWidth = MaxWidth.Value;
            }

            if (MaxHeight.HasValue)
            {
                Element.MaxHeight = MaxHeight.Value;
            }

            if (UseResponsiveLayout.HasValue)
            {
                Element.UseResponsiveLayout = UseResponsiveLayout.Value;
            }

            if (ScaleSpacingWithResponsive.HasValue)
            {
                Element.ScaleSpacingWithResponsive = ScaleSpacingWithResponsive.Value;
            }

            if (ScaleDimensionsWithResponsive.HasValue)
            {
                Element.ScaleDimensionsWithResponsive = ScaleDimensionsWithResponsive.Value;
            }

            if (PreferredWidth.HasValue)
            {
                Element.PreferredWidth = PreferredWidth.Value;
            }

            if (PreferredHeight.HasValue)
            {
                Element.PreferredHeight = PreferredHeight.Value;
            }

            if (ToolTip != null)
            {
                Element.ToolTip = ToolTip.ToElement<MGToolTip>(Element.SelfOrParentWindow, Element);
            }

            if (ContextMenu != null)
            {
                Element.ContextMenu = ContextMenu.ToElement<MGContextMenu>(Element.SelfOrParentWindow, Element);
            }

            if (CanHandleInputsWhileHidden.HasValue)
            {
                Element.CanHandleInputsWhileHidden = CanHandleInputsWhileHidden.Value;
            }

            if (IsHitTestVisible.HasValue)
            {
                Element.IsHitTestVisible = IsHitTestVisible.Value;
            }

            if (IsSelected.HasValue)
            {
                Element.IsSelected = IsSelected.Value;
            }

            if (IsEnabled.HasValue)
            {
                Element.IsEnabled = IsEnabled.Value;
            }

            if (BackgroundRenderPadding.HasValue)
            {
                Element.BackgroundRenderPadding = BackgroundRenderPadding.Value.ToThickness();
            }

            ApplyBackground(Element);
            Element.OverlayBrush = Overlay?.ToFillBrush(Desktop, Element);

            ApplyResourceReferences(Element, this, Element, MapTargetPath);

            if (TextForeground.HasValue)
            {
                Element.SetDefaultTextForegroundSlot(UIValueSlot.Normal, TextForeground.Value.ToXNAColor(), ResolveXamlSource(nameof(TextForeground), UIInvalidationKind.Draw));
            }

            if (DisabledTextForeground.HasValue)
            {
                Element.SetDefaultTextForegroundSlot(UIValueSlot.Disabled, DisabledTextForeground.Value.ToXNAColor(), ResolveXamlSource(nameof(DisabledTextForeground), UIInvalidationKind.Draw));
            }

            if (SelectedTextForeground.HasValue)
            {
                Element.SetDefaultTextForegroundSlot(UIValueSlot.Selected, SelectedTextForeground.Value.ToXNAColor(), ResolveXamlSource(nameof(SelectedTextForeground), UIInvalidationKind.Draw));
            }

            //  Y6 (ADR-0011 decision 6): applied before Visibility below, deterministically -- not required (a Visibility write before the
            //  element's first draw never starts a run, see MGElement.Visibility), but a settled order is easier to reason about than one
            //  that happens to not matter here.
            if (EnterEffect.HasValue || ExitEffect.HasValue || !string.IsNullOrWhiteSpace(EnterDuration) || !string.IsNullOrWhiteSpace(ExitDuration) ||
                !string.IsNullOrWhiteSpace(EnterEasing) || !string.IsNullOrWhiteSpace(ExitEasing) || EnterExitScaleFrom.HasValue || EnterExitSlideDistance.HasValue)
            {
                UIEnterExitSettings EnterExitSettings = new();
                if (EnterEffect.HasValue)
                {
                    EnterExitSettings.EnterEffect = EnterEffect.Value;
                }

                if (ExitEffect.HasValue)
                {
                    EnterExitSettings.ExitEffect = ExitEffect.Value;
                }

                if (!string.IsNullOrWhiteSpace(EnterDuration) && AnimationXamlParser.TryParseDuration(EnterDuration, out var EnterDurationValue))
                {
                    EnterExitSettings.EnterDuration = EnterDurationValue;
                }

                if (!string.IsNullOrWhiteSpace(ExitDuration) && AnimationXamlParser.TryParseDuration(ExitDuration, out var ExitDurationValue))
                {
                    EnterExitSettings.ExitDuration = ExitDurationValue;
                }

                if (!string.IsNullOrWhiteSpace(EnterEasing) && UIEasing.TryGet(EnterEasing, out var EnterEasingValue))
                {
                    EnterExitSettings.EnterEasing = EnterEasingValue;
                }

                if (!string.IsNullOrWhiteSpace(ExitEasing) && UIEasing.TryGet(ExitEasing, out var ExitEasingValue))
                {
                    EnterExitSettings.ExitEasing = ExitEasingValue;
                }

                if (EnterExitScaleFrom.HasValue)
                {
                    EnterExitSettings.ScaleFrom = EnterExitScaleFrom.Value;
                }

                if (EnterExitSlideDistance.HasValue)
                {
                    EnterExitSettings.SlideDistance = EnterExitSlideDistance.Value;
                }

                Element.EnterExit = EnterExitSettings;
            }

            if (Visibility.HasValue)
            {
                Element.Visibility = Visibility.Value;
            }

            if (ClipToBounds.HasValue)
            {
                Element.ClipToBounds = ClipToBounds.Value;
            }

            if (ResponsiveAnchor.HasValue)
            {
                Element.ResponsiveAnchor = ResponsiveAnchor.Value;
            }

            if (Opacity.HasValue)
            {
                Element.Opacity = Opacity.Value;
            }

            if (RenderScale.HasValue)
            {
                Element.RenderScale = new(RenderScale.Value, RenderScale.Value);
            }

            if (RenderTransform != null)
            {
                RenderTransform.ApplyTo(Element.RenderTransform);
            }

            //  Applied AFTER the RenderTransform DTO (ADR-0020 of MGUI), so a literal on either attribute overrides the DTO's matching
            //  component; a null value (unset, or an {MGBinding}'s placeholder, MGBinding.ProvideValue) writes nothing here, and the
            //  bound case is instead pushed straight into RenderTransform.Translation/.Scale via BindingPathMappings.
            if (_renderTransformTranslation != null)
            {
                Element.RenderTransform.Translation = AnimationXamlParser.ParseVector2(_renderTransformTranslation);
            }

            if (_renderTransformScale != null)
            {
                Element.RenderTransform.Scale = AnimationXamlParser.ParseVector2(_renderTransformScale);
            }

            //  Y5: a zero or absent duration leaves LayoutTransition null, exactly like never setting it (the easing or the size flag alone do nothing).
            if (AnimationXamlParser.TryParseDuration(LayoutTransitionDuration, out var LayoutTransitionDurationValue) && LayoutTransitionDurationValue > TimeSpan.Zero)
            {
                IUIEasingFunction LayoutTransitionEasingValue = null;
                if (!string.IsNullOrWhiteSpace(LayoutTransitionEasing))
                {
                    UIEasing.TryGet(LayoutTransitionEasing, out LayoutTransitionEasingValue);
                }

                Element.LayoutTransition = new Animation.UILayoutTransition
                {
                    Duration = LayoutTransitionDurationValue,
                    Easing = LayoutTransitionEasingValue,
                    AnimateSize = LayoutTransitionAnimatesSize ?? false,
                };
            }

            //  Visual states, then transitions, are attached last, once the declared values above are in place: a transition reads the current value
            //  when it attaches. The styles' come first, the element's own win per state name or transition path (the collections replace by key).
            if (StyleVisualStates != null)
            {
                foreach (var (State, Kind) in StyleVisualStates)
                {
                    Element.VisualStates.Add(State.ToVisualState(Kind));
                }
            }

            foreach (var State in VisualStates)
            {
                Element.VisualStates.Add(State.ToVisualState());
            }

            if (StyleTransitions != null)
            {
                foreach (var (Transition, Kind) in StyleTransitions)
                {
                    Element.Transitions.Add(Transition.ToTransition(Kind));
                }
            }

            foreach (var Transition in Transitions)
            {
                Element.Transitions.Add(Transition.ToTransition());
            }

            Element.Tag = Tag;

            foreach (var (Source, Target, _) in GetBaseBindableObjects(Element))
            {
                ApplyResourceReferences(Element, Source, Target, null);
            }

            foreach (var (Source, Target, _) in GetBindableObjects(Element))
            {
                ApplyResourceReferences(Element, Source, Target, null);
            }

            if (IncludeBindings)
            {
                //  Note: DataBindings are initialized later, once all XAML content is done parsing, (in Window.ToElement(Desktop, Theme))
                //  Because ElementName references cannot be resolved until all named elements have been processed and added to the MGWindow instance.
                //  So this logic temporarily copies binding information to the underlying target types and processes them later.

                if (Bindings?.Any() == true)
                {
                    Element.Bindings.AddRange(Bindings);
                }

                void CopyBindings(XAMLBindableBase Source, object Target, string TargetPath)
                {
                    if (Source?.Bindings?.Any() == true && Target != null)
                    {
                        if (Target is not XAMLBindableBase BindableTarget)
                        {
                            Debug.WriteLine($"Warning - DataBinding(s) on XAML element '{Source.GetType().Name}' are ignored " +
                                            $"because the underlying target type ({Target.GetType().Name}) does not support DataBindings. " +
                                            $"Bindings in XAML should typically only be applied to properties belonging to {nameof(MGElement)} objects.");
                        }
                        else
                        {
                            BindableTarget.Bindings.AddRange(Source.Bindings);

                            //  Store the target object path in the element's metadata so the target objects can be dynamically retrieved later when the binding is being created
                            List<string> Paths;
                            if (!Element.Metadata.TryGetValue(BindingPathsMetadataKey, out var List))
                            {
                                Paths = new List<string>();
                                Element.Metadata.Add(BindingPathsMetadataKey, Paths);
                            }
                            else
                            {
                                Paths = List as List<string>;
                            }
                            Paths.Add(TargetPath);
                        }

                        //TODO what about nested bindable objects, such as MGBorderedFillBrush.FillBrush?
                        //Current implementation ignores bindings defined in XAML that are nested on a XAMLBindableBase object and only processes the outer-most object (MGBorderedFillBrush).
                        //XAMLBindableBase.GetNestedBindableObjects() is intended to fix this issue but there are some problems with it such as the Target object
                        //      of the nested bindable object might be null, so there isn't anything to copy the binding data to.
                        static IEnumerable<XAMLBindableBase> RecurseNestedBindableObjects(XAMLBindableBase Current)
                        {
                            if (Current != null)
                            {
                                foreach (var Item in Current.GetNestedBindableObjects())
                                {
                                    if (Item.Item != null)
                                    {
                                        yield return Item.Item;
                                        foreach (var Nested in RecurseNestedBindableObjects(Item.Item))
                                        {
                                            yield return Nested;
                                        }
                                    }
                                }
                            }
                        }
                        if (RecurseNestedBindableObjects(Source).Any(x => x.Bindings?.Any() == true))
                        {
                            foreach (var nested in RecurseNestedBindableObjects(Source))
                            {
                                if (nested.Bindings?.Any() == true)
                                {
                                    foreach (var binding in nested.Bindings)
                                    {
                                        Debug.WriteLine(
                                            $"[WARN] DataBinding on nested {nameof(XAMLBindableBase)} is not supported and will be ignored. " +
                                            $"Path='{TargetPath}.{binding.TargetPath}'. " +
                                            $"Consider binding directly on the enclosing {nameof(MGElement)} property instead.");
                                    }
                                }
                            }
                        }
                    }
                }

                foreach (var (Source, Target, TargetPath) in GetBaseBindableObjects(Element))
                {
                    CopyBindings(Source, Target, TargetPath);
                }

                foreach (var (Source, Target, TargetPath) in GetBindableObjects(Element))
                {
                    CopyBindings(Source, Target, TargetPath);
                }
            }
        }
    }

    private IEnumerable<(XAMLBindableBase Source, object Target, string TargetPath)> GetBaseBindableObjects(MGElement Element)
    {
        yield return (Background, Element.BackgroundBrush?.NormalValue, $"{nameof(MGElement.BackgroundBrush)}.{nameof(VisualStateFillBrush.NormalValue)}");
        yield return (Overlay, Element.OverlayBrush, $"{nameof(MGElement.OverlayBrush)}");
        yield return (DisabledBackground, Element.BackgroundBrush?.DisabledValue, $"{nameof(MGElement.BackgroundBrush)}.{nameof(VisualStateFillBrush.DisabledValue)}");
        yield return (SelectedBackground, Element.BackgroundBrush?.SelectedValue, $"{nameof(MGElement.BackgroundBrush)}.{nameof(VisualStateFillBrush.SelectedValue)}");
        yield return (FocusedBackground, Element.BackgroundBrush?.FocusedValue, $"{nameof(MGElement.BackgroundBrush)}.{nameof(VisualStateFillBrush.FocusedValue)}");
    }

    /// <summary>Returns a list of non-<see cref="MGElement"/> objects that support <see cref="DataBinding"/>s in XAML.<para/>
    /// Value1: the XAML type<br/>Value2: the the underlying type<br/>Value3: the path to the underlying type, starting from the <see cref="MGElement"/> object.<para/>
    /// This is usually fillbrushes and borderbrushes with bindable properties. 
    /// For example, a <see cref="Slider"/> would return a tuple consisting of <see cref="Slider.Foreground"/>, <see cref="MGSlider.Foreground"/>, and nameof(<see cref="MGSlider.Foreground"/>).</summary>
    /// <param name="Element"></param>
    protected virtual IEnumerable<(XAMLBindableBase Source, object Target, string TargetPath)> GetBindableObjects(MGElement Element) 
        => Enumerable.Empty<(XAMLBindableBase Source, object Target, string TargetPath)>();

    private void ApplyResourceReferences(MGElement HostElement, XAMLBindableBase Source, object Target, Func<string, string> ResolveTargetPath)
    {
        if (Source?.ResourceReferences?.Any() != true || Target == null)
        {
            return;
        }

        foreach (var ResourceReference in Source.ResourceReferences)
        {
            var TargetPath = ResolveTargetPath?.Invoke(ResourceReference.TargetPath) ?? ResourceReference.TargetPath;
            var AppliedReference = ResourceReference with { TargetPath = TargetPath };
            _ = UIResourceReferenceApplicator.Apply(HostElement, Target, AppliedReference, HostElement.GetResources());
        }
    }

    private string MapTargetPath(string TargetPath)
        => BindingPathMappings.TryGetValue(TargetPath, out var ActualPath) ? ActualPath : TargetPath;

    /// <summary>Maps a XAML property name used as a binding or resource target (e.g. <c>Background</c>) onto the CLR path it targets on
    /// the element (<c>BackgroundBrush.NormalValue</c>). Any other path, including null, is returned unchanged.</summary>
    internal static string MapBindingTargetPath(string TargetPath)
        => TargetPath != null && BindingPathMappings.TryGetValue(TargetPath, out var ActualPath) ? ActualPath : TargetPath;

    //  DataBindings are defined in XAML (so they are applied to the properties of the XAML types)
    //  but are bound to the properties of the actual type (such as MGUI.Core.UI.MGButton instead of MGUI.Core.UI.XAML.Button).
    //  This dictionary is intended to handle cases where a property on the XAML type isn't the same name/path as the actual property of the binding
    private static readonly Dictionary<string, string> BindingPathMappings = new()
    {
        { nameof(Background), $"{nameof(MGElement.BackgroundBrush)}.{nameof(VisualStateFillBrush.NormalValue)}" },
        { nameof(TextBlock.Foreground), $"{nameof(MGTextBlock.Foreground)}.{nameof(VisualStateFillBrush.NormalValue)}" },
        { nameof(Overlay), $"{nameof(MGElement.OverlayBrush)}" },
        { nameof(SelectedBackground), $"{nameof(MGElement.BackgroundBrush)}.{nameof(VisualStateFillBrush.SelectedValue)}" },
        { nameof(FocusedBackground), $"{nameof(MGElement.BackgroundBrush)}.{nameof(VisualStateFillBrush.FocusedValue)}" },
        { nameof(DisabledBackground), $"{nameof(MGElement.BackgroundBrush)}.{nameof(VisualStateFillBrush.DisabledValue)}" },
        { nameof(TextForeground), $"{nameof(MGElement.DefaultTextForeground)}.{nameof(VisualStateSetting<XNAColor>.NormalValue)}" },
        { nameof(SelectedTextForeground), $"{nameof(MGElement.DefaultTextForeground)}.{nameof(VisualStateSetting<XNAColor>.SelectedValue)}" },
        { nameof(DisabledTextForeground), $"{nameof(MGElement.DefaultTextForeground)}.{nameof(VisualStateSetting<XNAColor>.DisabledValue)}" },
        { nameof(Width), $"{nameof(MGElement.PreferredWidth)}" },
        { nameof(Height), $"{nameof(MGElement.PreferredHeight)}" },
        { nameof(ListBox.Items), $"{nameof(MGListBox<object>.ItemsSource)}" },
        //  ADR-0020 of MGUI (G9): a Vector2 view-model property binds straight onto the element's stable
        //  MGElement.RenderTransform instance, through the nested target path DataBinding.ResolvePath already walks.
        { nameof(RenderTransformTranslation), $"{nameof(MGElement.RenderTransform)}.{nameof(Animation.UIRenderTransform.Translation)}" },
        { nameof(RenderTransformScale), $"{nameof(MGElement.RenderTransform)}.{nameof(Animation.UIRenderTransform.Scale)}" },
        //  ADR-0024 of MGUI: the XAML attribute is named after the enum it takes, the property after what it does.
        { nameof(Image.BlendType), nameof(MGImage.BlendMode) }
    };

    private const string BindingPathsMetadataKey = "TmpBindingPaths";

    /// <summary>Resolves any pending <see cref="BindingConfig"/>s by converting them into <see cref="DataBinding"/>s</summary>
    /// <param name="DataContextOverride">If not null, this value will be applied to the <see cref="MGElement.DataContextOverride"/> value of every element that is processed.<para/>
    /// If <paramref name="RecurseChildren"/> is false, this is only applied to <paramref name="Element"/>. Else it's applied to <paramref name="Element"/> and all its nested children.</param>
    internal static void ProcessBindings(MGElement Element, bool RecurseChildren, object DataContextOverride)
    {
        if (RecurseChildren)
        {
            foreach (var Child in Element.TraverseVisualTree(true, true, true, true, MGElement.TreeTraversalMode.Preorder))
            {
                ProcessBindings(Child, false, DataContextOverride);
            }
        }
        else
        {
            if (DataContextOverride != null)
            {
                Element.DataContextOverride = DataContextOverride;
            }

            if (Element.Bindings?.Any() == true)
            {
                foreach (var Binding in Element.Bindings)
                {
                    object TargetObject = Element;
                    var PostProcessedBinding = Binding;

                    //  Handle some special-cases where the name of the XAML property isn't the same as the corresponding property on the c# object
                    if (BindingPathMappings.TryGetValue(Binding.TargetPath, out var ActualPath))
                    {
                        PostProcessedBinding = Binding with { TargetPath = ActualPath };
                    }

                    if (PostProcessedBinding.Converter is StringToToolTipConverter StringToolTipConverter)
                    {
                        StringToolTipConverter.Host = Element;
                    }

                    DataBindingManager.AddBinding(PostProcessedBinding, TargetObject);
                }
                Element.Bindings.Clear();
            }

            if (Element.Metadata.TryGetValue(BindingPathsMetadataKey, out var Items))
            {
                if (Items is List<string> BindingPaths)
                {
                    var Window = Element.SelfOrParentWindow;
                    var Targets = new List<XAMLBindableBase>();

                    foreach (var Path in BindingPaths)
                    {
                        var Target = DataBinding.DataBinding.ResolvePath(Element, Path.Split('.'));
                        if (Target != null && Target is XAMLBindableBase BindableTarget && BindableTarget.Bindings?.Any() == true)
                        {
                            foreach (var Binding in BindableTarget.Bindings)
                            {
                                if (Binding.Converter is StringToToolTipConverter StringToolTipConverter)
                                {
                                    StringToolTipConverter.Host = Element;
                                }

                                DataBindingManager.AddBinding(Binding, BindableTarget);
                                Targets.Add(BindableTarget);
                            }
                        }
                    }

                    //  Copy the DataContext from the parent window to each binding target object
                    if (Targets.Any())
                    {
                        void UpdateDataContext(XAMLBindableBase Target)
                        {
                            if (Target.DataContext != Window.WindowDataContext)
                            {
                                Target.DataContext = Window.WindowDataContext;
                                Target.InvokeDataContextChanged();
                            }
                        }

                        foreach (var Item in Targets)
                        {
                            UpdateDataContext(Item);
                        }

                        Window.DataContextChanged += (sender, e) =>
                        {
                            foreach (var Item in Targets)
                            {
                                UpdateDataContext(Item);
                            }
                        };
                    }
                }
                Element.Metadata.Remove(BindingPathsMetadataKey);
            }
        }
    }

    /// <summary>Two-parameter overload retained for callers outside the XAML transfer pipeline (e.g.
    /// MGUI.Tests.Focus.FocusTests) that don't have a XAML DTO's style provenance available --
    /// always tags the write <see cref="UIValueSourceKind.LocalValue"/>.</summary>
    internal static void ApplyExplicitBackground(MGElement element, IFillBrush explicitBackground)
        => ApplyExplicitBackground(element, explicitBackground, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw));

    internal static void ApplyExplicitBackground(MGElement element, IFillBrush explicitBackground, UIValueResolutionSource source)
    {
        if (element == null || explicitBackground == null)
        {
            return;
        }

        element.SetBackgroundSlot(UIValueSlot.Normal, explicitBackground, source);
        element.SetBackgroundSlot(UIValueSlot.Focused, explicitBackground.Copy(), source);
    }

    /// <summary>True when an attribute, a style, a binding or a resource gives <see cref="FocusedBackground"/>, which <see cref="Background"/> then leaves alone.</summary>
    private bool SetsFocusedBackground => FocusedBackground != null || HasFocusedBackgroundReference;

    private bool HasFocusedBackgroundReference => IsSetByBindingOrResource(nameof(FocusedBackground));

    protected void ApplyBackground(MGElement Element)
    {
        var Desktop = Element.GetDesktop();

        if (Background != null)
        {
            var Source = ResolveXamlSource(nameof(Background), UIInvalidationKind.Draw);
            if (Source.Kind == UIValueSourceKind.LocalValue)
            {
                //  Named, so that a style refresh can tell the attribute from a value set by code.
                Source = UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw, nameof(Background));
            }

            var Brush = Background.ToFillBrush(Desktop, Element);
            if (!SetsFocusedBackground)
            {
                ApplyExplicitBackground(Element, Brush, Source);
            }
            else
            {
                Element.SetBackgroundSlot(UIValueSlot.Normal, Brush, Source);
            }
        }

        if (FocusedBackground != null)
        {
            Element.SetBackgroundSlot(UIValueSlot.Focused, FocusedBackground.ToFillBrush(Desktop, Element), ResolveXamlSource(nameof(FocusedBackground), UIInvalidationKind.Draw));
        }

        if (DisabledBackground != null)
        {
            Element.SetBackgroundSlot(UIValueSlot.Disabled, DisabledBackground.ToFillBrush(Desktop, Element), ResolveXamlSource(nameof(DisabledBackground), UIInvalidationKind.Draw));
        }

        if (SelectedBackground != null)
        {
            Element.SetBackgroundSlot(UIValueSlot.Selected, SelectedBackground.ToFillBrush(Desktop, Element), ResolveXamlSource(nameof(SelectedBackground), UIInvalidationKind.Draw));
        }

        if (BackgroundFocusedColor != null)
        {
            Element.SetBackgroundFocusedColor(BackgroundFocusedColor.Value.ToXNAColor(), ResolveXamlSource(nameof(BackgroundFocusedColor), UIInvalidationKind.Draw));
        }
    }

    protected abstract MGElement CreateElementInstance(MGWindow Window, MGElement Parent);
    /// <param name="IncludeContent">Recommended value: true. If true, child XAML content, if any, will also be processed.</param>
    protected internal abstract void ApplyDerivedSettings(MGElement Parent, MGElement Element, bool IncludeContent);

    protected internal abstract IEnumerable<Element> GetChildren();

    /// <summary>Every parsed element under this one, parents first. The parts a control declares itself, such as the border of a button, are
    /// among them (ADR-0068).</summary>
    public IEnumerable<Element> GetDescendants()
    {
        foreach (var Child in GetChildren())
        {
            if (Child == null)
            {
                continue;
            }

            yield return Child;
            foreach (var Descendant in Child.GetDescendants())
            {
                yield return Descendant;
            }
        }
    }

    /// <summary>Takes the first descendant named <paramref name="name"/> out of this parsed element, before anything is built from it: a host can
    /// then copy it as a template (<see cref="ContentTemplate"/>). The styles of the document were resolved when it was parsed, so the element keeps
    /// them (ADR-0068).<para/>
    /// Only a child of a panel or the content of a control can be taken. An element held otherwise, such as a header, stays where it is.</summary>
    /// <param name="element">The element taken out, its name included, or null.</param>
    /// <param name="parent">What held it, or null.</param>
    /// <returns>False when no such element can be taken: nothing changed.</returns>
    public bool TryTakeDescendant(string name, out Element element, out Element parent)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        foreach (var Child in GetChildren())
        {
            if (Child == null)
            {
                continue;
            }

            if (Child.Name == name && RemoveChild(Child))
            {
                element = Child;
                parent = this;
                return true;
            }

            if (Child.TryTakeDescendant(name, out element, out parent))
            {
                return true;
            }
        }

        element = null;
        parent = null;
        return false;
    }

    /// <summary>Takes <paramref name="child"/>, one of <see cref="GetChildren"/>, out of this element. False when it cannot be taken out.</summary>
    internal virtual bool RemoveChild(Element child) => false;

    /// <summary>True when a data binding or a resource reference of the document sets <paramref name="propertyName"/> of this element, whose value then
    /// is not known here and may change later (ADR-0068).</summary>
    public bool IsSetByBindingOrResource(string propertyName)
        => Bindings.Any(x => x.TargetPath == propertyName) || ResourceReferences.Any(x => x.TargetPath == propertyName);

    protected internal void ProcessStyles(MGResources Resources)
    {
        Dictionary<string, Style> StylesByName = new();
        foreach (var KVP in Resources.Styles)
        {
            StylesByName[KVP.Key] = KVP.Value;
        }

        var Current = Resources.Parent;
        while (Current != null)
        {
            foreach (var KVP in Current.Styles)
            {
                if (!StylesByName.ContainsKey(KVP.Key))
                {
                    StylesByName.Add(KVP.Key, KVP.Value);
                }
            }

            Current = Current.Parent;
        }

        // Pre-seed StylesByType with desktop-level implicit styles so they apply to all elements of their target type
        var StylesByType = new Dictionary<MGElementType, Dictionary<string, List<object>>>();
        var AnimationStylesByType = new Dictionary<MGElementType, List<Style>>();
        foreach (var KVP in Resources.GetMergedImplicitStyles())
        {
            if (KVP.Value.HasAnimation)
            {
                AnimationStylesByType[KVP.Key] = new List<Style> { KVP.Value };
            }

            if (KVP.Value.Setters.Any())
            {
                var ValuesByProperty = new Dictionary<string, List<object>>();
                foreach (var Setter in KVP.Value.Setters)
                {
                    if (!ValuesByProperty.TryGetValue(Setter.Property, out var Values))
                    {
                        Values = new();
                        ValuesByProperty.Add(Setter.Property, Values);
                    }
                    Values.Add(Setter.Value);
                }
                StylesByType.Add(KVP.Key, ValuesByProperty);
            }
        }

        ProcessStyles(StylesByName, StylesByType, AnimationStylesByType, Array.Empty<Style>(), true);
    }

    /// <summary>Backlog task 10: the styles this definition resolved in <see cref="ProcessStyles(MGResources)"/>, recorded on the elements it creates
    /// (see <see cref="MGElement.RefreshStyles"/>). Null until styles are processed.</summary>
    internal ElementStyleScope StyleScope { get; private set; }

    /// <param name="InheritedInlineStyles">The inline styles of the ancestors in scope, outermost first.</param>
    /// <param name="UsesResourceStyles">False below a definition whose <see cref="InheritsParentStyles"/> is false.</param>
    /// <param name="AnimationStylesByType">The implicit styles in scope that carry transitions or visual states, per target type, outermost first (ADR-0007, decision 5).</param>
    private void ProcessStyles(Dictionary<string, Style> StylesByName, Dictionary<MGElementType, Dictionary<string, List<object>>> StylesByType,
        Dictionary<MGElementType, List<Style>> AnimationStylesByType, IReadOnlyList<Style> InheritedInlineStyles, bool UsesResourceStyles)
    {
        Dictionary<string, List<object>> ValuesByProperty;
        StyleTransitions = null;
        StyleVisualStates = null;

        var InlineStyles = InheritedInlineStyles;
        if (Styles.Any(x => x.HasContent))
        {
            InlineStyles = InheritedInlineStyles.Concat(Styles.Where(x => x.HasContent)).ToArray();
        }

        //  Append current style setters to indexed data
        foreach (var Style in Styles.Where(x => x.HasContent))
        {
            if (Style.Name != null)
            {
                StylesByName.Add(Style.Name, Style);
            }
            else
            {
                var Type = Style.TargetType;
                if (Style.HasAnimation)
                {
                    if (!AnimationStylesByType.TryGetValue(Type, out var AnimatedStyles))
                    {
                        AnimatedStyles = new();
                        AnimationStylesByType.Add(Type, AnimatedStyles);
                    }

                    AnimatedStyles.Add(Style);
                }

                if (!StylesByType.TryGetValue(Type, out ValuesByProperty))
                {
                    ValuesByProperty = new();
                    StylesByType.Add(Type, ValuesByProperty);
                }

                foreach (var Setter in Style.Setters)
                {
                    var Property = Setter.Property;
                    if (!ValuesByProperty.TryGetValue(Property, out var Values))
                    {
                        Values = new();
                        ValuesByProperty.Add(Property, Values);
                    }

                    Values.Add(Setter.Value);
                }
            }
        }

        //  Apply the appropriate style setters to this instance
        HashSet<string> ModifiedPropertyNames = new();
        if (IsStyleable)
        {
            var ThisType = GetType();

            //  Apply implicit styles (styles that aren't referenced by a Name)
            if (StylesByType.TryGetValue(ElementType, out ValuesByProperty))
            {
                foreach (var KVP in ValuesByProperty)
                {
#if DEBUG
                    //  Sanity check
                    if (KVP.Value.Count == 0)
                    {
                        throw new InvalidOperationException($"{nameof(Element)}.{nameof(ProcessStyles)}.{nameof(ValuesByProperty)} should never be empty. The indexed data might not be properly updated.");
                    }
#endif

                    var PropertyName = KVP.Key;
                    var PropertyInfo = ThisType.GetProperty(PropertyName, BindingFlags.Public | BindingFlags.Instance); // | BindingFlags.IgnoreCase?
                    if (PropertyInfo != null)
                    {
                        if (ModifiedPropertyNames.Contains(PropertyName) || IsXAMLPropertyUnset(PropertyInfo))
                        {
                            var Converter = TypeDescriptor.GetConverter(PropertyInfo.PropertyType);
                            foreach (var Value in KVP.Value)
                            {
                                if (Value is string StringValue)
                                {
                                    PropertyInfo.SetValue(this, Converter.ConvertFrom(null, CultureInfo.InvariantCulture, StringValue));
                                }
                                else
                                {
                                    PropertyInfo.SetValue(this, Value);
                                }
                            }

                            RecordStyleProvenance(PropertyName, UIValueSourceKind.ImplicitStyle);
                            ModifiedPropertyNames.Add(PropertyName);
                        }
                    }
                }
            }

            //  Transitions and visual states of the implicit styles (desktop level first, then the inline ones, outermost first)
            if (AnimationStylesByType.TryGetValue(ElementType, out var ImplicitAnimatedStyles))
            {
                foreach (var Style in ImplicitAnimatedStyles)
                {
                    CollectStyleAnimation(Style, UIValueSourceKind.ImplicitStyle);
                }
            }

            //  Apply explicit styles (styles that were explicitly referenced by their Name)
            if (StyleNames != null)
            {
                var Names = StyleNames.Split(',');
                var ExplicitStyles = Names.Select(x => StylesByName[x]).Where(x => x.TargetType == ElementType).ToList();

                //  Get all the properties that the explicit styles will modify
                var PropertyNames = ExplicitStyles.SelectMany(x => x.Setters).Select(x => x.Property).ToHashSet();
                Dictionary<string, PropertyInfo> PropertiesByName = new();
                foreach (var PropertyName in PropertyNames)
                {
                    var PropertyInfo = ThisType.GetProperty(PropertyName, BindingFlags.Public | BindingFlags.Instance); // | BindingFlags.IgnoreCase?
                    if (PropertyInfo != null)
                    {
                        if (ModifiedPropertyNames.Contains(PropertyName) || IsXAMLPropertyUnset(PropertyInfo))
                        {
                            PropertiesByName.Add(PropertyName, PropertyInfo);
                        }
                    }
                }

                //  Apply the values of each setter
                foreach (var Style in ExplicitStyles)
                {
                    foreach (var Setter in Style.Setters)
                    {
                        var PropertyName = Setter.Property;
                        if (PropertiesByName.TryGetValue(PropertyName, out var PropertyInfo))
                        {
                            var Converter = TypeDescriptor.GetConverter(PropertyInfo.PropertyType);
                            if (Setter.Value is string StringValue)
                            {
                                PropertyInfo.SetValue(this, Converter.ConvertFrom(null, CultureInfo.InvariantCulture, StringValue));
                            }
                            else
                            {
                                PropertyInfo.SetValue(this, Setter.Value);
                            }

                            RecordStyleProvenance(PropertyName, UIValueSourceKind.ExplicitStyle);
                            ModifiedPropertyNames.Add(PropertyName);
                        }
                    }
                }

                //  Transitions and visual states of the named styles, after the implicit ones: the last style wins per path or name
                foreach (var Style in ExplicitStyles)
                {
                    CollectStyleAnimation(Style, UIValueSourceKind.ExplicitStyle);
                }
            }
        }

        //  Keep what this pass resolved for the elements this definition creates (see MGElement.RefreshStyles)
        //  This definition's own transition paths and visual state names, so a later refresh never touches them (element wins).
        var OwnTransitionPaths = Transitions.Count > 0
            ? new HashSet<string>(Transitions.Select(x => x.Property), StringComparer.OrdinalIgnoreCase)
            : null;
        var OwnVisualStateNames = VisualStates.Count > 0
            ? new HashSet<string>(VisualStates.Select(x => x.Name), StringComparer.OrdinalIgnoreCase)
            : null;
        StyleScope = new ElementStyleScope(GetType(), ElementType, StyleNames, IsStyleable, UsesResourceStyles, InlineStyles,
            ModifiedPropertyNames.Count > 0 ? ModifiedPropertyNames : null, OwnTransitionPaths, OwnVisualStateNames, HasFocusedBackgroundReference);

        //  Recursively process all children
        foreach (var Child in GetChildren())
        {
            if (Child.InheritsParentStyles)
            {
                Child.ProcessStyles(StylesByName, StylesByType, AnimationStylesByType, InlineStyles, UsesResourceStyles);
            }
            else
            {
                Child.ProcessStyles(new Dictionary<string, Style>(), new Dictionary<MGElementType, Dictionary<string, List<object>>>(), new Dictionary<MGElementType, List<Style>>(), Array.Empty<Style>(), false);
            }
        }

        //  Remove current style setters from indexed data
        foreach (var Style in Styles.Where(x => x.HasContent))
        {
            if (Style.Name != null)
            {
                StylesByName.Remove(Style.Name);
            }
            else
            {
                var Type = Style.TargetType;
                if (Style.HasAnimation && AnimationStylesByType.TryGetValue(Type, out var AnimatedStyles))
                {
                    AnimatedStyles.Remove(Style);
                    if (AnimatedStyles.Count == 0)
                    {
                        AnimationStylesByType.Remove(Type);
                    }
                }

                if (StylesByType.TryGetValue(Type, out ValuesByProperty))
                {
                    foreach (var Setter in Style.Setters)
                    {
                        var Property = Setter.Property;
                        if (ValuesByProperty.TryGetValue(Property, out var Values))
                        {
                            if (Values.Remove(Setter.Value) && Values.Count == 0)
                            {
                                ValuesByProperty.Remove(Property);
                                if (ValuesByProperty.Count == 0)
                                {
                                    StylesByType.Remove(Type);
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    /// <summary>Keeps the transitions and visual states of an applied style, tagged with <paramref name="Kind"/> (carried onto
    /// <see cref="UITransition.Provenance"/>/<see cref="UIVisualState.Provenance"/> in <see cref="ApplyBaseSettings"/>), for <see cref="ApplyBaseSettings"/>
    /// (ADR-0007, decision 5).</summary>
    private void CollectStyleAnimation(Style Style, UIValueSourceKind Kind)
    {
        if (Style.Transitions.Count > 0)
        {
            var List = StyleTransitions ??= new();
            foreach (var Transition in Style.Transitions)
            {
                List.Add((Transition, Kind));
            }
        }

        if (Style.VisualStates.Count > 0)
        {
            var List = StyleVisualStates ??= new();
            foreach (var State in Style.VisualStates)
            {
                List.Add((State, Kind));
            }
        }
    }

    /// <summary>Returns <see langword="true"/> when a XAML property has NOT been explicitly set by the XAML
    /// parser, meaning a style setter may override it.
    /// <list type="bullet">
    /// <item>Non-nullable value types (<c>bool</c>, <c>int</c>, <c>enum</c>, …): relies on
    ///   <see cref="ExplicitlySetProperties"/>.  If absent from that set the property is still at its
    ///   C# default, i.e. effectively unset.</item>
    /// <item>Nullable value types (<c>int?</c>, <c>bool?</c>, …) and reference types: a
    ///   <see langword="null"/> value means "not set" because the XAML parser never called the
    ///   setter.</item>
    /// </list>
    /// Called from <see cref="ProcessStyles(MGResources)"/> to guard against style overrides.
    /// </summary>
    private bool IsXAMLPropertyUnset(PropertyInfo pi)
    {
        // Explicit-tracking wins: if the setter was called during XAML parsing, the
        // property was intentionally set — the style must not override it.
        if (ExplicitlySetProperties.Contains(pi.Name))
        {
            return false;
        }

        var type = pi.PropertyType;

        // Non-nullable value type: the boxed value is never null, so a null-check
        // would always report "not set".  Without an entry in ExplicitlySetProperties
        // the property is at its C# default and is therefore effectively unset.
        if (type.IsValueType && Nullable.GetUnderlyingType(type) == null)
        {
            return true;
        }

        // Reference type or Nullable<T>: null ↔ "not set by the XAML parser".
        return pi.GetValue(this) == null;
    }
}

public class ElementStringConverter : TypeConverter
{
    public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType)
    {
        if (sourceType == typeof(string))
        {
            return true;
        }

        return base.CanConvertFrom(context, sourceType);
    }

    public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
    {
        if (value is string stringValue)
        {
            TextBlock TextBlock = new() { Text = stringValue };
            return TextBlock;
        }

        return base.ConvertFrom(context, culture, value);
    }
}