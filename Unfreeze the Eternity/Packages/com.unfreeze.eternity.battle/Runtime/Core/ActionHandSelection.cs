using System;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Uniform description of a hand-selection input step for an action. UI code should call
    /// <see cref="ActionEffectQueries.GetHandSelectionRequirement"/> once instead of inspecting
    /// individual effect types or card ids.
    /// </summary>
    public sealed class ActionHandSelectionRequirement
    {
        public ActionHandSelectionRequirement(bool hasSelection, int minimumCount, int maximumCount)
        {
            if (minimumCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(minimumCount), minimumCount, "Minimum count must be non-negative.");
            }
            if (maximumCount < -1 || (maximumCount >= 0 && maximumCount < minimumCount))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumCount), maximumCount, "Maximum count must be -1 or at least the minimum.");
            }
            HasSelection = hasSelection;
            MinimumCount = minimumCount;
            MaximumCount = maximumCount;
        }

        /// <summary>True when at least one effect on the action consumes SelectedCardIds.</summary>
        public bool HasSelection { get; }

        /// <summary>True when the UI must ask for hand cards before submitting the action.</summary>
        public bool RequiresSelection
        {
            get { return HasSelection && MinimumCount > 0; }
        }

        public int MinimumCount { get; }

        /// <summary>Maximum selectable cards, or -1 for no upper bound.</summary>
        public int MaximumCount { get; }
    }

    /// <summary>Effect-level contract for reporting a hand-selection input requirement.</summary>
    public interface IHandSelectionEffect
    {
        ActionHandSelectionRequirement GetHandSelectionRequirement(EffectParameters parameters);
    }
}
