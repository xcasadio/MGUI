using MGUI.Core.UI;
using MGUI.Core.UI.Adorners;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Styling;
using MGUI.Core.UI.XAML;
using MGUI.Shared.Helpers;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

namespace MGUI.Tests.Architecture;

public class ControlTemplateInfrastructureTests
{
    private static readonly string RepoRoot = TestRepository.Root;

    [Fact]
    public void Child_Scope_Falls_Back_To_Parent_Control_Template()
    {
        MGResources desktop = new(new MGTheme("Arial"));
        MGControlTemplate template = new("Overlay.Chrome", _ => { });
        desktop.AddControlTemplate(template);

        MGResources subtree = new(desktop, UIResourceScope.Subtree);

        Assert.True(subtree.TryGetControlTemplate("Overlay.Chrome", out MGControlTemplate resolved));
        Assert.Same(template, resolved);
        Assert.Same(desktop.ControlTemplates, desktop.Definitions.ControlTemplates);
    }

    [Fact]
    public void Child_Scope_Can_Override_Parent_Control_Template()
    {
        MGResources desktop = new(new MGTheme("Arial"));
        MGControlTemplate parentTemplate = new("Overlay.Chrome", _ => { });
        MGControlTemplate childTemplate = new("Overlay.Chrome", _ => { });
        desktop.AddControlTemplate(parentTemplate);

        MGResources subtree = new(desktop, UIResourceScope.Subtree);
        subtree.AddControlTemplate(childTemplate);

        Assert.True(subtree.TryGetControlTemplate("Overlay.Chrome", out MGControlTemplate resolved));
        Assert.Same(childTemplate, resolved);
    }

    [Fact]
    public void Control_Template_Can_Apply_Without_Live_Element_Instance()
    {
        bool wasApplied = false;
        MGControlTemplate template = new("ContextMenu.Chrome", _ => wasApplied = true);

        template.Apply(new MGControlTemplateContext(null));

        Assert.True(wasApplied);
    }

    [Fact]
    public void Control_Template_Can_Expose_Structure_And_Defaults_As_Separate_Phases()
    {
        MGControlTemplateStructure attachedStructure = null;
        int applyDefaultsCount = 0;

        MGControlTemplate template = new(
            "Window.Structured",
            context =>
            {
                return new MGControlTemplateStructure(null);
            },
            (_, structure) => attachedStructure = structure,
            _ => applyDefaultsCount++);

        MGControlTemplateContext context = new(null);

        MGControlTemplateStructure structure = template.CreateStructure(context);
        template.AttachStructure(context, structure);
        template.ApplyDefaults(context);

        Assert.True(template.SupportsStructure);
        Assert.True(template.SupportsAttachment);
        Assert.Null(structure.Root);
        Assert.Same(structure, attachedStructure);
        Assert.Equal(1, applyDefaultsCount);
    }

    [Fact]
#pragma warning disable SYSLIB0050
    public void Control_Template_Structure_Can_Record_Detached_Roots()
#pragma warning restore SYSLIB0050
    {
        MGElement detachedRoot = (MGElement)FormatterServices.GetUninitializedObject(typeof(MGTextBlock));

        MGControlTemplateStructure structure = new(null, null, new[] { detachedRoot });

        Assert.Single(structure.DetachedRoots);
        Assert.Same(detachedRoot, structure.DetachedRoots[0]);
    }

    [Fact]
    public void Legacy_Control_Template_Apply_Remains_Defaults_Only()
    {
        bool applyDefaultsCalled = false;
        MGControlTemplate template = new("Legacy", _ => applyDefaultsCalled = true);

        template.Apply(new MGControlTemplateContext(null));

        Assert.False(template.SupportsStructure);
        Assert.False(template.SupportsAttachment);
        Assert.True(applyDefaultsCalled);
        Assert.Null(template.CreateStructure(new MGControlTemplateContext(null)));
    }

    [Fact]
    public void BuiltIn_Control_Template_Catalog_Registers_Dark_Templates()
    {
        MGResources resources = new(new MGTheme("Arial"));

        MGControlTemplateCatalog.RegisterDefaults(resources);

        Assert.True(resources.TryGetControlTemplate("Dark.Window", out _));
        Assert.True(resources.TryGetControlTemplate("Dark.ListBox", out _));
        Assert.True(resources.TryGetControlTemplate("Dark.DockSplitter", out _));
    }

    [Fact]
    public void Dock_Preview_Overlay_Uses_Explicit_Surface_And_Border_Parts()
    {
        BindingFlags flags = BindingFlags.Public | BindingFlags.Static;

        Assert.NotNull(typeof(MGDockPreviewOverlay).GetField(nameof(MGDockPreviewOverlay.SurfacePartName), flags));
        Assert.NotNull(typeof(MGDockPreviewOverlay).GetField(nameof(MGDockPreviewOverlay.BorderPartName), flags));
        Assert.True(typeof(MGBoundsAdorner).IsAssignableFrom(typeof(MGDockPreviewOverlay)));

        string source = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Docking", "Controls", "MGDockPreviewOverlay.cs"));

        Assert.Contains("public class MGDockPreviewOverlay : MGBoundsAdorner", source);
        Assert.Contains("TargetBoundsOverride", source);
        // Backlog task 8: the parts come from the Dock.PreviewOverlay.Default template and the colors from the theme.
        Assert.Contains("DefaultControlTemplateName = MGControlTemplateCatalog.DockPreviewOverlayTemplateName;", source);
        Assert.Contains("protected internal override void AttachControlTemplateStructure", source);
        Assert.DoesNotContain("RegisterTemplatePart(SurfacePartName", source);
        Assert.DoesNotContain("RegisterTemplatePart(BorderPartName", source);
        Assert.DoesNotContain("new Color(0, 122, 204", source);
    }

    [Fact]
    public void Dock_Splitter_Uses_Explicit_Surface_Accent_And_Grip_Parts()
    {
        string splitterSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Docking", "Controls", "MGDockSplitterBar.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));
        string symbolElementsSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "UISymbolElements.cs"));
        string symbolDrawingSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "UISymbolDrawing.cs"));

        // Backlog task 8: the control declares and attaches its parts, only the Dock.Splitter.Default template creates them.
        Assert.Contains("protected internal override IEnumerable<MGControlTemplatePartRequirement> GetRequiredControlTemplateParts()", splitterSource);
        Assert.Contains("protected internal override void AttachControlTemplateStructure", splitterSource);
        Assert.DoesNotContain("RegisterTemplatePart(", splitterSource);
        Assert.Contains("structure.AddPart(MGDockSplitterBar.GripPartName, new MGGripDotsIcon(window));", catalogSource);
        Assert.Contains("public class MGGripDotsIcon", symbolElementsSource);
        Assert.Contains("DrawGripDots", symbolDrawingSource);
        Assert.DoesNotContain("public override void DrawSelf", splitterSource);
        Assert.DoesNotContain("DrawGripDots(ElementDrawArgs DA, Rectangle bounds)", splitterSource);
    }

    [Fact]
    public void Dock_Tab_Item_Uses_Explicit_Accent_And_Icon_Parts()
    {
        string tabItemSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Docking", "Controls", "MGDockTabItem.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));
        string symbolElementsSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "UISymbolElements.cs"));
        string symbolDrawingSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "UISymbolDrawing.cs"));

        // Backlog task 9: the seven parts come from the Dock.TabItem.Default template, the tab attaches them and wires the close click.
        Assert.Contains("protected internal override void AttachControlTemplateStructure", tabItemSource);
        Assert.Contains("closeButton.MouseHandler.LMBReleasedInside += OnCloseButtonReleased;", tabItemSource);
        Assert.DoesNotContain("RegisterTemplatePart(", tabItemSource);
        Assert.Contains("structure.AddPart(MGDockTabItem.PinIconPartName, new MGDockPinIcon(window));", catalogSource);
        Assert.Contains("public class MGCloseIcon", symbolElementsSource);
        Assert.Contains("public class MGDockPinIcon", symbolElementsSource);
        Assert.Contains("DrawCloseIcon", symbolDrawingSource);
        Assert.Contains("DrawDockPinIcon", symbolDrawingSource);
        Assert.DoesNotContain("public override void DrawSelf", tabItemSource);
        Assert.Contains("protected override void DrawContents", tabItemSource);
        Assert.Contains("child?.Draw(DA);", tabItemSource);
    }

    [Fact]
    public void Dock_Tab_Group_Uses_Explicit_Accent_And_Header_Icon_Parts()
    {
        string tabGroupSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Docking", "Controls", "MGDockTabGroup.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));
        string symbolElementsSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "UISymbolElements.cs"));
        string symbolDrawingSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "UISymbolDrawing.cs"));

        // Backlog task 9: the four parts come from the Dock.TabGroup.Default template; the compact button hover and the icon colors come from the theme.
        Assert.Contains("DefaultControlTemplateName = MGControlTemplateCatalog.DockTabGroupTemplateName;", tabGroupSource);
        Assert.Contains("protected internal override void AttachControlTemplateStructure", tabGroupSource);
        Assert.DoesNotContain("RegisterTemplatePart(", tabGroupSource);
        Assert.DoesNotContain("new Color(70, 70, 74)", tabGroupSource);
        Assert.DoesNotContain("new Color(200, 200, 200)", tabGroupSource);
        Assert.Contains("structure.AddPart(MGDockTabGroup.WindowStateIconPartName, new MGWindowStateIcon(window));", catalogSource);
        Assert.Contains("public class MGEllipsisIcon", symbolElementsSource);
        Assert.Contains("public class MGWindowStateIcon", symbolElementsSource);
        Assert.Contains("DrawEllipsisIcon", symbolDrawingSource);
        Assert.Contains("DrawWindowStateIcon", symbolDrawingSource);
        Assert.DoesNotContain("public override void DrawSelf", tabGroupSource);
        Assert.Contains("protected override void DrawContents", tabGroupSource);
        Assert.Contains("child?.Draw(DA);", tabGroupSource);
    }

    [Fact]
    public void Dock_Auto_Hide_Strip_Uses_Rotated_Label_And_Separator_Part()
    {
        string stripSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Docking", "Controls", "MGDockAutoHideStrip.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));
        string rotatedTextSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGRotatedTextLabel.cs"));

        // Backlog task 8: the separator comes from the Dock.AutoHideStrip.Default template; the panel buttons stay built by the strip.
        Assert.Contains("protected internal override void AttachControlTemplateStructure", stripSource);
        Assert.DoesNotContain("RegisterTemplatePart(", stripSource);
        Assert.Contains("structure.AddPart(MGDockAutoHideStrip.SeparatorPartName, separator);", catalogSource);
        Assert.Contains("new MGRotatedTextLabel(ParentWindow, title)", stripSource);
        Assert.Contains("public class MGRotatedTextLabel", rotatedTextSource);
        Assert.Contains("protected override void DrawContents", stripSource);
        Assert.Contains("child?.Draw(DA);", stripSource);
    }

    [Fact]
    public void Dock_Drop_Indicators_Use_Explicit_Zone_Elements()
    {
        string indicatorsSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Docking", "Controls", "MGDockDropIndicators.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));
        string symbolDrawingSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "UISymbolDrawing.cs"));

        Assert.Contains("internal sealed class MGDockDropZoneIndicator : MGElement", indicatorsSource);
        // Backlog task 8: the nine zones come from the Dock.DropIndicators.Default template, the control gives each its zone.
        Assert.Contains("protected internal override void AttachControlTemplateStructure", indicatorsSource);
        Assert.Contains("LeftZoneElement = BindZoneElement(LeftZoneElement, Structure, LeftDropZonePartName, DockZone.Left, false);", indicatorsSource);
        Assert.Contains("HostBottomZoneElement = BindZoneElement(HostBottomZoneElement, Structure, HostBottomDropZonePartName, DockZone.Bottom, true);", indicatorsSource);
        Assert.DoesNotContain("RegisterTemplatePart(", indicatorsSource);
        Assert.Contains("structure.AddPart(partName, new MGDockDropZoneIndicator(window));", catalogSource);
        Assert.Contains("public override IEnumerable<MGElement> GetChildren()", indicatorsSource);
        Assert.Contains("SyncZoneVisuals();", indicatorsSource);
        Assert.Contains("DrawFilledTriangleArrow", symbolDrawingSource);
        Assert.DoesNotContain("public override void DrawSelf(ElementDrawArgs DA, Rectangle LayoutBounds)", indicatorsSource);
        Assert.DoesNotContain("private void DrawZoneIndicator", indicatorsSource);
        Assert.Contains("protected override void DrawContents", indicatorsSource);
    }

    [Fact]
    public void Dock_Auto_Hide_Drawer_Uses_Explicit_Border_Grip_And_Icon_Parts()
    {
        string drawerSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Docking", "Controls", "MGDockAutoHideDrawer.cs"));
        string symbolElementsSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "UISymbolElements.cs"));

        // Backlog task 9: the eight parts come from the Dock.AutoHideDrawer.Default template, the drawer attaches them and wires the pin and close clicks.
        Assert.Contains("protected internal override void AttachControlTemplateStructure", drawerSource);
        Assert.Contains("pinButton.MouseHandler.LMBReleasedInside += OnPinButtonReleased;", drawerSource);
        Assert.DoesNotContain("RegisterTemplatePart(", drawerSource);
        Assert.Contains("public class MGDockPinIcon", symbolElementsSource);
        Assert.Contains("public class MGCloseIcon", symbolElementsSource);
        Assert.Contains("protected override void DrawContents", drawerSource);
        Assert.Contains("child?.Draw(DA);", drawerSource);
        Assert.DoesNotContain("GetResources().TryDrawTexture(DA.DT, \"DockPin\"", drawerSource);
    }

    [Fact]
    public void Dock_Split_Container_Relies_On_Child_Rendering_Only()
    {
        string splitContainerSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Docking", "Controls", "MGDockSplitContainer.cs"));

        Assert.Contains("public override IEnumerable<MGElement> GetChildren()", splitContainerSource);
        Assert.DoesNotContain("public override void DrawSelf", splitContainerSource);
        Assert.Contains("protected override void DrawContents", splitContainerSource);
        Assert.Contains("child?.Draw(DA);", splitContainerSource);
    }

    [Fact]
    public void Dock_Host_Declares_Explicit_Overlay_And_Auto_Hide_Parts()
    {
        string hostSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Docking", "Controls", "MGDockHost.cs"));

        Assert.Contains("public const string PreviewOverlayPartName = \"PART_PreviewOverlay\";", hostSource);
        Assert.Contains("public const string DropIndicatorsPartName = \"PART_DropIndicators\";", hostSource);
        Assert.Contains("public const string LeftAutoHideStripPartName = \"PART_LeftAutoHideStrip\";", hostSource);
        Assert.Contains("public const string BottomAutoHideStripPartName = \"PART_BottomAutoHideStrip\";", hostSource);
        Assert.Contains("public const string AutoHideDrawerPartName = \"PART_AutoHideDrawer\";", hostSource);
        // Backlog task 9: the seven surfaces come from the Dock.Host.Default template; the host attaches them and keeps the docking orchestration.
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));
        Assert.Contains("protected internal override void AttachControlTemplateStructure", hostSource);
        Assert.DoesNotContain("RegisterTemplatePart(", hostSource);
        Assert.Contains("structure.AddPart(MGDockHost.AutoHideDrawerPartName, new MGDockAutoHideDrawer(window));", catalogSource);
    }

    [Fact]
    public void Visual_State_Projection_Maps_State_Transitions_To_Target_Action()
    {
        bool highlighted = false;
        using MGVisualStateProjection projection = new(null, (_, current) =>
        {
            highlighted = current.IsPressedOrHovered || current.IsSelected;
        }, ApplyImmediately: false);

        projection.Apply(new(PrimaryVisualState.Normal, SecondaryVisualState.None), new(PrimaryVisualState.Normal, SecondaryVisualState.Hovered));
        Assert.True(highlighted);

        projection.Apply(new(PrimaryVisualState.Normal, SecondaryVisualState.Hovered), new(PrimaryVisualState.Normal, SecondaryVisualState.None));
        Assert.False(highlighted);

        projection.Apply(new(PrimaryVisualState.Normal, SecondaryVisualState.None), new(PrimaryVisualState.Selected, SecondaryVisualState.None));
        Assert.True(highlighted);
    }

    [Fact]
    public void Default_Catalog_Registers_Priority_And_Selection_Control_Templates()
    {
        MGResources resources = new(new MGTheme("Arial"));

        MGControlTemplateCatalog.RegisterDefaults(resources);

        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.WindowTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.ToolTipTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.OverlayTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.ContextMenuTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.ContextMenuItemTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.ListBoxTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.ListViewTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.ComboBoxTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.ComboBoxDropdownItemTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.TreeViewTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.TextBoxTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.TabControlTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.SelectedTabHeaderTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.UnselectedTabHeaderTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.DockTabItemTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.DockAutoHideDrawerTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.DockAutoHideStripTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.DockSplitterTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.DockDropIndicatorsTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.DockPreviewOverlayTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.DockTabGroupTemplateName, out _));
        Assert.True(resources.TryGetControlTemplate(MGControlTemplateCatalog.DockHostTemplateName, out _));
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.WindowTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.OverlayTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.ListBoxTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.ListViewTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.ComboBoxTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.TreeViewTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.TextBoxTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.TabControlTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.DockSplitterTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.DockDropIndicatorsTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.DockPreviewOverlayTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.DockAutoHideStripTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.DockTabItemTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.DockTabGroupTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.DockAutoHideDrawerTemplateName].SupportsStructure);
        Assert.True(resources.ControlTemplates[MGControlTemplateCatalog.DockHostTemplateName].SupportsStructure);
    }

    [Fact]
    public void Xaml_Element_Exposes_Control_Template_Name()
    {
        Assert.Equal(typeof(string), typeof(Element).GetProperty(nameof(Element.ControlTemplate))?.PropertyType);
    }

    [Fact]
    public void MGElement_Exposes_Default_Control_Template_Fallback()
    {
        Assert.Equal(typeof(string), typeof(MGElement).GetProperty(nameof(MGElement.DefaultControlTemplateName))?.PropertyType);
    }

    [Fact]
    public void Control_Template_Context_Flags_Theme_Refresh()
    {
        bool? observedFlag = null;
        MGControlTemplate template = new("Window.Chrome", context => observedFlag = context.IsThemeRefresh);

        template.Apply(new MGControlTemplateContext(null, true));

        Assert.True(observedFlag);
    }

    [Fact]
    public void Theme_Exposes_Window_Chrome_Defaults()
    {
        MGTheme theme = new("Arial");

        Assert.Equal(new MonoGame.Extended.Thickness(5), theme.Window.Padding);
        Assert.Equal(new MonoGame.Extended.Thickness(2), theme.Window.BorderThickness);
        Assert.Equal(new MonoGame.Extended.Thickness(2), theme.Window.TitleBarPadding);
        Assert.Equal(24, theme.Window.TitleBarMinHeight);
        Assert.Equal(new MonoGame.Extended.Thickness(1), theme.Window.CloseButtonMargin);
        Assert.Equal(new MonoGame.Extended.Thickness(0), theme.Window.CloseButtonPadding);
        Assert.Equal(16, theme.Window.CloseButtonMinWidth);
        Assert.Equal(16, theme.Window.CloseButtonMinHeight);
    }

    [Fact]
    public void Theme_Exposes_Composite_Control_Default_Groups()
    {
        MGTheme theme = new("Arial");

        Assert.NotNull(theme.Overlay);
        Assert.NotNull(theme.ContextMenu);
        Assert.NotNull(theme.ContextMenuItem);
        Assert.NotNull(theme.ListBox);
        Assert.NotNull(theme.ListView);
        Assert.NotNull(theme.ComboBox);
        Assert.NotNull(theme.TreeViewTemplate);
        Assert.NotNull(theme.TabControl);
    }

    [Fact]
    public void MGElement_Exposes_Runtime_Attach_Hook_For_Structural_Control_Templates()
    {
        Assert.NotNull(typeof(MGElement).GetMethod("AttachControlTemplateStructure", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public));
    }

    [Fact]
    public void MGElement_Runtime_Path_Separates_Structure_From_Theme_Refresh()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGElement.cs"));

        Assert.Contains("Template.CreateStructure", source);
        Assert.Contains("AttachControlTemplateStructure(Structure)", source);
        Assert.Contains("ResolveControlTemplateName()", source);
        Assert.Contains("_appliedTemplateStructure == null || TemplateChanged", source);
    }

    [Fact]
    public void MGElement_Resolves_Control_Templates_In_Local_Theme_Default_Order()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGElement.cs"));

        int localIndex = source.IndexOf("return ControlTemplateName;", StringComparison.Ordinal);
        int runtimeTypeThemeIndex = source.IndexOf("Theme.TryGetControlTemplateMapping(GetType()", StringComparison.Ordinal);
        int themeIndex = source.IndexOf("Theme.TryGetControlTemplateMapping(ElementType", StringComparison.Ordinal);
        int fallbackIndex = source.IndexOf("return DefaultControlTemplateName;", StringComparison.Ordinal);

        Assert.True(localIndex >= 0);
        Assert.True(runtimeTypeThemeIndex > localIndex);
        Assert.True(themeIndex > runtimeTypeThemeIndex);
        Assert.True(fallbackIndex > themeIndex);
    }

    [Fact]
    public void Composite_Controls_Rebind_Components_When_Template_Structure_Changes()
    {
        string tabControlSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTabControl.cs"));
        string listBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGListBox.cs"));
        string comboBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGComboBox.cs"));
        string textBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTextBox.cs"));
        string windowSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGWindow.cs"));
        string overlaySource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGOverlay.cs"));

        Assert.Contains("EnsureComponentBinding", tabControlSource);
        Assert.Contains("EnsureComponentBinding", listBoxSource);
        Assert.Contains("EnsureComponentBinding", comboBoxSource);
        Assert.Contains("EnsureComponentBinding", textBoxSource);
        Assert.Contains("EnsureComponentBinding", windowSource);
        Assert.Contains("EnsureComponentBinding", overlaySource);
    }

    [Fact]
    public void Migrated_Controls_Use_Default_Control_Template_Fallback_Instead_Of_Explicit_Local_Name()
    {
        string[] paths = new[]
        {
            Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGWindow.cs"),
            Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGOverlay.cs"),
            Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGContextMenu.cs"),
            Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGListBox.cs"),
            Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGListView.cs"),
            Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTreeView.cs"),
            Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTextBox.cs"),
            Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTabControl.cs"),
            Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGComboBox.cs"),
            Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGToolTip.cs"),
        };

        foreach (string path in paths)
        {
            string source = File.ReadAllText(path);
            Assert.Contains("DefaultControlTemplateName = MGControlTemplateCatalog.", source);
        }
    }

    [Fact]
    public void MGTabControl_Template_Attach_Binds_Headers_Panel_Directly_To_HeaderPresenter()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTabControl.cs"));

        Assert.Contains("HeaderPresenter.SetContent(HeadersPanelElement);", source);
        Assert.Contains("HeadersPanelElement.TryRemoveAll();", source);
    }

    [Fact]
    public void MGTabControl_Default_Header_Wrappers_Use_Control_Template_Names()
    {
        string tabControlSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTabControl.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));

        Assert.Contains("SelectedTabHeaderControlTemplateName", tabControlSource);
        Assert.Contains("UnselectedTabHeaderControlTemplateName", tabControlSource);
        Assert.Contains("HeaderWrapper.ControlTemplateName", tabControlSource);
        Assert.Contains("DefaultHeaderWrapperMetadataKey", tabControlSource);
        Assert.Contains("ApplyHeaderWrapperTemplate(OldHeaderWrapper, Tab.IsTabSelected);", tabControlSource);
        Assert.Contains("OldHeaderWrapper.InvalidateLayoutTree();", tabControlSource);
        Assert.Contains("if (!UsesCustomHeaderFactories && IsDefaultHeaderWrapper(OldHeaderWrapper))", tabControlSource);
        Assert.Contains("var NewHeaderWrapper = CreateHeaderWrapper(Tab);", tabControlSource);
        Assert.Contains("ApplyTabControlHeadersPanelSettings", catalogSource);
        Assert.Contains("public static MGElement CreateDefaultTabHeaderContent", catalogSource);
        Assert.Contains("AddTab(MGControlTemplateCatalog.CreateDefaultTabHeaderContent(ParentWindow, TabHeader), TabContent);", tabControlSource);
        Assert.Contains("SelectedTabHeaderTemplateName = \"TabControl.Header.Selected\"", catalogSource);
        Assert.Contains("UnselectedTabHeaderTemplateName = \"TabControl.Header.Unselected\"", catalogSource);
        Assert.DoesNotContain("=> AddTab(new MGTextBlock(ParentWindow, TabHeader), TabContent);", tabControlSource);
    }

    [Fact]
    public void MGTabControl_Side_Header_Defaults_Differentiate_Selected_And_Unselected_Offsets()
    {
        string tabControlSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTabControl.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));

        // Backlog task 14: the side header padding comes from the theme (TabControl.SideHeaderPadding, default 6,5,6,5).
        Assert.Contains("ApplyThemeDefault(IsSelected ? \"TabHeader.Selected.Padding.Left\" : \"TabHeader.Unselected.Padding.Left\", tabSettings.SideHeaderPadding", catalogSource);
        Assert.Contains("ApplyThemeDefault(IsSelected ? \"TabHeader.Selected.Padding.Right\" : \"TabHeader.Unselected.Padding.Right\", tabSettings.SideHeaderPadding", catalogSource);
        Assert.Contains("ApplyTemplateValue(IsSelected ? \"TabHeader.Selected.HorizontalAlignment.Left\" : \"TabHeader.Unselected.HorizontalAlignment.Left\", HorizontalAlignment.Right", catalogSource);
        Assert.Contains("ApplyTemplateValue(IsSelected ? \"TabHeader.Selected.HorizontalAlignment.Right\" : \"TabHeader.Unselected.HorizontalAlignment.Right\", HorizontalAlignment.Left", catalogSource);
        Assert.Contains("UIInvalidationKind.Measure | UIInvalidationKind.Arrange", catalogSource);
        Assert.Contains("ApplyThemeDefault(IsSelected ? \"TabHeader.Selected.Padding.Left\"", catalogSource);
        Assert.Contains("MGControlTemplateCatalog.ApplyTabControlHeadersPanelSettings(this, HeadersPanelElement);", tabControlSource);
        Assert.DoesNotContain("HeadersPanelElement.Orientation = Orientation.Vertical;", tabControlSource);
        Assert.DoesNotContain("HeadersPanelElement.HorizontalAlignment = HorizontalAlignment.Right;", tabControlSource);
        Assert.Contains("UpdateHeadersPanelPreferredSize()", tabControlSource);
        Assert.Contains("HeadersPanelElement.PreferredWidth = maxWidth > 0 ? maxWidth : null;", tabControlSource);
        Assert.Contains("HeadersPanelElement.PreferredHeight = maxHeight > 0 ? maxHeight : null;", tabControlSource);
    }

    [Fact]
    public void Focus_Scope_Restore_Uses_Pointer_Focus_To_Avoid_Context_Menu_Autoscroll()
    {
        string navigationServiceSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Navigation", "UIFocusNavigationService.cs"));

        Assert.Contains("Desktop.QueueFocus(entry.RestoreFocusTarget, KeyboardFocusSource.Pointer, entry.WasFocusShown);", navigationServiceSource);
    }

    [Fact]
    public void MGDesktop_Does_Not_Scroll_Ancestor_Viewports_For_Floating_Context_Menu_Focus()
    {
        string contextMenuSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGContextMenu.cs"));

        Assert.Contains("initialFocusTarget?.Focus(KeyboardFocusSource.Pointer);", contextMenuSource);
    }

    [Fact]
    public void MGScrollViewer_Reapplies_Theme_Scrollbar_Brushes_On_Theme_Change()
    {
        string scrollViewerSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGScrollViewer.cs"));

        Assert.Contains("protected internal override void OnThemeChanged", scrollViewerSource);
        Assert.Contains("ScrollBarOuterBrush = CurrentTheme.ScrollBarOuterBrush.GetValue(true);", scrollViewerSource);
        Assert.Contains("ScrollBarInnerBrush = CurrentTheme.ScrollBarInnerBrush.GetValue(true);", scrollViewerSource);
    }

    [Fact]
    public void MGTabControl_Custom_Header_Factories_Are_Not_ReTemplated_After_Xaml_Factory_Application()
    {
        string tabControlSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTabControl.cs"));
        string xamlControlsSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "XAML", "Controls.cs"));

        Assert.Contains("if (UsesCustomHeaderFactories)", tabControlSource);
        Assert.Contains("HeaderWrapper.IsSelected = IsSelected;", tabControlSource);
        Assert.Contains("return;", tabControlSource);
        Assert.Contains("HeadersPanelElement?.InvalidateLayoutTree();", tabControlSource);
        Assert.Contains("Button.ApplyControlTemplate(false);", xamlControlsSource);
        Assert.Contains("SelectedTabHeaderTemplate.ApplySettings(TabItem, Button, true);", xamlControlsSource);
        Assert.Contains("UnselectedTabHeaderTemplate.ApplySettings(TabItem, Button, true);", xamlControlsSource);
    }

    [Fact]
    public void Control_Template_Requirement_Metadata_Is_Declared_For_Migrating_Controls()
    {
        Assert.Equal(typeof(MGWindow), typeof(MGWindow).GetMethod("GetRequiredControlTemplateParts", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType);
        Assert.Equal(typeof(MGContextMenu), typeof(MGContextMenu).GetMethod("GetRequiredControlTemplateParts", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType);
        Assert.Equal(typeof(MGOverlay), typeof(MGOverlay).GetMethod("GetRequiredControlTemplateParts", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType);
        Assert.Equal(typeof(MGListBox<>), typeof(MGListBox<>).GetMethod("GetRequiredControlTemplateParts", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType);
        Assert.Equal(typeof(MGListView<>), typeof(MGListView<>).GetMethod("GetRequiredControlTemplateParts", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType);
        Assert.Equal(typeof(MGTreeView), typeof(MGTreeView).GetMethod("GetRequiredControlTemplateParts", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType);
        Assert.Equal(typeof(MGTextBox), typeof(MGTextBox).GetMethod("GetRequiredControlTemplateParts", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType);
        Assert.Equal(typeof(MGTabControl), typeof(MGTabControl).GetMethod("GetRequiredControlTemplateParts", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType);
        Assert.Equal(typeof(MGComboBox<>), typeof(MGComboBox<>).GetMethod("GetRequiredControlTemplateParts", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType);
    }

    [Fact]
    public void TreeView_And_TextBox_Default_Templates_Are_Structural()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));
        string treeViewSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTreeView.cs"));
        string textBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTextBox.cs"));

        Assert.Contains("CreateTreeViewTemplate()", source);
        Assert.Contains("CreateTextBoxTemplate()", source);
        Assert.Contains("new(TreeViewTemplateName, CreateTreeViewTemplateStructure", source);
        Assert.Contains("new(TextBoxTemplateName, CreateTextBoxTemplateStructure", source);
        Assert.DoesNotContain("ApplyDefaultStyles();", treeViewSource);
        Assert.DoesNotContain("FocusedSelectionForegroundColor = Theme.TextBoxFocusedSelectionForeground;", textBoxSource);
    }

    [Fact]
    public void Control_Template_Value_Application_Uses_Template_Source_Metadata()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplate.cs"));
        string elementSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGElement.cs"));

        Assert.Contains("UIValueResolutionSource.Template", source);
        Assert.Contains("Owner.InvalidateTemplateValue(Invalidation);", source);
        Assert.Contains("internal void InvalidateTemplateValue(UIInvalidationKind invalidation)", elementSource);
        Assert.Contains("LayoutChanged(this, true);", elementSource);
    }

    [Fact]
    public void Parent_And_Selected_State_Changes_Invalidate_Layout_Subtrees()
    {
        string elementSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGElement.cs"));

        Assert.Contains("protected internal void SetParent(MGElement Value)", elementSource);
        Assert.Contains("InvalidateLayoutTree();", elementSource);
        Assert.Contains("public bool IsSelected", elementSource);
        Assert.Contains("LayoutChanged(this, true);", elementSource);
    }

    [Fact]
#pragma warning disable SYSLIB0050
    public void MGWindow_Chrome_Properties_Can_Be_Set_Before_Template_Parts_Attach()
#pragma warning restore SYSLIB0050
    {
        MGWindow window = (MGWindow)FormatterServices.GetUninitializedObject(typeof(MGWindow));

        window.TitleText = "Docking System Demo";
        window.IsTitleBarVisible = true;
        window.IsCloseButtonVisible = true;
        window.IsUserResizable = true;

        Assert.Equal("Docking System Demo", window.TitleText);
        Assert.True(window.IsTitleBarVisible);
        Assert.True(window.IsCloseButtonVisible);
        Assert.True(window.IsUserResizable);
    }

    [Fact]
    public void Window_Template_Adds_Title_Bar_Children_Before_Locking_Content()
    {
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));

        int addCloseButtonIndex = catalogSource.IndexOf("titleBar.TryAddChild(closeButton, Dock.Right);", StringComparison.Ordinal);
        int addTitleTextIndex = catalogSource.IndexOf("titleBar.TryAddChild(titleText, Dock.Left);", StringComparison.Ordinal);
        int lockContentIndex = catalogSource.IndexOf("titleBar.CanChangeContent = false;", StringComparison.Ordinal);

        Assert.True(addCloseButtonIndex >= 0, "Window template should add the close button to the title bar.");
        Assert.True(addTitleTextIndex >= 0, "Window template should add the title text to the title bar.");
        Assert.True(lockContentIndex >= 0, "Window template should lock title-bar content after wiring its children.");
        Assert.True(addCloseButtonIndex < lockContentIndex, "Window template must not lock title-bar content before adding the close button.");
        Assert.True(addTitleTextIndex < lockContentIndex, "Window template must not lock title-bar content before adding the title text.");
    }

    [Fact]
    public void MGContextMenu_Requirements_Handle_Base_Window_Template_During_Construction()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGContextMenu.cs"));

        Assert.Contains("MGControlTemplateCatalog.WindowTemplateName", source);
        Assert.Contains("base.GetRequiredControlTemplateParts()", source);
    }

    [Fact]
    public void ToolTip_Uses_Dedicated_Control_Template_Defaults()
    {
        string toolTipSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGToolTip.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));

        Assert.Contains("ControlTemplateName = MGControlTemplateCatalog.ToolTipTemplateName;", toolTipSource);
        Assert.Contains("ToolTipTemplateName = \"ToolTip.Default\"", catalogSource);
        Assert.Contains("ApplyToolTipTemplate", catalogSource);
    }

    [Fact]
#pragma warning disable SYSLIB0050
    public void MGOverlay_Close_Button_Can_Be_Configured_Before_Template_Parts_Attach()
#pragma warning restore SYSLIB0050
    {
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));

        MGOverlay overlay = (MGOverlay)FormatterServices.GetUninitializedObject(typeof(MGOverlay));

        overlay.ShowCloseButton = true;

        Assert.True(overlay.ShowCloseButton);
        Assert.Contains("public static MGElement CreateDefaultCloseButtonContent", catalogSource);
        Assert.Contains("CloseButton.SetContent(CreateDefaultCloseButtonContent(Window));", catalogSource);
        Assert.Contains("CloseButton.SetContent(CreateDefaultCloseButtonContent(Overlay.Host.ParentWindow));", catalogSource);
        Assert.Contains("MGCloseIcon closeIcon = new(Window)", catalogSource);
        Assert.Contains("PreferredWidth = 10,", catalogSource);
        Assert.Contains("PreferredHeight = 10,", catalogSource);
        Assert.Contains("HorizontalAlignment = HorizontalAlignment.Center,", catalogSource);
        Assert.Contains("VerticalAlignment = VerticalAlignment.Center,", catalogSource);
        Assert.DoesNotContain("CloseButton.SetContent(new MGTextBlock", catalogSource);
        Assert.DoesNotContain("[b][shadow=Black 1 1]x[/shadow][/b]", catalogSource);
    }

    [Fact]
    public void ComboBox_Template_Sets_Initial_Content_Before_Locking_Content_Hosts()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));

        int setContentIndex = source.IndexOf("dropdownScrollViewer.SetContent(dropdownStackPanel);", StringComparison.Ordinal);
        int lockIndex = source.IndexOf("dropdownScrollViewer.CanChangeContent = false;", StringComparison.Ordinal);

        Assert.True(setContentIndex >= 0);
        Assert.True(lockIndex > setContentIndex);
    }

    [Fact]
    public void ComboBox_Default_Dropdown_Item_Chrome_Uses_Control_Template_Resources()
    {
        string comboBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGComboBox.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));

        Assert.Contains("DropdownItemControlTemplateName", comboBoxSource);
        Assert.Contains("Target.ControlTemplateName = DropdownItemControlTemplateName;", comboBoxSource);
        Assert.Contains("ComboBoxDropdownItemTemplateName = \"ComboBox.DropdownItem.Default\"", catalogSource);
        Assert.Contains("ApplyComboBoxDropdownItemTemplate", catalogSource);
        Assert.Contains("public static readonly Thickness DefaultComboBoxDropdownItemPadding = new(8, 5, 8, 5);", catalogSource);
        Assert.Contains("public static MGButton CreateDefaultComboBoxDropdownItem", catalogSource);
        Assert.Contains("public static MGElement CreateDefaultComboBoxSelectedItemContent", catalogSource);
        Assert.Contains("DropdownItemTemplate = item => MGControlTemplateCatalog.CreateDefaultComboBoxDropdownItem(this, item);", comboBoxSource);
        Assert.Contains("SelectedItemTemplate = item => MGControlTemplateCatalog.CreateDefaultComboBoxSelectedItemContent(Window, item);", comboBoxSource);
        Assert.DoesNotContain("public static Thickness DefaultDropdownItemPadding", comboBoxSource);
        Assert.DoesNotContain("Button.SetContent(item.ToString());", comboBoxSource);
        Assert.DoesNotContain("SelectedItemTemplate = item => new MGTextBlock(Window, item.ToString()) { WrapText = false, VerticalAlignment = VerticalAlignment.Center };", comboBoxSource);
    }

    [Fact]
    public void Built_In_Control_Template_Xaml_Defines_ListBox_And_ListView_Structures()
    {
        const string resourceName = "MGUI.Core.UI.Templates.BuiltInControlTemplates.xaml";
        string markup = GeneralUtils.ReadEmbeddedResourceAsString(typeof(MGControlTemplateCatalog).Assembly, resourceName);

        IReadOnlyList<ControlTemplateDefinition> definitions = ControlTemplateLoader.ParseDefinitions(XamlDocumentSource.FromString(markup, resourceName));
        ControlTemplateDefinition listBoxDefinition = definitions.Single(x => x.Name == MGControlTemplateCatalog.ListBoxTemplateName);
        ControlTemplateDefinition listViewDefinition = definitions.Single(x => x.Name == MGControlTemplateCatalog.ListViewTemplateName);

        Assert.Null(listBoxDefinition.Root);
        Assert.Equal(3, listBoxDefinition.DetachedRoots.Count);
        Assert.Contains(listBoxDefinition.Parts, x => x.Name == MGListBox<object>.ItemsPanelPartName);
        Assert.Contains(listViewDefinition.Parts, x => x.Name == MGListView<object>.DataGridPartName);
    }

    [Fact]
    public void TabControl_And_ComboBox_Theme_Dependent_Chrome_Is_Applied_From_Template_Catalog()
    {
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));
        string comboBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGComboBox.cs"));

        Assert.Contains("TabControl.Background", catalogSource);
        Assert.Contains("Theme.GetBackgroundBrush(MGElementType.TabControl)", catalogSource);
        Assert.Contains("ComboBox.DropdownArrowColor", catalogSource);
        Assert.Contains("Theme.DropdownArrowColor", catalogSource);
        Assert.Contains("ComboBox.DropdownArrowMargin", catalogSource);
        Assert.Contains("ComboBox.Padding", catalogSource);
        Assert.Contains("ComboBox.MinHeight", catalogSource);
        Assert.DoesNotContain("Padding = new(4, 2, 4, 2);", comboBoxSource);
        Assert.DoesNotContain("MinHeight = 26;", comboBoxSource);
    }

    [Fact]
    public void ComboBox_Default_Template_Structure_Does_Not_Hardcode_Dropdown_Arrow_Margins()
    {
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));

        Assert.DoesNotContain("dropdownArrow.Margin = new(MGComboBox<object>.DefaultDropdownArrowLeftMargin, 0, MGComboBox<object>.DefaultDropdownArrowRightMargin, 0);", catalogSource);
        Assert.Contains("Context.ApplyThemeDefault(\"ComboBox.DropdownArrowMargin\"", catalogSource);
    }

    [Fact]
    public void TabControl_ComboBox_And_TreeView_No_Longer_Project_Theme_Values_In_OnThemeChanged()
    {
        string tabControlSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTabControl.cs"));
        string comboBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGComboBox.cs"));
        string treeViewSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTreeView.cs"));

        Assert.DoesNotContain("protected internal override void OnThemeChanged", tabControlSource);
        Assert.DoesNotContain("protected internal override void OnThemeChanged", comboBoxSource);
        Assert.DoesNotContain("protected internal override void OnThemeChanged", treeViewSource);
        Assert.DoesNotContain("CurrentTheme.GetBackgroundBrush(MGElementType.TabControl)", tabControlSource);
        Assert.DoesNotContain("CurrentTheme.DropdownArrowColor", comboBoxSource);
    }

    [Fact]
    public void TreeView_Selection_Visuals_Refresh_From_Selection_Property_Setters()
    {
        string treeViewSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTreeView.cs"));
        string treeViewItemSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTreeViewItem.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));

        Assert.Contains("_SelectionBackgroundBrush = value;", treeViewSource);
        Assert.Contains("SelectedItem?.RefreshSelectionVisual();", treeViewSource);
        Assert.Contains("_SelectionForeground = value;", treeViewSource);
        Assert.Contains("public const int DefaultTreeViewIndentSize = 20;", catalogSource);
        Assert.Contains("public static MGElement CreateDefaultTreeViewItemHeaderContent", catalogSource);
        Assert.Contains("private int _IndentSize = MGControlTemplateCatalog.DefaultTreeViewIndentSize;", treeViewSource);
        Assert.Contains("Theme?.TreeViewIndentSize ?? DefaultTreeViewIndentSize", catalogSource);
        Assert.Contains("HeaderContent = MGControlTemplateCatalog.CreateDefaultTreeViewItemHeaderContent(SelfOrParentWindow, text);", treeViewItemSource);
        Assert.Contains("HeaderContent = MGControlTemplateCatalog.CreateDefaultTreeViewItemHeaderContent(SelfOrParentWindow, _Header);", treeViewItemSource);
        Assert.Contains("HeaderContent = MGControlTemplateCatalog.CreateDefaultTreeViewItemHeaderContent(SelfOrParentWindow, null);", treeViewItemSource);
        Assert.Contains("OwnerTreeView?.IndentSize ?? MGControlTemplateCatalog.DefaultTreeViewIndentSize", treeViewItemSource);
        Assert.DoesNotContain("private int _IndentSize = 20;", treeViewSource);
        Assert.DoesNotContain("new MGTextBlock(SelfOrParentWindow, text);", treeViewItemSource);
        Assert.DoesNotContain("new MGTextBlock(SelfOrParentWindow, _Header.ToString());", treeViewItemSource);
        Assert.DoesNotContain("new MGTextBlock(SelfOrParentWindow, string.Empty);", treeViewItemSource);
    }

    [Fact]
    public void TreeViewItem_Selection_Uses_Flat_Background_For_Expander_Button()
    {
        string treeViewItemSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTreeViewItem.cs"));

        Assert.Contains("OwnerTreeView.SelectionBackgroundBrush?.Copy()", treeViewItemSource);
        Assert.Contains("expanderSelectionBackground?.SetAll(expanderSelectionBackground.NormalValue);", treeViewItemSource);
    }

    [Fact]
    public void TreeViewItem_Uses_Dedicated_Expander_Button_To_Reapply_Neutral_Chrome_After_Theme_Refresh()
    {
        string treeViewItemSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTreeViewItem.cs"));

        Assert.Contains("private sealed class TreeViewExpanderToggleButton : MGToggleButton", treeViewItemSource);
        Assert.Contains("ApplyNeutralChrome();", treeViewItemSource);
        Assert.Contains("ExpanderButton = new TreeViewExpanderToggleButton(Window, false);", treeViewItemSource);
    }

    [Fact]
    public void ListBox_Rehydrates_Theme_Dependent_Row_Chrome_On_Theme_Refresh()
    {
        string listBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGListBox.cs"));

        Assert.Contains("protected internal override void OnThemeChanged(MGTheme PreviousTheme, MGTheme CurrentTheme)", listBoxSource);
        Assert.Contains("AlternatingRowBackgrounds = CreateThemeAlternatingRowBackgrounds(CurrentTheme);", listBoxSource);
        Assert.Contains("ItemContainerStyle == ApplyDefaultItemContainerStyle", listBoxSource);
        Assert.Contains("ApplyDefaultItemContainerStyle(item.ContentPresenter);", listBoxSource);

        //  The rehydration walks EnumerateItemWrappers rather than InternalItems, so it also reaches the wrappers of a
        //  virtualized list box, where InternalItems is null and the wrappers live in the recycle pool.
        Assert.Contains("foreach (var item in EnumerateItemWrappers())", listBoxSource);
        Assert.Contains("private IEnumerable<MGListBoxItem<TItemType>> EnumerateItemWrappers()", listBoxSource);

        //  The measured item height depends on the theme, so it must be dropped when the theme changes.
        Assert.Contains("InvalidateItemHeightCache();", listBoxSource);
    }

    [Fact]
    public void ContextMenu_Default_Wrapper_Template_Rebuilds_On_Theme_Refresh()
    {
        string contextMenuSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGContextMenu.cs"));

        Assert.Contains("protected internal override void OnThemeChanged(MGTheme PreviousTheme, MGTheme CurrentTheme)", contextMenuSource);
        Assert.Contains("ButtonWrapperTemplate == CreateDefaultDropdownButton", contextMenuSource);
        Assert.Contains("ButtonWrapperTemplateChanged?.Invoke(this, EventArgs.Empty);", contextMenuSource);
    }

    [Fact]
    public void ListBox_Does_Not_Overwrite_Template_Owned_ItemsPanel_Chrome()
    {
        string listBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGListBox.cs"));
        string themeSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTheme.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));

        Assert.Contains("private void SyncVirtualizedItemsPanelChrome()", listBoxSource);
        Assert.Contains("VirtualizingPanel.SetBorderThicknessTagged(ItemsPanel?.BorderThickness ?? MGControlTemplateCatalog.DefaultListBoxItemBorderThickness, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));", listBoxSource);
        Assert.Contains("VirtualizingPanel.SetBorderBrushTagged(ItemsPanel?.BorderBrush ?? MGControlTemplateCatalog.CreateDefaultListBoxItemBorderBrush(), UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw));", listBoxSource);
        Assert.Contains("public int MinHeight { get; set; } = 30;", themeSource);
        Assert.Contains("public static void ApplyListBoxItemContainerDefaults", catalogSource);
        Assert.Contains("public static MGElement CreateDefaultListBoxItemContent", catalogSource);
        // ADR-0005/S7a: ListBox.MinHeight targets the control itself (Context.Owner.SetMinHeight), so the catalogue
        // now uses the owner-targeting overload (tagged Theme) instead of ApplyThemeDefault (Template).
        Assert.Contains("Context.ApplyOwnerThemeDefault(\"ListBox.MinHeight\"", catalogSource);
        // ADR-0005/S3: ApplyListBoxItemContainerDefaults now tags its BorderBrush/BorderThickness/Padding writes as
        // Template (the per-item container's own template default) instead of assigning the untagged public
        // setters, so the pinned literal changed from a plain assignment to the tagged setter call it was migrated to.
        // Backlog task 14: the item padding comes from the theme (ListBox.ItemPadding, default DefaultListBoxItemPadding), and the default item
        // content resolves the list box's own theme.
        Assert.Contains("Item.SetPadding(theme.ListBox.ItemPadding, UIValueResolutionSource.Template(UIInvalidationKind.Measure | UIInvalidationKind.Arrange, \"ListBox.Item.Padding\"));", catalogSource);
        Assert.Contains("ItemTemplate = item => MGControlTemplateCatalog.CreateDefaultListBoxItemContent(this, item);", listBoxSource);
        Assert.Contains("Context.ApplyTemplateValue(\"ListBox.ItemsPanelVerticalAlignment\"", catalogSource);
        Assert.Contains("Context.ApplyTemplateValue(\"ListBox.TitlePresenterVerticalAlignment\"", catalogSource);
        Assert.Contains("=> MGControlTemplateCatalog.ApplyListBoxItemContainerDefaults(this, Item);", listBoxSource);
        Assert.DoesNotContain("MinHeight = 30;", listBoxSource);
        Assert.DoesNotContain("ItemTemplate = (item) => new MGTextBlock(ParentWindow, item.ToString()) { Padding = new(1,0) };", listBoxSource);
        Assert.DoesNotContain("ItemsPanel.BorderThickness = DefaultItemBorderThickness;", listBoxSource);
        Assert.DoesNotContain("ItemsPanel.BorderBrush = DefaultItemBorderBrush;", listBoxSource);
        Assert.DoesNotContain("TitlePresenter.VerticalAlignment = VerticalAlignment.Center;", listBoxSource);
        Assert.DoesNotContain("ItemsPanel.VerticalAlignment = VerticalAlignment.Top;", listBoxSource);
        Assert.DoesNotContain("public readonly MGUniformBorderBrush DefaultItemBorderBrush", listBoxSource);
        Assert.DoesNotContain("public readonly Thickness DefaultItemBorderThickness", listBoxSource);
        Assert.DoesNotContain("SetTitleAndContentBorder(SolidFillBrushes.Black, 1);", listBoxSource);
    }

    [Fact]
    public void ListView_Grid_Chrome_And_Header_Spacer_Use_Template_Defaults()
    {
        string listViewSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGListView.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));

        Assert.Contains("internal interface IMGListViewTemplateDefaults", listViewSource);
        Assert.Contains("IMGListViewTemplateDefaults", catalogSource);
        Assert.DoesNotContain("DefaultGridLineBrush = SolidFillBrushes.Black", listViewSource);
        Assert.DoesNotContain("HeaderGrid.HorizontalGridLineBrush = DefaultGridLineBrush;", listViewSource);
        Assert.DoesNotContain("DataGrid.HorizontalGridLineBrush = DefaultGridLineBrush;", listViewSource);
        Assert.DoesNotContain("HeaderSpacer.BorderBrush = MGUniformBorderBrush.Black;", listViewSource);
        Assert.DoesNotContain("HeaderGrid.RowSpacing = InitialSpacing;", listViewSource);
        Assert.DoesNotContain("DataGrid.Padding = new(0, InitialGridLineMargin, 0, 0);", listViewSource);
        Assert.DoesNotContain("GetType().GetProperty(nameof(MGListView<object>.TemplateDefaultSpacing))", catalogSource);
        Assert.Contains("TemplateDefaultSpacing", listViewSource);
        Assert.Contains("TemplateDefaultGridLineMargin", listViewSource);
        Assert.Contains("ListView.HeaderGridSpacing", catalogSource);
        Assert.Contains("ListView.DataGridPadding", catalogSource);
        Assert.Contains("ListView.HeaderSpacerBorderThickness", catalogSource);
        Assert.Contains("ListView.HeaderSpacerBorderBrush", catalogSource);
        Assert.Contains("ListView.HeaderSpacerBackground", catalogSource);
        Assert.Contains("public static MGElement CreateDefaultListViewCellContent", catalogSource);
        Assert.Contains("CellTemplate = (Item) => MGControlTemplateCatalog.CreateDefaultListViewCellContent(SelfOrParentWindow, Item);", listViewSource);
        Assert.DoesNotContain("CellTemplate = (Item) => new MGTextBlock(SelfOrParentWindow, Item.ToString());", listViewSource);
    }

    [Fact]
    public void Window_And_Overlay_Do_Not_Hardcode_Template_Owned_Padding_In_Constructors()
    {
        string windowSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGWindow.cs"));
        string overlaySource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGOverlay.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));
        string themeSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTheme.cs"));
        string themeBuilderSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "XAML", "ThemeDefinitionBuilder.cs"));
        string xamlThemeSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "XAML", "Themes.cs"));

        // ADR-0005/S7a: Window.Padding/Overlay.Padding target the control itself, so the catalogue now uses the
        // owner-targeting overload (tagged Theme) instead of ApplyThemeDefault (Template).
        Assert.Contains("Context.ApplyOwnerThemeDefault(\"Window.Padding\"", catalogSource);
        Assert.Contains("Context.ApplyOwnerThemeDefault(\"Overlay.Padding\"", catalogSource);
        Assert.DoesNotContain("Padding = new(5);", overlaySource);
        Assert.DoesNotContain("Padding = new(4);", overlaySource);
        Assert.DoesNotContain("Padding = DefaultWindowPadding;", windowSource);
        Assert.Contains("public Thickness HostPadding { get; set; } = new(4);", themeSource);
        Assert.Contains("public Thickness ChromelessPadding { get; set; } = new(0);", themeSource);
        Assert.Contains("public Thickness ChromelessBorderThickness { get; set; } = new(0);", themeSource);
        Assert.Contains("SetPadding(GetTheme().Overlay.HostPadding, UIValueResolutionSource.Default(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));", overlaySource);
        Assert.Contains("Definition.HostPadding", themeBuilderSource);
        Assert.Contains("SetPadding(GetTheme().Window.Padding, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));", windowSource);
        Assert.Contains("SetBorderThicknessTagged(GetTheme().Window.BorderThickness, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));", windowSource);
        Assert.Contains("SetPadding(GetTheme().Window.ChromelessPadding, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));", windowSource);
        Assert.Contains("SetBorderThicknessTagged(GetTheme().Window.ChromelessBorderThickness, UIValueResolutionSource.LocalValue(UIInvalidationKind.Measure | UIInvalidationKind.Arrange));", windowSource);
        Assert.Contains("Definition.ChromelessPadding", themeBuilderSource);
        Assert.Contains("Definition.ChromelessBorderThickness", themeBuilderSource);
        Assert.Contains("public Thickness? ChromelessPadding { get; set; }", xamlThemeSource);
        Assert.Contains("public Thickness? ChromelessBorderThickness { get; set; }", xamlThemeSource);
        Assert.DoesNotContain("Padding = new(0);", windowSource);
        Assert.DoesNotContain("BorderThickness = new(0);", windowSource);
    }

    [Fact]
    public void TextBox_Default_Layout_Chrome_Comes_From_Template_Defaults()
    {
        string textBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTextBox.cs"));
        string catalogSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Styling", "MGControlTemplateCatalog.cs"));
        int attachIndex = textBoxSource.IndexOf("protected internal override void AttachControlTemplateStructure", StringComparison.Ordinal);
        string attachSlice = attachIndex >= 0 ? textBoxSource.Substring(attachIndex, Math.Min(2500, textBoxSource.Length - attachIndex)) : textBoxSource;

        // ADR-0005/S7a: TextBox.Padding/TextBox.MinHeight target the control itself (textBox.SetPadding/SetMinHeight),
        // so the catalogue now uses the owner-targeting overload (tagged Theme) instead of ApplyTemplateValue (Template).
        Assert.Contains("Context.ApplyOwnerThemeDefault(\"TextBox.Padding\"", catalogSource);
        Assert.Contains("Context.ApplyOwnerThemeDefault(\"TextBox.MinHeight\"", catalogSource);
        Assert.Contains("SyncPlaceholderTextPart();", textBoxSource);
        Assert.Contains("SyncCharacterCountVisibility();", textBoxSource);
        Assert.Contains("SyncResizeGripVisibility();", textBoxSource);
        Assert.DoesNotContain("Padding = new(6, 2, 6, 2);", textBoxSource);
        Assert.DoesNotContain("MinHeight = 26;", textBoxSource);

        // Backlog task 11: the remaining visual values are template values, and the control documents its chrome/behaviour boundary.
        Assert.Contains("Context.ApplyTemplateValue(\"TextBox.CharacterCount.Margin\"", catalogSource);
        Assert.Contains("Context.ApplyTemplateValue(\"TextBox.CharacterCount.FontSize\"", catalogSource);
        Assert.Contains("Context.ApplyTemplateValue(\"TextBox.CharacterCount.HorizontalAlignment\"", catalogSource);
        Assert.Contains("Context.ApplyTemplateValue(\"TextBox.CharacterCount.VerticalAlignment\"", catalogSource);
        // Defaults of the text box itself, so a template structure rebuilt by a theme change does not re-apply them over an application value.
        Assert.Contains("Context.ApplyOwnerThemeDefault(\"TextBox.HorizontalContentAlignment\"", catalogSource);
        Assert.Contains("Context.ApplyOwnerThemeDefault(\"TextBox.VerticalContentAlignment\"", catalogSource);
        Assert.Contains("Context.ApplyOwnerThemeDefault(\"TextBox.LimitedCharacterCountFormatString\"", catalogSource);
        Assert.Contains("Context.ApplyOwnerThemeDefault(\"TextBox.LimitlessCharacterCountFormatString\"", catalogSource);
        Assert.DoesNotContain("TrySetFont(window.Desktop.DefaultFontFamily, 9)", catalogSource);
        Assert.DoesNotContain("HorizontalContentAlignment = HorizontalAlignment.Left;", textBoxSource);
        Assert.DoesNotContain("VerticalContentAlignment = VerticalAlignment.Center;", textBoxSource);
        Assert.DoesNotContain("CharacterCountFormatString = \"[b]", textBoxSource);
        Assert.DoesNotContain("HorizontalAlignment.Right, VerticalAlignment.Bottom", attachSlice);
        Assert.Contains("ApplyAlignment(AvailableBounds, element.HorizontalAlignment, element.VerticalAlignment, ComponentSize.Size)", attachSlice);
        Assert.Contains("Chrome/behaviour boundary", textBoxSource);
        Assert.DoesNotContain("PlaceholderTextBlockElement.Visibility = Visibility.Collapsed;", attachSlice);
        Assert.DoesNotContain("CharacterCountElement.Visibility = _ShowCharacterCount ? Visibility.Visible : Visibility.Collapsed;", attachSlice);
        Assert.DoesNotContain("ResizeGripElement.Visibility = IsUserResizable ? Visibility.Visible : Visibility.Collapsed;", attachSlice);
    }

    [Fact]
    public void Shared_Triangle_Arrow_Helper_Is_Used_By_Composite_And_Manual_Controls()
    {
        string helperSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "UISymbolDrawing.cs"));
        string symbolElementsSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "UISymbolElements.cs"));
        string checkBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGCheckBox.cs"));
        string comboBoxSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGComboBox.cs"));
        string contextMenuItemSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGContextMenuItem.cs"));
        string expanderSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGExpander.cs"));
        string radioButtonSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGRadioButton.cs"));
        string treeViewItemSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGTreeViewItem.cs"));

        Assert.Contains("public static class UISymbolDrawing", helperSource);
        Assert.Contains("DrawCheckMark", helperSource);
        Assert.Contains("DrawRadioIndicator", helperSource);
        Assert.Contains("UISymbolDrawing.DrawCheckMark", symbolElementsSource);
        Assert.Contains("UISymbolDrawing.DrawRadioIndicator", symbolElementsSource);
        Assert.Contains("ToggleIconElement = new(Menu) { ManagedParent = this }", contextMenuItemSource);
        Assert.Contains("RadioIconElement = new(Menu) { ManagedParent = this }", contextMenuItemSource);
        Assert.Contains("ExpanderArrowElement = new(Window) { ManagedParent = this }", expanderSource);
        Assert.Contains("CheckStateIcon = new(Window) { ManagedParent = this }", checkBoxSource);
        Assert.Contains("CheckStateIconComponent = new(CheckStateIcon", checkBoxSource);
        Assert.Contains("new(Window) { ManagedParent = this }", radioButtonSource);
        Assert.Contains("ButtonElement.Opacity = 0.0f;", radioButtonSource);
        Assert.Contains("IndicatorComponent = new(IndicatorElement", radioButtonSource);
        Assert.Contains("HandleCheckStateChanged();", radioButtonSource);
        Assert.DoesNotContain("ButtonElement.Visibility = Visibility.Hidden;", radioButtonSource);
        Assert.DoesNotContain("ButtonElement.OnEndingDraw +=", checkBoxSource);
        Assert.DoesNotContain("HeaderPresenter.OnEndingDraw +=", contextMenuItemSource);
        Assert.DoesNotContain("ExpanderToggleButton.OnEndingDraw +=", expanderSource);
        Assert.DoesNotContain("public override void DrawSelf(ElementDrawArgs DA, Rectangle LayoutBounds)", radioButtonSource);
        Assert.Contains("UITriangleArrowDirection", helperSource);
        Assert.Contains("UISymbolDrawing.DrawFilledTriangleArrow", symbolElementsSource);
        Assert.Contains("UISymbolDrawing.DrawFilledTriangleArrow", comboBoxSource);
        Assert.Contains("UISymbolDrawing.DrawFilledTriangleArrow", contextMenuItemSource);
        Assert.Contains("UISymbolDrawing.DrawFilledTriangleArrow", treeViewItemSource);
        Assert.DoesNotContain("List<Vector2> ArrowVertices", comboBoxSource);
        Assert.DoesNotContain("List<Vector2> ArrowVertices", contextMenuItemSource);
        Assert.DoesNotContain("List<Point> arrowVertices", treeViewItemSource);
    }

    [Fact]
    public void MenuBarItem_Reapplies_MenuBarItem_Background_On_Theme_Change()
    {
        string menuBarSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGMenuBar.cs"));

        Assert.Contains("protected internal override void OnThemeChanged", menuBarSource);
        Assert.Contains("var background = GetTheme().GetBackgroundBrush(MGElementType.MenuBarItem);", menuBarSource);
        Assert.Contains("Color? textForeground = GetTheme().TextBlockFallbackForeground.GetValue(true).NormalValue;", menuBarSource);
        // ADR-0005/S5: CreateDefaultBarButton's factory write is now tagged Default (see the comment in
        // MGMenuBar.cs explaining why -- OnThemeChanged below re-writes the same elements at Theme precedence).
        Assert.Contains("Button.SetBackground(background, UIValueResolutionSource.Default(UIInvalidationKind.Draw));", menuBarSource);
        // ADR-0005/S6: CreateDefaultBarButton's DefaultTextForeground write is now tagged Default the same way.
        Assert.Contains("Button.SetDefaultTextForegroundAll(textForeground, UIValueResolutionSource.Default(UIInvalidationKind.Draw));", menuBarSource);
        Assert.Contains("var background = CurrentTheme.GetBackgroundBrush(MGElementType.MenuBarItem);", menuBarSource);
        Assert.Contains("Color? textForeground = CurrentTheme.TextBlockFallbackForeground.GetValue(true).NormalValue;", menuBarSource);
        // ADR-0005/S5: OnThemeChanged now writes ContentWrapper's Background through the tagged Theme pilot setter.
        Assert.Contains("ContentWrapper.SetBackground(background, UIValueResolutionSource.Theme(UIInvalidationKind.Draw));", menuBarSource);
        // ADR-0005/S6: OnThemeChanged now writes ContentWrapper's DefaultTextForeground through the tagged Theme pilot setter.
        Assert.Contains("ContentWrapper.SetDefaultTextForegroundAll(textForeground, UIValueResolutionSource.Theme(UIInvalidationKind.Draw));", menuBarSource);
    }

    [Fact]
    public void MenuBarItem_Projects_Owner_Visual_State_To_Internal_Button_Wrapper()
    {
        string menuBarSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGMenuBar.cs"));
        string builtInThemesSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Themes", "BuiltInThemes.xaml"));

        Assert.Contains("private MGVisualStateProjection OwnerVisualStateProjection", menuBarSource);
        Assert.Contains("private MGVisualStateProjection ContentWrapperVisualStateProjection", menuBarSource);
        Assert.Contains("OwnerVisualStateProjection = new(this, (_, __) => ApplyContentWrapperVisualState());", menuBarSource);
        Assert.Contains("ContentWrapperVisualStateProjection = new(ContentWrapper, (_, __) => ApplyContentWrapperVisualState());", menuBarSource);
        Assert.Contains("var isPressed = ownerState.IsPressed || wrapperState.IsPressed;", menuBarSource);
        Assert.Contains("var isHighlighted = ownerState.IsPressedOrHovered || wrapperState.IsPressedOrHovered || Submenu?.IsContextMenuOpen == true;", menuBarSource);
        Assert.Contains("ContentWrapper.IsSelected = isHighlighted;", menuBarSource);
        Assert.Contains("ContentWrapper.SpoofIsHoveredWhileDrawingBackground = isHighlighted && !isPressed;", menuBarSource);
        Assert.Contains("ContentWrapper.SpoofIsPressedWhileDrawingBackground = isPressed;", menuBarSource);
        Assert.Contains("wrapperBorder.IsSelected = isHighlighted;", menuBarSource);
        Assert.Contains("wrapperBorder.SpoofIsHoveredWhileDrawingBackground = isHighlighted && !isPressed;", menuBarSource);
        Assert.Contains("wrapperBorder.SpoofIsPressedWhileDrawingBackground = isPressed;", menuBarSource);
        Assert.Contains("<ThemeDefinition Name=\"Dark_Blue\" IsBuiltIn=\"True\">", builtInThemesSource);
        Assert.Contains("<ThemeBackgroundDefinition ElementType=\"MenuBarItem\">", builtInThemesSource);
        Assert.Contains("SelectedValue=\"rgba(89,159,228,120)\"", builtInThemesSource);
    }

    [Fact]
    public void ContextMenuItem_Projects_Highlight_From_Owner_And_Wrapper_States()
    {
        string contextMenuItemSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGContextMenuItem.cs"));
        string contextMenuSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGContextMenu.cs"));
        string builtInThemesSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "Themes", "BuiltInThemes.xaml"));

        Assert.Contains("private MGVisualStateProjection OwnerVisualStateProjection", contextMenuItemSource);
        Assert.Contains("OwnerVisualStateProjection = new(this, (_, __) => ApplyProjectedHighlightState());", contextMenuItemSource);
        Assert.Contains("ContentWrapperVisualStateProjection = new(ContentWrapper, (_, __) => ApplyProjectedHighlightState());", contextMenuItemSource);
        Assert.Contains("var isHighlighted = ownerState.IsPressedOrHovered || wrapperState.IsPressedOrHovered", contextMenuItemSource);
        Assert.Contains("|| ownerState.IsSelected || Submenu?.IsContextMenuOpen == true;", contextMenuItemSource);
        // ADR-0005/S5: CreateDefaultDropdownButton now writes the wrapper border's Background through the
        // tagged LocalValue pilot setter.
        Assert.Contains("Button.GetBorder().SetBackground(background?.Copy(), UIValueResolutionSource.LocalValue(UIInvalidationKind.Draw));", contextMenuSource);
        Assert.Contains("ThemeContextMenuItemSettingsDefinition.HeaderBackground", builtInThemesSource);
        Assert.Contains("<ThemeDefinition Name=\"Dark_Blue\" IsBuiltIn=\"True\">", builtInThemesSource);
        Assert.Contains("SelectedValue=\"rgba(89,159,228,120)\"", builtInThemesSource);
        Assert.Contains("SelectedValue=\"rgba(188,202,218,190)\"", builtInThemesSource);
        Assert.Contains("FocusedColor=\"rgba(188,202,218,190)\"", builtInThemesSource);
        Assert.Contains("ContentWrapper.IsSelected = isHighlighted;", contextMenuItemSource);
        Assert.Contains("ContentWrapper.GetBorder().IsSelected = isHighlighted;", contextMenuItemSource);
        Assert.Contains("ContentWrapper.GetBorder().SpoofIsHoveredWhileDrawingBackground = isHighlighted && !isPressed;", contextMenuItemSource);
        Assert.Contains("ContentWrapper.GetBorder().SpoofIsPressedWhileDrawingBackground = isPressed;", contextMenuItemSource);
    }

    [Fact]
    public void Expander_Initializes_Arrow_Color_From_Current_Theme()
    {
        string expanderSource = File.ReadAllText(Path.Combine(RepoRoot, "MGUI.Core", "UI", "MGExpander.cs"));

        Assert.Contains("ExpanderDropdownArrowColor = GetTheme().DropdownArrowColor;", expanderSource);
        Assert.Contains("ExpanderDropdownArrowColor = CurrentTheme.DropdownArrowColor;", expanderSource);
        Assert.Contains("ComponentDrawPriority.AfterContents", expanderSource);
    }

    [Fact]
    public void Control_Template_Xaml_Can_Declare_Detached_Roots()
    {
        const string markup = @"
<ControlTemplate xmlns=""clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"" Name=""Detached.Chrome"">
    <ControlTemplate.Root>
        <Border Name=""PART_Root"" />
    </ControlTemplate.Root>
    <ControlTemplate.DetachedRoots>
        <ContentPresenter Name=""PART_FloatingHeader"" />
        <ScrollViewer Name=""PART_FloatingScroller"" />
    </ControlTemplate.DetachedRoots>
    <ControlTemplate.Parts>
        <TemplatePart Name=""PART_Root"" />
        <TemplatePart Name=""PART_FloatingHeader"" />
        <TemplatePart Name=""PART_FloatingScroller"" />
    </ControlTemplate.Parts>
</ControlTemplate>";

        ControlTemplateDefinition definition = ControlTemplateLoader
            .ParseDefinitions(XamlDocumentSource.FromString(markup, "DetachedTemplate.xaml"))
            .Single();

        Assert.NotNull(definition.Root);
        Assert.Equal(2, definition.DetachedRoots.Count);
        Assert.Contains(definition.Parts, x => x.Name == "PART_FloatingHeader");
        Assert.Contains(definition.Parts, x => x.Name == "PART_FloatingScroller");
        }
}