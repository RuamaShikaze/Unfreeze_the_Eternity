using System;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Turn / round sequencing only. It owns the order of turn-start effects, draw, intent
    /// locking, enemy phase, round-end cleanup and the next turn. Card timing is in
    /// <see cref="ActionResolver"/> and damage timing is in <see cref="DamageResolver"/>.
    /// </summary>
    internal sealed class TurnScheduler
    {
        private readonly BattleEngine _engine;

        internal TurnScheduler(BattleEngine engine)
        {
            _engine = engine;
        }

        internal void EndPlayerTurn()
        {
            if (_engine.Phase != BattlePhase.PlayerTurn)
            {
                throw new BattleRuleException("EndPlayerTurn requires the player turn phase.");
            }
            if (_engine.IsBattleEnded)
            {
                throw new BattleRuleException("The battle has ended.");
            }

            _engine.Triggers.Fire(TriggerType.TurnEnding, new BattleTriggerContext(_engine, TriggerType.TurnEnding));
            if (_engine.IsBattleEnded)
            {
                return;
            }
            _engine.Cards.DiscardAllHand();
            _engine.TurnState.EndPlayerTurn();
            _engine.Triggers.RemoveLifetime(TriggerLifetime.Turn);

            _engine.SetPhase(BattlePhase.EnemyPhase);
            _engine.Events.Record(BattleEventType.EnemyPhaseStarted, "Enemy phase started");
            _engine.ExecuteEnemyPhase();
            _engine.Events.Record(BattleEventType.EnemyPhaseEnded, "Enemy phase ended");
            if (_engine.IsBattleEnded)
            {
                return;
            }

            // Round end: duration statuses tick, character modules purge their round-scoped
            // state (a character module clears untriggered prepared cards here, after the enemy
            // phase in which they could still trigger).
            _engine.TickStatusDurations();
            _engine.Triggers.TickRoundDurations();
            _engine.TickTemporaryUnits();
            if (_engine.IsBattleEnded)
            {
                return;
            }
            _engine.NotifyRoundEndModules();
            _engine.ClearEnemyIntents();
            _engine.Triggers.Fire(TriggerType.RoundEnded, new BattleTriggerContext(_engine, TriggerType.RoundEnded));
            _engine.Events.Record(BattleEventType.RoundEnded, "Round " + _engine.TurnNumber + " ended");
            if (_engine.IsBattleEnded)
            {
                return;
            }

            _engine.BeginPlayerTurnCore();
        }
    }
}
