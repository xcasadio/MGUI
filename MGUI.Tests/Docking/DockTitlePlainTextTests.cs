using System;
using System.Linq;
using MGUI.Core.UI;
using MGUI.Core.UI.Docking;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using MGUI.Core.UI.Shapes;
using MGUI.Core.UI.Styling;
using MGUI.Core.UI.Text;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace MGUI.Tests.Docking;

/// <summary>A <see cref="DockPanelNode.Title"/> is data, often a user-chosen file or asset name: every place MGUI shows it draws
/// it as written, so "wall [b]x" does not turn into a bold "wall x" (ADR-0057). Each test reads the text the block draws
/// (its runs), not its <see cref="MGTextBlock.Text"/>, which holds the raw string either way.</summary>
public class DockTitlePlainTextTests
{
    private const string Title = "wall [b]x";

    private sealed class Harness
    {
        public GraphTestRuntime Runtime;
        public MGDesktop Desktop;
        public MGWindow MainWindow;
        public MGDockHost Host;

        private int _elapsedMs;

        public void Frame()
        {
            Point farAway = new(1400, 1000);
            Runtime.ApplyFrame(new UpdateBaseArgs(
                TimeSpan.FromMilliseconds(_elapsedMs),
                TimeSpan.FromMilliseconds(16),
                new MouseState(farAway.X, farAway.Y, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState()));
            Desktop.Update();
            _elapsedMs += 16;
        }
    }

    private static DockPanelNode Panel(MGWindow window, string title)
        => new() { Title = title, CanClose = true, CanAutoHide = true, ContentFactory = () => new MGBorder(window) };

    /// <summary>A host with two tab groups: the first holds the panel under test.</summary>
    private static Harness CreateHarness(out DockPanelNode panel, bool withContent = true)
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 800, 600));
        MGDesktop desktop = new(runtime);
        MGWindow mainWindow = new(desktop, 0, 0, 800, 600) { WindowStyle = WindowStyle.None };

        panel = withContent ? Panel(mainWindow, Title) : new DockPanelNode { Title = Title, CanClose = true, CanAutoHide = true };
        DockTabGroupNode group = new();
        group.AddPanel(panel, -1);
        DockTabGroupNode other = new();
        other.AddPanel(Panel(mainWindow, "Other"), -1);

        MGDockHost host = new(mainWindow)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            LayoutModel = new DockLayoutModel(new DockSplitNode
            {
                Orientation = Orientation.Horizontal,
                SplitRatio = 0.5f,
                FirstChild = group,
                SecondChild = other,
            }),
        };
        mainWindow.SetContent(host);
        desktop.Windows.Add(mainWindow);
        foreach (var each in host.LayoutModel.GetAllPanels())
        {
            host.RegisterPanel(each);
        }

        Harness harness = new() { Runtime = runtime, Desktop = desktop, MainWindow = mainWindow, Host = host };
        harness.Frame();
        harness.Frame();
        return harness;
    }

    private static string Drawn(MGTextBlock textBlock)
        => string.Concat(textBlock.Runs.OfType<MGTextRunText>().Select(x => x.Text));

    private static MGDockTabItem GetTabItem(MGElement root, DockPanelNode panel)
        => root.TraverseVisualTree<MGDockTabItem>(IncludeSelf: false).Single(t => t.Panel == panel);

    private static MGTextBlock TabTitle(MGDockTabItem tab)
        => (MGTextBlock)tab.TemplateParts[MGDockTabItem.TitleTextPartName];

    [Fact]
    public void Tab_DrawsTheTitleAsWritten_AlsoAfterATitleChange()
    {
        Harness h = CreateHarness(out DockPanelNode panel);
        MGTextBlock title = TabTitle(GetTabItem(h.Host, panel));

        Assert.Equal(Title, Drawn(title));

        panel.Title = "a [b] *";
        h.Frame();
        // The layout model rebuilds the tabs when a node changes: the tab shown now is read again.
        Assert.Equal("a [b] *", Drawn(TabTitle(GetTabItem(h.Host, panel))));
    }

    [Fact]
    public void TabWithAReplacedTemplate_DrawsTheTitleAsWritten()
    {
        Harness h = CreateHarness(out DockPanelNode panel);
        MGDockTabItem tab = GetTabItem(h.Host, panel);

        h.Desktop.Resources.AddControlTemplate(new MGControlTemplate("Test.DockTabItem", context =>
        {
            MGControlTemplateStructure structure = new(null);
            structure.AddPart(MGDockTabItem.SurfacePartName, new MGBorder(h.MainWindow));
            structure.AddPart(MGDockTabItem.AccentPartName, new MGRectangle(h.MainWindow, 0, 0, Color.Transparent, 0, Color.Transparent));
            structure.AddPart(MGDockTabItem.TitleTextPartName, new MGTextBlock(h.MainWindow, "Tab"));
            structure.AddPart(MGDockTabItem.CloseButtonPartName, new MGBorder(h.MainWindow));
            structure.AddPart(MGDockTabItem.CloseIconPartName, new MGCloseIcon(h.MainWindow));
            structure.AddPart(MGDockTabItem.PinButtonPartName, new MGBorder(h.MainWindow));
            structure.AddPart(MGDockTabItem.PinIconPartName, new MGDockPinIcon(h.MainWindow));
            return structure;
        }, null, _ => { }));
        MGTextBlock previous = TabTitle(tab);
        tab.ControlTemplateName = "Test.DockTabItem";

        Assert.Null(tab.LastControlTemplateError);
        Assert.NotSame(previous, TabTitle(tab));
        Assert.Equal(Title, Drawn(TabTitle(tab)));
    }

    [Fact]
    public void MissingContentPlaceholder_DrawsTheTitleAsWritten()
    {
        Harness h = CreateHarness(out _, withContent: false);

        Assert.Contains(h.Host.TraverseVisualTree<MGTextBlock>(IncludeSelf: false),
            x => Drawn(x).StartsWith($"Panel: {Title}", StringComparison.Ordinal));
    }

    [Fact]
    public void HiddenPanelStripAndDrawer_DrawTheTitleAsWritten()
    {
        Harness h = CreateHarness(out DockPanelNode panel, withContent: false);
        h.Host.UnpinPanel(panel);
        h.Frame();
        h.Host.ShowAutoHideDrawer(panel);
        h.Frame();

        // A side strip draws its label rotated, straight from the string; only a top or bottom strip uses a text block.
        MGDockAutoHideStrip top = (MGDockAutoHideStrip)h.Host.TemplateParts[MGDockHost.TopAutoHideStripPartName];
        top.Refresh(new[] { panel });
        MGBorder button = Assert.Single(top.GetChildren().OfType<MGBorder>());
        Assert.Equal(Title, Drawn((MGTextBlock)button.Content));

        MGDockAutoHideDrawer drawer = (MGDockAutoHideDrawer)h.Host.TemplateParts[MGDockHost.AutoHideDrawerPartName];
        Assert.Equal(Title, Drawn((MGTextBlock)drawer.TemplateParts[MGDockAutoHideDrawer.TitleBarTextPartName]));
        Assert.Contains(drawer.TraverseVisualTree<MGTextBlock>(IncludeSelf: false), x => Drawn(x) == $"[{Title}]");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PanelMenus_DrawTheTitleAsWritten(bool fromTabGroup)
    {
        Harness h = CreateHarness(out DockPanelNode panel);
        if (fromTabGroup)
        {
            h.Host.TraverseVisualTree<MGDockTabGroup>(IncludeSelf: false)
                .Single(g => g.GroupNode.Panels.Contains(panel))
                .ShowDropdown();
        }
        else
        {
            h.Host.ShowCtrlTabSwitcher();
        }
        h.Frame();

        MGContextMenu menu = h.Desktop.ActiveContextMenu;
        Assert.NotNull(menu);
        Assert.Contains(menu.Items.OfType<MGContextMenuButton>(),
            x => x.MenuItemContent is MGTextBlock text && Drawn(text) == Title);
    }

    [Fact]
    public void FloatingWindow_DrawsTheTitleAsWritten_AlsoAfterATitleChange()
    {
        Harness h = CreateHarness(out DockPanelNode panel);
        MGFloatingDockWindow floating = h.Host.DetachToFloating(panel, new Point(500, 400));
        h.Frame();

        Assert.Equal(Title, floating.TitleText);
        Assert.Equal(Title, Drawn(floating.TitleBarTextBlockElement));

        panel.Title = "a [b] *";
        Assert.Equal("a [b] *", Drawn(floating.TitleBarTextBlockElement));
    }
}
