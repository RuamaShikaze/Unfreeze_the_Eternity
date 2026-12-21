using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Unfreeze.Eternity.Cards;

namespace Unfreeze.Eternity.Run
{
    /// <summary>Kind of mutation reported by <see cref="RunDeck.Changed"/>.</summary>
    public enum RunDeckChangeKind
    {
        Added = 0,
        Removed = 1,
        Cleared = 2
    }

    /// <summary>A read-only card/count pair for deck views.</summary>
    public sealed class RunDeckCount
    {
        public RunDeckCount(string actionId, int count)
        {
            if (string.IsNullOrWhiteSpace(actionId))
            {
                throw new ArgumentException("Action id is required.", nameof(actionId));
            }
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Count must be positive.");
            }
            ActionId = actionId;
            Count = count;
        }

        public string ActionId { get; }

        public int Count { get; }
    }

    public sealed class RunDeckChangedEventArgs : EventArgs
    {
        internal RunDeckChangedEventArgs(RunDeckChangeKind kind, string actionId, int amount, int deckSize)
        {
            Kind = kind;
            ActionId = actionId;
            Amount = amount;
            DeckSize = deckSize;
        }

        public RunDeckChangeKind Kind { get; }

        /// <summary>Affected action id; null when the whole deck was cleared.</summary>
        public string ActionId { get; }

        /// <summary>Number of copies added/removed, or the previous size for a clear.</summary>
        public int Amount { get; }

        public int DeckSize { get; }
    }

    /// <summary>
    /// The single run-level deck (the "构筑") that is shared by all scenes and battles of one run.
    /// Cards are stored as ordered individual copies because duplicates are allowed and the battle
    /// layer consumes an ordered draw pile. Add/remove operations are available at any time; a
    /// battle in progress keeps its own action instances and is not changed by later edits.
    /// </summary>
    public sealed class RunDeck
    {
        private readonly List<string> _cards = new List<string>();
        private readonly ReadOnlyCollection<string> _cardsView;

        public RunDeck() : this(Array.Empty<string>())
        {
        }

        public RunDeck(IEnumerable<string> actionIds)
        {
            if (actionIds == null)
            {
                throw new ArgumentNullException(nameof(actionIds));
            }
            _cardsView = _cards.AsReadOnly();
            foreach (string actionId in actionIds)
            {
                EnsureKnownAction(actionId);
                _cards.Add(actionId);
            }
        }

        public event EventHandler<RunDeckChangedEventArgs> Changed;

        public int Count
        {
            get { return _cards.Count; }
        }

        /// <summary>Ordered copy ids. The view is read-only and reflects later mutations.</summary>
        public IReadOnlyList<string> ActionIds
        {
            get { return _cardsView; }
        }

        public void Add(string actionId, int count = 1)
        {
            EnsureKnownAction(actionId);
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Count must be positive.");
            }
            for (int i = 0; i < count; i++)
            {
                _cards.Add(actionId);
            }
            RaiseChanged(RunDeckChangeKind.Added, actionId, count);
        }

        /// <summary>
        /// Removes up to <paramref name="count"/> copies from the end of the pile. Returns false
        /// without changing the deck when fewer copies are present.
        /// </summary>
        public bool TryRemove(string actionId, int count = 1)
        {
            EnsureKnownAction(actionId);
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "Count must be positive.");
            }
            if (CountOf(actionId) < count)
            {
                return false;
            }
            RemoveCopiesFromEnd(actionId, count);
            RaiseChanged(RunDeckChangeKind.Removed, actionId, count);
            return true;
        }

        public int RemoveAll(string actionId)
        {
            EnsureKnownAction(actionId);
            int count = CountOf(actionId);
            if (count == 0)
            {
                return 0;
            }
            RemoveCopiesFromEnd(actionId, count);
            RaiseChanged(RunDeckChangeKind.Removed, actionId, count);
            return count;
        }

        public bool TryRemoveAt(int index)
        {
            if (index < 0 || index >= _cards.Count)
            {
                return false;
            }
            string actionId = _cards[index];
            _cards.RemoveAt(index);
            RaiseChanged(RunDeckChangeKind.Removed, actionId, 1);
            return true;
        }

        public void Clear()
        {
            int count = _cards.Count;
            if (count == 0)
            {
                return;
            }
            _cards.Clear();
            RaiseChanged(RunDeckChangeKind.Cleared, null, count);
        }

        public int CountOf(string actionId)
        {
            if (string.IsNullOrEmpty(actionId))
            {
                return 0;
            }
            int count = 0;
            for (int i = 0; i < _cards.Count; i++)
            {
                if (string.Equals(_cards[i], actionId, StringComparison.Ordinal))
                {
                    count++;
                }
            }
            return count;
        }

        public bool Contains(string actionId)
        {
            return CountOf(actionId) > 0;
        }

        /// <summary>Counts grouped by first appearance, for deck-builder and reward UI lists.</summary>
        public IReadOnlyList<RunDeckCount> GetCounts()
        {
            var order = new List<string>();
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < _cards.Count; i++)
            {
                string actionId = _cards[i];
                int current;
                if (!counts.TryGetValue(actionId, out current))
                {
                    order.Add(actionId);
                    current = 0;
                }
                counts[actionId] = current + 1;
            }

            var result = new List<RunDeckCount>(order.Count);
            for (int i = 0; i < order.Count; i++)
            {
                result.Add(new RunDeckCount(order[i], counts[order[i]]));
            }
            return new ReadOnlyCollection<RunDeckCount>(result);
        }

        public string[] ToArray()
        {
            return _cards.ToArray();
        }

        private void RemoveCopiesFromEnd(string actionId, int count)
        {
            for (int i = _cards.Count - 1; i >= 0 && count > 0; i--)
            {
                if (!string.Equals(_cards[i], actionId, StringComparison.Ordinal))
                {
                    continue;
                }
                _cards.RemoveAt(i);
                count--;
            }
        }

        private void RaiseChanged(RunDeckChangeKind kind, string actionId, int amount)
        {
            EventHandler<RunDeckChangedEventArgs> handler = Changed;
            if (handler != null)
            {
                handler(this, new RunDeckChangedEventArgs(kind, actionId, amount, _cards.Count));
            }
        }

        private static void EnsureKnownAction(string actionId)
        {
            RuntimeActionInfo ignored;
            if (string.IsNullOrEmpty(actionId) || !ActionCatalog.TryGetInfo(actionId, out ignored))
            {
                throw new ArgumentException(
                    "Unknown action id '" + (actionId ?? string.Empty) + "'.",
                    nameof(actionId));
            }
        }
    }
}
