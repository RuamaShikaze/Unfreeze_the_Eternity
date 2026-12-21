using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;

namespace BattleCore.Tests
{
    internal static class ExpandedPrimitiveTests
    {
        [Test]
        public static void DrawToHandSizeFillsHandAndRespectsHandLimit()
        {
            var world = new TestWorld();
            world.FillDeck(15);
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();

            ActionDefinition drawToEight = TestCards.Noop("draw_to_eight", 0);
            drawToEight.AddEffect(BasicEffects.DrawToHandSize, new DrawToHandSizeParameters(8));
            ActionInstance first = world.GiveCard(drawToEight);
            world.Engine.PlayCard(first.InstanceId);
            Assert.Equal(8, world.Engine.Cards.Hand.Count);

            ActionDefinition drawToTwelve = TestCards.Noop("draw_to_twelve", 0);
            drawToTwelve.AddEffect(BasicEffects.DrawToHandSize, new DrawToHandSizeParameters(12));
            ActionInstance second = world.GiveCard(drawToTwelve);
            world.Engine.PlayCard(second.InstanceId);
            Assert.Equal(10, world.Engine.Cards.Hand.Count,
                "Hand limit still caps draw-to-hand-size.");
        }

        [Test]
        public static void DiscardAllHandBindsDiscardedCountForLaterEffects()
        {
            var world = new TestWorld();
            ActionDefinition filler = TestCards.Noop("filler", 0);
            BattleUnit enemy = world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();
            world.GiveCard(filler);
            world.GiveCard(filler);
            world.GiveCard(filler);

            ActionDefinition card = TestCards.Noop("discard_then_hit", 0, TargetMode.SingleEnemy, range: 5);
            card.AddEffect(BasicEffects.DiscardAllHand, new DiscardAllHandParameters("x"));
            card.AddEffect(
                BasicEffects.DamageSingle,
                new DamageSingleParameters(ValueExpression.Variable("x"), DamageType.Normal));
            ActionInstance played = world.GiveCard(card);
            world.Engine.PlayCard(played.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });

            Assert.Equal(17, enemy.Hp, "Three discarded cards should produce three damage.");
            Assert.Equal(0, world.Engine.Cards.Hand.Count);
            Assert.Equal(3, world.Engine.Cards.DiscardPile.Count - 1);
        }

        [Test]
        public static void ExhaustHandCardsByTagBindsCount()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();
            ActionDefinition target = TestCards.Noop("01015", 0);
            world.GiveCard(target);
            world.GiveCard(target);
            world.GiveCard(TestCards.Noop("other_hand_card", 0));

            ActionDefinition card = TestCards.Noop("exhaust_tag", 0, TargetMode.SingleEnemy, range: 5);
            card.AddEffect(
                BasicEffects.ExhaustHandCardsByTag,
                new ExhaustHandCardsByTagParameters("01015", "x"));
            card.AddEffect(
                BasicEffects.DamageSingle,
                new DamageSingleParameters(ValueExpression.Variable("x") * 2, DamageType.Normal));
            ActionInstance played = world.GiveCard(card);
            world.Engine.PlayCard(played.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });

            Assert.Equal(16, enemy.Hp);
            Assert.Equal(2, world.Engine.Cards.ExhaustPile.Count);
            Assert.Equal(1, world.Engine.Cards.Hand.Count);
        }

        [Test]
        public static void ExhaustSelectedHandCardsBindsCount()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();
            ActionInstance first = world.GiveCard(TestCards.Noop("first", 0));
            ActionInstance second = world.GiveCard(TestCards.Noop("second", 0));
            ActionInstance untouched = world.GiveCard(TestCards.Noop("untouched", 0));

            ActionDefinition card = TestCards.Noop("exhaust_selected", 0, TargetMode.SingleEnemy, range: 5);
            card.AddEffect(
                BasicEffects.ExhaustSelectedHandCards,
                new ExhaustSelectedHandCardsParameters("x", 1, -1));
            card.AddEffect(
                BasicEffects.DamageSingle,
                new DamageSingleParameters(ValueExpression.Variable("x") * 3, DamageType.Normal));
            ActionInstance played = world.GiveCard(card);
            world.Engine.PlayCard(played.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = enemy.Id,
                SelectedCardIds = new List<int> { first.InstanceId, second.InstanceId }
            });

            Assert.Equal(14, enemy.Hp);
            Assert.Equal(2, world.Engine.Cards.ExhaustPile.Count);
            Assert.Equal(CardZone.Hand, untouched.Zone);
        }

        [Test]
        public static void ExhaustSelectedHandCardsRequiresMinimumSelection()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            ActionDefinition card = TestCards.Noop("needs_selection", 0);
            card.AddEffect(
                BasicEffects.ExhaustSelectedHandCards,
                new ExhaustSelectedHandCardsParameters("x", 1, -1));
            ActionInstance played = world.GiveCard(card);

            Assert.Throws<BattleRuleException>(() => world.Engine.PlayCard(played.InstanceId));
        }

        [Test]
        public static void MoveWithDamagePassesThroughAndDamagesEachTraversedCell()
        {
            var world = new TestWorld(radius: 4);
            BattleUnit first = world.AddEnemy(1, 0, hp: 20);
            BattleUnit second = world.AddEnemy(2, 0, hp: 20);
            world.Engine.StartBattle();
            ActionDefinition card = TestCards.Noop("plasma_dash", 0);
            card.AddEffect(
                BasicEffects.MoveWithDamage,
                new MoveWithDamageParameters(3, ValueExpression.Constant(4), DamageType.Emp,
                    Team.Enemy, passThroughUnits: true));
            ActionInstance played = world.GiveCard(card);
            List<int> path = new List<int> { world.CellId(1, 0), world.CellId(2, 0), world.CellId(3, 0) };

            world.Engine.PlayCard(played.InstanceId, new ActionPlayRequest { MovePath = path });

            Assert.Equal(world.CellId(3, 0), world.Player.CellId);
            Assert.Equal(18, first.Hp);
            Assert.Equal(18, second.Hp);
            Assert.Equal(3, ActionEffectQueries.TotalMoveSteps(card));
            Assert.True((ActionEffectQueries.GetMovementTraits(card) & MovementTraits.Ghost) != 0);
        }

        [Test]
        public static void RefundTimeRulerAddsTime()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            ActionDefinition card = TestCards.Noop("refund", 10);
            card.AddEffect(BasicEffects.RefundTimeRuler, new RefundTimeRulerParameters(2));
            ActionInstance played = world.GiveCard(card);

            world.Engine.PlayCard(played.InstanceId);

            Assert.Equal(42, world.Engine.TimeRuler.Current);
        }

        [Test]
        public static void SetInstanceCostChangesFutureCostOnlyForThatInstance()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            ActionDefinition card = TestCards.Noop("discount_self", 10);
            card.AddEffect(BasicEffects.SetInstanceCost, new SetInstanceCostParameters(0));
            ActionInstance played = world.GiveCard(card);
            ActionInstance other = world.GiveCard(card);

            world.Engine.PlayCard(played.InstanceId);

            Assert.Equal(0, played.InstanceCostOverride ?? -1);
            Assert.Equal(0, world.Engine.CalculateCost(played));
            Assert.Null(other.InstanceCostOverride);
            Assert.Equal(10, world.Engine.CalculateCost(other));
        }

        [Test]
        public static void SummonUnitCreatesStatisticsTauntAndTemporaryLifetime()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            ActionDefinition card = TestCards.Noop("summon_decoy", 0, TargetMode.Cell, range: 2);
            card.AddEffect(
                BasicEffects.SummonUnit,
                new SummonUnitParameters(
                    UnitKind.Decoy,
                    Team.Player,
                    maxHp: 1,
                    shield: 0,
                    speed: 0,
                    taunt: true,
                    tauntRadius: 1,
                    durationRounds: 2,
                    name: "诱饵"));
            ActionInstance played = world.GiveCard(card);
            int targetCell = world.CellId(2, 0);

            world.Engine.PlayCard(played.InstanceId, new ActionPlayRequest { TargetCellId = targetCell });

            BattleUnit decoy = world.Engine.Board.GetUnitAt(targetCell);
            Assert.NotNull(decoy);
            Assert.Equal(Team.Player, decoy.Team);
            Assert.Equal(UnitKind.Decoy, decoy.Kind);
            Assert.Equal(1, decoy.MaxHp);
            Assert.Equal(0, decoy.Speed);
            Assert.Equal(2, decoy.RemainingRounds);
            Assert.True(decoy.HasStatus("taunt"));
            Assert.Equal(1, decoy.GetStatusStacks("taunt"));

            world.Engine.EndPlayerTurn();
            Assert.True(decoy.IsAlive);
            Assert.Equal(1, decoy.RemainingRounds);
            world.Engine.EndPlayerTurn();
            Assert.False(decoy.IsAlive);
            Assert.Null(world.Engine.Board.GetUnitAt(targetCell));
            Assert.Equal(0, decoy.RemainingRounds);
        }

        [Test]
        public static void TeleportToTargetCellUsesChosenCenter()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            ActionDefinition card = TestCards.Noop("blink_target", 0, TargetMode.Cell, range: 3);
            card.AddEffect(BasicEffects.Teleport, TeleportParameters.ToTargetCell());
            ActionInstance played = world.GiveCard(card);
            int targetCell = world.CellId(2, 0);

            world.Engine.PlayCard(played.InstanceId, new ActionPlayRequest { TargetCellId = targetCell });

            Assert.Equal(targetCell, world.Player.CellId);
        }

        [Test]
        public static void CounterCapacityPrimitiveIncreasesPreparedQueueCapacity()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            var module = new CounterModule(world.Engine, 1);
            ActionDefinition card = TestCards.Noop("counter_capacity", 0);
            card.AddEffect(
                CounterEffects.IncreaseCapacity,
                new CounterCapacityParameters(1));
            ActionInstance played = world.GiveCard(card);

            world.Engine.PlayCard(played.InstanceId);

            Assert.Equal(2, module.Capacity);
        }
    }
}
