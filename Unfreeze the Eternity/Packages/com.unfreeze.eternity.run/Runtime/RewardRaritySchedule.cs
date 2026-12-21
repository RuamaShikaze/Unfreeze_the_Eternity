using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Unfreeze.Eternity.Run
{
    /// <summary>Rarity codes used by the generated card metadata.</summary>
    public static class RunCardRarities
    {
        public const string Common = "common";
        public const string Uncommon = "uncommon";
        public const string Rare = "rare";
        public const string Epic = "epic";
        public const string Legendary = "legendary";
    }

    public sealed class RarityWeight
    {
        public RarityWeight(string rarity, int weight)
        {
            if (string.IsNullOrWhiteSpace(rarity))
            {
                throw new ArgumentException("Rarity is required.", nameof(rarity));
            }
            if (weight < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(weight), weight, "Weight cannot be negative.");
            }
            Rarity = rarity;
            Weight = weight;
        }

        public string Rarity { get; }

        public int Weight { get; }
    }

    /// <summary>
    /// Rarity weights used from a progress threshold onward. The weights are relative, not
    /// necessarily percentage points. A card rarity that is absent from a tier has weight zero.
    /// </summary>
    public sealed class RewardRarityTier
    {
        private readonly ReadOnlyCollection<RarityWeight> _weights;

        public RewardRarityTier(int minProgress, IEnumerable<RarityWeight> weights)
        {
            if (minProgress < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(minProgress), minProgress, "Progress cannot be negative.");
            }
            if (weights == null)
            {
                throw new ArgumentNullException(nameof(weights));
            }

            var list = new List<RarityWeight>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            long totalWeight = 0;
            foreach (RarityWeight weight in weights)
            {
                if (weight == null)
                {
                    throw new ArgumentException("Rarity weight cannot be null.", nameof(weights));
                }
                if (!seen.Add(weight.Rarity))
                {
                    throw new ArgumentException(
                        "Rarity '" + weight.Rarity + "' appears more than once in one tier.",
                        nameof(weights));
                }
                list.Add(weight);
                totalWeight += weight.Weight;
            }
            if (list.Count == 0)
            {
                throw new ArgumentException("A rarity tier must have at least one weight.", nameof(weights));
            }
            if (totalWeight <= 0)
            {
                throw new ArgumentException("A rarity tier must have at least one positive weight.", nameof(weights));
            }
            if (totalWeight > int.MaxValue)
            {
                throw new ArgumentException("Total rarity weight is too large.", nameof(weights));
            }

            MinProgress = minProgress;
            _weights = new ReadOnlyCollection<RarityWeight>(list);
        }

        public int MinProgress { get; }

        /// <summary>Weights in the order used by weighted rarity selection.</summary>
        public IReadOnlyList<RarityWeight> Weights
        {
            get { return _weights; }
        }
    }

    /// <summary>
    /// Selects the rarity-weight tier for the run's overall progress. The current test schedule
    /// has three placeholder tiers; its thresholds and weights are expected to be tuned later.
    /// </summary>
    public sealed class RewardRaritySchedule
    {
        private readonly ReadOnlyCollection<RewardRarityTier> _tiers;

        public RewardRaritySchedule(IEnumerable<RewardRarityTier> tiers)
        {
            if (tiers == null)
            {
                throw new ArgumentNullException(nameof(tiers));
            }
            var list = new List<RewardRarityTier>();
            var seenProgress = new HashSet<int>();
            foreach (RewardRarityTier tier in tiers)
            {
                if (tier == null)
                {
                    throw new ArgumentException("Rarity tier cannot be null.", nameof(tiers));
                }
                if (!seenProgress.Add(tier.MinProgress))
                {
                    throw new ArgumentException(
                        "Two rarity tiers start at progress " + tier.MinProgress + ".",
                        nameof(tiers));
                }
                list.Add(tier);
            }
            if (list.Count == 0)
            {
                throw new ArgumentException("At least one rarity tier is required.", nameof(tiers));
            }
            list.Sort(delegate(RewardRarityTier left, RewardRarityTier right)
            {
                return left.MinProgress.CompareTo(right.MinProgress);
            });
            if (list[0].MinProgress != 0)
            {
                throw new ArgumentException("The first rarity tier must start at progress 0.", nameof(tiers));
            }
            _tiers = new ReadOnlyCollection<RewardRarityTier>(list);
        }

        public IReadOnlyList<RewardRarityTier> Tiers
        {
            get { return _tiers; }
        }

        public RewardRarityTier GetTier(int progress)
        {
            if (progress < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(progress), progress, "Progress cannot be negative.");
            }
            RewardRarityTier result = _tiers[0];
            for (int i = 1; i < _tiers.Count; i++)
            {
                if (_tiers[i].MinProgress > progress)
                {
                    break;
                }
                result = _tiers[i];
            }
            return result;
        }

        /// <summary>
        /// Placeholder progression schedule. Exact thresholds and rarity probabilities are game
        /// balance values and are not final.
        /// </summary>
        public static RewardRaritySchedule CreateDefault()
        {
            return new RewardRaritySchedule(new[]
            {
                new RewardRarityTier(0, new[]
                {
                    new RarityWeight(RunCardRarities.Common, 70),
                    new RarityWeight(RunCardRarities.Uncommon, 25),
                    new RarityWeight(RunCardRarities.Rare, 5),
                    new RarityWeight(RunCardRarities.Epic, 0),
                    new RarityWeight(RunCardRarities.Legendary, 0)
                }),
                new RewardRarityTier(3, new[]
                {
                    new RarityWeight(RunCardRarities.Common, 55),
                    new RarityWeight(RunCardRarities.Uncommon, 30),
                    new RarityWeight(RunCardRarities.Rare, 13),
                    new RarityWeight(RunCardRarities.Epic, 2),
                    new RarityWeight(RunCardRarities.Legendary, 0)
                }),
                new RewardRarityTier(6, new[]
                {
                    new RarityWeight(RunCardRarities.Common, 40),
                    new RarityWeight(RunCardRarities.Uncommon, 32),
                    new RarityWeight(RunCardRarities.Rare, 22),
                    new RarityWeight(RunCardRarities.Epic, 6),
                    new RarityWeight(RunCardRarities.Legendary, 0)
                })
            });
        }
    }
}
