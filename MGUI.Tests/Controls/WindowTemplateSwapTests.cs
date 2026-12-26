using System;
using System.Linq;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Docking;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using MGUI.Core.UI.Text;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace MGUI.Tests.Controls;

/// <summary>A theme change that swaps a window's template (Dark_Blue and Dark build different title bar parts) keeps what the
/// window and the application put on the replaced title bar, title text and close button (ADR-0059).</summary>
public class WindowTemplateSwapTests
{
    private sealed class Harness
    {
        public GraphTestRuntime Runtime;
        public MGDesktop Desktop;
        public MGWindow Window;

        private int _elapsedMs;

        public void Frame()
        {
            Point farAway = new(790, 590);
            Runtime.ApplyFrame(new UpdateBaseArgs(
                TimeSpan.FromMilliseconds(_elapsedMs),
                TimeSpan.FromMilliseconds(16),
                new MouseState(farAway.X, farAway.Y, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState()));
            Desktop.Update();
            _elapsedMs += 16;
        }

        public void SwitchTheme(MGTheme.BuiltInTheme theme)
            => SwitchTheme(new MGTheme(theme, Desktop.DefaultFontFamily));

        public void SwitchTheme(MGTheme theme)
        {
            Desktop.Resources.DefaultTheme = theme;
            Frame();
            Frame();
        }
    }

    private static Harness CreateHarness(MGTheme.BuiltInTheme theme)
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 800, 600));
        MGDesktop desktop = new(runtime);
        desktop.Resources.DefaultTheme = new MGTheme(theme, desktop.DefaultFontFamily);
        MGWindow window = new(desktop, 10, 10, 400, 300) { TitleText = "Settings" };
        desktop.Windows.Add(window);
        Harness harness = new() { Runtime = runtime, Desktop = desktop, Window = window };
        harness.Frame();
        harness.Frame();
        return harness;
    }

    private static MGDockPanel TitleBar(MGWindow window) => (MGDockPanel)window.TemplateParts[MGWindow.TitleBarPartName];

    private static string Drawn(MGTextBlock textBlock)
        => string.Concat(textBlock.Runs.OfType<MGTextRunText>().Select(x => x.Text));

    [Theory]
    [InlineData(MGTheme.BuiltInTheme.Dark_Blue, MGTheme.BuiltInTheme.Dark)]
    [InlineData(MGTheme.BuiltInTheme.Dark, MGTheme.BuiltInTheme.Dark_Blue)]
    public void Title_IsKept(MGTheme.BuiltInTheme from, MGTheme.BuiltInTheme to)
    {
        Harness h = CreateHarness(from);
        MGTextBlock previous = h.Window.TitleBarTextBlockElement;

        h.SwitchTheme(to);

        Assert.NotSame(previous, h.Window.TitleBarTextBlockElement);
        Assert.Equal("Settings", h.Window.TitleText);
        Assert.Equal("Settings", Drawn(h.Window.TitleBarTextBlockElement));

        h.SwitchTheme(from);

        Assert.Equal("Settings", Drawn(h.Window.TitleBarTextBlockElement));
    }

    [Fact]
    public void TextWrittenOnTheTitleBlock_IsKept()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark_Blue);
        h.Window.TitleBarTextBlockElement.Text = "Renamed";

        h.SwitchTheme(MGTheme.BuiltInTheme.Dark);

        Assert.Equal("Renamed", Drawn(h.Window.TitleBarTextBlockElement));
    }

    [Fact]
    public void HiddenParts_StayHidden()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark_Blue);
        h.Window.IsCloseButtonVisible = false;
        h.Window.IsUserResizable = false;

        h.SwitchTheme(MGTheme.BuiltInTheme.Dark);

        Assert.False(h.Window.IsCloseButtonVisible);
        Assert.Equal(Visibility.Collapsed, h.Window.CloseButtonElement.Visibility);
        Assert.False(h.Window.IsUserResizable);

        h.Window.IsTitleBarVisible = false;
        h.SwitchTheme(MGTheme.BuiltInTheme.Dark_Blue);

        Assert.False(h.Window.IsTitleBarVisible);
        Assert.Equal(Visibility.Collapsed, TitleBar(h.Window).Visibility);
    }

    /// <summary>A theme change that keeps the parts may change their values: they are still the template's, and the next swap
    /// gives the values of the new template.</summary>
    [Fact]
    public void ValuesChangedByATheme_ThatKeepsTheParts_AreNotCarried()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark);
        MGTextBlock dark = h.Window.TitleBarTextBlockElement;
        h.SwitchTheme(Enlarged(h, MGTheme.BuiltInTheme.Dark, 5));
        Assert.Same(dark, h.Window.TitleBarTextBlockElement);

        h.SwitchTheme(MGTheme.BuiltInTheme.Dark_Blue);

        Harness fresh = CreateHarness(MGTheme.BuiltInTheme.Dark_Blue);
        Assert.Equal(fresh.Window.TitleBarTextBlockElement.FontSize, h.Window.TitleBarTextBlockElement.FontSize);
    }

    [Fact]
    public void ValuesOfTheApplication_SurviveAThemeThatKeepsTheParts()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark);
        h.Window.TitleBarTextBlockElement.FontSize = 19;
        h.SwitchTheme(Enlarged(h, MGTheme.BuiltInTheme.Dark, 5));

        h.SwitchTheme(MGTheme.BuiltInTheme.Dark_Blue);

        Assert.Equal(19, h.Window.TitleBarTextBlockElement.FontSize);
    }

    private static MGTheme Enlarged(Harness h, MGTheme.BuiltInTheme theme, int points)
    {
        MGTheme enlarged = new(theme, h.Desktop.DefaultFontFamily);
        enlarged.FontSettings.DefaultFontSize += points;
        enlarged.FontSettings.SmallFontSize += points;
        return enlarged;
    }

    [Fact]
    public void TitleTextSettingsOfTheApplication_AreKept()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark_Blue);
        h.Window.TitleBarTextBlockElement.TextAlignment = HorizontalAlignment.Center;
        h.Window.TitleBarTextBlockElement.FontSize = 19;

        h.SwitchTheme(MGTheme.BuiltInTheme.Dark);

        Assert.Equal(HorizontalAlignment.Center, h.Window.TitleBarTextBlockElement.TextAlignment);
        Assert.Equal(19, h.Window.TitleBarTextBlockElement.FontSize);
    }

    /// <summary>What a XAML <c>Window.TitleBar</c> does: it hides the built-in parts and adds its own content.</summary>
    [Fact]
    public void ContentAddedToTheTitleBar_MovesToTheNewOne_AndHiddenDefaultsStayHidden()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark_Blue);
        MGDockPanel titleBar = TitleBar(h.Window);
        MGTextBlock custom = new(h.Window, "Custom") { Name = "CustomTitle" };
        using (titleBar.AllowChangingContentTemporarily())
        {
            h.Window.TitleBarTextBlockElement.Visibility = Visibility.Collapsed;
            h.Window.CloseButtonElement.Visibility = Visibility.Collapsed;
            titleBar.TryAddChild(custom, Dock.Left);
        }
        h.Frame();

        h.SwitchTheme(MGTheme.BuiltInTheme.Dark);

        MGDockPanel rebuilt = TitleBar(h.Window);
        Assert.NotSame(titleBar, rebuilt);
        Assert.Contains(custom, rebuilt.Children);
        Assert.DoesNotContain(custom, titleBar.Children);
        Assert.Same(rebuilt, custom.Parent);
        Assert.Same(custom, h.Window.GetElementByName<MGTextBlock>("CustomTitle"));
        Assert.Equal(Visibility.Collapsed, h.Window.TitleBarTextBlockElement.Visibility);
        Assert.Equal(Visibility.Collapsed, h.Window.CloseButtonElement.Visibility);

        h.SwitchTheme(MGTheme.BuiltInTheme.Dark_Blue);

        Assert.Single(TitleBar(h.Window).Children, x => x == custom);
    }

    [Fact]
    public void ContentAndCommandGivenToTheCloseButton_AreKept()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark_Blue);
        MGTextBlock custom = new(h.Window, "X");
        Func<MGButton, bool> command = _ => true;
        h.Window.CloseButtonElement.SetContent(custom);
        h.Window.CloseButtonElement.Command = command;
        h.Window.CloseButtonElement.CommandName = "ask";

        h.SwitchTheme(MGTheme.BuiltInTheme.Dark);

        Assert.Same(custom, h.Window.CloseButtonElement.Content);
        Assert.Same(command, h.Window.CloseButtonElement.Command);
        Assert.Equal("ask", h.Window.CloseButtonElement.CommandName);
        //  The layout the template gives its parts is applied although the button already had a content.
        Assert.Equal(VerticalAlignment.Center, h.Window.TitleBarTextBlockElement.VerticalAlignment);
    }

    [Fact]
    public void DefaultCloseButtonContent_IsTheNewTemplates()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark_Blue);
        MGElement previous = h.Window.CloseButtonElement.Content;

        h.SwitchTheme(MGTheme.BuiltInTheme.Dark);

        Assert.NotNull(h.Window.CloseButtonElement.Content);
        Assert.NotSame(previous, h.Window.CloseButtonElement.Content);
    }

    [Fact]
    public void FloatingDockWindow_KeepsItsTitle_AsWritten()
    {
        Harness h = CreateHarness(MGTheme.BuiltInTheme.Dark_Blue);
        DockPanelNode panel = new() { Title = "wall [b]x", CanClose = true, ContentFactory = () => new MGBorder(h.Window) };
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
        MGTextBlock previous = floating.TitleBarTextBlockElement;

        h.SwitchTheme(MGTheme.BuiltInTheme.Dark);

        Assert.NotSame(previous, floating.TitleBarTextBlockElement);
        Assert.Equal("wall [b]x", Drawn(floating.TitleBarTextBlockElement));
    }
}
