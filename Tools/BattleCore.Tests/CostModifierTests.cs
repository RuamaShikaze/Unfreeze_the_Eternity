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
        public static void SetToZeroOverridesPercentAndXCostIsUnaffected()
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
            Assert.Equal(50, world.Engine.CalculateCost(world.Engine.Cards.CreateCard(xCost)),
                "X cost always equals the remaining time ruler and ignores cost modifiers.");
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
            draw2.AddEffect(new DrawCardsInstruction(2));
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
