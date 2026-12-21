using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Action timing: payment, play handlers, triggering, effect execution and disposition.
    /// Turn sequencing lives in <see cref="TurnScheduler"/>; per-card effect composition lives in
    /// <see cref="ActionDefinition.Effects"/>.
    /// </summary>
    internal sealed class ActionResolver
    {
        private readonly BattleEngine _engine;
        private readonly Stack<List<Action>> _deferredAfterResolution =
            new Stack<List<Action>>();

        internal ActionResolver(BattleEngine engine)
        {
            _engine = engine;
        }

        internal void PlayCard(int cardInstanceId, ActionPlayRequest request)
        {
            request = request ?? new ActionPlayRequest();
            if (_engine.Phase != BattlePhase.PlayerTurn)
            {
                throw new BattleRuleException("Cards can only be played during the player's turn.");
            }
            if (_engine.IsBattleEnded)
            {
                throw new BattleRuleException("The battle has ended.");
            }
            BattleUnit player = _engine.Player;
            if (player == null || !player.IsAlive)
            {
                throw new BattleRuleException("The player unit is not alive.");
            }

            ActionInstance card;
            if (!_engine.Cards.TryGetCard(cardInstanceId, out card))
            {
                throw new BattleRuleException("Action instance #" + cardInstanceId + " does not exist.");
            }
            if (card.Zone != CardZone.Hand)
            {
                throw new BattleRuleException("Action '" + card.Definition.Name + "' is not in hand.");
            }

            string restrictionFailure = _engine.GetPlayRestrictionFailure(card);
            if (restrictionFailure != null)
            {
                throw new BattleRuleException(restrictionFailure);
            }

            int cost;
            double xValue;
            _engine.CalculateCostAndX(card, out cost, out xValue);
            if (!_engine.TimeRuler.CanAfford(cost))
            {
                throw new BattleRuleException(
                    "Not enough time ruler for '" + card.Definition.Name + "': need " + cost +
                    ", current " + _engine.TimeRuler.Current + ".");
            }

            var playContext = new ActionPlayContext(_engine, card, request, cost, xValue);
            IActionPlayHandler handler = null;
            IReadOnlyList<IActionPlayHandler> handlers = _engine.PlayHandlers;
            for (int i = 0; i < handlers.Count; i++)
            {
                if (handlers[i].CanHandle(playContext))
                {
                    handler = handlers[i];
                    break;
                }
            }

            ResolvedActionTarget target = null;
            if (handler == null)
            {
                target = ActionTargeting.Resolve(_engine, card, request);
            }

            // Validate engine wiring (for example generated-card ids) before payment or removal.
            ValidateEffectsForExecution(card.Definition);

            _engine.Cards.TakeFromHand(card);
            if (!_engine.TimeRuler.TrySpend(cost))
            {
                throw new BattleRuleException("Time ruler payment failed for '" + card.Definition.Name + "'.");
            }

            int playedBefore = _engine.TurnState.CardsPlayedThisTurn;
            _engine.TurnState.CardsPlayedThisTurn++;
            _engine.Events.Record(BattleEventType.CardPlayed,
                "Played " + card.Definition.Name + " (cost " + cost + (xValue > 0 ? ", X " + xValue : string.Empty) + ")",
                cardInstanceId: card.InstanceId,
                unitId: player.Id,
                amount: cost,
                value: (int)Math.Floor(xValue));

            List<BattleTrigger> playedSnapshot = _engine.Triggers.Snapshot(TriggerType.CardPlayed);
            List<BattleTrigger> resolvedSnapshot = _engine.Triggers.Snapshot(TriggerType.CardResolved);

            if (handler != null)
            {
                handler.Handle(playContext);
                _engine.Triggers.FireSnapshot(playedSnapshot, new BattleTriggerContext(_engine, TriggerType.CardPlayed)
                {
                    PlayedAction = card,
                    PlayedBy = player
                });
                return;
            }

            var deferredEffects = new List<Action>();
            _deferredAfterResolution.Push(deferredEffects);
            bool resolved = false;
            try
            {
                if (target != null)
                {
                    _engine.Triggers.Fire(TriggerType.CardTargeted, new BattleTriggerContext(
                        _engine, TriggerType.CardTargeted)
                    {
                        TargetedAction = card,
                        TargetCellId = target.CenterCellId,
                        TargetUnit = target.TargetUnit,
                        PlayedBy = player
                    });
                    if (_engine.IsBattleEnded)
                    {
                        _engine.Cards.ApplyDisposition(card, DefaultDisposition(card.Definition));
                        return;
                    }
                }

                _engine.Triggers.FireSnapshot(playedSnapshot, new BattleTriggerContext(_engine, TriggerType.CardPlayed)
                {
                    PlayedAction = card,
                    PlayedBy = player
                });

                var effectContext = new EffectContext(
                    _engine,
                    card,
                    request,
                    player,
                    target.TargetUnit,
                    target.CenterCellId,
                    xValue,
                    playedBefore,
                    null);

                if (!_engine.IsBattleEnded)
                {
                    ExecuteEffects(card.Definition, effectContext);
                }

                if (!_engine.IsBattleEnded)
                {
                    _engine.Triggers.FireSnapshot(resolvedSnapshot, new BattleTriggerContext(_engine, TriggerType.CardResolved)
                    {
                        PlayedAction = card,
                        PlayedBy = player
                    });
                }

                CardDisposition disposition = effectContext.DispositionOverride ?? DefaultDisposition(card.Definition);
                _engine.Cards.ApplyDisposition(card, disposition);
                _engine.Events.Record(BattleEventType.CardResolved, card.Definition.Name + " resolved", cardInstanceId: card.InstanceId);
                resolved = !_engine.IsBattleEnded;
            }
            finally
            {
                _deferredAfterResolution.Pop();
            }

            if (resolved)
            {
                for (int i = 0; i < deferredEffects.Count; i++)
                {
                    if (_engine.IsBattleEnded)
                    {
                        break;
                    }
                    deferredEffects[i]();
                }
            }
        }

        /// <summary>
        /// Resolves a card prepared by a character module. It was already paid for and counted
        /// as played; here only its effects run. The module owns mark removal; the resolved card
        /// always goes to the discard pile.
        /// </summary>
        internal void ResolvePreparedAction(
            ActionInstance card,
            EffectTriggerInfo triggerInfo,
            ActionPlayRequest request = null)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            if (_engine.IsBattleEnded)
            {
                _engine.Cards.Discard(card);
                return;
            }

            BattleUnit player = _engine.Player;
            BattleUnit triggeringUnit = triggerInfo != null ? triggerInfo.TriggeringUnit : null;
            BattleUnit targetUnit = null;
            if (card.Definition.TargetMode == TargetMode.SingleEnemy)
            {
                targetUnit = triggeringUnit;
            }
            int centerCellId = triggeringUnit != null
                ? triggeringUnit.CellId
                : (player != null ? player.CellId : 0);
            request = request ?? new ActionPlayRequest();
            var context = new EffectContext(
                _engine,
                card,
                request,
                player,
                targetUnit,
                centerCellId,
                card.LockedX,
                _engine.TurnState.CardsPlayedThisTurn,
                triggerInfo);

            ExecuteEffects(card.Definition, context);
            _engine.Cards.Discard(card);
            _engine.Events.Record(BattleEventType.CardResolved,
                "Prepared action " + card.Definition.Name + " resolved",
                cardInstanceId: card.InstanceId);
        }

        internal void ExecuteEffects(ActionDefinition definition, EffectContext context)
        {
            IReadOnlyList<EffectUse> effects = definition.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                EffectUse effect = effects[i];
                if (effect.Metadata.Timing == EffectTiming.Trigger)
                {
                    InstallTrigger(effect, context);
                    continue;
                }
                if (effect.Metadata.Condition != null &&
                    !effect.Metadata.Condition.IsMet(context))
                {
                    continue;
                }
                effect.Definition.Execute(context, effect.Parameters);
                if (_engine.IsBattleEnded)
                {
                    break;
                }
            }
        }

        private void InstallTrigger(EffectUse effect, EffectContext sourceContext)
        {
            EffectMetadata metadata = effect.Metadata;
            if (metadata.TriggerEvent == null || sourceContext.Action == null)
            {
                throw new BattleRuleException("Triggered effects require a trigger event and a source action.");
            }

            TriggerLifetime lifetime;
            int remainingRounds = -1;
            switch (metadata.Duration.Kind)
            {
                case EffectDurationKind.Turn:
                    lifetime = TriggerLifetime.Turn;
                    break;
                case EffectDurationKind.Rounds:
                    lifetime = TriggerLifetime.Battle;
                    remainingRounds = metadata.Duration.RoundCount;
                    break;
                case EffectDurationKind.Battle:
                case EffectDurationKind.Permanent:
                    lifetime = TriggerLifetime.Battle;
                    break;
                default:
                    throw new BattleRuleException("Triggered effects require a non-instant duration.");
            }

            ActionInstance sourceAction = sourceContext.Action;
            BattleUnit owner = sourceContext.Actor;
            double sourceX = sourceContext.X;
            int playedBefore = sourceContext.PlayedCardsBeforeThisCard;
            IEffectCondition condition = metadata.Condition;
            IEffectDefinition definition = effect.Definition;
            EffectParameters parameters = effect.Parameters;
            BattleUnit boundTarget = metadata.TriggerEvent == TriggerType.CardTargeted
                ? sourceContext.TargetUnit
                : null;
            if (boundTarget != null)
            {
                BattleTrigger existing = FindTargetTrigger(
                    metadata.TriggerEvent.Value,
                    sourceAction,
                    effect.Definition.Id,
                    boundTarget);
                if (existing != null)
                {
                    ExtendTriggerDuration(existing, metadata.Duration);
                    return;
                }
            }

            _engine.Triggers.Add(
                metadata.TriggerEvent.Value,
                lifetime,
                delegate(BattleTriggerContext triggerContext)
                {
                    if (condition != null && !condition.IsMet(triggerContext))
                    {
                        return;
                    }
                    BattleUnit actor = triggerContext.Owner ?? _engine.Player;
                    BattleUnit targetUnit = triggerContext.TargetUnit;
                    int centerCellId;
                    if (targetUnit != null)
                    {
                        centerCellId = targetUnit.CellId;
                    }
                    else if (triggerContext.TargetCellId != 0)
                    {
                        centerCellId = triggerContext.TargetCellId;
                    }
                    else
                    {
                        centerCellId = actor != null ? actor.CellId : 0;
                    }
                    Action execute = delegate
                    {
                        var triggerEffectContext = new EffectContext(
                            _engine,
                            sourceAction,
                            new ActionPlayRequest(),
                            actor,
                            targetUnit,
                            centerCellId,
                            sourceX,
                            playedBefore,
                            null);
                        definition.Execute(triggerEffectContext, parameters);
                    };
                    if (metadata.TriggerEvent == TriggerType.CardTargeted)
                    {
                        QueueDeferredAfterResolution(execute);
                    }
                    else
                    {
                        execute();
                    }
                },
                sourceAction,
                owner,
                remainingRounds,
                boundTarget,
                effect.Definition.Id);
        }

        private void QueueDeferredAfterResolution(Action action)
        {
            if (action == null)
            {
                return;
            }
            if (_deferredAfterResolution.Count == 0)
            {
                action();
                return;
            }
            _deferredAfterResolution.Peek().Add(action);
        }

        private BattleTrigger FindTargetTrigger(
            TriggerType type,
            ActionInstance sourceAction,
            string effectId,
            BattleUnit targetUnit)
        {
            string sourceDefinitionId = sourceAction.Definition != null
                ? sourceAction.Definition.Id
                : null;
            if (string.IsNullOrEmpty(sourceDefinitionId) ||
                string.IsNullOrEmpty(effectId) ||
                targetUnit == null)
            {
                return null;
            }
            IReadOnlyList<BattleTrigger> triggers = _engine.Triggers.Triggers;
            for (int i = 0; i < triggers.Count; i++)
            {
                BattleTrigger trigger = triggers[i];
                if (trigger.Type != type ||
                    trigger.TargetUnit == null ||
                    trigger.TargetUnit.Id != targetUnit.Id ||
                    !string.Equals(trigger.EffectId, effectId, StringComparison.Ordinal) ||
                    trigger.SourceAction == null ||
                    trigger.SourceAction.Definition == null ||
                    !string.Equals(
                        trigger.SourceAction.Definition.Id,
                        sourceDefinitionId,
                        StringComparison.Ordinal))
                {
                    continue;
                }
                return trigger;
            }
            return null;
        }

        private static void ExtendTriggerDuration(BattleTrigger trigger, EffectDuration duration)
        {
            if (trigger == null || duration == null || trigger.RemainingRounds < 0)
            {
                return;
            }
            if (duration.Kind == EffectDurationKind.Rounds)
            {
                trigger.RemainingRounds += duration.RoundCount;
            }
            else if (duration.Kind == EffectDurationKind.Battle ||
                     duration.Kind == EffectDurationKind.Permanent)
            {
                trigger.RemainingRounds = -1;
            }
        }

        private void ValidateEffectsForExecution(ActionDefinition definition)
        {
            IReadOnlyList<EffectUse> effects = definition.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                EffectUse effect = effects[i];
                effect.Definition.ValidateRuntime(_engine, effect.Parameters);
            }
        }

        internal static CardDisposition DefaultDisposition(ActionDefinition definition)
        {
            if (definition.Exhaust)
            {
                return CardDisposition.Exhaust;
            }
            if (definition.Category == ActionCategory.Equipment)
            {
                return CardDisposition.Attach;
            }
            return CardDisposition.Discard;
        }
    }
}
