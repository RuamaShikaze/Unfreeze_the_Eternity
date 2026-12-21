using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace BattleCore.Tests
{
    internal static class TurnFlowTests
    {
        [Test]
        public static void StartTurnResetsTimeRulerAndDrawsFive()
        {
            var world = new TestWorld();
            world.FillDeck(10);
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();

            Assert.Equal(1, world.Engine.TurnNumber);
            Assert.Equal(50, world.Engine.TimeRuler.Current);
            Assert.Equal(5, world.Engine.Cards.Hand.Count);

            IReadOnlyList<BattleEvent> events = world.Engine.Events.Events;
            int battleStarted = -1;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == BattleEventType.BattleStarted)
                {
                    battleStarted = i;
                    break;
                }
            }
            Assert.True(battleStarted >= 0);
            Assert.Equal(BattleEventType.TimeRulerReset, events[battleStarted + 1].Type);
            Assert.Equal(BattleEventType.TurnStarted, events[battleStarted + 2].Type);
            Assert.Equal(BattleEventType.CardDrawn, events[battleStarted + 3].Type);
        }

        [Test]
        public static void TurnStartedEffectsRunBeforeOpeningDraw()
        {
            var world = new TestWorld();
            world.FillDeck(10);
            world.AddEnemy(3, 0);
            ActionDefinition token = TestCards.Noop("token", 0);
            int handSizeAtTrigger = -1;
            world.Engine.Triggers.Add(TriggerType.TurnStarted, TriggerLifetime.Battle, delegate(BattleTriggerContext context)
            {
                handSizeAtTrigger = context.Engine.Cards.Hand.Count;
                ActionInstance card = context.Engine.Cards.CreateCard(token);
                context.Engine.Cards.AddToHand(card);
            });

            world.Engine.StartBattle();

            Assert.Equal(0, handSizeAtTrigger, "The opening draw must happen after turn-start effects.");
            Assert.Equal(6, world.Engine.Cards.Hand.Count);
            Assert.Equal("token", world.Engine.Cards.Hand[0].Definition.Id);
            Assert.Equal("filler", world.Engine.Cards.Hand[1].Definition.Id);
        }

        [Test]
        public static void EndTurnDiscardsHandThenRunsEnemyPhaseBeforeNextTurn()
        {
            var world = new TestWorld();
            world.FillDeck(10);
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            world.Engine.StartBattle();
            world.Engine.SetEnemyIntent(enemy.Id, new EnemyIntent("attack",
                new EnemyAttackStep(TestCards.Disk("hit", 1, 3))));

            world.Engine.EndPlayerTurn();

            Assert.Equal(37, world.Player.Hp);
            Assert.Equal(2, world.Engine.TurnNumber);
            Assert.Equal(BattlePhase.PlayerTurn, world.Engine.Phase);
            Assert.Equal(50, world.Engine.TimeRuler.Current);
            Assert.Equal(5, world.Engine.Cards.Hand.Count);
            Assert.Equal(5, world.Engine.Cards.DiscardPile.Count);

            long damageSequence = -1;
            long nextTurnSequence = -1;
            IReadOnlyList<BattleEvent> events = world.Engine.Events.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == BattleEventType.Damage && events[i].UnitId == world.Player.Id)
                {
                    damageSequence = events[i].Sequence;
                }
                if (events[i].Type == BattleEventType.TurnStarted && events[i].Turn == 2)
                {
                    nextTurnSequence = events[i].Sequence;
                }
            }
            Assert.True(damageSequence > 0 && nextTurnSequence > damageSequence,
                "Enemy attack in turn 1 must resolve before turn 2 starts.");
        }

        [Test]
        public static void TimeRulerCanExceedBaseUpToConfiguredCap()
        {
            var world = new TestWorld(rules: new BattleRules { TimeRulerCap = 120 });
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            ActionInstance spend = world.GiveCard(TestCards.Noop("spend", 30));
            world.Engine.PlayCard(spend.InstanceId);
            Assert.Equal(20, world.Engine.TimeRuler.Current);

            world.Engine.TimeRuler.Add(30);
            Assert.Equal(50, world.Engine.TimeRuler.Current);
            world.Engine.TimeRuler.Add(20);
            Assert.Equal(70, world.Engine.TimeRuler.Current);
            world.Engine.TimeRuler.Add(5000);
            Assert.Equal(120, world.Engine.TimeRuler.Current);

            world.Engine.EndPlayerTurn();
            Assert.Equal(50, world.Engine.TimeRuler.Current, "The ruler resets at the next turn start.");
        }

        [Test]
        public static void PlayCardPaysCostDealsDamageAndDiscards()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();
            ActionInstance strike = world.GiveCard(TestCards.DamageSingle("strike", 15, 6));

            world.Engine.PlayCard(strike.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });

            Assert.Equal(35, world.Engine.TimeRuler.Current);
            Assert.Equal(14, enemy.Hp);
            Assert.Equal(CardZone.Discard, strike.Zone);
            Assert.Empty(world.Engine.Cards.Hand);
            Assert.Contains(world.Engine.Cards.DiscardPile, strike);
            List<BattleEvent> played = world.EventsOfType(BattleEventType.CardPlayed);
            Assert.Equal(1, played.Count);
            Assert.Equal(strike.InstanceId, played[0].CardInstanceId);
        }

        [Test]
        public static void XCostTakesAllRemainingTimeAndLocksX()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(2, 0, hp: 20);
            world.Engine.StartBattle();
            double capturedX = -1;
            var definition = new ActionDefinition
            {
                Id = "x_strike",
                Name = "x_strike",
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
            ActionInstance card = world.GiveCard(definition);

            world.Engine.PlayCard(card.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });

            Assert.Equal(50d, capturedX);
            Assert.Equal(0, world.Engine.TimeRuler.Current);
            Assert.Equal(8, enemy.Hp);
        }

        [Test]
        public static void InsufficientTimeRulerRejectsPlayWithoutPaying()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            ActionInstance card = world.GiveCard(TestCards.Noop("expensive", 60));
            int eventsBefore = world.Engine.Events.Events.Count;

            Assert.Throws<BattleRuleException>(delegate { world.Engine.PlayCard(card.InstanceId); });

            Assert.Equal(50, world.Engine.TimeRuler.Current);
            Assert.Equal(CardZone.Hand, card.Zone);
            Assert.Equal(eventsBefore, world.Engine.Events.Events.Count);
        }

        [Test]
        public static void ExternalEventCanEndBattle()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();

            world.Engine.EndBattle(BattleOutcome.EndedExternally, "retreat");

            Assert.Equal(BattlePhase.Ended, world.Engine.Phase);
            Assert.Equal(BattleOutcome.EndedExternally, world.Engine.Outcome);
            Assert.True(world.Engine.IsBattleEnded);
            List<BattleEvent> ended = world.EventsOfType(BattleEventType.BattleEnded);
            Assert.Equal(1, ended.Count);
            Assert.Equal(3, ended[0].Value);
            Assert.Throws<BattleRuleException>(delegate { world.Engine.EndPlayerTurn(); });
        }

        [Test]
        public static void KillingLastEnemyEndsBattleWithVictory()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(2, 0, hp: 5);
            world.Engine.StartBattle();
            ActionInstance card = world.GiveCard(TestCards.DamageSingle("finisher", 0, 10));

            world.Engine.PlayCard(card.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });

            Assert.False(enemy.IsAlive);
            Assert.Equal(BattlePhase.Ended, world.Engine.Phase);
            Assert.Equal(BattleOutcome.PlayerVictory, world.Engine.Outcome);
        }

        [Test]
        public static void PlayerDeathEndsBattleWithDefeat()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();

            world.Engine.Damage.Deal(new DamageSegment
            {
                Target = world.Player,
                Amount = 100,
                Type = DamageType.Normal,
                Origin = DamageOrigin.Other
            });

            Assert.Equal(0, world.Player.Hp);
            Assert.Equal(BattlePhase.Ended, world.Engine.Phase);
            Assert.Equal(BattleOutcome.PlayerDefeat, world.Engine.Outcome);
        }
    }
}
