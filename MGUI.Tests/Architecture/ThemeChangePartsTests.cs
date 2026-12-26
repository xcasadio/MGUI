using System;
using System.Collections.Generic;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Docking;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace MGUI.Tests.Architecture;

/// <summary>A theme change of the whole desktop, between any two built-in themes, leaves every control that requires template
/// parts complete (ADR-0060).</summary>
public class ThemeChangePartsTests
{
    public static IEnumerable<object[]> ThemePairs()
    {
        foreach (MGTheme.BuiltInTheme from in Enum.GetValues<MGTheme.BuiltInTheme>())
        {
            foreach (MGTheme.BuiltInTheme to in Enum.GetValues<MGTheme.BuiltInTheme>())
            {
                if (from != to)
                {
                    yield return new object[] { from, to };
                }
            }
        }
    }

    private sealed class Harness
    {
        public GraphTestRuntime Runtime;
        public MGDesktop Desktop;
        public MGWindow Window;

        private int _elapsedMs;

        public void Frame()
        {
            Point farAway = new(1590, 890);
            Runtime.ApplyFrame(new UpdateBaseArgs(
                TimeSpan.FromMilliseconds(_elapsedMs),
                TimeSpan.FromMilliseconds(16),
                new MouseState(farAway.X, farAway.Y, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState()));
            Desktop.Update();
            _elapsedMs += 16;
        }

        public void SwitchTheme(MGTheme.BuiltInTheme theme)
        {
            Desktop.Resources.DefaultTheme = new MGTheme(theme, Desktop.DefaultFontFamily);
            Frame();
            Frame();
        }
    }

    private static Harness CreateHarness(MGTheme.BuiltInTheme theme)
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 1600, 900));
        MGDesktop desktop = new(runtime);
        desktop.Resources.DefaultTheme = new MGTheme(theme, desktop.DefaultFontFamily);
        MGWindow window = new(desktop, 0, 0, 1500, 850) { TitleText = "Host" };
        desktop.Windows.Add(window);
        Harness harness = new() { Runtime = runtime, Desktop = desktop, Window = window };
        return harness;
    }

    private static MGContextMenu CreateMenu(MGWindow window)
    {
        MGContextMenu menu = new(window, "Menu") { CanContextMenuOpen = true };
        menu.AddButton("One", _ => { });
        menu.AddCheckBox("Two", true);
        MGContextMenuButton sub = menu.AddButton("Three", _ => { });
        sub.Submenu = new MGContextMenu(menu);
        sub.Submenu.AddButton("Nested", _ => { });
        return menu;
    }

    private static void AssertMenuShowsItsItems(Harness h, MGContextMenu menu)
    {
        Assert.True(h.Desktop.TryOpenContextMenu(menu, new Point(300, 300)));
        h.Frame();
        h.Frame();
        Assert.Same(menu.ScrollViewerElement, menu.Content);
        Assert.Same(menu.ScrollViewerElement, menu.TemplateParts[MGContextMenu.ScrollViewerPartName]);
        Assert.Same(menu.ScrollViewerElement.Content, menu.TemplateParts[MGContextMenu.ItemsPanelPartName]);
        foreach (MGContextMenuItem item in menu.Items)
        {
            Assert.True(item.LayoutBounds.Height > 0, "a menu entry is not laid out");
        }
        h.Desktop.TryCloseActiveContextMenu();
        h.Frame();
    }

    [Theory]
    [MemberData(nameof(ThemePairs))]
    public void ContextMenu_KeepsItsEntries(MGTheme.BuiltInTheme from, MGTheme.BuiltInTheme to)
    {
        Harness h = CreateHarness(from);
        MGContextMenu menu = CreateMenu(h.Window);
        MGBorder owner = new(h.Window) { ContextMenu = menu };
        h.Window.SetContent(owner);
        h.Frame();

        h.SwitchTheme(to);
        AssertMenuShowsItsItems(h, menu);
        h.SwitchTheme(from);
        AssertMenuShowsItsItems(h, menu);
    }

    [Theory]
    [MemberData(nameof(ThemePairs))]
    public void OpenContextMenu_SurvivesTheChange(MGTheme.BuiltInTheme from, MGTheme.BuiltInTheme to)
    {
        Harness h = CreateHarness(from);
        MGContextMenu menu = CreateMenu(h.Window);
        h.Frame();
        Assert.True(h.Desktop.TryOpenContextMenu(menu, new Point(300, 300)));
        h.Frame();

        h.SwitchTheme(to);

        h.Desktop.TryCloseActiveContextMenu();
        h.Frame();
        AssertMenuShowsItsItems(h, menu);
    }

    [Theory]
    [MemberData(nameof(ThemePairs))]
    public void EveryControlWithRequiredParts_SurvivesTheChange(MGTheme.BuiltInTheme from, MGTheme.BuiltInTheme to)
    {
        Harness h = CreateHarness(from);
        MGWindow window = h.Window;
        MGStackPanel stack = new(window, Orientation.Vertical);
        stack.TryAddChild(new MGComboBox<string>(window));
        stack.TryAddChild(new MGListBox<string>(window));
        stack.TryAddChild(new MGListView<string>(window));
        stack.TryAddChild(new MGTreeView(window));
        stack.TryAddChild(new MGTabControl(window));
        stack.TryAddChild(new MGTextBox(window));
        stack.TryAddChild(new MGNumericUpDown(window));
        stack.TryAddChild(new MGPropertyGrid(window));
        stack.TryAddChild(new MGGraphView(window));
        MGOverlayHost overlays = new(window);
        overlays.AddOverlay(new MGBorder(window), true).IsOpen = true;
        stack.TryAddChild(overlays);

        DockPanelNode floatingPanel = new() { Title = "Floating", CanClose = true, ContentFactory = () => new MGBorder(window) };
        DockPanelNode hiddenPanel = new() { Title = "Hidden", CanAutoHide = true, ContentFactory = () => new MGBorder(window) };
        DockTabGroupNode first = new();
        first.AddPanel(floatingPanel, -1);
        first.AddPanel(hiddenPanel, -1);
        DockTabGroupNode second = new();
        second.AddPanel(new DockPanelNode { Title = "Shown", ContentFactory = () => new MGBorder(window) }, -1);
        MGDockHost dock = new(window)
        {
            PreferredHeight = 200,
            LayoutModel = new DockLayoutModel(new DockSplitNode
            {
                Orientation = Orientation.Horizontal,
                SplitRatio = 0.5f,
                FirstChild = first,
                SecondChild = second,
            }),
        };
        stack.TryAddChild(dock);
        window.SetContent(stack);
        foreach (DockPanelNode panel in dock.LayoutModel.GetAllPanels())
        {
            dock.RegisterPanel(panel);
        }

        MGToolTip toolTip = new(window, stack, 100, 40);
        stack.ToolTip = toolTip;
        h.Frame();
        dock.DetachToFloating(floatingPanel, new Point(900, 500));
        dock.UnpinPanel(hiddenPanel);
        h.Frame();
        dock.ShowAutoHideDrawer(hiddenPanel);
        h.Frame();

        h.SwitchTheme(to);
        h.SwitchTheme(from);
    }
}
