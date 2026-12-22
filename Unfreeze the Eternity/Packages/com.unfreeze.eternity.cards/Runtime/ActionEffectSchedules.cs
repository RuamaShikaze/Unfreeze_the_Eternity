using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.Cards
{
    /// <summary>
    /// Turns generated action_effects scheduling rows into the battle package's shared metadata
    /// objects. Only scheduling fields are generated here; each card's effect parameters remain
    /// explicit in <see cref="ActionCatalog"/>.
    /// </summary>
    public static class ActionEffectSchedules
    {
        private static readonly Dictionary<string, RuntimeActionEffectSchedule> ByKey = BuildIndex();

        public static IReadOnlyList<RuntimeActionEffectSchedule> All { get; } =
            Array.AsReadOnly(GeneratedCardMetadata.EffectSchedules);

        public static RuntimeActionEffectSchedule Get(string actionId, int sequence)
        {
            RuntimeActionEffectSchedule schedule;
            if (!TryGet(actionId, sequence, out schedule))
            {
                throw new KeyNotFoundException(
                    "Unknown effect schedule '" + actionId + "#" + sequence + "'.");
            }
            return schedule;
        }

        public static bool TryGet(
            string actionId,
            int sequence,
            out RuntimeActionEffectSchedule schedule)
        {
            schedule = null;
            if (string.IsNullOrEmpty(actionId))
            {
                return false;
            }
            return ByKey.TryGetValue(Key(actionId, sequence), out schedule);
        }

        /// <summary>
        /// Builds resolve/trigger metadata for one effect row. Conditional branch timings
        /// (on_kill/on_no_kill) are not simple EffectMetadata; use <see cref="ResolveCondition"/>.
        /// </summary>
        public static EffectMetadata ResolveMetadata(string actionId, int sequence)
        {
            RuntimeActionEffectSchedule schedule = Get(actionId, sequence);
            if (schedule.Timing == "resolve")
            {
                return EffectMetadata.Resolve(ParseCondition(schedule.Condition));
            }
            if (schedule.Timing == "trigger")
            {
                return EffectMetadata.Trigger(
                    ParseTriggerEvent(schedule.TriggerEvent),
                    ParseDuration(schedule.DurationKind, schedule.DurationRounds),
                    ParseCondition(schedule.Condition));
            }
            throw new InvalidOperationException(
                "Effect '" + actionId + "#" + sequence + "' has timing '" + schedule.Timing +
                "', which is not a resolve/trigger EffectMetadata schedule.");
        }

        public static IEffectCondition ResolveCondition(string actionId, int sequence)
        {
            return ParseCondition(Get(actionId, sequence).Condition);
        }

        public static bool IsRepeat(string actionId, int sequence)
        {
            return Get(actionId, sequence).Repeat;
        }

        /// <summary>Returns the ApplyStatus duration in rounds (-1 means permanent).</summary>
        public static int ResolveStatusDurationRounds(string actionId, int sequence)
        {
            RuntimeActionEffectSchedule schedule = Get(actionId, sequence);
            switch (schedule.DurationKind)
            {
                case "rounds":
                    if (!schedule.DurationRounds.HasValue)
                    {
                        throw new InvalidOperationException(
                            "Status duration kind 'rounds' requires duration_rounds for '" +
                            actionId + "#" + sequence + "'.");
                    }
                    return schedule.DurationRounds.Value;
                case "permanent":
                    return -1;
                default:
                    throw new InvalidOperationException(
                        "Status effect '" + actionId + "#" + sequence +
                        "' uses unsupported duration kind '" + schedule.DurationKind + "'.");
            }
        }

        public static ValueExpression ResolveRepeatCount(string actionId, int sequence)
        {
            RuntimeActionEffectSchedule schedule = Get(actionId, sequence);
            if (!schedule.Repeat)
            {
                throw new InvalidOperationException(
                    "Effect '" + actionId + "#" + sequence + "' is not marked as repeating.");
            }
            string formula = schedule.RepeatCountFormula;
            if (formula == "played_cards_before")
            {
                return ValueExpression.PlayedCardsBefore;
            }
            if (formula == "x")
            {
                return ValueExpression.Variable("x");
            }
            int constant;
            if (int.TryParse(formula, out constant))
            {
                return ValueExpression.Constant(constant);
            }
            throw new InvalidOperationException(
                "Unknown repeat_count_formula '" + formula + "' for effect '" +
                actionId + "#" + sequence + "'.");
        }

        private static Dictionary<string, RuntimeActionEffectSchedule> BuildIndex()
        {
            var index = new Dictionary<string, RuntimeActionEffectSchedule>(StringComparer.Ordinal);
            RuntimeActionEffectSchedule[] schedules = GeneratedCardMetadata.EffectSchedules;
            for (int i = 0; i < schedules.Length; i++)
            {
                RuntimeActionEffectSchedule schedule = schedules[i];
                string key = Key(schedule.ActionId, schedule.Sequence);
                if (index.ContainsKey(key))
                {
                    throw new InvalidOperationException("Duplicate effect schedule '" + key + "'.");
                }
                index.Add(key, schedule);
            }
            return index;
        }

        private static string Key(string actionId, int sequence)
        {
            return actionId + "#" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static TriggerType ParseTriggerEvent(string triggerEvent)
        {
            switch (triggerEvent)
            {
                case "turn_start":
                    return TriggerType.TurnStarted;
                case "turn_end":
                    return TriggerType.TurnEnding;
                case "card_played":
                    return TriggerType.CardPlayed;
                case "card_targeted":
                    return TriggerType.CardTargeted;
                case "card_resolved":
                    return TriggerType.CardResolved;
                case "unit_died":
                    return TriggerType.UnitDied;
                case "round_end":
                    return TriggerType.RoundEnded;
                default:
                    throw new InvalidOperationException(
                        "Unknown trigger_event '" + triggerEvent + "'.");
            }
        }

        private static EffectDuration ParseDuration(string durationKind, int? durationRounds)
        {
            switch (durationKind)
            {
                case "rounds":
                    if (!durationRounds.HasValue)
                    {
                        throw new InvalidOperationException(
                            "Trigger duration kind 'rounds' requires duration_rounds.");
                    }
                    return EffectDuration.Rounds(durationRounds.Value);
                case "turn":
                    return EffectDuration.Turn;
                case "battle":
                    return EffectDuration.Battle;
                case "permanent":
                    return EffectDuration.Permanent;
                case "instant":
                    throw new InvalidOperationException(
                        "Triggered effects cannot use instant duration.");
                default:
                    throw new InvalidOperationException(
                        "Unknown trigger duration kind '" + durationKind + "'.");
            }
        }

        private static IEffectCondition ParseCondition(string condition)
        {
            if (string.IsNullOrWhiteSpace(condition))
            {
                return null;
            }
            if (condition == "target_died_from_this_attack")
            {
                return EffectConditions.TargetDiedFromThisAttack;
            }
            if (condition == "target_survived_this_attack")
            {
                return EffectConditions.TargetSurvivedThisAttack;
            }
            if (condition == "target_survived_and_intent_is_attack")
            {
                return EffectConditions.TargetSurvivedAndIntentIsAttack;
            }
            const string statusPrefix = "target_has_status:";
            if (condition.StartsWith(statusPrefix, StringComparison.Ordinal))
            {
                string statusId = condition.Substring(statusPrefix.Length);
                if (string.IsNullOrWhiteSpace(statusId))
                {
                    throw new InvalidOperationException(
                        "target_has_status condition requires a status id.");
                }
                return EffectConditions.TargetHasStatus(statusId);
            }
            throw new InvalidOperationException(
                "Unknown effect condition '" + condition + "'.");
        }
    }
}
