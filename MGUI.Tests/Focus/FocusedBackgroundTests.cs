using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Shared.Rendering;
using MGUI.Tests.Architecture;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using MGUIXamlParser = MGUI.Core.UI.XAML.XAMLParser;
using XamlSetter = MGUI.Core.UI.XAML.Setter;
using XamlStyle = MGUI.Core.UI.XAML.Style;

namespace MGUI.Tests.Focus;

/// <summary>The <c>FocusedBackground</c> attribute: the background of an element while it shows the focus (ADR-0062).</summary>
[Collection(DataBindingRegistryCollection.Name)]
public class FocusedBackgroundTests
{
    private readonly GraphTestRuntime _runtime = new(new Rectangle(0, 0, 800, 600));
    private readonly MGDesktop _desktop;

    public FocusedBackgroundTests() => _desktop = new MGDesktop(_runtime);

    [Fact]
    public void ItIsDrawnWhileTheButtonHasTheFocus_AndTheBackgroundOtherwise()
    {
        var button = Load("<Button Name='B' Background='Red' FocusedBackground='Yellow' />");
        Assert.Equal(Color.Red, Drawn(button));

        Focus(button);

        Assert.Equal(PrimaryVisualState.Focused, button.VisualState.Primary);
        Assert.Equal(Color.Yellow, Drawn(button));
        Assert.Equal(Color.Red, Assert.IsType<MGSolidFillBrush>(button.BackgroundBrush.NormalValue).Color);
    }

    [Fact]
    public void ItTakesAnyFillBrush_SuchAsARingAroundTheBackground()
    {
        var button = Load(@"<Button Name='B' Background='Red'>
    <Button.FocusedBackground><BorderedFillBrush BorderThickness='3' BorderBrush='White' FillBrush='Red' /></Button.FocusedBackground>
</Button>");

        Focus(button);

        var ring = Assert.IsType<MGBorderedFillBrush>(button.BackgroundUnderlay);
        Assert.Equal(3, ring.BorderThickness.Left);
        Assert.Equal(Color.White, Assert.IsType<MGSolidFillBrush>(Assert.IsType<MGUniformBorderBrush>(ring.BorderBrush).Brush).Color);
    }

    [Fact]
    public void Alone_ItLeavesTheOtherStatesToTheTheme()
    {
        var button = Load("<Button Name='B' FocusedBackground='Yellow' />");
        var theme = _desktop.Theme.GetBackgroundBrush(MGElementType.Button);

        Assert.Equal(theme.NormalValue, button.BackgroundBrush.NormalValue);
        Assert.Equal(theme.SelectedValue, button.BackgroundBrush.SelectedValue);
        Assert.Equal(theme.DisabledValue, button.BackgroundBrush.DisabledValue);
        Focus(button);
        Assert.Equal(Color.Yellow, Drawn(button));
    }

    [Fact]
    public void ABackgroundAlone_StillCoversTheFocus()
    {
        var button = Load("<Button Name='B' Background='Red' />");

        Focus(button);

        Assert.Equal(PrimaryVisualState.Focused, button.VisualState.Primary);
        Assert.Equal(Color.Red, Drawn(button));
    }

    [Fact]
    public void ADisabledButton_NeverDrawsIt()
    {
        var button = Load("<Button Name='B' FocusedBackground='Yellow' DisabledBackground='Gray' />");
        Focus(button);

        button.IsEnabled = false;
        Frame();
        Frame();

        Assert.Equal(PrimaryVisualState.Disabled, button.VisualState.Primary);
        Assert.Equal(Color.Gray, Drawn(button));
    }

    [Fact]
    public void AButtonBothSelectedAndFocused_DrawsAsSelected()
    {
        var button = Load("<Button Name='B' FocusedBackground='Yellow' SelectedBackground='Blue' IsSelected='True' />");

        Focus(button);

        Assert.Same(button, _desktop.FocusedKeyboardHandler);
        Assert.Equal(PrimaryVisualState.Selected, button.VisualState.Primary);
        Assert.Equal(Color.Blue, Drawn(button));
    }

    [Fact]
    public void AStyle_SetsIt_EvenOnAButtonWithItsOwnBackground()
    {
        _desktop.Resources.AddImplicitStyle(Style(("FocusedBackground", "Yellow")));
        var button = Load("<Button Name='B' Background='Red' />");

        Focus(button);

        Assert.Equal(Color.Yellow, Drawn(button));
    }

    [Theory]
    [InlineData("<Button Name='B' Background='Red' />")]
    [InlineData("<Button Name='B' StyleNames='Filled' />")]
    public void AStyleThatComesAndGoes_GivesTheFocusBackToTheBackgroundOfTheButton(string xaml)
    {
        XamlStyle filled = Style(("Background", "Green"));
        filled.Name = "Filled";
        _desktop.Resources.AddStyle("Filled", filled);
        var button = Load(xaml);
        IFillBrush before = button.BackgroundBrush.FocusedValue;

        _desktop.Resources.AddImplicitStyle(Style(("FocusedBackground", "Yellow")));
        button.SelfOrParentWindow.RefreshStyles();
        Assert.Equal(Color.Yellow, Assert.IsType<MGSolidFillBrush>(button.BackgroundBrush.FocusedValue).Color);

        button.SelfOrParentWindow.RefreshStyles();
        Assert.Equal(Color.Yellow, Assert.IsType<MGSolidFillBrush>(button.BackgroundBrush.FocusedValue).Color);

        _desktop.Resources.RemoveImplicitStyle(MGElementType.Button);
        button.SelfOrParentWindow.RefreshStyles();
        Assert.Equal(before, button.BackgroundBrush.FocusedValue);
    }

    [Fact]
    public void AStyleRefresh_NeverTouchesTheAttributeOfTheElement()
    {
        var button = Load("<Button Name='B' Background='Red' FocusedBackground='Red' />");

        _desktop.Resources.AddImplicitStyle(Style(("FocusedBackground", "Yellow"), ("Background", "Green")));
        button.SelfOrParentWindow.RefreshStyles();

        Assert.Equal(Color.Red, Assert.IsType<MGSolidFillBrush>(button.BackgroundBrush.FocusedValue).Color);
        Assert.Equal(Color.Red, Assert.IsType<MGSolidFillBrush>(button.BackgroundBrush.NormalValue).Color);
    }

    [Fact]
    public void AThemeChange_KeepsIt()
    {
        var button = Load("<Button Name='B' FocusedBackground='Yellow' />");

        button.SelfOrParentWindow.Theme = new MGTheme(MGTheme.BuiltInTheme.Light_Gray, "Arial");
        Focus(button);

        Assert.Equal(Color.Yellow, Drawn(button));
    }

    private sealed class Model
    {
        public IFillBrush Mark { get; } = new MGSolidFillBrush(Color.Orange);
    }

    [Fact]
    public void ItCanBeBound()
    {
        var button = Load("<Button Name='B' Background='Red' FocusedBackground='{data:MGBinding Path=Mark}' />", new Model());

        Focus(button);

        Assert.Equal(Color.Orange, Drawn(button));
    }

    [Fact]
    public void ItCanNameAResource()
    {
        _desktop.Resources.AddStaticResource("Mark", new MGSolidFillBrush(Color.Orange));
        var button = Load("<Button Name='B' Background='Red' FocusedBackground='{DynamicResource Mark}' />");

        Focus(button);

        Assert.Equal(Color.Orange, Drawn(button));
    }

    private const string FromAResource = "{DynamicResource Mark}";
    private const string FromABinding = "{data:MGBinding Path=Mark}";

    [Theory]
    [InlineData(FromAResource)]
    [InlineData(FromABinding)]
    public void AStyleRefresh_KeepsAResourceOrABinding_WhenAStyleGivesTheBackground(string mark)
    {
        _desktop.Resources.AddStaticResource("Mark", new MGSolidFillBrush(Color.Orange));
        _desktop.Resources.AddImplicitStyle(Style(("Background", "Green")));
        var button = Load("<Button Name='B' FocusedBackground='" + mark + "' />", new Model());
        AssertBrushes(button, Color.Green, Color.Orange);

        button.SelfOrParentWindow.RefreshStyles();
        AssertBrushes(button, Color.Green, Color.Orange);

        _desktop.Resources.RemoveImplicitStyle(MGElementType.Button);
        _desktop.Resources.AddImplicitStyle(Style(("Background", "Blue")));
        button.SelfOrParentWindow.RefreshStyles();
        AssertBrushes(button, Color.Blue, Color.Orange);
    }

    [Theory]
    [InlineData(FromAResource)]
    [InlineData(FromABinding)]
    public void AStyleThatNoLongerSetsIt_GivesTheFocusBackToTheResourceOrTheBinding(string mark)
    {
        _desktop.Resources.AddStaticResource("Mark", new MGSolidFillBrush(Color.Orange));
        _desktop.Resources.AddImplicitStyle(Style(("FocusedBackground", "Yellow")));
        var button = Load("<Button Name='B' Background='Red' FocusedBackground='" + mark + "' />", new Model());

        _desktop.Resources.RemoveImplicitStyle(MGElementType.Button);
        button.SelfOrParentWindow.RefreshStyles();

        AssertBrushes(button, Color.Red, Color.Orange);
    }

    [Fact]
    public void AStyleRefresh_BeforeTheResourceExists_LeavesItsPlace()
    {
        _desktop.Resources.AddImplicitStyle(Style(("Background", "Green")));
        _desktop.Resources.AddStaticResource("Mark", new MGSolidFillBrush(Color.Orange));
        var button = Load("<Button Name='B' FocusedBackground='{DynamicResource Mark}' />");
        _desktop.Resources.RemoveStaticResource("Mark");
        button.SelfOrParentWindow.RefreshStyles();

        _desktop.Resources.AddStaticResource("Mark", new MGSolidFillBrush(Color.Yellow));

        AssertBrushes(button, Color.Green, Color.Yellow);
    }

    private static void AssertBrushes(MGButton button, Color normal, Color focused)
    {
        Assert.Equal(normal, Assert.IsType<MGSolidFillBrush>(button.BackgroundBrush.NormalValue).Color);
        Assert.Equal(focused, Assert.IsType<MGSolidFillBrush>(button.BackgroundBrush.FocusedValue).Color);
    }

    private static XamlStyle Style(params (string Property, string Value)[] setters)
        => new() { TargetType = MGElementType.Button, Setters = setters.Select(x => new XamlSetter { Property = x.Property, Value = x.Value }).ToList() };

    private static Color Drawn(MGElement element) => Assert.IsType<MGSolidFillBrush>(element.BackgroundUnderlay).Color;

    private MGButton Load(string button, object dataContext = null)
    {
        string xaml = "<Window xmlns='clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core' xmlns:data='clr-namespace:MGUI.Core.UI.DataBinding;assembly=MGUI.Core' Width='300' Height='200'>" + button + "</Window>";
        MGWindow window = MGUIXamlParser.LoadRootWindow(_desktop, xaml, false, true);
        if (dataContext != null)
        {
            window.WindowDataContext = dataContext;
        }

        _desktop.Windows.Add(window);
        Frame();
        Frame();
        return window.GetElementByName<MGButton>("B");
    }

    private void Focus(MGElement element)
    {
        element.Focus(KeyboardFocusSource.Keyboard);
        Frame();
        Frame();
    }

    private void Frame()
    {
        _runtime.ApplyFrame(new UpdateBaseArgs(TimeSpan.FromMilliseconds(16), TimeSpan.FromMilliseconds(16), default, new KeyboardState()));
        _desktop.Update();
    }
}
