using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Unfreeze.Eternity.Cards;

namespace Unfreeze.Eternity.Run
{
    public sealed class RewardOption
    {
        public RewardOption(RuntimeActionInfo info)
        {
            if (info == null)
            {
                throw new ArgumentNullException(nameof(info));
            }
            Info = info;
        }

        public RuntimeActionInfo Info { get; }

        public string ActionId
        {
            get { return Info.Id; }
        }
    }

    /// <summary>An immutable stage-clear reward: three card options plus currency.</summary>
    public sealed class RewardOffer
    {
        private readonly ReadOnlyCollection<RewardOption> _options;

        internal RewardOffer(IEnumerable<RewardOption> options, int currencyAmount, int progress)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }
            if (currencyAmount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(currencyAmount), currencyAmount, "Currency reward cannot be negative.");
            }
            if (progress < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(progress), progress, "Progress cannot be negative.");
            }

            var copy = new List<RewardOption>(options);
            _options = new ReadOnlyCollection<RewardOption>(copy);
            CurrencyAmount = currencyAmount;
            Progress = progress;
        }

        public IReadOnlyList<RewardOption> Options
        {
            get { return _options; }
        }

        public int CurrencyAmount { get; }

        /// <summary>Run progress used to choose this offer's rarity weights.</summary>
        public int Progress { get; }

        public int IndexOf(string actionId)
        {
            if (string.IsNullOrEmpty(actionId))
            {
                return -1;
            }
            for (int i = 0; i < _options.Count; i++)
            {
                if (string.Equals(_options[i].ActionId, actionId, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
