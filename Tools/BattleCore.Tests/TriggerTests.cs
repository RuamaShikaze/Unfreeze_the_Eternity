using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace BattleCore.Tests
{
    internal static class TriggerTests
    {
        [Test]
        public static void CardPlayedTriggerFiresBeforeOwnEffectAndDoesNotCountItsOwnCard()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            var order = new List<string>();

            ActionDefinition installer = TestCards.Noop("installer", 0);
            installer.AddEffect(new DelegateInstruction(delegate(EffectContext context)
            {
                order.Add("installer-effect");
                context.Engine.Triggers.Add(
                    TriggerType.CardPlayed,
                    TriggerLifetime.Battle,
                    delegate(BattleTriggerContext trigger)
                    {
                        order.Add("trigger:" + trigger.PlayedAction.Definition.Id);
                    },
                    context.Action,
                    context.Actor);
            }));

            ActionDefinition second = TestCards.Noop("second", 0);
            second.AddEffect(new DelegateInstruction(delegate(EffectContext context)
            {
                order.Add("second-effect");
            }));
            ActionInstance firstCard = world.GiveCard(installer);
            ActionInstance secondCard = world.GiveCard(second);

            world.Engine.PlayCard(firstCard.InstanceId);
            Assert.SequenceEqual(new[] { "installer-effect" }, order);

            world.Engine.PlayCard(secondCard.InstanceId);
            Assert.SequenceEqual(
                new[] { "installer-effect", "trigger:second", "second-effect" },
                order);
        }

        [Test]
        public static void CardResolvedTriggerDoesNotCountItsOwnInstallingCard()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            int fired = 0;
            ActionDefinition installer = TestCards.Noop("installer", 0);
            installer.AddEffect(new DelegateInstruction(delegate(EffectContext context)
            {
                context.Engine.Triggers.Add(
                    TriggerType.CardResolved,
                    TriggerLifetime.Battle,
                    delegate(BattleTriggerContext trigger) { fired++; },
                    context.Action,
                    context.Actor);
            }));
            ActionInstance firstCard = world.GiveCard(installer);
            ActionInstance secondCard = world.GiveCard(TestCards.Noop("second", 0));

            world.Engine.PlayCard(firstCard.InstanceId);
            Assert.Equal(0, fired);
            world.Engine.PlayCard(secondCard.InstanceId);
            Assert.Equal(1, fired);
        }

        [Test]
        public static void TurnScopedTriggerIsRemovedAtTurnEnd()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            int fired = 0;
            world.Engine.Triggers.Add(
                TriggerType.CardPlayed,
                TriggerLifetime.Turn,
                delegate(BattleTriggerContext trigger) { fired++; });
            ActionInstance first = world.GiveCard(TestCards.Noop("first", 0));
            world.Engine.PlayCard(first.InstanceId);
            Assert.Equal(1, fired);

            world.Engine.EndPlayerTurn();
            ActionInstance second = world.GiveCard(TestCards.Noop("second", 0));
            world.Engine.PlayCard(second.InstanceId);

            Assert.Equal(1, fired);
        }
    }
}
