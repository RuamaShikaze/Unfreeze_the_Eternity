using System;

namespace Unfreeze.Eternity.Run
{
    /// <summary>
    /// Process-wide access point for the current run. The current state survives scene loads so
    /// the deck and reward flow can be read or changed from any scene/UI. Starting a new run
    /// replaces it; ending a run clears it without touching any external save layer.
    /// </summary>
    public static class RunSession
    {
        public static RunState Current { get; private set; }

        public static bool HasActiveRun
        {
            get { return Current != null; }
        }

        /// <summary>Convenience shortcut for <c>Current.Deck</c>; null before a run starts.</summary>
        public static RunDeck Deck
        {
            get { return Current != null ? Current.Deck : null; }
        }

        /// <summary>Convenience shortcut for <c>Current.PendingReward</c>; null when none is pending.</summary>
        public static RewardOffer PendingReward
        {
            get { return Current != null ? Current.PendingReward : null; }
        }

        public static event Action<RunState> RunStarted;

        public static event Action<RunState> RunEnded;

        public static RunState StartNewRun(RunStartConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            var state = new RunState(config);
            RunState previous = Current;
            Current = state;
            if (previous != null)
            {
                Action<RunState> ended = RunEnded;
                if (ended != null)
                {
                    ended(previous);
                }
            }
            Action<RunState> started = RunStarted;
            if (started != null)
            {
                started(state);
            }
            return state;
        }

        public static RunState StartTestRun(int randomSeed = TestRunContent.DefaultRandomSeed)
        {
            return StartNewRun(TestRunContent.CreateStartConfig(randomSeed));
        }

        /// <summary>
        /// Returns the active run, or creates the configured test run when none exists. Useful for
        /// the temporary test-hero lifecycle until real hero/save data supplies RunStartConfig.
        /// </summary>
        public static RunState EnsureTestRun(int randomSeed = TestRunContent.DefaultRandomSeed)
        {
            return Current != null ? Current : StartTestRun(randomSeed);
        }

        public static void EndRun()
        {
            RunState previous = Current;
            if (previous == null)
            {
                return;
            }
            Current = null;
            Action<RunState> ended = RunEnded;
            if (ended != null)
            {
                ended(previous);
            }
        }
    }
}
