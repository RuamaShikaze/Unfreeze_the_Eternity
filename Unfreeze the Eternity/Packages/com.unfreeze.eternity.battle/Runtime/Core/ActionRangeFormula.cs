using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Declarative targeting-range formula evaluated before target resolution. The current
    /// formula family turns the number of selected hand cards into a range (x, 2*x, x+1, ...).
    /// </summary>
    public sealed class ActionRangeFormula
    {
        private ActionRangeFormula(int multiplier, int offset)
        {
            Multiplier = multiplier;
            Offset = offset;
        }

        public int Multiplier { get; }

        public int Offset { get; }

        public static ActionRangeFormula SelectedCardCount(int multiplier = 1, int offset = 0)
        {
            return new ActionRangeFormula(multiplier, offset);
        }

        public int Evaluate(BattleEngine engine, ActionInstance card, ActionPlayRequest request)
        {
            if (engine == null)
            {
                throw new ArgumentNullException(nameof(engine));
            }
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            request = request ?? new ActionPlayRequest();
            var seen = new HashSet<int>();
            int count = 0;
            List<int> selected = request.SelectedCardIds;
            if (selected != null)
            {
                for (int i = 0; i < selected.Count; i++)
                {
                    int cardId = selected[i];
                    if (cardId == card.InstanceId || !seen.Add(cardId))
                    {
                        continue;
                    }
                    ActionInstance selectedCard;
                    if (engine.Cards.TryGetCard(cardId, out selectedCard) &&
                        selectedCard.Zone == CardZone.Hand)
                    {
                        count++;
                    }
                }
            }
            return Math.Max(0, count * Multiplier + Offset);
        }

        public override string ToString()
        {
            if (Offset == 0 && Multiplier == 1)
            {
                return "selected_card_count";
            }
            return "selected_card_count*" + Multiplier +
                   (Offset >= 0 ? "+" : string.Empty) + Offset;
        }
    }
}
