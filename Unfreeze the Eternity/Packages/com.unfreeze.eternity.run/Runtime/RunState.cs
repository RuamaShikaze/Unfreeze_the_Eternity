using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Unfreeze.Eternity.Run
{
    public sealed class RewardOfferEventArgs : EventArgs
    {
        internal RewardOfferEventArgs(RewardOffer offer)
        {
            Offer = offer;
        }

        public RewardOffer Offer { get; }
    }

    public sealed class RewardClaimedEventArgs : EventArgs
    {
        internal RewardClaimedEventArgs(
            RewardOffer offer,
            RewardOption chosen,
            int currencyAdded,
            int totalCurrency)
        {
            Offer = offer;
            Chosen = chosen;
            CurrencyAdded = currencyAdded;
            TotalCurrency = totalCurrency;
        }

        public RewardOffer Offer { get; }

        public RewardOption Chosen { get; }

        public int CurrencyAdded { get; }

        public int TotalCurrency { get; }
    }

    /// <summary>
    /// State owned by one run. The deck, currency and pending reward are memory state; persistent
    /// profile saving is the responsibility of a separate save layer.
    /// </summary>
    public sealed class RunState
    {
        private readonly SeededRunRandom _random;
        private readonly ReadOnlyCollection<string> _initialDeckActionIds;

        internal RunState(RunStartConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }
            HeroId = config.HeroId;
            LibraryOwnerHeroId = config.LibraryOwnerHeroId;
            RewardSettings = config.RewardSettings;
            RandomSeed = config.RandomSeed;
            Currency = config.InitialCurrency;
            var initialDeck = new List<string>(config.InitialDeckActionIds);
            _initialDeckActionIds = new ReadOnlyCollection<string>(initialDeck);
            Deck = new RunDeck(initialDeck);
            _random = new SeededRunRandom(config.RandomSeed);
        }

        public string HeroId { get; }

        /// <summary>Owner key used to filter the hero's exclusive reward library.</summary>
        public string LibraryOwnerHeroId { get; }

        public RunRewardSettings RewardSettings { get; }

        public RunDeck Deck { get; }

        /// <summary>The configured starting deck; used by the deck console's reset command.</summary>
        public IReadOnlyList<string> InitialDeckActionIds
        {
            get { return _initialDeckActionIds; }
        }

        public int RandomSeed { get; }

        /// <summary>Monotonic run progress: the number of stage-clear rewards opened so far.</summary>
        public int StagesCleared { get; private set; }

        public int Currency { get; private set; }

        public RewardOffer PendingReward { get; private set; }

        public bool HasPendingReward
        {
            get { return PendingReward != null; }
        }

        public event EventHandler<RewardOfferEventArgs> RewardOffered;

        public event EventHandler<RewardClaimedEventArgs> RewardClaimed;

        /// <summary>Restores the configured starting deck into the same live deck instance.</summary>
        public void ResetDeckToInitial()
        {
            Deck.Clear();
            for (int i = 0; i < _initialDeckActionIds.Count; i++)
            {
                Deck.Add(_initialDeckActionIds[i]);
            }
        }

        /// <summary>
        /// Called after a stage is won. Advances progress by one, creates the three-card reward
        /// offer and leaves it pending until the player chooses one card.
        /// </summary>
        public RewardOffer OpenStageClearReward()
        {
            if (PendingReward != null)
            {
                throw new InvalidOperationException("A previous reward offer is still pending.");
            }
            int nextProgress = StagesCleared + 1;
            RewardOffer offer = RewardGenerator.GenerateOffer(
                LibraryOwnerHeroId,
                nextProgress,
                RewardSettings,
                _random,
                _initialDeckActionIds);
            StagesCleared = nextProgress;
            PendingReward = offer;
            RaiseRewardOffered(offer);
            return offer;
        }

        public RewardOption ClaimReward(int optionIndex)
        {
            RewardOffer offer = RequirePendingReward();
            if (optionIndex < 0 || optionIndex >= offer.Options.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(optionIndex), optionIndex, "Reward option index is out of range.");
            }
            return Claim(offer, offer.Options[optionIndex]);
        }

        public RewardOption ClaimReward(string actionId)
        {
            RewardOffer offer = RequirePendingReward();
            int index = offer.IndexOf(actionId);
            if (index < 0)
            {
                throw new ArgumentException(
                    "Action '" + (actionId ?? string.Empty) + "' is not part of the pending reward.",
                    nameof(actionId));
            }
            return Claim(offer, offer.Options[index]);
        }

        public bool TryClaimReward(int optionIndex, out RewardOption claimed)
        {
            claimed = null;
            RewardOffer offer = PendingReward;
            if (offer == null || optionIndex < 0 || optionIndex >= offer.Options.Count)
            {
                return false;
            }
            claimed = Claim(offer, offer.Options[optionIndex]);
            return true;
        }

        private RewardOption Claim(RewardOffer offer, RewardOption option)
        {
            Deck.Add(option.ActionId);
            Currency += offer.CurrencyAmount;
            PendingReward = null;

            EventHandler<RewardClaimedEventArgs> handler = RewardClaimed;
            if (handler != null)
            {
                handler(this, new RewardClaimedEventArgs(
                    offer,
                    option,
                    offer.CurrencyAmount,
                    Currency));
            }
            return option;
        }

        private RewardOffer RequirePendingReward()
        {
            if (PendingReward == null)
            {
                throw new InvalidOperationException("No stage reward is pending.");
            }
            return PendingReward;
        }

        private void RaiseRewardOffered(RewardOffer offer)
        {
            EventHandler<RewardOfferEventArgs> handler = RewardOffered;
            if (handler != null)
            {
                handler(this, new RewardOfferEventArgs(offer));
            }
        }
    }
}
