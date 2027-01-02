using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;

namespace MGUI.Tests.ColorPicker;

/// <summary>An <see cref="MGColorField"/> takes the colours of the text inputs of the theme, unless the host sets its own.</summary>
public class ColorFieldThemeTests
{
    [Fact]
    public void OnTheDarkTheme_TheFieldAndItsTextTakeTheColoursOfATextInput()
    {
        var (field, transaction, theme) = Draw(_ => { });
        Color input = InputColor(theme);
        Color text = theme.TextBlockFallbackForeground.GetValue(false).GetValue(PrimaryVisualState.Normal);

        Assert.Equal(input, field.BackgroundColor);
        Assert.Equal(input, field.TextStripBackgroundColor);
        Assert.Equal(text, field.TextStripForegroundColor);
        Assert.Contains(transaction.FillRectangleCalls, x => x.Color == input);
        Assert.DoesNotContain(transaction.FillRectangleCalls, x => x.Color == Color.White && x.Destination.Width > field.SwatchSize);
        Assert.DoesNotContain(transaction.FillRectangleCalls, x => x.Color == new Color(248, 248, 248) || x.Color == new Color(235, 235, 235));
        Assert.Equal(text, Assert.Single(transaction.DrawTextCalls).Color);
    }

    [Theory]
    [InlineData(MGTheme.BuiltInTheme.Dark)]
    [InlineData(MGTheme.BuiltInTheme.Dark_Blue)]
    [InlineData(MGTheme.BuiltInTheme.Light_Gray)]
    public void TheValueTextIsReadableOnEveryBuiltInTheme(MGTheme.BuiltInTheme name)
    {
        var (field, transaction, theme) = Draw(_ => { }, name);
        Color text = Assert.Single(transaction.DrawTextCalls).Color;

        Assert.True(ThemeContrast.Ratio(text, field.TextStripBackgroundColor) >= 4.5f, $"{name}: {text} on {field.TextStripBackgroundColor}");
        Assert.True(ThemeContrast.Ratio(text, field.TextStripInvalidBackgroundColor) >= 4.5f, $"{name}: {text} on {field.TextStripInvalidBackgroundColor}");
        if (theme.GetBackgroundBrush(MGElementType.TextBox).NormalValue is MGSolidFillBrush input)
        {
            Assert.Equal(input.Color, field.BackgroundColor);
            Assert.Equal(input.Color, field.TextStripBackgroundColor);
        }
    }

    [Fact]
    public void ColoursTheHostSets_WinOverTheTheme()
    {
        var (field, transaction, _) = Draw(x =>
        {
            x.BackgroundColor = Color.Green;
            x.TextStripBackgroundColor = Color.Blue;
            x.TextStripForegroundColor = Color.Yellow;
        });

        Assert.Contains(transaction.FillRectangleCalls, x => x.Color == Color.Green);
        Assert.Contains(transaction.FillRectangleCalls, x => x.Color == Color.Blue);
        Assert.Equal(Color.Yellow, Assert.Single(transaction.DrawTextCalls).Color);
        Assert.Equal(Color.Green, field.BackgroundColor);
    }

    private static Color InputColor(MGTheme theme)
        => Assert.IsType<MGSolidFillBrush>(theme.GetBackgroundBrush(MGElementType.TextBox).NormalValue).Color;

    private static (MGColorField, GraphNoOpDrawTransaction, MGTheme) Draw(Action<MGColorField> setUp,
        MGTheme.BuiltInTheme name = MGTheme.BuiltInTheme.Dark)
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 640, 360));
        MGDesktop desktop = new(runtime);
        MGTheme theme = new(name, desktop.DefaultFontFamily);
        desktop.Resources.DefaultTheme = theme;
        MGWindow window = new(desktop, 0, 0, 300, 200);
        desktop.Windows.Add(window);
        MGColorField field = new(window) { DefaultValue = new(1f, 1f, 1f, 1f) };
        setUp(field);
        window.SetContent(field);
        desktop.Update();
        desktop.Draw();

        GraphNoOpDrawTransaction transaction = new(runtime, DrawSettings.Default);
        ElementDrawArgs drawArgs = new(new DrawBaseArgs(TimeSpan.Zero, transaction, 1f), new VisualState(PrimaryVisualState.Normal, SecondaryVisualState.None), Point.Zero);
        field.DrawSelf(drawArgs, field.LayoutBounds);
        return (field, transaction, theme);
    }
}
