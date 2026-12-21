using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace BattleCore.Tests
{
    internal static class DeckTests
    {
        [Test]
        public static void HandLimitStopsDrawingWithoutDiscardingCards()
        {
            var world = new TestWorld();
            world.FillDeck(20);
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            for (int i = 0; i < 5; i++)
            {
                world.GiveCard(TestCards.Noop("extra" + i, 0));
            }
            Assert.Equal(10, world.Engine.Cards.Hand.Count);
            int drawPileBefore = world.Engine.Cards.DrawPile.Count;

            IReadOnlyList<ActionInstance> drawn = world.Engine.Cards.Draw(3);

            Assert.Equal(0, drawn.Count);
            Assert.Equal(10, world.Engine.Cards.Hand.Count);
            Assert.Equal(drawPileBefore, world.Engine.Cards.DrawPile.Count);
            Assert.True(world.EventsOfType(BattleEventType.DrawStopped).Count > 0);
        }

        [Test]
        public static void DrawStopsWhenBothPilesAreEmpty()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();

            IReadOnlyList<ActionInstance> drawn = world.Engine.Cards.Draw(3);

            Assert.Equal(0, drawn.Count);
            Assert.Empty(world.Engine.Cards.Hand);
        }

        [Test]
        public static void EmptyDrawPileShufflesDiscardDeterministically()
        {
            string firstRun = DrawSixAfterShuffle(4242);
            string secondRun = DrawSixAfterShuffle(4242);
            Assert.Equal(firstRun, secondRun);

            var world = new TestWorld(addPlayer: false, seed: 4242);
            var all = new List<int>();
            for (int i = 0; i < 6; i++)
            {
                ActionDefinition definition = TestCards.Noop("card" + i, 0);
                ActionInstance card = world.Engine.Cards.CreateCard(definition);
                if (i < 3)
                {
                    world.Engine.Cards.AddToDrawPile(card);
                }
                else
                {
                    world.Engine.Cards.Discard(card);
                }
            }

            IReadOnlyList<ActionInstance> drawn = world.Engine.Cards.Draw(6);

            Assert.Equal(6, drawn.Count);
            Assert.Empty(world.Engine.Cards.DrawPile);
            Assert.Empty(world.Engine.Cards.DiscardPile);
            Assert.Equal(6, world.Engine.Cards.Hand.Count);
            Assert.True(world.EventsOfType(BattleEventType.DeckShuffled).Count > 0);
        }

        private static string DrawSixAfterShuffle(int seed)
        {
            var world = new TestWorld(addPlayer: false, seed: seed);
            var created = new List<ActionInstance>();
            for (int i = 0; i < 6; i++)
            {
                created.Add(world.Engine.Cards.CreateCard(TestCards.Noop("card" + i, 0)));
            }
            world.Engine.Cards.AddToDrawPile(created[0]);
            world.Engine.Cards.AddToDrawPile(created[1]);
            world.Engine.Cards.AddToDrawPile(created[2]);
            world.Engine.Cards.Discard(created[3]);
            world.Engine.Cards.Discard(created[4]);
            world.Engine.Cards.Discard(created[5]);
            IReadOnlyList<ActionInstance> drawn = world.Engine.Cards.Draw(6);
            var ids = new List<string>();
            for (int i = 0; i < drawn.Count; i++)
            {
                ids.Add(drawn[i].Definition.Id);
            }
            return string.Join(",", ids);
        }

        [Test]
        public static void ExhaustAndEquipmentDispositions()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();

            var exhaustDef = TestCards.Noop("exhaust_card", 0);
            exhaustDef.Exhaust = true;
            ActionInstance exhaustCard = world.GiveCard(exhaustDef);
            var equipmentDef = TestCards.Noop("equipment_card", 0);
            equipmentDef.Category = ActionCategory.Equipment;
            ActionInstance equipmentCard = world.GiveCard(equipmentDef);

            world.Engine.PlayCard(exhaustCard.InstanceId);
            world.Engine.PlayCard(equipmentCard.InstanceId);

            Assert.Equal(CardZone.Exhaust, exhaustCard.Zone);
            Assert.Contains(world.Engine.Cards.ExhaustPile, exhaustCard);
            Assert.Equal(CardZone.Attached, equipmentCard.Zone);
            Assert.Contains(world.Engine.Cards.Attached, equipmentCard);
            Assert.Empty(world.Engine.Cards.DiscardPile);
        }

        [Test]
        public static void EffectCanReturnActionToTopOfDrawPile()
        {
            var world = new TestWorld();
            world.FillDeck(8);
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            ActionDefinition definition = TestCards.Noop("return_me", 0);
            definition.AddEffect(
                BasicEffects.SetDisposition,
                new SetDispositionParameters(CardDisposition.ReturnToDrawPileTop));
            ActionInstance card = world.GiveCard(definition);

            world.Engine.PlayCard(card.InstanceId);

            Assert.Equal(CardZone.Draw, card.Zone);
            Assert.Equal(card.InstanceId, world.Engine.Cards.DrawPile[0].InstanceId);
        }

        [Test]
        public static void PlayedCountIsIncrementedBeforeOwnEffectAndExcludesSelfInContext()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            var observations = new List<string>();
            ActionDefinition definition = TestCards.Noop("counter_card", 0);
            definition.AddEffect(new DelegateInstruction(delegate(EffectContext context)
            {
                observations.Add(context.Engine.TurnState.CardsPlayedThisTurn + ":" + context.PlayedCardsBeforeThisCard);
            }));
            ActionInstance first = world.GiveCard(definition);
            ActionInstance second = world.GiveCard(definition);

            world.Engine.PlayCard(first.InstanceId);
            world.Engine.PlayCard(second.InstanceId);

            Assert.SequenceEqual(new[] { "1:0", "2:1" }, observations);
        }

        [Test]
        public static void StatusDurationsTickAtRoundEndAndPermanentStatusStays()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            BattleUnit enemy = world.Engine.GetAliveEnemies()[0];
            world.Engine.AddStatus(enemy, "mark", 2, 1, world.Player);
            world.Engine.AddStatus(enemy, "permanent", -1, 1, world.Player);
            Assert.True(enemy.HasStatus("mark"));

            world.Engine.EndPlayerTurn();
            Assert.True(enemy.HasStatus("mark"));
            Assert.Equal(2, enemy.Statuses.Count);
            Assert.Equal(1, enemy.Statuses[0].RemainingRounds);

            world.Engine.EndPlayerTurn();
            Assert.False(enemy.HasStatus("mark"));
            Assert.True(enemy.HasStatus("permanent"));
            Assert.Equal(1, enemy.Statuses.Count);
        }
    }
}
