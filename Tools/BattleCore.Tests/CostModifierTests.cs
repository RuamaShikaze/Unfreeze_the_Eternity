using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace BattleCore.Tests
{
    internal static class CostModifierTests
    {
        [Test]
        public static void PercentModifiersStackAdditivelyAndRoundDown()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            world.Engine.AddTurnCostModifier(CostModifierKind.Percent, -20, "test");
            world.Engine.AddTurnCostModifier(CostModifierKind.Percent, -20, "test");

            Assert.Equal(9, world.Engine.CalculateCost(world.Engine.Cards.CreateCard(TestCards.Noop("c15", 15))));
            Assert.Equal(3, world.Engine.CalculateCost(world.Engine.Cards.CreateCard(TestCards.Noop("c5", 5))));
            Assert.Equal(6, world.Engine.CalculateCost(world.Engine.Cards.CreateCard(TestCards.Noop("c11", 11))));

            world.Engine.AddTurnCostModifier(CostModifierKind.Flat, -2, "test");
            Assert.Equal(7, world.Engine.CalculateCost(world.Engine.Cards.CreateCard(TestCards.Noop("c15b", 15))));
        }

        [Test]
        public static void SetToZeroOverridesPercentForFixedAndXCost()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            world.Engine.AddTurnCostModifier(CostModifierKind.Percent, 50, "test");
            world.Engine.AddTurnCostModifier(CostModifierKind.SetToZero, 0, "test");

            Assert.Equal(0, world.Engine.CalculateCost(world.Engine.Cards.CreateCard(TestCards.Noop("free", 15))));

            var xCost = new ActionDefinition
            {
                Id = "xcost",
                Name = "xcost",
                CostKind = CardCostKind.X,
                BaseCost = 0,
                TargetMode = TargetMode.Self
            };
            ActionInstance xCard = world.Engine.Cards.CreateCard(xCost);
            Assert.Equal(0, world.Engine.CalculateCost(xCard),
                "Set-to-zero also zeros an X-cost action's payment.");
            Assert.Equal(0d, world.Engine.CalculateXValue(xCard),
                "X is zero when the turn cost is set to zero.");
        }

        [Test]
        public static void XCostModifierProducesFractionalPreModifierX()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            world.Engine.AddTurnCostModifier(CostModifierKind.Percent, -20, "test");

            var xCost = new ActionDefinition
            {
                Id = "xcost_percent",
                Name = "xcost_percent",
                CostKind = CardCostKind.X,
                BaseCost = 0,
                TargetMode = TargetMode.Self
            };
            ActionInstance card = world.Engine.Cards.CreateCard(xCost);

            Assert.Equal(50, world.Engine.CalculateCost(card),
                "An X-cost action still spends the remaining ruler in the normal case.");
            Assert.Equal(62.5d, world.Engine.CalculateXValue(card),
                "The -20% modifier makes the pre-modification X 62.5.");
        }

        [Test]
        public static void XCostEffectUsesModifiedXAndFloorsFinalDamage()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(2, 0, hp: 20);
            world.Engine.StartBattle();
            world.Engine.AddTurnCostModifier(CostModifierKind.Percent, -20, "test");
            var definition = new ActionDefinition
            {
                Id = "xcost_damage",
                Name = "xcost_damage",
                Category = ActionCategory.Attack,
                CostKind = CardCostKind.X,
                BaseCost = 0,
                TargetMode = TargetMode.SingleEnemy,
                Range = 5
            };
            definition.AddEffect(
                BasicEffects.DamageSingle,
                new DamageSingleParameters(ValueExpression.X / 4, DamageType.Normal));
            ActionInstance card = world.GiveCard(definition);

            world.Engine.PlayCard(card.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });

            Assert.Equal(0, world.Engine.TimeRuler.Current);
            Assert.Equal(5, enemy.Hp, "X=62.5, X/4=15.625 floors to 15 damage.");
        }

        [Test]
        public static void XCostFlatModifierAdjustsPreModifierX()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            world.Engine.AddTurnCostModifier(CostModifierKind.Flat, 5, "test");

            var xCost = new ActionDefinition
            {
                Id = "xcost_flat",
                Name = "xcost_flat",
                CostKind = CardCostKind.X,
                BaseCost = 0,
                TargetMode = TargetMode.Self
            };
            ActionInstance card = world.Engine.Cards.CreateCard(xCost);

            Assert.Equal(50, world.Engine.CalculateCost(card));
            Assert.Equal(45d, world.Engine.CalculateXValue(card));
        }

        [Test]
        public static void TurnScopedModifiersApplyToLaterCardsAndClearAtTurnEnd()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            world.Engine.AddTurnCostModifier(CostModifierKind.Percent, -20, "test");
            world.Engine.AddTurnCostModifier(CostModifierKind.SetToZero, 0, "test");
            ActionInstance laterCard = world.GiveCard(TestCards.Noop("later", 15));
            Assert.Equal(0, world.Engine.CalculateCost(laterCard));

            world.Engine.EndPlayerTurn();

            ActionInstance nextTurnCard = world.GiveCard(TestCards.Noop("later2", 15));
            Assert.Equal(15, world.Engine.CalculateCost(nextTurnCard));
            Assert.Empty(world.Engine.TurnState.CostModifiers);
        }

        [Test]
        public static void DrawBlockStopsOnlyPileDrawsAndClearsNextTurn()
        {
            var world = new TestWorld();
            world.FillDeck(10);
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            ActionDefinition draw2 = TestCards.Noop("draw2", 0);
            draw2.AddEffect(BasicEffects.DrawCards, new DrawCardsParameters(2));
            ActionInstance card = world.GiveCard(draw2);
            int handBefore = world.Engine.Cards.Hand.Count;
            int drawnEventsBefore = world.EventsOfType(BattleEventType.CardDrawn).Count;
            world.Engine.BlockDrawThisTurn();

            world.Engine.PlayCard(card.InstanceId);

            Assert.Equal(handBefore - 1, world.Engine.Cards.Hand.Count);
            Assert.Equal(drawnEventsBefore, world.EventsOfType(BattleEventType.CardDrawn).Count);

            ActionInstance generated = world.GiveCard(TestCards.Noop("generated", 0));
            Assert.Equal(CardZone.Hand, generated.Zone, "Generation is not subject to draw blocking.");
            Assert.Equal(handBefore, world.Engine.Cards.Hand.Count);

            world.Engine.EndPlayerTurn();

            Assert.False(world.Engine.TurnState.DrawBlockedThisTurn);
            Assert.Equal(5, world.Engine.Cards.Hand.Count, "The next turn draws normally.");
        }

        [Test]
        public static void CardsGainedWithFullHandGoToDiscard()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            for (int i = 0; i < 10; i++)
            {
                world.GiveCard(TestCards.Noop("hand" + i, 0));
            }
            Assert.Equal(10, world.Engine.Cards.Hand.Count);

            ActionInstance generated = world.Engine.Cards.CreateCard(TestCards.Noop("overflow", 0));
            world.Engine.Cards.AddToHand(generated);

            Assert.Equal(10, world.Engine.Cards.Hand.Count);
            Assert.Equal(CardZone.Discard, generated.Zone);
            Assert.Contains(world.Engine.Cards.DiscardPile, generated);
        }
    }
}
