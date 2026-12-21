using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Unfreeze.Eternity.Cards;

namespace Unfreeze.Eternity.Run
{
    /// <summary>
    /// Builds the candidate pool and the three-card reward offer. Filters are driven by
    /// <see cref="RunRewardSettings"/> and the run's initial deck: exclusive hero library,
    /// configured exclusions, optional battle-definition / derived / initial-deck exclusions.
    /// Each slot chooses a rarity by the current progress tier before drawing uniformly from that
    /// rarity, and avoids cards already present in the same offer.
    /// </summary>
    public static class RewardGenerator
    {
        public static IReadOnlyList<RuntimeActionInfo> GetCandidates(
            string libraryOwnerHeroId,
            RunRewardSettings settings,
            IReadOnlyList<string> initialDeckActionIds = null)
        {
            if (string.IsNullOrWhiteSpace(libraryOwnerHeroId))
            {
                throw new ArgumentException("Library owner hero id is required.", nameof(libraryOwnerHeroId));
            }
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            var excluded = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < settings.ExcludedActionIds.Count; i++)
            {
                excluded.Add(settings.ExcludedActionIds[i]);
            }
            if (settings.ExcludeInitialDeckCards)
            {
                if (initialDeckActionIds == null)
                {
                    throw new InvalidOperationException(
                        "ExcludeInitialDeckCards requires the run's initial deck action ids.");
                }
                for (int i = 0; i < initialDeckActionIds.Count; i++)
                {
                    excluded.Add(initialDeckActionIds[i]);
                }
            }

            var result = new List<RuntimeActionInfo>();
            for (int i = 0; i < ActionCatalog.All.Count; i++)
            {
                RuntimeActionInfo info = ActionCatalog.All[i];
                if (info == null)
                {
                    continue;
                }
                if (!string.Equals(info.LibraryScope, "exclusive", StringComparison.Ordinal))
                {
                    continue;
                }
                if (!string.Equals(info.OwnerHero, libraryOwnerHeroId, StringComparison.Ordinal))
                {
                    continue;
                }
                if (settings.RequireBattleReady && !ActionCatalog.IsSupported(info.Id))
                {
                    continue;
                }
                if (settings.ExcludeDerivedCards && IsDerived(info))
                {
                    continue;
                }
                if (excluded.Contains(info.Id))
                {
                    continue;
                }
                result.Add(info);
            }
            return new ReadOnlyCollection<RuntimeActionInfo>(result);
        }

        public static RewardOffer GenerateOffer(
            string libraryOwnerHeroId,
            int progress,
            RunRewardSettings settings,
            IRunRandomSource random,
            IReadOnlyList<string> initialDeckActionIds = null)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            IReadOnlyList<RuntimeActionInfo> candidates = GetCandidates(
                libraryOwnerHeroId,
                settings,
                initialDeckActionIds);
            if (candidates.Count < settings.OfferCount)
            {
                throw new InvalidOperationException(
                    "Reward pool has " + candidates.Count + " candidates; " +
                    settings.OfferCount + " distinct choices are required.");
            }

            RewardRarityTier tier = settings.RaritySchedule.GetTier(progress);
            var available = new List<RuntimeActionInfo>(candidates);
            var options = new List<RewardOption>(settings.OfferCount);
            for (int slot = 0; slot < settings.OfferCount; slot++)
            {
                string rarity = ChooseRarity(tier, available, random);
                RuntimeActionInfo chosen = ChooseCardOfRarity(rarity, available, random);
                available.Remove(chosen);
                options.Add(new RewardOption(chosen));
            }
            return new RewardOffer(options, settings.CurrencyPerStageReward, progress);
        }

        private static string ChooseRarity(
            RewardRarityTier tier,
            List<RuntimeActionInfo> available,
            IRunRandomSource random)
        {
            int totalWeight = 0;
            for (int i = 0; i < tier.Weights.Count; i++)
            {
                RarityWeight weight = tier.Weights[i];
                if (weight.Weight <= 0 || !HasAvailableRarity(available, weight.Rarity))
                {
                    continue;
                }
                totalWeight += weight.Weight;
            }
            if (totalWeight <= 0)
            {
                throw new InvalidOperationException(
                    "No remaining reward candidate has a positive rarity weight for this tier.");
            }

            int roll = random.NextInt(totalWeight);
            for (int i = 0; i < tier.Weights.Count; i++)
            {
                RarityWeight weight = tier.Weights[i];
                if (weight.Weight <= 0 || !HasAvailableRarity(available, weight.Rarity))
                {
                    continue;
                }
                if (roll < weight.Weight)
                {
                    return weight.Rarity;
                }
                roll -= weight.Weight;
            }
            throw new InvalidOperationException("Rarity roll could not be resolved.");
        }

        private static RuntimeActionInfo ChooseCardOfRarity(
            string rarity,
            List<RuntimeActionInfo> available,
            IRunRandomSource random)
        {
            var matching = new List<RuntimeActionInfo>();
            for (int i = 0; i < available.Count; i++)
            {
                if (string.Equals(available[i].Rarity, rarity, StringComparison.Ordinal))
                {
                    matching.Add(available[i]);
                }
            }
            if (matching.Count == 0)
            {
                throw new InvalidOperationException("No reward candidate exists for rarity '" + rarity + "'.");
            }
            return matching[random.NextInt(matching.Count)];
        }

        private static bool HasAvailableRarity(List<RuntimeActionInfo> available, string rarity)
        {
            for (int i = 0; i < available.Count; i++)
            {
                if (string.Equals(available[i].Rarity, rarity, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsDerived(RuntimeActionInfo info)
        {
            if (info.Keywords == null)
            {
                return false;
            }
            for (int i = 0; i < info.Keywords.Count; i++)
            {
                if (string.Equals(info.Keywords[i], "派生牌", StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
