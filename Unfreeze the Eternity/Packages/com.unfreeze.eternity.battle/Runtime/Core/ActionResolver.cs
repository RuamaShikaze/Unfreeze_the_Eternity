using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Map;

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
            if (_engine.HasPendingDiscard)
            {
                throw new BattleRuleException("Resolve the pending discard selection before playing another card.");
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

            ValidateHandSelection(card, request);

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

            bool extraInsightResolution = false;
            if (card.Definition.Category == ActionCategory.Insight &&
                _engine.TurnState.NextInsightDoubleArmed)
            {
                _engine.TurnState.NextInsightDoubleArmed = false;
                extraInsightResolution = true;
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

                if (!_engine.IsBattleEnded &&
                    extraInsightResolution &&
                    SelectionsStillInHand(request))
                {
                    var extraContext = new EffectContext(
                        _engine,
                        card,
                        request,
                        player,
                        target.TargetUnit,
                        target.CenterCellId,
                        xValue,
                        playedBefore,
                        null);
                    ExecuteEffects(card.Definition, extraContext);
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

        internal void ResolveDiscardedCard(ActionInstance card)
        {
            if (card == null || _engine.IsBattleEnded)
            {
                return;
            }
            BattleUnit player = _engine.Player;
            if (player == null || !player.IsAlive)
            {
                return;
            }
            int playedBefore = _engine.TurnState.CardsPlayedThisTurn;
            _engine.TurnState.CardsPlayedThisTurn++;
            _engine.Events.Record(BattleEventType.CardPlayed,
                "Discarded " + card.Definition.Name + " resolved as played",
                cardInstanceId: card.InstanceId,
                unitId: player.Id);
            List<BattleTrigger> playedSnapshot = _engine.Triggers.Snapshot(TriggerType.CardPlayed);
            List<BattleTrigger> resolvedSnapshot = _engine.Triggers.Snapshot(TriggerType.CardResolved);
            var deferredEffects = new List<Action>();
            _deferredAfterResolution.Push(deferredEffects);
            try
            {
                _engine.Triggers.FireSnapshot(playedSnapshot, new BattleTriggerContext(_engine, TriggerType.CardPlayed)
                {
                    PlayedAction = card,
                    PlayedBy = player
                });
                var context = new EffectContext(
                    _engine,
                    card,
                    new ActionPlayRequest(),
                    player,
                    null,
                    player.CellId,
                    0,
                    playedBefore,
                    null);
                ExecuteEffects(card.Definition, context);
                if (!_engine.IsBattleEnded)
                {
                    _engine.Triggers.FireSnapshot(resolvedSnapshot, new BattleTriggerContext(_engine, TriggerType.CardResolved)
                    {
                        PlayedAction = card,
                        PlayedBy = player
                    });
                    _engine.Events.Record(BattleEventType.CardResolved,
                        "Discarded " + card.Definition.Name + " resolved",
                        cardInstanceId: card.InstanceId);
                }
            }
            finally
            {
                _deferredAfterResolution.Pop();
            }
            for (int i = 0; i < deferredEffects.Count; i++)
            {
                if (_engine.IsBattleEnded)
                {
                    break;
                }
                deferredEffects[i]();
            }
        }

        private bool SelectionsStillInHand(ActionPlayRequest request)
        {
            IReadOnlyList<int> selected = request != null ? request.SelectedCardIds : null;
            if (selected == null)
            {
                return true;
            }
            for (int i = 0; i < selected.Count; i++)
            {
                ActionInstance card;
                if (!_engine.Cards.TryGetCard(selected[i], out card) ||
                    card == null ||
                    card.Zone != CardZone.Hand)
                {
                    return false;
                }
            }
            return true;
        }

        private void ValidateHandSelection(
            ActionInstance card,
            ActionPlayRequest request)
        {
            ActionHandSelectionRequirement requirement =
                ActionEffectQueries.GetHandSelectionRequirement(card.Definition);
            if (!requirement.HasSelection)
            {
                return;
            }
            IReadOnlyList<int> selected = request.SelectedCardIds;
            int count = selected != null ? selected.Count : 0;
            if (count < requirement.MinimumCount ||
                (requirement.MaximumCount >= 0 && count > requirement.MaximumCount))
            {
                throw new BattleRuleException(
                    "Action '" + card.Definition.Name + "' requires " +
                    requirement.MinimumCount + " to " +
                    (requirement.MaximumCount >= 0 ? requirement.MaximumCount.ToString() : "unlimited") +
                    " selected hand card(s), got " + count + ".");
            }
            if (count == 0)
            {
                return;
            }
            var seen = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                int cardId = selected[i];
                if (!seen.Add(cardId))
                {
                    throw new BattleRuleException("A hand card was selected more than once.");
                }
                ActionInstance chosen;
                if (cardId == card.InstanceId ||
                    !_engine.Cards.TryGetCard(cardId, out chosen) ||
                    chosen == null ||
                    chosen.Zone != CardZone.Hand)
                {
                    throw new BattleRuleException(
                        "Selected card #" + cardId + " is not an eligible hand card.");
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

            bool previousPrepared = _engine.ResolvingPreparedAction;
            _engine.ResolvingPreparedAction = true;
            try
            {
                ExecuteEffects(card.Definition, context);
            }
            finally
            {
                _engine.ResolvingPreparedAction = previousPrepared;
            }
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
            if (!_engine.IsBattleEnded && definition.Id == "01015")
            {
                ApplyIaiStanceFollowups(context);
            }
        }

        private void ApplyIaiStanceFollowups(EffectContext context)
        {
            if (context == null || context.Actor == null || context.Actor.IsAlive == false)
            {
                return;
            }
            BattleUnit target = context.TargetUnit;
            if (target == null)
            {
                return;
            }

            HexCell targetCell;
            if (!_engine.Map.TryGetCell(target.CellId, out targetCell))
            {
                return;
            }

            if (_engine.IaiSplashActive)
            {
                int amount = GetIaiBaseDamage(context);
                if (amount > 0)
                {
                    IReadOnlyList<HexCoord> disk = HexMath.GetDisk(targetCell.Coord, _engine.IaiSplashRadius);
                    for (int i = 0; i < disk.Count; i++)
                    {
                        HexCell cell;
                        if (!_engine.Map.TryGetCellAt(disk[i], targetCell.Plane, out cell))
                        {
                            continue;
                        }
                        BattleUnit unit = _engine.Board.GetUnitAt(cell.Id);
                        if (unit == null || !unit.IsAlive || unit.Team != Team.Enemy ||
                            unit.Id == target.Id)
                        {
                            continue;
                        }
                        _engine.Damage.Deal(new DamageSegment
                        {
                            Target = unit,
                            Source = context.Actor,
                            Amount = amount,
                            Type = DamageType.Normal,
                            Origin = DamageOrigin.CardEffect,
                            Description = context.Definition.Name + "（月影架势）"
                        });
                        if (_engine.IsBattleEnded)
                        {
                            return;
                        }
                    }
                }
            }

            if (_engine.IaiBehindTargetActive)
            {
                MoveBehindTarget(context, target);
            }
        }

        private static int GetIaiBaseDamage(EffectContext context)
        {
            IReadOnlyList<EffectUse> effects = context.Definition.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                DamageSingleParameters damage = effects[i].Parameters as DamageSingleParameters;
                if (damage != null)
                {
                    return damage.Amount.EvaluateInt(context) + context.Engine.IaiDamageBonus;
                }
            }
            return 0;
        }

        private void MoveBehindTarget(EffectContext context, BattleUnit target)
        {
            if (target == null || !target.IsAlive)
            {
                return;
            }
            HexCell actorCell;
            HexCell targetCell;
            if (!_engine.Map.TryGetCell(context.Actor.CellId, out actorCell) ||
                !_engine.Map.TryGetCell(target.CellId, out targetCell) ||
                actorCell.Coord.DistanceTo(targetCell.Coord) != 1)
            {
                return;
            }

            bool found = false;
            HexDirection direction = HexDirection.East;
            IReadOnlyList<HexDirection> directions = HexMath.Directions;
            for (int i = 0; i < directions.Count; i++)
            {
                HexDirection candidate = directions[i];
                if (actorCell.Coord.Neighbor(candidate) == targetCell.Coord)
                {
                    direction = candidate;
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                return;
            }

            IReadOnlyList<HexDirection> clockwise = HexMath.Directions;
            for (int offset = 0; offset < 6; offset++)
            {
                HexDirection candidateDirection =
                    (HexDirection)(((int)direction + offset) % 6);
                HexCoord landingCoord = targetCell.Coord.Neighbor(candidateDirection);
                HexCell landingCell;
                if (!_engine.Map.TryGetCellAt(landingCoord, targetCell.Plane, out landingCell))
                {
                    continue;
                }
                string error;
                if (_engine.TryTeleportUnit(context.Actor, landingCell.Id, out error))
                {
                    return;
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
            BattleUnit boundTarget = sourceContext.TargetUnit;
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
            // The reserved label-only categories use the ordinary discard disposition
            // until their dedicated mechanics are defined.
            return CardDisposition.Discard;
        }
    }
}
