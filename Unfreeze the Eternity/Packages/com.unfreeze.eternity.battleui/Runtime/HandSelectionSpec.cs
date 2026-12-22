using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>
    /// Describes what a card's play request needs from hand-card selection. The counts come from
    /// ActionEffectQueries.GetHandSelectionRequirement so effects (including nested high-order
    /// effects and future parity providers) are not re-interpreted by the UI. The stable effect
    /// kind queries are only used for labels and for filtering already-marked candidate cards.
    /// </summary>
    internal sealed class HandSelectionSpec
    {
        public bool HasSelection { get; private set; }

        /// <summary>True when the target range is evaluated from the selected card count.</summary>
        public bool NeedsSelectionForRangeFormula { get; private set; }

        public bool UsesExhaustSelected { get; private set; }

        public bool UsesMarkCounter { get; private set; }

        public bool UsesDiscardSelected { get; private set; }

        public bool IsDeferredDiscard { get; private set; }

        public int MinimumCount { get; private set; }

        /// <summary>Maximum selected count, or -1 for unlimited.</summary>
        public int MaximumCount { get; private set; } = -1;

        public static HandSelectionSpec Analyze(ActionDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }

            ActionHandSelectionRequirement requirement =
                ActionEffectQueries.GetHandSelectionRequirement(definition);
            bool dynamicRange = definition.RangeFormula != null &&
                                definition.TargetMode != TargetMode.Self;
            if (!requirement.HasSelection && !dynamicRange)
            {
                return null;
            }

            var spec = new HandSelectionSpec
            {
                HasSelection = true,
                NeedsSelectionForRangeFormula = dynamicRange,
                UsesExhaustSelected = ActionEffectQueries.HasEffect(
                    definition, EffectKind.ExhaustSelectedHandCards),
                UsesMarkCounter = ActionEffectQueries.HasEffect(
                    definition, EffectKind.MarkCounter),
                UsesDiscardSelected = ActionEffectQueries.HasEffect(
                    definition, EffectKind.DiscardSelectedHandCards),
                MinimumCount = requirement.HasSelection ? requirement.MinimumCount : 0,
                MaximumCount = requirement.HasSelection ? requirement.MaximumCount : -1
            };
            return spec;
        }

        public static HandSelectionSpec ForDeferredDiscard(int count)
        {
            if (count <= 0)
            {
                throw new System.ArgumentOutOfRangeException(nameof(count), count, "count must be positive.");
            }
            return new HandSelectionSpec
            {
                HasSelection = true,
                IsDeferredDiscard = true,
                UsesDiscardSelected = true,
                MinimumCount = count,
                MaximumCount = count
            };
        }

        /// <summary>Short purpose text for the selector subtitle.</summary>
        public string DescribePurpose()
        {
            if (UsesExhaustSelected && NeedsSelectionForRangeFormula)
            {
                return "选择要消耗的手牌；选牌数量决定目标范围";
            }
            if (UsesExhaustSelected)
            {
                return "选择要消耗的手牌";
            }
            if (UsesDiscardSelected || IsDeferredDiscard)
            {
                return "选择要丢弃的手牌";
            }
            if (UsesMarkCounter)
            {
                return "选择要逆构的手牌";
            }
            return "选择用于计算射程的手牌";
        }

        /// <summary>Tooltip line describing the selection contract.</summary>
        public string Describe()
        {
            string text = DescribePurpose();
            if (MinimumCount > 0 && MaximumCount >= 0)
            {
                text += "（至少 " + MinimumCount + " 张，最多 " + MaximumCount + " 张）";
            }
            else if (MinimumCount > 0)
            {
                text += "（至少 " + MinimumCount + " 张）";
            }
            else if (MaximumCount >= 0)
            {
                text += "（最多 " + MaximumCount + " 张";
                if (MinimumCount == 0)
                {
                    text += "，可不选";
                }
                text += "）";
            }
            else
            {
                text += "（数量不限）";
            }
            return text;
        }
    }
}