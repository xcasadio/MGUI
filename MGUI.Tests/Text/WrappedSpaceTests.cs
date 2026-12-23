using MGUI.Core.UI;
using MGUI.Core.UI.Text;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using MonoGame.Extended;

namespace MGUI.Tests.Text;

/// <summary>A space that no longer fits at a soft wrap hangs at the end of its line, does not count in its width, and never opens the next line (MGUI ADR-0051).
/// Checked on <see cref="MGTextLine.ParseLines(ITextMeasurer, double, bool, IEnumerable{MGTextRun}, bool)"/> and on the four drawing paths of a block
/// (plain and formatted text, current and legacy pipeline), with the default test engine (every character is as wide as a space).</summary>
public class WrappedSpaceTests
{
    private const float CharWidth = 6f;

    /// <summary>Every character is 6 px wide, every text 12 px high.</summary>
    private sealed class MonospaceMeasurer : ITextMeasurer
    {
        public Vector2 MeasureText(string Text, bool IsBold, bool IsItalic) => new(Text.Length * CharWidth, 12f);
    }

    private static List<MGTextLine> Parse(string text, double width, bool ignoreEmptySpaceLines = false)
        => MGTextLine.ParseLines(new MonospaceMeasurer(), width, true, new List<MGTextRun> { new MGTextRunText(text, new MGTextRunConfig(false), null, null) }, ignoreEmptySpaceLines).ToList();

    private static string TextOf(MGTextLine line) => string.Concat(line.Runs.OfType<MGTextRunText>().Select(x => x.Text));

    // ---- ParseLines

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASpaceThatDoesNotFit_HangsAtTheEndOfTheLine_AndTheNextLineStartsWithTheWord(bool ignoreEmptySpaceLines)
    {
        //  "aaaaa" fills 30 px; the space would end at 36; "bb" fits on a line with it, which is how the space used to open the second line
        var lines = Parse("aaaaa bb", 30, ignoreEmptySpaceLines);

        Assert.Equal(new[] { "aaaaa ", "bb" }, lines.Select(TextOf));
        Assert.Equal(new[] { 30f, 12f }, lines.Select(x => x.LineWidth));
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, lines[0].OriginalCharacterIndices);
        Assert.Equal(new[] { 6, 7 }, lines[1].OriginalCharacterIndices);
    }

    [Fact]
    public void SeveralSpacesAtTheBreak_AllHang_AndNoneCountsInTheWidth()
    {
        var lines = Parse("aaaaa   bb", 30);

        Assert.Equal(new[] { "aaaaa   ", "bb" }, lines.Select(TextOf));
        Assert.Equal(30f, lines[0].LineWidth);
        Assert.Equal(new[] { 8, 9 }, lines[1].OriginalCharacterIndices);
    }

    [Fact]
    public void ASpaceThatFits_StillCountsInTheWidth_AndTheNextOneHangs()
    {
        //  "aaaa " is exactly 30 px: that space fits and counts, as before; the second one does not fit and hangs
        var lines = Parse("aaaa  bb", 30);

        Assert.Equal(new[] { "aaaa  ", "bb" }, lines.Select(TextOf));
        Assert.Equal(30f, lines[0].LineWidth);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWordAsWideAsTheLine_KeepsItsSpace_InsteadOfALineOfOneSpace(bool ignoreEmptySpaceLines)
    {
        var lines = Parse("aaaaa bbbbb", 30, ignoreEmptySpaceLines);

        Assert.Equal(new[] { "aaaaa ", "bbbbb" }, lines.Select(TextOf));
        Assert.Equal(new[] { 30f, 30f }, lines.Select(x => x.LineWidth));
    }

    [Fact]
    public void TheLeadingSpacesOfAParagraph_AfterAnExplicitBreak_StillIndentIt()
    {
        var runs = new List<MGTextRun>
        {
            new MGTextRunText("aaaaa", new MGTextRunConfig(false), null, null),
            new MGTextRunLineBreak(1),
            new MGTextRunText("  bb cc", new MGTextRunConfig(false), null, null),
        };
        var lines = MGTextLine.ParseLines(new MonospaceMeasurer(), 30, true, runs, false).ToList();

        Assert.Equal(new[] { "aaaaa", "  bb ", "cc" }, lines.Select(TextOf));
        Assert.True(lines[0].EndsInLinebreakCharacter);
        Assert.Equal(30f, lines[1].LineWidth);
    }

    [Fact]
    public void SpacesInsideALine_AreUnchanged()
    {
        var lines = Parse("a b  c", 100);

        Assert.Single(lines);
        Assert.Equal("a b  c", TextOf(lines[0]));
        Assert.Equal(36f, lines[0].LineWidth);
    }

    [Fact]
    public void ATab_IsNotABreak_AndTheSpaceAfterItsWordHangs()
    {
        var lines = Parse("aa\tbb cc", 30);

        Assert.Equal(new[] { "aa\tbb ", "cc" }, lines.Select(TextOf));
        Assert.Equal(30f, lines[0].LineWidth);
    }

    [Fact]
    public void AnImageAfterAHangingSpace_GoesToTheNextLine()
    {
        var runs = new List<MGTextRun>
        {
            new MGTextRunText("aaaaa ", new MGTextRunConfig(false), null, null),
            new MGTextRunImage(null, 6, 0, null, null),
            new MGTextRunText("b", new MGTextRunConfig(false), null, null),
        };
        var lines = MGTextLine.ParseLines(new MonospaceMeasurer(), 30, true, runs, false).ToList();

        Assert.Equal(2, lines.Count);
        Assert.Equal("aaaaa ", TextOf(lines[0]));
        Assert.Equal(30f, lines[0].LineWidth);
        Assert.IsType<MGTextRunImage>(lines[1].Runs[0]);
        Assert.Equal(12f, lines[1].LineWidth);
    }

    // ---- the drawing paths of a block

    public static TheoryData<bool, bool> Paths => new()
    {
        { false, false },
        { false, true },
        { true, false },
        { true, true },
    };

    private static FormattedTextHarness NewBlock(string text, bool formatted, bool legacy, int width, HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        var harness = new FormattedTextHarness(width, legacy, wrap: true, configure: x => { x.TextAlignment = alignment; x.Padding = new Thickness(0); }, allowsInlineFormatting: formatted);
        harness.TextBlock.Text = text;
        harness.Frame();
        harness.Frame();
        return harness;
    }

    private static List<(string Text, Vector2 Position)> Draw(FormattedTextHarness harness)
    {
        GraphNoOpDrawTransaction transaction = new(harness.Runtime, DrawSettings.Default);
        harness.TextBlock.DrawSelf(harness.CreateDrawArgs(transaction), harness.TextBlock.LayoutBounds);
        return transaction.DrawTextCalls.Select(x => (x.Text, x.Position)).ToList();
    }

    /// <summary>The drawn pieces grouped by line (by their Y position).</summary>
    private static List<List<(string Text, Vector2 Position)>> DrawLines(FormattedTextHarness harness)
        => Draw(harness).GroupBy(x => x.Position.Y).OrderBy(x => x.Key).Select(x => x.ToList()).ToList();

    [Theory]
    [MemberData(nameof(Paths))]
    public void TheSecondLine_StartsAtTheLeftEdge_WithTheWord(bool formatted, bool legacy)
    {
        var harness = NewBlock("aaaaa bb", formatted, legacy, 30);
        var lines = DrawLines(harness);

        Assert.Equal(2, lines.Count);
        Assert.Equal("aaaaa ", string.Concat(lines[0].Select(x => x.Text)));
        Assert.Equal("bb", string.Concat(lines[1].Select(x => x.Text)));
        Assert.Equal(lines[0][0].Position.X, lines[1][0].Position.X);
        Assert.Equal(new[] { "aaaaa ", "bb" }, harness.TextBlock.Lines.Select(TextOf));
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public void AHangingSpace_IsNotInTheWidthThatAlignsTheLine(bool formatted, bool legacy)
    {
        //  33 px: "aaaaa" (30) fits, "aaaaa " (36) does not. Right aligned, the line ends at the right edge without its space.
        var harness = NewBlock("aaaaa bb", formatted, legacy, 33, HorizontalAlignment.Right);
        var lines = DrawLines(harness);
        float right = harness.TextBlock.LayoutBounds.Right;

        Assert.Equal(right - 5 * CharWidth, lines[0][0].Position.X);
        Assert.Equal(right - 2 * CharWidth, lines[1][0].Position.X);
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public void MaxVisibleCharacters_CountsTheHangingSpace_AsTheCharacterItIs(bool formatted, bool legacy)
    {
        var harness = NewBlock("aaaaa bb", formatted, legacy, 30);
        var whole = Draw(harness);
        Assert.Equal(8, whole.Sum(x => x.Text.Length));

        harness.TextBlock.MaxVisibleCharacters = 6;
        var six = Draw(harness);
        Assert.Equal("aaaaa ", string.Concat(six.Select(x => x.Text)));
        Assert.Single(six.Select(x => x.Position.Y).Distinct());

        harness.TextBlock.MaxVisibleCharacters = 7;
        var seven = Draw(harness);
        Assert.Equal("aaaaa b", string.Concat(seven.Select(x => x.Text)));
        var second = seven.Where(x => x.Position.Y != seven[0].Position.Y).ToList();
        Assert.Equal("b", string.Concat(second.Select(x => x.Text)));
        Assert.Equal(seven[0].Position.X, second[0].Position.X);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFixedSpaceTag_IsNotWhitespace_AndOpensTheNextLine(bool legacy)
    {
        //  The space hangs; [space=6] is an image, so it starts the second line and still pushes "bb" by 6 px.
        var harness = NewBlock("aaaaa [space=6]bb", formatted: true, legacy, 30);
        var lines = DrawLines(harness);

        Assert.Equal(2, lines.Count);
        Assert.Equal("aaaaa ", string.Concat(lines[0].Select(x => x.Text)));
        Assert.Equal("bb", string.Concat(lines[1].Select(x => x.Text)));
        Assert.Equal(lines[0][0].Position.X + 6, lines[1][0].Position.X);
    }
}
