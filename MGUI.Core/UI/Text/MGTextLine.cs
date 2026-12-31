using Microsoft.Xna.Framework;
using System.Collections.ObjectModel;
using System.Text;
using MGUI.Shared.Helpers;

namespace MGUI.Core.UI.Text;

public interface ITextMeasurer
{
    /// <summary>
    /// Measures the rendered size of <paramref name="Text"/> using the given font style.
    /// Implementations must use a whole-string measurement (not per-glyph summation) so that
    /// kerning between characters is accounted for correctly.
    /// </summary>
    Vector2 MeasureText(string Text, bool IsBold, bool IsItalic);
}

public record class MGTextLine
{
    public ReadOnlyCollection<MGTextRun> Runs { get; }

    public float LineWidth { get; }

    /// <summary>The height of the text-content of this line.<para/>
    /// If the line only includes text-content (See: <see cref="MGTextRunText"/>), then this value is typically equivalent to <see cref="LineTotalHeight"/> (unless the line has a MinimumHeight, which is usually the height of a space ' ' character).<br/>
    /// If the line includes images (See: <see cref="MGTextRunImage"/>), then this value may differ from <see cref="LineTotalHeight"/>, depending on if the tallest image is taller than the tallest piece of text.</summary>
    public float LineTextHeight { get; }

    /// <summary>The height of the image-content of this line.<para/>
    /// If the line only includes image-content (See: <see cref="MGTextRunImage"/>), then this value is equivalent to <see cref="LineTotalHeight"/> (unless the line has a MinimumHeight, which is usually the height of a space ' ' character).<br/>
    /// If the line includes text (See: <see cref="MGTextRunText"/>), then this value may differ from <see cref="LineTotalHeight"/>, depending on if the tallest piece of text is taller than the tallest image.</summary>
    public float LineImageHeight { get; }

    /// <summary>The total height of all content of this line.<para/>
    /// If the line only includes text-content (See: <see cref="MGTextRunText"/>), then this value is typically equivalent to <see cref="LineTextHeight"/>.<br/>
    /// If the line only includes image-content (See: <see cref="MGTextRunImage"/>), then this value is typically equivalent to <see cref="LineImageHeight"/>.<br/>
    /// If the line includes both text and images, then represents the larger value of <see cref="LineTextHeight"/> and <see cref="LineImageHeight"/>.<para/>
    /// Note: In some cases, the line may have a MinimumHeight (usually the height of a space ' ' character)<br/>
    /// which may cause this value to be larger than <see cref="LineTextHeight"/> and/or <see cref="LineImageHeight"/></summary>
    public float LineTotalHeight { get; }

    /// <summary>The 1-based line number. This value does not use 0-based indexing.</summary>
    public int LineNumber { get; }

    /// <summary>True if the end of this line is due to a linebreak. False if the end of this line is due to text wrapping or because there is no more text afterwards.</summary>
    public bool EndsInLinebreakCharacter { get; }

    public ReadOnlyCollection<int> OriginalCharacterIndices { get; }

    /// <param name="Indices">The indices of the original character that each character in the lines corresponds to. Only used for very specific purposes.<para/>
    /// EX: If input is a run with Text = "ABC12345", and that text couldn't fit on a single line, it may be split to something like: [ "ABC12-", "345" ]<br/>
    /// Notice that a '-' character was automatically inserted at the end of the first line, so now the wrapped text at index=5 is '-', while the wrapped text in the input "ABC12345" at index=5 is '3'.<br/>
    /// So the indices mapping in this case would be: [ 0, 1, 2, 3, 4, 4, 5, 6, 7 ]<para/>
    /// This parameter is intended to know to which character in the original input corresponds to each character in the wrapped output.</param>
    public MGTextLine(IEnumerable<MGTextRun> Runs, float LineWidth, float LineTextHeight, float LineImageHeight, float LineTotalHeight, int LineNumber, bool EndsInLinebreakCharacter, IEnumerable<int> Indices)
    {
        this.Runs = Runs.ToList().AsReadOnly();
        this.LineWidth = LineWidth;
        this.LineTextHeight = LineTextHeight;
        this.LineTotalHeight = LineTotalHeight;
        this.LineImageHeight = LineImageHeight;
        this.LineNumber = LineNumber;
        this.EndsInLinebreakCharacter = EndsInLinebreakCharacter;
        OriginalCharacterIndices = Indices.ToList().AsReadOnly();
    }

    private class WrappableRunGroup
    {
        public readonly ReadOnlyCollection<char> WordDelimiters;
        public readonly ReadOnlyCollection<MGTextRun> OriginalRuns;
        public readonly ReadOnlyCollection<WrappableRun> WrappableRuns;
        public readonly List<WrappableRun> RemainingRuns;

        public bool IsDelimiterWord(string Word) => WordDelimiters.Any(x => x.ToString() == Word);

        public WrappableRunGroup(IEnumerable<char> WordDelimiters, IEnumerable<MGTextRun> OriginalRuns)
        {
            this.WordDelimiters = WordDelimiters.ToList().AsReadOnly();
            this.OriginalRuns = OriginalRuns.ToList().AsReadOnly();

            WrappableRuns = OriginalRuns.Where(x => x.RunType != TextRunType.Text || ((MGTextRunText)x).IsBlock || (!string.IsNullOrEmpty(((MGTextRunText)x).Text)))
                .Select(Run => new WrappableRun(this, Run)).ToList().AsReadOnly();

            for (var i = 0; i < WrappableRuns.Count; i++)
            {
                var Current = WrappableRuns[i];
                var Next = i == WrappableRuns.Count - 1 ? null : WrappableRuns[i + 1];

                if (Next != null && Current.IsText && Next.IsText)
                {
                    WrappableRunWord LastWordOfCurrent = Current.OriginalWords[^1];
                    WrappableRunWord FirstWordOfNext = Next.OriginalWords[0];

                    if ((Current.IsBlock || !IsDelimiterWord(LastWordOfCurrent.Text)) && (Next.IsBlock || !IsDelimiterWord(FirstWordOfNext.Text)))
                    {
                        LastWordOfCurrent.HasNext = true;
                    }
                }
            }

            RemainingRuns = new(WrappableRuns);
        }

        public WrappableRun GetNext(WrappableRun Current)
        {
            var Index = RemainingRuns.IndexOf(Current);
            var NextIndex = Index + 1;
            if (RemainingRuns.Count > NextIndex)
            {
                return RemainingRuns[NextIndex];
            }
            else
            {
                return null;
            }
        }
    }

    private class WrappableRun
    {
        public readonly WrappableRunGroup Group;
        public readonly MGTextRun OriginalRun;

        public TextRunType RunType => OriginalRun.RunType;
        public bool IsText => RunType == TextRunType.Text;
        public bool IsBlock => OriginalRun is MGTextRunText { IsBlock: true };
        public bool IsLineBreak => RunType == TextRunType.LineBreak;
        public bool IsImage => RunType == TextRunType.Image;

        public readonly List<WrappableRunWord> OriginalWords;
        public readonly List<WrappableRunWord> RemainingWords;

        public WrappableRun(WrappableRunGroup Group, MGTextRun OriginalRun)
        {
            this.Group = Group;
            this.OriginalRun = OriginalRun;

            if (OriginalRun is MGTextRunText TextRun)
            {
                //  A block is one word, whatever its characters are (ADR-0061)
                var Words = TextRun.IsBlock ? new List<string> { TextRun.Text ?? "" } : TextRun.Text.SplitAndKeepDelimiters(Group.WordDelimiters).ToList();
                OriginalWords = Words.Select(x => new WrappableRunWord(this, x, TextRun.Settings, false)).ToList();
            }
            else
            {
                OriginalWords = new();
            }

            RemainingWords = new List<WrappableRunWord>(OriginalWords);
        }

        public MGTextRunText AsTextRun(string Text)
        {
            if (!IsText)
            {
                throw new InvalidOperationException();
            }
            else
            {
                return new MGTextRunText(Text, ((MGTextRunText)OriginalRun).Settings, OriginalRun.ToolTipId, OriginalRun.ActionId, ((MGTextRunText)OriginalRun).BlockWidth);
            }
        }

        public string GetAllRemainingText() => string.Join("", RemainingWords.Select(x => x.Text));

        public WrappableRunWord GetNext(WrappableRunWord Current)
        {
            int Index = RemainingWords.IndexOf(Current);
            var NextIndex = Index + 1;
            if (RemainingWords.Count > NextIndex)
            {
                return RemainingWords[NextIndex];
            }
            else
            {
                return Group.GetNext(this).RemainingWords[0];
            }
        }

        public override string ToString() =>
            RunType switch
            {
                TextRunType.Text => $"{nameof(WrappableRun)}: {GetAllRemainingText()}",
                TextRunType.LineBreak => $"{nameof(WrappableRun)}: LineBreak",
                TextRunType.Image => $"{nameof(WrappableRun)}: Image",
                _ => throw new NotImplementedException($"Unrecognized {nameof(TextRunType)}: {RunType}")
            };
    }

    private class WrappableRunWord
    {
        public readonly WrappableRun Run;
        public readonly string Text;
        public bool HasNext { get; set; }

        private readonly MGTextRunConfig Settings;
        public bool IsBold => Settings.IsBold;
        public bool IsItalic => Settings.IsItalic;

        /// <summary>The size of the word: at least as wide as its block, if it is one.</summary>
        public Vector2 Measure(ITextMeasurer Measurer) => MeasureRunText(Measurer, (MGTextRunText)Run.OriginalRun, Text);

        public WrappableRunWord(WrappableRun Run, string Text, MGTextRunConfig Settings, bool HasNext)
        {
            this.Run = Run;
            this.Text = Text;
            this.Settings = Settings;
            this.HasNext = HasNext;
        }

        public IEnumerable<WrappableRunWord> GetNextWords(bool IncludeSelf)
        {
            if (IncludeSelf)
            {
                yield return this;
            }

            WrappableRunWord Current = this;
            while (Current.HasNext)
            {
                Current = Current.GetNextWord();
                yield return Current;
            }
        }

        public WrappableRunWord GetNextWord() => Run.GetNext(this);

        public override string ToString() => $"{Text} ({nameof(HasNext)}={HasNext})";
    }

    /// <summary>The size of a text of <paramref name="Run"/>: at least as wide as its block, if it is one.</summary>
    private static Vector2 MeasureRunText(ITextMeasurer Measurer, MGTextRunText Run, string Text)
    {
        if (!Run.IsBlock)
        {
            return Measurer.MeasureText(Text, Run.Settings.IsBold, Run.Settings.IsItalic);
        }

        var Size = string.IsNullOrEmpty(Text) ? Vector2.Zero : Measurer.MeasureText(Text, Run.Settings.IsBold, Run.Settings.IsItalic);
        return new Vector2(Math.Max(Run.BlockWidth, Size.X), Size.Y);
    }

    /// <param name="IgnoreEmptySpaceLines">If true, lines consisting of only a single space character will be ignored, unless it is the first line or if it immediately follows a linebreak.<para/>
    /// For example, if the line could fit exactly 5 characters, and the text is "Hello World", the result would normally be:
    /// <code>
    /// -------<br/>
    /// |Hello|<br/>
    /// | ....| (This line only contains a space)<br/>
    /// |World|<br/>
    /// -------</code>
    /// If <paramref name="IgnoreEmptySpaceLines"/> is true, it would instead result in:
    /// <code>
    /// -------<br/>
    /// |Hello|<br/>
    /// |World|<br/>
    /// -------</code>
    /// Note that lines consisting of multiple consecutive spaces will still be returned.</param>
    public static IEnumerable<MGTextLine> ParseLines(ITextMeasurer Measurer, double MaxLineWidth, bool WrapText, IEnumerable<MGTextRun> Runs, bool IgnoreEmptySpaceLines)
        => ParseLines(Measurer, MaxLineWidth, WrapText, Runs, IgnoreEmptySpaceLines, ' ', '-');

    /// <param name="IgnoreEmptySpaceLines">If true, lines consisting of only a single space character will be ignored, unless it is the first line or if it immediately follows a linebreak.<para/>
    /// For example, if the line could fit exactly 5 characters, and the text is "Hello World", the result would normally be:
    /// <code>
    /// -------<br/>
    /// |Hello|<br/>
    /// | ....| (This line only contains a space)<br/>
    /// |World|<br/>
    /// -------</code>
    /// If <paramref name="IgnoreEmptySpaceLines"/> is true, it would instead result in:
    /// <code>
    /// -------<br/>
    /// |Hello|<br/>
    /// |World|<br/>
    /// -------</code>
    /// Note that lines consisting of multiple consecutive spaces will still be returned.</param>
    /// <param name="WordDelimiters">Recommended: ' ' (space) and '-' (hyphen)</param>
    /// <remarks>
    /// <b>Known non-idempotency issue (PR #35):</b><br/>
    /// The wrapping <i>decision</i> uses a word-by-word accumulated width (<c>CurrentX</c>),
    /// while the resulting <see cref="MGTextLine.LineWidth"/> is computed by re-measuring each
    /// run as a <i>complete string</i> inside <c>FlushLine</c>.<br/>
    /// Because a whole-string measurement can be smaller than the sum of its word-by-word
    /// measurements (inter-glyph kerning), calling <c>ParseLines(W)</c> may produce a line
    /// with <c>LineWidth = W' &lt; W</c>.  Calling <c>ParseLines(W')</c> then wraps again,
    /// because the per-word sum still exceeds W'.<br/>
    /// <br/>
    /// Fix: align the wrapping decision with <c>FlushLine</c> by measuring
    /// the candidate line as a whole string before deciding whether to wrap.
    /// </remarks>
    public static IEnumerable<MGTextLine> ParseLines(ITextMeasurer Measurer, double MaxLineWidth, bool WrapText, IEnumerable<MGTextRun> Runs, bool IgnoreEmptySpaceLines, params char[] WordDelimiters)
    {
        if (Runs?.Any() != true || MaxLineWidth < 1)
        {
            yield break;
        }

        const string MultiLineWordSuffix = "-"; // A suffix to append to the end of a line, when the line only consists of a single word that must wrap across multiple lines

        var MinLineHeight = (float)Math.Ceiling(Measurer.MeasureText(" ", false, false).Y);
        var LineNumber = 1;
        List<MGTextRun> CurrentLine = new();
        float CurrentX = 0;
        // Whole-string sum of the widths of runs already committed to CurrentLine.
        // Updated whenever a run/image is added to CurrentLine without a direct flush, and reset
        // to 0 inside FlushLine.  Used by the idempotent wrapping decision below.
        float CommittedRunsWidth = 0;
        List<int> CurrentIndicesMap = new();
        var CurrentIndexInOriginalText = 0;
        // The spaces that did not fit at the end of CurrentLine (ADR-0051): they stay its last characters, do not count in its width, and the next word, image
        // or [space=n] opens the next line.
        var HangingSpaceCount = 0;

        MGTextLine PreviousLine = null;

        // True when the line being built holds something other than spaces: a space that does not fit on it hangs, while the spaces of a line made only
        // of spaces (the leading spaces of a paragraph) keep wrapping as they always did.
        bool LineHasContent(StringBuilder Unwrapped)
        {
            for (var i = 0; i < Unwrapped.Length; i++)
            {
                if (Unwrapped[i] != ' ')
                {
                    return true;
                }
            }

            return CurrentLine.Any(x => x.RunType == TextRunType.Image || (x is MGTextRunText Text && (Text.IsBlock || Text.Text.Any(c => c != ' '))));
        }

        bool FlushLine(out MGTextLine Line, bool EndsInLinebreakCharacter, int LineBreakCharacterCount = 1)
        {
            if (!CurrentLine.Any())
            {
                throw new InvalidOperationException($"Cannot create an {nameof(MGTextLine)} with no {nameof(MGTextRun)}s.");
            }

            if (EndsInLinebreakCharacter)
            {
                for (var i = 0; i < LineBreakCharacterCount; i++)
                {
                    CurrentIndicesMap.Add(CurrentIndexInOriginalText);
                    CurrentIndexInOriginalText++;
                }
            }
            else if (CurrentLine.Where(x => x.RunType == TextRunType.Text && x is MGTextRunText).Cast<MGTextRunText>().All(x => string.IsNullOrEmpty(x.Text)))
            {
                CurrentIndicesMap.Add(CurrentIndexInOriginalText);
            }

            // Each run is measured as a complete string (whole-string MeasureText) so inter-word
            // kerning within a run is captured correctly.  The wrapping-accumulated CurrentX is
            // discarded because it was built word-by-word and can differ from the per-run whole-string
            // measurement after kerning adjustments.
            var TextRunSizes = CurrentLine.Where(x => x.RunType == TextRunType.Text).Cast<MGTextRunText>()
                .Select(x => MeasureRunText(Measurer, x, x.Text)).ToList();

            // The hanging spaces are the last characters of the line's last text runs: their width is taken out, their height kept.
            var HangingLeft = HangingSpaceCount;
            for (var i = TextRunSizes.Count - 1; i >= 0 && HangingLeft > 0; i--)
            {
                var HangingRun = CurrentLine.Where(x => x.RunType == TextRunType.Text).Cast<MGTextRunText>().ElementAt(i);
                var Trimmed = Math.Min(HangingLeft, HangingRun.Text.Length);
                TextRunSizes[i] = new Vector2(Measurer.MeasureText(HangingRun.Text.Substring(0, HangingRun.Text.Length - Trimmed), HangingRun.Settings.IsBold, HangingRun.Settings.IsItalic).X, TextRunSizes[i].Y);
                HangingLeft -= Trimmed;
            }
            var ImageRunSizes = CurrentLine.Where(x => x.RunType == TextRunType.Image).Cast<MGTextRunImage>()
                .Select(x => new Vector2(x.TargetWidth, x.TargetHeight)).ToList();

            var LineWidth = TextRunSizes.Sum(x => x.X) + ImageRunSizes.Sum(x => x.X);
            var LineTextHeight = TextRunSizes.DefaultIfEmpty(Vector2.Zero).Max(x => x.Y);
            var LineImageHeight = ImageRunSizes.DefaultIfEmpty(Vector2.Zero).Max(x => x.Y);
            var LineTotalHeight = GeneralUtils.Max(MinLineHeight, LineTextHeight, LineImageHeight);

            Line = new(CurrentLine, LineWidth, LineTextHeight, LineImageHeight, LineTotalHeight, LineNumber, EndsInLinebreakCharacter, CurrentIndicesMap);
            LineNumber++;
            CurrentLine.Clear();
            CurrentIndicesMap.Clear();
            CurrentX = 0;
            CommittedRunsWidth = 0;
            HangingSpaceCount = 0;

            var IsIgnoreable = IgnoreEmptySpaceLines && PreviousLine != null && !PreviousLine.EndsInLinebreakCharacter &&
                               Line.Runs.Count == 1 && Line.Runs.First() is MGTextRunText { IsBlock: false } TextRun && TextRun.Text == " ";
            PreviousLine = Line;
            return !IsIgnoreable;
        }

        MGTextLine Line;
        WrappableRunGroup Group = new(WordDelimiters, Runs);

        while (Group.RemainingRuns.Any())
        {
            WrappableRun Run = Group.RemainingRuns.First();
            Group.RemainingRuns.RemoveAt(0);

            if (Run.IsLineBreak && Run.OriginalRun is MGTextRunLineBreak LineBreakRun)
            {
                if (!CurrentLine.Any())
                {
                    CurrentLine.Add(new MGTextRunText("", new MGTextRunConfig(false), null, null));
                }

                if (FlushLine(out Line, true, LineBreakRun.LineBreakCharacterCount))
                {
                    yield return Line;
                }
            }
            else if (Run.IsImage && Run.OriginalRun is MGTextRunImage ImageRun)
            {
                if (!WrapText || MaxLineWidth == double.MaxValue || MaxLineWidth >= 100000)
                {
                    CurrentLine.Add(ImageRun);
                }
                else
                {
                    var ImgWidth = ImageRun.TargetWidth;
                    if (CurrentLine.Any() && (HangingSpaceCount > 0 || CommittedRunsWidth + ImgWidth > MaxLineWidth) && FlushLine(out Line, false))
                    {
                        yield return Line;
                    }

                    CurrentLine.Add(ImageRun);
                    CurrentX += ImgWidth;
                    CommittedRunsWidth += ImgWidth;
                }
            }
            else if (Run.IsText && Run.OriginalRun is MGTextRunText TextRun)
            {
                if (!WrapText || MaxLineWidth == double.MaxValue || MaxLineWidth >= 100000)
                {
                    string Text = Run.GetAllRemainingText();
                    CurrentLine.Add(Run.AsTextRun(Text));
                    CommittedRunsWidth += MeasureRunText(Measurer, TextRun, Text).X;
                    foreach (var c in Text)
                    {
                        CurrentIndicesMap.Add(CurrentIndexInOriginalText);
                        CurrentIndexInOriginalText++;
                    }
                }
                else
                {
                    StringBuilder UnwrappedText = new();
                    var IsBlockInLine = false; // The block is in UnwrappedText, which may stay empty
                    while (Run.RemainingWords.Any())
                    {
                        WrappableRunWord Current = Run.RemainingWords[0];

                        List<WrappableRunWord> CurrentAndNext = Current.GetNextWords(true).ToList();

                        //  Measure the next chunk to calculate word-wrapping on
                        //  This may be several consecutive items.
                        //  EX: "Hello[b]World" results in 2 runs: Run1="Hello", Run2="World" but there is no word delimiter (space) between them so it's a single word "HelloWorld"
                        var Measurements = CurrentAndNext.Select(Word => Word.Measure(Measurer)).ToList();
                        var CurrentWidth = Measurements[0].X;
                        var TotalWidth = Measurements.Sum(x => x.X);

                        // IDEMPOTENT WRAPPING DECISION
                        // We project the line width using the same whole-string-per-run measurement that
                        // FlushLine uses to compute LineWidth.  This ensures ParseLines(W') behaves
                        // identically to ParseLines(W) when W' = Max(LineWidth) of the previous pass.
                        //
                        // For intra-run candidates (all words belong to the current run) we measure
                        // UnwrappedText + candidate words as a single string — exactly what FlushLine
                        // would measure after the commit.
                        // For cross-run HasNext candidates (words from two adjacent runs with no
                        // delimiter between them) we sum per-run whole-string widths, again matching
                        // FlushLine's per-run accumulation.
                        float ProjectedWidth;
                        if (CurrentAndNext.All(w => w.Run == Run))
                        {
                            // Intra-run: whole-string measurement eliminates kerning divergence
                            var Candidate = UnwrappedText.ToString() + string.Concat(CurrentAndNext.Select(w => w.Text));
                            ProjectedWidth = CommittedRunsWidth
                                             + MeasureRunText(Measurer, TextRun, Candidate).X;
                        }
                        else
                        {
                            // Cross-run HasNext: sum per-run whole-string widths
                            var IsFirstGroup = true;
                            ProjectedWidth = CommittedRunsWidth;
                            foreach (IGrouping<WrappableRun, WrappableRunWord> G in CurrentAndNext.GroupBy(w => w.Run))
                            {
                                var GroupText = (IsFirstGroup ? UnwrappedText.ToString() : "")
                                                + string.Concat(G.Select(w => w.Text));
                                ProjectedWidth += MeasureRunText(Measurer, (MGTextRunText)G.Key.OriginalRun, GroupText).X;
                                IsFirstGroup = false;
                            }
                        }

                        if (HangingSpaceCount == 0 && ProjectedWidth <= MaxLineWidth)
                        {
                            UnwrappedText.Append(Current.Text);
                            foreach (char c in Current.Text)
                            {
                                CurrentIndicesMap.Add(CurrentIndexInOriginalText);
                                CurrentIndexInOriginalText++;
                            }
                            CurrentX += CurrentWidth;
                            IsBlockInLine = Run.IsBlock;

                            Run.RemainingWords.RemoveAt(0);
                        }
                        else if (Current.Text == " " && !Run.IsBlock && (HangingSpaceCount > 0 || LineHasContent(UnwrappedText)))
                        {
                            // A space at a soft wrap hangs at the end of the line (ADR-0051)
                            UnwrappedText.Append(Current.Text);
                            CurrentIndicesMap.Add(CurrentIndexInOriginalText);
                            CurrentIndexInOriginalText++;
                            HangingSpaceCount++;

                            Run.RemainingWords.RemoveAt(0);
                        }
                        else
                        {
                            if (UnwrappedText.ToString().Length > 0)
                            {
                                MGTextRun NewRun = Run.AsTextRun(UnwrappedText.ToString());
                                CurrentLine.Add(NewRun);
                            }

                            if (CurrentLine.Any() && FlushLine(out Line, false))
                            {
                                yield return Line;
                            }

                            UnwrappedText.Clear();

                            if (TotalWidth <= MaxLineWidth)
                            {
                                UnwrappedText.Append(Current.Text);
                                foreach (char c in Current.Text)
                                {
                                    CurrentIndicesMap.Add(CurrentIndexInOriginalText);
                                    CurrentIndexInOriginalText++;
                                }
                                CurrentX += CurrentWidth;
                                IsBlockInLine = Run.IsBlock;

                                Run.RemainingWords.RemoveAt(0);
                            }
                            else
                            {
                                //  This chunk of text is wider than an entire line, so it must be split up into several pieces
                                double MaxLineSuffixWidth = string.IsNullOrEmpty(MultiLineWordSuffix) ? 0 :
                                    CurrentAndNext.Where(x => !x.Run.IsBlock).Select(x => Measurer.MeasureText(MultiLineWordSuffix, x.IsBold, x.IsItalic).X).DefaultIfEmpty(0).Max();
                                if (MaxLineSuffixWidth >= MaxLineWidth)
                                {
                                    if (CurrentLine.Any() && FlushLine(out Line, false))
                                    {
                                        yield return Line;
                                    }

                                    yield break;

                                    //string ErrorMsg = $"{nameof(MGTextLine)}.{nameof(ParseLines)} could not be evaluated because zero characters could fit on an entire line. " +
                                    //    $"{nameof(MultiLineWordSuffix)}='{MultiLineWordSuffix}'";
                                    //throw new InvalidOperationException(ErrorMsg);
                                }

                                foreach (IGrouping<WrappableRun, WrappableRunWord> WordsByRun in CurrentAndNext.GroupBy(x => x.Run))
                                {
                                    if (WordsByRun.Key.IsBlock)
                                    {
                                        //  A block is never broken (ADR-0061). It takes with it every word that touches it after, when a line holds them all: its punctuation stays beside it.
                                        List<WrappableRunWord> Rest = CurrentAndNext.SkipWhile(x => x.Run != WordsByRun.Key).ToList();
                                        var RestWidth = Rest.Sum(x => x.Measure(Measurer).X);
                                        var TakesTheRest = RestWidth <= MaxLineWidth;
                                        if (CurrentLine.Any() && CurrentX + (TakesTheRest ? RestWidth : Rest[0].Measure(Measurer).X) > MaxLineWidth && FlushLine(out Line, false))
                                        {
                                            yield return Line;
                                        }

                                        foreach (WrappableRunWord Word in TakesTheRest ? Rest : Rest.Take(1))
                                        {
                                            CurrentLine.Add(Word.Run.AsTextRun(Word.Text));
                                            foreach (char c in Word.Text)
                                            {
                                                CurrentIndicesMap.Add(CurrentIndexInOriginalText);
                                                CurrentIndexInOriginalText++;
                                            }
                                            CurrentX += Word.Measure(Measurer).X;
                                        }

                                        if (TakesTheRest)
                                        {
                                            break;
                                        }

                                        continue;
                                    }

                                    foreach (WrappableRunWord Word in WordsByRun)
                                    {
                                        var WordSize = Measurer.MeasureText(Word.Text, Word.IsBold, Word.IsItalic);
                                        //  No hyphen is put beside a block: a word that ends at one needs no room for it
                                        var EndsAtBlock = Word.HasNext && Word.GetNextWord().Run.IsBlock;
                                        if (CurrentX + WordSize.X + (EndsAtBlock ? 0 : MaxLineSuffixWidth) <= MaxLineWidth)
                                        {
                                            UnwrappedText.Append(Word.Text);
                                            foreach (char c in Word.Text)
                                            {
                                                CurrentIndicesMap.Add(CurrentIndexInOriginalText);
                                                CurrentIndexInOriginalText++;
                                            }
                                            CurrentX += WordSize.X;
                                        }
                                        else
                                        {
                                            for (var CharIndex = 0; CharIndex < Word.Text.Length; CharIndex++)
                                            {
                                                char CurrentChar = Word.Text[CharIndex];
                                                var CharacterWidth = Measurer.MeasureText(CurrentChar.ToString(), Word.IsBold, Word.IsItalic).X;
                                                var FitsOnCurrentLine = (CurrentLine.Count == 0 && UnwrappedText.Length == 0) || // Ensure we at least have 1 character per line to avoid infinite loop
                                                                        (CurrentX + CharacterWidth + MaxLineSuffixWidth <= MaxLineWidth);

                                                if (FitsOnCurrentLine)
                                                {
                                                    UnwrappedText.Append(CurrentChar);
                                                    CurrentIndicesMap.Add(CurrentIndexInOriginalText);
                                                    CurrentIndexInOriginalText++;
                                                    CurrentX += CharacterWidth;
                                                }
                                                else
                                                {
                                                    //  Nothing of the word follows a block on its line: no hyphen either, which would read as a sign beside a number
                                                    if (UnwrappedText.Length > 0 || CurrentLine[^1] is not MGTextRunText { IsBlock: true })
                                                    {
                                                        if (!string.IsNullOrEmpty(MultiLineWordSuffix))
                                                        {
                                                            UnwrappedText.Append(MultiLineWordSuffix);
                                                            foreach (var c in MultiLineWordSuffix)
                                                            {
                                                                CurrentIndicesMap.Add(CurrentIndexInOriginalText);
                                                            }
                                                        }

                                                        CurrentLine.Add(WordsByRun.Key.AsTextRun(UnwrappedText.ToString()));
                                                    }

                                                    if (FlushLine(out Line, false))
                                                    {
                                                        yield return Line;
                                                    }

                                                    UnwrappedText.Clear();
                                                    CharIndex--;
                                                }
                                            }
                                        }
                                    }

                                    if (UnwrappedText.Length > 0)
                                    {
                                        CurrentLine.Add(WordsByRun.Key.AsTextRun(UnwrappedText.ToString()));
                                        UnwrappedText.Clear();
                                    }
                                }

                                foreach (WrappableRunWord Word in CurrentAndNext)
                                {
                                    Word.Run.RemainingWords.Remove(Word);
                                }

                                if (CurrentAndNext.Any(x => x.Run.IsBlock))
                                {
                                    //  What follows is placed after the block, which may overflow. Without a block, the width of the last piece is not counted, as it never was.
                                    CommittedRunsWidth = CurrentX;
                                }
                            }
                        }
                    }

                    if (UnwrappedText.Length > 0 || IsBlockInLine)
                    {
                        var CommittedText = UnwrappedText.ToString();
                        CurrentLine.Add(Run.AsTextRun(CommittedText));
                        CommittedRunsWidth += MeasureRunText(Measurer, TextRun, CommittedText).X;
                    }
                }
            }
            else
            {
                throw new NotImplementedException($"Unrecognized {nameof(TextRunType)}: {Run.RunType}");
            }
        }

        if (!CurrentLine.Any())
        {
            CurrentLine.Add(new MGTextRunText("", new MGTextRunConfig(false), null, null));
        }

        if (FlushLine(out Line, false))
        {
            yield return Line;
        }
    }
}