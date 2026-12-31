namespace MGUI.Core.UI.Text;

/// <summary>Finds the end of a <c>[block=n]text[/block]</c> (MGUI ADR-0061), for both readers of a formatted text: the text between the two tags is not read as markup, so no other tag needs this.</summary>
internal static class FormattedTextBlockTag
{
    private const string TypeName = "block";

    /// <summary>Looks for the first closing tag from <paramref name="Start"/>, the character after the opening tag. An escaped <c>[</c> does not open it, and a line break ends the search:
    /// a block holds none.</summary>
    /// <param name="ContentEnd">The index of the <c>[</c> of the closing tag. When there is none, where the search stopped: no block that opens before that index is closed either,
    /// so a reader does not search the same characters twice.</param>
    /// <param name="After">The index after the closing tag.</param>
    public static bool TryFindClose(ReadOnlySpan<char> Text, int Start, out int ContentEnd, out int After)
    {
        var i = Start;
        while (i < Text.Length)
        {
            var c = Text[i];
            if (c == '\r' || c == '\n')
            {
                break;
            }

            if (c == '\\')
            {
                var End = EndOfBackslashes(Text, i);
                //  An odd number of backslashes before a '[' escapes it
                i = End < Text.Length && Text[End] == '[' && ((End - i) & 1) == 1 ? End + 1 : End;
                continue;
            }

            if (c == '[' && IsCloseTag(Text, i, out After))
            {
                ContentEnd = i;
                return true;
            }

            i++;
        }

        ContentEnd = i;
        After = i;
        return false;
    }

    /// <summary>The next character of the content of a block, escapes read: call it from the start of the content until <paramref name="Position"/> is its end.</summary>
    /// <param name="PendingBackslashes">The literal backslashes left to return before the text goes on at <paramref name="Position"/>. 0 at the start of the content.</param>
    /// <returns>False when the content is over.</returns>
    public static bool TryReadChar(ReadOnlySpan<char> Text, int ContentEnd, ref int Position, ref int PendingBackslashes, out char Value)
    {
        if (PendingBackslashes > 0)
        {
            PendingBackslashes--;
            Value = '\\';
            return true;
        }

        if (Position >= ContentEnd)
        {
            Value = default;
            return false;
        }

        if (Text[Position] != '\\')
        {
            Value = Text[Position++];
            return true;
        }

        var End = EndOfBackslashes(Text, Position);
        var Count = End - Position;
        if (End >= Text.Length || Text[End] != '[')
        {
            Position = End;
            PendingBackslashes = Count - 1;
            Value = '\\';
            return true;
        }

        //  Before a '[', two backslashes are one and an odd one left escapes it: what follows the pairs is the '[' either way, or the closing tag
        Position = End;
        PendingBackslashes = Count / 2;
        return TryReadChar(Text, ContentEnd, ref Position, ref PendingBackslashes, out Value);
    }

    private static int EndOfBackslashes(ReadOnlySpan<char> Text, int Start)
    {
        while (Start < Text.Length && Text[Start] == '\\')
        {
            Start++;
        }

        return Start;
    }

    private static bool IsCloseTag(ReadOnlySpan<char> Text, int Start, out int After)
    {
        After = Start + TypeName.Length + 3;
        if (After > Text.Length || (Text[Start + 1] != '/' && Text[Start + 1] != '\\') || Text[After - 1] != ']')
        {
            return false;
        }

        //  The grammar of tags is ASCII (MGUI ADR-0033)
        for (var i = 0; i < TypeName.Length; i++)
        {
            var c = Text[Start + 2 + i];
            if (c != TypeName[i] && c != TypeName[i] - 'a' + 'A')
            {
                return false;
            }
        }

        return true;
    }
}
