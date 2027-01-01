namespace MGUI.Core.UI.Text;

/// <summary>The helpers shared by <see cref="PlainTextLayout"/>, <see cref="FormattedTextLayout"/> and <see cref="FormattedTextRuns"/>.</summary>
internal static class TextLayoutSharing
{
    /// <summary>The characters a line can be wrapped at.</summary>
    internal static bool IsDelimiter(char Value) => Value == ' ' || Value == '-';

    /// <summary>The length of the word that starts at <paramref name="Position"/>; a delimiter is a word of one character.</summary>
    internal static int GetWordLength(ReadOnlySpan<char> Run, int Position)
    {
        if (IsDelimiter(Run[Position]))
        {
            return 1;
        }

        var End = Position + 1;
        while (End < Run.Length && !IsDelimiter(Run[End]))
        {
            End++;
        }

        return End - Position;
    }

    /// <summary>The next capacity of a growing buffer: <paramref name="Current"/>, at least 16, doubled until it holds <paramref name="Needed"/>.</summary>
    internal static int GrownLength(int Current, int Needed)
    {
        var Length = Math.Max(Current, 16);
        while (Length < Needed)
        {
            Length *= 2;
        }

        return Length;
    }

    /// <summary>Adds the original index of each character of a piece. The suffix that wrapping inserted is not in the text and takes the
    /// index that follows the piece, so the indices of a piece are consecutive.</summary>
    internal static void AppendPieceIndices(List<int> Destination, int OriginalStart, int Length)
    {
        for (var k = 0; k < Length; k++)
        {
            Destination.Add(OriginalStart + k);
        }
    }

    /// <summary>Adds the original indices that close a line: those of its line break, or its end when it holds no character.</summary>
    internal static void AppendLineEndIndices(List<int> Destination, bool HasCharacters, bool EndsInLinebreak, int LineBreakCharacterCount, int OriginalEnd)
    {
        if (EndsInLinebreak)
        {
            for (var i = 0; i < LineBreakCharacterCount; i++)
            {
                Destination.Add(OriginalEnd + i);
            }
        }
        else if (!HasCharacters)
        {
            Destination.Add(OriginalEnd);
        }
    }
}
