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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoCharacterDrawn_DrawsNoImageBeforeTheFirstCharacter(bool legacy)
    {
        var fixture = NewFixture($"[img={FormattedTextCorpus.Icon}]ab", legacy);

        fixture.TextBlock.MaxVisibleCharacters = 0;
        var (texts, images) = DrawAll(fixture);
        Assert.Equal(0, texts);
        Assert.Equal(0, images);

        fixture.TextBlock.MaxVisibleCharacters = 1;
        (texts, images) = DrawAll(fixture);
        Assert.Equal(1, texts);
        Assert.Equal(1, images);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryCharacterDrawn_DrawsTheImageAfterTheLast_AsNoLimitDoes(bool legacy)
    {
        var fixture = NewFixture($"ab[img={FormattedTextCorpus.Icon}]", legacy);
        var whole = DrawAll(fixture);
        Assert.Equal((2, 1), whole);

        fixture.TextBlock.MaxVisibleCharacters = 2;
        Assert.Equal(whole, DrawAll(fixture));

        fixture.TextBlock.MaxVisibleCharacters = 1;
        Assert.Equal((1, 0), DrawAll(fixture));
    }

    [Fact]
    public void ARunCutByTheLimit_OnTheLegacyPath_AllocatesNoMoreThanTheWholeRun()
    {
        //  The legacy path (the loop over Lines) allocates for reasons of its own (TextRevealAllocationTests.ARevealOfALegacyText_Allocates): what is measured
        //  here is only what cutting a run adds, which must be nothing.
        var harness = new FormattedTextHarness(400, legacy: true, wrap: false);
        harness.TextBlock.Text = "[c=red]some words that are cut[/c]";
        harness.Frame();
        harness.Frame();

        long whole = DrawAllocations(harness, null);
        long cut = DrawAllocations(harness, 9);

        Assert.True(cut <= whole, $"cut: {cut} B, whole: {whole} B");
    }

    private static long DrawAllocations(FormattedTextHarness harness, int? limit)
    {
        harness.TextBlock.MaxVisibleCharacters = limit;
        NonRecordingDrawTransaction transaction = new(harness.Runtime, DrawSettings.Default);
        ElementDrawArgs drawArgs = harness.CreateDrawArgs(transaction);
        for (int i = 0; i < 100; i++)
        {
            harness.TextBlock.DrawSelf(drawArgs, harness.TextBlock.LayoutBounds);
        }

        long before = AllocationWindow.Start();
        for (int i = 0; i < 200; i++)
        {
            harness.TextBlock.DrawSelf(drawArgs, harness.TextBlock.LayoutBounds);
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    /// <summary>The number of characters and of images drawn.</summary>
    private static (int Texts, int Images) DrawAll(TestBlock fixture)
    {
        GraphNoOpDrawTransaction transaction = new(fixture.Runtime, DrawSettings.Default);
        ElementDrawArgs drawArgs = new(new DrawBaseArgs(TimeSpan.Zero, transaction, 1f), new VisualState(PrimaryVisualState.Normal, SecondaryVisualState.None), Point.Zero);
        fixture.TextBlock.DrawSelf(drawArgs, fixture.TextBlock.LayoutBounds);
        return (transaction.DrawTextCalls.Sum(x => x.Text.Length), transaction.DrawTextureToCalls.Count + transaction.DrawTextureAtCalls.Count);
    }

    /// <summary>A text block and what drives it: <see cref="FormattedTextHarness"/> for a text with tags, <see cref="PlainTextDifferentialTests.Fixture"/> (inline formatting off) otherwise.</summary>
    internal sealed record TestBlock(GraphTestRuntime Runtime, MGTextBlock TextBlock, Action Frame);

    internal static TestBlock NewFixture(string text, bool legacy, int width = 90, bool wrap = true)
    {
        TestBlock fixture;
        if (text.Contains('['))
        {
            var harness = new FormattedTextHarness(width, legacy, wrap);
            fixture = new TestBlock(harness.Runtime, harness.TextBlock, harness.Frame);
        }
        else
        {
            var plain = new PlainTextDifferentialTests.Fixture(width, wrap, null, 0, false, legacy);
            fixture = new TestBlock(plain.Runtime, plain.TextBlock, plain.Frame);
        }

        fixture.TextBlock.Text = text;
        fixture.Frame();
        fixture.Frame();
        return fixture;
    }

    internal static List<(string Text, Vector2 Position)> Draw(TestBlock fixture)
    {
        GraphNoOpDrawTransaction transaction = new(fixture.Runtime, DrawSettings.Default);
        ElementDrawArgs drawArgs = new(new DrawBaseArgs(TimeSpan.Zero, transaction, 1f), new VisualState(PrimaryVisualState.Normal, SecondaryVisualState.None), Point.Zero);
        fixture.TextBlock.DrawSelf(drawArgs, fixture.TextBlock.LayoutBounds);
        return transaction.DrawTextCalls.Select(x => (x.Text, x.Position)).ToList();
    }
}
