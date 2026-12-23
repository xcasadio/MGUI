using MGUI.Core.UI;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;

namespace MGUI.Tests.Text;

/// <summary><see cref="MGTextBlock.MaxVisibleCharacters"/> draws a whole number of characters and leaves the layout alone (MGUI ADR-0047).</summary>
public class TextBlockMaxVisibleCharactersTests
{
    private const string PlainText = "Hello world, this text wraps on several lines";
    private const string FormattedText = "[b]Name[/b]\nHello [c=red]wide[/c] world, this wraps";

    public static TheoryData<string, bool> Texts => new()
    {
        { PlainText, false },
        { PlainText, true },
        { FormattedText, false },
        { FormattedText, true },
    };

    [Theory]
    [MemberData(nameof(Texts))]
    public void EveryLimit_DrawsThatManyCharacters_WhereTheWholeTextDrawsThem(string text, bool legacy)
    {
        var fixture = NewFixture(text, legacy);
        var whole = Draw(fixture);
        int total = whole.Sum(x => x.Text.Length);
        Assert.True(whole.Select(x => x.Position.Y).Distinct().Count() > 1, "the text must wrap for this test to mean something");

        for (int limit = 0; limit <= total + 2; limit++)
        {
            fixture.TextBlock.MaxVisibleCharacters = limit;
            var limited = Draw(fixture);

            Assert.Equal(Math.Min(limit, total), limited.Sum(x => x.Text.Length));
            for (int i = 0; i < limited.Count; i++)
            {
                Assert.StartsWith(limited[i].Text, whole[i].Text, StringComparison.Ordinal);
                Assert.Equal(whole[i].Position, limited[i].Position);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Texts))]
    public void NoLimit_DrawsEverything_AndANegativeOne_DrawsNothing(string text, bool legacy)
    {
        var fixture = NewFixture(text, legacy);
        int total = Draw(fixture).Sum(x => x.Text.Length);

        fixture.TextBlock.MaxVisibleCharacters = -3;
        Assert.Equal(0, Draw(fixture).Sum(x => x.Text.Length));

        fixture.TextBlock.MaxVisibleCharacters = null;
        Assert.Equal(total, Draw(fixture).Sum(x => x.Text.Length));
    }

    [Fact]
    public void WithTextProgress_TheSmallerCountIsDrawn()
    {
        var fixture = NewFixture("abcdefghij", legacy: false);
        fixture.TextBlock.TextProgress = 0.5;

        fixture.TextBlock.MaxVisibleCharacters = 3;
        Assert.Equal(3, Draw(fixture).Sum(x => x.Text.Length));

        fixture.TextBlock.MaxVisibleCharacters = 8;
        Assert.Equal(5, Draw(fixture).Sum(x => x.Text.Length));
    }

    [Fact]
    public void ALimit_ChangesNeitherTheLinesNorTheBounds()
    {
        var fixture = NewFixture(FormattedText, legacy: false);
        var bounds = fixture.TextBlock.LayoutBounds;
        int lines = fixture.TextBlock.Lines.Count;

        fixture.TextBlock.MaxVisibleCharacters = 2;
        fixture.Frame();
        fixture.Frame();

        Assert.Equal(bounds, fixture.TextBlock.LayoutBounds);
        Assert.Equal(lines, fixture.TextBlock.Lines.Count);
    }

    [Fact]
    public void SettingTheLimit_NotifiesTheProperty()
    {
        var fixture = NewFixture("abc", legacy: false);
        var changed = new List<string>();
        fixture.TextBlock.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        fixture.TextBlock.MaxVisibleCharacters = 1;
        fixture.TextBlock.MaxVisibleCharacters = 1;

        Assert.Equal(new[] { nameof(MGTextBlock.MaxVisibleCharacters) }, changed);
    }

    private static PlainTextDifferentialTests.Fixture NewFixture(string text, bool legacy)
    {
        var fixture = new PlainTextDifferentialTests.Fixture(90, true, null, 0, false, legacy);
        fixture.TextBlock.Text = text;
        fixture.Frame();
        fixture.Frame();
        return fixture;
    }

    private static List<(string Text, Vector2 Position)> Draw(PlainTextDifferentialTests.Fixture fixture)
    {
        GraphNoOpDrawTransaction transaction = new(fixture.Runtime, DrawSettings.Default);
        ElementDrawArgs drawArgs = new(new DrawBaseArgs(TimeSpan.Zero, transaction, 1f), new VisualState(PrimaryVisualState.Normal, SecondaryVisualState.None), Point.Zero);
        fixture.TextBlock.DrawSelf(drawArgs, fixture.TextBlock.LayoutBounds);
        return transaction.DrawTextCalls.Select(x => (x.Text, x.Position)).ToList();
    }
}
