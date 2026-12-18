using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Action timing: payment, play handlers, triggering, effect execution and disposition.
    /// Turn sequencing lives in <see cref="TurnScheduler"/>; per-card effect timing lives in
    /// <see cref="ActionDefinition.Effects"/>.
    /// </summary>
    internal sealed class ActionResolver
    {
        private readonly BattleEngine _engine;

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

            int cost = _engine.CalculateCost(card);
            int xValue = card.Definition.CostKind == CardCostKind.X ? cost : 0;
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
                target = ActionTargeting.Resolve(_engine, card.Definition, request);
            }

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
                value: xValue);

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
        }

        /// <summary>
        /// Resolves a card prepared by a character module. It was already paid for and counted
        /// as played; here only its effects run. The module owns mark removal; the resolved card
        /// always goes to the discard pile.
        /// </summary>
        internal void ResolvePreparedAction(ActionInstance card, EffectTriggerInfo triggerInfo)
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
            var request = new ActionPlayRequest();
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
            IReadOnlyList<IEffectInstruction> effects = definition.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                effects[i].Execute(context);
                if (_engine.IsBattleEnded)
                {
                    break;
                }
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
