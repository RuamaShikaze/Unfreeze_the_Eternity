using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Unfreeze.Eternity.Cards;

namespace Unfreeze.Eternity.Run
{
    /// <summary>
    /// Reward rules for one run. Defaults follow the current main-creator decision: a card offer
    /// picks three distinct cards from the hero's exclusive library, excludes 01001 ("打击") and
    /// 01009 ("回避"), excludes cards without battle definitions, derived cards, and cards in the
    /// run's initial deck. Currency is a placeholder until a real value is specified.
    /// </summary>
    public sealed class RunRewardSettings
    {
        private readonly ReadOnlyCollection<string> _excludedActionIds;

        public RunRewardSettings(
            IEnumerable<string> excludedActionIds,
            int offerCount,
            int currencyPerStageReward,
            RewardRaritySchedule raritySchedule,
            bool requireBattleReady = true,
            bool excludeDerivedCards = true,
            bool excludeInitialDeckCards = true)
        {
            if (excludedActionIds == null)
            {
                throw new ArgumentNullException(nameof(excludedActionIds));
            }
            if (offerCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(offerCount), offerCount, "Offer count must be positive.");
            }
            if (currencyPerStageReward < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(currencyPerStageReward), currencyPerStageReward, "Currency reward cannot be negative.");
            }
            if (raritySchedule == null)
            {
                throw new ArgumentNullException(nameof(raritySchedule));
            }

            var excluded = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string actionId in excludedActionIds)
            {
                RuntimeActionInfo ignored;
                if (string.IsNullOrEmpty(actionId) || !ActionCatalog.TryGetInfo(actionId, out ignored))
                {
                    throw new ArgumentException(
                        "Unknown excluded action id '" + (actionId ?? string.Empty) + "'.",
                        nameof(excludedActionIds));
                }
                if (seen.Add(actionId))
                {
                    excluded.Add(actionId);
                }
            }

            OfferCount = offerCount;
            CurrencyPerStageReward = currencyPerStageReward;
            RaritySchedule = raritySchedule;
            RequireBattleReady = requireBattleReady;
            ExcludeDerivedCards = excludeDerivedCards;
            ExcludeInitialDeckCards = excludeInitialDeckCards;
            _excludedActionIds = new ReadOnlyCollection<string>(excluded);
        }

        public IReadOnlyList<string> ExcludedActionIds
        {
            get { return _excludedActionIds; }
        }

        public int OfferCount { get; }

        /// <summary>Placeholder currency reward per cleared stage.</summary>
        public int CurrencyPerStageReward { get; }

        public RewardRaritySchedule RaritySchedule { get; }

        public bool RequireBattleReady { get; }

        public bool ExcludeDerivedCards { get; }

        public bool ExcludeInitialDeckCards { get; }

        public static RunRewardSettings CreateDefault()
        {
            return new RunRewardSettings(
                new[] { "01001", "01009" },
                3,
                10,
                RewardRaritySchedule.CreateDefault());
        }
    }
}
