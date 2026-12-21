using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;

namespace BattleCore.Tests
{
    internal static class CounterTests
    {
        private static CounterModule AddModule(TestWorld world, int capacity = 1)
        {
            return new CounterModule(world.Engine, capacity);
        }

        private static ActionInstance GiveMarked(TestWorld world, CounterModule module, ActionDefinition definition)
        {
            ActionInstance card = world.GiveCard(definition);
            Assert.True(module.MarkForCounter(card), "Card should be markable from hand.");
            return card;
        }

        private static int CountModuleEvents(TestWorld world, string tag)
        {
            int count = 0;
            IReadOnlyList<BattleEvent> events = world.Engine.Events.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == BattleEventType.ModuleEvent && events[i].Tag == tag)
                {
                    count++;
                }
            }
            return count;
        }

        [Test]
        public static void MarkedCardIsPreparedInsteadOfResolved()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0, hp: 20);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            ActionInstance card = GiveMarked(world, module, TestCards.DamageSingle("counter", 15, 5));

            world.Engine.PlayCard(card.InstanceId);

            Assert.Equal(35, world.Engine.TimeRuler.Current);
            Assert.Equal(1, world.Engine.TurnState.CardsPlayedThisTurn);
            Assert.Equal(CardZone.Prepared, card.Zone);
            Assert.Equal(1, module.PreparedCards.Count);
            Assert.Equal(card, module.PreparedCards[0]);
            Assert.True(module.IsMarked(card));
            Assert.Empty(world.Engine.Cards.Hand);
            Assert.Empty(world.Engine.Cards.DiscardPile);
        }

        [Test]
        public static void EnemyAttackSegmentTriggersPreparedCard()
        {
            var world = new TestWorld();
            world.FillDeck(10);
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            ActionInstance card = GiveMarked(world, module, TestCards.DamageSingle("counter_strike", 0, 5));
            world.Engine.PlayCard(card.InstanceId);
            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("hit",
                new EnemyAttackStep(TestCards.Disk("hit", 1, 6))));

            world.Engine.EndPlayerTurn();

            Assert.Equal(40, world.Player.Hp);
            Assert.Equal(15, enemy.Hp);
            Assert.Empty(module.PreparedCards);
            Assert.Equal(CardZone.Discard, card.Zone);
            Assert.False(module.IsMarked(card));
            Assert.Equal(1, CountModuleEvents(world, "counter.triggered"));

            int intercepted = 0;
            IReadOnlyList<BattleEvent> events = world.Engine.Events.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == BattleEventType.Damage && events[i].UnitId == world.Player.Id && events[i].Tag == "intercepted")
                {
                    intercepted++;
                }
            }
            Assert.Equal(1, intercepted);
        }

        [Test]
        public static void OnePreparedCardInterceptsOnlyOneOfTwoSegments()
        {
            var world = new TestWorld();
            world.FillDeck(10);
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            var noopCounter = new ActionDefinition
            {
                Id = "noop_counter",
                Name = "noop_counter",
                Category = ActionCategory.Insight,
                BaseCost = 0,
                TargetMode = TargetMode.SingleEnemy,
                Range = 5
            };
            ActionInstance card = GiveMarked(world, module, noopCounter);
            world.Engine.PlayCard(card.InstanceId);
            var region = TestCards.Cells("two", new RegionCellSpec(-1, 0, 2, 2));
            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("two", new EnemyAttackStep(region)));

            world.Engine.EndPlayerTurn();

            Assert.Equal(38, world.Player.Hp);
            Assert.Equal(CardZone.Discard, card.Zone);
            Assert.Empty(module.PreparedCards);
            Assert.Equal(1, CountModuleEvents(world, "counter.triggered"));
        }

        [Test]
        public static void CapacityReplacementDiscardsOldestAndRemovesMark()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0, hp: 20);
            CounterModule module = AddModule(world, 1);
            world.Engine.StartBattle();
            ActionInstance first = GiveMarked(world, module, TestCards.Noop("A", 0));
            ActionInstance second = GiveMarked(world, module, TestCards.Noop("B", 0));

            world.Engine.PlayCard(first.InstanceId);
            Assert.Equal(1, module.PreparedCards.Count);
            world.Engine.PlayCard(second.InstanceId);

            Assert.Equal(1, module.PreparedCards.Count);
            Assert.Equal(second, module.PreparedCards[0]);
            Assert.Equal(CardZone.Discard, first.Zone);
            Assert.False(module.IsMarked(first));
            Assert.True(module.IsMarked(second));
            Assert.Equal(1, CountModuleEvents(world, "counter.replaced"));
        }

        [Test]
        public static void IncreasedCapacityKeepsMultipleCardsAndReplacesFifo()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0, hp: 20);
            CounterModule module = AddModule(world, 1);
            module.IncreaseCapacity(1);
            world.Engine.StartBattle();
            ActionInstance first = GiveMarked(world, module, TestCards.Noop("A", 0));
            ActionInstance second = GiveMarked(world, module, TestCards.Noop("B", 0));
            ActionInstance third = GiveMarked(world, module, TestCards.Noop("C", 0));

            world.Engine.PlayCard(first.InstanceId);
            world.Engine.PlayCard(second.InstanceId);
            Assert.SequenceEqual(new[] { first, second }, module.PreparedCards);

            world.Engine.PlayCard(third.InstanceId);
            Assert.SequenceEqual(new[] { second, third }, module.PreparedCards);
            Assert.Equal(CardZone.Discard, first.Zone);
            Assert.False(module.IsMarked(first));
            Assert.True(module.IsMarked(second));
            Assert.True(module.IsMarked(third));
        }

        [Test]
        public static void RoundEndPurgesUntriggeredPreparedCards()
        {
            var world = new TestWorld();
            world.FillDeck(10);
            world.AddEnemy(3, 0, hp: 20);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            ActionInstance card = GiveMarked(world, module, TestCards.Noop("waiting", 0));
            world.Engine.PlayCard(card.InstanceId);
            Assert.Equal(1, module.PreparedCards.Count);

            world.Engine.EndPlayerTurn();

            Assert.Empty(module.PreparedCards);
            Assert.Equal(CardZone.Discard, card.Zone);
            Assert.False(module.IsMarked(card));
            Assert.Equal(1, CountModuleEvents(world, "counter.purged"));
        }

        [Test]
        public static void PreparedXCostIsLockedAtPreparationAndUsedOnTrigger()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            double capturedX = -1;
            var definition = new ActionDefinition
            {
                Id = "x_counter",
                Name = "x_counter",
                Category = ActionCategory.Attack,
                CostKind = CardCostKind.X,
                BaseCost = 0,
                TargetMode = TargetMode.SingleEnemy,
                Range = 5
            };
            definition.AddEffect(new DelegateInstruction(delegate(EffectContext context)
            {
                capturedX = context.X;
                context.Engine.Damage.Deal(new DamageSegment
                {
                    Target = context.TargetUnit,
                    Source = context.Actor,
                    Amount = (int)(context.X / 4),
                    Type = DamageType.Normal,
                    Origin = DamageOrigin.CardEffect
                });
            }));
            ActionInstance card = GiveMarked(world, module, definition);

            world.Engine.PlayCard(card.InstanceId);
            Assert.Equal(0, world.Engine.TimeRuler.Current);
            Assert.Equal(50d, card.LockedX);
            Assert.Equal(1, module.PreparedCards.Count);

            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("hit",
                new EnemyAttackStep(TestCards.Disk("hit", 1, 6))));
            world.Engine.EndPlayerTurn();

            Assert.Equal(50d, capturedX);
            Assert.Equal(8, enemy.Hp);
            Assert.Equal(40, world.Player.Hp);
        }

        [Test]
        public static void CounterCardCanMovePlayerWhileTriggeringSegmentIsCancelled()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            var definition = new ActionDefinition
            {
                Id = "counter_blink",
                Name = "counter_blink",
                Category = ActionCategory.Insight,
                BaseCost = 0,
                TargetMode = TargetMode.SingleEnemy,
                Range = 5
            };
            definition.AddEffect(BasicEffects.Teleport, new TeleportParameters(world.CellId(0, 1)));
            ActionInstance card = GiveMarked(world, module, definition);
            world.Engine.PlayCard(card.InstanceId);
            var region = TestCards.Cells("hit", new RegionCellSpec(-1, 0, 4));
            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("hit", new EnemyAttackStep(region)));

            world.Engine.EndPlayerTurn();

            Assert.Equal(40, world.Player.Hp);
            Assert.Equal(world.CellId(0, 1), world.Player.CellId);
            Assert.Empty(module.PreparedCards);
            Assert.Equal(1, CountModuleEvents(world, "counter.triggered"));
        }

        [Test]
        public static void PreparedMoveCardExecutesRecordedPathWhenTriggered()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            ActionInstance card = GiveMarked(world, module, TestCards.MoveCard("counter_move", 0, 1));
            int destination = world.CellId(0, 1);

            world.Engine.PlayCard(card.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int> { destination }
            });

            Assert.Equal(CardZone.Prepared, card.Zone);
            Assert.Equal(world.CellId(0, 0), world.Player.CellId,
                "A prepared movement card must not move before it triggers.");

            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("hit",
                new EnemyAttackStep(TestCards.Cells("hit", new RegionCellSpec(-1, 0, 4)))));
            world.Engine.EndPlayerTurn();

            Assert.Equal(40, world.Player.Hp);
            Assert.Equal(destination, world.Player.CellId,
                "The recorded path must be executed when the prepared card triggers.");
            Assert.Empty(module.PreparedCards);
            Assert.Equal(1, CountModuleEvents(world, "counter.triggered"));
        }

        [Test]
        public static void OtherSegmentsAtNewLocationStillResolveAfterCounterMove()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            var definition = new ActionDefinition
            {
                Id = "counter_blink",
                Name = "counter_blink",
                Category = ActionCategory.Insight,
                BaseCost = 0,
                TargetMode = TargetMode.SingleEnemy,
                Range = 5
            };
            definition.AddEffect(BasicEffects.Teleport, new TeleportParameters(world.CellId(0, 1)));
            ActionInstance card = GiveMarked(world, module, definition);
            world.Engine.PlayCard(card.InstanceId);
            var region = TestCards.Cells("two_cells",
                new RegionCellSpec(-1, 0, 4),
                new RegionCellSpec(-1, 1, 5));
            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("attack", new EnemyAttackStep(region)));

            world.Engine.EndPlayerTurn();

            Assert.Equal(world.CellId(0, 1), world.Player.CellId);
            Assert.Equal(35, world.Player.Hp, "The later segment at the new cell hits; the triggering segment does not.");
            Assert.Equal(1, CountModuleEvents(world, "counter.triggered"));
        }

        [Test]
        public static void CounterCardWithExhaustKeywordStillGoesToDiscardWhenTriggered()
        {
            var world = new TestWorld();
            world.FillDeck(10);
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            ActionInstance card = GiveMarked(world, module, TestCards.DamageSingle("exhaust_counter", 0, 3, exhaust: true));
            world.Engine.PlayCard(card.InstanceId);
            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("hit",
                new EnemyAttackStep(TestCards.Disk("hit", 1, 6))));

            world.Engine.EndPlayerTurn();

            Assert.Equal(17, enemy.Hp);
            Assert.Equal(CardZone.Discard, card.Zone);
            Assert.Empty(world.Engine.Cards.ExhaustPile);
        }

        [Test]
        public static void CounterDoesNotTriggerForDamageToADecoy()
        {
            var world = new TestWorld();
            BattleUnit decoy = world.Engine.AddUnit("Decoy", Team.Player, UnitKind.Decoy, 10, 0, 0, world.CellId(1, 0));
            BattleUnit enemy = world.AddEnemy(2, 0, hp: 20);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            ActionInstance card = GiveMarked(world, module, TestCards.Noop("waiting", 0));
            world.Engine.PlayCard(card.InstanceId);
            var region = TestCards.Cells("decoy_hit", new RegionCellSpec(-1, 0, 6));
            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("attack", new EnemyAttackStep(region)));

            world.Engine.EndPlayerTurn();

            Assert.Equal(4, decoy.Hp);
            Assert.Equal(40, world.Player.Hp);
            Assert.Equal(0, CountModuleEvents(world, "counter.triggered"));
            Assert.Equal(1, CountModuleEvents(world, "counter.purged"));
        }

        [Test]
        public static void StartedAttackContinuesAfterCounterKillsAttacker()
        {
            var world = new TestWorld();
            BattleUnit attacker = world.AddEnemy(1, 0, hp: 6, speed: 2);
            BattleUnit other = world.AddEnemy(3, 0, hp: 20, speed: 1);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            ActionInstance card = GiveMarked(world, module, TestCards.DamageSingle("counter_6", 0, 6));
            world.Engine.PlayCard(card.InstanceId);
            var region = TestCards.Cells("two", new RegionCellSpec(-1, 0, 2, 2));
            world.Engine.SetEnemyIntent(attacker.Id, new EnemyIntent("attack", new EnemyAttackStep(region)));

            world.Engine.EndPlayerTurn();

            Assert.False(attacker.IsAlive);
            Assert.True(other.IsAlive);
            Assert.Equal(38, world.Player.Hp);
            Assert.Equal(BattlePhase.PlayerTurn, world.Engine.Phase);
            Assert.Equal(BattleOutcome.None, world.Engine.Outcome);
        }

        [Test]
        public static void MarkRequiresHandAndRejectsDuplicateWhileMarked()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0, hp: 20);
            CounterModule module = AddModule(world);
            world.Engine.StartBattle();
            ActionInstance card = world.GiveCard(TestCards.Noop("A", 0));

            Assert.True(module.MarkForCounter(card));
            Assert.False(module.MarkForCounter(card));
            world.Engine.PlayCard(card.InstanceId);
            Assert.False(module.MarkForCounter(card), "A prepared card is no longer in hand.");
        }
    }
}
