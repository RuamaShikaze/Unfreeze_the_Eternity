using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Battle.Unity;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.BattleFlow.Editor
{
    /// <summary>
    /// Editor-side simulation used by the timeline lab and the batch self-test. It mirrors the
    /// current BattleHost debug setup (DebugArena + debug deck + debug planner) so the event
    /// order can be inspected without entering Play mode. It intentionally creates no
    /// GameObjects: everything here is the same pure C# engine Unity hosts at runtime.
    /// </summary>
    internal sealed class BattleSimulation
    {
        public const int PlayerMaxHp = 40;
        public const int EnemyMaxHp = 20;
        public const int EnemySpeed = 5;
        public const int EnemyShield = 0;
        public const int EnemyMoveBudget = 2;
        public const string PlayerSpawnSlot = "player_start";
        public static readonly string[] EnemySpawnSlots = { "enemy_1", "enemy_2" };

        public BattleEngine Engine { get; private set; }
        public CounterModule Counter { get; private set; }

        public static BattleSimulation CreateDebugSession(MapAsset mapAsset, BattleRules rules, int seed)
        {
            if (mapAsset == null)
            {
                throw new ArgumentNullException(nameof(mapAsset));
            }
            HexMap map = mapAsset.ToHexMap();
            var simulation = new BattleSimulation();
            var engine = new BattleEngine(map, rules ?? new BattleRules(), new SeededRandom(seed));
            var counter = new CounterModule(engine, 1);
            simulation.Engine = engine;
            simulation.Counter = counter;

            engine.AddPlayer("英雄（调试）", PlayerMaxHp, 0, ResolveSlotCell(map, PlayerSpawnSlot));
            for (int i = 0; i < EnemySpawnSlots.Length; i++)
            {
                int cellId = ResolveSlotCell(map, EnemySpawnSlots[i]);
                engine.AddEnemy("敌人" + (i + 1) + "（调试）", EnemyMaxHp, EnemyShield, EnemySpeed, cellId);
            }

            List<ActionDefinition> deck = DebugBattleContent.BuildDebugDeck();
            for (int i = 0; i < deck.Count; i++)
            {
                engine.Cards.CreateCardInDrawPile(deck[i]);
            }
            engine.SetIntentPlanner(
                new DebugEnemyIntentPlanner(DebugBattleContent.BuildDebugAttackRegion(), EnemyMoveBudget));
            return simulation;
        }

        public bool StartBattle()
        {
            if (Engine == null || Engine.Phase != BattlePhase.NotStarted)
            {
                return false;
            }
            Engine.StartBattle();
            return true;
        }

        /// <summary>
        /// Mirrors BattleHost's scripted debug demo: play the debug "见切" mark first, then an
        /// attack card. It is a convenience for the lab, not game content.
        /// </summary>
        public bool PlayCounterDemo()
        {
            if (Engine == null || Engine.Phase != BattlePhase.PlayerTurn || Engine.IsBattleEnded)
            {
                return false;
            }
            bool played = false;
            ActionInstance mark = FindInHand(DebugBattleContent.MarkId);
            if (mark != null)
            {
                Engine.PlayCard(mark.InstanceId);
                played = true;
            }
            if (!Engine.IsBattleEnded && Engine.Phase == BattlePhase.PlayerTurn)
            {
                ActionInstance attack = FindInHandByCategory(ActionCategory.Attack);
                if (attack != null)
                {
                    List<BattleUnit> enemies = Engine.GetAliveEnemies();
                    if (attack.HasTag(CounterModule.CounterTag) || enemies.Count == 0)
                    {
                        Engine.PlayCard(attack.InstanceId);
                    }
                    else
                    {
                        Engine.PlayCard(attack.InstanceId, new ActionPlayRequest { TargetUnitId = enemies[0].Id });
                    }
                    played = true;
                }
            }
            return played;
        }

        public bool EndPlayerTurn()
        {
            if (Engine == null || Engine.Phase != BattlePhase.PlayerTurn || Engine.IsBattleEnded)
            {
                return false;
            }
            Engine.EndPlayerTurn();
            return true;
        }

        private ActionInstance FindInHand(string definitionId)
        {
            IReadOnlyList<ActionInstance> hand = Engine.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Definition.Id == definitionId)
                {
                    return hand[i];
                }
            }
            return null;
        }

        private ActionInstance FindInHandByCategory(ActionCategory category)
        {
            IReadOnlyList<ActionInstance> hand = Engine.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Definition.Category == category)
                {
                    return hand[i];
                }
            }
            return null;
        }

        private static int ResolveSlotCell(HexMap map, string slotName)
        {
            MapSlot slot;
            if (!map.TryGetSlot(slotName, out slot) || slot.CellIds.Count == 0)
            {
                throw new InvalidOperationException(
                    "Map '" + map.Id + "' has no spawn slot '" + slotName + "'. " +
                    "The debug battle needs player_start, enemy_1 and enemy_2.");
            }
            return slot.CellIds[0];
        }
    }
}
