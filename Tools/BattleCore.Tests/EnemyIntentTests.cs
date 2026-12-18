using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace BattleCore.Tests
{
    internal static class EnemyIntentTests
    {
        [Test]
        public static void EnemiesActInDescendingSpeedOrder()
        {
            var world = new TestWorld();
            BattleUnit slow = world.AddEnemy(1, 0, hp: 20, speed: 1);
            BattleUnit fast = world.AddEnemy(-1, 0, hp: 20, speed: 5);
            world.Engine.StartBattle();
            world.Engine.SetEnemyIntent(slow.Id, new EnemyIntent("slow", new EnemyAttackStep(TestCards.Disk("slow_hit", 1, 1))));
            world.Engine.SetEnemyIntent(fast.Id, new EnemyIntent("fast", new EnemyAttackStep(TestCards.Disk("fast_hit", 1, 2))));

            world.Engine.EndPlayerTurn();

            Assert.Equal(37, world.Player.Hp);
            var sources = new List<int>();
            IReadOnlyList<BattleEvent> events = world.Engine.Events.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == BattleEventType.Damage && events[i].UnitId == world.Player.Id)
                {
                    sources.Add(events[i].TargetUnitId);
                }
            }
            Assert.SequenceEqual(new[] { fast.Id, slow.Id }, sources);
        }

        [Test]
        public static void EnemyCanMoveThenAttackInOneIntent()
        {
            var world = new TestWorld(radius: 4);
            BattleUnit enemy = world.AddEnemy(2, 0, hp: 20, speed: 3);
            world.Engine.StartBattle();
            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("advance-attack",
                new EnemyMoveStep(world.CellId(1, 0)),
                new EnemyAttackStep(TestCards.Disk("hit", 1, 4))));

            world.Engine.EndPlayerTurn();

            Assert.Equal(world.CellId(1, 0), enemy.CellId);
            Assert.Equal(36, world.Player.Hp);
            Assert.True(world.EventsOfType(BattleEventType.UnitMoved).Count > 0);
        }

        [Test]
        public static void PlannerLocksIntentAtPlayerTurnStartAndExecutesIt()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20, speed: 2);
            var planner = new RecordingPlanner(TestCards.Disk("planned_hit", 1, 2));
            world.Engine.SetIntentPlanner(planner);
            world.Engine.StartBattle();

            Assert.Equal(1, planner.Calls);
            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal("planned", enemy.CurrentIntent.Name);

            world.Engine.EndPlayerTurn();

            Assert.Equal(38, world.Player.Hp);
            Assert.Equal(2, planner.Calls, "The planner runs again at the start of the next player turn.");
        }

        [Test]
        public static void EnemyAttackAppliesEachChronologicalCellValueAsSegment()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            world.Engine.StartBattle();
            var region = TestCards.Cells("multi", new RegionCellSpec(-1, 0, 2, 3));
            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("multi", new EnemyAttackStep(region)));

            world.Engine.EndPlayerTurn();

            Assert.Equal(35, world.Player.Hp);
            int playerDamages = 0;
            IReadOnlyList<BattleEvent> events = world.Engine.Events.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == BattleEventType.Damage && events[i].UnitId == world.Player.Id)
                {
                    playerDamages++;
                }
            }
            Assert.Equal(2, playerDamages);
        }

        [Test]
        public static void EnemyAttackSupportsEmpDamage()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            world.Engine.StartBattle();
            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("emp",
                new EnemyAttackStep(TestCards.Disk("emp_hit", 1, 4), DamageType.Emp)));

            world.Engine.EndPlayerTurn();

            Assert.Equal(38, world.Player.Hp);
        }

        [Test]
        public static void EnemyAttackDoesNotHitSameTeam()
        {
            var world = new TestWorld();
            BattleUnit attacker = world.AddEnemy(1, 0, hp: 20);
            BattleUnit ally = world.AddEnemy(2, 0, hp: 20);
            world.Engine.StartBattle();
            world.Engine.SetEnemyIntent(attacker.Id, new EnemyIntent("sweep",
                new EnemyAttackStep(TestCards.Disk("sweep", 2, 5))));

            world.Engine.EndPlayerTurn();

            Assert.Equal(35, world.Player.Hp);
            Assert.Equal(20, ally.Hp);
            Assert.Equal(20, attacker.Hp);
        }

        [Test]
        public static void EnemyAttackCanDefeatPlayerAndEndBattle()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            world.Engine.StartBattle();
            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("kill",
                new EnemyAttackStep(TestCards.Disk("kill", 1, 100))));

            world.Engine.EndPlayerTurn();

            Assert.Equal(0, world.Player.Hp);
            Assert.Equal(BattlePhase.Ended, world.Engine.Phase);
            Assert.Equal(BattleOutcome.PlayerDefeat, world.Engine.Outcome);
            Assert.Equal(1, world.Engine.TurnNumber);
        }

        private sealed class RecordingPlanner : IEnemyIntentPlanner
        {
            private readonly Unfreeze.Eternity.Map.Regions.RegionDefinition _region;

            public RecordingPlanner(Unfreeze.Eternity.Map.Regions.RegionDefinition region)
            {
                _region = region;
            }

            public int Calls { get; private set; }

            public EnemyIntent PlanIntent(BattleEngine engine, BattleUnit enemy)
            {
                Calls++;
                return new EnemyIntent("planned", new EnemyAttackStep(_region));
            }
        }
    }
}
