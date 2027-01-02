using MGUI.Shared.Helpers;
using MGUI.Shared.Text.Engines;
using System;
using System.Collections.Generic;
using System.Linq;
using MonoGame.Extended;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System.Diagnostics;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.ObjectModel;
using MGUI.Core.UI.Brushes;
using MGUI.Shared.Rendering;
using MGUI.Shared.Input.Mouse;
using MGUI.Shared.Input.Keyboard;
using MGUI.Shared.Input;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Core.UI.DataBinding;
using MGUI.Core.UI.Styling;
using System.ComponentModel;
using MGUI.Core.UI.DragDrop;
using MGUI.Core.UI.Shapes;
using MGUI.Core.UI.Responsive;
using MGUI.Core.Tooling;
using MGUI.Shared.Rendering.Clipping;
using MGUI.Core.UI.Clipping;
using System.Threading;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.DataBinding;

namespace MGUI.Core.UI;

//TODO:
//FIXED Bug 1 (see MeasureSelf): shared component sizes now use element-wise MAX instead of SUM.
//      When multiple components have IsWidthSharedWithContent=true or IsHeightSharedWithContent=true,
//      their contributions to SharedSize are now max'd (not summed), so the measured total size is
//      Max(comp1, comp2, ..., Content) rather than comp1+comp2+...+Max(0,Content-sum).
//REMAINING Bug 2: components aren't able to share their size with the Padding.
//      This probably only matters in cases where a component doesn't use the owner's padding (like MGTabControl)
//      So it's causing the total measured dimensions to be Sum(Padding, UnsharedComponentSize, Max(ContentSize, SharedComponentSize)
//      instead of something like: Sum(Max(Padding, UnsharedComponentSize), Max(ContentSize, SharedComponentSize))
//      Fixing this requires tracking a "MaxPaddingAndUnsharedComponent" which is more invasive.
//Make ItemsSource bindable in combobox/listbox/listview/grid/unfiromgrid
//      for example: ComboBox could have "public MGBinding ItemsSource"
//      then in MGComboBox.LoadSettings, if ItemsSource binding is not null,
//      create a new kind of DataBinding that allows you to pass in a delegate for setting the target object's property (so it would just ignore bindingconfig.targetpath i guess)
//      the delegate would be: "x => this.SetItemsSource(x as ICollection<TDataType>);"
//          and remove the ItemsSourceBinding from the PendingBindings list in XAML/Element.cs -> ProcessBindings()
//      also make SelectedItem(s) and SelectedIndex bindable
//Fix issue where the parsed lines of text get screwed up when selecting empty lines of text in a TextBox.
//Fix DataBinding to properties that dont have a corresponding property in their XAML class or where the property setter isn't public.
//      Also some properties aren't exposed on the XAML classes like MGListBox.SelectedItem, so should make a property like SelectedItemBinding or something
//      (so you can't explicitly set the value, but you can still initialize an MGBinding for it)
//maybe a way to register your own custom text markdown?
//      RegisterFormattingCode(string Name, settings...)
//In Element.ProcessStyles method, we need a better way to detect which properties do or don't have an explicit value in the XAML.
//      maybe there's a way to be notified by the XAML processor when it sets a value?
//      in XAMLParser.cs we could try using XamlServices.Load(XamlReader) instead of XamlServices.Parse, maybe that somehow lets us detect StartMember xml nodes or something
//      so we can keep track of the member names we wrote to the objects.
//      Alternatively, could look for any properties in XAML/Controls.cs that are initialized to a new object, such as ProgressBar.ValueTextBlock
//          and initialize them to null instead, but if they are null in ApplyDerivedSettings, then initialize them to a new default object. (since ApplyDerivedSettings
//          should be invoked after ProcessStyles has been invoked)
//Is there a way to specify line break '\n' character inside text content of a XAML TextBlock?
//      This works because we can re-encode '\n' as "&#38;#x0a;" which is processed as a '\n' character by System.Xaml.XamlServices.Parse: <TextBlock Text="Hello\nWorld" />
//      But what would we do in this case?: <TextBlock>Hello\nWorld</TextBlock> (other than setting xml:space="preserve", which prevents you from leveraging text wrapping in the Xaml designer)
//Remember this fix? https://github.com/Videogamers0/MGUI/commit/45f249ecf48b29e563e4ea552bb7872af673fbcd
//      Check if the same problem is affecting scrollable ListBoxes too, especially in this line of code in MGListBox's constructor:
//      MGListBoxItem<TItemType> PressedItem = InternalItems?.FirstOrDefault(x => x.ContentPresenter.IsHovered);
//Maybe make a CompositedBorderBrush, like CompositedFillBrush it's just a wrapper for 0-many border brushes that are drawn in sequence overtop of each other.
//something for mouse cursors?
//		maybe an enum MouseCursorType
//		and MGElement would have MouseCursorType Cursor property
//		then MGDesktop defines some textures (and drawing offsets) associated with each MouseCursorType, and bool UseHardwareCursor
//		If usehardwarecursor=false, then after drawing the desktop, get the hovered element, and draw the texture associated with its MGElement.Cursor
//something really basic for Gamepads? Maybe just a simple way to 'spoof' a mousestate that's hovering a particular MGElement
//		like MGElement.NavigateTo, Dictionary<Direction, MGElement> Neighbors. So if you press GamePad Left, it would basically just 
//		get the hovered element, and call hovered.Neighbors[Left]?.NavigateTo() which returns a new MouseState to use for next update tick? idk
//textblock inline formatting:
//      inlined images should have option for render size AND layout size, so you could, for example, have a zero-width image underneath specific text in the textblock
//Improve Grid/UniformGrid's default selection graphics
//Bugfix MGTextBox's Caret positioning after moving to new line such as when inserting a linebreak
//      only seems incorrect if the textbox's height changes? (I.E. it doesnt have a PreferredHeight and its not inside a ScrollViewer)
//      it's just the screen position though, the indices in the text seem correct
//statusbar, menubar/menuitems
//      messagebox
//          has icon docked left
//          button choices like YesNoCancel, OKCancel, or even custom where you can call AddButton(mgelement content) and they are appended in order etc
//          also 'commandlinks' like taskdialog
//dialoguebox
//      subclass of window, but mostly invisible
//      left is an optional image to display character portrait
//      rest is a border with a gradientfill background that displays a dockpanel
//      dockpanel has user choices on the bottom (optional)
//      rest is a textblock for the character's dialogue
//maybe a subclass of MGImage for showing animations? Automatically cycles through a set list of textures/sourcerects without invoking LayoutChanged each time
//		under the assumption each frame of the animation is same size. MGAnimatedImage(bool IsUniform) (if !IsUniform, has to invoke LayoutChanged)
//maybe MGElement should have a: List<MGElement> AttachedElements { get; }
//		This would specifically be for elements where the parent doesn't normally have a reference to the child, such as MGResizeGrip when using MGResizeGrip.Host to attach to
//		The Visual Tree traversal logic should have an additional parameter, IncludeAttached
/// <summary>Base class for all UI elements.</summary>
public abstract class MGElement : XAMLBindableBase, IMouseHandlerHost, IKeyboardHandlerHost, 
    IElementNameResolver, IResourcesResolver, IDesktopResolver
{
    public string UniqueId { get; }

    public MGDesktop GetDesktop() => SelfOrParentWindow.Desktop;
    /// <summary>Resolves the effective theme from the current resource scope.</summary>
    public MGTheme GetTheme() => GetResources().DefaultTheme;

    public MGResources LocalResources { get; private set; }

    public MGResources GetResources() => LocalResources ?? GetInheritedResources();

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly Dictionary<string, MGElement> _templateParts = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, MGElement> TemplateParts => _templateParts;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly Dictionary<string, object> _appliedTemplateDefaults = new(StringComparer.Ordinal);

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly HashSet<string> _instantiatedTemplatePartNames = new(StringComparer.Ordinal);

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGControlTemplate _appliedStructuredTemplate;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGControlTemplateStructure _appliedTemplateStructure;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGControlTemplate _controlTemplate;
    public string AppliedControlTemplateName => ControlTemplate?.Name ?? ResolveControlTemplateName();

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public string LastControlTemplateError { get; private set; }

    public MGControlTemplate ControlTemplate
    {
        get => _controlTemplate;
        set
        {
            if (_controlTemplate != value)
            {
                _controlTemplate = value;
                ApplyControlTemplate(false);
                NotifyPropertyChanged(nameof(ControlTemplate));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _controlTemplateName;
    public string ControlTemplateName
    {
        get => _controlTemplateName;
        set
        {
            if (_controlTemplateName != value)
            {
                _controlTemplateName = value;
                ApplyControlTemplate(false);
                NotifyPropertyChanged(nameof(ControlTemplateName));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _defaultControlTemplateName;
    public string DefaultControlTemplateName
    {
        get => _defaultControlTemplateName;
        set
        {
            if (_defaultControlTemplateName != value)
            {
                _defaultControlTemplateName = value;
                ApplyControlTemplate(false);
                NotifyPropertyChanged(nameof(DefaultControlTemplateName));
            }
        }
    }

    protected internal virtual string ResolveControlTemplateName()
    {
        if (!string.IsNullOrWhiteSpace(ControlTemplateName))
        {
            return ControlTemplateName;
        }

        var Theme = GetTheme();
        if (Theme != null)
        {
            if (Theme.TryGetControlTemplateMapping(GetType(), out var RuntimeTypeTemplateName)
                && !string.IsNullOrWhiteSpace(RuntimeTypeTemplateName))
            {
                return RuntimeTypeTemplateName;
            }

            if (Theme.TryGetControlTemplateMapping(ElementType, out var ThemeTemplateName)
                && !string.IsNullOrWhiteSpace(ThemeTemplateName))
            {
                return ThemeTemplateName;
            }
        }

        return DefaultControlTemplateName;
    }

    public bool TryGetElementByName(string Name, out MGElement namedElement) => SelfOrParentWindow.TryGetElementByName(Name, out namedElement);
    public bool TryGetTemplatePart(string Name, out MGElement part) => _templateParts.TryGetValue(Name, out part);

    protected internal virtual IEnumerable<MGControlTemplatePartRequirement> GetRequiredControlTemplateParts()
        => Enumerable.Empty<MGControlTemplatePartRequirement>();

    protected internal virtual void ValidateControlTemplateParts()
    {
        var availableParts = _templateParts.Any()
            ? string.Join(", ", _templateParts.Select(x => $"{x.Key}:{x.Value?.GetType().Name ?? nameof(MGElement)}"))
            : "<none>";

        foreach (var Requirement in GetRequiredControlTemplateParts())
        {
            if (!_templateParts.TryGetValue(Requirement.Name, out var Part))
            {
                if (Requirement.IsRequired)
                {
                    throw new InvalidOperationException(
                        $"Control template '{ControlTemplate?.Name ?? ResolveControlTemplateName() ?? "<unnamed>"}' for '{GetType().Name}' is missing required part '{Requirement.Name}' of type '{Requirement.PartType.Name}'. Available parts: {availableParts}.");
                }

                continue;
            }

            if (Part != null && !Requirement.PartType.IsAssignableFrom(Part.GetType()))
            {
                throw new InvalidOperationException(
                    $"Control template '{ControlTemplate?.Name ?? ResolveControlTemplateName() ?? "<unnamed>"}' for '{GetType().Name}' requires part '{Requirement.Name}' to be assignable to '{Requirement.PartType.Name}', but got '{Part.GetType().Name}'. Available parts: {availableParts}.");
            }
        }
    }

    internal bool TryGetAppliedTemplateDefault<T>(string Name, out T value)
    {
        if (_appliedTemplateDefaults.TryGetValue(Name, out var Existing))
        {
            if (Existing is UIResolvedValue<T> Resolved)
            {
                value = Resolved.Value;
                return Resolved.IsSet;
            }

            if (Existing is T Typed)
            {
                value = Typed;
                return true;
            }
        }

        value = default;
        return false;
    }

    internal bool TryGetAppliedTemplateDefault<T>(string Name, out UIResolvedValue<T> value)
    {
        if (_appliedTemplateDefaults.TryGetValue(Name, out var Existing))
        {
            if (Existing is UIResolvedValue<T> Resolved)
            {
                value = Resolved;
                return Resolved.IsSet;
            }

            if (Existing is T Typed)
            {
                value = new(Typed, UIValueResolutionSource.Template(UIInvalidationKind.Draw, Name));
                return true;
            }
        }

        value = UIResolvedValue<T>.Unset(UIInvalidationKind.Draw);
        return false;
    }

    internal void SetAppliedTemplateDefault<T>(string Name, T value)
        => SetAppliedTemplateDefault(Name, new UIResolvedValue<T>(value, UIValueResolutionSource.Template(UIInvalidationKind.Draw, Name)));

    internal void SetAppliedTemplateDefault<T>(string Name, UIResolvedValue<T> value)
        => _appliedTemplateDefaults[Name] = value;

    protected internal void RegisterTemplatePart(string Name, MGElement part)
    {
        if (string.IsNullOrWhiteSpace(Name) || part == null)
        {
            return;
        }

        _templateParts[Name] = part;
        if (ControlTemplate != null)
        {
            ApplyControlTemplate(false);
        }
    }

    private void RegisterInstantiatedTemplateStructure(MGControlTemplateStructure Structure)
    {
        if (Structure == null)
        {
            return;
        }

        foreach (var KVP in Structure.Parts)
        {
            if (!string.IsNullOrWhiteSpace(KVP.Key) && KVP.Value != null)
            {
                _templateParts[KVP.Key] = KVP.Value;
                _instantiatedTemplatePartNames.Add(KVP.Key);
            }
        }
    }

    private void ClearInstantiatedTemplateStructure()
    {
        if (_appliedTemplateStructure == null)
        {
            return;
        }

        foreach (var PartName in _instantiatedTemplatePartNames)
        {
            _templateParts.Remove(PartName);
        }
        _instantiatedTemplatePartNames.Clear();

        if (_appliedTemplateStructure.Root != null && this is MGSingleContentHost SingleContentHost && ReferenceEquals(SingleContentHost.Content, _appliedTemplateStructure.Root))
        {
            using (SingleContentHost.AllowChangingContentTemporarily())
            {
                SingleContentHost.SetContent(null as MGElement);
            }
        }

        _appliedTemplateStructure = null;
        _appliedStructuredTemplate = null;
    }

    /// <summary>The parts of the instantiated template structure by name, null when no structure is instantiated.</summary>
    private IReadOnlyDictionary<string, MGElement> GetInstantiatedTemplateParts()
    {
        if (_appliedTemplateStructure == null || _instantiatedTemplatePartNames.Count == 0)
        {
            return null;
        }

        Dictionary<string, MGElement> Parts = new(StringComparer.Ordinal);
        foreach (var PartName in _instantiatedTemplatePartNames)
        {
            if (_templateParts.TryGetValue(PartName, out var Part))
            {
                Parts[PartName] = Part;
            }
        }

        return Parts;
    }

    /// <summary>Carries to each part of a rebuilt template structure the values that the part of the same name in the replaced structure held on behalf
    /// of the owner rather than of its template: the values of the application and of the XAML (<c>LocalValue</c>, <c>ImplicitStyle</c>, <c>ExplicitStyle</c>),
    /// such as the border thickness that <see cref="MGWindow.WindowStyle"/> or an attribute writes through the <see cref="MGWindow.BorderThickness"/>
    /// facade, and the owner's theme defaults that its template applies onto a part (<see cref="MGControlTemplateContext.ApplyOwnerThemeDefault{T}(string, T, Func{T}, Action{T, UIValueResolutionSource}, UIInvalidationKind, IEqualityComparer{T})"/>,
    /// such as the border of a window), so that their theme-refresh guard compares the value the owner still holds. The template applies its own part
    /// values again (<see cref="MGControlTemplateContext.IsStructureRebuilt"/>). Every pilot property is carried: margin, padding, minimum height,
    /// border brush and thickness, and the background, default text foreground and text block foreground containers with their sub-fields, such as
    /// the header background that <see cref="MGTabControl.HeaderAreaBackground"/> writes on its headers panel.</summary>
    private void CarryOwnerValuesToRebuiltParts(IReadOnlyDictionary<string, MGElement> ReplacedParts, MGControlTemplateStructure structure)
    {
        if (ReplacedParts == null)
        {
            return;
        }

        foreach (var KVP in structure.Parts)
        {
            var Part = KVP.Value;
            if (Part == null || !ReplacedParts.TryGetValue(KVP.Key, out var ReplacedPart) || ReplacedPart == null || ReferenceEquals(ReplacedPart, Part))
            {
                continue;
            }

            //  By increasing precedence. At a given precedence a whole container goes before its sub-fields (the order of PilotSlots): writing it
            //  drops the sub-field contributions of that precedence (ADR-0005/S5), which the replaced part only holds when they were written after
            //  the container.
            foreach (var Kind in CarriedOwnerSourceKinds)
            {
                foreach ((var Property, var Slot) in PilotSlots)
                {
                    foreach (var Contribution in ReplacedPart.EnumerateResolvedContributions(Property, Slot))
                    {
                        if (Contribution.Kind == Kind && IsOwnerContributionOnPart(Contribution.Source))
                        {
                            TryApplyContribution(Part, Property, Slot, Contribution);
                        }
                    }
                }
            }

            //  A carried container is the same instance, now held by the new part. The replaced part gives its contribution up, so that it swaps
            //  back to a container of its own and unsubscribes from the carried one, which would otherwise keep the discarded part alive (ADR-0005/S5).
            ReleaseCarriedOwnerContainer(ReplacedPart, UIPilotProperty.Background);
            ReleaseCarriedOwnerContainer(ReplacedPart, UIPilotProperty.DefaultTextForeground);
            if (ReplacedPart is MGTextBlock && Part is MGTextBlock)
            {
                ReleaseCarriedOwnerContainer(ReplacedPart, UIPilotProperty.Foreground);
            }
        }
    }

    /// <summary>The source kinds of the contributions a replaced part may hold on behalf of its owner (see <see cref="IsOwnerContributionOnPart"/>), by
    /// increasing precedence.</summary>
    private static readonly UIValueSourceKind[] CarriedOwnerSourceKinds = { UIValueSourceKind.Theme, UIValueSourceKind.ImplicitStyle, UIValueSourceKind.ExplicitStyle, UIValueSourceKind.LocalValue };

    /// <summary>Every (pilot, slot) pair the store tracks, a whole container before its sub-fields. <see cref="UIPilotProperty.Foreground"/> only exists on
    /// an <see cref="MGTextBlock"/>: <see cref="TryApplyContribution"/> ignores it on any other target.</summary>
    private static readonly (UIPilotProperty Property, UIValueSlot Slot)[] PilotSlots =
    {
        (UIPilotProperty.Margin, UIValueSlot.Whole),
        (UIPilotProperty.Padding, UIValueSlot.Whole),
        (UIPilotProperty.MinHeight, UIValueSlot.Whole),
        (UIPilotProperty.BorderBrush, UIValueSlot.Whole),
        (UIPilotProperty.BorderThickness, UIValueSlot.Whole),
        (UIPilotProperty.Background, UIValueSlot.Whole),
        (UIPilotProperty.Background, UIValueSlot.Normal),
        (UIPilotProperty.Background, UIValueSlot.Selected),
        (UIPilotProperty.Background, UIValueSlot.Disabled),
        (UIPilotProperty.Background, UIValueSlot.Focused),
        (UIPilotProperty.Background, UIValueSlot.FocusedColor),
        (UIPilotProperty.DefaultTextForeground, UIValueSlot.Whole),
        (UIPilotProperty.DefaultTextForeground, UIValueSlot.Normal),
        (UIPilotProperty.DefaultTextForeground, UIValueSlot.Selected),
        (UIPilotProperty.DefaultTextForeground, UIValueSlot.Disabled),
        (UIPilotProperty.DefaultTextForeground, UIValueSlot.Focused),
        (UIPilotProperty.Foreground, UIValueSlot.Whole),
        (UIPilotProperty.Foreground, UIValueSlot.Normal),
        (UIPilotProperty.Foreground, UIValueSlot.Selected),
        (UIPilotProperty.Foreground, UIValueSlot.Disabled),
        (UIPilotProperty.Foreground, UIValueSlot.Focused),
    };

    /// <summary>The <see cref="UIValueSourceKind.Template"/> contributions of <paramref name="Element"/> whose source name starts with
    /// <paramref name="namePrefix"/>: the values a XAML control template named that way declared on the element (backlog task 15), a whole container
    /// before its sub-fields.</summary>
    internal static IEnumerable<UITemplateDeclaredValue> EnumerateTemplateContributions(MGElement Element, string namePrefix)
    {
        if (Element == null || string.IsNullOrEmpty(namePrefix))
        {
            yield break;
        }

        foreach ((var Property, var Slot) in PilotSlots)
        {
            if (Property == UIPilotProperty.Foreground && Element is not MGTextBlock)
            {
                continue;
            }

            foreach (var Contribution in Element.EnumerateResolvedContributions(Property, Slot))
            {
                if (Contribution.Kind == UIValueSourceKind.Template && Contribution.Source.Name != null
                                                                    && Contribution.Source.Name.StartsWith(namePrefix, StringComparison.Ordinal))
                {
                    yield return new UITemplateDeclaredValue(Element, Property, Slot, Contribution);
                }
            }
        }
    }

    /// <summary>Writes <paramref name="contribution"/> onto <paramref name="Target"/> through the tagged setter of (<paramref name="property"/>,
    /// <paramref name="slot"/>), keeping its source. False when the pair does not exist on the target (a text foreground on an element that is not an
    /// <see cref="MGTextBlock"/>) or the value has another type than the slot expects.</summary>
    internal static bool TryApplyContribution(MGElement Target, UIPilotProperty property, UIValueSlot slot, UIResolvedContribution contribution)
    {
        if (Target == null)
        {
            return false;
        }

        var Value = contribution.Value;
        var Source = contribution.Source;
        switch (Property: property, Slot: slot)
        {
            case (UIPilotProperty.Margin, UIValueSlot.Whole) when Value is Thickness Margin:
                Target.SetMargin(Margin, Source);
                return true;
            case (UIPilotProperty.Padding, UIValueSlot.Whole) when Value is Thickness Padding:
                Target.SetPadding(Padding, Source);
                return true;
            case (UIPilotProperty.MinHeight, UIValueSlot.Whole) when Value is int or null:
                Target.SetMinHeight((int?)Value, Source);
                return true;
            case (UIPilotProperty.BorderBrush, UIValueSlot.Whole) when Value is IBorderBrush or null:
                Target.SetBorderBrushTagged((IBorderBrush)Value, Source);
                return true;
            case (UIPilotProperty.BorderThickness, UIValueSlot.Whole) when Value is Thickness BorderThickness:
                Target.SetBorderThicknessTagged(BorderThickness, Source);
                return true;
            case (UIPilotProperty.Background, UIValueSlot.Whole) when Value is VisualStateFillBrush or null:
                Target.SetBackground((VisualStateFillBrush)Value, Source);
                return true;
            case (UIPilotProperty.Background, UIValueSlot.FocusedColor) when Value is Color or null:
                Target.SetBackgroundFocusedColor((Color?)Value, Source);
                return true;
            case (UIPilotProperty.Background, _) when Value is IFillBrush or null:
                Target.SetBackgroundSlot(slot, (IFillBrush)Value, Source);
                return true;
            case (UIPilotProperty.DefaultTextForeground, UIValueSlot.Whole) when Value is VisualStateSetting<Color?> or null:
                Target.SetDefaultTextForeground((VisualStateSetting<Color?>)Value, Source);
                return true;
            case (UIPilotProperty.DefaultTextForeground, _) when slot != UIValueSlot.FocusedColor && Value is Color or null:
                Target.SetDefaultTextForegroundSlot(slot, (Color?)Value, Source);
                return true;
            case (UIPilotProperty.Foreground, UIValueSlot.Whole) when Target is MGTextBlock TextBlock && (Value is VisualStateSetting<Color?> or null):
                TextBlock.SetForeground((VisualStateSetting<Color?>)Value, Source);
                return true;
            case (UIPilotProperty.Foreground, _) when Target is MGTextBlock TextBlock && slot != UIValueSlot.FocusedColor && (Value is Color or null):
                TextBlock.SetForegroundSlot(slot, (Color?)Value, Source);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Backlog task 15: applies again the pilot values the XAML definition of the template declared on the elements of
    /// <paramref name="Structure"/>, after every application of the template's defaults. Those defaults are written at the same <c>Template</c>
    /// precedence, last writer winning: re-applying the declaration makes the template's own XAML win over the defaults of its base applicator. The
    /// re-application runs on theme refreshes too: a scalar default is then skipped by the has-previous/equals guard of the applicator (the current
    /// value no longer equals the default it recorded), but a container default (a background) passes it, since the container the applicator
    /// recorded is still the one held, and its replacement drops the declared sub-fields of the same precedence (ADR-0005/S5). A rebuilt structure
    /// gets its own declaration applied here.</summary>
    private static void ReapplyDeclaredTemplateValues(MGControlTemplateStructure Structure)
    {
        if (Structure == null)
        {
            return;
        }

        foreach (var Declared in Structure.DeclaredValues)
        {
            TryApplyContribution(Declared.Target, Declared.Property, Declared.Slot, Declared.Contribution);
        }
    }

    private void ReleaseCarriedOwnerContainer(MGElement ReplacedPart, UIPilotProperty property)
    {
        foreach (var Contribution in ReplacedPart.EnumerateResolvedContributions(property, UIValueSlot.Whole))
        {
            if (IsOwnerContributionOnPart(Contribution.Source))
            {
                ReplacedPart.ClearPilotSource(property, UIValueSlot.Whole, Contribution.Kind);
            }
        }
    }

    private bool IsOwnerContributionOnPart(UIValueResolutionSource Source)
    {
        switch (Source.Kind)
        {
            case UIValueSourceKind.LocalValue:
            case UIValueSourceKind.ImplicitStyle:
            case UIValueSourceKind.ExplicitStyle:
                return true;
            case UIValueSourceKind.Theme:
                //  A theme default of the owner, as opposed to one that a templated part applies to itself: the owner recorded that very source.
                return Source.Name != null && _appliedTemplateDefaults.TryGetValue(Source.Name, out var Applied)
                                           && Applied is IUIResolvedValue Resolved && Resolved.Source == Source;
            default:
                return false;
        }
    }

    /// <summary>Attaches a structure created by a <see cref="MGControlTemplate"/>.
    /// The default runtime path supports single-content hosts; more specialized controls can override this hook.</summary>
    protected internal virtual void AttachControlTemplateStructure(MGControlTemplateStructure Structure)
    {
        if (Structure?.Root == null)
        {
            return;
        }

        if (this is MGSingleContentHost SingleContentHost)
        {
            using (SingleContentHost.AllowChangingContentTemporarily())
            {
                SingleContentHost.SetContent(Structure.Root);
            }
            return;
        }

        throw new InvalidOperationException($"{GetType().Name} requires a custom {nameof(AttachControlTemplateStructure)} override to consume structural control templates.");
    }

    protected internal virtual void ApplyControlTemplate(bool IsThemeRefresh)
    {
        var Template = ControlTemplate;
        var ResolvedTemplateName = ResolveControlTemplateName();
        if (Template == null && !string.IsNullOrWhiteSpace(ResolvedTemplateName))
        {
            GetResources().TryGetControlTemplate(ResolvedTemplateName, out Template);
        }

        try
        {
            var TemplateChanged = !ReferenceEquals(_appliedStructuredTemplate, Template);
            if (TemplateChanged && _appliedTemplateStructure != null && Template?.SupportsStructure == true
                && ReferenceEquals(_appliedStructuredTemplate.StructureTemplate, Template.StructureTemplate))
            {
                // A variant that reuses the structure of the applied template, such as a bare BasedOn variant selected by a theme mapping, keeps
                // the instantiated parts and the values set on them: only its defaults are applied below.
                _appliedStructuredTemplate = Template;
                TemplateChanged = false;
            }

            IReadOnlyDictionary<string, MGElement> ReplacedParts = null;
            if (TemplateChanged)
            {
                ReplacedParts = GetInstantiatedTemplateParts();
                ClearInstantiatedTemplateStructure();
            }

            var IsStructureRebuilt = false;
            if (Template?.SupportsStructure == true && (_appliedTemplateStructure == null || TemplateChanged))
            {
                MGControlTemplateContext Context = new(this, false);
                var Structure = Template.CreateStructure(Context);
                if (Structure != null)
                {
                    RegisterInstantiatedTemplateStructure(Structure);
                    ValidateControlTemplateParts();

                    if (Template.SupportsAttachment)
                    {
                        Template.AttachStructure(Context, Structure);
                    }
                    else
                    {
                        AttachControlTemplateStructure(Structure);
                    }

                    _appliedTemplateStructure = Structure;
                    _appliedStructuredTemplate = Template;
                    IsStructureRebuilt = true;
                    CarryOwnerValuesToRebuiltParts(ReplacedParts, Structure);
                }
            }

            if (Template != null && _appliedTemplateStructure == null)
            {
                ValidateControlTemplateParts();
            }

            Template?.Apply(this, IsThemeRefresh, IsStructureRebuilt);
            ReapplyDeclaredTemplateValues(_appliedTemplateStructure);
            LastControlTemplateError = null;
        }
        catch (Exception ex)
        {
            LastControlTemplateError = ex.Message;
            throw;
        }
    }

    protected MGResources GetInheritedResources()
    {
        if (Parent != null)
        {
            return Parent.GetResources();
        }
        else if (ParentWindow != null)
        {
            return ParentWindow.GetResources();
        }
        else
        {
            return GetDesktop().Resources;
        }
    }

    public MGResources EnsureResourceScope(UIResourceScope Scope = UIResourceScope.Subtree)
    {
        if (LocalResources == null)
        {
            LocalResources = new(GetInheritedResources(), Scope);
            LocalResources.OnDefaultThemeChanged += (_, e) => NotifyThemeChanged(e.PreviousTheme, e.Theme);
        }
        else
        {
            LocalResources.SetParent(GetInheritedResources());
        }

        return LocalResources;
    }

    internal void NotifyThemeChanged(MGTheme PreviousTheme, MGTheme currentTheme)
    {
        // Evaluated before the callbacks, so that an override compares this element's current values with the incoming theme (backlog task 7).
        var Invalidation = GetThemeInvalidation(PreviousTheme, currentTheme);

        RefreshThemeBackgroundDefault(currentTheme);
        OnThemeChanged(PreviousTheme, currentTheme);
        ApplyControlTemplate(true);

        if ((Invalidation & (UIInvalidationKind.Measure | UIInvalidationKind.Arrange | UIInvalidationKind.Structure)) != 0)
        {
            LayoutChanged(this, true);
        }

        var Children = GetVisualTreeChildren(true, true);
        for (var i = 0; i < Children.Count; i++)
        {
            var Child = Children[i];
            if (Child.LocalResources == null)
            {
                Child.NotifyThemeChanged(PreviousTheme, currentTheme);
            }
        }

        foreach (var Component in Components)
        {
            if (Component.BaseElement.LocalResources == null)
            {
                Component.BaseElement.NotifyThemeChanged(PreviousTheme, currentTheme);
            }
        }

        OnThemeChangeCompleted();
    }

    /// <summary>Called once this element and its whole subtree have taken a theme change.</summary>
    private protected virtual void OnThemeChangeCompleted() { }

    /// <summary>Provenance name of the background default that the <see cref="MGElement"/> constructor takes from the theme
    /// (<see cref="MGTheme.GetBackgroundBrush(MGElementType)"/>), see <see cref="RefreshThemeBackgroundDefault"/>.</summary>
    internal const string ThemeBackgroundDefaultName = "Element.ThemeBackground";

    private static readonly UIValueSlot[] BackgroundSubSlots = { UIValueSlot.Normal, UIValueSlot.Selected, UIValueSlot.Disabled, UIValueSlot.Focused, UIValueSlot.FocusedColor };

    /// <summary>Re-evaluates, against <paramref name="CurrentTheme"/>, the background default that the constructor took from the theme of its time,
    /// so that an element built under one theme paints like an element built under the new one (ADR-0005, amendment of 12 September 2026).<para/>
    /// The value stays a <see cref="UIValueSourceKind.DefaultValue"/> contribution: it is only effective while no stronger source holds the background
    /// (a theme write of the control, a dynamic resource, a style, a template, a visual state, a binding or a local value), and the refresh is skipped
    /// once any other DefaultValue background write (a derived constructor, or an owner configuring the element) has replaced that default or set a
    /// sub-slot. It is also skipped when the incoming brush is empty and so is every sub-field that no source has written, so that an element type no
    /// theme paints keeps its container, including a value kept after its last contribution was removed; otherwise, like any container swap, it ends
    /// such a kept value.</summary>
    private void RefreshThemeBackgroundDefault(MGTheme CurrentTheme)
    {
        if (CurrentTheme == null || _resolvedValues == null)
        {
            return;
        }

        if (!_resolvedValues.TryGetContribution(UIPilotProperty.Background, UIValueSlot.Whole, UIValueSourceKind.DefaultValue, out UIResolvedValue<VisualStateFillBrush> ConstructorDefault)
            || ConstructorDefault.Source.Name != ThemeBackgroundDefaultName)
        {
            return;
        }

        foreach (var Slot in BackgroundSubSlots)
        {
            if (_resolvedValues.Contributions(UIPilotProperty.Background, Slot).Contains(UIValueSourceKind.DefaultValue))
            {
                return;
            }
        }

        var ThemeBackground = CurrentTheme.GetBackgroundBrush(ElementType);
        if (IsEmptyBackground(ThemeBackground) && !HasUnwrittenBackgroundValue(ConstructorDefault.Value))
        {
            return;
        }

        SetBackground(ThemeBackground, ConstructorDefault.Source);
    }

    /// <summary>True when <paramref name="Brush"/> holds a value in a sub-field that no source has ever written on this element: a value that still
    /// comes from the theme brush the container was created from, unlike a written sub-slot or a value kept after its last contribution was removed.</summary>
    private bool HasUnwrittenBackgroundValue(VisualStateFillBrush Brush)
        => Brush != null
           && ((Brush.NormalValue != null && !_resolvedValues.IsWritten(UIPilotProperty.Background, UIValueSlot.Normal))
               || (Brush.SelectedValue != null && !_resolvedValues.IsWritten(UIPilotProperty.Background, UIValueSlot.Selected))
               || (Brush.DisabledValue != null && !_resolvedValues.IsWritten(UIPilotProperty.Background, UIValueSlot.Disabled))
               || (Brush.FocusedValue != null && !_resolvedValues.IsWritten(UIPilotProperty.Background, UIValueSlot.Focused))
               || (Brush.FocusedColor.HasValue && !_resolvedValues.IsWritten(UIPilotProperty.Background, UIValueSlot.FocusedColor)));

    private static bool IsEmptyBackground(VisualStateFillBrush Brush)
        => Brush == null || (Brush.NormalValue == null && Brush.SelectedValue == null && Brush.FocusedValue == null && Brush.DisabledValue == null && !Brush.FocusedColor.HasValue);

    protected internal virtual UIInvalidationKind GetThemeInvalidation(MGTheme PreviousTheme, MGTheme currentTheme)
        => UIInvalidationKind.Draw;

    protected internal virtual void OnThemeChanged(MGTheme PreviousTheme, MGTheme currentTheme) { }

    /// <summary>
    /// Invoked directly by <see cref="MGDesktop.FocusedKeyboardHandler"/>'s setter whenever this element gains or loses keyboard focus,
    /// immediately before <see cref="MGDesktop.FocusedKeyboardHandlerChanged"/> is raised.<para/>
    /// This is a self-only notification (no subscription needed, no leak risk): it fires only for the element whose focus state changed,
    /// not for arbitrary focus transitions between other elements. Overriding this instead of subscribing to
    /// <see cref="MGDesktop.FocusedKeyboardHandlerChanged"/> avoids rooting this element to the desktop for its whole lifetime.</summary>
    /// <param name="gained">True if this element just became the <see cref="MGDesktop.FocusedKeyboardHandler"/>, false if it just stopped being it.</param>
    protected internal virtual void OnKeyboardFocusChanged(bool gained) { }

    /// <summary>
    /// Optional per-element <see cref="ITextMeasurementEngine"/> override.
    /// When set, this element (and any children that call <see cref="GetTextEngine"/>) will use this engine
    /// instead of the desktop-level one.
    /// </summary>
    public ITextMeasurementEngine TextEngineOverride { get; set; }

    /// <summary>
    /// Returns the <see cref="ITextMeasurementEngine"/> to use for this element.
    /// Walks up the visual tree: first non-null <see cref="TextEngineOverride"/> wins;
    /// if none found, falls back to <see cref="MGDesktop.TextEngine"/>.
    /// </summary>
    public ITextMeasurementEngine GetTextEngine()
    {
        var current = this;
        while (current != null)
        {
            if (current.TextEngineOverride != null)
            {
                return current.TextEngineOverride;
            }

            current = current.Parent;
        }
        return GetDesktop().TextEngine;
    }

    /// <summary>The <see cref="MGWindow"/> that this <see cref="MGElement"/> belongs to. This value is only null if this <see cref="MGElement"/> is an <see cref="MGWindow"/> with no parent.</summary>
    public MGWindow ParentWindow { get; }
    /// <summary>Returns a reference to 'this' if this is an instance of <see cref="MGWindow"/>. Else returns <see cref="ParentWindow"/></summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public MGWindow SelfOrParentWindow => IsWindow ? this as MGWindow : ParentWindow;

    /// <summary>Process-wide counter incremented every time any <see cref="MGElement"/>'s visual <see cref="Parent"/> actually changes (see <see cref="SetParent(MGElement)"/>).<para/>
    /// Used to invalidate the <see cref="DisplayingWindow"/> cache of every element without having to walk the tree on re-parent: a re-parented subtree root
    /// invalidates its whole subtree implicitly, at the cost of one chain walk per element on its next hit-test after any topology change anywhere.<para/>
    /// See: <c>Docs/decisions/0004-hit-test-occlusion-from-displaying-window.md</c></summary>
    private static int _treeTopologyGeneration;

    private MGWindow _displayingWindow;
    private int _displayingWindowGeneration = -1;

    /// <summary>The <see cref="MGWindow"/> that actually displays this <see cref="MGElement"/> right now: itself when it is a window,
    /// else the first <see cref="MGWindow"/> found by walking the visual <see cref="Parent"/> chain upward, falling back to <see cref="ParentWindow"/>
    /// if the chain ends without a window (e.g. a detached element).<para/>
    /// Unlike <see cref="SelfOrParentWindow"/> (the window this element was <i>constructed</i> with), this reflects re-parenting:
    /// an element built by one window's application code but re-parented into another window (for example, panel content re-parented
    /// into a floating dock window) resolves occlusion, <see cref="MGWindow.HasModalWindow"/>, <see cref="MGWindow.HoveredElement"/> and
    /// <see cref="MGWindow.PressedElement"/> from the window that displays it, not the window that built it.<para/>
    /// The result is cached and only recomputed when <see cref="_treeTopologyGeneration"/> has changed since the last computation, so a
    /// lookup outside topology changes costs one integer comparison plus a field read.<para/>
    /// See: <c>Docs/decisions/0004-hit-test-occlusion-from-displaying-window.md</c></summary>
    internal MGWindow DisplayingWindow
    {
        get
        {
            var currentGeneration = Volatile.Read(ref _treeTopologyGeneration);
            if (_displayingWindowGeneration != currentGeneration)
            {
                _displayingWindowGeneration = currentGeneration;
                if (IsWindow)
                {
                    _displayingWindow = this as MGWindow;
                }
                else
                {
                    var current = Parent;
                    MGWindow found = null;
                    while (current != null)
                    {
                        if (current.IsWindow)
                        {
                            found = current as MGWindow;
                            break;
                        }
                        current = current.Parent;
                    }
                    _displayingWindow = found ?? ParentWindow;
                }
            }
            return _displayingWindow;
        }
    }

    private object _dataContextOverride;
    /// <summary>If null, this element's <see cref="DataContext"/> is defaulted to the window's <see cref="MGWindow.WindowDataContext"/>.<para/>
    /// Note: <see cref="MGWindow"/> instances cannot have an override and will always use their <see cref="MGWindow.WindowDataContext"/> instead.<br/>
    /// For <see cref="MGWindow"/>, this property is overridden to set <see cref="MGWindow.WindowDataContext"/></summary>
    public virtual object DataContextOverride
    {
        get => _dataContextOverride;
        set
        {
            if (_dataContextOverride != value)
            {
                _dataContextOverride = value;
                NotifyPropertyChanged(nameof(DataContextOverride));
                NotifyPropertyChanged(nameof(DataContext));
                InvokeDataContextChanged();
            }
        }
    }

    /// <summary>The source object that data bindings are resolved from.<para/>
    /// This value prioritizes <see cref="DataContextOverride"/>, but falls back on <see cref="MGWindow.WindowDataContext"/> if there is no explicit override.<para/>
    /// To set this value, set <see cref="DataContextOverride"/> or set <see cref="MGWindow.WindowDataContext"/></summary>
    public override object DataContext => DataContextOverride ?? SelfOrParentWindow.WindowDataContext;

    public static readonly ReadOnlyCollection<MGElementType> WindowElementTypes = new List<MGElementType>() { MGElementType.Window, MGElementType.ToolTip, MGElementType.ContextMenu }.AsReadOnly();
    public MGElementType ElementType { get; }
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsWindow => WindowElementTypes.Contains(ElementType);

    public MGElement Parent { get; private set; }

    protected internal void SetParent(MGElement Value)
    {
        if (Parent != Value)
        {
            var Previous = Parent;
            Parent = Value;
            Interlocked.Increment(ref _treeTopologyGeneration);
            LocalResources?.SetParent(GetInheritedResources());
            InvalidateLayoutTree();
            //  Y4: an element that just left or joined a parent has not been laid out under it yet, so it never starts a false layout
            //  transition on its first pass there (reorder, detachment and re-attachment, a recycled virtualized container).
            //  Fix round 1 (P1): a container-only element that is reparented (recycled or reordered) raises OnParentChanged on itself,
            //  but its descendants never go through SetParent, so their own flag stayed up and their now-meaningless previous
            //  LayoutBounds let them start a false run off the recycled/reordered container's stale position. Once any element on the
            //  desktop has opted in, lower the flag on the whole subtree being reparented, not just on this element; while nobody has
            //  opted in anywhere, no layout transition can ever read the flag, so the cheap single-field reset is kept.
            if (SelfOrParentWindow?.Desktop?.HasLayoutTransitions == true)
            {
                ResetLayoutTransitionAttachStateRecursive();
            }
            else
            {
                _hasLaidOutSinceAttached = false;
            }
            if (_layoutTransition != null)
            {
                SelfOrParentWindow?.Desktop?.MarkHasLayoutTransitions();
            }
            //  Y6: an element that just left or joined a parent has not been drawn under it yet, so a Visibility write right after (a
            //  recycled virtualized container, a reparented item) never starts a false exit off a stale "already drawn" flag.
            _hasDrawnSinceAttached = false;
            NotifyPropertyChanged(nameof(Parent));
            OnParentChanged?.Invoke(this, new(Previous, Parent));
        }
    }

    public event EventHandler<EventArgs<MGElement>> OnParentChanged;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGElement _managedParent;
    /// <summary>The parent <see cref="MGElement"/> that micromanages this <see cref="MGElement"/>, or null if this <see cref="MGElement"/> is not tightly coupled with its creator.<para/>
    /// For example, an <see cref="MGListView{TItemType}"/> always contains an <see cref="MGGrid"/> to display the column headers, and another <see cref="MGGrid"/> to display the rows<br/>
    /// Those 2 <see cref="MGGrid"/>s are specially-created elements whose <see cref="ManagedParent"/> is the <see cref="MGListView{TItemType}"/></summary>
    public MGElement ManagedParent
    {
        get => _managedParent;
        protected internal set
        {
            if (_managedParent != value)
            {
                _managedParent = value;
                NotifyPropertyChanged(nameof(ManagedParent));
                NotifyPropertyChanged(nameof(IsManagedElement));
            }
        }
    }

    /// <summary>True if this <see cref="MGElement"/> is automatically created and managed by its parent,<br/>
    /// such as a ComboBox's <see cref="MGComboBox{TItemType}.Dropdown"/> or a ContextMenu's <see cref="MGContextMenu.ItemsPanel"/></summary>
    public bool IsManagedElement => ManagedParent != null;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGElement _componentParent;
    /// <summary>The parent <see cref="MGElement"/> that this <see cref="MGComponent{TElementType}"/> belongs to, or null if this <see cref="MGElement"/> is not a <see cref="MGComponent{TElementType}"/>.</summary>
    public MGElement ComponentParent
    {
        get => _componentParent;
        private set
        {
            if (_componentParent != value)
            {
                _componentParent = value;
                NotifyPropertyChanged(nameof(ComponentParent));
                NotifyPropertyChanged(nameof(IsComponent));
            }
        }
    }
    /// <summary>True if this <see cref="MGElement"/> is a <see cref="MGComponent{TElementType}"/> of its parent,
    /// such as the <see cref="MGCheckBox.ButtonComponent"/> of an <see cref="MGCheckBox"/>, or the <see cref="MGButton.BorderComponent"/> of an <see cref="MGButton"/></summary>
    public bool IsComponent => ComponentParent != null;

    protected List<MGComponentBase> Components { get; } = new();

    // Pre-computed component lists by category — updated in AddComponent, eliminates LINQ allocations in hot paths.
    private readonly List<MGElement> _componentsDrawBeforeBackground = new();
    private readonly List<MGElement> _componentsDrawBeforeSelf       = new();
    private readonly List<MGElement> _componentsDrawBeforeContents   = new();
    private readonly List<MGElement> _componentsDrawAfterContents    = new();
    private readonly List<MGElement> _componentsUpdateBeforeContents = new();
    private readonly List<MGElement> _componentsUpdateAfterContents  = new();

    private void RebuildComponentCaches()
    {
        _componentsDrawBeforeBackground.Clear();
        _componentsDrawBeforeSelf.Clear();
        _componentsDrawBeforeContents.Clear();
        _componentsDrawAfterContents.Clear();
        _componentsUpdateBeforeContents.Clear();
        _componentsUpdateAfterContents.Clear();
        foreach (var c in Components)
        {
            if (c.DrawBeforeBackground)
            {
                _componentsDrawBeforeBackground.Add(c.BaseElement);
            }

            if (c.DrawBeforeSelf)
            {
                _componentsDrawBeforeSelf.Add(c.BaseElement);
            }

            if (c.DrawBeforeContents)
            {
                _componentsDrawBeforeContents.Add(c.BaseElement);
            }

            if (c.DrawAfterContents)
            {
                _componentsDrawAfterContents.Add(c.BaseElement);
            }

            if (c.UpdateBeforeContents)
            {
                _componentsUpdateBeforeContents.Add(c.BaseElement);
            }

            if (c.UpdateAfterContents)
            {
                _componentsUpdateAfterContents.Add(c.BaseElement);
            }
        }
    }

    protected virtual void AddComponent(MGComponentBase Component)
    {
        Component.BaseElement.SetParent(this);
        Component.BaseElement.ComponentParent = this;
        Components.Add(Component);
        // Update cached category lists
        if (Component.DrawBeforeBackground)
        {
            _componentsDrawBeforeBackground.Add(Component.BaseElement);
        }

        if (Component.DrawBeforeSelf)
        {
            _componentsDrawBeforeSelf.Add(Component.BaseElement);
        }

        if (Component.DrawBeforeContents)
        {
            _componentsDrawBeforeContents.Add(Component.BaseElement);
        }

        if (Component.DrawAfterContents)
        {
            _componentsDrawAfterContents.Add(Component.BaseElement);
        }

        if (Component.UpdateBeforeContents)
        {
            _componentsUpdateBeforeContents.Add(Component.BaseElement);
        }

        if (Component.UpdateAfterContents)
        {
            _componentsUpdateAfterContents.Add(Component.BaseElement);
        }
    }

    protected virtual bool RemoveComponent(MGComponentBase Component)
    {
        if (Component == null || !Components.Remove(Component))
        {
            return false;
        }

        Component.BaseElement.ComponentParent = null;
        Component.BaseElement.SetParent(null);
        _componentsDrawBeforeBackground.Remove(Component.BaseElement);
        _componentsDrawBeforeSelf.Remove(Component.BaseElement);
        _componentsDrawBeforeContents.Remove(Component.BaseElement);
        _componentsDrawAfterContents.Remove(Component.BaseElement);
        _componentsUpdateBeforeContents.Remove(Component.BaseElement);
        _componentsUpdateAfterContents.Remove(Component.BaseElement);
        LayoutChanged(this, true);
        return true;
    }

    protected void EnsureComponentBinding<TElementType>(Func<MGComponent<TElementType>> GetComponent,
        Action<MGComponent<TElementType>> setComponent, TElementType element,
        Func<TElementType, MGComponent<TElementType>> createComponent)
        where TElementType : MGElement
    {
        var Component = GetComponent();

        if (element == null)
        {
            if (Component != null)
            {
                RemoveComponent(Component);
                setComponent(null);
            }
            return;
        }

        if (Component != null && ReferenceEquals(Component.Element, element))
        {
            return;
        }

        if (Component != null)
        {
            RemoveComponent(Component);
        }

        Component = createComponent(element);
        setComponent(Component);
        AddComponent(Component);
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string _name;
    /// <summary>Optional - can be null. If not null, the <see cref="SelfOrParentWindow"/> will index all child elements by their <see cref="Name"/>, so <see cref="Name"/>s must be unique.<para/>
    /// A name identifies at most one element of a window (ADR-0013): a second element claiming a name the window already indexes
    /// throws <see cref="MGDuplicateElementNameException"/>, whether the collision comes from a name declared twice in a document,
    /// from a template that applies one declared name to every element it generates, or from an assignment made here.</summary>
    public string Name
    {
        get => _name;
        set
        {
            if (_name != value)
            {
                var Previous = _name;
                _name = value;
                try
                {
                    NotifyPropertyChanged(nameof(Name));
                    OnNameChanged?.Invoke(this, new(Previous, Name));
                }
                catch
                {
                    //  A rename a listener refused -- the window's index rejecting a duplicate, for one -- must not leave this
                    //  element wearing the name it was denied: it would then answer to a name nothing resolves to, and would take
                    //  the real holder's index entry with it when removed from the tree.
                    _name = Previous;
                    throw;
                }
            }
        }
    }

    public event EventHandler<EventArgs<string>> OnNameChanged;

    #region Responsive
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool? _useResponsiveLayout;
    public bool? UseResponsiveLayout
    {
        get => _useResponsiveLayout;
        set
        {
            if (_useResponsiveLayout != value)
            {
                _useResponsiveLayout = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(UseResponsiveLayout));
                NotifyPropertyChanged(nameof(IsResponsiveLayoutEnabled));
            }
        }
    }

    public bool IsResponsiveLayoutEnabled => UseResponsiveLayout ?? Parent?.IsResponsiveLayoutEnabled ?? false;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _scaleSpacingWithResponsive = true;
    public bool ScaleSpacingWithResponsive
    {
        get => _scaleSpacingWithResponsive;
        set
        {
            if (_scaleSpacingWithResponsive != value)
            {
                _scaleSpacingWithResponsive = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(ScaleSpacingWithResponsive));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _scaleDimensionsWithResponsive = true;
    public bool ScaleDimensionsWithResponsive
    {
        get => _scaleDimensionsWithResponsive;
        set
        {
            if (_scaleDimensionsWithResponsive != value)
            {
                _scaleDimensionsWithResponsive = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(ScaleDimensionsWithResponsive));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private ResponsiveAnchor _responsiveAnchor;
    public ResponsiveAnchor ResponsiveAnchor
    {
        get => _responsiveAnchor;
        set
        {
            if (_responsiveAnchor != value)
            {
                _responsiveAnchor = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(ResponsiveAnchor));
            }
        }
    }

    protected float ResponsiveLayoutScaleFactor => IsResponsiveLayoutEnabled && ScaleDimensionsWithResponsive ? GetDesktop().ResponsiveMetrics.UIScaleFactor : 1.0f;
    protected float ResponsiveSpacingScaleFactor => IsResponsiveLayoutEnabled && ScaleSpacingWithResponsive ? GetDesktop().ResponsiveMetrics.UIScaleFactor : 1.0f;

    internal Thickness ResolvedMargin => ScaleSpacingWithResponsive ? UIResponsiveMath.ScaleThickness(_margin, ResponsiveSpacingScaleFactor) : _margin;
    internal Thickness ResolvedPadding => ScaleSpacingWithResponsive ? UIResponsiveMath.ScaleThickness(_padding, ResponsiveSpacingScaleFactor) : _padding;

    internal int? ResolvedMinWidth => ScaleDimensionsWithResponsive ? UIResponsiveMath.ScaleNullableInt(_minWidth, ResponsiveLayoutScaleFactor) : _minWidth;
    internal int? ResolvedMinHeight => ScaleDimensionsWithResponsive ? UIResponsiveMath.ScaleNullableInt(_minHeight, ResponsiveLayoutScaleFactor) : _minHeight;
    internal int? ResolvedMaxWidth => ScaleDimensionsWithResponsive ? UIResponsiveMath.ScaleNullableInt(_maxWidth, ResponsiveLayoutScaleFactor) : _maxWidth;
    internal int? ResolvedMaxHeight => ScaleDimensionsWithResponsive ? UIResponsiveMath.ScaleNullableInt(_maxHeight, ResponsiveLayoutScaleFactor) : _maxHeight;
    internal int? ResolvedPreferredWidth => ScaleDimensionsWithResponsive ? UIResponsiveMath.ScaleNullableInt(_preferredWidth, ResponsiveLayoutScaleFactor) : _preferredWidth;
    internal int? ResolvedPreferredHeight => ScaleDimensionsWithResponsive ? UIResponsiveMath.ScaleNullableInt(_preferredHeight, ResponsiveLayoutScaleFactor) : _preferredHeight;

    internal Thickness ResolveExternalSpacing(Thickness value)
        => IsResponsiveLayoutEnabled && ScaleSpacingWithResponsive ? UIResponsiveMath.ScaleThickness(value, ResponsiveSpacingScaleFactor) : value;

    /// <summary>Resolves a spacing value owned by this element (such as <c>MGStackPanel.Spacing</c>) through <see cref="ResponsiveSpacingScaleFactor"/>,
    /// using <see cref="UIResponsiveMath.ScaleSpacing(int, float)"/>.<br/>
    /// At scale factor 1.0 (outside a responsive subtree, or when <see cref="ScaleSpacingWithResponsive"/> is false), this is the identity
    /// function since <see cref="UIResponsiveMath.ScaleInt(int, float)"/> is a no-op at scale 1.0.</summary>
    internal int ResolveOwnedSpacing(int designSpacing)
        => UIResponsiveMath.ScaleSpacing(designSpacing, ResponsiveSpacingScaleFactor);

    /// <summary>Resolves a gridline margin owned by this element (such as <c>MGGrid.GridLineMargin</c>) through <see cref="ResponsiveSpacingScaleFactor"/>,
    /// using <see cref="UIResponsiveMath.ScaleGridLineMargin(int, int, int, float)"/>. <paramref name="resolvedSpacing"/> must already be the
    /// resolved (post-scaling) spacing for the same axis, since the returned margin is capped relative to it.<br/>
    /// At scale factor 1.0, this is the identity function: <c>ScaleInt(margin, 1) == margin</c>, and whenever the design-space gutter is
    /// positive, <c>min(margin, (spacing - 1) / 2) == margin</c> because <paramref name="resolvedSpacing"/> equals <paramref name="designSpacing"/>
    /// and the invariant <c>designSpacing - 2 * margin > 0</c> already guarantees <c>margin &lt;= (designSpacing - 1) / 2</c>.</summary>
    internal int ResolveOwnedGridLineMargin(int margin, int designSpacing, int resolvedSpacing)
        => UIResponsiveMath.ScaleGridLineMargin(margin, designSpacing, resolvedSpacing, ResponsiveSpacingScaleFactor);
    #endregion Responsive

    #region Resolved pilot properties (ADR-0005)
    /// <summary>Per-element store of resolved contributions for the pilot properties (Margin, Padding, MinHeight,
    /// and, on <see cref="MGBorder"/>, BorderBrush/BorderThickness). Lazily allocated on the first tagged write;
    /// null-safe on every read path so elements built without running field initializers (see
    /// <see cref="System.Runtime.Serialization.FormatterServices.GetUninitializedObject(Type)"/>) never throw.</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private UIResolvedPropertyStore _resolvedValues;

    private protected UIResolvedPropertyStore ResolvedValues => _resolvedValues ??= new();

    /// <summary>Number of (property, slot) entries allocated in this element's resolved value store, including
    /// entries that have since been emptied. Zero when the element never received a tagged pilot write.</summary>
    internal int ResolvedEntryCount => _resolvedValues?.EntryCount ?? 0;

    /// <summary>Reads the specific contribution of <paramref name="kind"/> for (<paramref name="property"/>, <paramref name="slot"/>)
    /// on this element's resolved value store, regardless of whether it is the current winner.</summary>
    internal bool TryGetResolvedContribution<T>(UIPilotProperty property, UIValueSlot slot, UIValueSourceKind kind, out UIResolvedValue<T> contribution)
    {
        if (_resolvedValues == null)
        {
            contribution = UIResolvedValue<T>.Unset();
            return false;
        }
        return _resolvedValues.TryGetContribution(property, slot, kind, out contribution);
    }

    /// <summary>Reads the current winning resolved value for (<paramref name="property"/>, <paramref name="slot"/>).
    /// For <see cref="UIPilotProperty.BorderBrush"/> and <see cref="UIPilotProperty.BorderThickness"/> on an element
    /// that is not itself an <see cref="MGBorder"/>, this delegates to <see cref="GetBorder"/> (false when there is none).</summary>
    internal virtual bool TryGetResolvedPilotValue<T>(UIPilotProperty property, UIValueSlot slot, out UIResolvedValue<T> value)
        => TryGetResolvedPilotValueCore(property, slot, null, out value);

    /// <summary>Reads the winner for (<paramref name="property"/>, <paramref name="slot"/>) that would apply if
    /// <paramref name="excluded"/>'s contribution did not exist -- used by a transition on a store-backed target to
    /// retarget to the value below its own <see cref="UIValueSourceKind.Animation"/> contribution. Exactly the same
    /// delegation and dormancy handling as <see cref="TryGetResolvedPilotValue{T}"/> (both call
    /// <see cref="TryGetResolvedPilotValueCore{T}"/>), so the two can never diverge. False (with <paramref name="value"/>
    /// left <c>default</c>) when nothing but <paramref name="excluded"/> is left, or when nothing was ever written.</summary>
    internal bool TryGetResolvedPilotValueExcluding<T>(UIPilotProperty property, UIValueSlot slot, UIValueSourceKind excluded, out T value)
    {
        if (TryGetResolvedPilotValueCore<T>(property, slot, excluded, out var resolved) && resolved.IsSet)
        {
            value = resolved.Value;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>Shared body of <see cref="TryGetResolvedPilotValue{T}"/> (<paramref name="excluded"/> null) and
    /// <see cref="TryGetResolvedPilotValueExcluding{T}"/> (<paramref name="excluded"/> set), so the two read paths
    /// cannot diverge.</summary>
    /// <summary>Reads the store winner for (<paramref name="property"/>, <paramref name="slot"/>) on <see cref="_resolvedValues"/>,
    /// or the winner excluding <paramref name="excluded"/>'s contribution when it is set; false when
    /// <see cref="_resolvedValues"/> is null. Shared by every store read inside <see cref="TryGetResolvedPilotValueCore{T}"/>
    /// and the two sub-slot dormancy helpers so a plain out-var ternary is never needed (definite assignment).</summary>
    private bool TryGetStoreWinner<T>(UIPilotProperty property, UIValueSlot slot, UIValueSourceKind? excluded, out UIResolvedValue<T> winner)
    {
        if (_resolvedValues == null)
        {
            winner = UIResolvedValue<T>.Unset();
            return false;
        }

        return excluded.HasValue
            ? _resolvedValues.TryGetWinnerExcluding(property, slot, excluded.Value, out winner)
            : _resolvedValues.TryGetWinner(property, slot, out winner);
    }

    private bool TryGetResolvedPilotValueCore<T>(UIPilotProperty property, UIValueSlot slot, UIValueSourceKind? excluded, out UIResolvedValue<T> value)
    {
        if ((property == UIPilotProperty.BorderBrush || property == UIPilotProperty.BorderThickness) && !(this is MGBorder))
        {
            var border = GetBorder();
            if (border == null)
            {
                value = UIResolvedValue<T>.Unset();
                return false;
            }
            return border.TryGetResolvedPilotValueCore(property, slot, excluded, out value);
        }

        // ADR-0005/S5: a Background sub-slot (Normal/Selected/Disabled/Focused/FocusedColor) can be dormant --
        // its contribution exists in the store but is not the physical value carried by the current container
        // (see ApplyBackgroundEffective's R2 re-application). In that case the container itself is the source
        // of truth, attributed to whichever source won the Whole slot.
        if (property == UIPilotProperty.Background && slot != UIValueSlot.Whole)
        {
            return TryGetResolvedBackgroundSubSlotValue(slot, excluded, out value);
        }

        // ADR-0005/S6: same dormancy rule as Background's R6, applied to the DefaultTextForeground container's
        // four Color? sub-slots (Normal/Selected/Disabled/Focused -- this container has no FocusedColor slot).
        if (property == UIPilotProperty.DefaultTextForeground && slot != UIValueSlot.Whole)
        {
            return TryGetResolvedDefaultTextForegroundSubSlotValue(slot, excluded, out value);
        }

        return TryGetStoreWinner(property, slot, excluded, out value);
    }

    /// <summary>Removes the contribution of <paramref name="kind"/> for (<paramref name="property"/>, <paramref name="slot"/>).
    /// When a lower-precedence contribution remains, it becomes the new effective value (with the pilot's usual
    /// notifications). When the entry becomes empty, the current CLR value is kept and no notification is raised,
    /// matching the fall-back documented in ADR-0005.</summary>
    internal virtual void ClearPilotSource(UIPilotProperty property, UIValueSlot slot, UIValueSourceKind kind)
    {
        switch (property)
        {
            case UIPilotProperty.Margin:
                if (ResolvedValues.Unset(property, slot, kind, EqualityComparer<Thickness>.Default, out var marginChanged, out var margin) && marginChanged)
                    ApplyMarginEffective(margin.Value);
                break;
            case UIPilotProperty.Padding:
                if (ResolvedValues.Unset(property, slot, kind, EqualityComparer<Thickness>.Default, out var paddingChanged, out var padding) && paddingChanged)
                    ApplyPaddingEffective(padding.Value);
                break;
            case UIPilotProperty.MinHeight:
                if (ResolvedValues.Unset(property, slot, kind, EqualityComparer<int?>.Default, out var minHeightChanged, out var minHeight) && minHeightChanged)
                    ApplyMinHeightEffective(minHeight.Value);
                break;
            case UIPilotProperty.BorderBrush:
            case UIPilotProperty.BorderThickness:
                if (GetBorder() is MGBorder border && !ReferenceEquals(border, this))
                    border.ClearPilotSource(property, slot, kind);
                break;
            case UIPilotProperty.Background:
                ClearBackgroundPilotSource(slot, kind);
                break;
            case UIPilotProperty.DefaultTextForeground:
                ClearDefaultTextForegroundPilotSource(slot, kind);
                break;
            default:
                break;
        }
    }

    /// <summary>Diagnostic read (ADR-0005/S9, base of backlog task 5): type-agnostic report of the current
    /// winner's <see cref="UIValueResolutionSource"/> for (<paramref name="property"/>, <paramref name="slot"/>),
    /// exactly what the typed <see cref="TryGetResolvedPilotValue{T}"/> would report for that pair (so
    /// <see cref="MGTextBlock"/>'s Inherited/Theme read-time fall-backs, the <see cref="GetBorder"/> delegation
    /// for BorderBrush/BorderThickness and the R6 dormancy rule for Background/DefaultTextForeground sub-slots
    /// are all honored -- this never duplicates that logic). False (and <paramref name="source"/> left
    /// <c>default</c>) when nothing is resolved, when (<paramref name="property"/>, <paramref name="slot"/>) is
    /// never written by the framework (e.g. <see cref="UIValueSlot.FocusedColor"/> for Foreground or
    /// DefaultTextForeground, or any sub-slot of a scalar pilot), or on an element built without running field
    /// initializers (<see cref="System.Runtime.Serialization.FormatterServices.GetUninitializedObject(Type)"/>,
    /// null store). Never throws.</summary>
    internal bool TryGetResolvedValueSource(UIPilotProperty property, UIValueSlot slot, out UIValueResolutionSource source)
    {
        bool found;
        switch (property)
        {
            case UIPilotProperty.Margin:
                if (slot != UIValueSlot.Whole) { source = default; return false; }
                found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<Thickness> margin);
                source = found ? margin.Source : default;
                return found;
            case UIPilotProperty.Padding:
                if (slot != UIValueSlot.Whole) { source = default; return false; }
                found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<Thickness> padding);
                source = found ? padding.Source : default;
                return found;
            case UIPilotProperty.MinHeight:
                if (slot != UIValueSlot.Whole) { source = default; return false; }
                found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<int?> minHeight);
                source = found ? minHeight.Source : default;
                return found;
            case UIPilotProperty.BorderBrush:
                if (slot != UIValueSlot.Whole) { source = default; return false; }
                found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<IBorderBrush> borderBrush);
                source = found ? borderBrush.Source : default;
                return found;
            case UIPilotProperty.BorderThickness:
                if (slot != UIValueSlot.Whole) { source = default; return false; }
                found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<Thickness> borderThickness);
                source = found ? borderThickness.Source : default;
                return found;
            case UIPilotProperty.Background:
                if (slot == UIValueSlot.Whole)
                {
                    found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<VisualStateFillBrush> backgroundWhole);
                    source = found ? backgroundWhole.Source : default;
                    return found;
                }
                if (slot == UIValueSlot.FocusedColor)
                {
                    found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<Color?> backgroundFocusedColor);
                    source = found ? backgroundFocusedColor.Source : default;
                    return found;
                }
                found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<IFillBrush> backgroundSlot);
                source = found ? backgroundSlot.Source : default;
                return found;
            case UIPilotProperty.Foreground:
                if (slot == UIValueSlot.FocusedColor)
                {
                    source = default;
                    return false;
                }
                if (slot == UIValueSlot.Whole)
                {
                    found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<VisualStateSetting<Color?>> foregroundWhole);
                    source = found ? foregroundWhole.Source : default;
                    return found;
                }
                found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<Color?> foregroundSlot);
                source = found ? foregroundSlot.Source : default;
                return found;
            case UIPilotProperty.DefaultTextForeground:
                if (slot == UIValueSlot.FocusedColor)
                {
                    source = default;
                    return false;
                }
                if (slot == UIValueSlot.Whole)
                {
                    found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<VisualStateSetting<Color?>> defaultForegroundWhole);
                    source = found ? defaultForegroundWhole.Source : default;
                    return found;
                }
                found = TryGetResolvedPilotValue(property, slot, out UIResolvedValue<Color?> defaultForegroundSlot);
                source = found ? defaultForegroundSlot.Source : default;
                return found;
            default:
                source = default;
                return false;
        }
    }

    /// <summary>Diagnostic read (ADR-0005/S9): raw store contents for (<paramref name="property"/>, <paramref name="slot"/>)
    /// for tooling, highest precedence first, WITHOUT any read-time fall-back (no Inherited/Theme synthesis, no
    /// R6 dormancy substitution) -- unlike <see cref="TryGetResolvedValueSource"/>, this is exactly what the
    /// store holds. For BorderBrush/BorderThickness on an element that is not itself an <see cref="MGBorder"/>,
    /// delegates to <see cref="GetBorder"/> like <see cref="TryGetResolvedPilotValue{T}"/> does (an empty list
    /// when there is no border). Returns a shared empty list (no allocation) for a null store or a
    /// never-written/emptied entry. Never throws.</summary>
    internal IReadOnlyList<UIResolvedContribution> EnumerateResolvedContributions(UIPilotProperty property, UIValueSlot slot)
    {
        if ((property == UIPilotProperty.BorderBrush || property == UIPilotProperty.BorderThickness) && !(this is MGBorder))
        {
            var border = GetBorder();
            return border == null ? Array.Empty<UIResolvedContribution>() : border.EnumerateResolvedContributions(property, slot);
        }

        if (_resolvedValues == null)
            return Array.Empty<UIResolvedContribution>();

        return _resolvedValues.EnumerateContributions(property, slot);
    }

    /// <summary>Delegates a tagged <see cref="UIPilotProperty.BorderBrush"/> write to <see cref="GetBorder"/>, a no-op
    /// when this element has no border. Framework code configuring a composite's inner border should call this
    /// instead of the public <see cref="MGBorder.BorderBrush"/> facade, which stays the application's <c>LocalValue</c>
    /// entry point.</summary>
    internal void SetBorderBrushTagged(IBorderBrush value, UIValueResolutionSource source) => GetBorder()?.SetBorderBrush(value, source);

    /// <summary>Delegates a tagged <see cref="UIPilotProperty.BorderThickness"/> write to <see cref="GetBorder"/>, a
    /// no-op when this element has no border. See <see cref="SetBorderBrushTagged"/>.</summary>
    internal void SetBorderThicknessTagged(Thickness value, UIValueResolutionSource source) => GetBorder()?.SetBorderThickness(value, source);

    /// <summary>Backlog task 10: the styles resolved by the XAML parse for the definition that created this element, null for an element not created
    /// from a XAML definition processed for styles. See <see cref="RefreshStyles"/>.</summary>
    internal XAML.ElementStyleScope StyleScope { get; set; }

    /// <summary>Backlog task 10: the properties whose style contribution the last <see cref="RefreshStyles"/> wrote on this element, null before the
    /// first refresh (the properties styled by the parse, <see cref="XAML.ElementStyleScope.StyledPropertyNames"/>, apply until then).</summary>
    internal HashSet<string> RefreshedStyleProperties { get; set; }

    /// <summary>The transition paths this element's <see cref="Transitions"/> holds under a style's provenance after the last
    /// <see cref="RefreshStyles"/>, null before the first refresh. Diagnostics only; mirrors <see cref="RefreshedStyleProperties"/>.</summary>
    internal IReadOnlyCollection<string> RefreshedStyleTransitionPaths { get; set; }

    /// <summary>The visual state names this element's <see cref="VisualStates"/> holds under a style's provenance after the last
    /// <see cref="RefreshStyles"/>, null before the first refresh. Diagnostics only; mirrors <see cref="RefreshedStyleProperties"/>.</summary>
    internal IReadOnlyCollection<string> RefreshedStyleVisualStateNames { get; set; }

    /// <summary>Re-applies the implicit and named styles to this element and its visual subtree without reparsing the XAML: a style added to, replaced in
    /// or removed from a resource scope (<see cref="MGResources.AddImplicitStyle"/>, <see cref="MGResources.AddStyle"/>, <see cref="MGResources.RemoveStyle"/>,
    /// including a scope created by <see cref="EnsureResourceScope"/>) reaches the elements created from XAML, resolved against their current resource
    /// scopes with the order and the scoping of the parse (inline styles, <c>InheritsParentStyles</c>, <c>IsStyleable</c>, style names).<para/>
    /// Only the properties tracked by the resolved value store are refreshed: margin, padding, minimum height, backgrounds, text foregrounds, border brush
    /// and thickness. A local value, a binding, a XAML attribute or a template value keeps outranking the style, a property that no style sets any more
    /// gives its style value up, and the layout is invalidated only when an effective layout value changes. Other setters are left untouched and
    /// reported in <see cref="UIStyleRefreshResult.Skipped"/>.<para/>
    /// The style-owned transitions and named visual states of a styleable element (provenance <see cref="Styling.UIValueSourceKind.ImplicitStyle"/>/
    /// <see cref="Styling.UIValueSourceKind.ExplicitStyle"/>) are re-transferred the same way: a new style transition or state is added, a changed one is
    /// replaced (a replaced current state re-applies its new setters at once; a replaced running transition stops, keeping its current value, like any
    /// other <see cref="Animation.UITransitionCollection.Add"/>), and one no style sets any more is removed (a removed transition keeps the in-flight
    /// value; a removed current state restores its base at once). The element's own <c>&lt;Element.Transitions&gt;</c>/<c>&lt;Element.VisualStates&gt;</c>
    /// and anything added directly by code (null provenance) are never touched. Two refreshes without change touch nothing and never restart a running
    /// transition. The cost is bounded to this subtree.</summary>
    public UIStyleRefreshResult RefreshStyles() => XAML.ElementStyleRefresher.Refresh(this);

    #region Background container pilot (ADR-0005/S5)
    /// <summary>True while a tagged Background sub-slot write (<see cref="SetBackgroundSlot"/>/<see cref="SetBackgroundFocusedColor"/>)
    /// is physically writing <see cref="_backgroundBrush"/>'s sub-field, so <see cref="HandleBackgroundBrushContainerPropertyChanged"/>
    /// (subscribed to every container this element holds) ignores that change instead of re-recording it as a
    /// <c>LocalValue</c> contribution.</summary>
    private bool _suppressBackgroundContainerNotify;

    /// <summary>Tagged write of <see cref="BackgroundBrush"/> (ADR-0005): records <paramref name="source"/>'s Whole-slot
    /// contribution (reference equality, matching the container's lack of value equality) and, if it becomes the
    /// winner, swaps the physical container via <see cref="ApplyBackgroundEffective"/>.<para/>
    /// R1: a Whole write first drops every sub-slot contribution recorded at the exact same precedence as
    /// <paramref name="source"/> -- the incoming container replaces whatever sub-field edits were layered at that
    /// same level, matching the pre-ADR-0005 behavior where assigning a new <see cref="VisualStateFillBrush"/>
    /// wiped out previously assigned sub-fields. Contributions at other precedences are preserved (dormant or
    /// still effective, per <see cref="ApplyBackgroundEffective"/>'s R2 re-application).</summary>
    internal void SetBackground(VisualStateFillBrush value, UIValueResolutionSource source)
    {
        UnsetBackgroundSubSlotsAtPrecedence(source.Precedence);

        ResolvedValues.Set(UIPilotProperty.Background, UIValueSlot.Whole, value, source, System.Collections.Generic.ReferenceEqualityComparer.Instance, out var effectiveChanged, out UIResolvedValue<VisualStateFillBrush> effective);
        if (effectiveChanged)
            ApplyBackgroundEffective(effective.Value);
    }

    /// <summary>Tagged write of one <see cref="VisualStateFillBrush"/> brush sub-slot (<see cref="UIValueSlot.Normal"/>,
    /// <see cref="UIValueSlot.Selected"/>, <see cref="UIValueSlot.Disabled"/> or <see cref="UIValueSlot.Focused"/>) (R3):
    /// records the contribution, then -- only if the WINNER actually changed (<paramref name="value"/> is now the
    /// applicable value where it was not before) AND its precedence is at least the current Whole winner's precedence
    /// -- writes the sub-field on the container this element currently holds, under
    /// <see cref="_suppressBackgroundContainerNotify"/>. A contribution below the container's own precedence is
    /// recorded but stays dormant (see <see cref="TryGetResolvedBackgroundSubSlotValue{T}"/>).<para/>
    /// Gating on <c>effectiveChanged</c> rather than "this call's own kind is the winner" matters
    /// once a kind's precedence can vary (<see cref="UIValueSourceKind.VisualState"/>, plain vs
    /// <see cref="UIValuePrecedence.VisualStateOverride"/>): a state leaving an overriding precedence for the plain one
    /// on the same path replaces its OWN contribution via <see cref="UIResolvedPropertyStore.Set{T}"/>, which can hand
    /// the win to a DIFFERENT, already-recorded kind (e.g. a local value shadowed under the override) -- that change
    /// must still reach the physical field even though the writer's own kind is not the new winner.<para/>
    /// <c>effectiveChanged</c> alone is NOT a strict superset of the old kind-match gate -- when the
    /// current winner rewrites its own, value-equal, contribution (e.g. a settled animation or a re-applied state
    /// writing the same colour again), <c>effectiveChanged</c> is false and a stale value written earlier by an
    /// untagged facade call to this same sub-slot (at a lower precedence, recorded but never physically applied)
    /// stays on the physical field. The OR re-adds the old gate as a fallback so the winner always gets to re-sync
    /// the physical field to its own current value even when that value did not just change.</summary>
    internal void SetBackgroundSlot(UIValueSlot slot, IFillBrush value, UIValueResolutionSource source)
    {
        ValidateBackgroundBrushSlot(slot);

        ResolvedValues.Set(UIPilotProperty.Background, slot, value, source, System.Collections.Generic.ReferenceEqualityComparer.Instance, out var effectiveChanged, out UIResolvedValue<IFillBrush> effective);
        if ((effectiveChanged || effective.Source.Kind == source.Kind) && IsBackgroundSubSlotApplicable(effective.Source.Precedence))
            ApplyBackgroundBrushSlotPhysical(slot, effective.Value);
    }

    /// <summary>Tagged write of the container's <see cref="UIValueSlot.FocusedColor"/> sub-slot. See <see cref="SetBackgroundSlot"/>
    /// (gated on <c>effectiveChanged || effective.Source.Kind == source.Kind</c>, not <c>effectiveChanged</c> alone).</summary>
    internal void SetBackgroundFocusedColor(Color? value, UIValueResolutionSource source)
    {
        ResolvedValues.Set(UIPilotProperty.Background, UIValueSlot.FocusedColor, value, source, EqualityComparer<Color?>.Default, out var effectiveChanged, out var effective);
        if ((effectiveChanged || effective.Source.Kind == source.Kind) && IsBackgroundSubSlotApplicable(effective.Source.Precedence))
            ApplyBackgroundFocusedColorPhysical(effective.Value);
    }

    /// <summary>Tagged write of all four brush sub-slots (<see cref="VisualStateSetting{TDataType}.SetAll"/>'s pilot
    /// equivalent), one <see cref="SetBackgroundSlot"/> call per slot.</summary>
    internal void SetBackgroundAll(IFillBrush value, UIValueResolutionSource source)
    {
        SetBackgroundSlot(UIValueSlot.Normal, value, source);
        SetBackgroundSlot(UIValueSlot.Selected, value, source);
        SetBackgroundSlot(UIValueSlot.Disabled, value, source);
        SetBackgroundSlot(UIValueSlot.Focused, value, source);
    }

    private static void ValidateBackgroundBrushSlot(UIValueSlot slot)
    {
        if (slot != UIValueSlot.Normal && slot != UIValueSlot.Selected && slot != UIValueSlot.Disabled && slot != UIValueSlot.Focused)
            throw new ArgumentOutOfRangeException(nameof(slot), slot, $"{nameof(SetBackgroundSlot)} only accepts {UIValueSlot.Normal}, {UIValueSlot.Selected}, {UIValueSlot.Disabled}, or {UIValueSlot.Focused}.");
    }

    /// <summary>R1: removes every Background sub-slot contribution (all five sub-slots) whose precedence equals
    /// <paramref name="precedence"/>, immediately before a same-precedence Whole write replaces the container that
    /// held them. No physical write happens here: the physical sub-fields belong to the container being replaced,
    /// which <see cref="ApplyBackgroundEffective"/> is about to discard (or, if the Whole write was not the winner,
    /// to a container that keeps its own unrelated physical values).</summary>
    private void UnsetBackgroundSubSlotsAtPrecedence(UIValuePrecedence precedence)
    {
        if (_resolvedValues == null)
            return;

        UnsetBackgroundBrushSlotAtPrecedence(UIValueSlot.Normal, precedence);
        UnsetBackgroundBrushSlotAtPrecedence(UIValueSlot.Selected, precedence);
        UnsetBackgroundBrushSlotAtPrecedence(UIValueSlot.Disabled, precedence);
        UnsetBackgroundBrushSlotAtPrecedence(UIValueSlot.Focused, precedence);

        foreach (var kind in _resolvedValues.Contributions(UIPilotProperty.Background, UIValueSlot.FocusedColor).ToArray())
        {
            if (_resolvedValues.TryGetContribution<Color?>(UIPilotProperty.Background, UIValueSlot.FocusedColor, kind, out var contribution) && contribution.Source.Precedence == precedence)
                _resolvedValues.Unset<Color?>(UIPilotProperty.Background, UIValueSlot.FocusedColor, kind, EqualityComparer<Color?>.Default, out _, out _);
        }
    }

    private void UnsetBackgroundBrushSlotAtPrecedence(UIValueSlot slot, UIValuePrecedence precedence)
    {
        foreach (var kind in _resolvedValues.Contributions(UIPilotProperty.Background, slot).ToArray())
        {
            if (_resolvedValues.TryGetContribution<IFillBrush>(UIPilotProperty.Background, slot, kind, out var contribution) && contribution.Source.Precedence == precedence)
                _resolvedValues.Unset<IFillBrush>(UIPilotProperty.Background, slot, kind, System.Collections.Generic.ReferenceEqualityComparer.Instance, out _, out _);
        }
    }

    /// <summary>R4: clears the contribution of <paramref name="kind"/> for one Background sub-slot. When the
    /// remaining winner changes and is applicable (its precedence is at least the current Whole winner's), it is
    /// written to the container's physical sub-field; when the entry becomes empty, the physical value is kept
    /// and no notification is raised (the store's own fall-back, see <see cref="UIResolvedPropertyStore.Unset{T}"/>).</summary>
    private void ClearBackgroundPilotSource(UIValueSlot slot, UIValueSourceKind kind)
    {
        switch (slot)
        {
            case UIValueSlot.Whole:
                if (ResolvedValues.Unset(UIPilotProperty.Background, slot, kind, System.Collections.Generic.ReferenceEqualityComparer.Instance, out var backgroundChanged, out UIResolvedValue<VisualStateFillBrush> background) && backgroundChanged)
                    ApplyBackgroundEffective(background.Value);
                break;
            case UIValueSlot.Normal:
            case UIValueSlot.Selected:
            case UIValueSlot.Disabled:
            case UIValueSlot.Focused:
                if (ResolvedValues.Unset(UIPilotProperty.Background, slot, kind, System.Collections.Generic.ReferenceEqualityComparer.Instance, out var slotChanged, out UIResolvedValue<IFillBrush> slotValue)
                    && slotChanged && slotValue.IsSet && IsBackgroundSubSlotApplicable(slotValue.Source.Precedence))
                {
                    ApplyBackgroundBrushSlotPhysical(slot, slotValue.Value);
                }
                break;
            case UIValueSlot.FocusedColor:
                if (ResolvedValues.Unset(UIPilotProperty.Background, slot, kind, EqualityComparer<Color?>.Default, out var colorChanged, out var colorValue)
                    && colorChanged && colorValue.IsSet && IsBackgroundSubSlotApplicable(colorValue.Source.Precedence))
                {
                    ApplyBackgroundFocusedColorPhysical(colorValue.Value);
                }
                break;
        }
    }

    /// <summary>The body of the pre-ADR-0005 <see cref="BackgroundBrush"/> setter (reference-equality guard,
    /// assignment, three notifications), plus (R2) subscription management -- unsubscribes from the previous
    /// container's <see cref="INotifyPropertyChanged.PropertyChanged"/>, swaps <see cref="_backgroundBrush"/>,
    /// subscribes to the new container -- and, once the notifications are raised, re-applies every sub-slot whose
    /// winner is applicable (precedence at least the new Whole winner's) onto the new container, under
    /// <see cref="_suppressBackgroundContainerNotify"/>. Only called when the Whole winner actually changes (from
    /// <see cref="SetBackground"/> or <see cref="ClearBackgroundPilotSource"/>), so every call here is a genuine
    /// container swap.</summary>
    private void ApplyBackgroundEffective(VisualStateFillBrush value)
    {
        if (_backgroundBrush != value)
        {
            if (_backgroundBrush != null)
                _backgroundBrush.PropertyChanged -= HandleBackgroundBrushContainerPropertyChanged;

            _backgroundBrush = value;

            if (_backgroundBrush != null)
                _backgroundBrush.PropertyChanged += HandleBackgroundBrushContainerPropertyChanged;

            NotifyPropertyChanged(nameof(BackgroundBrush));
            NotifyPropertyChanged(nameof(BackgroundUnderlay));
            NotifyPropertyChanged(nameof(BackgroundOverlay));

            ReapplyBackgroundSubSlots();
            OnBackgroundBrushContainerReplaced();
        }
    }

    /// <summary>Invoked at the end of <see cref="ApplyBackgroundEffective"/>, every time the whole
    /// <see cref="BackgroundBrush"/> container is actually replaced by a new <see cref="VisualStateFillBrush"/> instance --
    /// whether through the public <see cref="BackgroundBrush"/> setter, <see cref="SetBackground"/>, or
    /// <see cref="ClearBackgroundPilotSource"/> (so this also covers a whole-brush write made by a different owner, e.g.
    /// <c>MGExpander.ExpanderButtonBackgroundBrush</c>'s setter or a pilot/style resolver assigning the whole container).<para/>
    /// <see cref="ReapplyBackgroundSubSlots"/> already re-applies every tracked Normal/Selected/Disabled/Focused/FocusedColor
    /// sub-slot onto the new container because those are recorded in <see cref="ResolvedValues"/>; a value tracked OUTSIDE
    /// that store (such as <see cref="MGToggleButton"/>'s <see cref="VisualStateBrush{TDataType}.CheckedValue"/> slot, which
    /// is not a <see cref="UIValueSlot"/> and is written directly onto the container instance) is NOT covered by that
    /// re-application and would otherwise be silently dropped by any whole-container swap this hook does not know about
    /// in advance. The default implementation does nothing; only <see cref="MGToggleButton"/> overrides it.</summary>
    protected virtual void OnBackgroundBrushContainerReplaced() { }

    /// <summary>R2's re-application: for each Background sub-slot, if its winner is applicable (precedence at
    /// least the current Whole winner's), writes it onto <see cref="_backgroundBrush"/>'s matching sub-field,
    /// under <see cref="_suppressBackgroundContainerNotify"/> so the write is not mistaken for an application
    /// edit by <see cref="HandleBackgroundBrushContainerPropertyChanged"/>. A sub-slot whose winner is not
    /// applicable (lower precedence than the container itself) is left untouched: it stays dormant, carrying
    /// whatever physical value the new container was constructed with.</summary>
    private void ReapplyBackgroundSubSlots()
    {
        if (_resolvedValues == null || _backgroundBrush == null)
            return;

        if (!_resolvedValues.TryGetWinner<VisualStateFillBrush>(UIPilotProperty.Background, UIValueSlot.Whole, out var whole) || !whole.IsSet)
            return;

        var effectivePrecedence = whole.Source.Precedence;

        _suppressBackgroundContainerNotify = true;
        try
        {
            if (_resolvedValues.TryGetWinner<IFillBrush>(UIPilotProperty.Background, UIValueSlot.Normal, out var normal) && normal.IsSet && normal.Source.Precedence >= effectivePrecedence)
            {
                PromoteSwappedContainerValueBelowRunningAnimation(UIValueSlot.Normal, normal, whole.Source);
                _backgroundBrush.NormalValue = normal.Value;
            }
            if (_resolvedValues.TryGetWinner<IFillBrush>(UIPilotProperty.Background, UIValueSlot.Selected, out var selected) && selected.IsSet && selected.Source.Precedence >= effectivePrecedence)
            {
                PromoteSwappedContainerValueBelowRunningAnimation(UIValueSlot.Selected, selected, whole.Source);
                _backgroundBrush.SelectedValue = selected.Value;
            }
            if (_resolvedValues.TryGetWinner<IFillBrush>(UIPilotProperty.Background, UIValueSlot.Disabled, out var disabled) && disabled.IsSet && disabled.Source.Precedence >= effectivePrecedence)
            {
                PromoteSwappedContainerValueBelowRunningAnimation(UIValueSlot.Disabled, disabled, whole.Source);
                _backgroundBrush.DisabledValue = disabled.Value;
            }
            if (_resolvedValues.TryGetWinner<IFillBrush>(UIPilotProperty.Background, UIValueSlot.Focused, out var focused) && focused.IsSet && focused.Source.Precedence >= effectivePrecedence)
            {
                PromoteSwappedContainerValueBelowRunningAnimation(UIValueSlot.Focused, focused, whole.Source);
                _backgroundBrush.FocusedValue = focused.Value;
            }
            if (_resolvedValues.TryGetWinner<Color?>(UIPilotProperty.Background, UIValueSlot.FocusedColor, out var focusedColor) && focusedColor.IsSet && focusedColor.Source.Precedence >= effectivePrecedence)
                _backgroundBrush.FocusedColor = focusedColor.Value;
        }
        finally
        {
            _suppressBackgroundContainerNotify = false;
        }
    }

    /// <summary>ADR-0009: a whole-container swap (theme change) while a run's clone still wins a sub-slot would otherwise silently
    /// discard the SWAPPED-IN container's own construction-time value for that slot -- <see cref="ReapplyBackgroundSubSlots"/> is about to
    /// overwrite it with the clone a few lines below this call, and nothing else ever reads it. When the sub-slot is still dormant (no
    /// contribution recorded besides the run's own <see cref="UIValueSourceKind.Animation"/> one), this records that about-to-be-discarded
    /// value as an explicit contribution under the new container's own <paramref name="wholeSource"/> -- exactly the attribution the
    /// dormant physical-fallback read (<see cref="TryGetResolvedBackgroundSubSlotValue{T}"/>) already reports for it, just made durable so
    /// the run's own end (<see cref="Animation.IUIBrushAnimationTarget{T}.EndAnimatedValue"/>, which re-reads "the value below the
    /// animation" at that point) can still recover it once the animation contribution above it is gone -- letting the run end on the NEW
    /// theme's base rather than the one it started on. A no-op when the sub-slot already carries an explicit non-animation contribution
    /// (a local write or a named state already tracks its own base; the swapped container's construction value is irrelevant there) or when
    /// the winner is not the run's own contribution (nothing about to be silently discarded).</summary>
    private void PromoteSwappedContainerValueBelowRunningAnimation(UIValueSlot slot, UIResolvedValue<IFillBrush> winner, UIValueResolutionSource wholeSource)
    {
        if (winner.Source.Kind != UIValueSourceKind.Animation || _backgroundBrush == null)
            return;

        foreach (var kind in _resolvedValues.Contributions(UIPilotProperty.Background, slot))
        {
            if (kind != UIValueSourceKind.Animation)
            {
                return;
            }
        }

        IFillBrush current = slot switch
        {
            UIValueSlot.Normal => _backgroundBrush.NormalValue,
            UIValueSlot.Selected => _backgroundBrush.SelectedValue,
            UIValueSlot.Disabled => _backgroundBrush.DisabledValue,
            UIValueSlot.Focused => _backgroundBrush.FocusedValue,
            _ => null,
        };

        if (current == null || ReferenceEquals(current, winner.Value))
        {
            return;
        }

        ResolvedValues.Set<IFillBrush>(UIPilotProperty.Background, slot, current, wholeSource, System.Collections.Generic.ReferenceEqualityComparer.Instance, out _, out _);
    }

    private void ApplyBackgroundBrushSlotPhysical(UIValueSlot slot, IFillBrush value)
    {
        if (_backgroundBrush == null)
            return;

        _suppressBackgroundContainerNotify = true;
        try
        {
            switch (slot)
            {
                case UIValueSlot.Normal: _backgroundBrush.NormalValue = value; break;
                case UIValueSlot.Selected: _backgroundBrush.SelectedValue = value; break;
                case UIValueSlot.Disabled: _backgroundBrush.DisabledValue = value; break;
                case UIValueSlot.Focused: _backgroundBrush.FocusedValue = value; break;
            }
        }
        finally
        {
            _suppressBackgroundContainerNotify = false;
        }
    }

    private void ApplyBackgroundFocusedColorPhysical(Color? value)
    {
        if (_backgroundBrush == null)
            return;

        _suppressBackgroundContainerNotify = true;
        try { _backgroundBrush.FocusedColor = value; }
        finally { _suppressBackgroundContainerNotify = false; }
    }

    /// <summary>True when a Background sub-slot contribution at <paramref name="precedence"/> would be the
    /// physical value of the container this element currently holds -- i.e. there is no Whole winner yet
    /// (nothing to be dormant under), or the sub-slot's precedence is at least the Whole winner's.</summary>
    private bool IsBackgroundSubSlotApplicable(UIValuePrecedence precedence)
        => !TryGetBackgroundEffectivePrecedence(out var effective) || precedence >= effective;

    private bool TryGetBackgroundEffectivePrecedence(out UIValuePrecedence precedence)
    {
        if (_resolvedValues != null && _resolvedValues.TryGetWinner<VisualStateFillBrush>(UIPilotProperty.Background, UIValueSlot.Whole, out var whole) && whole.IsSet)
        {
            precedence = whole.Source.Precedence;
            return true;
        }

        precedence = default;
        return false;
    }

    /// <summary>R6: reads a Background sub-slot for diagnostics. If the sub-slot's own winner is applicable
    /// (precedence at least the current Whole winner's), returns it directly -- it is also the physical value.
    /// Otherwise, when this element holds a container and the store has a Whole winner, returns the container's
    /// current physical sub-field value, attributed to the Whole winner's source (the container itself carries
    /// the value in that case). Returns false when neither is available. <paramref name="excluded"/> reads
    /// both the sub-slot's own winner and the Whole winner as if that kind's contribution did not exist -- and
    /// skips the physical fallback entirely when the sub-slot still carries a recorded contribution
    /// of the excluded kind: the physical field is that contribution's own doing (e.g. a running transition's
    /// in-flight write), not the container's construction-time value, so it must not be surfaced as "below" it.</summary>
    private bool TryGetResolvedBackgroundSubSlotValue<T>(UIValueSlot slot, UIValueSourceKind? excluded, out UIResolvedValue<T> value)
    {
        if (TryGetStoreWinner<T>(UIPilotProperty.Background, slot, excluded, out var winner)
            && winner.IsSet && IsBackgroundSubSlotApplicable(winner.Source.Precedence))
        {
            value = winner;
            return true;
        }

        if (_backgroundBrush != null
            && !(excluded.HasValue && TryGetResolvedContribution<T>(UIPilotProperty.Background, slot, excluded.Value, out _))
            && TryGetStoreWinner<VisualStateFillBrush>(UIPilotProperty.Background, UIValueSlot.Whole, excluded, out var whole) && whole.IsSet)
        {
            object physical = slot switch
            {
                UIValueSlot.Normal => _backgroundBrush.NormalValue,
                UIValueSlot.Selected => _backgroundBrush.SelectedValue,
                UIValueSlot.Disabled => _backgroundBrush.DisabledValue,
                UIValueSlot.Focused => _backgroundBrush.FocusedValue,
                UIValueSlot.FocusedColor => _backgroundBrush.FocusedColor,
                _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null),
            };
            value = new UIResolvedValue<T>((T)physical, whole.Source);
            return true;
        }

        value = UIResolvedValue<T>.Unset();
        return false;
    }

    /// <summary>Handles a non-tagged write to the container this element currently holds (e.g. application code
    /// doing <c>element.BackgroundBrush.NormalValue = x</c>) (R5): while <see cref="_suppressBackgroundContainerNotify"/>
    /// is set, ignores the notification (it originated from a tagged write that already recorded its own
    /// contribution). Otherwise, for the four brush sub-slots and <see cref="VisualStateFillBrush.FocusedColor"/>,
    /// records a <see cref="UIValueResolutionSource.LocalValue"/> contribution equal to the sub-field's current
    /// value, without writing anything back (the value is already physically in place). Other property names are
    /// ignored. Documented limitation: a container instance shared between several elements is recorded
    /// independently by each holder that subscribes to it.</summary>
    private void HandleBackgroundBrushContainerPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (_suppressBackgroundContainerNotify || _backgroundBrush == null)
            return;

        switch (e.PropertyName)
        {
            case nameof(VisualStateFillBrush.NormalValue):
                ResolvedValues.Set<IFillBrush>(UIPilotProperty.Background, UIValueSlot.Normal, _backgroundBrush.NormalValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), System.Collections.Generic.ReferenceEqualityComparer.Instance, out _, out _);
                break;
            case nameof(VisualStateFillBrush.SelectedValue):
                ResolvedValues.Set<IFillBrush>(UIPilotProperty.Background, UIValueSlot.Selected, _backgroundBrush.SelectedValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), System.Collections.Generic.ReferenceEqualityComparer.Instance, out _, out _);
                break;
            case nameof(VisualStateFillBrush.DisabledValue):
                ResolvedValues.Set<IFillBrush>(UIPilotProperty.Background, UIValueSlot.Disabled, _backgroundBrush.DisabledValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), System.Collections.Generic.ReferenceEqualityComparer.Instance, out _, out _);
                break;
            case nameof(VisualStateFillBrush.FocusedValue):
                ResolvedValues.Set<IFillBrush>(UIPilotProperty.Background, UIValueSlot.Focused, _backgroundBrush.FocusedValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), System.Collections.Generic.ReferenceEqualityComparer.Instance, out _, out _);
                break;
            case nameof(VisualStateFillBrush.FocusedColor):
                ResolvedValues.Set(UIPilotProperty.Background, UIValueSlot.FocusedColor, _backgroundBrush.FocusedColor, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), EqualityComparer<Color?>.Default, out _, out _);
                break;
            default:
                break;
        }
    }
    #endregion Background container pilot (ADR-0005/S5)

    #region DefaultTextForeground container pilot (ADR-0005/S6)
    /// <summary>True while a tagged <see cref="DefaultTextForeground"/> sub-slot write (<see cref="SetDefaultTextForegroundSlot"/>)
    /// is physically writing <see cref="_defaultTextForeground"/>'s sub-field, so
    /// <see cref="HandleDefaultTextForegroundContainerPropertyChanged"/> (subscribed to every container this
    /// element holds) ignores that change instead of re-recording it as a <c>LocalValue</c> contribution. Same
    /// role as <see cref="_suppressBackgroundContainerNotify"/>, mirrored for this second container pilot.</summary>
    private bool _suppressDefaultTextForegroundContainerNotify;

    /// <summary>Tagged write of <see cref="DefaultTextForeground"/> (ADR-0005/S6): records <paramref name="source"/>'s
    /// Whole-slot contribution (reference equality, matching the container's lack of value equality) and, if it
    /// becomes the winner, swaps the physical container via <see cref="ApplyDefaultTextForegroundEffective"/>.<para/>
    /// R1: a Whole write first drops every sub-slot contribution recorded at the exact same precedence as
    /// <paramref name="source"/>. See <see cref="SetBackground"/> for the full rationale -- this mirrors it exactly
    /// for the <see cref="VisualStateSetting{TDataType}"/> of <see cref="Color"/>? container.</summary>
    internal void SetDefaultTextForeground(VisualStateSetting<Color?> value, UIValueResolutionSource source)
    {
        UnsetDefaultTextForegroundSubSlotsAtPrecedence(source.Precedence);

        ResolvedValues.Set(UIPilotProperty.DefaultTextForeground, UIValueSlot.Whole, value, source, System.Collections.Generic.ReferenceEqualityComparer.Instance, out var effectiveChanged, out UIResolvedValue<VisualStateSetting<Color?>> effective);
        if (effectiveChanged)
            ApplyDefaultTextForegroundEffective(effective.Value);
    }

    /// <summary>Tagged write of one <see cref="Color"/>? sub-slot (<see cref="UIValueSlot.Normal"/>,
    /// <see cref="UIValueSlot.Selected"/>, <see cref="UIValueSlot.Disabled"/> or <see cref="UIValueSlot.Focused"/>) (R3).
    /// See <see cref="SetBackgroundSlot"/> -- this container has no <see cref="UIValueSlot.FocusedColor"/> sub-slot
    /// (gated on <c>effectiveChanged || effective.Source.Kind == source.Kind</c>, not <c>effectiveChanged</c> alone).</summary>
    internal void SetDefaultTextForegroundSlot(UIValueSlot slot, Color? value, UIValueResolutionSource source)
    {
        ValidateDefaultTextForegroundSlot(slot);

        ResolvedValues.Set(UIPilotProperty.DefaultTextForeground, slot, value, source, EqualityComparer<Color?>.Default, out var effectiveChanged, out var effective);
        if ((effectiveChanged || effective.Source.Kind == source.Kind) && IsDefaultTextForegroundSubSlotApplicable(effective.Source.Precedence))
            ApplyDefaultTextForegroundSlotPhysical(slot, effective.Value);
    }

    /// <summary>Tagged write of all four sub-slots (<see cref="VisualStateSetting{TDataType}.SetAll"/>'s pilot
    /// equivalent), one <see cref="SetDefaultTextForegroundSlot"/> call per slot.</summary>
    internal void SetDefaultTextForegroundAll(Color? value, UIValueResolutionSource source)
    {
        SetDefaultTextForegroundSlot(UIValueSlot.Normal, value, source);
        SetDefaultTextForegroundSlot(UIValueSlot.Selected, value, source);
        SetDefaultTextForegroundSlot(UIValueSlot.Disabled, value, source);
        SetDefaultTextForegroundSlot(UIValueSlot.Focused, value, source);
    }

    private static void ValidateDefaultTextForegroundSlot(UIValueSlot slot)
    {
        if (slot != UIValueSlot.Normal && slot != UIValueSlot.Selected && slot != UIValueSlot.Disabled && slot != UIValueSlot.Focused)
            throw new ArgumentOutOfRangeException(nameof(slot), slot, $"{nameof(SetDefaultTextForegroundSlot)} only accepts {UIValueSlot.Normal}, {UIValueSlot.Selected}, {UIValueSlot.Disabled}, or {UIValueSlot.Focused}.");
    }

    /// <summary>R1: removes every DefaultTextForeground sub-slot contribution (all four sub-slots) whose
    /// precedence equals <paramref name="precedence"/>, immediately before a same-precedence Whole write
    /// replaces the container that held them. See <see cref="UnsetBackgroundSubSlotsAtPrecedence"/>.</summary>
    private void UnsetDefaultTextForegroundSubSlotsAtPrecedence(UIValuePrecedence precedence)
    {
        if (_resolvedValues == null)
            return;

        UnsetDefaultTextForegroundSlotAtPrecedence(UIValueSlot.Normal, precedence);
        UnsetDefaultTextForegroundSlotAtPrecedence(UIValueSlot.Selected, precedence);
        UnsetDefaultTextForegroundSlotAtPrecedence(UIValueSlot.Disabled, precedence);
        UnsetDefaultTextForegroundSlotAtPrecedence(UIValueSlot.Focused, precedence);
    }

    private void UnsetDefaultTextForegroundSlotAtPrecedence(UIValueSlot slot, UIValuePrecedence precedence)
    {
        foreach (var kind in _resolvedValues.Contributions(UIPilotProperty.DefaultTextForeground, slot).ToArray())
        {
            if (_resolvedValues.TryGetContribution<Color?>(UIPilotProperty.DefaultTextForeground, slot, kind, out var contribution) && contribution.Source.Precedence == precedence)
                _resolvedValues.Unset<Color?>(UIPilotProperty.DefaultTextForeground, slot, kind, EqualityComparer<Color?>.Default, out _, out _);
        }
    }

    /// <summary>R4: clears the contribution of <paramref name="kind"/> for one DefaultTextForeground sub-slot.
    /// See <see cref="ClearBackgroundPilotSource"/>.</summary>
    private void ClearDefaultTextForegroundPilotSource(UIValueSlot slot, UIValueSourceKind kind)
    {
        switch (slot)
        {
            case UIValueSlot.Whole:
                if (ResolvedValues.Unset(UIPilotProperty.DefaultTextForeground, slot, kind, System.Collections.Generic.ReferenceEqualityComparer.Instance, out var wholeChanged, out UIResolvedValue<VisualStateSetting<Color?>> whole) && wholeChanged)
                    ApplyDefaultTextForegroundEffective(whole.Value);
                break;
            case UIValueSlot.Normal:
            case UIValueSlot.Selected:
            case UIValueSlot.Disabled:
            case UIValueSlot.Focused:
                if (ResolvedValues.Unset(UIPilotProperty.DefaultTextForeground, slot, kind, EqualityComparer<Color?>.Default, out var slotChanged, out var slotValue)
                    && slotChanged && slotValue.IsSet && IsDefaultTextForegroundSubSlotApplicable(slotValue.Source.Precedence))
                {
                    ApplyDefaultTextForegroundSlotPhysical(slot, slotValue.Value);
                }
                break;
        }
    }

    /// <summary>The body of the pre-ADR-0005 <see cref="DefaultTextForeground"/> setter (reference-equality
    /// guard, assignment, two notifications), plus (R2) subscription management and sub-slot re-application.
    /// See <see cref="ApplyBackgroundEffective"/>.</summary>
    private void ApplyDefaultTextForegroundEffective(VisualStateSetting<Color?> value)
    {
        if (_defaultTextForeground != value)
        {
            if (_defaultTextForeground != null)
                _defaultTextForeground.PropertyChanged -= HandleDefaultTextForegroundContainerPropertyChanged;

            _defaultTextForeground = value;

            if (_defaultTextForeground != null)
                _defaultTextForeground.PropertyChanged += HandleDefaultTextForegroundContainerPropertyChanged;

            NotifyPropertyChanged(nameof(DefaultTextForeground));
            NotifyPropertyChanged(nameof(CurrentDefaultTextForeground));

            ReapplyDefaultTextForegroundSubSlots();
        }
    }

    /// <summary>R2's re-application onto the just-swapped container. See <see cref="ReapplyBackgroundSubSlots"/>.</summary>
    private void ReapplyDefaultTextForegroundSubSlots()
    {
        if (_resolvedValues == null || _defaultTextForeground == null)
            return;

        if (!_resolvedValues.TryGetWinner<VisualStateSetting<Color?>>(UIPilotProperty.DefaultTextForeground, UIValueSlot.Whole, out var whole) || !whole.IsSet)
            return;

        var effectivePrecedence = whole.Source.Precedence;

        _suppressDefaultTextForegroundContainerNotify = true;
        try
        {
            if (_resolvedValues.TryGetWinner<Color?>(UIPilotProperty.DefaultTextForeground, UIValueSlot.Normal, out var normal) && normal.IsSet && normal.Source.Precedence >= effectivePrecedence)
                _defaultTextForeground.NormalValue = normal.Value;
            if (_resolvedValues.TryGetWinner<Color?>(UIPilotProperty.DefaultTextForeground, UIValueSlot.Selected, out var selected) && selected.IsSet && selected.Source.Precedence >= effectivePrecedence)
                _defaultTextForeground.SelectedValue = selected.Value;
            if (_resolvedValues.TryGetWinner<Color?>(UIPilotProperty.DefaultTextForeground, UIValueSlot.Disabled, out var disabled) && disabled.IsSet && disabled.Source.Precedence >= effectivePrecedence)
                _defaultTextForeground.DisabledValue = disabled.Value;
            if (_resolvedValues.TryGetWinner<Color?>(UIPilotProperty.DefaultTextForeground, UIValueSlot.Focused, out var focused) && focused.IsSet && focused.Source.Precedence >= effectivePrecedence)
                _defaultTextForeground.FocusedValue = focused.Value;
        }
        finally
        {
            _suppressDefaultTextForegroundContainerNotify = false;
        }
    }

    private void ApplyDefaultTextForegroundSlotPhysical(UIValueSlot slot, Color? value)
    {
        if (_defaultTextForeground == null)
            return;

        _suppressDefaultTextForegroundContainerNotify = true;
        try
        {
            switch (slot)
            {
                case UIValueSlot.Normal: _defaultTextForeground.NormalValue = value; break;
                case UIValueSlot.Selected: _defaultTextForeground.SelectedValue = value; break;
                case UIValueSlot.Disabled: _defaultTextForeground.DisabledValue = value; break;
                case UIValueSlot.Focused: _defaultTextForeground.FocusedValue = value; break;
            }
        }
        finally
        {
            _suppressDefaultTextForegroundContainerNotify = false;
        }
    }

    /// <summary>See <see cref="IsBackgroundSubSlotApplicable"/>.</summary>
    private bool IsDefaultTextForegroundSubSlotApplicable(UIValuePrecedence precedence)
        => !TryGetDefaultTextForegroundEffectivePrecedence(out var effective) || precedence >= effective;

    private bool TryGetDefaultTextForegroundEffectivePrecedence(out UIValuePrecedence precedence)
    {
        if (_resolvedValues != null && _resolvedValues.TryGetWinner<VisualStateSetting<Color?>>(UIPilotProperty.DefaultTextForeground, UIValueSlot.Whole, out var whole) && whole.IsSet)
        {
            precedence = whole.Source.Precedence;
            return true;
        }

        precedence = default;
        return false;
    }

    /// <summary>R6: reads a DefaultTextForeground sub-slot for diagnostics. See <see cref="TryGetResolvedBackgroundSubSlotValue{T}"/>
    /// for <paramref name="excluded"/>, including the skip of the physical fallback when the excluded
    /// kind still carries a recorded contribution for this sub-slot.</summary>
    private bool TryGetResolvedDefaultTextForegroundSubSlotValue<T>(UIValueSlot slot, UIValueSourceKind? excluded, out UIResolvedValue<T> value)
    {
        if (TryGetStoreWinner<T>(UIPilotProperty.DefaultTextForeground, slot, excluded, out var winner)
            && winner.IsSet && IsDefaultTextForegroundSubSlotApplicable(winner.Source.Precedence))
        {
            value = winner;
            return true;
        }

        if (_defaultTextForeground != null
            && !(excluded.HasValue && TryGetResolvedContribution<T>(UIPilotProperty.DefaultTextForeground, slot, excluded.Value, out _))
            && TryGetStoreWinner<VisualStateSetting<Color?>>(UIPilotProperty.DefaultTextForeground, UIValueSlot.Whole, excluded, out var whole) && whole.IsSet)
        {
            object physical = slot switch
            {
                UIValueSlot.Normal => _defaultTextForeground.NormalValue,
                UIValueSlot.Selected => _defaultTextForeground.SelectedValue,
                UIValueSlot.Disabled => _defaultTextForeground.DisabledValue,
                UIValueSlot.Focused => _defaultTextForeground.FocusedValue,
                _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null),
            };
            value = new UIResolvedValue<T>((T)physical, whole.Source);
            return true;
        }

        value = UIResolvedValue<T>.Unset();
        return false;
    }

    /// <summary>Handles a non-tagged write to the container this element currently holds (e.g. application code
    /// doing <c>element.DefaultTextForeground.NormalValue = x</c>) (R5). See <see cref="HandleBackgroundBrushContainerPropertyChanged"/>.</summary>
    private void HandleDefaultTextForegroundContainerPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (_suppressDefaultTextForegroundContainerNotify || _defaultTextForeground == null)
            return;

        switch (e.PropertyName)
        {
            case nameof(VisualStateSetting<Color?>.NormalValue):
                ResolvedValues.Set(UIPilotProperty.DefaultTextForeground, UIValueSlot.Normal, _defaultTextForeground.NormalValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), EqualityComparer<Color?>.Default, out _, out _);
                break;
            case nameof(VisualStateSetting<Color?>.SelectedValue):
                ResolvedValues.Set(UIPilotProperty.DefaultTextForeground, UIValueSlot.Selected, _defaultTextForeground.SelectedValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), EqualityComparer<Color?>.Default, out _, out _);
                break;
            case nameof(VisualStateSetting<Color?>.DisabledValue):
                ResolvedValues.Set(UIPilotProperty.DefaultTextForeground, UIValueSlot.Disabled, _defaultTextForeground.DisabledValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), EqualityComparer<Color?>.Default, out _, out _);
                break;
            case nameof(VisualStateSetting<Color?>.FocusedValue):
                ResolvedValues.Set(UIPilotProperty.DefaultTextForeground, UIValueSlot.Focused, _defaultTextForeground.FocusedValue, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw), EqualityComparer<Color?>.Default, out _, out _);
                break;
            default:
                break;
        }
    }
    #endregion DefaultTextForeground container pilot (ADR-0005/S6)
    #endregion Resolved pilot properties (ADR-0005)

    #region Margin / Padding
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Thickness _margin;
    public Thickness Margin
    {
        get => _margin;
        set => SetMargin(value, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
    }

    /// <summary>Tagged write of <see cref="Margin"/> (ADR-0005): records <paramref name="source"/>'s contribution in
    /// the resolved value store and applies the winning value (with the usual notifications) only if it changed.</summary>
    internal void SetMargin(Thickness value, UIValueResolutionSource source)
    {
        ResolvedValues.Set(UIPilotProperty.Margin, UIValueSlot.Whole, value, source, EqualityComparer<Thickness>.Default, out var effectiveChanged, out var effective);
        if (effectiveChanged)
            ApplyMarginEffective(effective.Value);
    }

    private void ApplyMarginEffective(Thickness value)
    {
        if (!_margin.Equals(value))
        {
            var Previous = Margin;
            _margin = value;
            LayoutChanged(this, true);
            NotifyPropertyChanged(nameof(Margin));
            NotifyPropertyChanged(nameof(HorizontalMargin));
            NotifyPropertyChanged(nameof(VerticalMargin));
            NotifyPropertyChanged(nameof(MarginSize));
            NotifyPropertyChanged(nameof(HorizontalMarginAndPadding));
            NotifyPropertyChanged(nameof(VerticalMarginAndPadding));
            NotifyPropertyChanged(nameof(MarginAndPaddingSize));
            NotifyPropertyChanged(nameof(MinSizeIncludingMargin));
            NotifyPropertyChanged(nameof(MaxSizeIncludingMargin));
            NotifyPropertyChanged(nameof(ActualPreferredWidth));
            NotifyPropertyChanged(nameof(ActualPreferredHeight));
            OnMarginChanged?.Invoke(this, new(Previous, Margin));
        }
    }

    public event EventHandler<EventArgs<Thickness>> OnMarginChanged;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Thickness _padding;
    public Thickness Padding
    {
        get => _padding;
        set => SetPadding(value, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
    }

    /// <summary>Tagged write of <see cref="Padding"/> (ADR-0005): records <paramref name="source"/>'s contribution in
    /// the resolved value store and applies the winning value (with the usual notifications) only if it changed.</summary>
    internal void SetPadding(Thickness value, UIValueResolutionSource source)
    {
        ResolvedValues.Set(UIPilotProperty.Padding, UIValueSlot.Whole, value, source, EqualityComparer<Thickness>.Default, out var effectiveChanged, out var effective);
        if (effectiveChanged)
            ApplyPaddingEffective(effective.Value);
    }

    private void ApplyPaddingEffective(Thickness value)
    {
        if (!_padding.Equals(value))
        {
            _padding = value;
            LayoutChanged(this, true);
            NotifyPropertyChanged(nameof(Padding));
            NotifyPropertyChanged(nameof(HorizontalPadding));
            NotifyPropertyChanged(nameof(VerticalPadding));
            NotifyPropertyChanged(nameof(PaddingSize));
            NotifyPropertyChanged(nameof(HorizontalMarginAndPadding));
            NotifyPropertyChanged(nameof(VerticalMarginAndPadding));
            NotifyPropertyChanged(nameof(MarginAndPaddingSize));
        }
    }

    /// <summary>Total width of <see cref="Margin"/> (<see cref="Thickness.Left"/> + <see cref="Thickness.Right"/>)</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int HorizontalMargin => ResolvedMargin.Width;
    /// <summary>Total height of <see cref="Margin"/> (<see cref="Thickness.Top"/> + <see cref="Thickness.Bottom"/>)</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int VerticalMargin => ResolvedMargin.Height;
    /// <summary>Total size of <see cref="Margin"/><para/>
    /// Width = <see cref="Thickness.Left"/> + <see cref="Thickness.Right"/>;<br/>
    /// Height = <see cref="Thickness.Top"/> + <see cref="Thickness.Bottom"/>;</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Size MarginSize => ResolvedMargin.Size;

    /// <summary>Total width of <see cref="Padding"/> (<see cref="Thickness.Left"/> + <see cref="Thickness.Right"/>)</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int HorizontalPadding => ResolvedPadding.Width;
    /// <summary>Total height of <see cref="Padding"/> (<see cref="Thickness.Top"/> + <see cref="Thickness.Bottom"/>)</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int VerticalPadding => ResolvedPadding.Height;
    /// <summary>Total size of <see cref="Padding"/><para/>
    /// Width = <see cref="Thickness.Left"/> + <see cref="Thickness.Right"/>;<br/>
    /// Height = <see cref="Thickness.Top"/> + <see cref="Thickness.Bottom"/>;</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Size PaddingSize => ResolvedPadding.Size;

    /// <summary>Total width of <see cref="Margin"/> + <see cref="Padding"/> (<see cref="Thickness.Left"/> + <see cref="Thickness.Right"/>)</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int HorizontalMarginAndPadding => HorizontalMargin + HorizontalPadding;
    /// <summary>Total height of <see cref="Margin"/> + <see cref="Padding"/> (<see cref="Thickness.Top"/> + <see cref="Thickness.Bottom"/>)</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int VerticalMarginAndPadding => VerticalMargin + VerticalPadding;
    /// <summary>Total size of <see cref="Margin"/> + <see cref="Padding"/><para/>
    /// Width = <see cref="Thickness.Left"/> + <see cref="Thickness.Right"/>;<br/>
    /// Height = <see cref="Thickness.Top"/> + <see cref="Thickness.Bottom"/>;</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Size MarginAndPaddingSize => new(HorizontalMarginAndPadding, VerticalMarginAndPadding);
    #endregion Margin / Padding

    #region Alignment
    public static Rectangle ApplyAlignment(Rectangle Bounds, HorizontalAlignment ha, VerticalAlignment va, Size size)
    {
        var StartX = ha switch
        {
            HorizontalAlignment.Left => Bounds.Left,
            HorizontalAlignment.Center => Bounds.Left + (Bounds.Width - size.Width) / 2,
            HorizontalAlignment.Right => Bounds.Right - size.Width,
            HorizontalAlignment.Stretch => Bounds.Left,
            _ => throw new NotImplementedException($"Unrecognized {nameof(HorizontalAlignment)}: {ha}"),
        };

        var StartY = va switch
        {
            VerticalAlignment.Top => Bounds.Top,
            VerticalAlignment.Center => Bounds.Top + (Bounds.Height - size.Height) / 2,
            VerticalAlignment.Bottom => Bounds.Bottom - size.Height,
            VerticalAlignment.Stretch => Bounds.Top,
            _ => throw new NotImplementedException($"Unrecognized {nameof(VerticalAlignment)}: {va}"),
        };

        return new(StartX, StartY, ha == HorizontalAlignment.Stretch ? Bounds.Width : size.Width, va == VerticalAlignment.Stretch ? Bounds.Height : size.Height);
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private HorizontalAlignment _horizontalAlignment;
    public HorizontalAlignment HorizontalAlignment
    {
        get => _horizontalAlignment;
        set
        {
            if (_horizontalAlignment != value)
            {
                var Previous = HorizontalAlignment;
                _horizontalAlignment = value;
                NotifyPropertyChanged(nameof(HorizontalAlignment));
                OnHorizontalAlignmentChanged?.Invoke(this, new(Previous, HorizontalAlignment));
                LayoutChanged(this, true);
            }
        }
    }

    protected event EventHandler<EventArgs<HorizontalAlignment>> OnHorizontalAlignmentChanged;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private VerticalAlignment _verticalAlignment;
    public VerticalAlignment VerticalAlignment
    {
        get => _verticalAlignment;
        set
        {
            if (_verticalAlignment != value)
            {
                var Previous = VerticalAlignment;
                _verticalAlignment = value;
                NotifyPropertyChanged(nameof(VerticalAlignment));
                OnVerticalAlignmentChanged?.Invoke(this, new(Previous, VerticalAlignment));
                LayoutChanged(this, true);
            }
        }
    }

    protected event EventHandler<EventArgs<VerticalAlignment>> OnVerticalAlignmentChanged;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private HorizontalAlignment _horizontalContentAlignment;
    public HorizontalAlignment HorizontalContentAlignment
    {
        get => _horizontalContentAlignment;
        set
        {
            if (_horizontalContentAlignment != value)
            {
                _horizontalContentAlignment = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(HorizontalContentAlignment));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private VerticalAlignment _verticalContentAlignment;
    public VerticalAlignment VerticalContentAlignment
    {
        get => _verticalContentAlignment;
        set
        {
            if (_verticalContentAlignment != value)
            {
                _verticalContentAlignment = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(VerticalContentAlignment));
            }
        }
    }
    #endregion Alignment

    #region Size
    #region Min / Max Size
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _minWidth;
    /// <summary>The minimum width of this <see cref="MGElement"/>, not including <see cref="HorizontalMargin"/>, or 0 if null.</summary>
    public int? MinWidth
    {
        get => _minWidth;
        set
        {
            if (_minWidth != value)
            {
                _minWidth = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(MinWidth));
                NotifyPropertyChanged(nameof(MinSize));
                NotifyPropertyChanged(nameof(MinSizeIncludingMargin));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _minHeight;
    /// <summary>The minimum height of this <see cref="MGElement"/>, not including <see cref="VerticalMargin"/>, or 0 if null.</summary>
    public int? MinHeight
    {
        get => _minHeight;
        set => SetMinHeight(value, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
    }

    /// <summary>Tagged write of <see cref="MinHeight"/> (ADR-0005): records <paramref name="source"/>'s contribution in
    /// the resolved value store and applies the winning value (with the usual notifications) only if it changed.</summary>
    internal void SetMinHeight(int? value, UIValueResolutionSource source)
    {
        ResolvedValues.Set(UIPilotProperty.MinHeight, UIValueSlot.Whole, value, source, EqualityComparer<int?>.Default, out var effectiveChanged, out var effective);
        if (effectiveChanged)
            ApplyMinHeightEffective(effective.Value);
    }

    private void ApplyMinHeightEffective(int? value)
    {
        if (_minHeight != value)
        {
            _minHeight = value;
            LayoutChanged(this, true);
            NotifyPropertyChanged(nameof(MinHeight));
            NotifyPropertyChanged(nameof(MinSize));
            NotifyPropertyChanged(nameof(MinSizeIncludingMargin));
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _maxWidth;
    /// <summary>The maximum width of this <see cref="MGElement"/>, not including <see cref="HorizontalMargin"/>, or <see cref="int.MaxValue"/> if null.</summary>
    public int? MaxWidth
    {
        get => _maxWidth;
        set
        {
            if (_maxWidth != value)
            {
                _maxWidth = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(MaxWidth));
                NotifyPropertyChanged(nameof(MaxSizeIncludingMargin));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _maxHeight;
    /// <summary>The maximum height of this <see cref="MGElement"/>, not including <see cref="VerticalMargin"/>, or <see cref="int.MaxValue"/> if null.</summary>
    public int? MaxHeight
    {
        get => _maxHeight;
        set
        {
            if (_maxHeight != value)
            {
                _maxHeight = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(MaxHeight));
                NotifyPropertyChanged(nameof(MaxSizeIncludingMargin));
            }
        }
    }

    /// <summary>Combination of <see cref="MinWidth"/> and <see cref="MinHeight"/>. Uses 0 if value is not specified.<para/>
    /// This value does not include <see cref="Margin"/>.<para/>
    /// See also: <see cref="MinSizeIncludingMargin"/>, <see cref="MaxSize"/>, <see cref="MaxSizeIncludingMargin"/></summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Size MinSize => new(ResolvedMinWidth ?? 0, ResolvedMinHeight ?? 0);
    /// <summary>Combination of <see cref="MinWidth"/> and <see cref="MinHeight"/>. Uses 0 if value is not specified.<para/>
    /// This value includes <see cref="Margin"/>.<para/>
    /// See also: <see cref="MinSize"/>, <see cref="MaxSize"/>, <see cref="MaxSizeIncludingMargin"/></summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Size MinSizeIncludingMargin => new(ResolvedMinWidth.HasValue ? ResolvedMinWidth.Value + HorizontalMargin : 0, ResolvedMinHeight.HasValue ? ResolvedMinHeight.Value + VerticalMargin : 0);

    /// <summary>Combination of <see cref="MinWidth"/> and <see cref="MinHeight"/>. Uses <see cref="int.MaxValue"/> if value is not specified.<para/>
    /// This value does not include <see cref="Margin"/>.<para/>
    /// See also: <see cref="MaxSizeIncludingMargin"/>, <see cref="MinSize"/>, <see cref="MinSizeIncludingMargin"/></summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Size MaxSize => new(ResolvedMaxWidth ?? int.MaxValue, ResolvedMaxHeight ?? int.MaxValue);

    /// <summary>Combination of <see cref="MinWidth"/> and <see cref="MinHeight"/>. Uses <see cref="int.MaxValue"/> if value is not specified.<para/>
    /// This value includes <see cref="Margin"/>.<para/>
    /// See also: <see cref="MaxSize"/>, <see cref="MinSize"/>, <see cref="MinSizeIncludingMargin"/></summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Size MaxSizeIncludingMargin => new(ResolvedMaxWidth.HasValue ? ResolvedMaxWidth.Value + HorizontalMargin : int.MaxValue, ResolvedMaxHeight.HasValue ? ResolvedMaxHeight.Value + VerticalMargin : int.MaxValue);
    #endregion Min / Max Size

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _preferredWidth;
    /// <summary>The requested layout width of this <see cref="MGElement"/>, not including <see cref="HorizontalMargin"/>.<br/>
    /// For the value that includes <see cref="HorizontalMargin"/>, use <see cref="ActualPreferredWidth"/>.<para/>
    /// Not the same as the rendered width if the parent <see cref="MGElement"/> did not have enough available space to allocate to this <see cref="MGElement"/> or if there is a non-zero <see cref="HorizontalMargin"/>.<para/>
    /// See also: <see cref="ActualWidth"/>, <see cref="ActualPreferredWidth"/></summary>
    public int? PreferredWidth
    {
        get => _preferredWidth;
        set
        {
            if (_preferredWidth != value)
            {
                if (value.HasValue && value.Value < 0)
                {
                    throw new ArgumentOutOfRangeException($"{nameof(MGElement)}.{nameof(PreferredWidth)} cannot be negative.");
                }

                _preferredWidth = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(PreferredWidth));
                NotifyPropertyChanged(nameof(ActualPreferredWidth));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _preferredHeight;
    /// <summary>The requested layout height of this <see cref="MGElement"/>, not including <see cref="VerticalMargin"/>.<br/>
    /// For the value that includes <see cref="VerticalMargin"/>, use <see cref="ActualPreferredHeight"/>.<para/>
    /// Not the same as the rendered height if the parent <see cref="MGElement"/> did not have enough available space to allocate to this <see cref="MGElement"/> or if there is a non-zero <see cref="VerticalMargin"/>.<para/>
    /// See also: <see cref="ActualHeight"/>, <see cref="ActualPreferredHeight"/></summary>
    public int? PreferredHeight
    {
        get => _preferredHeight;
        set
        {
            if (_preferredHeight != value)
            {
                if (value.HasValue && value.Value < 0)
                {
                    throw new ArgumentOutOfRangeException($"{nameof(MGElement)}.{nameof(PreferredHeight)} cannot be negative.");
                }

                _preferredHeight = value;
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(PreferredHeight));
                NotifyPropertyChanged(nameof(ActualPreferredHeight));
            }
        }
    }

    /// <summary>Same as <see cref="PreferredWidth"/>, except this includes the <see cref="HorizontalMargin"/></summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int? ActualPreferredWidth => ResolvedPreferredWidth.HasValue ? Math.Max(0, ResolvedPreferredWidth.Value + HorizontalMargin) : ResolvedPreferredWidth;
    /// <summary>Same as <see cref="PreferredHeight"/>, except this includes the <see cref="VerticalMargin"/></summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public int? ActualPreferredHeight => ResolvedPreferredHeight.HasValue ? Math.Max(0, ResolvedPreferredHeight.Value + VerticalMargin) : ResolvedPreferredHeight;
    #endregion Size

    #region ToolTip
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGToolTip _toolTip;
    public MGToolTip ToolTip
    {
        get => _toolTip;
        set
        {
            if (_toolTip != value)
            {
                var Previous = ToolTip;
                _toolTip = value;
                NotifyPropertyChanged(nameof(ToolTip));
                ToolTipChanged?.Invoke(this, new(Previous, ToolTip));
            }
        }
    }

    public event EventHandler<EventArgs<MGToolTip>> ToolTipChanged;
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsToolTipShowing => GetDesktop().ActiveToolTip == ToolTip;
    #endregion ToolTip

    #region ContextMenu
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private MGContextMenu _contextMenu;
    public MGContextMenu ContextMenu
    {
        get => _contextMenu;
        set
        {
            if (_contextMenu != value)
            {
                var Previous = ContextMenu;
                _contextMenu = value;
                SyncContextMenuRmbHandler();
                NotifyPropertyChanged(nameof(ContextMenu));
                ContextMenuChanged?.Invoke(this, new(Previous, ContextMenu));
            }
        }
    }

    /// <summary>Tracks whether <see cref="TryOpenContextMenuOnRightClick"/> is currently
    /// subscribed to <see cref="MouseHandler"/>.<see cref="MGUI.Shared.Input.Mouse.MouseHandler.RMBReleasedInside"/>.</summary>
    private bool _rmbHandlerSubscribed;

    /// <summary>Subscribes or unsubscribes <see cref="TryOpenContextMenuOnRightClick"/> from
    /// <see cref="MouseHandler"/>.<see cref="MGUI.Shared.Input.Mouse.MouseHandler.RMBReleasedInside"/>
    /// based on whether a <see cref="ContextMenu"/> is assigned or <see cref="ContextMenuRequested"/> has subscribers.</summary>
    private void SyncContextMenuRmbHandler()
    {
        var needsHandler = _contextMenu != null || _contextMenuRequested != null;
        if (needsHandler && !_rmbHandlerSubscribed)
        {
            MouseHandler.RMBReleasedInside += TryOpenContextMenuOnRightClick;
            _rmbHandlerSubscribed = true;
        }
        else if (!needsHandler && _rmbHandlerSubscribed)
        {
            MouseHandler.RMBReleasedInside -= TryOpenContextMenuOnRightClick;
            _rmbHandlerSubscribed = false;
        }
    }

    private void TryOpenContextMenuOnRightClick(object sender, BaseMouseReleasedEventArgs e)
    {
        // Build args with the element's static ContextMenu as default.
        var args = new ContextMenuRequestedEventArgs(_contextMenu, e.Position);

        // Let subscribers override or cancel.
        _contextMenuRequested?.Invoke(this, args);

        if (args.Handled)
        {
            return;
        }

        var menu = args.Menu;
        if (menu != null && menu.TryOpenContextMenu(e.Position))
        {
            e.SetHandledBy(menu, false);
        }
    }

    /// <summary>Invoked when <see cref="ContextMenu"/> is set to a new value. (Not invoked when the content within <see cref="ContextMenu"/> is modified)<para/>
    /// See also: <see cref="MGDesktop.ActiveContextMenu"/>, <see cref="MGDesktop.ContextMenuClosing"/>, <see cref="MGDesktop.ContextMenuClosed"/>, <see cref="MGDesktop.ContextMenuOpening"/>, <see cref="MGDesktop.ContextMenuOpened"/></summary>
    public event EventHandler<EventArgs<MGContextMenu>> ContextMenuChanged;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private EventHandler<ContextMenuRequestedEventArgs> _contextMenuRequested;
    /// <summary>Fired when the user right-clicks this element, just before the context menu is opened.
    /// Allows building or replacing the menu dynamically without assigning <see cref="ContextMenu"/>.
    /// <para/><b>Usage:</b> set <see cref="ContextMenuRequestedEventArgs.Menu"/> to a fresh
    /// <see cref="MGContextMenu"/> instance, or set <see cref="ContextMenuRequestedEventArgs.Handled"/>
    /// to <see langword="true"/> to suppress the menu entirely.
    /// <para/>Subscribing to this event automatically wires up the right-click handler, so you do
    /// <em>not</em> need to also set <see cref="ContextMenu"/> if you only use this event.
    /// <para/>Example:
    /// <code>
    /// element.ContextMenuRequested += (s, e) =>
    /// {
    ///     var m = new MGContextMenu(window, "");
    ///     m.AddButton("Option A", _ => DoA());
    ///     e.Menu = m;
    /// };
    /// </code></summary>
    public event EventHandler<ContextMenuRequestedEventArgs> ContextMenuRequested
    {
        add
        {
            _contextMenuRequested += value;
            SyncContextMenuRmbHandler();
        }
        remove
        {
            _contextMenuRequested -= value;
            SyncContextMenuRmbHandler();
        }
    }
    #endregion ContextMenu

    #region Input
    protected InputTracker InputTracker => GetDesktop().InputTracker;

    protected MouseHandler _MouseHandler;
    public MouseHandler MouseHandler => _MouseHandler ??= InputTracker.Mouse.CreateHandler(this, null);

    protected KeyboardHandler _KeyboardHandler;
    /// <summary>Warning - the events within this handler might never be invoked if <see cref="IKeyboardHandlerHost.CanReceiveKeyboardInput"/> or <see cref="CanHandleKeyboardInput"/> are false.<para/>
    /// See also: <see cref="MGDesktop.FocusedKeyboardHandler"/></summary>
    public KeyboardHandler KeyboardHandler => _KeyboardHandler ??= InputTracker.Keyboard.CreateHandler(this, null);

    /// <summary>True if <see cref="MouseButton.Left"/> was pressed overtop of this <see cref="MGElement"/> and has not been released yet.<para/>
    /// This property can be true even if the mouse isn't overtop of this <see cref="MGElement"/> (if pressed overtop, but then moved outside and not yet released)<para/>
    /// You may want to consider checking for <see cref="VisualState"/>'s <see cref="SecondaryVisualState.Pressed"/> instead.<para/>
    /// See also: <see cref="MGWindow.PressedElement"/> (You might also want to call <see cref="IsSelfOrAncestorOf(MGElement)"/> on the <see cref="MGWindow.PressedElement"/>)</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsLMBPressed => InputTracker.Mouse.IsPressedInside(MouseButton.Left, this);

    /// <summary>True if <see cref="MouseButton.Right"/> was pressed overtop of this <see cref="MGElement"/> and has not been released yet.</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsRMBPressed => InputTracker.Mouse.IsPressedInside(MouseButton.Right, this);

    /// <summary>True if <see cref="MouseButton.Middle"/> was pressed overtop of this <see cref="MGElement"/> and has not been released yet.</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsMMBPressed => InputTracker.Mouse.IsPressedInside(MouseButton.Middle, this);

    /// <summary>Z-order-aware with respect to windows: false when the mouse position is covered by a window drawn above this element's window
    /// (nested/modal windows, higher desktop windows, the active context menu). Warning - it stays geometric within the window: it can be true
    /// even if this <see cref="MGElement"/> is covered by a sibling <see cref="MGElement"/> drawn overtop of it in the same window.<para/>
    /// You may want to consider checking for <see cref="VisualState"/>'s <see cref="SecondaryVisualState.Hovered"/> instead.<para/>
    /// See also: <see cref="MGWindow.HoveredElement"/> (You might also want to call <see cref="IsSelfOrAncestorOf(MGElement)"/> on the <see cref="MGWindow.HoveredElement"/>)</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsHovered => AsIMouseHandlerHost().IsInside(InputTracker.Mouse.CurrentPosition.ToVector2());

    protected internal virtual bool ContainsUnscaledInputPoint(Vector2 unscaledScreenPosition)
        => ActualLayoutBounds.ContainsInclusive(unscaledScreenPosition);

    /// <summary>True when the press of the button that is now released started inside the layout bounds of this element. A release handler
    /// checks it so that a drag started somewhere else does not act on the element it ends over.</summary>
    internal bool WasPressedInside(BaseMouseReleasedEventArgs e)
        => LayoutBounds.ContainsInclusive(ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.PressedArgs.Position));

    protected IMouseViewport AsIViewport() => this;
    protected IMouseHandlerHost AsIMouseHandlerHost() => this;
    bool IMouseViewport.IsInside(Vector2 Position)
    {
        var UnscaledPosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.UnscaledScreen, Position);
        //  Z-order-aware hit-test: a position covered by a window drawn over the window that displays this element (its own
        //  nested/modal windows, sibling nested windows above it, higher desktop windows, the active context menu) is not "inside"
        //  this element, so the Inside/Outside classification of every mouse event - movement, Entered/Exited, hover, press -
        //  follows the visible surface rather than raw geometry. The test is position-dependent so Entered/Exited fire at the
        //  occluder's edge. Drag continuation is unaffected: MouseHandler delivers Dragged/DragEnd to the drag owner regardless of IsInside.
        //  Occlusion is resolved from DisplayingWindow (the window that actually shows this element), not SelfOrParentWindow (the window
        //  it was constructed with), so an element re-parented into another window is not occluded by its own construction window
        //  anymore - see Docs/decisions/0004-hit-test-occlusion-from-displaying-window.md.
        return ContainsUnscaledInputPoint(ToLocalUnscaledPoint(UnscaledPosition))
               && GetDesktop().ValidScreenBounds.ContainsInclusive(Position)
               && !(DisplayingWindow?.IsUnscaledPositionOccluded(UnscaledPosition) ?? false);
    }

    Vector2 IMouseViewport.GetOffset() => Vector2.Zero;

    protected bool _CanReceiveMouseInput { get; private set; }
    bool IMouseHandlerHost.CanReceiveMouseInput() => _CanReceiveMouseInput;
    IMouseHandlerHost IMouseHandlerHost.GetMouseInputParent() => Parent;

    /// <summary>If true, this element participates in keyboard focus: it can be focused by clicking it, and it is a
    /// navigation target, so Tab, directional moves and auto-focus resolution can reach it.<br/>
    /// Controls like <see cref="MGTreeView"/>, <see cref="MGListBox{TItemType}"/>,
    /// and <see cref="MGListView{TItemType}"/> set this to <see langword="true"/> to enable keyboard navigation.<para/>
    /// Setting this to <see langword="true"/> also makes <see cref="CanHandleKeyboardInput"/> return <see langword="true"/>.
    /// The converse does not hold: a control that overrides <see cref="CanHandleKeyboardInput"/> to return
    /// <see langword="true"/> is keyboard-active and a navigation target whatever this flag says, because
    /// <see cref="MGDesktop.IsNavigationTarget(MGElement)"/> tests <see cref="CanHandleKeyboardInput"/> and not this
    /// flag - see Docs/decisions/0014-keyboard-focus-navigation-single-rule.md.<para/>
    /// When first set to <see langword="true"/>, a one-time subscription to <see cref="MouseHandler"/>
    /// <c>.LMBPressedInside</c> is made so that clicking this element will automatically call <see cref="Focus"/>.</summary>
    public virtual bool IsFocusable
    {
        get => _isFocusable;
        set
        {
            if (_isFocusable != value)
            {
                _isFocusable = value;
                if (value && !_autoFocusSubscribed)
                {
                    _autoFocusSubscribed = true;
                    MouseHandler.LMBPressedInside += (sender, e) =>
                    {
                        if (IsFocusable)
                        {
                            Focus(KeyboardFocusSource.Pointer);
                        }
                    };
                }
            }
        }
    }
    private bool _isFocusable;
    private bool _autoFocusSubscribed;

    /// <summary>Returns <see langword="true"/> if this element can process keyboard input.<br/>
    /// By default returns <see cref="IsFocusable"/>.<br/>
    /// Controls that are always keyboard-active (like text boxes) override this to return <see langword="true"/>.</summary>
    public virtual bool CanHandleKeyboardInput { get => IsFocusable; }
    protected bool _CanReceiveKeyboardInput { get; private set; }
    bool IKeyboardHandlerHost.CanReceiveKeyboardInput() => GetDesktop().CanElementActOnKeyboardInput(this);

    /// <summary>True when the last update of this element let it and its content receive keyboard input.</summary>
    internal bool AllowsKeyboardInput => _CanReceiveKeyboardInput;

    /// <summary>Requests keyboard focus for this element.
    /// Focus will be applied at the end of the current update tick.</summary>
    public void Focus(KeyboardFocusSource source = KeyboardFocusSource.Programmatic)
    {
        if (CanHandleKeyboardInput)
        {
            GetDesktop().QueueFocusedKeyboardHandler(this, source);
        }
    }

    /// <summary>Gives the focus back to this element, as <see cref="Focus"/> does, when what took it goes away: a screen, a dialog, a menu.<para/>
    /// The element shows the focus only when it did before, or when the keyboard or the gamepad is in use now: a player who only uses the mouse does not
    /// see it (ADR-0062).</summary>
    /// <param name="wasFocusShown"><see cref="MGDesktop.IsFocusShown"/>, read when this element had the focus.</param>
    public void RestoreFocus(bool wasFocusShown)
    {
        if (CanHandleKeyboardInput)
        {
            GetDesktop().QueueFocus(this, KeyboardFocusSource.Programmatic, wasFocusShown);
        }
    }

    #region Drag and Drop
    /// <summary>When true, this element accepts dropped items during a drag-and-drop operation.
    /// Setting this will subscribe to <see cref="MouseHandler.MovedInside"/> and <see cref="MouseHandler.Exited"/>
    /// in order to drive <see cref="DragEnter"/>, <see cref="DragOver"/>, and <see cref="DragLeave"/> events.</summary>
    public bool AllowDrop
    {
        get => _allowDrop;
        set
        {
            if (_allowDrop != value)
            {
                _allowDrop = value;
                RefreshDragDropSubscriptions();
            }
        }
    }
    private bool _allowDrop;
    private bool _dragDropSubscribed;

    private void RefreshDragDropSubscriptions()
    {
        if (_allowDrop && !_dragDropSubscribed)
        {
            MouseHandler.MovedInside += OnDragMovedInside;
            MouseHandler.Exited      += OnDragExited;
            _dragDropSubscribed = true;
        }
        else if (!_allowDrop && _dragDropSubscribed)
        {
            MouseHandler.MovedInside -= OnDragMovedInside;
            MouseHandler.Exited      -= OnDragExited;
            _dragDropSubscribed = false;
        }
    }

    private void OnDragMovedInside(object sender, MGUI.Shared.Input.Mouse.BaseMouseMovedEventArgs e)
    {
        var desktop = GetDesktop();
        if (desktop?.DragDropManager?.IsDragging == true)
        {
            desktop.DragDropManager.NotifyDragOver(this, e.CurrentPosition);
        }
    }

    private void OnDragExited(object sender, MGUI.Shared.Input.Mouse.BaseMouseMovedEventArgs e)
    {
        var desktop = GetDesktop();
        if (desktop?.DragDropManager?.IsDragging == true)
        {
            desktop.DragDropManager.NotifyDragLeave(this, e.CurrentPosition);
        }
    }

    public event EventHandler<DragEnterEventArgs> DragEnter;
    public event EventHandler<DragOverEventArgs>  DragOver;
    public event EventHandler<DragLeaveEventArgs> DragLeave;
    public event EventHandler<DropEventArgs>      Drop;

    internal void RaiseDragEnter(DragEnterEventArgs e)  => DragEnter?.Invoke(this, e);
    internal void RaiseDragOver(DragOverEventArgs e)    => DragOver?.Invoke(this, e);
    internal void RaiseDragLeave(DragLeaveEventArgs e)  => DragLeave?.Invoke(this, e);
    internal void RaiseDrop(DropEventArgs e)            => Drop?.Invoke(this, e);

    /// <summary>Initiates a drag-and-drop operation from this element.
    /// Call this from a <see cref="MouseHandler.LMBPressedInside"/> or similar handler.</summary>
    public void DoDragDrop(DragDropData data) => GetDesktop()?.DragDropManager?.DoDragDrop(this, data);
    #endregion Drag and Drop

    // ---- Dirty flags for targeted input-state recomputation (Task 14) ---------
    // Set to true when IsEnabled, IsHitTestVisible, Visibility, or RecentDrawWasClipped changes
    // so the next Update() call knows it must recompute cached input eligibility.
    private bool _inputStateDirty = true;
    //  Y6 (ADR-0011 decision 6): true while this element's exit run plays. Never exposed as a write to the public IsHitTestVisible;
    //  contributes false to the computed hit-test visibility of this element and its whole subtree (ComputeTopmostHoveredElement, Update).
    //  Changed only through SetIsExitingEnterExit, which also raises _inputStateDirty.
    private bool _isExiting;
    private bool _hasDrawnSinceAttached;
    // Cached values from the last recomputation so we can detect unchanged frames.
    private bool _cachedComputedEnabled;
    private bool _cachedComputedHtVisible;
    private bool _cachedParentCanReceiveMouse = true;
    private bool _cachedParentCanReceiveKeyboard = true;
    private bool _cachedHasModalWindow;
    // ---- End dirty-flag fields ------------------------------------------------

    private bool CanInheritMouseInputFromParent()
        => this is MGWindow { IsModalWindow: true } || (Parent?._CanReceiveMouseInput ?? true);

    bool IKeyboardHandlerHost.HasKeyboardFocus() => GetDesktop().FocusedKeyboardHandler == this;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _canHandleInputsWhileHidden;
    public bool CanHandleInputsWhileHidden
    {
        get => _canHandleInputsWhileHidden;
        internal protected set
        {
            if (_canHandleInputsWhileHidden != value)
            {
                _canHandleInputsWhileHidden = value;
                NotifyPropertyChanged(nameof(CanHandleInputsWhileHidden));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _isHitTestVisible;
    /// <summary>True if this <see cref="MGElement"/> should be allowed to detect and handle mouse and keyboard inputs.<para/>
    /// This property does not account for the parent's <see cref="IsHitTestVisible"/>. Consider using <see cref="DerivedIsHitTestVisible"/> instead.</summary>
    public bool IsHitTestVisible
    {
        get => _isHitTestVisible && (Visibility == Visibility.Visible || (CanHandleInputsWhileHidden && Visibility == Visibility.Hidden));
        set
        {
            if (IsHitTestVisible != value)
            {
                _isHitTestVisible = value;
                _inputStateDirty = true;
                NotifyPropertyChanged(nameof(IsHitTestVisible));
            }
        }
    }
    /// <summary>True if this <see cref="MGElement"/> should be allowed to detect and handle mouse and keyboard inputs.<para/>
    /// This property is only true if both this <see cref="MGElement"/> and every parent along the visual tree have <see cref="IsHitTestVisible"/>==true.</summary>
    public bool DerivedIsHitTestVisible => IsHitTestVisible && (Parent?.IsHitTestVisible ?? IsHitTestVisible);

    /// <summary>If true, <see cref="IsLMBPressed"/> will be evaluated as true while drawing this element's background, regardless of the real MouseState.</summary>
    internal protected bool SpoofIsPressedWhileDrawingBackground { get; set; } = false;
    /// <summary>If true, <see cref="IsHovered"/> will be evaluated as true while drawing this element's background, regardless of the real MouseState.</summary>
    internal protected bool SpoofIsHoveredWhileDrawingBackground { get; set; } = false;
    #endregion Input

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private VisualState _visualState = new(PrimaryVisualState.Normal, SecondaryVisualState.None);
    public VisualState VisualState
    {
        get => _visualState;
        private set
        {
            if (_visualState != value)
            {
                var Previous = VisualState;
                _visualState = value;
                NotifyPropertyChanged(nameof(VisualState));
                VisualStateChanged?.Invoke(this, GetVisualStateChangedArgs(Previous, VisualState));
            }
        }
    }

    //  The arguments of VisualStateChanged, one per pair of states, made when a pair is first raised: the arguments are read-only and hold only the two states, so the instance of an earlier
    //  raise with the same pair stands in for a new one (a hover that moves from element to element changes the state of two elements at every frame). 4 x 3 states give 144 pairs.
    private static readonly EventArgs<VisualState>[] _VisualStateChangedArgs = new EventArgs<VisualState>[12 * 12];

    private static int VisualStateIndex(VisualState state)
        => (uint)state.Primary < 4u && (uint)state.Secondary < 3u ? (int)state.Primary * 3 + (int)state.Secondary : -1;

    private static EventArgs<VisualState> GetVisualStateChangedArgs(VisualState previous, VisualState current)
    {
        var previousIndex = VisualStateIndex(previous);
        var currentIndex = VisualStateIndex(current);
        if (previousIndex < 0 || currentIndex < 0)
        {
            return new(previous, current);
        }

        return _VisualStateChangedArgs[previousIndex * 12 + currentIndex] ??= new(previous, current);
    }

    /// <summary>Invoked when <see cref="VisualState"/> changes.</summary>
    public event EventHandler<EventArgs<VisualState>> VisualStateChanged;

    public virtual bool TryHandleNavigationAction(UINavigationAction action) => false;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int _tabIndex;
    public int TabIndex
    {
        get => _tabIndex;
        set
        {
            if (_tabIndex != value)
            {
                _tabIndex = value;
                NotifyPropertyChanged(nameof(TabIndex));
            }
        }
    }

    public Dictionary<NavigationDirection, MGElement> NavigationNeighbors { get; } = new();

    internal static PrimaryVisualState ResolvePrimaryVisualState(bool isEnabled, bool isSelected, bool hasKeyboardFocus, bool shouldDisplayFocusedState)
    {
        if (!isEnabled)
        {
            return PrimaryVisualState.Disabled;
        }

        if (isSelected)
        {
            return PrimaryVisualState.Selected;
        }

        if (hasKeyboardFocus && shouldDisplayFocusedState)
        {
            return PrimaryVisualState.Focused;
        }

        return PrimaryVisualState.Normal;
    }

    internal static SecondaryVisualState ResolveSecondaryVisualState(bool isHitTestVisible, bool hasModalWindow,
        bool isLmbPressed, bool isPressedElementOrAncestor, bool isHovered, bool isHoveredElementOrAncestor,
        bool hasKeyboardFocus, bool shouldDisplayFocusedState)
    {
        if (!isHitTestVisible || hasModalWindow)
        {
            return SecondaryVisualState.None;
        }

        if (isLmbPressed && isPressedElementOrAncestor)
        {
            return SecondaryVisualState.Pressed;
        }

        var shouldSuppressHover = hasKeyboardFocus && shouldDisplayFocusedState;
        if (!shouldSuppressHover && isHovered && isHoveredElementOrAncestor)
        {
            return SecondaryVisualState.Hovered;
        }

        return SecondaryVisualState.None;
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _isSelected;
    /// <summary>This property does not account for the parent's <see cref="IsSelected"/>. Consider using <see cref="DerivedIsSelected"/> instead.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                InvalidateLayoutTree();
                LayoutChanged(this, true);
                NotifyPropertyChanged(nameof(IsSelected));
            }
        }
    }
    /// <summary>This property is only false if both this <see cref="MGElement"/> and every parent along the visual tree have <see cref="IsSelected"/>==false.</summary>
    public bool DerivedIsSelected => IsSelected || (Parent?.DerivedIsSelected ?? IsSelected);

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _isEnabled;
    /// <summary>This property does not account for the parent's <see cref="IsEnabled"/>. Consider using <see cref="DerivedIsEnabled"/> instead.</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled != value)
            {
                _isEnabled = value;
                _inputStateDirty = true;
                NotifyPropertyChanged(nameof(IsEnabled));
            }
        }
    }
    /// <summary>This property is only true if both this <see cref="MGElement"/> and every parent along the visual tree have <see cref="IsEnabled"/>==true.</summary>
    public bool DerivedIsEnabled => IsEnabled && (Parent?.DerivedIsEnabled ?? IsEnabled);

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Thickness _backgroundRenderPadding;
    /// <summary>A padding to use when drawing the <see cref="BackgroundBrush"/>.<br/>Default = (0,0,0,0).<para/>
    /// A negative value allows the background to span a larger rectangular region, such as if the element's border contained some transparent pixels that you would want to fill with the <see cref="BackgroundBrush"/>.<para/>
    /// Warning - negative padding does NOT increase this element's layout bounds.<br/>
    /// If using a large enough negative padding, some of the background may be rendered outside of this element's bounds, and thus might be clipped if <see cref="ClipToBounds"/> is true.</summary>
    public Thickness BackgroundRenderPadding
    {
        get => _backgroundRenderPadding;
        set
        {
            if (!BackgroundRenderPadding.Equals(value))
            {
                _backgroundRenderPadding = value;
                NotifyPropertyChanged(nameof(BackgroundRenderPadding));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private VisualStateFillBrush _backgroundBrush;
    /// <summary>The <see cref="IFillBrush"/>es to use for this <see cref="MGElement"/>'s background, depending on the current <see cref="VisualState"/>.<para/>
    /// See also: <see cref="OverlayBrush"/></summary>
    public VisualStateFillBrush BackgroundBrush
    {
        get => _backgroundBrush;
        set => SetBackground(value, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw));
    }
    /// <summary>The first <see cref="IFillBrush"/> used to draw this <see cref="MGElement"/>'s background. Drawn before <see cref="BackgroundOverlay"/></summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public IFillBrush BackgroundUnderlay => BackgroundBrush.GetUnderlay(VisualState.Primary);
    /// <summary>The second <see cref="IFillBrush"/> used to draw this <see cref="MGElement"/>'s background. Drawn after <see cref="BackgroundUnderlay"/></summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public IFillBrush BackgroundOverlay => BackgroundBrush.GetFillOverlay(VisualState.Secondary);

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private VisualStateSetting<Color?> _defaultTextForeground;
    /// <summary>The default foreground color to use when rendering text on this <see cref="MGElement"/> or any of its child elements.<br/>
    /// For a value that accounts for the parent's <see cref="DefaultTextForeground"/>, use <see cref="DerivedDefaultTextForeground"/> instead.<para/>
    /// See also: <see cref="DerivedDefaultTextForeground"/>, <see cref="CurrentDefaultTextForeground"/></summary>
    public VisualStateSetting<Color?> DefaultTextForeground
    {
        get => _defaultTextForeground;
        set => SetDefaultTextForeground(value, UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw));
    }
    /// <summary>The currently-active value from <see cref="DefaultTextForeground"/>, based on <see cref="VisualState"/></summary>
    public Color? CurrentDefaultTextForeground => DefaultTextForeground.GetValue(VisualState.Primary) ?? DefaultTextForeground.NormalValue;
    /// <summary>This property prioritizes <see cref="CurrentDefaultTextForeground"/> if it has a value.<br/>
    /// Else traverses up the visual tree until finding the first non-null <see cref="CurrentDefaultTextForeground"/>.</summary>
    public Color? DerivedDefaultTextForeground => CurrentDefaultTextForeground ?? Parent?.DerivedDefaultTextForeground;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private IFillBrush _overlayBrush;
    /// <summary>A brush that is drawn overtop of this element.<br/>
    /// This brush is drawn to the same bounds as the <see cref="BackgroundBrush"/>.
    /// I.E. It does not span the border thickness if this element has a border, and it accounts for <see cref="Margin"/> and <see cref="BackgroundRenderPadding"/>)<para/>
    /// See also: <see cref="BackgroundBrush"/></summary>
    public IFillBrush OverlayBrush
    {
        get => _overlayBrush;
        set
        {
            if (_overlayBrush != value)
            {
                _overlayBrush = value;
                NotifyPropertyChanged(nameof(OverlayBrush));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Visibility _visibility;
    /// <summary>An element with <see cref="EnterExit"/> plays an entry when this is set to <see cref="Visibility.Visible"/> (from
    /// <see cref="Visibility.Hidden"/>/<see cref="Visibility.Collapsed"/>, or during its own exit) and, once it has been drawn at least once
    /// since it was attached, plays an exit when set away from <see cref="Visibility.Visible"/>: this property then keeps returning
    /// <see cref="Visibility.Visible"/> until the run completes, and <see cref="PendingVisibility"/> exposes the requested value
    /// (ADR-0011 decision 6, Y6). An element with <see cref="EnterExit"/> null keeps applying every value at once, exactly as before Y6.</summary>
    public Visibility Visibility
    {
        get => _visibility;
        set => SetVisibility(value);
    }

    /// <summary>Y6 (ADR-0011 decision 6): routes through the entry/exit logic when <see cref="EnterExit"/> is set (one null test otherwise, the
    /// documented cost for an element that never opts in); <see cref="SetVisibilityCore"/> is the plain, unconditional write both paths use.</summary>
    private void SetVisibility(Visibility value)
    {
        if (EnterExit == null)
        {
            SetVisibilityCore(value);
            return;
        }

        var isExitingEnterExit = _animationSlot?.IsExitingEnterExit == true;

        if (value == Visibility.Visible)
        {
            if (!isExitingEnterExit && _visibility == Visibility.Visible)
            {
                return;
            }

            if (isExitingEnterExit)
            {
                //  Superseded: cancel the exit run without letting its own Completed/Cancelled handler apply its now-stale pending
                //  value or restore base values (children cancel with KeepCurrent), so the entry that follows starts from the current
                //  values with no jump. Shared with the window opening paths (Y7) through CancelActiveEnterExitExit.
                CancelActiveEnterExitExit();
            }

            SetVisibilityCore(Visibility.Visible);
            if (EnterExit.HasEnter)
            {
                PlayEnterExitEnter(EnterExit);
            }

            return;
        }

        //  value is Hidden or Collapsed.
        if (isExitingEnterExit)
        {
            //  Already exiting: requesting another hidden value just updates what will be applied at the end of the run in progress.
            if (_animationSlot.PendingExitVisibility != value)
            {
                _animationSlot.PendingExitVisibility = value;
                NotifyPropertyChanged(nameof(PendingVisibility));
            }

            return;
        }

        if (_visibility == Visibility.Visible && _hasDrawnSinceAttached && EnterExit.HasExit)
        {
            PlayEnterExitExit(value);
            return;
        }

        //  Not currently visible (nothing to exit from), or never drawn yet, or no exit configured: applies at once, like before Y6.
        SetVisibilityCore(value);
    }

    /// <summary>The plain, unconditional write <see cref="MGElement.Visibility"/> used before Y6, and still what every path above ends up
    /// calling: assigns <see cref="_visibility"/>, invalidates layout across a <see cref="UI.Visibility.Collapsed"/> transition, notifies.</summary>
    private void SetVisibilityCore(Visibility value)
    {
        if (_visibility != value)
        {
            var Previous = _visibility;
            _visibility = value;
            _inputStateDirty = true;
            if (Previous == Visibility.Collapsed || value == Visibility.Collapsed)
            {
                LayoutChanged(this, true);
            }

            NotifyPropertyChanged(nameof(Visibility));
            NotifyPropertyChanged(nameof(IsVisibilityCollapsed));
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public bool IsVisibilityCollapsed => Visibility == Visibility.Collapsed;

    /// <summary>The <see cref="Visibility"/> requested while an exit plays (ADR-0011 decision 6, Y6): equal to <see cref="Visibility"/> itself
    /// outside of an exit, since <see cref="Visibility"/> keeps returning <see cref="UI.Visibility.Visible"/> until the run completes.</summary>
    public Visibility PendingVisibility => _animationSlot?.IsExitingEnterExit == true
        ? (_animationSlot.PendingExitVisibility ?? Visibility)
        : Visibility;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private float _opacity;
    /// <summary>This property does not account for the parent's <see cref="Opacity"/>.</summary>
    public float Opacity
    {
        get => _opacity;
        set
        {
            if (_opacity != value)
            {
                _opacity = value;
                NotifyPropertyChanged(nameof(Opacity));
            }
        }
    }

    /// <summary>General-purpose dictionary to attach your own data to this <see cref="MGElement"/></summary>
    public Dictionary<string, object> Metadata { get; } = new();

    #region Canvas coordinates
    //  Typed storage for the four coordinates a parent MGCanvas positions this element by (ADR-0016 decision D7).
    //  Read/written through MGCanvas.Get/SetLeft/Top/Right/Bottom, which forward to these properties, and reachable
    //  from XAML as a literal ("CanvasLeft=\"12\"") or an {MGBinding} (ProcessBindings targets the CLR property name
    //  directly since MGUI.Core.UI.XAML.Element.CanvasLeft/CanvasTop/CanvasRight/CanvasBottom have the same names).

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _canvasLeft;
    /// <summary>This element's offset from its parent <see cref="Containers.MGCanvas"/>'s left edge, in pixels.<para/>
    /// Only meaningful while <see cref="Parent"/> is an <see cref="Containers.MGCanvas"/>. Settable in XAML via the
    /// <c>CanvasLeft</c> attribute (as a literal or an <see cref="DataBinding.MGBinding"/>), or in code via
    /// <see cref="Containers.MGCanvas.SetLeft(MGElement, int?)"/>.</summary>
    public int? CanvasLeft
    {
        get => _canvasLeft;
        set
        {
            if (_canvasLeft != value)
            {
                _canvasLeft = value;
                NotifyPropertyChanged(nameof(CanvasLeft));
                if (Parent is Containers.MGCanvas ParentCanvas)
                {
                    ParentCanvas.LayoutChanged(ParentCanvas, true);
                }
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _canvasTop;
    /// <summary>This element's offset from its parent <see cref="Containers.MGCanvas"/>'s top edge, in pixels.<para/>
    /// Only meaningful while <see cref="Parent"/> is an <see cref="Containers.MGCanvas"/>. Settable in XAML via the
    /// <c>CanvasTop</c> attribute (as a literal or an <see cref="DataBinding.MGBinding"/>), or in code via
    /// <see cref="Containers.MGCanvas.SetTop(MGElement, int?)"/>.</summary>
    public int? CanvasTop
    {
        get => _canvasTop;
        set
        {
            if (_canvasTop != value)
            {
                _canvasTop = value;
                NotifyPropertyChanged(nameof(CanvasTop));
                if (Parent is Containers.MGCanvas ParentCanvas)
                {
                    ParentCanvas.LayoutChanged(ParentCanvas, true);
                }
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _canvasRight;
    /// <summary>This element's offset from its parent <see cref="Containers.MGCanvas"/>'s right edge, in pixels.<para/>
    /// Only meaningful while <see cref="Parent"/> is an <see cref="Containers.MGCanvas"/>, and only used when
    /// <see cref="CanvasLeft"/> is unset. Set in code via <see cref="Containers.MGCanvas.SetRight(MGElement, int?)"/>.</summary>
    public int? CanvasRight
    {
        get => _canvasRight;
        set
        {
            if (_canvasRight != value)
            {
                _canvasRight = value;
                NotifyPropertyChanged(nameof(CanvasRight));
                if (Parent is Containers.MGCanvas ParentCanvas)
                {
                    ParentCanvas.LayoutChanged(ParentCanvas, true);
                }
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private int? _canvasBottom;
    /// <summary>This element's offset from its parent <see cref="Containers.MGCanvas"/>'s bottom edge, in pixels.<para/>
    /// Only meaningful while <see cref="Parent"/> is an <see cref="Containers.MGCanvas"/>, and only used when
    /// <see cref="CanvasTop"/> is unset. Set in code via <see cref="Containers.MGCanvas.SetBottom(MGElement, int?)"/>.</summary>
    public int? CanvasBottom
    {
        get => _canvasBottom;
        set
        {
            if (_canvasBottom != value)
            {
                _canvasBottom = value;
                NotifyPropertyChanged(nameof(CanvasBottom));
                if (Parent is Containers.MGCanvas ParentCanvas)
                {
                    ParentCanvas.LayoutChanged(ParentCanvas, true);
                }
            }
        }
    }
    #endregion Canvas coordinates
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private object _tag;
    /// <summary>General-purpose object to attach your own data to this <see cref="MGElement"/></summary>
    public object Tag
    {
        get => _tag;
        set
        {
            if (_tag != value)
            {
                _tag = value;
                NotifyPropertyChanged(nameof(Tag));
            }
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private DeferEventsManager InitializationManager { get; }
    /// <summary>To improve performance, consider invoking this method during constructor initialization.<para/>
    /// This will defer layout updates until the <see cref="DeferEventsTransaction"/> is disposed.</summary>
    protected internal DeferEventsTransaction BeginInitializing() => InitializationManager.DeferEvents();

    #region Delayed Actions
    public enum InvokeLaterPriority
    {
        /// <summary>See also: <see cref="MGElement.OnBeginUpdate"/></summary>
        OnBeginUpdate,
        /// <summary>See also: <see cref="MGElement.OnBeginUpdateContents"/></summary>
        OnBeginUpdateContents,
        /// <summary>See also: <see cref="MGElement.OnEndUpdateContents"/></summary>
        OnEndUpdateContents,
        /// <summary>See also: <see cref="MGElement.OnEndUpdate"/></summary>
        OnEndUpdate
    }

    /// <summary>Invokes the given <paramref name="Action"/> after a certain number of update ticks given by <paramref name="frameDelay"/>.</summary>
    /// <param name="Action"></param>
    /// <param name="frameDelay">How many update ticks to wait before executing the <paramref name="Action"/>.<br/>
    /// Must be > 0. If 1, the <paramref name="Action"/> will be executed during the next update.</param>
    /// <param name="priority">Determines what part of the update tick the action should be invoked during</param>
    public void InvokeLater(Action Action, int frameDelay, InvokeLaterPriority priority)
    {
        if (Action == null)
        {
            throw new ArgumentNullException(nameof(Action));
        }

        if (frameDelay <= 0)
        {
            throw new ArgumentException($"{nameof(frameDelay)} must be > 0");
        }

        switch (priority)
        {
            case InvokeLaterPriority.OnBeginUpdate:
            {
                var RemainingFrames = frameDelay;
                void Handler(object sender, ElementUpdateEventArgs args)
                {
                    RemainingFrames--;
                    if (RemainingFrames <= 0)
                    {
                        try { Action(); }
                        finally { OnBeginUpdate -= Handler; }
                    }
                }
                OnBeginUpdate += Handler;
            }
                break;
            case InvokeLaterPriority.OnBeginUpdateContents:
            {
                var RemainingFrames = frameDelay;
                void Handler(object sender, ElementUpdateEventArgs args)
                {
                    RemainingFrames--;
                    if (RemainingFrames <= 0)
                    {
                        try { Action(); }
                        finally { OnBeginUpdateContents -= Handler; }
                    }
                }
                OnBeginUpdateContents += Handler;
            }
                break;
            case InvokeLaterPriority.OnEndUpdateContents:
            {
                var RemainingFrames = frameDelay;
                void Handler(object sender, ElementUpdateEventArgs args)
                {
                    RemainingFrames--;
                    if (RemainingFrames <= 0)
                    {
                        try { Action(); }
                        finally { OnEndUpdateContents -= Handler; }
                    }
                }
                OnEndUpdateContents += Handler;
            }
                break;
            case InvokeLaterPriority.OnEndUpdate:
            {
                var RemainingFrames = frameDelay;
                void Handler(object sender, ElementUpdateEventArgs args)
                {
                    RemainingFrames--;
                    if (RemainingFrames <= 0)
                    {
                        try { Action(); }
                        finally { OnEndUpdate -= Handler; }
                    }
                }
                OnEndUpdate += Handler;
            }
                break;
        }
    }
    #endregion Delayed Actions

    protected MGElement(MGWindow ParentWindow, MGElementType elementType)
        : this(ParentWindow.Desktop, ParentWindow, elementType)
    {

    }

    protected MGElement(MGDesktop Desktop, MGWindow parentWindow, MGElementType elementType, MGTheme theme = null)
    {
        InitializationManager = new(() => { LayoutChanged(this, true); });
        using (BeginInitializing())
        {
            UniqueId = Guid.NewGuid().ToString();
            this.ParentWindow = parentWindow;
            this.ElementType = elementType;

            //  ADR-0009: the animation manager only cancels a run when its OWNER WINDOW closes, not when the element is merely
            //  detached from a container while its window stays open (Animations are window-scoped, not visual-tree-scoped) -- so the
            //  border highlight host run needs its own detach signal. OnParentChanged fires synchronously on both edges, unlike Update
            //  (which simply stops being called once detached), so this catches the detach edge SyncBorderHighlightRun's own per-frame
            //  Update-driven re-evaluation cannot.
            OnParentChanged += (sender, e) => SyncBorderHighlightRun();

            //  ADR-0050: the window notifies its elements itself and references them weakly. A subscription to its events here would keep every
            //  element ever created for it, and all that the element references, alive for as long as the window.
            SelfOrParentWindow.AddFollowingElement(this);

            //  The parent window's effective (scope) theme, not only its explicit Theme field: popups such as context menus and combo box
            //  dropdowns keep no explicit theme and inherit their owner's scope, so the elements built inside them must follow that theme too.
            var ActualTheme = theme ?? parentWindow?.LocalResources?.DefaultTheme ?? parentWindow?.Theme ?? Desktop.Theme;

            SetMargin(new(0), UIValueResolutionSource.Default(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));
            SetPadding(new(0), UIValueResolutionSource.Default(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));

            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
            VerticalContentAlignment = VerticalAlignment.Stretch;

            BackgroundRenderPadding = new(0);
            SetBackground(ActualTheme.GetBackgroundBrush(elementType), UIValueResolutionSource.Default(UIInvalidationKind.Draw, ThemeBackgroundDefaultName));
            SetDefaultTextForeground(new VisualStateSetting<Color?>(null, null, null), UIValueResolutionSource.Default(UIInvalidationKind.Draw));

            Visibility = Visibility.Visible;
            IsEnabled = true;
            IsSelected = false;
            IsHitTestVisible = true;
            ClipToBounds = true;
            Opacity = 1.0f;
        }
    }

    #region Window notifications
    //  Called by a window on every living element created for it, attached to its tree or not, in the order they were created, just before the matching public event of the
    //  window (ADR-0050). A window also follows its parent window: Source tells which of the two changed.

    /// <summary>Called when the <see cref="MGWindow.WindowDataContext"/> of <paramref name="Source"/> changed.</summary>
    internal virtual void OnWindowDataContextChanged(MGWindow Source)
    {
        if (DataContextOverride == null)
        {
            NotifyPropertyChanged(nameof(DataContext));
            InvokeDataContextChanged();
        }
    }

    /// <summary>Called when <paramref name="Source"/> moved by <paramref name="Offset"/>.</summary>
    internal virtual void OnWindowMoved(MGWindow Source, Point Offset) => TranslateAllBounds(Offset);

    /// <summary>Called when the <see cref="MGWindow.Scale"/> of <paramref name="Source"/> changed.</summary>
    internal virtual void OnWindowScaleChanged(MGWindow Source) { }
    #endregion Window notifications

    public override string ToString() => string.IsNullOrEmpty(Name) ?
        $"{ElementType}: {GetType().Name} ({RenderBounds})" :
        $"'{Name}' - {ElementType}: {GetType().Name} ({RenderBounds})";

    public virtual IEnumerable<MGElement> GetChildren() => Enumerable.Empty<MGElement>();

    /// <summary>Appends the children that <see cref="GetChildren"/> yields, in the same order, to <paramref name="buffer"/>, for a walk of the tree that allocates nothing: the types that
    /// know their children without an iterator say so by overriding this. The default goes through <see cref="GetChildren"/>.</summary>
    internal virtual void AddChildrenTo(List<MGElement> buffer)
    {
        foreach (var child in GetChildren())
        {
            buffer.Add(child);
        }
    }

    public virtual MGBorder GetBorder() => null;
    public bool HasBorder => GetBorder() != null;

    /// <summary>Adds to <paramref name="Brushes"/> all <see cref="IBorderBrush"/>es that this <see cref="MGElement"/> uses,
    /// excluding any brushes associated with its built-in <see cref="MGBorder"/> (See: <see cref="HasBorder"/>, <see cref="GetBorder"/>)<br/>
    /// This method does not recursively add brushes nested within brushes, such as the <see cref="MGBandedBorderBrush.Bands"/> of an <see cref="MGBandedBorderBrush"/><para/>
    /// Called once per frame from <see cref="Update(ElementUpdateArgs)"/> with a reused list, so that collecting allocates nothing.
    /// May add <see langword="null"/> entries.</summary>
    protected virtual void CollectBorderBrushes(List<IBorderBrush> Brushes)
    {
        if (HasBorder)
        {
            Brushes.Add(GetBorder().BorderBrush);
        }
    }

    /// <summary>Adds to <paramref name="Brushes"/> the raw <see cref="IFillBrush"/> slots that this <see cref="MGElement"/> draws itself, excluding <see cref="BackgroundBrush"/>
    /// (see <see cref="CollectVisualStateFillBrushes"/>). By default only <see cref="OverlayBrush"/>.<para/>
    /// Each brush added here receives <see cref="IFillBrush.Update(UpdateBaseArgs)"/> once per frame from <see cref="Update(ElementUpdateArgs)"/>,
    /// so that stateful paints keep animating. Controls that own additional <see cref="IFillBrush"/> slots override this method (and call the base implementation).<para/>
    /// Do not add a brush that belongs to a child element's <see cref="BackgroundBrush"/>/<see cref="OverlayBrush"/>, nor a "template" brush that is assigned
    /// into other elements: those are already ticked by their consumer, and a brush ticked twice per frame animates twice as fast.<br/>
    /// This method does not recursively add brushes nested within brushes.<para/>
    /// Called once per frame with a reused list, so that collecting allocates nothing. May add <see langword="null"/> entries.</summary>
    protected virtual void CollectFillBrushes(List<IFillBrush> Brushes)
    {
        Brushes.Add(OverlayBrush);
    }

    /// <summary>Adds to <paramref name="Brushes"/> the <see cref="VisualStateFillBrush"/> slots that this <see cref="MGElement"/> draws itself. By default only <see cref="BackgroundBrush"/>.<para/>
    /// Each wrapper added here receives <see cref="VisualStateFillBrush.Update(UpdateBaseArgs)"/> once per frame from <see cref="Update(ElementUpdateArgs)"/>.
    /// Controls that own additional <see cref="VisualStateFillBrush"/> slots override this method (and call the base implementation).
    /// The same rules as <see cref="CollectFillBrushes"/> apply: never add a slot that proxies a child element's background, nor a template brush consumed by other elements.<para/>
    /// Called once per frame with a reused list, so that collecting allocates nothing. May add <see langword="null"/> entries.</summary>
    protected virtual void CollectVisualStateFillBrushes(List<VisualStateFillBrush> Brushes)
    {
        Brushes.Add(BackgroundBrush);
    }

    //  Lists reused by TickOwnBrushes, one set per thread (MGUI.Tests runs desktops on parallel threads). A nested update that would reach
    //  TickOwnBrushes while they are in use gets temporary lists instead, so an in-use list is never cleared under its reader.
    [ThreadStatic]
    private static List<IBorderBrush> BorderBrushesToTick;
    [ThreadStatic]
    private static List<VisualStateFillBrush> VisualStateFillBrushesToTick;
    [ThreadStatic]
    private static List<IFillBrush> FillBrushesToTick;
    [ThreadStatic]
    private static bool AreBrushListsInUse;

    /// <summary>Ticks, once per frame, the border brushes, the background wrappers and the raw fill slots this element draws itself
    /// (see <see cref="CollectBorderBrushes"/>, <see cref="CollectVisualStateFillBrushes"/> and <see cref="CollectFillBrushes"/>), in that order.</summary>
    private void TickOwnBrushes(UpdateBaseArgs BA)
    {
        var UseSharedLists = !AreBrushListsInUse;
        var BorderBrushes = UseSharedLists ? (BorderBrushesToTick ??= new()) : new List<IBorderBrush>();
        var VisualStateFillBrushes = UseSharedLists ? (VisualStateFillBrushesToTick ??= new()) : new List<VisualStateFillBrush>();
        var FillBrushes = UseSharedLists ? (FillBrushesToTick ??= new()) : new List<IFillBrush>();
        AreBrushListsInUse = true;
        try
        {
            CollectBorderBrushes(BorderBrushes);
            for (var i = 0; i < BorderBrushes.Count; i++)
            {
                PaintLifecycle.Update(BorderBrushes[i], BA);
            }

            //  Fill brush lifecycle: a stateful paint is ticked once per frame regardless of how many slots or elements reference it:
            //  PaintLifecycle dedups by reference against BA.PaintRegistry (see Docs/drawing-architecture.md, Limites connues).
            CollectVisualStateFillBrushes(VisualStateFillBrushes);
            for (var i = 0; i < VisualStateFillBrushes.Count; i++)
            {
                VisualStateFillBrushes[i]?.Update(BA);
            }

            CollectFillBrushes(FillBrushes);
            for (var i = 0; i < FillBrushes.Count; i++)
            {
                PaintLifecycle.Update(FillBrushes[i], BA);
            }
        }
        finally
        {
            BorderBrushes.Clear();
            VisualStateFillBrushes.Clear();
            FillBrushes.Clear();
            if (UseSharedLists)
            {
                AreBrushListsInUse = false;
            }
        }
    }

    /// <summary>Removes all <see cref="DataBinding"/>s that are associated with this <see cref="MGElement"/>.<para/>
    /// Recommended to invoke this method if you are about to remove this <see cref="MGElement"/> from the visual tree,<br/>
    /// so that all data bindings can unsubscribe from events such as <see cref="System.ComponentModel.INotifyPropertyChanged.PropertyChanged"/>.</summary>
    /// <param name="IncludeChildren">If true, will also recursively remove bindings for all child items.</param>
    /// <returns>The number of <see cref="DataBinding"/>s that were deleted.</returns>
    public int RemoveDataBindings(bool IncludeChildren)
    {
        if (!IncludeChildren)
        {
            return DataBindingManager.RemoveBindings(this);
        }
        else
        {
            return TraverseVisualTree().Sum(x => DataBindingManager.RemoveBindings(x));
        }
    }

    #region Bounds
    protected internal Matrix GetTransform(CoordinateSpace From, CoordinateSpace to)
    {
        if (From == to)
        {
            return Matrix.Identity;
        }
        else
        {
            return From switch
            {
                CoordinateSpace.Layout => to switch
                {
                    CoordinateSpace.Layout => Matrix.Identity,
                    CoordinateSpace.UnscaledScreen => Matrix.CreateTranslation(-Origin.X, -Origin.Y, 0),
                    CoordinateSpace.Screen => Matrix.CreateTranslation(-Origin.X, -Origin.Y, 0) * SelfOrParentWindow.UnscaledScreenSpaceToScaledScreenSpace,
                    _ => throw new NotImplementedException($"Unrecognized {nameof(CoordinateSpace)}: {to}")
                },
                CoordinateSpace.UnscaledScreen => to switch
                {
                    CoordinateSpace.Layout => Matrix.CreateTranslation(Origin.X, Origin.Y, 0),
                    CoordinateSpace.UnscaledScreen => Matrix.Identity,
                    CoordinateSpace.Screen => SelfOrParentWindow.UnscaledScreenSpaceToScaledScreenSpace,
                    _ => throw new NotImplementedException($"Unrecognized {nameof(CoordinateSpace)}: {to}")
                },
                CoordinateSpace.Screen => to switch
                {
                    CoordinateSpace.Layout => SelfOrParentWindow.ScaledScreenSpaceToUnscaledScreenSpace * Matrix.CreateTranslation(Origin.X, Origin.Y, 0),
                    CoordinateSpace.UnscaledScreen => SelfOrParentWindow.ScaledScreenSpaceToUnscaledScreenSpace,
                    CoordinateSpace.Screen => Matrix.Identity,
                    _ => throw new NotImplementedException($"Unrecognized {nameof(CoordinateSpace)}: {to}")
                },
                _ => throw new NotImplementedException($"Unrecognized {nameof(CoordinateSpace)}: {From}")
            };
        }
    }

    public Rectangle ConvertCoordinateSpace(CoordinateSpace From, CoordinateSpace to, Rectangle value)
    {
        if (From == to)
        {
            return value;
        }
        else
        {
            var Transform = GetTransform(From, to);
            return value.CreateTransformedF(Transform).RoundUp();
        }
    }

    public Vector2 ConvertCoordinateSpace(CoordinateSpace From, CoordinateSpace to, Vector2 value)
    {
        if (From == to)
        {
            return value;
        }
        else
        {
            var Transform = GetTransform(From, to);
            return value.TransformBy(Transform);
        }
    }

    public Point ConvertCoordinateSpace(CoordinateSpace From, CoordinateSpace to, Point value) => ConvertCoordinateSpace(From, to, value.ToVector2()).ToPoint();

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _clipToBounds;
    public virtual bool ClipToBounds
    {
        get => _clipToBounds;
        set
        {
            if (_clipToBounds != value)
            {
                _clipToBounds = value;
                NotifyPropertyChanged(nameof(ClipToBounds));
            }
        }
    }

    public bool DrawBackgroundEnabled { get; set; } = true;
    public bool DrawOverlayBrushEnabled { get; set; } = true;
    public bool DrawBackgroundBorderOverlayEnabled { get; set; } = true;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Point _origin;
    /// <summary>This value is typically <see cref="Point.Zero"/> except when this <see cref="MGElement"/> is a child of an <see cref="MGScrollViewer"/>,<br/>
    /// in which case the origin would be based on the <see cref="MGScrollViewer.HorizontalOffset"/> / <see cref="MGScrollViewer.VerticalOffset"/></summary>
    public Point Origin
    {
        get => _origin;
        private set
        {
            if (_origin != value)
            {
                _origin = value;
                NotifyPropertyChanged(nameof(Origin));
            }
        }
    }

    protected void TranslateAllBounds(Point Offset)
    {
        if (Offset != Point.Zero)
        {
            //  An empty rectangle stays empty, as a computation from scratch leaves it.
            var PreviousLayoutBounds = LayoutBounds;
            AllocatedBounds = TranslateUnlessEmpty(AllocatedBounds, Offset);
            RenderBounds = TranslateUnlessEmpty(RenderBounds, Offset);
            LayoutBounds = TranslateUnlessEmpty(LayoutBounds, Offset);
            StretchedContentBounds = TranslateUnlessEmpty(StretchedContentBounds, Offset);
            AlignedContentBounds = TranslateUnlessEmpty(AlignedContentBounds, Offset);
            OnLayoutBoundsChanged?.Invoke(this, GetLayoutBoundsChangedArgs(PreviousLayoutBounds, LayoutBounds));
        }
    }

    private static Rectangle TranslateUnlessEmpty(Rectangle Value, Point Offset)
        => Value == Rectangle.Empty ? Value : Value.GetTranslated(Offset);

    #region Layout Shift
    //  A laid out element whose new place has the size it already has can be translated, with its content, instead of arranged again. Only what
    //  is proven to end with the rectangles of a computation from scratch is translated: the kinds of element listed below, with no layout
    //  transition on the desktop, and no subscriber of OnLayoutUpdated other than the element itself (ADR-0063).

    /// <summary>Moves this element and its content to <paramref name="Bounds"/> without arranging them, when that gives the same result as
    /// arranging them. <see cref="OnLayoutUpdated"/> is not raised, as when a window moves; <see cref="OnLayoutBoundsChanged"/> is.</summary>
    /// <returns>False, leaving everything as it was, when the element has to be arranged.</returns>
    internal bool TryShiftLayout(Rectangle Bounds)
    {
        if (!IsLayoutValid || Bounds.Width <= 0 || Bounds.Height <= 0 || AllocatedBounds.Size != Bounds.Size)
        {
            return false;
        }

        var Window = SelfOrParentWindow;
        var Desktop = Window?.Desktop;
        if (Desktop == null || Desktop.HasLayoutTransitions || !CanShiftSubtree(true))
        {
            return false;
        }

        ShiftSubtree(Window, new Point(Bounds.X - AllocatedBounds.X, Bounds.Y - AllocatedBounds.Y));
        return true;
    }

    //  Exact types: a subclass may arrange its content from its absolute position. Not a grid: the widths of its columns follow the
    //  measurements of each arrangement, which a translation does not make.
    private static bool IsShiftSafe(Type Type)
        => Type == typeof(Containers.MGStackPanel) || Type == typeof(Containers.MGDockPanel)
           || Type == typeof(MGBorder) || Type == typeof(MGTextBlock) || Type == typeof(MGImage) || Type == typeof(MGRectangle)
           || Type == typeof(MGSpacer) || Type == typeof(MGSeparator) || Type == typeof(MGContentPresenter)
           || Type == typeof(MGTreeViewItem) || MGTreeViewItem.IsExpanderButtonType(Type);

    //  IsArranged is false below an element that shows nothing: a full pass does not reach its content, which can then be left invalid.
    private bool CanShiftSubtree(bool IsArranged)
    {
        if (!IsShiftSafe(GetType()) || _layoutTransition != null || (IsArranged && !IsLayoutValid))
        {
            return false;
        }

        if (OnLayoutUpdated is { } Handler && !(Handler.HasSingleTarget && ReferenceEquals(Handler.Target, this)))
        {
            return false;
        }

        var IsContentArranged = IsArranged && LayoutBounds != Rectangle.Empty;
        var Children = GetVisualTreeChildren(true, true);
        for (var i = 0; i < Children.Count; i++)
        {
            if (!Children[i].CanShiftSubtree(IsContentArranged))
            {
                return false;
            }
        }

        foreach (var Component in Components)
        {
            if (!Component.BaseElement.CanShiftSubtree(IsContentArranged))
            {
                return false;
            }
        }

        return true;
    }

    private void ShiftSubtree(MGWindow Window, Point Offset)
    {
        OnWindowMoved(Window, Offset);

        var Children = GetVisualTreeChildren(true, true);
        for (var i = 0; i < Children.Count; i++)
        {
            Children[i].ShiftSubtree(Window, Offset);
        }

        foreach (var Component in Components)
        {
            Component.BaseElement.ShiftSubtree(Window, Offset);
        }
    }
    #endregion Layout Shift


    private Rectangle _actualLayoutBounds;
    /// <summary>The screen space that this element is rendered to.<para/>
    /// Unlike <see cref="LayoutBounds"/>, this value always uses an origin of <see cref="Point.Zero"/>, rather than being relative to <see cref="Origin"/>,<br/>
    /// and also accounts for <see cref="ClipToBounds"/> by intersecting the bounds with the parent's <see cref="ActualLayoutBounds"/>.<para/>
    /// This value will show Width=0/Height=0 for elements that are outside the visible viewport, even if they've technically been allocated non-zero dimensions.<para/>
    /// See also: <see cref="LayoutBounds"/>, <see cref="Origin"/></summary>
    public Rectangle ActualLayoutBounds
    {
        get => _actualLayoutBounds;
        private set
        {
            if (_actualLayoutBounds != value)
            {
                var Previous = ActualLayoutBounds;
                _actualLayoutBounds = value;
                NotifyPropertyChanged(nameof(ActualLayoutBounds));
                OnActualLayoutBoundsChanged?.Invoke(this, new(Previous, ActualLayoutBounds));
            }
        }
    }

    /// <summary>Invoked when <see cref="ActualLayoutBounds"/> changes.</summary>
    public event EventHandler<EventArgs<Rectangle>> OnActualLayoutBoundsChanged;

    /// <summary>The screen space that was allocated to this <see cref="MGElement"/>.<br/>
    /// This <see cref="MGElement"/> may choose not to use all of the allocated space based on <see cref="HorizontalAlignment"/> and <see cref="VerticalAlignment"/>.<para/>
    /// This value does not account for <see cref="Origin"/> and thus might not match the exact screen bounds where this <see cref="MGElement"/> was drawn.<para/>
    /// See also: <br/><see cref="AllocatedBounds"/><br/><see cref="RenderBounds"/><br/><see cref="LayoutBounds"/><br/><see cref="StretchedContentBounds"/><br/>
    /// <see cref="AlignedContentBounds"/><br/><see cref="ActualLayoutBounds"/></summary>
    public Rectangle AllocatedBounds { get; private set; }

    /// <summary>The screen space that this <see cref="MGElement"/> will render itself to.<br/>
    /// This value accounts for <see cref="HorizontalAlignment"/> and <see cref="VerticalAlignment"/>.<para/>
    /// This value does not account for <see cref="Origin"/> and thus might not match the exact screen bounds where this <see cref="MGElement"/> was drawn.<para/>
    /// See also: <br/><see cref="AllocatedBounds"/><br/><see cref="RenderBounds"/><br/><see cref="LayoutBounds"/><br/><see cref="StretchedContentBounds"/><br/>
    /// <see cref="AlignedContentBounds"/><br/><see cref="ActualLayoutBounds"/></summary>
    public Rectangle RenderBounds { get; private set; }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Rectangle _layoutBounds;
    /// <summary>The screen space that this <see cref="MGElement"/> will render itself to, after accounting for <see cref="Margin"/>.<br/>
    /// The <see cref="BackgroundBrush"/> of this <see cref="MGElement"/> spans these bounds.<para/>
    /// This value does not account for <see cref="Origin"/> and thus might not match the exact screen bounds where this <see cref="MGElement"/> was drawn.<para/>
    /// See also: <br/><see cref="AllocatedBounds"/><br/><see cref="RenderBounds"/><br/><see cref="LayoutBounds"/><br/><see cref="StretchedContentBounds"/><br/>
    /// <see cref="AlignedContentBounds"/><br/><see cref="ActualLayoutBounds"/></summary>
    public Rectangle LayoutBounds
    {
        get => _layoutBounds;
        private set
        {
            if (_layoutBounds != value)
            {
                _layoutBounds = value;
                NotifyPropertyChanged(nameof(LayoutBounds));
                NotifyPropertyChanged(nameof(ActualWidth));
                NotifyPropertyChanged(nameof(ActualHeight));
            }
        }
    }

    /// <summary>The screen space that this <see cref="MGElement"/>'s contents will render to, before accounting for <see cref="HorizontalContentAlignment"/> and <see cref="VerticalContentAlignment"/>.<br/>
    /// This value accounts for <see cref="Margin"/>, <see cref="Padding"/>, and any other properties that affect this <see cref="MGElement"/>'s size (such as BorderThickness of a <see cref="MGBorder"/>).<para/>
    /// This value does not account for <see cref="Origin"/> and thus might not match the exact screen bounds where this <see cref="MGElement"/> was drawn.<para/>
    /// See also: <br/><see cref="AllocatedBounds"/><br/><see cref="RenderBounds"/><br/><see cref="LayoutBounds"/><br/><see cref="StretchedContentBounds"/><br/>
    /// <see cref="AlignedContentBounds"/><br/><see cref="ActualLayoutBounds"/></summary>
    public Rectangle StretchedContentBounds { get; private set; }

    /// <summary>The screen space that this <see cref="MGElement"/>'s contents will render to, after accounting for <see cref="HorizontalContentAlignment"/> and <see cref="VerticalContentAlignment"/>.<br/>
    /// This value accounts for <see cref="Margin"/>, <see cref="Padding"/>, and any other properties that affect this <see cref="MGElement"/>'s size (such as BorderThickness of a <see cref="MGBorder"/>).<para/>
    /// This value does not account for <see cref="Origin"/> and thus might not match the exact screen bounds where this <see cref="MGElement"/> was drawn.<para/>
    /// See also: <br/><see cref="AllocatedBounds"/><br/><see cref="RenderBounds"/><br/><see cref="LayoutBounds"/><br/><see cref="StretchedContentBounds"/><br/>
    /// <see cref="AlignedContentBounds"/><br/><see cref="ActualLayoutBounds"/></summary>
    public Rectangle AlignedContentBounds { get; private set; }

    /// <summary>Note: This value does not include <see cref="Margin"/>. For a value with <see cref="Margin"/>, consider using <see cref="RenderBounds"/>.Width</summary>
    public int ActualWidth => LayoutBounds.Width;
    /// <summary>Note: This value does not include <see cref="Margin"/>. For a value with <see cref="Margin"/>, consider using <see cref="RenderBounds"/>.Height</summary>
    public int ActualHeight => LayoutBounds.Height;
    #endregion Bounds

    #region Update
    [DebuggerStepThrough]
    public class ElementUpdateEventArgs : EventArgs
    {
        public readonly MGElement Element;
        public readonly ElementUpdateArgs UA;

        public ElementUpdateEventArgs(MGElement Element, ElementUpdateArgs ua)
        {
            this.Element = Element;
            this.UA = ua;
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private DateTime? HoverStartTime = null;

    protected internal MGElement GetTopmostHoveredElement(ElementUpdateArgs UA)
    {
        MGElement Result = null;
        // Convert mouse position to unscaled screen space once, then pass down the tree
        var unscaledMousePos = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.UnscaledScreen,
            InputTracker.Mouse.CurrentPosition.ToVector2());
        ComputeTopmostHoveredElement(UA.IsEnabled, UA.IsHitTestVisible, true, unscaledMousePos, ref Result);
        return Result;
    }

    private void ComputeTopmostHoveredElement(bool IsParentEnabled, bool isParentHitTestVisible, bool canParentReceiveMouseInput, Vector2 unscaledMousePos, ref MGElement result)
    {
        var canReceiveMouseInputWhileHidden = Visibility == Visibility.Hidden && CanHandleInputsWhileHidden;

        if (Visibility != Visibility.Visible && !canReceiveMouseInputWhileHidden)
        {
            return;
        }

        // Skip elements that were clipped / not rendered
        if (RecentDrawWasClipped && !canReceiveMouseInputWhileHidden)
        {
            return;
        }

        // Render transform (ADR-0006): the mouse position is mapped through the inverse of this element's transform for the
        // element itself and its whole subtree, since the draw applies the transform to everything below it.
        TryApplyInverseRenderTransform(ref unscaledMousePos);


        var ComputedIsEnabled = IsParentEnabled && IsEnabled;
        //  Y6: an internal exiting state (never a write to the public IsHitTestVisible) contributes false here and to every value this
        //  method passes down to components and visual children, removing the element and its whole subtree from hit testing while its
        //  exit run plays, without ever writing the application-owned property (ADR-0011 decision 6).
        var ComputedIsHitTestVisible = isParentHitTestVisible && IsHitTestVisible && !_isExiting;

        var BaseCanReceiveInput = (Visibility == Visibility.Visible || (Visibility == Visibility.Hidden && CanHandleInputsWhileHidden)) && ComputedIsEnabled && ComputedIsHitTestVisible
                                  && (!RecentDrawWasClipped || (Visibility == Visibility.Hidden && CanHandleInputsWhileHidden));
        var CanReceiveMouseInput = BaseCanReceiveInput && canParentReceiveMouseInput;

        // Components can overflow parent bounds — always recurse into them
        foreach (var Component in _componentsDrawBeforeBackground)
        {
            Component.ComputeTopmostHoveredElement(ComputedIsEnabled, ComputedIsHitTestVisible, CanReceiveMouseInput, unscaledMousePos, ref result);
        }

        foreach (var Component in _componentsDrawBeforeSelf)
        {
            Component.ComputeTopmostHoveredElement(ComputedIsEnabled, ComputedIsHitTestVisible, CanReceiveMouseInput, unscaledMousePos, ref result);
        }

        // Early-out: if mouse is outside this element's bounds, skip self-hover and visual children
        // (visual tree children are always clipped to the parent's content area)
        var mouseInBounds = ContainsUnscaledInputPoint(unscaledMousePos);

        if (mouseInBounds && CanReceiveMouseInput && ComputedIsHitTestVisible && !DisplayingWindow.HasModalWindow && IsHovered)
        {
            result = this;
        }

        foreach (var Component in _componentsDrawBeforeContents)
        {
            Component.ComputeTopmostHoveredElement(ComputedIsEnabled, ComputedIsHitTestVisible, CanReceiveMouseInput, unscaledMousePos, ref result);
        }

        // A render transform (ADR-0006) can move a descendant outside this element's bounds, so the bounds early-out is only
        // taken while no element of the desktop is transformed (the common case, gated by MGDesktop.ActiveRenderTransformCount).
        if (mouseInBounds || DesktopHasActiveRenderTransforms)
        {
            // Use indexed for loop to avoid IReadOnlyList enumerator allocation (Task 16)
            var vtc = GetVisualTreeChildren(false, true);
            for (var vtcIdx = 0; vtcIdx < vtc.Count; vtcIdx++)
            {
                vtc[vtcIdx].ComputeTopmostHoveredElement(ComputedIsEnabled, ComputedIsHitTestVisible, CanReceiveMouseInput, unscaledMousePos, ref result);
            }
        }

        foreach (var Component in _componentsDrawAfterContents)
        {
            Component.ComputeTopmostHoveredElement(ComputedIsEnabled, ComputedIsHitTestVisible, CanReceiveMouseInput, unscaledMousePos, ref result);
        }
    }

    public void Update(ElementUpdateArgs UA)
    {
        using var performanceScope = UIPerformanceProbe.BeginElementUpdate(this);
        var ComputedIsEnabled = UA.IsEnabled && IsEnabled;
        var ComputedIsSelected = UA.IsSelected || IsSelected;
        //  Y6: see the matching comment in ComputeTopmostHoveredElement -- the exiting state removes the element and its subtree (through
        //  UA, propagated to content children below) from mouse and keyboard eligibility without touching IsHitTestVisible.
        var ComputedIsHitTestVisible = UA.IsHitTestVisible && IsHitTestVisible && !_isExiting;

        Origin = UA.Offset;

        var UnscaledScreenBounds = ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, LayoutBounds);
        //FIX (Task 5): ActualLayoutBounds is computed by intersecting the received UA.ActualLayoutBounds
        //(which IS the parent's content-area bounds — see below) with this element's own unscaled screen bounds.
        //This correctly clips each element to the visible content area of its parent.
        //Note: UA.ActualLayoutBounds passed into this call is always the parent's content-area bounds (parent's
        //ActualLayoutBounds shrunk by the parent's Padding), computed just before calling UpdateContents below.
        //Components (border panels, title bars, etc.) receive the parent's full ActualLayoutBounds (not shrunk)
        //because components typically live outside or spanning the padding area.
        //An MGTabControl's HeadersPanel is a component, so it correctly receives the full bounds.
        if (IsWindow)
        {
            ActualLayoutBounds = UnscaledScreenBounds;
        }
        else
        {
            ActualLayoutBounds = Rectangle.Intersect(UA.ActualLayoutBounds, UnscaledScreenBounds);
        }

        // Fast path: element is fully clipped (off-viewport). Skip all expensive processing.
        // Exception: elements that can receive input while hidden still need a minimal update.
        if (!IsWindow && ActualLayoutBounds.Width == 0 && ActualLayoutBounds.Height == 0
            && !(Visibility == Visibility.Hidden && CanHandleInputsWhileHidden))
        {
            _CanReceiveMouseInput = false;
            _CanReceiveKeyboardInput = false;
            _inputStateDirty = true;  // ensure recompute when the element re-enters viewport
            HoverStartTime = null;
            VisualState = new(UI.PrimaryVisualState.Normal, UI.SecondaryVisualState.None);
            return;
        }

        // Fast path: element is fully clipped (off-viewport). Skip all expensive processing.
        // Exception: elements that can receive input while hidden still need a minimal update.
        if (!IsWindow && ActualLayoutBounds.Width == 0 && ActualLayoutBounds.Height == 0
            && !(Visibility == Visibility.Hidden && CanHandleInputsWhileHidden))
        {
            _CanReceiveMouseInput = false;
            _CanReceiveKeyboardInput = false;
            _inputStateDirty = true;  // ensure recompute when the element re-enters viewport
            HoverStartTime = null;
            VisualState = new(PrimaryVisualState.Normal, SecondaryVisualState.None);
            return;
        }

        UA = UA with {
            IsEnabled = ComputedIsEnabled, 
            IsSelected = ComputedIsSelected, 
            IsHitTestVisible = ComputedIsHitTestVisible, 
            ActualLayoutBounds = ActualLayoutBounds
        };
        //UA = new(UA.BA, ComputedIsEnabled, ComputedIsSelected, ComputedIsHitTestVisible, UA.Offset, this.ActualLayoutBounds);

        var desktop = GetDesktop();
        var hasKeyboardFocus = desktop?.FocusedKeyboardHandler == this;
        var shouldDisplayFocusedState = desktop?.IsFocusShown == true;
        var newPVS = ResolvePrimaryVisualState(ComputedIsEnabled, ComputedIsSelected, hasKeyboardFocus, shouldDisplayFocusedState);
        //  Resolved from DisplayingWindow (the window that actually displays this element and therefore assigns its HoveredElement/PressedElement),
        //  not SelfOrParentWindow (the window it was constructed with) - see Docs/decisions/0004-hit-test-occlusion-from-displaying-window.md.
        var displayingWindow = DisplayingWindow;
        var newSVS = ResolveSecondaryVisualState(
            ComputedIsHitTestVisible,
            displayingWindow.HasModalWindow,
            IsLMBPressed,
            IsSelfOrAncestorOf(displayingWindow.PressedElement),
            IsHovered,
            IsSelfOrAncestorOf(displayingWindow.HoveredElement),
            hasKeyboardFocus,
            //  The mouse over the focused element shows as over any other one, except while the keyboard or the gamepad drives.
            shouldDisplayFocusedState && desktop.ActiveInputMode != UIInputMode.Pointer);
        VisualState = new(newPVS, newSVS);
        _animationSlot?.VisualStatesOrNull?.Refresh();
        SyncBorderHighlightRun();

        ElementUpdateEventArgs UpdateEventArgs = null;

        BeginUpdateInternal(UA);
        RaiseUpdateEvent(OnBeginUpdate, UA, ref UpdateEventArgs);

        TickOwnBrushes(UA.BA);

        if (ComputedIsHitTestVisible && Visibility == Visibility.Visible &&
            (newSVS == SecondaryVisualState.Hovered || (IsHovered && newSVS == SecondaryVisualState.Pressed)))
        {
            HoverStartTime ??= DateTime.Now;
        }
        else
        {
            HoverStartTime = null;
        }

        if (!RecentDrawWasClipped && HoverStartTime.HasValue && !SelfOrParentWindow.HasModalWindow)
        {
            if (!TryGetToolTip(out var ToolTip))
            {
                ToolTip = this.ToolTip;
            }

            if (ToolTip != null && (ComputedIsEnabled || ToolTip.ShowOnDisabled))
            {
                var HoveredTime = DateTime.Now.Subtract(HoverStartTime.Value);
                if (HoveredTime >= ToolTip.ActualShowDelay)
                {
                    GetDesktop().QueuedToolTip = ToolTip;
                }
            }
        }

        // Optimisation (Task 14): skip input eligibility recomputation when nothing that affects it changed.
        // Mouse hit testing is clipped by the last draw result, but keyboard focus must remain stable for a
        // focused text editor even when part of its visual subtree was clipped.
        var parentCanMouse = CanInheritMouseInputFromParent();
        var parentCanKeyboard = Parent?._CanReceiveKeyboardInput ?? true;
        var hasModalWindow = SelfOrParentWindow?.HasModalWindow == true;
        if (_inputStateDirty ||
            ComputedIsEnabled != _cachedComputedEnabled ||
            ComputedIsHitTestVisible != _cachedComputedHtVisible ||
            parentCanMouse != _cachedParentCanReceiveMouse ||
            parentCanKeyboard != _cachedParentCanReceiveKeyboard ||
            hasModalWindow != _cachedHasModalWindow)
        {
            _inputStateDirty = false;
            var baseCanReceiveKeyboardInput = (Visibility == Visibility.Visible || (Visibility == Visibility.Hidden && CanHandleInputsWhileHidden)) && ComputedIsEnabled && ComputedIsHitTestVisible;
            var BaseCanReceiveMouseInput = baseCanReceiveKeyboardInput
                                           && (!RecentDrawWasClipped || (Visibility == Visibility.Hidden && CanHandleInputsWhileHidden));
            _CanReceiveMouseInput    = BaseCanReceiveMouseInput && parentCanMouse && !hasModalWindow;
            _CanReceiveKeyboardInput = baseCanReceiveKeyboardInput && parentCanKeyboard;
            _cachedComputedEnabled       = ComputedIsEnabled;
            _cachedComputedHtVisible     = ComputedIsHitTestVisible;
            _cachedParentCanReceiveMouse = parentCanMouse;
            _cachedParentCanReceiveKeyboard = parentCanKeyboard;
            _cachedHasModalWindow        = hasModalWindow;
        }

        BeginUpdateContentsInternal(UA);
        RaiseUpdateEvent(OnBeginUpdateContents, UA, ref UpdateEventArgs);

        // Compute the content-area bounds: ActualLayoutBounds shrunk by this element's Padding.
        // Content children (visual-tree children) are clipped to the content area so their
        // ActualLayoutBounds correctly excludes the padding region of their parent.
        // Components live outside or spanning the padding area, so they use the full bounds.
        // There is no special-case needed for MGTabControl: its HeadersPanel IS a component,
        // so it always receives the full (unpadded) bounds.
        // Clamp origin so ContentAreaBounds never exceeds ActualLayoutBounds
        // even when Padding is larger than the available Width/Height.
        var _cabX = Math.Min(ActualLayoutBounds.X + Padding.Left,  ActualLayoutBounds.Right);
        var _cabY = Math.Min(ActualLayoutBounds.Y + Padding.Top,   ActualLayoutBounds.Bottom);
        var ContentAreaBounds = new Rectangle(
            _cabX, _cabY,
            Math.Max(0, ActualLayoutBounds.Width  - Padding.Left - Padding.Right),
            Math.Max(0, ActualLayoutBounds.Height - Padding.Top  - Padding.Bottom));
        var UAForContents = UA with { ActualLayoutBounds = ContentAreaBounds };

        foreach (var Component in _componentsUpdateBeforeContents)
        {
            Component.Update(UA);               // components get the full (unpadded) bounds
        }

        UpdateContents(UAForContents);          // content children get the content-area bounds
        foreach (var Component in _componentsUpdateAfterContents)
        {
            Component.Update(UA);              // components get the full (unpadded) bounds
        }

        EndUpdateContentsInternal(UA);
        RaiseUpdateEvent(OnEndUpdateContents, UA, ref UpdateEventArgs);

        if (ComputedIsHitTestVisible)
        {
            //TODO: Need to improve performance of this method
            //  Maybe MouseHandler.HasSubscribedEvents should be cached and updated whenever an event if subscribed/unsubscribed
            //  This would allow MouseHandler.InvokeQueuedEvents() to return immediately in most cases after a trivial boolean check
            //  Some more testing shows that having 3k elements to draw and update seems fine on my computer if there's only about 500 input handlers to update
            //Maybe can also do something about ListBox/ContextMenu/ComboBox
            //      to consolidate their input handling into a single MouseHandler instead of separate ones for each list item
            var shouldUpdateMouseHandler = true;
            if (_MouseHandler != null && SelfOrParentWindow?.GetActiveMouseDragCaptureOwner() is MGElement activeMouseDragCaptureOwner)
            {
                // While a control owns the active mouse drag capture, unrelated siblings should not
                // keep processing hover/move events on every frame.
                shouldUpdateMouseHandler = activeMouseDragCaptureOwner.IsSelfOrAncestorOf(this)
                                           || IsSelfOrAncestorOf(activeMouseDragCaptureOwner);
            }

            if (shouldUpdateMouseHandler && _MouseHandler != null)
            {
                _MouseHandler.ManualUpdate();
            }

            _KeyboardHandler?.ManualUpdate();
        }
        UpdateSelf(UA);

        EndUpdateInternal(UA);
        RaiseUpdateEvent(OnEndUpdate, UA, ref UpdateEventArgs);
    }

    //  The four hooks below run what an element used to subscribe to its own update events for, at the same point of Update and before
    //  the event is raised, so before any subscriber outside of the element (they subscribe after the constructor ran). An element that
    //  subscribes to its own event makes every Update create an ElementUpdateEventArgs; a hook costs nothing.
    internal virtual void BeginUpdateInternal(ElementUpdateArgs UA) { }
    internal virtual void BeginUpdateContentsInternal(ElementUpdateArgs UA) { }
    internal virtual void EndUpdateContentsInternal(ElementUpdateArgs UA) { }
    internal virtual void EndUpdateInternal(ElementUpdateArgs UA) { }

    /// <summary>Raises one of the four update events. <paramref name="Args"/> is created at the first of them that has a subscriber and shared
    /// by the later ones of the same update, so an element whose update events have no subscriber allocates nothing per frame.</summary>
    private void RaiseUpdateEvent(EventHandler<ElementUpdateEventArgs> Handler, ElementUpdateArgs UA, ref ElementUpdateEventArgs Args)
    {
        if (Handler != null)
        {
            Args ??= new(this, UA);
            Handler(this, Args);
        }
    }

    protected virtual bool TryGetToolTip(out MGToolTip ToolTip)
    {
        ToolTip = null;
        return false;
    }
    protected virtual void UpdateContents(ElementUpdateArgs UA)
    {
        var inactiveChildren = GetVisualTreeChildren(true, false);
        for (var i = inactiveChildren.Count - 1; i >= 0; i--)
        {
            inactiveChildren[i].Update(UA.ChangeHitTestVisible(false));
        }

        var activeChildren = GetVisualTreeChildren(false, true);
        for (var i = activeChildren.Count - 1; i >= 0; i--)
        {
            activeChildren[i].Update(UA);
        }
    }

    public event EventHandler<ElementUpdateEventArgs> OnBeginUpdate;
    public event EventHandler<ElementUpdateEventArgs> OnEndUpdate;
    public event EventHandler<ElementUpdateEventArgs> OnBeginUpdateContents;
    public event EventHandler<ElementUpdateEventArgs> OnEndUpdateContents;

    public virtual void UpdateSelf(ElementUpdateArgs UA) { }
    #endregion Update

    #region Draw
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private ConditionalScaleTransform? _renderScale;
    /// <summary>A scale transform to apply to this <see cref="MGElement"/> when the appropriate condition is met. (such as <see cref="IsLMBPressed"/> is true)<para/>
    /// This scale transform only affects how the element is rendered, but not its layout, so it may result in overlapping elements. Uses the center of <see cref="LayoutBounds"/> as the scaling origin.<para/>
    /// Composed with <see cref="RenderTransform"/> at draw time and inverted by the hit-test (ADR-0006): the state-driven scale keeps the centre as its pivot whatever <see cref="Animation.UIRenderTransform.Origin"/> says.<para/>
    /// Default value: null</summary>
    public ConditionalScaleTransform? RenderScale
    {
        get => _renderScale;
        set
        {
            if (_renderScale != value)
            {
                var WasSet = _renderScale.HasValue;
                _renderScale = value;
                if (WasSet != value.HasValue)
                {
                    SelfOrParentWindow?.Desktop?.AdjustActiveRenderTransformCount(value.HasValue ? 1 : -1);
                }
                InvalidateHoverForRenderTransformChange();
                NotifyPropertyChanged(nameof(RenderScale));
            }

        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Animation.UILayoutTransition _layoutTransition;

    /// <summary>Opt-in settings for a layout transition (ADR-0011 decision 5): null by default. This is a settings object, never carrying an
    /// animated value itself -- reading or writing any animation target never opts this element in on its own; only a non-null value whose
    /// <see cref="Animation.UILayoutTransition.Duration"/> is greater than zero does, checked by <see cref="UpdateLayout"/> at the moment it
    /// would start a run.<para/>
    /// Setting a non-null value raises this element's desktop's sticky <see cref="MGDesktop.HasLayoutTransitions"/> flag at once when the
    /// element already has one; <see cref="SetParent"/> and <see cref="UpdateLayout"/> raise it too, for an element that already carries
    /// non-null settings when it gets (or first lays out on) a desktop whose flag is still down.</summary>
    public Animation.UILayoutTransition LayoutTransition
    {
        get => _layoutTransition;
        set
        {
            if (_layoutTransition != value)
            {
                _layoutTransition = value;
                if (value != null)
                {
                    SelfOrParentWindow?.Desktop?.MarkHasLayoutTransitions();
                }

                NotifyPropertyChanged(nameof(LayoutTransition));
            }
        }
    }

    #region Enter and Exit (Y6)
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Animation.UIEnterExitSettings _enterExit;

    /// <summary>Opt-in settings for an entry and exit animation driven by <see cref="Visibility"/> (ADR-0011 decision 6, Y6): null by default,
    /// a plain settings object with no side effect of its own -- only <see cref="Visibility"/>'s setter reads it, when it changes. See
    /// <see cref="Animation.UIEnterExitSettings"/> for what it configures and <see cref="PendingVisibility"/> for the value requested while an
    /// exit plays.</summary>
    public Animation.UIEnterExitSettings EnterExit
    {
        get => _enterExit;
        set
        {
            if (_enterExit != value)
            {
                _enterExit = value;
                NotifyPropertyChanged(nameof(EnterExit));
            }
        }
    }

    /// <summary>Sets the internal exiting state (ADR-0011 decision 6): never a write to the public <see cref="IsHitTestVisible"/>, read by
    /// <see cref="ComputeTopmostHoveredElement"/> and <see cref="Update"/>. Raises <see cref="_inputStateDirty"/> whether it is posed or
    /// lifted.</summary>
    private void SetIsExitingEnterExit(bool value)
    {
        if (_isExiting != value)
        {
            _isExiting = value;
            _inputStateDirty = true;
        }
    }

    /// <summary>Starts (or restarts) this element's exit run (ADR-0011 decision 6): called by <see cref="SetVisibility"/> once it has decided
    /// an exit should actually play, with <paramref name="requested"/> the <see cref="UI.Visibility"/> to apply when it ends. Cancels a run
    /// of the OPPOSITE direction left over from an interruption first, with <see cref="DetachEnterExitHandlers"/> so its own handler never
    /// reacts to that cancellation.</summary>
    private void PlayEnterExitExit(Visibility requested) => StartEnterExitExit(requested, null, EnterExit);

    /// <summary>Starts (or restarts) this element's exit run with a completion callback instead of a <see cref="UI.Visibility"/> write
    /// (ADR-0011 decision 6, Y7): the window lifecycle's own overload, used by <see cref="MGWindow.TryCloseWindow"/> and
    /// <see cref="MGWindow.RemoveNestedWindow"/> so a window's removal -- not a property write -- is what the exit's end triggers. The
    /// caller (<see cref="MGWindow"/>, through <see cref="TryPlayEnterExitExitForWindow"/>) has already checked <see cref="Animation.UIEnterExitSettings.HasExit"/> on
    /// <paramref name="settings"/> (Y8: the resolved settings -- the element's own <see cref="EnterExit"/>, or the theme's popup defaults --
    /// not necessarily <see cref="EnterExit"/> itself).</summary>
    private void PlayEnterExitExit(Action onExitFinished, Animation.UIEnterExitSettings settings) => StartEnterExitExit(null, onExitFinished, settings);

    /// <summary>The run machinery shared by both exit overloads above (ADR-0011 decision 6, generalized in Y7): exactly one of
    /// <paramref name="requestedVisibility"/> (Y6, a plain element) or <paramref name="onExitFinishedForWindow"/> (Y7, a window) is set, and
    /// <see cref="HandleEnterExitRunFinished"/> reads back whichever one <see cref="Animation.UIElementAnimationSlot.PendingExitCompletion"/>
    /// holds once the run ends. <paramref name="settings"/> (Y8) is the resolved settings to build the run from: the element's own
    /// <see cref="EnterExit"/> for the Y6 (plain element) path, or whichever <see cref="ResolveWindowEnterExit"/> returned for the window
    /// path.</summary>
    private void StartEnterExitExit(Visibility? requestedVisibility, Action onExitFinishedForWindow, Animation.UIEnterExitSettings settings)
    {
        var slot = _animationSlot ??= new Animation.UIElementAnimationSlot(this);

        if (slot.ActiveEnterExitRun is { } activeRun)
        {
            DetachEnterExitHandlers(activeRun);
            slot.ActiveEnterExitRun = null;
            if (activeRun.IsActive)
            {
                activeRun.Cancel();
            }
        }

        slot.IsExitingEnterExit = true;
        slot.PendingExitVisibility = requestedVisibility;
        slot.PendingExitCompletion = onExitFinishedForWindow;
        SetIsExitingEnterExit(true);
        NotifyPropertyChanged(nameof(PendingVisibility));

        var isFreshCycle = !slot.HasCapturedEnterExitBase;
        if (isFreshCycle)
        {
            CaptureEnterExitBase(slot);
        }

        var run = settings.ExitAnimation ?? Animation.UIEnterExitEffectFactory.Build(this, slot, settings, isEntry: false, isFreshCycle);
        if (run == null)
        {
            //  Defensive: HasExit already guarantees an explicit animation or a real effect+duration, so this should not happen.
            slot.IsExitingEnterExit = false;
            slot.PendingExitVisibility = null;
            slot.PendingExitCompletion = null;
            SetIsExitingEnterExit(false);
            if (requestedVisibility.HasValue)
            {
                SetVisibilityCore(requestedVisibility.Value);
            }
            else
            {
                onExitFinishedForWindow?.Invoke();
            }
            return;
        }

        slot.ActiveEnterExitRun = run;
        run.Completed += HandleEnterExitRunFinished;
        run.Cancelled += HandleEnterExitRunFinished;
        Animations.Start(run);
    }

    /// <summary>Starts (or restarts) this element's entry run (ADR-0011 decision 6): called by <see cref="SetVisibility"/> once
    /// <see cref="Visibility"/> is already <see cref="Visibility.Visible"/> and <see cref="Animation.UIEnterExitSettings.HasEnter"/> is true,
    /// and by the window opening paths (Y7, through <see cref="PlayEnterExitEntryForWindow"/>). A leftover exit run, if any, was already
    /// cancelled and detached by the caller (<see cref="SetVisibility"/> or <see cref="CancelActiveEnterExitExit"/>) before this runs.
    /// <paramref name="settings"/> (Y8) is the resolved settings to build the run from.</summary>
    private void PlayEnterExitEnter(Animation.UIEnterExitSettings settings)
    {
        var slot = _animationSlot ??= new Animation.UIElementAnimationSlot(this);

        if (slot.ActiveEnterExitRun is { } activeRun)
        {
            DetachEnterExitHandlers(activeRun);
            slot.ActiveEnterExitRun = null;
            if (activeRun.IsActive)
            {
                activeRun.Cancel();
            }
        }

        var isFreshCycle = !slot.HasCapturedEnterExitBase;
        if (isFreshCycle)
        {
            CaptureEnterExitBase(slot);
        }

        var run = settings.EnterAnimation ?? Animation.UIEnterExitEffectFactory.Build(this, slot, settings, isEntry: true, isFreshCycle);
        if (run == null)
        {
            return;
        }

        slot.ActiveEnterExitRun = run;
        run.Completed += HandleEnterExitRunFinished;
        run.Cancelled += HandleEnterExitRunFinished;
        Animations.Start(run);
    }

    /// <summary>Cancels this element's active exit run, if any, without restoring base values or notifying the run's own pending completion
    /// (ADR-0011 decision 6): the run is superseded, so whoever supersedes it (an entry, or a window reopened mid-exit) continues from the
    /// current values with no jump. Extracted out of <see cref="SetVisibility"/>'s own interruption branch in Y7 so
    /// <see cref="PlayEnterExitEntryForWindow"/> can reuse it. Returns false (nothing to do) when no exit is in progress.</summary>
    private bool CancelActiveEnterExitExit()
    {
        var slot = _animationSlot;
        if (slot == null || !slot.IsExitingEnterExit)
        {
            return false;
        }

        var exitRun = slot.ActiveEnterExitRun;
        slot.ActiveEnterExitRun = null;
        if (exitRun != null)
        {
            DetachEnterExitHandlers(exitRun);
            if (exitRun.IsActive)
            {
                exitRun.Cancel();
            }
        }

        slot.IsExitingEnterExit = false;
        slot.PendingExitVisibility = null;
        slot.PendingExitCompletion = null;
        SetIsExitingEnterExit(false);
        NotifyPropertyChanged(nameof(PendingVisibility));
        return true;
    }

    /// <summary>Windows (Y8): resolves the settings a window (also a tooltip, context menu or dropdown, all <see cref="IsWindow"/>) plays an
    /// entry or exit with: its own <see cref="EnterExit"/> when that has something for the requested direction (<see cref="Animation.UIEnterExitSettings.HasEnter"/>
    /// / <see cref="Animation.UIEnterExitSettings.HasExit"/>), else -- only for a window, and only when <see cref="MGTheme.Animation"/>'s
    /// <see cref="MGThemeAnimationSettings.Enabled"/> is true -- a settings object built from the theme's <c>Open</c>/<c>Close</c> popup
    /// group at THIS moment (no caching, no <c>OnThemeChanged</c> hook: a run this cheap to resolve does not justify one, and a theme change
    /// mid-run must not retroactively affect an already-resolved run). Never null when <see cref="EnterExit"/> itself is non-null; may be
    /// null only for a non-window element with no <see cref="EnterExit"/> (defensive -- every real caller already knows better).</summary>
    private Animation.UIEnterExitSettings ResolveWindowEnterExit(bool forEntry)
    {
        var explicitSettings = EnterExit;
        if (explicitSettings != null && (forEntry ? explicitSettings.HasEnter : explicitSettings.HasExit))
        {
            return explicitSettings;
        }

        //  A docking floating window (MGWindow.SuppressWindowEnterExit) is excluded from the whole window enter/exit machinery
        //  (Y7): its own explicit EnterExit, if any, is still honoured above, but it never gets a THEME default either.
        if (!IsWindow || (this as MGWindow)?.SuppressWindowEnterExit == true)
        {
            return explicitSettings;
        }

        var themeAnimation = GetTheme()?.Animation;
        if (themeAnimation is not { Enabled: true })
        {
            return explicitSettings;
        }

        return new Animation.UIEnterExitSettings
        {
            EnterEffect = themeAnimation.PopupEffect,
            ExitEffect = themeAnimation.PopupEffect,
            EnterDuration = themeAnimation.OpenDuration,
            ExitDuration = themeAnimation.CloseDuration,
            EnterEasing = Animation.Easing.UIEasing.TryGet(themeAnimation.OpenEasing, out var openEasing) ? openEasing : null,
            ExitEasing = Animation.Easing.UIEasing.TryGet(themeAnimation.CloseEasing, out var closeEasing) ? closeEasing : null,
        };
    }

    /// <summary>Windows (Y7): cancels a running exit, if any (superseded, no restore -- see <see cref="CancelActiveEnterExitExit"/>), then
    /// plays the entry when the resolved settings (Y8: <see cref="ResolveWindowEnterExit"/>) have one. Used by every window opening path
    /// (<see cref="MGWindow.AddNestedWindow"/>, a modal push, the per-frame root window detection, and -- Y8 -- a tooltip becoming
    /// <see cref="MGDesktop.ActiveToolTip"/> or a context menu opening) and by <see cref="MGWindow.AddNestedWindow"/> reopening a window
    /// whose exit is running -- both a fresh open and a reopen are the same call here, since cancelling a non-existent exit is a no-op.</summary>
    internal void PlayEnterExitEntryForWindow()
    {
        CancelActiveEnterExitExit();
        var settings = ResolveWindowEnterExit(forEntry: true);
        if (settings?.HasEnter == true)
        {
            PlayEnterExitEnter(settings);
        }
    }

    /// <summary>True while this element (a window, in practice) is playing an entry or exit run started through the window overload, or a Y6
    /// exit driven by <see cref="Visibility"/>: both share the same slot state. Covers every exit regardless of what ends it -- unlike
    /// <see cref="MGWindow.IsClosing"/> (Y12), which only holds for the narrower removal-bound case -- so this is what the input-suppression
    /// and occlusion checks (<see cref="MGWindow.OccludesUnscaledPosition"/>, its mouse handlers, the nested-window hover suppression) and the
    /// <see cref="MGWindow.AddNestedWindow"/>/<see cref="MGWindow.RemoveNestedWindow"/> carve-outs key on instead of <see cref="MGWindow.IsClosing"/>.</summary>
    internal bool IsPlayingEnterExitExit => _animationSlot?.IsExitingEnterExit == true;

    /// <summary>True while <see cref="IsPlayingEnterExitExit"/> is true AND the running exit will end by invoking a completion instead of
    /// merely applying a pending <see cref="Visibility"/> (Y12): set the moment <see cref="TryPlayEnterExitExitForWindow"/> starts a fresh
    /// window-removal exit, or the moment <see cref="AppendPendingExitCompletion"/> attaches a close request
    /// (<see cref="MGWindow.TryCloseWindow"/>) onto a <see cref="Visibility"/>-driven exit that was already playing. False for a plain Y6 exit
    /// that only carries a pending <see cref="Visibility"/>, and for no exit at all. Reset to false the instant the running exit is superseded
    /// (<see cref="CancelActiveEnterExitExit"/>, called by <see cref="PlayEnterExitEntryForWindow"/> when e.g. <see cref="MGWindow.AddNestedWindow"/>
    /// reopens a window mid-exit) or ends naturally (<see cref="HandleEnterExitRunFinished"/>), so it can never stay stuck raised on a window
    /// that is back in a list and visible. Backs <see cref="MGWindow.IsClosing"/>.</summary>
    internal bool IsPlayingRemovalBoundExit => _animationSlot is { IsExitingEnterExit: true, PendingExitCompletion: not null };

    /// <summary>Windows (Y8): true when this window (or tooltip, context menu, dropdown) would actually play an exit if
    /// <see cref="TryPlayEnterExitExitForWindow"/> were called right now -- an explicit <see cref="EnterExit"/> with
    /// <see cref="Animation.UIEnterExitSettings.HasExit"/>, or the theme's popup group when enabled. Used by <see cref="MGWindow.TryCloseWindow"/>
    /// to decide, BEFORE its own side effects (focus leaving at once, nested windows removed at once), whether it is taking the deferred-exit
    /// branch at all -- a plain pre-check, so it does not itself start anything.</summary>
    internal bool HasEffectiveWindowExit => ResolveWindowEnterExit(forEntry: false)?.HasExit == true;

    /// <summary>Windows (Y8): ends whichever exit is currently playing on this window at once -- no restore, no completion invoked -- for the
    /// case where a popup slot (<see cref="MGDesktop.ActiveToolTip"/>'s exiting slot, the context menu one, a submenu's) is about to be
    /// reused by a DIFFERENT instance: that other instance is not reopening this one, so unlike <see cref="PlayEnterExitEntryForWindow"/> no
    /// entry follows. A thin wrapper over <see cref="CancelActiveEnterExitExit"/> so <see cref="MGDesktop"/> and <see cref="MGContextMenu"/>
    /// (outside this class) can call it. A no-op when nothing is exiting.</summary>
    internal void CancelPlayingEnterExitExitForWindow() => CancelActiveEnterExitExit();

    /// <summary>Windows (Y7): starts this window's exit when the resolved settings (Y8: <see cref="ResolveWindowEnterExit"/>) have one,
    /// invoking <paramref name="onExitFinished"/> when it ends (naturally or cancelled from the outside) instead of writing
    /// <see cref="Visibility"/> -- the window-removal completion path that generalizes <see cref="HandleEnterExitRunFinished"/> beyond Y6's
    /// Visibility write (<see cref="MGWindow.TryCloseWindow"/>, <see cref="MGWindow.RemoveNestedWindow"/>, and -- Y8 -- a tooltip leaving
    /// <see cref="MGDesktop.ActiveToolTip"/> or a context menu closing). Returns false, and never calls <paramref name="onExitFinished"/>,
    /// when no exit is configured (explicitly, or through the theme), so the caller removes/disappears the popup at once as it always did.</summary>
    internal bool TryPlayEnterExitExitForWindow(Action onExitFinished)
    {
        var settings = ResolveWindowEnterExit(forEntry: false);
        if (settings?.HasExit != true)
        {
            return false;
        }

        PlayEnterExitExit(onExitFinished, settings);
        return true;
    }

    /// <summary>Windows (Y7-R1 fix, and Y12 for <see cref="MGWindow.TryCloseWindow"/>): chains <paramref name="extra"/> onto whichever exit is
    /// already playing on this window (a <see cref="Visibility"/>-driven Y6 exit as well as a window-removal one), instead of starting a new
    /// one, so <see cref="MGWindow.RemoveNestedWindow"/> can still remove a window whose exit was started by a plain Visibility write, and
    /// <see cref="MGWindow.TryCloseWindow"/> can close a window that is merely exiting through one, without restarting or doubling the run: for
    /// either, that exit's completion applies the pending <see cref="Visibility"/> first (unchanged), then runs the newly-chained removal
    /// (P2 regression fixed in Y7-R1). Setting <see cref="Animation.UIElementAnimationSlot.PendingExitCompletion"/> here is also what flips
    /// <see cref="IsPlayingRemovalBoundExit"/> (hence <see cref="MGWindow.IsClosing"/>) to true from this call on. A no-op call (nothing
    /// exiting) never happens in practice since every caller has already checked <see cref="IsPlayingEnterExitExit"/>, but is harmless if it
    /// did: <paramref name="extra"/> is simply never invoked.</summary>
    internal void AppendPendingExitCompletion(Action extra)
    {
        if (extra == null)
        {
            return;
        }

        var slot = _animationSlot;
        if (slot == null || !slot.IsExitingEnterExit)
        {
            return;
        }

        slot.PendingExitCompletion += extra;
    }

    private void DetachEnterExitHandlers(Animation.UIAnimation run)
    {
        run.Completed -= HandleEnterExitRunFinished;
        run.Cancelled -= HandleEnterExitRunFinished;
    }

    /// <summary>Captures <see cref="Animation.UIElementAnimationSlot.BaseOpacity"/>/<c>BaseScale</c>/<c>BaseTranslation</c>/<c>BaseOrigin</c>
    /// from the element's current values: called once per entry/exit cycle, only when it starts from rest (ADR-0011 decision 6). For a window
    /// (Y7), the scale and translation come from its own internal <see cref="EnterExitWindowScale"/>/<see cref="EnterExitWindowTranslation"/>
    /// draw transform instead of <see cref="RenderTransform"/> (a window does not honour it, ADR-0006), and <see cref="Animation.UIElementAnimationSlot.BaseOrigin"/>
    /// is left at its default since a window's pivot is always its own centre, never held/restored. Allocates <see cref="RenderTransform"/> on
    /// first access for a non-window element, like any other read of it.</summary>
    private void CaptureEnterExitBase(Animation.UIElementAnimationSlot slot)
    {
        slot.BaseOpacity = Opacity;
        if (IsWindow)
        {
            slot.BaseScale = EnterExitWindowScale;
            slot.BaseTranslation = EnterExitWindowTranslation;
        }
        else
        {
            slot.BaseScale = RenderTransform.Scale;
            slot.BaseTranslation = RenderTransform.Translation;
            slot.BaseOrigin = RenderTransform.Origin;
        }
        slot.HasCapturedEnterExitBase = true;
    }

    /// <summary>Ends the element's current entry/exit run, called for both <see cref="Animation.UIAnimation.Completed"/> and
    /// <see cref="Animation.UIAnimation.Cancelled"/>: releases the held <see cref="Animation.UIRenderTransform.Origin"/> (if any), forces the
    /// captured base values back on a cancellation (a natural completion already leaves the effect's own end values in place, which is what
    /// <see cref="Animation.UIAnimationFillBehavior.HoldEnd"/> is for), then -- if this was an exit -- clears the exiting state and invokes
    /// whichever completion <see cref="Animation.UIElementAnimationSlot.PendingExitCompletion"/> holds: the window removal callback (Y7) when
    /// set, or the pending <see cref="Visibility"/> write (Y6) otherwise. A stale event from a run this element has already detached
    /// (superseded, see <see cref="SetVisibility"/>/<see cref="PlayEnterExitEnter"/>/<see cref="StartEnterExitExit"/>) is ignored.</summary>
    private void HandleEnterExitRunFinished(object sender, EventArgs e)
    {
        var slot = _animationSlot;
        if (slot == null || !ReferenceEquals(slot.ActiveEnterExitRun, sender))
        {
            return;
        }

        var run = (Animation.UIAnimation)sender;
        DetachEnterExitHandlers(run);
        slot.ActiveEnterExitRun = null;

        var wasExiting = slot.IsExitingEnterExit;
        var wasCancelled = run.State == Animation.UIAnimationState.Cancelled;

        RestoreEnterExitOriginIfHeld(slot);
        if (!wasCancelled && !wasExiting)
        {
            //  A natural entry completion leaves the element visible at whatever its own run decided (an explicit EnterAnimation
            //  need not target the captured base): truly at rest, so the next cycle captures a fresh base (picking up any change
            //  the application made while it was visible), with nothing forced.
            slot.HasCapturedEnterExitBase = false;
        }
        else
        {
            //  Cancelled (entry or exit), or a natural exit completion: force the true base back on top of whatever the run's own
            //  end/KeepCurrent values left in place (ADR-0011 decision 6: an exit that completes naturally "restores the base
            //  values" just like one cancelled from the outside, so the element never comes back a ghost even when a later show
            //  uses a different effect that does not touch the same paths), and the next cycle starts fresh.
            ForceRestoreEnterExitBase(slot);
            slot.HasCapturedEnterExitBase = false;
        }

        if (wasExiting)
        {
            slot.IsExitingEnterExit = false;
            SetIsExitingEnterExit(false);

            //  Both can be set together since the Y7-R1 fix (a window-removal completion chained by AppendPendingExitCompletion onto
            //  a Y6 Visibility-driven exit that was already running, see RemoveNestedWindow): apply the pending Visibility write
            //  first, exactly as a plain Y6 exit always did, then invoke the completion so the removal still happens.
            if (slot.PendingExitVisibility.HasValue)
            {
                var pending = slot.PendingExitVisibility.Value;
                slot.PendingExitVisibility = null;
                SetVisibilityCore(pending);
            }

            var completion = slot.PendingExitCompletion;
            slot.PendingExitCompletion = null;
            completion?.Invoke();

            NotifyPropertyChanged(nameof(PendingVisibility));
        }
    }

    private void RestoreEnterExitOriginIfHeld(Animation.UIElementAnimationSlot slot)
    {
        if (slot.EnterExitOriginHeld)
        {
            RenderTransform.Origin = slot.BaseOrigin;
            slot.EnterExitOriginHeld = false;
        }
    }

    /// <summary>Writes the captured base opacity, scale and translation back (ADR-0011 decision 6: "a sortie annulee de l'exterieur ...
    /// restaure les valeurs de base"), the authoritative restore this element applies on top of whatever each child run's own
    /// <see cref="Animation.UIAnimationCancelBehavior.KeepCurrent"/> left in place. A window (Y7) restores its own internal draw transform
    /// instead of <see cref="RenderTransform"/>.</summary>
    private void ForceRestoreEnterExitBase(Animation.UIElementAnimationSlot slot)
    {
        if (!slot.HasCapturedEnterExitBase)
        {
            return;
        }

        Opacity = slot.BaseOpacity;
        if (IsWindow)
        {
            SetEnterExitWindowScale(slot.BaseScale);
            SetEnterExitWindowTranslation(slot.BaseTranslation);
        }
        else
        {
            RenderTransform.Scale = slot.BaseScale;
            RenderTransform.Translation = slot.BaseTranslation;
        }
    }

    /// <summary>The window's current internal enter/exit scale (Y7): <see cref="Vector2.One"/> (identity) when the window has never run
    /// one. Never allocates the animation slot.</summary>
    internal Vector2 EnterExitWindowScale => _animationSlot?.WindowTransformOrNull?.Scale ?? Vector2.One;

    /// <summary>The window's current internal enter/exit translation (Y7): <see cref="Vector2.Zero"/> (identity) when the window has never
    /// run one. Never allocates the animation slot.</summary>
    internal Vector2 EnterExitWindowTranslation => _animationSlot?.WindowTransformOrNull?.Translation ?? Vector2.Zero;

    /// <summary>The window's internal enter/exit draw transform (Y7), or null while it has never run one -- read by <see cref="MGWindow.Draw"/>
    /// to decide whether to push a transform at all. Never allocates the animation slot.</summary>
    internal Animation.UIWindowTransform EnterExitWindowTransformOrNull => _animationSlot?.WindowTransformOrNull;

    /// <summary>Writes <see cref="EnterExitWindowScale"/> (Y7): the target of the window's internal enter/exit scale run
    /// (<see cref="Animation.UIWindowEnterExitScaleTarget"/>).</summary>
    internal void SetEnterExitWindowScale(Vector2 value)
    {
        var slot = _animationSlot ??= new Animation.UIElementAnimationSlot(this);
        slot.EnsureWindowTransform().Scale = value;
    }

    /// <summary>Writes <see cref="EnterExitWindowTranslation"/> (Y7): the target of the window's internal enter/exit translation run
    /// (<see cref="Animation.UIWindowEnterExitTranslationTarget"/>).</summary>
    internal void SetEnterExitWindowTranslation(Vector2 value)
    {
        var slot = _animationSlot ??= new Animation.UIElementAnimationSlot(this);
        slot.EnsureWindowTransform().Translation = value;
    }
    #endregion Enter and Exit

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Animation.UIElementAnimationSlot _animationSlot;
    /// <summary>The animations owned by this element (ADR-0006): start one with <see cref="Animation.UIAnimationCollection.Start"/>; it is ticked
    /// by the <see cref="MGDesktop.Animations"/> manager of this element's desktop whatever the element's visibility, and cancelled when the element
    /// leaves the tree or its displaying window closes. Allocated on first access: an element that never animates carries one null reference.</summary>
    public Animation.UIAnimationCollection Animations => (_animationSlot ??= new Animation.UIElementAnimationSlot(this)).Animations;

    /// <summary>The transitions attached to this element (ADR-0006): a <see cref="Animation.UITransition{T}"/> added here interpolates every
    /// later change of its property (a local write, or the visual state for <c>RenderScale</c>) instead of snapping. Allocated on first access.</summary>
    public Animation.UITransitionCollection Transitions => (_animationSlot ??= new Animation.UIElementAnimationSlot(this)).Transitions;

    /// <summary>The named visual states of this element (ADR-0007): states with typed setters keyed by animation target path,
    /// resolved every frame after <see cref="VisualState"/> (Disabled, Checked, Selected, Pressed, Hover, Focused, Normal, the first defined one whose
    /// condition holds) and applied through the animation targets, so a transition on a setter's path interpolates the change. Allocated on first access.</summary>
    public Animation.States.UIVisualStateCollection VisualStates => (_animationSlot ??= new Animation.UIElementAnimationSlot(this)).VisualStates;

    /// <summary>The name of the named visual state currently applied, null when the element defines none or none matches.</summary>
    public string CurrentVisualStateName => _animationSlot?.VisualStatesOrNull?.Current;

    /// <summary>The per-element animation state, or null while the element has never animated.</summary>
    internal Animation.UIElementAnimationSlot AnimationSlotOrNull => _animationSlot;

    #region Border Highlight Run
    /// <summary>The name of the engine run <see cref="SyncBorderHighlightRun"/> hosts on <c>BorderBrush.Highlight.Progress</c> while this
    /// element's effective border brush (below any animation) is an <see cref="MGHighlightBorderBrush"/> with
    /// <see cref="MGHighlightBorderBrush.AutoStart"/> and <see cref="MGHighlightBorderBrush.IsEnabled"/> both true (ADR-0009).</summary>
    public const string BorderHighlightAnimationName = "BorderBrush.Highlight";

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Animation.UIAnimation _borderHighlightRun;

    /// <summary>True once <see cref="SyncBorderHighlightRun"/> has disabled the run-owned clone because <see cref="MGHighlightBorderBrush.StopOnMouseOver"/>
    /// or <see cref="MGHighlightBorderBrush.StopOnClick"/> fired (ADR-0009): like the previous behaviour, this does not clear itself back on
    /// mouse-out -- only <see cref="ResumeBorderHighlight"/> does.</summary>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _borderHighlightSuppressed;

    /// <summary>Re-evaluates the host-owned highlight run for this element's border, once per frame from <see cref="Update"/> (ADR-0009;
    /// see Docs/animation-architecture.md, Brushes animables). Cheap, and allocation-free, for the overwhelming common element whose
    /// effective border brush is not an <see cref="MGHighlightBorderBrush"/>: one <see cref="GetBorder"/> call and a couple of reads, no
    /// subscription to maintain.<para/>
    /// Reads the effective border brush BELOW any <c>Animation</c> contribution (<see cref="TryGetResolvedPilotValueExcluding{T}"/>) rather than
    /// the current effective value, so a base swap made while a run is active (which an active Animation contribution would otherwise shadow,
    /// see <see cref="MGBorder.OnBorderBrushChanged"/>'s doc) is still noticed every frame: replacing the base with a non-highlight brush cancels
    /// the run and releases the contribution so the new base reappears. This run does not share a conflict key with a colour animation on
    /// <c>BorderBrush</c> (see <see cref="HighlightRun"/>'s own doc for why); the two are refused, not swapped, if both are attempted at
    /// once.</summary>
    private void SyncBorderHighlightRun()
    {
        var border = GetBorder();
        if (border == null)
        {
            return;
        }

        if (IsComponent)
        {
            //  This element is itself a sub-component of another element (e.g. an MGButton's own internal MGBorder,
            //  where GetBorder() unconditionally returns "this" -- MGBorder.GetBorder() => this): the OWNER (ComponentParent)
            //  is what an app or a colour animation addresses through the GetBorder() facade (RequireBorder(element) =
            //  element.GetBorder() everywhere else in the engine, matching this design's Owner = outer element), and hosts the
            //  run itself through its own Update -> SyncBorderHighlightRun call. Hosting it here too would start a second,
            //  independent run on the same clone's slot that nothing here ever cancels together with the owner's.
            return;
        }

        if (!IsWindow && Parent == null)
        {
            //  Detached (see this method's own doc): stop advancing but keep the pose -- the clone, if any, is left exactly where it
            //  was, contribution untouched, and OnParentChanged fires again on re-attach to restart from there.
            if (_borderHighlightRun is { IsActive: true } detachedRun)
            {
                detachedRun.Cancel();
            }
            _borderHighlightRun = null;
            return;
        }

        var hasBase = TryGetResolvedPilotValueExcluding<IBorderBrush>(UIPilotProperty.BorderBrush, UIValueSlot.Whole, UIValueSourceKind.Animation, out var below);
        if (!hasBase || below is not MGHighlightBorderBrush baseHighlight)
        {
            if (_borderHighlightRun is { IsActive: true } activeRun)
            {
                activeRun.Cancel();
            }
            _borderHighlightRun = null;
            _borderHighlightSuppressed = false;

            if (hasBase && border.BorderBrush is MGHighlightBorderBrush)
            {
                //  An orphaned clone from a torn-down run still shadows the (now non-highlight) base under Animation: release it so the
                //  new base becomes effective (ACCEPTANCE 5: replacing the border brush by a uniform brush cancels the run).
                ClearPilotSource(UIPilotProperty.BorderBrush, UIValueSlot.Whole, UIValueSourceKind.Animation);
            }

            return;
        }

        if (_borderHighlightRun is { IsActive: true } run)
        {
            //  Base configuration reaches the run-owned clone every frame, not just at Begin: a base
            //  swap to a different MGHighlightBorderBrush, or a live edit of an unfrozen base's own properties, must still be visible on
            //  the clone that is actually drawn -- EnsureClone (BorderBrushHighlightProgressTarget) deliberately keeps reusing the same
            //  clone instance across ticks once one exists, so nothing else re-reads the base's configuration onto it. AnimationProgress
            //  and IsEnabled are excluded: both are run/suppression-owned state handled below, not base configuration. baseHighlight is
            //  never the clone itself here (a clone is a Copy(), never ReferenceEquals to its base), so this never targets a frozen
            //  instance's own setters.
            if (border.BorderBrush is MGHighlightBorderBrush activeClone && !ReferenceEquals(activeClone, baseHighlight))
            {
                activeClone.CopyConfigurationFrom(baseHighlight);
            }

            if (!baseHighlight.IsEnabled)
            {
                //  IsEnabled = false on the (live, unfrozen) base while the run is active: stop and freeze the pose (ACCEPTANCE 1:
                //  no run, highlight not drawn) -- disables the clone itself since that is what the brush's own Draw checks, so it
                //  actually stops being drawn rather than just stop advancing. Unlike StopOnMouseOver/StopOnClick below, this is not
                //  latched through _borderHighlightSuppressed: IsEnabled going back to true restarts it on its own next frame, no
                //  ResumeBorderHighlight call needed, matching the previous Update() gate of "if (IsEnabled)".
                if (border.BorderBrush is MGHighlightBorderBrush disabledClone)
                {
                    disabledClone.IsEnabled = false;
                }
                run.Cancel();
                return;
            }

            //  StopOnMouseOver/StopOnClick: evaluated only while a run is active (no cost otherwise), against THIS element's own visual
            //  state -- Target is obsolete. Disables the clone (not the shared/frozen base) and does not auto re-enable, matching the
            //  previous behaviour; ResumeBorderHighlight is the only way back.
            if (border.BorderBrush is MGHighlightBorderBrush clone && clone.IsEnabled &&
                ((baseHighlight.StopOnMouseOver && VisualState.Secondary == SecondaryVisualState.Hovered) ||
                 (baseHighlight.StopOnClick && VisualState.Secondary == SecondaryVisualState.Pressed)))
            {
                clone.IsEnabled = false;
                _borderHighlightSuppressed = true;
                run.Cancel();
                return;
            }

            //  A live CycleDuration edit while the run is active: the previous Update() recomputed CycleDuration every
            //  frame, so a duration change applied on the next frame -- cancel and restart from the current progress with the new
            //  duration rather than silently keeping the value the run was started with.
            var expectedDuration = baseHighlight.CycleDuration > TimeSpan.Zero ? baseHighlight.CycleDuration : TimeSpan.FromSeconds(1.0);
            if (run.Duration != expectedDuration)
            {
                var liveProgress = border.BorderBrush is MGHighlightBorderBrush liveClone ? liveClone.AnimationProgress : baseHighlight.AnimationProgress;
                run.Cancel();
                StartBorderHighlightRun(liveProgress, baseHighlight.CycleDuration);
            }

            return;
        }

        if (_borderHighlightSuppressed || !baseHighlight.AutoStart || !baseHighlight.IsEnabled)
        {
            return;
        }

        if (GetDesktop()?.Animations == null)
        {
            //  No desktop yet: retried next frame, once attached.
            return;
        }

        var existingBrush = border.BorderBrush as MGHighlightBorderBrush;
        if (existingBrush != null && !ReferenceEquals(existingBrush, baseHighlight))
        {
            //  A run-owned clone left over from an earlier run (a base IsEnabled toggle, StopOnMouseOver/StopOnClick suppression, or a
            //  replaced run adopted per EnsureClone's own doc), about to be resumed on the same clone instance (StartBorderHighlightRun
            //  below does not re-clone): sync its configuration from the current base first, same as the active-run branch above, so a
            //  base swap or a live edit made while the run was stopped is not lost. Never touches baseHighlight itself (the very first
            //  start, before any clone exists, has border.BorderBrush == baseHighlight, which may be frozen).
            existingBrush.CopyConfigurationFrom(baseHighlight);

            if (!existingBrush.IsEnabled)
            {
                //  Re-enable it so the resumed run is actually drawn again, since MGHighlightBorderBrush.Draw checks its own IsEnabled.
                existingBrush.IsEnabled = true;
            }
        }

        var startProgress = existingBrush?.AnimationProgress ?? baseHighlight.AnimationProgress;

        if (border.BorderBrush is not MGHighlightBorderBrush && border.BorderBrush != null)
        {
            //  The effective (with-animation) border brush is neither empty nor a highlight brush while the true base (below the
            //  animation) is one: a different animation already owns the Whole/Animation slot with a non-highlight effective value
            //  (e.g. a colour animation on BorderBrush started before this base became a highlight brush -- HighlightRun's own doc,
            //  ADR-0009). Starting the host run now would make BorderBrushHighlightProgressTarget's RequireCurrent throw the moment
            //  UIAnimation.Begin reads the current value, since the effective brush would still not be a highlight one at that
            //  point -- and that throw would come from inside this per-frame, caller-less call, taking down the whole desktop's
            //  Update() rather than being refused back to an application Start call. So this direction of the same conflict is
            //  refused silently instead: retried next frame, and actually starts once the other animation ends and releases the
            //  slot (or is cancelled), matching "refused, not swapped" without a caller able to catch anything.
            return;
        }

        StartBorderHighlightRun(startProgress, baseHighlight.CycleDuration);
    }

    private void StartBorderHighlightRun(double startProgress, TimeSpan cycleDuration)
    {
        var run = new HighlightRun
        {
            From = startProgress,
            To = startProgress + 1.0,
            Duration = cycleDuration > TimeSpan.Zero ? cycleDuration : TimeSpan.FromSeconds(1.0),
            Easing = Animation.Easing.UIEasing.Linear,
            Name = BorderHighlightAnimationName,
            RepeatForever = true,
            FillBehavior = Animation.UIAnimationFillBehavior.HoldEnd,
            CancelBehavior = Animation.UIAnimationCancelBehavior.KeepCurrent,
            InheritsBaseValue = false,
        };
        _borderHighlightRun = run;
        Animations.Start(run);
    }

    /// <summary>Re-enables the run-owned clone and restarts the host's highlight run after <see cref="MGHighlightBorderBrush.StopOnMouseOver"/>
    /// or <see cref="MGHighlightBorderBrush.StopOnClick"/> stopped it (ADR-0009). A no-op while nothing is suppressed.</summary>
    public void ResumeBorderHighlight()
    {
        if (!_borderHighlightSuppressed)
        {
            return;
        }

        _borderHighlightSuppressed = false;
        if (GetBorder()?.BorderBrush is MGHighlightBorderBrush clone)
        {
            clone.IsEnabled = true;
        }

        SyncBorderHighlightRun();
    }

    /// <summary>The engine run behind the highlight border brush's <c>AnimationProgress</c> (ADR-0009): linear 0..1 over the brush's
    /// <see cref="MGHighlightBorderBrush.CycleDuration"/>, repeating forever.<para/>
    /// Does NOT share the colour <c>BorderBrush</c> path's conflict key, despite both ultimately writing the same Whole/Animation slot
    /// through a run-owned clone (a design considered and rejected -- see Docs/decisions/0009-animation-v4-freezable-brushes.md): the
    /// the pre-existing <c>UIColorAnimationTargets.BorderBrushTarget.GetValue</c> and this run's own
    /// <c>BorderBrushHighlightProgressTarget.GetValue</c> both read the CURRENT effective border brush at <c>OnStarting</c>, not the value
    /// below the animation; the manager's one-animation-per-(owner,path) rule cancels a same-key predecessor with
    /// <see cref="Animation.UIAnimationCancelBehavior.KeepCurrent"/> (its clone stays as the effective value, not restored), so sharing a
    /// key would make whichever animation starts second immediately fail its own strict type check against the OTHER one's leftover clone
    /// -- in both directions. Since a uniform-over-solid border and an <see cref="MGHighlightBorderBrush"/> base are mutually exclusive
    /// anyway (an element's Whole slot base is one or the other, never both), an application actually running a colour animation on
    /// <c>BorderBrush</c> while this run is active is refused with the type check's existing, already-clear exception rather than silently
    /// swapped -- there is no in-perimeter way to make that swap safe. A forced restore (element detached, window closed,
    /// <see cref="Animation.UIAnimationCollection.Clear"/>) keeps the current progress, like <c>DurationRun</c>/<c>TextRevealRun</c>
    /// (<see cref="MGProgressButton"/>, <see cref="MGTextBlock"/>) do for their own engine-owned runs.</summary>
    private sealed class HighlightRun : Animation.UIPropertyAnimation<double>
    {
        public HighlightRun() : base(Animation.Targets.UIBuiltInAnimationTargets.Paths.BorderBrushHighlightProgress) { }

        protected internal override void OnRestoreBaseValue() { }
    }
    #endregion Border Highlight Run

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private Animation.UIRenderTransform _renderTransform;

    /// <summary>The render-only transform of this element (translation, scale, rotation, origin; ADR-0006): applied when the element is drawn,
    /// inverted by the hit-test, never consulted by the layout. Allocated on first access, so an element that never reads this property costs nothing.<para/>
    /// Semantics of NoesisGUI and WPF: relative origin with (0, 0) = top-left by default, rotation in degrees. Not honoured on an <see cref="MGWindow"/>
    /// (a window keeps <see cref="MGWindow.Scale"/>); the state-driven <see cref="RenderScale"/> is composed with it around the element's centre.<para/>
    /// See also: <see cref="Animation.UIRenderTransform"/></summary>
    public Animation.UIRenderTransform RenderTransform
    {
        get
        {
            if (_renderTransform == null)
            {
                _renderTransform = new();
                _renderTransform.PropertyChanged += HandleRenderTransformPropertyChanged;
            }

            return _renderTransform;
        }
    }

    /// <summary>True while <see cref="RenderTransform"/> has been accessed and is not the identity (never true for an <see cref="MGWindow"/>).</summary>
    internal bool HasActiveRenderTransform { get; private set; }

    private void HandleRenderTransformPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        var IsActive = !IsWindow && !_renderTransform.IsIdentity;
        if (IsActive != HasActiveRenderTransform)
        {
            HasActiveRenderTransform = IsActive;
            SelfOrParentWindow?.Desktop?.AdjustActiveRenderTransformCount(IsActive ? 1 : -1);
        }

        InvalidateHoverForRenderTransformChange();

        NotifyPropertyChanged(nameof(RenderTransform));
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _hasActiveLayoutOffset;

    /// <summary>True while this element's layout transform (ADR-0011 decision 5: <see cref="Animation.UILayoutTransform.Offset"/> and, since
    /// Y5, <see cref="Animation.UILayoutTransform.Scale"/>) is not the identity. Never true for an <see cref="MGWindow"/>: a window never
    /// starts its own run (see <see cref="UpdateLayout"/>), so <see cref="SetLayoutOffset"/>/<see cref="SetLayoutScale"/> are never called on
    /// one.</summary>
    internal bool HasActiveLayoutOffset => _hasActiveLayoutOffset;

    /// <summary>The current layout-transition offset (ADR-0011 decision 5; <see cref="Animation.UILayoutTransform.Offset"/>), zero when the
    /// element never opted in or its run is not active. Read by <see cref="Animation.UILayoutTransitionOffsetTarget.GetValue"/> and by
    /// <see cref="TryGetRenderTransformMatrix"/>; never allocates the animation slot.</summary>
    internal Vector2 LayoutOffset => _animationSlot?.LayoutTransformOrNull?.Offset ?? Vector2.Zero;

    /// <summary>The current layout-transition scale (Y5; <see cref="Animation.UILayoutTransform.Scale"/>), <see cref="Vector2.One"/> when the
    /// element never opted into <see cref="Animation.UILayoutTransition.AnimateSize"/> or its size run is not active. Read by
    /// <see cref="Animation.UILayoutTransitionScaleTarget.GetValue"/> and by <see cref="TryGetRenderTransformMatrix"/>; never allocates the
    /// animation slot.</summary>
    internal Vector2 LayoutScale => _animationSlot?.LayoutTransformOrNull?.Scale ?? Vector2.One;

    /// <summary>Writes the layout-transition offset (ADR-0011 decision 5) through the counting setter shared by the internal offset run's
    /// unregistered target. See <see cref="RefreshActiveLayoutTransformState"/> for the shared identity/counter bookkeeping.</summary>
    internal void SetLayoutOffset(Vector2 value)
    {
        var Slot = _animationSlot ??= new Animation.UIElementAnimationSlot(this);
        Slot.EnsureLayoutTransform().Offset = value;
        RefreshActiveLayoutTransformState();
    }

    /// <summary>Writes the layout-transition scale (Y5) through the counting setter shared by the internal size run's unregistered target.
    /// See <see cref="RefreshActiveLayoutTransformState"/> for the shared identity/counter bookkeeping.</summary>
    internal void SetLayoutScale(Vector2 value)
    {
        var Slot = _animationSlot ??= new Animation.UIElementAnimationSlot(this);
        Slot.EnsureLayoutTransform().Scale = value;
        RefreshActiveLayoutTransformState();
    }

    /// <summary>Recomputes <see cref="HasActiveLayoutOffset"/> from the combined identity of <see cref="Animation.UILayoutTransform.Offset"/>
    /// and <see cref="Animation.UILayoutTransform.Scale"/> (Y5) after either was written, adjusting
    /// <see cref="MGDesktop.ActiveRenderTransformCount"/> exactly like <see cref="RenderTransform"/> and <see cref="RenderScale"/> when the
    /// combined state crosses identity -- one contribution per element for both fields together, never two -- and invalidates hover.</summary>
    private void RefreshActiveLayoutTransformState()
    {
        var IsActive = !(_animationSlot?.LayoutTransformOrNull?.IsIdentity ?? true);
        if (IsActive != _hasActiveLayoutOffset)
        {
            _hasActiveLayoutOffset = IsActive;
            SelfOrParentWindow?.Desktop?.AdjustActiveRenderTransformCount(IsActive ? 1 : -1);
        }

        InvalidateHoverForRenderTransformChange();
    }

    /// <summary>The state-driven scale of <see cref="RenderScale"/> for the current <see cref="VisualState"/>, ignoring the animated override
    /// (the underlying value a <c>RenderScale</c> transition heads to). False when there is none.</summary>
    internal bool TryGetStateScaleWithoutOverride(out float Scale)
    {
        if (_renderScale.HasValue && _renderScale.Value.TryGetScale(VisualState, out Scale))
        {
            return true;
        }

        Scale = 1.0f;
        return false;
    }

    /// <summary>The effective state-driven scale (<see cref="RenderScale"/> for the current <see cref="VisualState"/>). False when there is none.</summary>
    internal virtual bool TryGetEffectiveStateScale(out float Scale)
    {
        if (_animationSlot?.StateScaleOverride is float Override)
        {
            Scale = Override;
            return true;
        }

        if (_renderScale.HasValue && _renderScale.Value.TryGetScale(VisualState, out Scale))
        {
            return true;
        }

        Scale = 1.0f;
        return false;
    }


    /// <summary>Sets or clears the animated override of the state-driven scale (the <c>RenderScale</c> animation target): while set, it
    /// shadows <see cref="RenderScale"/> for the current state in the draw composition and the hit-test, and counts as an active render transform.</summary>
    internal void SetStateScaleOverride(float? Value)
    {
        var Slot = _animationSlot ??= new Animation.UIElementAnimationSlot(this);
        var WasSet = Slot.StateScaleOverride.HasValue;
        if (Slot.StateScaleOverride == Value)
        {
            return;
        }

        Slot.StateScaleOverride = Value;
        if (WasSet != Value.HasValue)
        {
            SelfOrParentWindow?.Desktop?.AdjustActiveRenderTransformCount(Value.HasValue ? 1 : -1);
        }

        InvalidateHoverForRenderTransformChange();
    }

    /// <summary>Builds the render-only matrix of this element for its bounds in unscaled screen space (the space of <see cref="ElementDrawArgs.Offset"/>
    /// and of the input hit-test): the state-driven scale around the centre, then <see cref="RenderTransform"/> around its origin, then the
    /// layout transition (ADR-0011 decision 5: scale around the top-left corner of <paramref name="UnscaledBounds"/>, since Y5, then the
    /// offset) -- appended last, so it moves the already-transformed element as a whole and composes with an application animation on
    /// <see cref="RenderTransform"/> instead of fighting it.
    /// Returns false, and the identity, when nothing needs to be pushed.</summary>
    internal bool TryGetRenderTransformMatrix(Rectangle UnscaledBounds, out Matrix transform)
    {
        var HasStateScale = TryGetEffectiveStateScale(out var StateScale) && Math.Abs(StateScale - 1.0f) > Animation.UIRenderTransform.IdentityEpsilon;
        var HasTransform = HasActiveRenderTransform;
        var HasLayoutTransform = _hasActiveLayoutOffset;
        if (!HasStateScale && !HasTransform && !HasLayoutTransform)
        {
            transform = Matrix.Identity;
            return false;
        }

        transform = HasStateScale ? Animation.UIRenderTransform.CreateCenteredScale(UnscaledBounds, StateScale) : Matrix.Identity;
        if (HasTransform)
        {
            var Local = _renderTransform.ToMatrix(UnscaledBounds);
            transform = HasStateScale ? transform * Local : Local;
        }

        if (HasLayoutTransform)
        {
            var Offset = LayoutOffset;
            var Scale = LayoutScale;
            var HasLayoutScale = Math.Abs(Scale.X - 1f) > Animation.UIRenderTransform.IdentityEpsilon || Math.Abs(Scale.Y - 1f) > Animation.UIRenderTransform.IdentityEpsilon;
            if (HasLayoutScale)
            {
                //  Scale around the top-left corner of the NEW bounds, then translate: T(-newTopLeft) * S(scale) * T(newTopLeft + offset).
                float PivotX = UnscaledBounds.Left;
                float PivotY = UnscaledBounds.Top;
                transform *= Matrix.CreateTranslation(-PivotX, -PivotY, 0) * Matrix.CreateScale(Scale.X, Scale.Y, 1f) * Matrix.CreateTranslation(PivotX + Offset.X, PivotY + Offset.Y, 0);
            }
            else
            {
                transform *= Matrix.CreateTranslation(Offset.X, Offset.Y, 0);
            }
        }

        return true;
    }

    /// <summary>Maps an unscaled screen position into the local space of this element's own render transform (state scale and
    /// <see cref="RenderTransform"/>), applying the inverse of the ancestors' transforms first, outermost first, as the draw composes them.
    /// Returns the input unchanged when no element of this desktop has a transform (gated by <see cref="MGDesktop.ActiveRenderTransformCount"/>).</summary>
    internal Vector2 ToLocalUnscaledPoint(Vector2 UnscaledScreenPosition)
    {
        var Desktop = SelfOrParentWindow?.Desktop;
        if (Desktop == null || Desktop.ActiveRenderTransformCount == 0)
        {
            return UnscaledScreenPosition;
        }

        ApplyInverseRenderTransforms(ref UnscaledScreenPosition);
        return UnscaledScreenPosition;
    }

    /// <summary>True while at least one element of this desktop has a render transform in effect (see <see cref="MGDesktop.ActiveRenderTransformCount"/>).</summary>
    private bool DesktopHasActiveRenderTransforms => (SelfOrParentWindow?.Desktop?.ActiveRenderTransformCount ?? 0) > 0;

    /// <summary>A changed render transform moves pixels under a still mouse: ask the displaying window to recompute its hovered and pressed elements.</summary>
    private void InvalidateHoverForRenderTransformChange()
    {
        var Window = DisplayingWindow;
        if (Window != null)
        {
            Window.InvalidatePressedAndHoveredElements = true;
        }
    }

    private void ApplyInverseRenderTransforms(ref Vector2 UnscaledPosition)
    {
        Parent?.ApplyInverseRenderTransforms(ref UnscaledPosition);
        TryApplyInverseRenderTransform(ref UnscaledPosition);
    }

    /// <summary>Applies the inverse of this element's own render transform, if any (including the layout-transition offset, ADR-0011
    /// decision 5), to a position in unscaled screen space.</summary>
    private void TryApplyInverseRenderTransform(ref Vector2 UnscaledPosition)
    {
        if (!HasActiveRenderTransform && !_renderScale.HasValue && _animationSlot?.StateScaleOverride == null && !_hasActiveLayoutOffset)
        {
            return;
        }

        var UnscaledBounds = ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, LayoutBounds);
        if (TryGetRenderTransformMatrix(UnscaledBounds, out var Transform))
        {
            UnscaledPosition = Vector2.Transform(UnscaledPosition, Matrix.Invert(Transform));
        }
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _recentDrawWasClipped;
    /// <summary>True if the most recent Draw call resulted in this <see cref="MGElement"/> not being drawn, due to one of the following reasons:<para/>
    /// It was out-of-bounds (See: <see cref="ClipToBounds"/>, <see cref="GraphicsDevice.ScissorRectangle"/>, <see cref="RasterizerState.ScissorTestEnable"/>)<br/>
    /// It was not visible (See: <see cref="Visibility"/>)<br/>
    /// It had no geometry (See: <see cref="LayoutBounds"/>, Width and/or Height = 0)</summary>
    public bool RecentDrawWasClipped
    {
        get => _recentDrawWasClipped;
        private set
        {
            if (_recentDrawWasClipped != value)
            {
                _recentDrawWasClipped = value;
                _inputStateDirty = true;
                NotifyPropertyChanged(nameof(RecentDrawWasClipped));
            }
        }
    }

    protected Rectangle TransformClipBounds(ElementDrawArgs DA, Rectangle bounds)
        => bounds.GetTranslated(DA.Offset).CreateTransformedBoundsF(DA.DT.CurrentSettings.Transform).RoundUp();

    //  The name of the contents clip of the element, built once: a name built at each draw would be a new string per frame.
    private string _ContentsClipDebugName;

    internal string ContentsClipDebugName => _ContentsClipDebugName ??= $"{ElementType}.Contents";

    protected ClipDefinition CreateRoundedClipDefinition(Rectangle targetBounds, MGCornerRadius cornerRadius, MGBoxGeometry geometry,
        string debugName, bool allowRectangleFallback = false)
        => ClipDefinition.RoundedRectangle(targetBounds, cornerRadius.ToClipCornerRadius(), geometry: geometry.ToClipGeometry(),
            intersectWithCurrentClip: true, allowRectangleFallback: allowRectangleFallback, debugName: debugName);

    protected ClipDefinition CreateRoundedClipDefinition(Rectangle targetBounds, MGCornerRadius cornerRadius, ClipGeometry geometry,
        string debugName, bool allowRectangleFallback = false)
        => ClipDefinition.RoundedRectangle(targetBounds, cornerRadius.ToClipCornerRadius(), geometry: geometry,
            intersectWithCurrentClip: true, allowRectangleFallback: allowRectangleFallback, debugName: debugName);

    protected ClipDefinition CreateGeometryClipDefinition(Rectangle targetBounds, MGUI.Shared.Rendering.Clipping.ClipGeometry geometry,
        string debugName, bool allowRectangleFallback = false)
        => ClipDefinition.ArbitraryGeometry(targetBounds, geometry, intersectWithCurrentClip: true,
            allowRectangleFallback: allowRectangleFallback, debugName: debugName);

    /// <summary>The contents clip of an element that has a border: the inside of the border, which follows the rounded corners of the background when it has them. A rectangle when
    /// the inside is one (no object is made for it), a definition named <paramref name="debugName"/> when it is rounded.</summary>
    internal ElementClipRequest GetBorderBackedContentsClip(ElementDrawArgs DA, Rectangle layoutBounds, string debugName)
    {
        if (!HasBorder)
        {
            return ElementClipRequest.None;
        }

        if (!TryGetRoundedBackgroundShapeAndGeometry(layoutBounds, out var backgroundShape, out var backgroundGeometry, false))
        {
            var backgroundBounds = GetBackgroundBounds(layoutBounds);
            return ElementClipRequest.Rectangle(TransformClipBounds(DA, backgroundBounds));
        }

        var clipBounds = TransformClipBounds(DA, backgroundShape.OuterBounds);
        if (backgroundShape.InnerCornerRadius.IsZero)
        {
            return ElementClipRequest.Rectangle(clipBounds);
        }

        ClipDefinition clip = _roundedBoxMemo.FindClip(backgroundGeometry, clipBounds, DA.Offset, debugName)
            ?? _roundedBoxMemo.StoreClip(CreateRoundedClipDefinition(clipBounds, backgroundShape.InnerCornerRadius,
                    backgroundGeometry.ToClipGeometry(DA.Offset), debugName, allowRectangleFallback: true),
                backgroundGeometry, clipBounds, DA.Offset, debugName);
        return ElementClipRequest.FromDefinition(clip);
    }

    //  The rectangle definition CreateBorderBackedContentsClipDefinition made last: a ClipDefinition is immutable, so it stands in for a new one while the bounds
    //  and the name are the same (a control that does not move draws every frame with the same clip).
    private ClipDefinition _CachedBorderBackedRectangleClipDefinition;

    /// <summary><see cref="GetBorderBackedContentsClip"/> for a control that pushes the clip itself, with <see cref="IUIRenderContext.PushClipTemporary"/>: the rectangle is a
    /// definition, a new one when its bounds or its name change. Null when there is no border.</summary>
    protected ClipDefinition CreateBorderBackedContentsClipDefinition(ElementDrawArgs DA, Rectangle layoutBounds, string debugName)
    {
        ElementClipRequest clip = GetBorderBackedContentsClip(DA, layoutBounds, debugName);
        if (clip.Kind != ElementClipKind.Rectangle)
        {
            return clip.Definition;
        }

        ClipDefinition cached = _CachedBorderBackedRectangleClipDefinition;
        if (cached == null || cached.Shape.Bounds != clip.Bounds || !ReferenceEquals(cached.DebugName, debugName))
        {
            cached = ClipDefinition.Rectangle(clip.Bounds, true, debugName: debugName);
            _CachedBorderBackedRectangleClipDefinition = cached;
        }

        return cached;
    }

    // These hooks describe the logical clip that should constrain drawing. They do not participate in
    // background, border, or overlay painting; those continue to use the existing shape paint pipeline.
    // A rectangle is returned as a rectangle, not as a definition: Draw pushes it with PushRectangleClip (ADR-0035).
    internal virtual ElementClipRequest GetSelfClipDefinition(ElementDrawArgs DA, Rectangle layoutBounds, Rectangle targetBounds)
        => ClipToBounds ? ElementClipRequest.Rectangle(targetBounds) : ElementClipRequest.None;

    internal virtual ElementClipRequest GetContentsClipDefinition(ElementDrawArgs DA, Rectangle layoutBounds, Rectangle targetBounds)
        => ElementClipRequest.None;

    public virtual void Draw(ElementDrawArgs DA)
    {
        using var performanceScope = UIPerformanceProbe.BeginElementDraw(this);
        RecentDrawWasClipped = false;

        DA = DA.SetOpacity(DA.Opacity * Opacity) with { VisualState = VisualState };
        //  The event args are built when a handler is subscribed (and shared by the three events of this draw), not for every draw of every element.
        MGElementDrawEventArgs DrawEventArgs = null;

        if (OnBeginDraw != null)
        {
            DrawEventArgs = new(DA);
            OnBeginDraw.Invoke(this, DrawEventArgs);
        }

        if (Visibility != Visibility.Visible || LayoutBounds.Width <= 0 || LayoutBounds.Height <= 0)
        {
            RecentDrawWasClipped = true;
            return;
        }

        //  Y6: past this point the element is actually drawn -- the one-shot flag an exit checks before it is allowed to start
        //  (ADR-0011 decision 6: "an exit only starts for an element that has been drawn since it was attached").
        _hasDrawnSinceAttached = true;

        // Four-corner bounds (ADR-0006): the current transform may carry an ancestor rotation, under which the two-corner helper returns a negative size.
        var TargetBounds = LayoutBounds.GetTranslated(DA.Offset).CreateTransformedBoundsF(DA.DT.CurrentSettings.Transform).RoundUp();

        //  Apply the render-only transform (state scale of RenderScale and/or RenderTransform), if any (ADR-0006).
        //  The local matrix lives in unscaled screen space (the space of DA.Offset and of the input hit-test) and is composed
        //  BEFORE the current transform, which already carries MGWindow.Scale. Nothing is pushed for an identity transform,
        //  so an element without transform never breaks the current batch.
        DrawStateHandle TempTransform = default;
        var UnscaledBounds = LayoutBounds.GetTranslated(DA.Offset);
        if (TryGetRenderTransformMatrix(UnscaledBounds, out var LocalTransform))
        {
            var CurrentTransform = DA.DT.CurrentSettings.Transform;
            TempTransform = DA.DT.SetTransformTemporary(LocalTransform * CurrentTransform);

            // Rectangle clip bounds are re-evaluated in render-target space after the transform is applied.
            // Geometry clips keep their local vertices and rely on the active draw transform for stencil/mask backends.
            TargetBounds = UnscaledBounds.CreateTransformedBoundsF(LocalTransform).CreateTransformedBoundsF(CurrentTransform).RoundUp();
        }


        var SelfClip = GetSelfClipDefinition(DA, LayoutBounds, TargetBounds);
        var ContentsClip = GetContentsClipDefinition(DA, LayoutBounds, TargetBounds);

        if (!DA.DT.CurrentSettings.UsesScissorTest || !DA.DT.CurrentClipBounds.HasValue || TargetBounds.Intersects(DA.DT.CurrentClipBounds.Value))
        {
            using (SelfClip.Push(DA.Context))
            {
                // Decorative layers follow the element's self clip. Content-only clipping starts later,
                // so rounded shape paint remains independent from whichever clip backend gets selected.
                foreach (var Component in _componentsDrawBeforeBackground)
                {
                    Component.Draw(DA);
                }

                if (DrawBackgroundEnabled)
                {
                    DrawBackground(DA, LayoutBounds);
                }

                foreach (var Component in _componentsDrawBeforeSelf)
                {
                    Component.Draw(DA);
                }

                DrawSelf(DA, LayoutBounds);

                using (ContentsClip.Push(DA.Context))
                {
                    foreach (var Component in _componentsDrawBeforeContents)
                    {
                        Component.Draw(DA);
                    }

                    DrawContents(DA);

                    foreach (var Component in _componentsDrawAfterContents)
                    {
                        Component.Draw(DA);
                    }
                }

                if (DrawOverlayBrushEnabled)
                {
                    DrawOverlayBrush(DA, LayoutBounds);
                }

                EndingDrawInternal(DA);
                if (OnEndingDraw != null)
                {
                    DrawEventArgs ??= new(DA);
                    OnEndingDraw.Invoke(this, DrawEventArgs);
                }
            }
        }
        else
        {
            RecentDrawWasClipped = true;
        }

        TempTransform.Dispose();

        EndDrawInternal(DA);
        if (OnEndDraw != null)
        {
            DrawEventArgs ??= new(DA);
            OnEndDraw.Invoke(this, DrawEventArgs);
        }
    }

    protected virtual void DrawContents(ElementDrawArgs DA) { }

    /// <summary>Called just before <see cref="OnEndingDraw"/> is invoked, so that an element that has something to draw there does not have to subscribe to its own event
    /// (a subscriber makes every draw of the element build the event arguments).</summary>
    internal virtual void EndingDrawInternal(ElementDrawArgs DA) { }

    /// <summary>Called just before <see cref="OnEndDraw"/> is invoked (so before any subscriber outside of the element), for the same reason as <see cref="EndingDrawInternal"/>.</summary>
    internal virtual void EndDrawInternal(ElementDrawArgs DA) { }

    [DebuggerStepThrough]
    public class MGElementDrawEventArgs : EventArgs
    {
        public readonly ElementDrawArgs DA;

        public MGElementDrawEventArgs(ElementDrawArgs DA)
        {
            this.DA = DA;
        }
    }

    public event EventHandler<MGElementDrawEventArgs> OnBeginDraw;
    /// <summary>Invoked after drawing the <see cref="BackgroundBrush"/>, self, all components, and the <see cref="OverlayBrush"/>,
    /// but while the <see cref="GraphicsDevice.ScissorRectangle"/> is still set to the desired screen-space bounds of this element.<para/>
    /// See also: <see cref="OnEndDraw"/></summary>
    public event EventHandler<MGElementDrawEventArgs> OnEndingDraw;
    /// <summary>Invoked at the very end of <see cref="MGElement.Draw(ElementDrawArgs)"/>.<br/>
    /// Unlike <see cref="OnEndingDraw"/>, this event is invoked AFTER the <see cref="GraphicsDevice.ScissorRectangle"/> has been reverted to its prior value.<para/>
    /// See also: <see cref="OnEndingDraw"/></summary>
    public event EventHandler<MGElementDrawEventArgs> OnEndDraw;

    protected void DrawBackground(ElementDrawArgs DA) => DrawBackground(DA, LayoutBounds);

    private Rectangle GetBackgroundBounds(Rectangle LayoutBounds)
    {
        var BorderlessBounds = !HasBorder ? LayoutBounds : LayoutBounds.GetCompressed(GetBorder().BorderThickness);
        var BackgroundBounds = BorderlessBounds.GetCompressed(BackgroundRenderPadding);
        return BackgroundBounds;
    }

    protected bool TryGetRoundedBackgroundShapeAndGeometry(Rectangle layoutBounds, out MGBoxShape backgroundShape, out MGBoxGeometry backgroundGeometry,
        bool overlapUnderBorder)
    {
        if (HasBorder && !GetBorder().CornerRadius.IsZero)
        {
            var boxShape = new MGBoxShape(layoutBounds, GetBorder().BorderThickness, GetBorder().CornerRadius).Normalize();
            _roundedBoxMemo ??= new RoundedBoxMemo();
            if (!_roundedBoxMemo.TryGet(boxShape, BackgroundRenderPadding, overlapUnderBorder, out backgroundShape, out backgroundGeometry))
            {
                BuildRoundedBackground(boxShape, overlapUnderBorder, out backgroundShape, out backgroundGeometry);
                _roundedBoxMemo.Store(overlapUnderBorder, backgroundShape, backgroundGeometry);
            }

            return true;
        }

        backgroundShape = default;
        backgroundGeometry = default;
        return false;
    }

    //  Made for the first draw of an element that has rounded corners.
    private RoundedBoxMemo _roundedBoxMemo;

    private void BuildRoundedBackground(MGBoxShape boxShape, bool overlapUnderBorder, out MGBoxShape backgroundShape,
        out MGBoxGeometry backgroundGeometry)
    {
        if (BackgroundRenderPadding.IsEmpty())
        {
            var boxGeometry = MGBoxGeometryBuilder.Build(boxShape);
            if (boxGeometry.HasInnerContour)
            {
                backgroundGeometry = MGBoxGeometryBuilder.BuildInteriorFillGeometry(boxGeometry, overlapUnderBorder ? 1.0f : 0.0f);
                backgroundShape = backgroundGeometry.Shape;
                return;
            }
        }

        var backgroundBounds = boxShape.InnerBounds.GetCompressed(BackgroundRenderPadding);
        backgroundShape = new MGBoxShape(backgroundBounds, new Thickness(0), boxShape.InnerCornerRadius).Normalize();
        backgroundGeometry = MGBoxGeometryBuilder.Build(backgroundShape);
    }

    /// <summary>Resolves the <see cref="IFillBrush"/> that <see cref="DrawBackground(ElementDrawArgs, Rectangle)"/> draws as the underlay of
    /// <paramref name="brush"/> for <paramref name="state"/> (ADR-0008): by default identical to <see cref="VisualStateBrush{TDataType}.GetUnderlay(PrimaryVisualState)"/>,
    /// so every element other than <see cref="MGToggleButton"/> draws exactly as before. <see cref="MGToggleButton"/> overrides this single hook
    /// to consult <see cref="VisualStateBrush{TDataType}.CheckedValue"/> while checked; every other <see cref="VisualStateBrush{TDataType}.GetUnderlay(PrimaryVisualState)"/>
    /// call site across the framework (<see cref="BackgroundUnderlay"/>, <see cref="MGBorder"/>, <see cref="Containers.Grids.MGGridSplitter"/>,
    /// <see cref="Containers.Grids.MGUniformGrid"/>, <see cref="MGProgressBar"/>, <see cref="MGResizeGrip"/>, <see cref="MGScrollViewer"/>,
    /// <see cref="MGWindow"/>, and <see cref="MGRadioIndicatorIcon"/> in <c>UISymbolElements.cs</c>) is untouched.</summary>
    protected virtual IFillBrush ResolveBackgroundUnderlay(VisualStateFillBrush brush, PrimaryVisualState state) => brush.GetUnderlay(state);

    public virtual void DrawBackground(ElementDrawArgs DA, Rectangle layoutBounds)
    {
        if (TryGetRoundedBackgroundShapeAndGeometry(layoutBounds, out var backgroundShape, out var backgroundGeometry, true))
        {
            ResolveBackgroundUnderlay(BackgroundBrush, DA.VisualState.Primary)?.Draw(DA, this, backgroundShape, backgroundGeometry);

            var secondaryState = DA.VisualState.GetSecondaryState(SpoofIsPressedWhileDrawingBackground, SpoofIsHoveredWhileDrawingBackground);
            BackgroundBrush.DrawFillOverlay(DA, secondaryState, this, backgroundShape, backgroundGeometry);
            return;
        }

        var BackgroundBounds = GetBackgroundBounds(layoutBounds);
        ResolveBackgroundUnderlay(BackgroundBrush, DA.VisualState.Primary)?.Draw(DA, this, BackgroundBounds);
        var SecondaryState = DA.VisualState.GetSecondaryState(SpoofIsPressedWhileDrawingBackground, SpoofIsHoveredWhileDrawingBackground);
        BackgroundBrush.DrawFillOverlay(DA, SecondaryState, this, BackgroundBounds);
    }

    public virtual void DrawSelf(ElementDrawArgs DA, Rectangle layoutBounds) 
        => DrawSelfBaseImplementation(DA, layoutBounds);

    protected virtual void DrawOverlayBrush(ElementDrawArgs DA, Rectangle layoutBounds)
    {
        if (OverlayBrush == null)
        {
            return;
        }

        if (TryGetRoundedBackgroundShapeAndGeometry(layoutBounds, out var backgroundShape, out var backgroundGeometry, true))
        {
            OverlayBrush?.Draw(DA, this, backgroundShape, backgroundGeometry);
            return;
        }

        OverlayBrush?.Draw(DA, this, GetBackgroundBounds(layoutBounds));
    }

    protected void DrawSelfBaseImplementation(ElementDrawArgs DA, Rectangle layoutBounds)
    {
        if (HasBorder)
        {
            if (!GetBorder().CornerRadius.IsZero)
            {
                if (DrawBackgroundBorderOverlayEnabled)
                {
                    var boxShape = new MGBoxShape(layoutBounds, GetBorder().BorderThickness, GetBorder().CornerRadius).Normalize();
                    BackgroundBrush.DrawBorderOverlay(DA, DA.VisualState.Secondary, this, boxShape, MGBoxGeometryBuilder.Build(boxShape));
                }
            }
            else
            {
                if (DrawBackgroundBorderOverlayEnabled)
                {
                    BackgroundBrush.DrawBorderOverlay(DA, DA.VisualState.Secondary, this, layoutBounds, GetBorder().BorderThickness);
                }
            }
        }
    }
    #endregion Draw

    #region Layout
    internal protected void InvalidateLayout()
    {
        IsLayoutValid = false;
        RecentMeasurementsSelfOnly.Clear();
        RecentMeasurementsFull.Clear();
    }

    internal protected void InvalidateArrange()
    {
        IsLayoutValid = false;
    }

    /// <summary>Recursively invalidates the layout of this element and all its visual-tree descendants,
    /// including <see cref="Components"/>.<para/>
    /// Use this instead of <see cref="InvalidateLayout"/> when the entire subtree's cached measurements
    /// may be stale — for example when a popup window closes and will be re-opened later.<para/>
    /// Note: <see cref="InvalidateLayout"/> and <see cref="LayoutChanged"/> only propagate <b>upward</b>
    /// toward parents. This method fills the gap for downward propagation.</summary>
    internal protected void InvalidateLayoutTree()
    {
        InvalidateLayout();
        // Use indexed for loop to avoid IReadOnlyList enumerator allocation (Task 16)
        var vtcAll = GetVisualTreeChildren(true, true);
        for (var i = 0; i < vtcAll.Count; i++)
        {
            vtcAll[i].InvalidateLayoutTree();
        }

        foreach (var Component in Components)
        {
            Component.BaseElement.InvalidateLayoutTree();
        }
    }

    internal void InvalidateTemplateValue(UIInvalidationKind invalidation)
    {
        if ((invalidation & (UIInvalidationKind.Measure | UIInvalidationKind.Arrange | UIInvalidationKind.Structure)) != 0)
        {
            LayoutChanged(this, true);
        }
    }

    private void InvalidateLayoutCore(MGElement source, bool notifyParent, bool invalidateMeasurements)
    {
        if (InitializationManager.IsDeferringEvents)
        {
            return;
        }

        UIPerformanceProbe.RecordLayoutInvalidation(source, this, notifyParent);

        if (IsUpdatingLayout)
        {
            SelfOrParentWindow.QueueLayoutRefresh = true;
        }

        if (invalidateMeasurements)
        {
            InvalidateLayout();
        }
        else
        {
            InvalidateArrange();
        }

        if (notifyParent)
        {
            if (invalidateMeasurements)
            {
                Parent?.LayoutChanged(source, notifyParent);
            }
            else
            {
                Parent?.ArrangeChanged(source, notifyParent);
            }
        }
    }

    /// <summary>Invoked when a property that affects this <see cref="MGElement"/>'s measured size or arrangement has changed.</summary>
    protected virtual void LayoutChanged(MGElement Source, bool notifyParent)
        => InvalidateLayoutCore(Source, notifyParent, invalidateMeasurements: true);

    /// <summary>Invoked when a property changes the arrangement of this element subtree without changing measured sizes.</summary>
    protected virtual void ArrangeChanged(MGElement Source, bool notifyParent)
        => InvalidateLayoutCore(Source, notifyParent, invalidateMeasurements: false);

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private bool _isLayoutValid;
    /// <summary>If true, indicates that the layout will be re-calculated during the next update tick. This also invalidates any cached measurements.</summary>
    public bool IsLayoutValid
    {
        get => _isLayoutValid;
        private set
        {
            if (_isLayoutValid != value)
            {
                _isLayoutValid = value;
                NotifyPropertyChanged(nameof(IsLayoutValid));
            }
        }
    }

    #region Arrange
    protected internal bool IsUpdatingLayout { get; private set; }

    /// <summary>True once this element has completed at least one non-empty layout pass since it last (re-)joined a parent (ADR-0011
    /// decision 5): lowered in <see cref="SetParent"/> whenever the parent actually changes, raised right after the real, non-empty
    /// assignment of <see cref="LayoutBounds"/> in <see cref="UpdateLayout"/>. A detached element keeps its old <see cref="LayoutBounds"/>,
    /// so it is this flag, not the animations clearing on detachment, that stops a first layout under a new parent from playing a false
    /// layout transition. Maintained unconditionally (a plain field write, never allocating) whether or not any element of the desktop has
    /// opted into a layout transition.</summary>
    private bool _hasLaidOutSinceAttached;

    /// <summary>Lowers <see cref="_hasLaidOutSinceAttached"/> on this element and its entire descendant subtree (visual-tree children and
    /// components), mirroring <see cref="InvalidateLayoutTree"/>. Called from <see cref="SetParent"/> instead of a single-field reset once
    /// the desktop has any layout transition in use, so that reparenting a container-only element (recycling, reordering) does not leave a
    /// stale flag on descendants that were never themselves reparented (fix round 1, P1).</summary>
    private void ResetLayoutTransitionAttachStateRecursive()
    {
        _hasLaidOutSinceAttached = false;
        var vtcAll = GetVisualTreeChildren(true, true);
        for (var i = 0; i < vtcAll.Count; i++)
        {
            vtcAll[i].ResetLayoutTransitionAttachStateRecursive();
        }

        foreach (var Component in Components)
        {
            Component.BaseElement.ResetLayoutTransitionAttachStateRecursive();
        }
    }

    /// <summary>How many times this element was arranged. A shift of an already laid out element does not count.</summary>
    internal int LayoutPassCount { get; private set; }

    /// <summary>How many times this element was measured, cached measurements not counted, read by the tests.</summary>
    internal int MeasurePassCount { get; private set; }

    internal protected void UpdateLayout(Rectangle Bounds)
    {
        using var performanceScope = UIPerformanceProbe.BeginElementLayout(this);
        LayoutPassCount++;

        //  ADR-0011 decision 5: while nobody on this desktop has opted into a layout transition, this is the only added cost of this method.
        var Desktop = SelfOrParentWindow?.Desktop;
        if (Desktop != null && _layoutTransition != null && !Desktop.HasLayoutTransitions)
        {
            Desktop.MarkHasLayoutTransitions();
        }

        var HasLayoutTransitions = Desktop?.HasLayoutTransitions ?? false;
        var PushedLayoutTransitionEntry = false;

        try
        {
            IsUpdatingLayout = true;

            var PreviousLayoutBounds = LayoutBounds;
            //  Fix round 1 (P2): captured before AllocatedBounds is overwritten below, so a resize can be detected against the previous
            //  ALLOCATED size. LayoutBounds has the window's Margin removed, while Bounds (the new allocation) does not, so comparing
            //  PreviousLayoutBounds.Size to Bounds.Size reported every pass of a margined window as a resize (the two sizes always
            //  differ by the margin) and silently suppressed every layout transition in that window.
            var PreviousAllocatedBounds = AllocatedBounds;

            if (HasLayoutTransitions)
            {
                //  A window's entry starts fresh (no inherited displacement); any other element inherits its parent's current entry.
                var WindowResized = IsWindow && PreviousAllocatedBounds != Rectangle.Empty && PreviousAllocatedBounds.Size != Bounds.Size;
                Desktop.PushLayoutTransitionEntry(IsWindow, WindowResized);
                PushedLayoutTransitionEntry = true;
            }

            if (Bounds.Width <= 0 || Bounds.Height <= 0)
            {
                AllocatedBounds = Rectangle.Empty;
                RenderBounds = Rectangle.Empty;
                LayoutBounds = Rectangle.Empty;
                StretchedContentBounds = Rectangle.Empty;
                AlignedContentBounds = Rectangle.Empty;
            }
            else
            {
                AllocatedBounds = Bounds;

                Size BoundsSize = new(Bounds.Width, Bounds.Height);
                Thickness RequestedSelfSize;
                Thickness RequestedFullSize;
                Thickness SharedSize;
                Thickness RequestedContentSize;
                if (TryGetCachedMeasurement(BoundsSize, out var SelfMeasurement, out var FullMeasurement))
                {
                    RequestedSelfSize = SelfMeasurement.RequestedSize;
                    RequestedFullSize = FullMeasurement.RequestedSize;
                    SharedSize = SelfMeasurement.SharedSize;
                    RequestedContentSize = FullMeasurement.ContentSize;
                }
                else
                {
                    UpdateMeasurement(BoundsSize, out RequestedSelfSize, out RequestedFullSize, out SharedSize, out RequestedContentSize);
                }

                var ConsumedWidth = Math.Min(MaxSizeIncludingMargin.Width, HorizontalAlignment == HorizontalAlignment.Stretch ? BoundsSize.Width : Math.Min(BoundsSize.Width, RequestedFullSize.Width));
                var ConsumedHeight = Math.Min(MaxSizeIncludingMargin.Height, VerticalAlignment == VerticalAlignment.Stretch ? BoundsSize.Height : Math.Min(BoundsSize.Height, RequestedFullSize.Height));
                if (ConsumedWidth <= 0 || ConsumedHeight <= 0)
                {
                    RenderBounds = Rectangle.Empty;
                    LayoutBounds = Rectangle.Empty;
                    StretchedContentBounds = Rectangle.Empty;
                    AlignedContentBounds = Rectangle.Empty;
                }
                else
                {
                    //  Account for cases where stretching horizontally or vertically would cause the bounds to exceed MaxWidth and/or MaxHeight
                    var ActualHorizontalAlignment = ResolvedMaxWidth.HasValue && HorizontalAlignment == HorizontalAlignment.Stretch && AllocatedBounds.Width > ResolvedMaxWidth.Value + HorizontalMargin ?
                        HorizontalAlignment.Center :
                        HorizontalAlignment;
                    var ActualVerticalAlignment = ResolvedMaxHeight.HasValue && VerticalAlignment == VerticalAlignment.Stretch && AllocatedBounds.Height > ResolvedMaxHeight.Value + VerticalMargin ?
                        VerticalAlignment.Center :
                        VerticalAlignment;

                    Size RenderSize = new(ConsumedWidth, ConsumedHeight);
                    RenderBounds = ApplyAlignment(AllocatedBounds, ActualHorizontalAlignment, ActualVerticalAlignment, RenderSize);

                    LayoutBounds = new(RenderBounds.Left + ResolvedMargin.Left, RenderBounds.Top + ResolvedMargin.Top,
                        RenderBounds.Width - HorizontalMargin, RenderBounds.Height - VerticalMargin);
                    if (LayoutBounds.Width <= 0 || LayoutBounds.Height <= 0)
                    {
                        LayoutBounds = Rectangle.Empty;
                        StretchedContentBounds = Rectangle.Empty;
                        AlignedContentBounds = Rectangle.Empty;
                    }
                    else
                    {
                        //  ADR-0011 decision 5: right after the real, non-empty assignment of LayoutBounds above, before components and
                        //  children lay out -- so that a parent's decision is visible to its descendants through the ambient entry before
                        //  they push their own.
                        var WasLaidOutSinceAttached = _hasLaidOutSinceAttached;
                        _hasLaidOutSinceAttached = true;
                        if (HasLayoutTransitions)
                        {
                            HandleLayoutTransitionAfterBoundsAssigned(PreviousLayoutBounds, Desktop, WasLaidOutSinceAttached);
                        }

                        var RemainingComponentBounds = LayoutBounds;
                        foreach (var Component in Components)
                        {
                            Component.BaseElement.UpdateMeasurement(RemainingComponentBounds.Size, out _, out var ComponentSize, out _, out _);
                            var ComponentBounds = Component.Arrange(RemainingComponentBounds, ComponentSize);
                            Component.BaseElement.UpdateLayout(ComponentBounds);

                            var Left = RemainingComponentBounds.Left;
                            var Right = RemainingComponentBounds.Right;
                            var Top = RemainingComponentBounds.Top;
                            var Bottom = RemainingComponentBounds.Bottom;

                            var ConsumedSpace = Component.ConsumesAnySpace ? Component.Arrange(ComponentSize) : new(0);
                            if (!Component.IsWidthSharedWithContent)
                            {
                                Left += ConsumedSpace.Left;
                                Right -= ConsumedSpace.Right;
                            }

                            if (!Component.IsHeightSharedWithContent)
                            {
                                Top += ConsumedSpace.Top;
                                Bottom -= ConsumedSpace.Bottom;
                            }

                            RemainingComponentBounds = new(Left, Top, Right - Left, Bottom - Top);
                        }

                        var ContentBoundsLeft = Math.Min(RenderBounds.Right, RenderBounds.Left + RequestedSelfSize.Left - SharedSize.Left);
                        var ContentBoundsTop = Math.Min(RenderBounds.Bottom, RenderBounds.Top + RequestedSelfSize.Top - SharedSize.Top);
                        var ContentBoundsRight = Math.Max(RenderBounds.Left, RenderBounds.Right - RequestedSelfSize.Right - SharedSize.Right);
                        var ContentBoundsBottom = Math.Max(RenderBounds.Top, RenderBounds.Bottom - RequestedSelfSize.Bottom - SharedSize.Bottom);

                        StretchedContentBounds = new(ContentBoundsLeft, ContentBoundsTop,
                            Math.Max(0, ContentBoundsRight - ContentBoundsLeft), Math.Max(0, ContentBoundsBottom - ContentBoundsTop));

                        //  Determine how much space the content consumes based on VerticalContentAlignment / HorizontalContentAlignment
                        int ContentConsumedWidth;
                        int ContentConsumedHeight;
                        if (HorizontalContentAlignment == HorizontalAlignment.Stretch && VerticalContentAlignment == VerticalAlignment.Stretch)
                        {
                            ContentConsumedWidth = StretchedContentBounds.Width;
                            ContentConsumedHeight = StretchedContentBounds.Height;
                        }
                        else
                        {
                            ContentConsumedWidth = HorizontalContentAlignment == HorizontalAlignment.Stretch ? StretchedContentBounds.Width : Math.Min(StretchedContentBounds.Width, RequestedContentSize.Width);
                            ContentConsumedHeight = VerticalContentAlignment == VerticalAlignment.Stretch ? StretchedContentBounds.Height : Math.Min(StretchedContentBounds.Height, RequestedContentSize.Height);
                        }

                        //  Set bounds for content
                        if (ContentConsumedWidth <= 0 || ContentConsumedHeight <= 0)
                        {
                            AlignedContentBounds = Rectangle.Empty;
                        }
                        else
                        {
                            Size ContentSize = new(ContentConsumedWidth, ContentConsumedHeight);
                            AlignedContentBounds = ApplyAlignment(StretchedContentBounds, HorizontalContentAlignment, VerticalContentAlignment, ContentSize);
                        }

                        UpdateContentLayout(AlignedContentBounds);
                    }
                }
            }

            IsLayoutValid = true;
            OnLayoutUpdated?.Invoke(this, EventArgs.Empty);
            OnLayoutBoundsChanged?.Invoke(this, GetLayoutBoundsChangedArgs(PreviousLayoutBounds, LayoutBounds));
        }
        finally
        {
            if (PushedLayoutTransitionEntry)
            {
                Desktop.PopLayoutTransitionEntry();
            }

            IsUpdatingLayout = false;
        }
    }

    /// <summary>Decides whether this element starts (or restarts) its layout-transition run, right after the real, non-empty assignment of
    /// its own <see cref="LayoutBounds"/> (ADR-0011 decision 5). Never called for an <see cref="MGWindow"/>: a window's ambient entry
    /// already carries the right values as pushed (zero displacement, its own <c>WindowResized</c>), since a window never starts a run of
    /// its own (a window move goes through <c>TranslateAllBounds</c>, not through here).<para/>
    /// Own delta is this element's raw movement; effective delta subtracts the displacement already applied to its subtree by an ancestor's
    /// own run (the ambient entry) -- when that leaves nothing, the element is only being carried along and starts no run of its own. Either
    /// way, the entry is updated in place with the own delta, so descendants see the total displacement at instant zero, not just the part
    /// this element still has to animate itself.</summary>
    private void HandleLayoutTransitionAfterBoundsAssigned(Rectangle PreviousLayoutBounds, MGDesktop Desktop, bool WasLaidOutSinceAttached)
    {
        if (IsWindow)
        {
            return;
        }

        var Entry = Desktop.PeekLayoutTransitionEntry();
        var Settings = LayoutTransition;
        var LocationChanged = LayoutBounds.Location != PreviousLayoutBounds.Location;
        //  Y5: a size change alone also starts a run when the element opted into AnimateSize, under the same guard conditions as a move.
        var SizeChanged = Settings?.AnimateSize == true && (LayoutBounds.Width != PreviousLayoutBounds.Width || LayoutBounds.Height != PreviousLayoutBounds.Height);
        var StartsTransition =
            Settings != null && Settings.Duration > TimeSpan.Zero &&
            PreviousLayoutBounds != Rectangle.Empty && (LocationChanged || SizeChanged) &&
            WasLaidOutSinceAttached && !Entry.WindowResized;

        if (StartsTransition)
        {
            Vector2 OwnDelta = new(LayoutBounds.Left - PreviousLayoutBounds.Left, LayoutBounds.Top - PreviousLayoutBounds.Top);
            var EffectiveDelta = OwnDelta - Entry.Displacement;
            if (EffectiveDelta != Vector2.Zero)
            {
                StartLayoutTransitionOffsetRun(Settings, EffectiveDelta);
            }

            if (SizeChanged)
            {
                StartLayoutTransitionScaleRun(Settings, PreviousLayoutBounds, LayoutBounds);
            }

            Desktop.SetLayoutTransitionEntryDisplacement(OwnDelta);
        }
    }

    /// <summary>Starts or restarts this element's reused layout-transition offset run (ADR-0011 decision 5) so it glides from the current
    /// visual offset minus <paramref name="EffectiveDelta"/> back to <see cref="Vector2.Zero"/>: a second change in the same tick, or while
    /// the run is already active, restarts the same instance from the still-current visual offset, so the drawn translation never jumps.</summary>
    private void StartLayoutTransitionOffsetRun(Animation.UILayoutTransition Settings, Vector2 EffectiveDelta)
    {
        var Slot = _animationSlot ??= new Animation.UIElementAnimationSlot(this);
        var Run = Slot.EnsureLayoutTransitionRun();
        Run.From = LayoutOffset - EffectiveDelta;
        Run.To = Vector2.Zero;
        Run.Duration = Settings.Duration;
        Run.Easing = Settings.Easing;
        Animations.Start(Run);
    }

    /// <summary>Starts or restarts this element's reused layout-transition scale run (Y5) so it glides from the ratio of the previous size to
    /// the new one -- combined with the current visual scale, exactly like the offset restarts from the current visual position -- back to
    /// <see cref="Vector2.One"/>: a second size change in the same tick, or while the run is already active, restarts the same instance from
    /// the still-current visual scale, so the drawn size never jumps.</summary>
    private void StartLayoutTransitionScaleRun(Animation.UILayoutTransition Settings, Rectangle PreviousLayoutBounds, Rectangle NewLayoutBounds)
    {
        var Slot = _animationSlot ??= new Animation.UIElementAnimationSlot(this);
        var Run = Slot.EnsureLayoutTransitionScaleRun();
        Vector2 SizeRatio = new((float)PreviousLayoutBounds.Width / NewLayoutBounds.Width, (float)PreviousLayoutBounds.Height / NewLayoutBounds.Height);
        Run.From = LayoutScale * SizeRatio;
        Run.To = Vector2.One;
        Run.Duration = Settings.Duration;
        Run.Easing = Settings.Easing;
        Animations.Start(Run);
    }

    public event EventHandler<EventArgs> OnLayoutUpdated;
    public event EventHandler<EventArgs<Rectangle>> OnLayoutBoundsChanged;

    //  The arguments of the last raise of OnLayoutBoundsChanged, kept: they are read-only and hold only the two rectangles, and a layout pass raises the event even when the bounds did
    //  not change (previous and new bounds the same), so a layout that finds the same bounds again, at each frame of a hover that invalidates it, gets the same arguments.
    private EventArgs<Rectangle> _LastLayoutBoundsChangedArgs;

    private EventArgs<Rectangle> GetLayoutBoundsChangedArgs(Rectangle previous, Rectangle current)
    {
        var args = _LastLayoutBoundsChangedArgs;
        if (args == null || args.PreviousValue != previous || args.NewValue != current)
        {
            args = _LastLayoutBoundsChangedArgs = new(previous, current);
        }

        return args;
    }

    protected virtual void UpdateContentLayout(Rectangle Bounds) { }
    #endregion Arrange

    #region Measure
    protected const int MeasurementCacheSize = 15;

    /// <summary>Full measurements - I.E. includes the requested size of this <see cref="MGElement"/> and its content, if any.<para/>
    /// See also: <see cref="RecentMeasurementsSelfOnly"/></summary>
    private List<ElementMeasurement> RecentMeasurementsFull { get; } = new();
    private void CacheFullMeasurement(ElementMeasurement Value)
    {
        while (RecentMeasurementsFull.Count > MeasurementCacheSize)
            RecentMeasurementsFull.RemoveAt(RecentMeasurementsFull.Count - 1);
        if (!RecentMeasurementsFull.Contains(Value))
        {
            RecentMeasurementsFull.Insert(0, Value);
        }
    }

    /// <summary>Recent measurements that only account for the requested size of this <see cref="MGElement"/>; does not include the requested size of its content, if any.<br/>
    /// For example, a Border would only account for the total width of it's Margin, Padding, and BorderThickness.<para/>
    /// See also: <see cref="RecentMeasurementsFull"/></summary>
    private List<ElementMeasurement> RecentMeasurementsSelfOnly { get; } = new();
    private void CacheSelfMeasurement(ElementMeasurement Value)
    {
        while (RecentMeasurementsSelfOnly.Count > MeasurementCacheSize)
            RecentMeasurementsSelfOnly.RemoveAt(RecentMeasurementsSelfOnly.Count - 1);
        if (!RecentMeasurementsSelfOnly.Contains(Value))
        {
            RecentMeasurementsSelfOnly.Insert(0, Value);
        }
    }

    /// <param name="selfMeasurement">A measurement that only accounts for this <see cref="MGElement"/> and not its content.<br/>
    /// For example, for a Border, this would include Margin, Padding, and BorderThickness.</param>
    /// <param name="fullMeasurement">A measurement that accounts for both this <see cref="MGElement"/> self-measurement and the measurement of its content, if any.</param>
    protected bool TryGetCachedMeasurement(Size AvailableSize, out ElementMeasurement selfMeasurement, out ElementMeasurement fullMeasurement)
    {
        // Arrange-only invalidation preserves measurement caches even though layout bounds are stale.
        // Reuse the cached sizes so parent containers can rearrange without remeasuring unchanged subtrees.
        if (RecentMeasurementsSelfOnly.Count > 0 && RecentMeasurementsFull.Count > 0)
        {
            foreach (var Self in RecentMeasurementsSelfOnly)
            {
                if (Self.AvailableSize == AvailableSize || 
                    (Self.IsAvailableSizeGreaterThanOrEqual(AvailableSize) && Self.IsRequestedSizeLessThanOrEqual(AvailableSize))) 
                    // If we decreased the available size, but it's still at least as much as what requested, we can re-use the cached measurement.
                    // We can't re-use the measurement if we increased the available size, because wrappable content may end up consuming more width and less height
                {
                    selfMeasurement = Self;

                    foreach (var Full in RecentMeasurementsFull)
                    {
                        if (Full.AvailableSize == AvailableSize || (Full.IsAvailableSizeGreaterThanOrEqual(AvailableSize) && Full.IsRequestedSizeLessThanOrEqual(AvailableSize)))
                        {
                            fullMeasurement = Full;
                            return true;
                        }
                    }

                    break;
                }
            }
        }

        selfMeasurement = default;
        fullMeasurement = default;
        return false;
    }

    protected virtual bool CanCacheSelfMeasurement { get => true; }

    private bool TryGetRecentSelfMeasurement(Size AvailableSize, out Thickness selfSize, out Thickness sharedSize, out Thickness contentSize)
    {
        if (CanCacheSelfMeasurement)
        {
            foreach (var Measurement in RecentMeasurementsSelfOnly)
            {
                if (Measurement.AvailableSize == AvailableSize || (Measurement.IsAvailableSizeGreaterThanOrEqual(AvailableSize) && Measurement.IsRequestedSizeLessThanOrEqual(AvailableSize)))
                {
                    selfSize = Measurement.RequestedSize;
                    sharedSize = Measurement.SharedSize;
                    contentSize = Measurement.ContentSize;
                    return true;
                }
            }
        }

        selfSize = default;
        sharedSize = default;
        contentSize = default;
        return false;
    }

    /// <summary>If true, this element is capable of consuming non-zero width when the height is zero, or a non-zero height when the width is zero.<br/>
    /// Default value is false, which means that if the element is assigned 0 width or height, then BOTH the width and height are automatically truncated to zero.<para/>
    /// For example, if an <see cref="MGButton"/> requested 16x16, but there was no vertical space available, then rather than allocating it 16x0, it is allocated 0x0</summary>
    protected virtual bool CanConsumeSpaceInSingleDimension => false;

    internal protected void UpdateMeasurement(Size AvailableSize, out Thickness selfSize, out Thickness fullSize, out Thickness sharedSize, out Thickness contentSize)
    {
        using var performanceScope = UIPerformanceProbe.BeginElementMeasure(this);
        if (IsVisibilityCollapsed)
        {
            selfSize = new(0);
            fullSize = new(0);
            sharedSize = new(0);
            contentSize = new(0);
            return;
        }

        AvailableSize = AvailableSize.AsZeroOrGreater();

        if (TryGetCachedMeasurement(AvailableSize, out var CachedSelfMeasurement, out var CachedFullMeasurement))
        {
            selfSize = CachedSelfMeasurement.RequestedSize;
            fullSize = CachedFullMeasurement.RequestedSize;
            sharedSize = CachedSelfMeasurement.SharedSize;
            contentSize = CachedFullMeasurement.ContentSize;
            return;
        }

        if (TryReuseUnboundedHeightMeasurement(AvailableSize, out var UnboundedSelf, out var UnboundedFull))
        {
            selfSize = UnboundedSelf.RequestedSize;
            fullSize = UnboundedFull.RequestedSize;
            sharedSize = UnboundedSelf.SharedSize;
            contentSize = UnboundedFull.ContentSize;
            return;
        }

        MeasurePassCount++;

        //  Truncate the available size based on this element's MaxSize and preferred width/height
        var actualPreferredWidth = IgnorePreferredWidthDuringMeasure ? null : ActualPreferredWidth;
        var actualPreferredHeight = IgnorePreferredHeightDuringMeasure ? null : ActualPreferredHeight;

        Size RemainingSize = new(
            Math.Clamp(AvailableSize.Width, 0, Math.Min(actualPreferredWidth ?? int.MaxValue, MaxSizeIncludingMargin.Width)), 
            Math.Clamp(AvailableSize.Height, 0, Math.Min(actualPreferredHeight ?? int.MaxValue, MaxSizeIncludingMargin.Height))
        );

        if (!TryGetRecentSelfMeasurement(RemainingSize, out selfSize, out sharedSize, out contentSize))
        {
            selfSize = MeasureSelf(RemainingSize, out sharedSize);
            ElementMeasurement SelfMeasurement = new(AvailableSize, selfSize, sharedSize, contentSize);
            CacheSelfMeasurement(SelfMeasurement);
        }

        var UnsharedSelfSize = selfSize.Subtract(sharedSize);
        RemainingSize = RemainingSize.Subtract(UnsharedSelfSize.Size, 0, 0);

        contentSize = UpdateContentMeasurement(RemainingSize);
        fullSize = new Thickness(UnsharedSelfSize.Left + Math.Max(sharedSize.Left, contentSize.Left),
            UnsharedSelfSize.Top + Math.Max(sharedSize.Top, contentSize.Top),
            UnsharedSelfSize.Right + Math.Max(sharedSize.Right, contentSize.Right),
            UnsharedSelfSize.Bottom + Math.Max(sharedSize.Bottom, contentSize.Bottom));

        //  Adjust width/height based on preferred values
        if (actualPreferredWidth.HasValue || actualPreferredHeight.HasValue)
        {
            Size PreferredSize = new(actualPreferredWidth ?? fullSize.Width, actualPreferredHeight ?? fullSize.Height);
            fullSize = fullSize.Clamp(PreferredSize, PreferredSize);
        }

        //  Adjust width/height based on min/max sizes
        fullSize = fullSize.Clamp(MinSizeIncludingMargin, MaxSizeIncludingMargin).Clamp(Size.Empty, AvailableSize);

        if ((fullSize.Width <= 0 || fullSize.Height <= 0) && !CanConsumeSpaceInSingleDimension)
        {
            fullSize = new(0);
        }
        ElementMeasurement FullMeasurement = new(AvailableSize, fullSize, sharedSize, contentSize);
        CacheFullMeasurement(FullMeasurement);
    }

    //  The height a scroll viewer offers its content: more than any element can ask. Two such heights cannot give two results.
    private const int UnboundedHeight = 1000000;

    //  The rows that follow a removed one are offered a little more of an unbounded height. They are not measured again when nothing in
    //  them can take a size from that height: the kinds of element listed for a shift (ADR-0063).
    private bool TryReuseUnboundedHeightMeasurement(Size AvailableSize, out ElementMeasurement selfMeasurement, out ElementMeasurement fullMeasurement)
    {
        selfMeasurement = default;
        fullMeasurement = default;
        return AvailableSize.Height >= UnboundedHeight
               && TryGetUnboundedHeightMeasurement(RecentMeasurementsSelfOnly, AvailableSize.Width, out var SelfIndex)
               && TryGetUnboundedHeightMeasurement(RecentMeasurementsFull, AvailableSize.Width, out var FullIndex)
               && SelfOrParentWindow?.Desktop?.HasLayoutTransitions == false
               && CanReuseUnboundedHeightMeasurement()
               && Raise(RecentMeasurementsSelfOnly, SelfIndex, AvailableSize, out selfMeasurement)
               && Raise(RecentMeasurementsFull, FullIndex, AvailableSize, out fullMeasurement);
    }

    //  The entry now stands for the offered height, so the next layouts find it without walking the content again. A greater height with
    //  the same requested size also answers for the former one.
    private static bool Raise(List<ElementMeasurement> Measurements, int Index, Size AvailableSize, out ElementMeasurement Result)
    {
        Result = Measurements[Index];
        if (Result.AvailableSize.Height < AvailableSize.Height)
        {
            Result = Measurements[Index] = Result with { AvailableSize = AvailableSize };
        }

        return true;
    }

    private static bool TryGetUnboundedHeightMeasurement(List<ElementMeasurement> Measurements, int Width, out int Index)
    {
        for (var i = 0; i < Measurements.Count; i++)
        {
            var Measurement = Measurements[i];
            if (Measurement.AvailableSize.Width == Width && Measurement.AvailableSize.Height >= UnboundedHeight
                && Measurement.RequestedSize.Height < UnboundedHeight)
            {
                Index = i;
                return true;
            }
        }

        Index = -1;
        return false;
    }

    private bool CanReuseUnboundedHeightMeasurement()
    {
        if (IsVisibilityCollapsed)
        {
            return true;
        }

        if (!IsShiftSafe(GetType()))
        {
            return false;
        }

        var Children = GetVisualTreeChildren(true, true);
        for (var i = 0; i < Children.Count; i++)
        {
            if (!Children[i].CanReuseUnboundedHeightMeasurement())
            {
                return false;
            }
        }

        foreach (var Component in Components)
        {
            if (!Component.BaseElement.CanReuseUnboundedHeightMeasurement())
            {
                return false;
            }
        }

        return true;
    }

    protected internal virtual bool IgnorePreferredWidthDuringMeasure => false;

    protected internal virtual bool IgnorePreferredHeightDuringMeasure => false;

    /// <summary>Returns the screen space required to display this <see cref="MGElement"/> if it has no child elements.<para/>
    /// For simple elements, this accounts for <see cref="Margin"/> and <see cref="Padding"/>.<br/>
    /// For a Border, this would also include the BorderThickness.<br/>
    /// For a TextBlock, this would include the size of the text content etc.</summary>
    /// <param name="sharedSize">Typically 0. This represents how much of the self measurement can be shared with the measurement of the content.<para/>
    /// For example, a checkbox contains a checkable rectangular portion that is in-line with the content.<br/>
    /// So if that checkable rectangle has height=16, and content has height=20, the total height is '16 + Math.Max(0, 20-16)' rather than 16+20=36.</param>
    protected Thickness MeasureSelf(Size AvailableSize, out Thickness sharedSize)
    {
        if (Visibility == Visibility.Collapsed)
        {
            sharedSize = new(0);
            return new(0);
        }

        Thickness Total = new(0);
        var RemainingSize = AvailableSize;

        var MarginAndPadding = ResolvedMargin.Add(ResolvedPadding);
        Total = Total.Add(MarginAndPadding);
        RemainingSize = RemainingSize.Subtract(MarginSize, 0, 0);

        var Overridden = MeasureSelfOverride(RemainingSize, out sharedSize);
        Total = Total.Add(Overridden);
        RemainingSize = RemainingSize.Subtract(Overridden.Size, 0, 0);

        // Fix for component measurement Bug 1:
        //   Components that share their size with content also share with each other.
        //   Use element-wise MAX (not SUM) for shared sizes, and SUM for unshared sizes.
        //   See the TODO comment near the top of this file for the full description.
        Thickness MaxSharedComponentSize = new(0);  // element-wise MAX of all shared-with-content component dimensions
        Thickness UnsharedComponentSum = new(0);    // SUM of component dimensions that are NOT shared with content
        foreach (var Component in Components)
        {
            var RemainingSizeForComponent = Component.UsesOwnersPadding ? RemainingSize.Subtract(PaddingSize, 0, 0) : RemainingSize;

            var Element = Component.BaseElement;
            Element.UpdateMeasurement(RemainingSizeForComponent, out _, out var ComponentSize, out _, out _);

            var ActualComponentSize = Component.ConsumesAnySpace ? Component.Arrange(ComponentSize) : new(0);
            Thickness ComponentSharedSize = new(
                Component.IsWidthSharedWithContent ? ActualComponentSize.Left : 0,
                Component.IsHeightSharedWithContent ? ActualComponentSize.Top : 0,
                Component.IsWidthSharedWithContent ? ActualComponentSize.Right : 0,
                Component.IsHeightSharedWithContent ? ActualComponentSize.Bottom : 0);

            // Track element-wise MAX of shared sizes (components sharing with content also share with each other)
            MaxSharedComponentSize = new(
                Math.Max(MaxSharedComponentSize.Left, ComponentSharedSize.Left),
                Math.Max(MaxSharedComponentSize.Top, ComponentSharedSize.Top),
                Math.Max(MaxSharedComponentSize.Right, ComponentSharedSize.Right),
                Math.Max(MaxSharedComponentSize.Bottom, ComponentSharedSize.Bottom));

            // Sum the unshared portion of this component
            Thickness ComponentUnsharedSize = new(
                Component.IsWidthSharedWithContent ? 0 : ActualComponentSize.Left,
                Component.IsHeightSharedWithContent ? 0 : ActualComponentSize.Top,
                Component.IsWidthSharedWithContent ? 0 : ActualComponentSize.Right,
                Component.IsHeightSharedWithContent ? 0 : ActualComponentSize.Bottom);
            UnsharedComponentSum = UnsharedComponentSum.Add(ComponentUnsharedSize);

            RemainingSize = RemainingSize.Subtract(ActualComponentSize.Size, 0, 0);
        }

        // SharedSize = element-wise max of all shared component sizes
        // (used by outer measurement to compute Max(SharedSize, ContentSize))
        sharedSize = sharedSize.Add(MaxSharedComponentSize);
        // Total component contribution = unshared sum + max-shared
        var TotalComponentSize = UnsharedComponentSum.Add(MaxSharedComponentSize);
        Total = Total.Add(TotalComponentSize);

        if (Total.Width <= 0 && Total.Height <= 0)
        {
            Total = new(0);
        }

        return Total;
    }

    /// <summary>This method should not include <see cref="Margin"/> nor <see cref="Padding"/>.</summary>
    /// <param name="sharedSize">Typically 0. This represents how much of the self measurement can be shared with the measurement of the content.<para/>
    /// For example, a checkbox contains a checkable rectangular portion that is in-line with the content.<br/>
    /// So if that checkable rectangle has height=16, and content has height=20, the total height is '16 + Math.Max(0, 20-16)' rather than 16+20=36.</param>
    public virtual Thickness MeasureSelfOverride(Size AvailableSize, out Thickness sharedSize)
    {
        sharedSize = new(0);
        return new(0);
    }

    //  Note: This is split into 2 methods because MGContentHost declares an abstract override on UpdateContentMeasurement,
    //  but some derived classes may still want to call the base implementation
    //  More info: https://stackoverflow.com/questions/42271087/how-to-call-a-base-method-that-is-declared-as-abstract-override
    protected virtual Thickness UpdateContentMeasurement(Size AvailableSize) => UpdateContentMeasurementBaseImplementation(AvailableSize);
    protected Thickness UpdateContentMeasurementBaseImplementation(Size AvailableSize) => new(0);
    #endregion Measure
    #endregion Layout

    #region Visual Tree
    private static readonly IReadOnlyList<MGElement> _emptyElementList = new List<MGElement>(0).AsReadOnly();

    /// <param name="IncludeInactive">If true, inactive content (child content which is unable to receive inputs, regardless of its <see cref="IsHitTestVisible"/> value,<br/>
    /// such as an unselected tab within a <see cref="MGTabControl"/>) will also be enumerated.</param>
    /// <param name="includeActive">If true, active content will also be enumerated. Recommended value: true</param>
    public virtual IReadOnlyList<MGElement> GetVisualTreeChildren(bool IncludeInactive, bool includeActive)
    {
        if (includeActive)
        {
            // Cache (Task 16): store the resolved active-children list between calls and only recompute
            // when _vtcCacheDirty is true (set by InvalidateVtcCache() from children-collection changes).
            if (!IncludeInactive)
            {
                if (!_vtcCacheDirty && _vtcCacheActiveOnly != null)
                {
                    return _vtcCacheActiveOnly;
                }

                var children = GetChildren();
                List<MGElement> result = new();
                foreach (var Child in children)
                {
                    result.Add(Child);
                }
                _vtcCacheActiveOnly = result;
                _vtcCacheDirty = false;
                return result;
            }

            // (true, true) — include inactive + active; not cached per-frame because inactive set
            // may change without a _Children mutation (e.g. tab-selection changes).
            var allChildren = GetChildren();
            if (allChildren is IReadOnlyList<MGElement> arl)
            {
                return arl;
            }

            if (allChildren is List<MGElement> al)
            {
                return al;
            }

            List<MGElement> allResult = new();
            foreach (var Child in allChildren)
            {
                allResult.Add(Child);
            }

            return allResult;
        }
        return _emptyElementList;
    }

    /// <summary>True when <paramref name="child"/> is a child of this element that it does not currently show.</summary>
    internal virtual bool IsInactiveChild(MGElement child) => false;

    /// <summary>The children keyboard navigation walks. A panel that leaves what its viewport does not show out of the visual tree
    /// gives them all here, so they stay navigation targets (ADR-0056).</summary>
    internal virtual IReadOnlyList<MGElement> GetNavigationChildren() => GetVisualTreeChildren(true, true);

    // ---- Visual-tree-children cache (Task 16) -----------------------------------
    // Caches the result of GetVisualTreeChildren(false, true) between frames so that
    // repeated calls within the same frame avoid re-resolving the underlying collection.
    // Invalidated by InvalidateVtcCache() whenever children are added or removed.
    private IReadOnlyList<MGElement> _vtcCacheActiveOnly;
    private bool _vtcCacheDirty = true;

    /// <summary>Invalidates the cached result of <see cref="GetVisualTreeChildren(bool, bool)"/>.<para/>
    /// Call this whenever the set of active visual-tree children changes (e.g. when <see cref="_Children"/> is mutated).</summary>
    protected internal void InvalidateVtcCache()
    {
        _vtcCacheDirty = true;
        _vtcCacheActiveOnly = null;
    }
    // ---- End cache fields -------------------------------------------------------

    public enum TreeTraversalMode
    {
        /// <summary>Visits the root node, then visits its children</summary>
        Preorder,
        /// <summary>Visits the root node's children, then visits itself</summary>
        Postorder
    }

    public bool TryFindParentOfType<T>(out T Result, bool includeSelf = false)
    {
        if (includeSelf && this is T TypedItem)
        {
            Result = TypedItem;
            return true;
        }
        else if (Parent != null)
        {
            return Parent.TryFindParentOfType(out Result, true);
        }
        else
        {
            Result = default;
            return false;
        }
    }

    /// <summary>Returns true if this <see cref="MGElement"/> is the same reference as the given <paramref name="Element"/>,<br/>
    /// or if this <see cref="MGElement"/> is a parent of the given <paramref name="Element"/> anywhere along the visual tree (does not need to be the immediate parent)</summary>
    public bool IsSelfOrAncestorOf(MGElement Element)
    {
        var Current = Element;

        while (Current != null)
        {
            if (Current == this)
            {
                return true;
            }

            Current = Current.Parent;
        }

        return false;
    }

    /// <param name="IncludeSelf">If true, may return a reference to this element, or to one of this element's components (if <paramref name="includeComponents"/> is also true).</param>
    /// <param name="includeComponents">If true, may returns a reference to a component of an element, such as the button part of an <see cref="MGCheckBox"/>.</param>
    /// <param name="traversalMode">The order to visit the nodes in.</param>
    public IEnumerable<MGElement> TraverseVisualTree(bool IncludeSelf = true, bool includeComponents = true, bool includeToolTips = true, bool includeContextMenus = true, TreeTraversalMode traversalMode = TreeTraversalMode.Preorder)
        => TraverseVisualTree<MGElement>(IncludeSelf, includeComponents, includeToolTips, includeContextMenus, traversalMode);

    /// <param name="IncludeSelf">If true, may return a reference to this element, or to one of this element's components (if <paramref name="includeComponents"/> is also true).</param>
    /// <param name="includeComponents">If true, may returns a reference to a component of an element, such as the button part of an <see cref="MGCheckBox"/>.</param>
    /// <param name="traversalMode">The order to visit the nodes in.</param>
    public IEnumerable<T> TraverseVisualTree<T>(bool IncludeSelf = true, bool includeComponents = true,
        bool includeToolTips = true, bool includeContextMenus = true, TreeTraversalMode traversalMode = TreeTraversalMode.Preorder)
        where T : MGElement
    {
        if (traversalMode == TreeTraversalMode.Preorder && IncludeSelf)
        {
            if (this is T TypedItem)
            {
                yield return TypedItem;
            }

            if (includeComponents)
            {
                foreach (var Component in Components)
                {
                    foreach (var Item in Component.BaseElement.TraverseVisualTree<T>(true, includeComponents, includeToolTips, includeContextMenus, traversalMode))
                    {
                        yield return Item;
                    }
                }
            }

            if (includeToolTips && ToolTip != null)
            {
                foreach (var Item in ToolTip.TraverseVisualTree<T>(true, includeComponents, includeToolTips, includeContextMenus, traversalMode))
                {
                    yield return Item;
                }
            }

            if (includeContextMenus && ContextMenu != null)
            {
                foreach (var Item in ContextMenu.TraverseVisualTree<T>(true, includeComponents, includeToolTips, includeContextMenus, traversalMode))
                {
                    yield return Item;
                }
            }
        }

        foreach (var Child in GetVisualTreeChildren(true, true))
        {
            foreach (var Item in Child.TraverseVisualTree<T>(true, includeComponents, includeToolTips, includeContextMenus, traversalMode))
            {
                yield return Item;
            }
        }

        if (traversalMode == TreeTraversalMode.Postorder && IncludeSelf)
        {
            if (includeComponents)
            {
                foreach (var Component in Components)
                {
                    foreach (var Item in Component.BaseElement.TraverseVisualTree<T>(true, includeComponents, includeToolTips, includeContextMenus, traversalMode))
                    {
                        yield return Item;
                    }
                }
            }

            if (includeToolTips && ToolTip != null)
            {
                foreach (var Item in ToolTip.TraverseVisualTree<T>(true, includeComponents, includeToolTips, includeContextMenus, traversalMode))
                {
                    yield return Item;
                }
            }

            if (includeContextMenus && ContextMenu != null)
            {
                foreach (var Item in ContextMenu.TraverseVisualTree<T>(true, includeComponents, includeToolTips, includeContextMenus, traversalMode))
                {
                    yield return Item;
                }
            }

            if (this is T TypedItem)
            {
                yield return TypedItem;
            }
        }
    }

    /// <summary>Returns the first element in the visual tree that satisfies the given <paramref name="Predicate"/></summary>
    /// <param name="includeSelf">If true, may return a reference to this element, or to one of this element's components (if <paramref name="includeComponents"/> is also true).</param>
    /// <param name="includeComponents">If true, may returns a reference to a component of an element, such as the button part of an <see cref="MGCheckBox"/>.</param>
    /// <param name="traversalMode">The order to visit the nodes and evaluate the <paramref name="Predicate"/> in.</param>
    /// <returns>The first match, or null if no valid match was found.</returns>
    public MGElement FindElement(Predicate<MGElement> Predicate, bool includeSelf = true, bool includeComponents = true,
        bool includeToolTips = true, bool includeContextMenus = true, TreeTraversalMode traversalMode = TreeTraversalMode.Preorder)
        => TraverseVisualTree<MGElement>(includeSelf, includeComponents, includeToolTips, includeContextMenus, traversalMode).FirstOrDefault(x => Predicate(x));

    /// <summary>Returns the first element in the visual tree of type=<typeparamref name="T"/> that satisfies the given <paramref name="Predicate"/></summary>
    /// <param name="includeSelf">If true, may return a reference to this element, or to one of this element's components (if <paramref name="includeComponents"/> is also true).</param>
    /// <param name="includeComponents">If true, may returns a reference to a component of an element, such as the button part of an <see cref="MGCheckBox"/>.</param>
    /// <param name="traversalMode">The order to visit the nodes and evaluate the <paramref name="Predicate"/> in.</param>
    /// <returns>The first match, or null if no valid match was found.</returns>
    public T FindElement<T>(Predicate<T> Predicate, bool includeSelf = true, bool includeComponents = true,
        bool includeToolTips = true, bool includeContextMenus = true, TreeTraversalMode traversalMode = TreeTraversalMode.Preorder)
        where T : MGElement
        => TraverseVisualTree<T>(includeSelf, includeComponents, includeToolTips, includeContextMenus, traversalMode).FirstOrDefault(x => Predicate(x));

    /// <summary>Returns all elements in the visual tree that satisfy the given <paramref name="Predicate"/></summary>
    /// <param name="includeSelf">If true, may return a reference to this element, or to one of this element's components (if <paramref name="includeComponents"/> is also true).</param>
    /// <param name="includeComponents">If true, may returns a reference to a component of an element, such as the button part of an <see cref="MGCheckBox"/>.</param>
    /// <param name="traversalMode">The order to visit the nodes and evaluate the <paramref name="Predicate"/> in.</param>
    public IEnumerable<MGElement> GetElements(Predicate<MGElement> Predicate, bool includeSelf = true, bool includeComponents = true,
        bool includeToolTips = true, bool includeContextMenus = true, TreeTraversalMode traversalMode = TreeTraversalMode.Preorder)
        => TraverseVisualTree<MGElement>(includeSelf, includeComponents, includeToolTips, includeContextMenus, traversalMode).Where(x => Predicate(x));

    /// <summary>Returns all elements in the visual tree of type=<typeparamref name="T"/> that satisfy the given <paramref name="Predicate"/></summary>
    /// <param name="includeSelf">If true, may return a reference to this element, or to one of this element's components (if <paramref name="includeComponents"/> is also true).</param>
    /// <param name="includeComponents">If true, may returns a reference to a component of an element, such as the button part of an <see cref="MGCheckBox"/>.</param>
    /// <param name="traversalMode">The order to visit the nodes and evaluate the <paramref name="Predicate"/> in.</param>
    public IEnumerable<T> GetElements<T>(Predicate<T> Predicate, bool includeSelf = true, bool includeComponents = true,
        bool includeToolTips = true, bool includeContextMenus = true, TreeTraversalMode traversalMode = TreeTraversalMode.Preorder)
        where T : MGElement
        => TraverseVisualTree<T>(includeSelf, includeComponents, includeToolTips, includeContextMenus, traversalMode).Where(x => Predicate(x));

    public IEnumerable<MGElement> EnumerateVisualTree(bool IncludeSelf = true)
        => TraverseVisualTree(IncludeSelf, true, true, true, TreeTraversalMode.Preorder);
    #endregion Visual Tree
}