using Microsoft.Xna.Framework;
using MGUI.Shared.Helpers;

namespace MGUI.Core.UI.Text;

public class MGTextCaret
{
    public MGTextBox TextBox { get; }
    private MGTextBlock TextBlockElement { get; }
    private TextRenderInfo TextRenderInfo => TextBox.TextRenderInfo;

    internal record struct CaretPosition(int LineIndex, int IndexInOriginalText, int IndexInParsedText, Rectangle Bounds)
    {
        public DateTime InitialShowTime { get; init; } = DateTime.Now;
        /// <summary>The caret was put after a character, as at the end of a line, and not before one.</summary>
        public bool IsAfterCharacter { get; init; }
        public CaretPosition Translate(Point Offset) => this with { Bounds = Bounds.GetTranslated(Offset) };
    }

    private CaretPosition? _Position;
    internal CaretPosition? Position
    {
        get => _Position;
        set
        {
            _Position = value;
            //Debug.WriteLine($"{nameof(MGTextCaret)}: Position={(Position == null ? "null" : $"({Position.Value.IndexInOriginalText}|{Position.Value.IndexInParsedText})")}");
        }
    }
    public bool HasPosition => Position.HasValue;

    public Color Color { get; set; }

    /// <summary>The <see cref="Position"/> cycles between showing the cursor for this amount of time, then hiding the cursor for this amount of time. Repeat.</summary>
    public TimeSpan BlinkRate { get; set; } = TimeSpan.FromSeconds(0.5);

    /// <summary>When true, the caret is still drawn while <see cref="TextBox"/> does not own keyboard focus, steadily
    /// (no blink: a blinking unfocused caret would read as an active one). Default <see langword="false"/>, so every
    /// existing text box keeps drawing the caret only while focused, exactly as before this property existed.</summary>
    public bool ShowWhenUnfocused { get; set; }

    private bool HasKeyboardFocus => TextBox.GetDesktop().FocusedKeyboardHandler == TextBox;

    /// <summary>How long the caret has been at its current position, which is what the blink gate counts. Zero without a position.</summary>
    private double SecondsShown => HasPosition ? DateTime.Now.Subtract(Position.Value.InitialShowTime).TotalSeconds : 0;

    /// <summary>True when the caret is currently being drawn: computed by the same <see cref="ShouldDrawCaret"/> decision
    /// <see cref="Draw"/> itself uses, so a caller (or a headless test, which cannot inspect pixels) can ask whether the
    /// caret is visible right now.</summary>
    public bool IsCurrentlyVisible => ShouldDrawCaret(HasPosition, HasKeyboardFocus, ShowWhenUnfocused, SecondsShown, BlinkRate);

    internal MGTextCaret(MGTextBox TextBox, MGTextBlock TextBlockElement)
    {
        this.TextBox = TextBox;
        this.TextBlockElement = TextBlockElement;

        Color = TextBox.GetTheme().TextBlockFallbackForeground.GetValue(true).NormalValue;
        Position = null;

    }

    public override string ToString() => $"{Position}";

    #region Navigation
    /// <summary>Moves the caret position to the given side of the given <paramref name="CharIndex"/>.<br/>
    /// If no character was found at the index, continually navigates left until finding one.</summary>
    /// <param name="CharIndex">The index in the original text, before it was parsed into <see cref="MGTextLine"/>s.</param>
    public bool MoveToOriginalCharacterIndexOrLeft(int CharIndex, bool LeftSide)
    {
        //Debug.WriteLine($"{nameof(MGTextCaret)}: Move to original index or left: {CharIndex} (Left={LeftSide})");
        var FirstIndex = TextRenderInfo.GetFirstChar().IndexInOriginalText;
        var CurrentIndex = CharIndex;

        while (true)
        {
            if (TextRenderInfo.TryGetCharAtOriginalIndex(CurrentIndex, out var CharInfo))
            {
                return MoveToCharacter(CharInfo, CurrentIndex == CharIndex ? LeftSide : false);
            }
            else
            {
                CurrentIndex--;
                if (CurrentIndex < FirstIndex)
                {
                    return false;
                }
            }
        }
    }

    /// <summary>Moves the caret position to the given side of the given <paramref name="CharIndex"/>.<br/>
    /// If no character was found at the index, continually navigates right until finding one.</summary>
    /// <param name="CharIndex">The index in the original text, before it was parsed into <see cref="MGTextLine"/>s.</param>
    public bool MoveToOriginalCharacterIndexOrRight(int CharIndex, bool LeftSide)
    {
        //Debug.WriteLine($"{nameof(MGTextCaret)}: Move to original index or right: {CharIndex} (Left={LeftSide})");
        var LastIndex = TextRenderInfo.GetLastChar().IndexInOriginalText;
        var CurrentIndex = CharIndex;

        while (true)
        {
            if (TextRenderInfo.TryGetCharAtOriginalIndex(CurrentIndex, out var CharInfo))
            {
                return MoveToCharacter(CharInfo, CurrentIndex == CharIndex ? LeftSide : true);
            }
            else
            {
                CurrentIndex++;
                if (CurrentIndex > LastIndex)
                {
                    return false;
                }
            }
        }
    }

    /// <summary>Moves the caret position to the given side of the given <paramref name="CharIndex"/>.<br/>
    /// If no character was found at the index, navigates to the end of the text.</summary>
    /// <param name="CharIndex">The index in the original text, before it was parsed into <see cref="MGTextLine"/>s.</param>
    public bool MoveToOriginalCharacterIndexOrEnd(int CharIndex, bool LeftSide)
    {
        //Debug.WriteLine($"{nameof(MGTextCaret)}: Move to original index or end: {CharIndex} (Left={LeftSide})");
        if (TextRenderInfo.TryGetCharAtOriginalIndex(CharIndex, out var CharInfo))
        {
            return MoveToCharacter(CharInfo, LeftSide);
        }
        else
        {
            return MoveToEndOfLine(TextRenderInfo.LastLine);
        }
    }

    /// <summary>Moves the caret position to the given side of the given <paramref name="CharIndex"/>.<br/>
    /// If no character was found at the index, continually navigates left until finding one.</summary>
    /// <param name="CharIndex">The index in the parsed text (after it was converted into <see cref="MGTextLine"/>s)</param>
    public bool MoveToParsedCharacterIndexOrLeft(int CharIndex, bool LeftSide)
    {
        //Debug.WriteLine($"{nameof(MGTextCaret)}: Move to parsed index or left: {CharIndex} (Left={LeftSide})");
        var FirstIndex = TextRenderInfo.GetFirstChar().IndexInParsedText;
        var CurrentIndex = CharIndex;

        while (true)
        {
            if (TextRenderInfo.TryGetCharAtParsedIndex(CurrentIndex, out var CharInfo))
            {
                return MoveToCharacter(CharInfo, CurrentIndex == CharIndex ? LeftSide : false);
            }
            else
            {
                CurrentIndex--;
                if (CurrentIndex < FirstIndex)
                {
                    return false;
                }
            }
        }
    }

    /// <summary>Moves the caret position to the given side of the given <paramref name="CharIndex"/>.<br/>
    /// If no character was found at the index, continually navigates right until finding one.</summary>
    /// <param name="CharIndex">The index in the parsed text (after it was converted into <see cref="MGTextLine"/>s)</param>
    public bool MoveToParsedCharacterIndexOrRight(int CharIndex, bool LeftSide)
    {
        //Debug.WriteLine($"{nameof(MGTextCaret)}: Move to parsed index or right: {CharIndex} (Left={LeftSide})");
        var LastIndex = TextRenderInfo.GetLastChar().IndexInParsedText;
        var CurrentIndex = CharIndex;

        while (true)
        {
            if (TextRenderInfo.TryGetCharAtParsedIndex(CurrentIndex, out var CharInfo))
            {
                return MoveToCharacter(CharInfo, CurrentIndex == CharIndex ? LeftSide : true);
            }
            else
            {
                CurrentIndex++;
                if (CurrentIndex > LastIndex)
                {
                    return false;
                }
            }
        }
    }

    /// <summary>Moves the caret position to the given side of the given <paramref name="CharIndex"/>.<br/>
    /// If no character was found at the index, navigates to the end of the text.</summary>
    /// <param name="CharIndex">The index in the parsed text (after it was converted into <see cref="MGTextLine"/>s)</param>
    public bool MoveToParsedCharacterIndexOrEnd(int CharIndex, bool LeftSide)
    {
        //Debug.WriteLine($"{nameof(MGTextCaret)}: Move to parsed index or end: {CharIndex} (Left={LeftSide})");
        if (TextRenderInfo.TryGetCharAtParsedIndex(CharIndex, out var CharInfo))
        {
            return MoveToCharacter(CharInfo, LeftSide);
        }
        else
        {
            return MoveToEndOfLine(TextRenderInfo.LastLine);
        }
    }

    public bool MoveToApproximateScreenPosition(Vector2 ScreenPosition)
    {
        //Debug.WriteLine($"{nameof(MGTextCaret)}: Move to screen position: {ScreenPosition}");
        if (TextRenderInfo.TryGetCharAtScreenPosition(ScreenPosition, out var CharInfo))
        {
            //  The right half of a character is its right edge, unless the line has no text (the single character of an empty line is a placeholder): the line says so itself.
            var IsLeftEdge = ScreenPosition.X <= CharInfo.CenterX || !CharInfo.Line.HasCharacters || !CharInfo.Line.HasSource;
            if (!IsLeftEdge)
            {
                IsLeftEdge = CharInfo.Line.HasOnlyEmptyText;
            }

            return MoveToCharacter(CharInfo, IsLeftEdge);
        }
        else
        {
            return false;
        }
    }

    internal bool MoveToCharacter(CharRenderInfo CharInfo, bool LeftSide)
    {
        if (LeftSide)
        {
            //Debug.WriteLine($"{nameof(MGTextCaret)}: Move to left side of ({CharInfo.IndexInOriginalText}|{CharInfo.IndexInParsedText})");
            var Bounds = GetBounds(CharInfo, true);
            Position = new(CharInfo.Line.LineIndex, CharInfo.IndexInOriginalText, CharInfo.IndexInParsedText, Bounds);
            return true;
        }
        else
        {
            //Debug.WriteLine($"{nameof(MGTextCaret)}: Move to right side of ({CharInfo.IndexInOriginalText}|{CharInfo.IndexInParsedText})");
            var Bounds = GetBounds(CharInfo, false);
            Position = new CaretPosition(CharInfo.Line.LineIndex, CharInfo.IndexInOriginalText + 1, CharInfo.IndexInParsedText + 1, Bounds) { IsAfterCharacter = true };
            return true;
        }
    }

    public bool MoveLeft(int Amount)
    {
        if (!HasPosition)
        {
            return false;
        }

        var DesiredIndex = Position.Value.IndexInParsedText - Amount;
        if (TextRenderInfo.TryGetCharAtParsedIndex(DesiredIndex, out var CharInfo))
        {
            return MoveToCharacter(CharInfo, true);
        }
        else
        {
            CharInfo = TextRenderInfo.GetFirstChar();
            return MoveToCharacter(CharInfo, true);
        }
    }

    public bool MoveRight(int Amount)
    {
        if (!HasPosition)
        {
            return false;
        }

        var DesiredIndex = Position.Value.IndexInParsedText + Amount - 1;
        if (TextRenderInfo.TryGetCharAtParsedIndex(DesiredIndex, out var CharInfo))
        {
            return MoveToCharacter(CharInfo, false);
        }
        else
        {
            CharInfo = TextRenderInfo.GetLastChar();
            return MoveToCharacter(CharInfo, false);
        }
    }

    public bool MoveUp(int Amount)
    {
        if (!HasPosition)
        {
            return false;
        }

        if (Position.Value.LineIndex <= 0)
        {
            return MoveToStartOfCurrentLine();
        }
        else
        {
            float LineHeight = Position.Value.Bounds.Height;
            var CurrentScreenPosition = Position.Value.Bounds.TopLeft().ToVector2() + new Vector2(0, LineHeight / 2);
            var DesiredScreenPosition = CurrentScreenPosition - new Vector2(0, LineHeight) * Amount;
            return MoveToApproximateScreenPosition(DesiredScreenPosition);
        }
    }

    public bool MoveDown(int Amount)
    {
        if (!HasPosition)
        {
            return false;
        }

        if (Position.Value.LineIndex >= TextRenderInfo.Lines.Max(x => x.LineIndex))
        {
            return MoveToEndOfCurrentLine();
        }
        else
        {
            float LineHeight = Position.Value.Bounds.Height;
            var CurrentScreenPosition = Position.Value.Bounds.TopLeft().ToVector2() + new Vector2(0, LineHeight / 2);
            var DesiredScreenPosition = CurrentScreenPosition + new Vector2(0, LineHeight) * Amount;
            return MoveToApproximateScreenPosition(DesiredScreenPosition);
        }
    }

    public bool MoveToStartOfCurrentLine()
    {
        if (!HasPosition)
        {
            return false;
        }

        var Line = TextRenderInfo.Lines.FirstOrDefault(x => x.LineIndex == Position.Value.LineIndex);
        return MoveToStartOfLine(Line);
    }

    internal bool MoveToStartOfLine(LineRenderInfo Line)
    {
        if (Line == null)
        {
            return false;
        }

        var First = Line.Characters.First();
        return MoveToCharacter(First, true);
    }

    public bool MoveToEndOfCurrentLine()
    {
        if (!HasPosition)
        {
            return false;
        }

        var Line = TextRenderInfo.Lines.FirstOrDefault(x => x.LineIndex == Position.Value.LineIndex);
        return MoveToEndOfLine(Line);
    }

    /// <summary>Takes the bounds of the caret again from the lines as they are now. The caret stays at the same index: the lines
    /// can still be those of the former text, when no layout followed its change yet, and what watches the index (undo, a view
    /// that follows the caret) must not see it move. An index past the text is drawn at its end. The blink is not restarted.</summary>
    internal void PlaceAgain()
    {
        if (!HasPosition)
        {
            return;
        }

        var Previous = Position.Value;
        var Index = Previous.IndexInOriginalText;

        //  The end of a wrapped line and the start of the next one have the same index. A caret that was put before a character
        //  follows it; one that was put after a character stays after it. An empty line has no end to stay at.
        var HasNext = TextRenderInfo.TryGetCharAtOriginalIndex(Index, out var CharInfo);
        var IsAfter = false;
        if (!HasNext || (Previous.IsAfterCharacter && CharInfo.Line.LineIndex != Previous.LineIndex))
        {
            if (TextRenderInfo.TryGetCharAtOriginalIndex(Index - 1, out var Before) && (!HasNext || !Before.Line.HasOnlyEmptyText))
            {
                CharInfo = Before;
                IsAfter = true;
            }
            else if (!HasNext)
            {
                var LastLine = TextRenderInfo.LastLine;
                if (LastLine == null || !LastLine.HasCharacters)
                {
                    return;
                }

                CharInfo = LastLine.LastCharacter;
                IsAfter = true;
            }
        }

        //  The parsed index does not count the line breaks, and the arrows start from it: it is taken again with the place.
        var IndexInParsedText = IsAfter ? CharInfo.IndexInParsedText + 1 : CharInfo.IndexInParsedText;
        Position = Previous with { LineIndex = CharInfo.Line.LineIndex, IndexInParsedText = IndexInParsedText, Bounds = GetBounds(CharInfo, !IsAfter) };
    }

    /// <summary>Where the caret is drawn, on the given side of the given character.</summary>
    private Rectangle GetBounds(CharRenderInfo CharInfo, bool LeftSide)
        => LeftSide
            ? new((int)CharInfo.MinX, (int)CharInfo.Line.MinY, (int)CharInfo.Width, (int)CharInfo.Line.Height)
            : new((int)CharInfo.MaxX, (int)CharInfo.Line.MinY, (int)TextRenderInfo.DefaultCharacterWidth, (int)CharInfo.Line.Height);

    internal bool MoveToEndOfLine(LineRenderInfo Line)
    {
        if (Line == null || !Line.Characters.Any())
        {
            return false;
        }

        var Last = Line.LastCharacter;
        return MoveToCharacter(Last, false);
    }
    #endregion Navigation

    /// <summary>The pure draw decision, shared by <see cref="Draw"/> and <see cref="IsCurrentlyVisible"/> so the
    /// focus/blink rule exists in exactly one place:<br/>
    /// 1. No position: never drawn.<br/>
    /// 2. With keyboard focus: the blink gate, exactly as before this method existed. A non-positive
    /// <paramref name="blinkRate"/> cannot divide by zero, so it is treated as "always shown".<br/>
    /// 3. Without focus and <paramref name="showWhenUnfocused"/> is false: not drawn (today's behaviour).<br/>
    /// 4. Without focus and <paramref name="showWhenUnfocused"/> is true: drawn, steadily, without blinking.</summary>
    internal static bool ShouldDrawCaret(bool hasPosition, bool hasKeyboardFocus, bool showWhenUnfocused, double secondsShown, TimeSpan blinkRate)
    {
        if (!hasPosition)
        {
            return false;
        }

        if (hasKeyboardFocus)
        {
            if (blinkRate.TotalSeconds <= 0)
            {
                return true;
            }

            return (int)(secondsShown / blinkRate.TotalSeconds) % 2 == 0;
        }

        return showWhenUnfocused;
    }

    internal void Draw(ElementDrawArgs DA, Rectangle LayoutBounds)
    {
        if (IsCurrentlyVisible)
        {
            switch (TextBox.TextEntryMode)
            {
                case TextEntryMode.Insert:
                    float CursorPaddingY = 2;
                    Vector2 CursorPadding = new(0, CursorPaddingY);
                    var PaddedTop = Position.Value.Bounds.TopLeft().ToVector2() - CursorPadding;
                    var PaddedBottom = Position.Value.Bounds.BottomLeft().ToVector2() + CursorPadding;
                    float CursorThickness = 1;
                    DA.DT.StrokeLineSegment(DA.Offset.ToVector2(), PaddedTop, PaddedBottom, Color * DA.Opacity, CursorThickness);
                    break;
                case TextEntryMode.Overwrite:
                    DA.DT.FillRectangle(DA.Offset.ToVector2(), Position.Value.Bounds, Color.Orange * 0.35f * DA.Opacity);
                    break;
                default: throw new NotImplementedException($"Unrecognized {nameof(TextEntryMode)}: {TextBox.TextEntryMode}");
            }
        }
    }
}