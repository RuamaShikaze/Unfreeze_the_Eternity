using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>Executes locked enemy intents in speed order (higher speed first, id ascending on ties).</summary>
    internal sealed class EnemyPhaseExecutor
    {
        private readonly BattleEngine _engine;

        internal EnemyPhaseExecutor(BattleEngine engine)
        {
            _engine = engine;
        }

        internal void Execute()
        {
            var enemies = new List<BattleUnit>();
            for (int i = 0; i < _engine.Units.Count; i++)
            {
                BattleUnit unit = _engine.Units[i];
                if (unit.Team == Team.Enemy && unit.IsAlive)
                {
                    enemies.Add(unit);
                }
            }
            enemies.Sort(delegate(BattleUnit a, BattleUnit b)
            {
                int speed = b.Speed.CompareTo(a.Speed);
                return speed != 0 ? speed : a.Id.CompareTo(b.Id);
            });

            for (int i = 0; i < enemies.Count; i++)
            {
                if (_engine.IsBattleEnded)
                {
                    break;
                }
                BattleUnit enemy = enemies[i];
                if (!enemy.IsAlive)
                {
                    continue;
                }
                EnemyIntent intent = enemy.CurrentIntent;
                if (intent == null)
                {
                    continue;
                }
                _engine.Events.Record(BattleEventType.EnemyIntentExecuted,
                    "Enemy " + enemy.Name + " executes intent '" + intent.Name + "'", unitId: enemy.Id);
                for (int stepIndex = 0; stepIndex < intent.Steps.Count; stepIndex++)
                {
                    if (_engine.IsBattleEnded || !enemy.IsAlive)
                    {
                        break;
                    }
                    intent.Steps[stepIndex].Execute(_engine, enemy);
                }
            }
        }
    }
}
