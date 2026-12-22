using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Stable read-only queries for UI and tooling. Callers inspect effect kind and metadata
    /// instead of depending on concrete effect implementation classes. High-order effects are
    /// traversed recursively.
    /// </summary>
    public static class ActionEffectQueries
    {
        public static bool HasEffect(ActionDefinition definition, EffectKind kind)
        {
            if (definition == null)
            {
                return false;
            }
            bool found = false;
            VisitAll(definition.Effects, delegate(EffectUse effect)
            {
                if (effect.Kind == kind)
                {
                    found = true;
                }
            });
            return found;
        }

        public static bool HasEffect(ActionDefinition definition, string effectId)
        {
            if (definition == null || string.IsNullOrEmpty(effectId))
            {
                return false;
            }
            bool found = false;
            VisitAll(definition.Effects, delegate(EffectUse effect)
            {
                if (string.Equals(effect.Id, effectId, System.StringComparison.Ordinal))
                {
                    found = true;
                }
            });
            return found;
        }

        public static int TotalMoveSteps(ActionDefinition definition)
        {
            if (definition == null)
            {
                return 0;
            }
            int total = 0;
            VisitAll(definition.Effects, delegate(EffectUse effect)
            {
                if (effect.Kind == EffectKind.MovePath)
                {
                    MovePathParameters parameters = effect.Parameters as MovePathParameters;
                    if (parameters != null)
                    {
                        total += parameters.MaxSteps;
                    }
                }
                else if (effect.Kind == EffectKind.MoveWithDamage)
                {
                    MoveWithDamageParameters parameters =
                        effect.Parameters as MoveWithDamageParameters;
                    if (parameters != null)
                    {
                        total += parameters.MaxSteps;
                    }
                }
            });
            return total;
        }

        public static bool HasMovementEffect(ActionDefinition definition)
        {
            return HasEffect(definition, EffectKind.MovePath) ||
                   HasEffect(definition, EffectKind.MoveWithDamage);
        }

        /// <summary>
        /// Single entry point for UI hand-selection flows. Aggregates every effect that consumes
        /// SelectedCardIds, including effects nested in higher-order primitives.
        /// </summary>
        public static ActionHandSelectionRequirement GetHandSelectionRequirement(
            ActionDefinition definition)
        {
            if (definition == null)
            {
                return new ActionHandSelectionRequirement(false, 0, 0);
            }
            bool hasSelection = false;
            int minimum = 0;
            int maximum = -1;
            VisitAll(definition.Effects, delegate(EffectUse effect)
            {
                IHandSelectionEffect provider = effect.Definition as IHandSelectionEffect;
                if (provider == null)
                {
                    return;
                }
                ActionHandSelectionRequirement requirement =
                    provider.GetHandSelectionRequirement(effect.Parameters);
                if (requirement == null || !requirement.HasSelection)
                {
                    return;
                }
                if (!hasSelection)
                {
                    hasSelection = true;
                    minimum = requirement.MinimumCount;
                    maximum = requirement.MaximumCount;
                    return;
                }
                if (requirement.MinimumCount > minimum)
                {
                    minimum = requirement.MinimumCount;
                }
                if (maximum < 0)
                {
                    maximum = requirement.MaximumCount;
                }
                else if (requirement.MaximumCount >= 0 &&
                         requirement.MaximumCount < maximum)
                {
                    maximum = requirement.MaximumCount;
                }
            });
            return new ActionHandSelectionRequirement(hasSelection, minimum, hasSelection ? maximum : 0);
        }

        /// <summary>
        /// True when a cell-target action needs its center cell as a landing cell for a summoned
        /// unit or for a teleport that uses the chosen center. Such a cell must be unoccupied
        /// and passable before the action can be paid for.
        /// </summary>
        public static bool RequiresOpenTargetCell(ActionDefinition definition)
        {
            if (definition == null)
            {
                return false;
            }
            bool required = false;
            VisitAll(definition.Effects, delegate(EffectUse effect)
            {
                if (effect.Kind == EffectKind.SummonUnit)
                {
                    required = true;
                }
                else if (effect.Kind == EffectKind.Teleport)
                {
                    TeleportParameters teleport = effect.Parameters as TeleportParameters;
                    if (teleport != null && teleport.UseTargetCell)
                    {
                        required = true;
                    }
                }
            });
            return required;
        }

        /// <summary>
        /// Effective movement traits for UI pathfinding. A move-with-damage primitive that passes
        /// through units contributes Ghost for the action's path selection.
        /// </summary>
        public static MovementTraits GetMovementTraits(ActionDefinition definition)
        {
            if (definition == null)
            {
                return MovementTraits.None;
            }
            MovementTraits traits = definition.MovementTraits;
            VisitAll(definition.Effects, delegate(EffectUse effect)
            {
                if (effect.Kind == EffectKind.MovePath)
                {
                    MovePathParameters move = effect.Parameters as MovePathParameters;
                    if (move != null)
                    {
                        traits |= move.ExtraTraits;
                    }
                }
                else if (effect.Kind == EffectKind.MoveWithDamage)
                {
                    MoveWithDamageParameters charge = effect.Parameters as MoveWithDamageParameters;
                    if (charge != null)
                    {
                        traits |= charge.ExtraTraits;
                        if (charge.PassThroughUnits)
                        {
                            traits |= MovementTraits.Ghost;
                        }
                    }
                }
            });
            return traits;
        }

        public static IReadOnlyList<string> GetGeneratedActionIds(ActionDefinition definition)
        {
            var ids = new List<string>();
            if (definition == null)
            {
                return ids.AsReadOnly();
            }
            VisitAll(definition.Effects, delegate(EffectUse effect)
            {
                if (effect.Kind == EffectKind.GenerateCards)
                {
                    GenerateCardsParameters parameters = effect.Parameters as GenerateCardsParameters;
                    if (parameters != null && !ids.Contains(parameters.GeneratedActionId))
                    {
                        ids.Add(parameters.GeneratedActionId);
                    }
                    return;
                }
                if (effect.Kind == EffectKind.ScheduleSecondaryCard)
                {
                    ScheduleSecondaryCardParameters parameters =
                        effect.Parameters as ScheduleSecondaryCardParameters;
                    if (parameters != null && !ids.Contains(parameters.GeneratedActionId))
                    {
                        ids.Add(parameters.GeneratedActionId);
                    }
                }
            });
            return ids.AsReadOnly();
        }

        private static void VisitAll(
            IReadOnlyList<EffectUse> effects,
            System.Action<EffectUse> visitor)
        {
            if (effects == null)
            {
                return;
            }
            for (int i = 0; i < effects.Count; i++)
            {
                EffectUse effect = effects[i];
                visitor(effect);
                if (effect.Kind == EffectKind.Sequence)
                {
                    SequenceEffectParameters sequence = effect.Parameters as SequenceEffectParameters;
                    if (sequence != null)
                    {
                        VisitAll(sequence.Steps, visitor);
                    }
                }
                else if (effect.Kind == EffectKind.Conditional)
                {
                    ConditionalEffectParameters conditional =
                        effect.Parameters as ConditionalEffectParameters;
                    if (conditional != null)
                    {
                        VisitAll(conditional.ThenEffects, visitor);
                        VisitAll(conditional.ElseEffects, visitor);
                    }
                }
                else if (effect.Kind == EffectKind.Repeat)
                {
                    RepeatEffectParameters repeat = effect.Parameters as RepeatEffectParameters;
                    if (repeat != null)
                    {
                        VisitAll(repeat.Body, visitor);
                    }
                }
            }
        }
    }
}
