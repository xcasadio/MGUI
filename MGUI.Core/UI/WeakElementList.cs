namespace MGUI.Core.UI;

/// <summary>The elements that follow a longer-lived object (their window, a resource scope), in the order they were added, without being kept alive by it (ADR-0050).<para/>
/// A <c>foreach</c> allocates nothing and visits the elements that were present when it started, even if elements are added, or another <c>foreach</c> runs, in its body.
/// The entries of collected elements are dropped by the next <c>foreach</c>, or by <see cref="Add"/> each time the list has doubled, so they never outnumber the others for long.<para/>
/// Not thread-safe: like the tree of elements, it belongs to the UI thread.</summary>
internal sealed class WeakElementList<T>
    where T : class
{
    private const int MinimumCompactionCount = 32;

    private readonly List<WeakReference<T>> Entries = new();
    private int NextCompactionCount = MinimumCompactionCount;
    private int ActiveEnumerators;
    private bool HasCollectedEntries;

    /// <summary>The number of entries, collected elements included.</summary>
    internal int EntryCount => Entries.Count;

    public void Add(T Item)
    {
        if (Entries.Count >= NextCompactionCount && ActiveEnumerators == 0)
        {
            Compact();
        }

        Entries.Add(new(Item));
    }

    private void Compact()
    {
        var LiveCount = 0;
        for (var i = 0; i < Entries.Count; i++)
        {
            var Entry = Entries[i];
            if (Entry.TryGetTarget(out _))
            {
                Entries[LiveCount++] = Entry;
            }
        }

        Entries.RemoveRange(LiveCount, Entries.Count - LiveCount);
        HasCollectedEntries = false;
        NextCompactionCount = Math.Max(MinimumCompactionCount, LiveCount * 2);
    }

    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator : IDisposable
    {
        private readonly WeakElementList<T> List;
        private readonly int Count;
        private int Index;
        private T Item;

        internal Enumerator(WeakElementList<T> List)
        {
            this.List = List;
            Count = List.Entries.Count;
            Index = 0;
            Item = null;
            //  The entries keep their index while an enumeration is in progress.
            List.ActiveEnumerators++;
        }

        public readonly T Current => Item;

        public bool MoveNext()
        {
            while (Index < Count)
            {
                if (List.Entries[Index++].TryGetTarget(out Item))
                {
                    return true;
                }

                List.HasCollectedEntries = true;
            }

            return false;
        }

        public readonly void Dispose()
        {
            if (--List.ActiveEnumerators == 0 && List.HasCollectedEntries)
            {
                List.Compact();
            }
        }
    }
}
