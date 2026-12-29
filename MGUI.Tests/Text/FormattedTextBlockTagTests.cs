using System.Globalization;
using System.Text;
using MGUI.Core.UI;
using MGUI.Core.UI.Text;
using MGUI.Shared.Rendering;
using MGUI.Shared.Text.Engines;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using MonoGame.Extended;

namespace MGUI.Tests.Text;

/// <summary>The <c>[block=n]text[/block]</c> tag (MGUI ADR-0061): a text that is never broken, takes at least n pixels with its content aligned to the right, and counts as one visible character.
/// Checked on both readers and both layouts. The default engine measures 6 px per character; the fractional one is proportional.</summary>
public class FormattedTextBlockTagTests
{
    private const float CharWidth = 6f;

    private static FormattedTextHarness NewBlock(string text, bool legacy, int width, bool wrap = true, HorizontalAlignment alignment = HorizontalAlignment.Left, ITextMeasurementEngine engine = null)
    {
        FormattedTextHarness harness = new(width, legacy, wrap, x => { x.TextAlignment = alignment; x.Padding = new Thickness(0); }, engine: engine);
        harness.TextBlock.Text = text;
        harness.Frame();
        harness.Frame();
        Assert.Equal(!legacy, harness.TextBlock.AreFormattedRunsKnown);
        return harness;
    }

    private static List<(string Text, Vector2 Position)> Draw(FormattedTextHarness harness)
    {
        GraphNoOpDrawTransaction transaction = new(harness.Runtime, DrawSettings.Default);
        harness.TextBlock.DrawSelf(harness.CreateDrawArgs(transaction), harness.TextBlock.LayoutBounds);
        return transaction.DrawTextCalls.Select(x => (x.Text, x.Position)).ToList();
    }

    private static string TextOf(MGTextLine line) => string.Concat(line.Runs.OfType<MGTextRunText>().Select(x => x.Text));

    private static List<string> TextsOf(FormattedTextHarness harness) => harness.TextBlock.Lines.Select(TextOf).ToList();

    // ---- the two readers

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABlock_IsATextRunWithAWidth_InTheStyleInForce(bool legacy)
    {
        var harness = NewBlock("a[b][c=red][tt=T][action=A][block=40]1 2[/block][/action][/tt][/c][/b]b", legacy, 300);

        var runs = harness.TextBlock.Runs.Cast<MGTextRunText>().ToList();
        Assert.Equal(new[] { "a", "1 2", "b" }, runs.Select(x => x.Text));
        Assert.Equal(new[] { 0, 40, 0 }, runs.Select(x => x.BlockWidth));
        Assert.True(runs[1].Settings.IsBold);
        Assert.Equal(Color.Red, runs[1].Settings.Foreground);
        Assert.Equal("T", runs[1].ToolTipId);
        Assert.Equal("A", runs[1].ActionId);
        Assert.False(runs[2].Settings.IsBold);
    }

    [Theory]
    [InlineData("[block=9]x[b]y[/b][/block]", "x[b]y[/b]")]
    [InlineData("[block=9]\\[/block] \\[b][/block]", "[/block] [b]")]
    [InlineData("[block=9]x\\\\[/block]", "x\\")]
    [InlineData("[block=9]x\\y\\\\z[/block]", "x\\y\\\\z")]
    [InlineData("[block=9][block=5]x[/block]", "[block=5]x")]
    [InlineData("[BLOCK=9]x[/Block]", "x")]
    [InlineData("[block=9]x[\\block]", "x")]
    [InlineData("[block=9]a\tb[/block]", "a    b")]
    [InlineData("[block=9][/block]", "")]
    [InlineData("[block=9][[/block]", "[")]
    public void TheContent_IsTextWithTheUsualEscapes(string text, string content)
    {
        foreach (bool legacy in new[] { false, true })
        {
            var run = Assert.IsType<MGTextRunText>(Assert.Single(NewBlock(text, legacy, 300).TextBlock.Runs));

            Assert.Equal(content, run.Text);
            Assert.Equal(9, run.BlockWidth);
        }
    }

    [Theory]
    [InlineData("[block=0]x[/block]")]
    [InlineData("[block=05]x[/block]")]
    [InlineData("[block=12345]x[/block]")]
    [InlineData("[block=-3]x[/block]")]
    [InlineData("[block=1.5]x[/block]")]
    [InlineData("[block=]x[/block]")]
    [InlineData("[block]x[/block]")]
    [InlineData("[block=٣]x[/block]")]
    [InlineData("[/block]x")]
    [InlineData("x[/block]")]
    [InlineData("[block=5]x")]
    [InlineData("[block=5]x[/block")]
    [InlineData("[block=5]x[/block ]")]
    [InlineData("[block=5")]
    public void AMalformedBlock_IsReadAsText(string text)
    {
        foreach (bool legacy in new[] { false, true })
        {
            var run = Assert.IsType<MGTextRunText>(Assert.Single(NewBlock(text, legacy, 600).TextBlock.Runs));

            Assert.Equal(text, run.Text);
            Assert.False(run.IsBlock);
        }
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void ALineBreakBeforeTheClosingTag_MakesItText(string lineBreak)
    {
        foreach (bool legacy in new[] { false, true })
        {
            var runs = NewBlock($"[block=5]a{lineBreak}b[/block] [block=7]c[/block]", legacy, 600).TextBlock.Runs;

            Assert.Equal(4, runs.Count);
            Assert.Equal("[block=5]a", ((MGTextRunText)runs[0]).Text);
            Assert.IsType<MGTextRunLineBreak>(runs[1]);
            Assert.Equal("b[/block] ", ((MGTextRunText)runs[2]).Text);
            Assert.Equal(7, ((MGTextRunText)runs[3]).BlockWidth);
        }
    }

    // ---- the place it takes

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void EveryContentThatFits_LeavesTheRestAtTheSamePlace(bool legacy, bool wrap)
    {
        List<float> places = new();
        List<float> widths = new();
        foreach (string content in new[] { "", " ", "1", "11", "7.25", "00:00", "- 4" })
        {
            var harness = NewBlock($"Left [block=70]{content}[/block], then", legacy, 400, wrap, engine: new FractionalTestTextEngine());
            var drawn = Draw(harness);

            places.Add(drawn.Single(x => x.Text.StartsWith(',')).Position.X);
            widths.Add(harness.TextBlock.Lines.Single().LineWidth);
        }

        Assert.Single(places.Distinct());
        Assert.Single(widths.Distinct());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheContent_IsAlignedToTheRightOfTheBlock(bool legacy)
    {
        var drawn = Draw(NewBlock("a[block=40]12[/block]b", legacy, 400));

        Assert.Equal(new[] { "a", "12", "b" }, drawn.Select(x => x.Text));
        Assert.Equal(drawn[0].Position.X + CharWidth + 40 - 2 * CharWidth, drawn[1].Position.X);
        Assert.Equal(drawn[0].Position.X + CharWidth + 40, drawn[2].Position.X);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AContentWiderThanItsPlace_WidensTheBlock_AndIsShownWhole(bool legacy)
    {
        var harness = NewBlock("a[block=10]12345[/block]b", legacy, 400);
        var drawn = Draw(harness);

        Assert.Equal(new[] { "a", "12345", "b" }, drawn.Select(x => x.Text));
        Assert.Equal(drawn[0].Position.X + CharWidth, drawn[1].Position.X);
        Assert.Equal(drawn[0].Position.X + 6 * CharWidth, drawn[2].Position.X);
        Assert.Equal(7 * CharWidth, harness.TextBlock.Lines.Single().LineWidth);
    }

    // ---- the lines

    /// <summary>Whatever the width of the line: the block is in one piece, and the comma follows it on its line as soon as both hold there.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheBlock_IsNeverBroken_AndKeepsItsPunctuation_AtEveryWidth(bool legacy)
    {
        const string content = "1 2-3";
        const int block = 50;
        foreach (string before in new[] { "Time left ", "Timeleft:", "" })
        {
            var harness = NewBlock($"{before}[block={block}]{content}[/block], then the end-game", legacy, 400);
            for (int width = 8; width <= 260; width++)
            {
                var lines = LinesAt(harness, legacy, width);

                var owner = Assert.Single(lines, x => x.Pieces.Any(piece => piece.IsBlock)).Pieces;
                int index = owner.FindIndex(x => x.IsBlock);
                Assert.Equal(content, owner[index].Text);
                if (width >= block + CharWidth)
                {
                    string context = $"width={width}: {string.Join(" / ", lines.Select(x => string.Concat(x.Pieces.Select(piece => piece.Text))))}";
                    Assert.True(index + 1 < owner.Count && owner[index + 1].Text.StartsWith(','), context);
                    Assert.True(lines.All(x => x.Width <= width), context);
                }
            }
        }
    }

    /// <summary>The lines of the text of <paramref name="harness"/> at a width: from its runs, or from its scanned runs.</summary>
    private static List<(List<(string Text, bool IsBlock)> Pieces, float Width)> LinesAt(FormattedTextHarness harness, bool legacy, int width)
    {
        if (legacy)
        {
            return MGTextLine.ParseLines(harness.TextBlock, width, true, harness.TextBlock.Runs, true)
                .Select(x => (x.Runs.Cast<MGTextRunText>().Select(run => (run.Text, run.IsBlock)).ToList(), x.LineWidth)).ToList();
        }

        FormattedTextRuns scanned = new();
        Assert.True(new FormattedTextScanner().TryScan(harness.TextBlock.Text, new MGTextRunConfig(false), harness.Desktop, scanned));
        FormattedTextLayout layout = new();
        layout.Build(harness.TextBlock, scanned, width, true, true, true);
        List<(List<(string, bool)>, float)> lines = new();
        for (int i = 0; i < layout.LineCount; i++)
        {
            var line = layout.GetLine(i);
            List<(string, bool)> pieces = new();
            for (int j = 0; j < line.PieceCount; j++)
            {
                var piece = layout.GetPiece(line.FirstPiece + j);
                pieces.Add((new string(layout.GetPieceText(piece)), piece.RunIndex >= 0 && scanned[piece.RunIndex].BlockWidth > 0));
            }

            lines.Add((pieces, line.Width));
        }

        return lines;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABlock_MovesToTheNextLineWithTheWordItTouches(bool legacy)
    {
        //  "aaa " is 24 px, "b" and the block 36: the whole does not hold in 48
        Assert.Equal(new[] { "aaa ", "b1", " c" }.Select(x => x.Trim()), TextsOf(NewBlock("aaa b[block=30]1[/block] ccc", legacy, 48)).Select(x => x.Trim().Replace("ccc", "c")));
        Assert.Equal(new[] { "aaa ", "1b" }, TextsOf(NewBlock("aaa [block=30]1[/block]b", legacy, 48)));
        //  A delimiter does not link
        Assert.Equal(new[] { "aaa-", "1" }, TextsOf(NewBlock("aaa-[block=30]1[/block]", legacy, 48)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSpaceBeforeABlock_Hangs_AndASpaceOfTheContentDoesNot(bool legacy)
    {
        var hanging = NewBlock("aaaaa [block=12] 1[/block]", legacy, 30);
        Assert.Equal(new[] { "aaaaa ", " 1" }, TextsOf(hanging));
        Assert.Equal(new[] { 30f, 12f }, hanging.TextBlock.Lines.Select(x => x.LineWidth));

        //  A block that holds one space is not an empty line that wrapping drops
        var space = NewBlock("aaaaa[block=12] [/block]", legacy, 30);
        Assert.Equal(new[] { "aaaaa", " " }, TextsOf(space));
        Assert.Equal(12f, space.TextBlock.Lines[1].LineWidth);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABlockWiderThanTheLine_OpensItsOwn_AndOverflows(bool legacy)
    {
        var harness = NewBlock("ab [block=100]1[/block] cd", legacy, 30);

        Assert.Equal(new[] { "ab ", "1 ", "cd" }, TextsOf(harness));
        Assert.Equal(100f, harness.TextBlock.Lines[1].LineWidth);

        //  Even on a line where not one character holds
        Assert.Contains(NewBlock("[block=100]1[/block]", legacy, 3).TextBlock.Lines, x => TextOf(x) == "1");
        //  Linked to a word: no hyphen is put beside it, where it would read as a sign
        Assert.Equal(new[] { "ab", "1", "cd" }, TextsOf(NewBlock("ab[block=100]1[/block]cd", legacy, 30)));
    }

    // ---- the drawing

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABlock_CountsAsOneCharacter_DrawnWholeOrNotAtAll(bool legacy)
    {
        var harness = NewBlock("ab[block=40]12:34[/block]cd", legacy, 400);
        string[] expected = { "", "a", "ab", "ab|12:34", "ab|12:34|c", "ab|12:34|cd", "ab|12:34|cd" };

        for (int count = 0; count < expected.Length; count++)
        {
            harness.TextBlock.MaxVisibleCharacters = count;
            Assert.Equal(expected[count], string.Join("|", Draw(harness).Select(x => x.Text).Where(x => x.Length > 0)));
        }

        harness.TextBlock.MaxVisibleCharacters = null;
        harness.TextBlock.TextProgress = 0.6;
        Assert.Equal("ab|12:34", string.Join("|", Draw(harness).Select(x => x.Text)));
        harness.TextBlock.TextProgress = 0.4;
        Assert.Equal("ab", string.Join("|", Draw(harness).Select(x => x.Text)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheBackgroundAndTheUnderline_CoverTheWholeBlock(bool legacy)
    {
        var harness = NewBlock("[bg=Blue][u=2]a[block=40]1[/block][/u][/bg]", legacy, 400);
        GraphNoOpDrawTransaction transaction = new(harness.Runtime, DrawSettings.Default);
        harness.TextBlock.DrawSelf(harness.CreateDrawArgs(transaction), harness.TextBlock.LayoutBounds);

        float left = harness.TextBlock.LayoutBounds.Left + CharWidth;
        var overBlock = transaction.FillRectangleCalls.Select(x => x.Destination).Where(x => x.Left == left).ToList();
        Assert.Equal(2, overBlock.Count);
        Assert.All(overBlock, x => Assert.Equal(40f, x.Width));
    }

    // ---- the two pipelines

    private static readonly string[] Contents = { "", " ", "1", "12:34", "- 7", "a b-c", "\\[b]", "x\\\\", "[i]", "a longer content than its place" };
    private static readonly string[] Around = { "", " ", "a", "word ", " word", "-", ", ", "[b]x[/b]", "[img=Icon 5x7]", "[space=9]", "\n", "\r\n", "  ", "averyveryverylongword", "[tt=T]t", "[/tt]", "[c=Red]", "[/c]", "[i]" };

    private static IEnumerable<string> Texts()
    {
        Random random = new(20261227);
        StringBuilder text = new();
        for (int i = 0; i < 400; i++)
        {
            text.Clear();
            for (int part = random.Next(1, 5); part > 0; part--)
            {
                for (int j = random.Next(0, 4); j > 0; j--)
                {
                    text.Append(Around[random.Next(Around.Length)]);
                }

                text.Append("[block=").Append(random.Next(1, 90)).Append(']').Append(Contents[random.Next(Contents.Length)]);
                if (random.Next(10) != 0)
                {
                    text.Append("[/block]");
                }
            }

            text.Append(Around[random.Next(Around.Length)]);
            yield return text.ToString();
        }
    }

    private static string DescribeLine(MGTextLine line)
        => string.Join(";", line.Runs.Select(x => $"{TextRunDescriber.Describe(x)}#{(x as MGTextRunText)?.BlockWidth}")) +
           string.Create(CultureInfo.InvariantCulture, $" w={line.LineWidth:R} th={line.LineTextHeight:R} ih={line.LineImageHeight:R} h={line.LineTotalHeight:R} eol={line.EndsInLinebreakCharacter} idx={string.Join(",", line.OriginalCharacterIndices)}");

    private static string DescribeLine(FormattedTextLayout layout, int index)
    {
        var line = layout.GetLine(index);
        List<string> pieces = new();
        for (int i = 0; i < line.PieceCount; i++)
        {
            var piece = layout.GetPiece(line.FirstPiece + i);
            if (piece.RunIndex < 0)
            {
                pieces.Add($"{TextRunDescriber.Describe(new MGTextRunText("", new MGTextRunConfig(false), null, null))}#0");
                continue;
            }

            ref var run = ref layout.Source[piece.RunIndex];
            pieces.Add(run.Kind == ScannedRunKind.Image
                ? $"{TextRunDescriber.Describe(new MGTextRunImage(run.ImageSource, run.ImageWidth, run.ImageHeight, run.ToolTipId, run.ActionId))}#"
                : $"{TextRunDescriber.Describe(new MGTextRunText(new string(layout.GetPieceText(piece)), run.Settings, run.ToolTipId, run.ActionId))}#{run.BlockWidth}");
        }

        List<int> indices = new();
        layout.AppendOriginalIndices(index, indices);
        return string.Join(";", pieces) +
               string.Create(CultureInfo.InvariantCulture, $" w={line.Width:R} th={line.TextHeight:R} ih={line.ImageHeight:R} h={line.TotalHeight:R} eol={line.EndsInLinebreak} idx={string.Join(",", indices)}");
    }

    [Fact]
    public void BothReaders_GiveTheSameRuns_AndBothLayoutsTheSameLines()
    {
        FormattedTextHarness harness = new(400, true, engine: new FractionalTestTextEngine());
        FormattedTextScanner scanner = new();
        FormattedTextRuns scanned = new();
        FormattedTextLayout layout = new();
        int blocks = 0;
        foreach (string text in Texts())
        {
            harness.TextBlock.Text = text;
            var runs = harness.TextBlock.Runs.ToList();
            MGTextRunConfig settings = new(false, false, 1, null, new MGTextRunUnderlineConfig(false));
            Assert.True(scanner.TryScan(text, settings, harness.Desktop, scanned));
            string context = TextRunDescriber.Escape(text);
            Assert.True(runs.Select(x => $"{TextRunDescriber.Describe(x)}#{(x as MGTextRunText)?.BlockWidth}")
                .SequenceEqual(scanned.Materialize().Select(x => $"{TextRunDescriber.Describe(x)}#{(x as MGTextRunText)?.BlockWidth}")), context);
            blocks += runs.OfType<MGTextRunText>().Count(x => x.IsBlock);

            foreach (double width in new[] { 0.5, 1, 4, 17, 33.5, 60, 100, 250, double.MaxValue })
            {
                foreach (bool wrap in new[] { true, false })
                {
                    foreach (bool ignoreEmptySpaceLines in new[] { true, false })
                    {
                        var expected = MGTextLine.ParseLines(harness.TextBlock, width, wrap, runs, ignoreEmptySpaceLines).Select(DescribeLine).ToList();
                        layout.Build(harness.TextBlock, scanned, width, wrap, ignoreEmptySpaceLines, true);
                        var actual = Enumerable.Range(0, layout.LineCount).Select(x => DescribeLine(layout, x)).ToList();
                        Assert.True(expected.SequenceEqual(actual), $"\"{context}\" width={width} wrap={wrap}:\n{string.Join("\n", expected)}\nvs\n{string.Join("\n", actual)}");
                    }
                }
            }
        }

        Assert.True(blocks > 500, $"{blocks} blocks");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AChangingBlock_IsRead_Measured_AndDrawn_WithoutAllocating(bool wrap)
    {
        FormattedTextHarness harness = new(wrap ? 60 : 400, false, wrap);
        NonRecordingDrawTransaction transaction = new(harness.Runtime, DrawSettings.Default);
        ElementDrawArgs drawArgs = harness.CreateDrawArgs(transaction);
        char[][] texts = { "Time left [b][block=40]1:09[/block][/b], then".ToCharArray(), "Time left [b][block=40]12:08[/block][/b], then".ToCharArray() };
        int index = 0;

        void Step()
        {
            harness.TextBlock.SetText(texts[index++ & 1]);
            harness.TextBlock.MeasureSelfOverride(new Size(harness.Width, 300), out _);
            harness.TextBlock.UpdateLines();
            harness.TextBlock.DrawSelf(drawArgs, harness.TextBlock.LayoutBounds);
        }

        for (int i = 0; i < 300; i++)
        {
            Step();
        }

        long before = AllocationWindow.Start();
        for (int i = 0; i < 300; i++)
        {
            Step();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Contains(harness.TextBlock.Runs.OfType<MGTextRunText>(), x => x.IsBlock);
    }
}
