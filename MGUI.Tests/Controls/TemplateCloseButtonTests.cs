using System;
using MGUI.Core.UI;
using MGUI.Core.UI.Docking;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace MGUI.Tests.Controls;

/// <summary>The close button of a window and of an overlay closes its owner whatever template provides it: the XAML templates of
/// the Dark theme declare <c>PART_CloseButton</c> without a command (ADR-0058). Every test clicks the button with the mouse.</summary>
public class TemplateCloseButtonTests
{
    private sealed class Harness
    {
        public GraphTestRuntime Runtime;
        public MGDesktop Desktop;
        public MGWindow Window;

        private int _elapsedMs;

        public void Frame(Point mouse, bool pressed = false)
        {
            Runtime.ApplyFrame(new UpdateBaseArgs(
                TimeSpan.FromMilliseconds(_elapsedMs),
                TimeSpan.FromMilliseconds(16),
                new MouseState(mouse.X, mouse.Y, 0, pressed ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState()));
            Desktop.Update();
            _elapsedMs += 16;
        }

        public void Frame() => Frame(new Point(790, 590));

        public void Click(MGElement element)
        {
            Frame();
            Point center = element.LayoutBounds.Center;
            Frame(center);
            Frame(center, true);
            Frame(center);
            Frame();
        }
    }

    private static Harness CreateHarness(MGTheme.BuiltInTheme theme)
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 800, 600));
        MGDesktop desktop = new(runtime);
        desktop.Resources.DefaultTheme = new MGTheme(theme, desktop.DefaultFontFamily);
        MGWindow window = new(desktop, 10, 10, 400, 300);
        desktop.Windows.Add(window);
        Harness harness = new() { Runtime = runtime, Desktop = desktop, Window = window };
        harness.Frame();
        harness.Frame();
        return harness;
    }

    [Theory]
    [InlineData(MGTheme.BuiltInTheme.Dark, "Dark.Window")]
    [InlineData(MGTheme.BuiltInTheme.Dark_Blue, "Window.Default")]
    public void CloseButton_ClosesTheWindow_AskingOnce(MGTheme.BuiltInTheme theme, string template)
    {
        Harness h = CreateHarness(theme);
        Assert.Equal(template, h.Window.AppliedControlTemplateName);
        int asked = 0, closed = 0;
        h.Window.WindowClosing += (_, _) => asked++;
        h.Window.WindowClosed += (_, _) => closed++;

        h.Click(h.Window.CloseButtonElement);

        Assert.DoesNotContain(h.Window, h.Desktop.Windows);
        Assert.Equal(1, asked);
        Assert.Equal(1, closed);
    }

    [Theory]
    [InlineData(MGTheme.BuiltInTheme.Dark)]
    [InlineData(MGTheme.BuiltInTheme.Dark_Blue)]
    public void CloseButton_LeavesAWindowThatRefuses_AskingOnce(MGTheme.BuiltInTheme theme)
    {
        Harness h = CreateHarness(theme);
        int asked = 0;
        h.Window.WindowClosing += (_, e) => { asked++; e.Cancel = true; };

        h.Click(h.Window.CloseButtonElement);

        Assert.Contains(h.Window, h.Desktop.Windows);
        Assert.Equal(1, asked);
    }

    [Fact]
    public void CloseButton_LeavesAWindowThatCannotBeClosed()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark);
        h.Window.CanCloseWindow = false;

        h.Click(h.Window.CloseButtonElement);

        Assert.Contains(h.Window, h.Desktop.Windows);
    }

    [Fact]
    public void CloseButton_WithACommandOfItsOwn_LeavesTheDecisionToIt()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark);
        int invoked = 0;
        h.Window.CloseButtonElement.Command = _ => { invoked++; return true; };

        h.Click(h.Window.CloseButtonElement);

        Assert.Equal(1, invoked);
        Assert.Contains(h.Window, h.Desktop.Windows);
    }

    [Fact]
    public void CloseButton_AfterAThemeChange_ClosesAndAsksOnce()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark_Blue);
        h.Desktop.Resources.DefaultTheme = new MGTheme(MGTheme.BuiltInTheme.Dark, h.Desktop.DefaultFontFamily);
        h.Frame();
        Assert.Equal("Dark.Window", h.Window.AppliedControlTemplateName);
        int asked = 0;
        h.Window.WindowClosing += (_, _) => asked++;

        h.Click(h.Window.CloseButtonElement);

        Assert.DoesNotContain(h.Window, h.Desktop.Windows);
        Assert.Equal(1, asked);
    }

    [Theory]
    [InlineData(MGTheme.BuiltInTheme.Dark)]
    [InlineData(MGTheme.BuiltInTheme.Dark_Blue)]
    public void CloseButton_ClosesTheOverlay(MGTheme.BuiltInTheme theme)
    {
        Harness h = CreateHarness(theme);
        MGOverlayHost host = new(h.Window);
        h.Window.SetContent(host);
        MGOverlay overlay = host.AddOverlay(new MGBorder(h.Window), true);
        overlay.IsOpen = true;
        h.Frame();
        h.Frame();

        h.Click(overlay.CloseButton);

        Assert.False(overlay.IsOpen);
    }

    [Fact]
    public void CloseButton_ClosesAFloatingDockWindow_UnderTheDarkTheme()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark);
        DockPanelNode panel = new() { Title = "A", CanClose = true, ContentFactory = () => new MGBorder(h.Window) };
        DockTabGroupNode group = new();
        group.AddPanel(panel, -1);
        DockTabGroupNode other = new();
        other.AddPanel(new DockPanelNode { Title = "B", ContentFactory = () => new MGBorder(h.Window) }, -1);
        MGDockHost dock = new(h.Window)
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
        h.Window.SetContent(dock);
        dock.RegisterPanel(panel);
        h.Frame();
        MGFloatingDockWindow floating = dock.DetachToFloating(panel, new Point(450, 350));
        h.Frame();
        h.Frame();
        bool closed = false;
        floating.WindowClosed += (_, _) => closed = true;

        h.Click(floating.CloseButtonElement);

        Assert.True(closed);
    }
}
