using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.Cards
{
    /// <summary>
    /// Fixed mapping from 卡牌库 <c>action_effects.effect_type</c> to battle effect primitive ids.
    /// Every v0.2 effect type maps to a primitive in <see cref="ActionCatalog.EffectRegistry"/>.
    /// </summary>
    public static class ActionEffectTypeMap
    {
        private static readonly ReadOnlyDictionary<string, string> Map =
            new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "damage_single", EffectIds.DamageSingle },
                { "damage_area", EffectIds.DamageArea },
                { "draw_cards", EffectIds.DrawCards },
                { "discard_all_hand", EffectIds.DiscardAllHand },
                { "gain_time_ruler", EffectIds.GainTimeRuler },
                { "modify_cost", EffectIds.AddCostModifier },
                { "block_draw", EffectIds.BlockDraw },
                { "set_disposition", EffectIds.SetDisposition },
                { "move", EffectIds.MovePath },
                { "teleport", EffectIds.Teleport },
                { "apply_status", EffectIds.ApplyStatus },
                { "generate_cards", EffectIds.GenerateCards },
                { "apply_counter_mark", EffectIds.MarkCounter },

                { "draw_to_hand_size", EffectIds.DrawToHandSize },
                { "exhaust_hand_cards_by_tag", EffectIds.ExhaustHandCardsByTag },
                { "exhaust_selected_hand_cards", EffectIds.ExhaustSelectedHandCards },
                { "increase_counter_capacity", EffectIds.IncreaseCounterCapacity },
                { "move_with_damage", EffectIds.MoveWithDamage },
                { "refund_time_ruler", EffectIds.RefundTimeRuler },
                { "set_instance_cost", EffectIds.SetInstanceCost },
                { "summon_unit", EffectIds.SummonUnit }
            });

        public static IReadOnlyDictionary<string, string> All
        {
            get { return Map; }
        }

        public static string GetEffectId(string effectType)
        {
            if (string.IsNullOrWhiteSpace(effectType))
            {
                throw new ArgumentException("Card effect_type must be non-empty.", nameof(effectType));
            }
            string effectId;
            if (!Map.TryGetValue(effectType, out effectId))
            {
                throw new KeyNotFoundException("Unknown card effect_type '" + effectType + "'.");
            }
            return effectId;
        }

        public static bool TryGetEffectId(string effectType, out string effectId)
        {
            if (string.IsNullOrWhiteSpace(effectType))
            {
                effectId = null;
                return false;
            }
            return Map.TryGetValue(effectType, out effectId);
        }
    }
}
