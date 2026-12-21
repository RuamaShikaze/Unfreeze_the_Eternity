using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Unfreeze.Eternity.Cards;

namespace Unfreeze.Eternity.Run
{
    /// <summary>
    /// Inputs supplied by the game/character layer when a new run starts. The run package does
    /// not own hero definitions: it only receives the hero id, the hero library owner id used by
    /// card metadata, and the configured initial deck.
    /// </summary>
    public sealed class RunStartConfig
    {
        private readonly ReadOnlyCollection<string> _initialDeckActionIds;

        public RunStartConfig(
            string heroId,
            string libraryOwnerHeroId,
            IEnumerable<string> initialDeckActionIds,
            RunRewardSettings rewardSettings,
            int randomSeed,
            int initialCurrency = 0)
        {
            if (string.IsNullOrWhiteSpace(heroId))
            {
                throw new ArgumentException("Hero id is required.", nameof(heroId));
            }
            if (string.IsNullOrWhiteSpace(libraryOwnerHeroId))
            {
                throw new ArgumentException("Library owner hero id is required.", nameof(libraryOwnerHeroId));
            }
            if (initialDeckActionIds == null)
            {
                throw new ArgumentNullException(nameof(initialDeckActionIds));
            }
            if (rewardSettings == null)
            {
                throw new ArgumentNullException(nameof(rewardSettings));
            }
            if (initialCurrency < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCurrency), initialCurrency, "Currency cannot be negative.");
            }

            var deck = new List<string>();
            foreach (string actionId in initialDeckActionIds)
            {
                RuntimeActionInfo ignored;
                if (string.IsNullOrEmpty(actionId) || !ActionCatalog.TryGetInfo(actionId, out ignored))
                {
                    throw new ArgumentException(
                        "Unknown initial deck action id '" + (actionId ?? string.Empty) + "'.",
                        nameof(initialDeckActionIds));
                }
                deck.Add(actionId);
            }
            if (deck.Count == 0)
            {
                throw new ArgumentException("Initial deck must contain at least one action.", nameof(initialDeckActionIds));
            }

            HeroId = heroId;
            LibraryOwnerHeroId = libraryOwnerHeroId;
            RewardSettings = rewardSettings;
            RandomSeed = randomSeed;
            InitialCurrency = initialCurrency;
            _initialDeckActionIds = new ReadOnlyCollection<string>(deck);
        }

        public string HeroId { get; }

        public string LibraryOwnerHeroId { get; }

        public IReadOnlyList<string> InitialDeckActionIds
        {
            get { return _initialDeckActionIds; }
        }

        public RunRewardSettings RewardSettings { get; }

        public int RandomSeed { get; }

        public int InitialCurrency { get; }
    }
}
