using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace BattleCore.Tests
{
    internal static class TriggerMetadataTests
    {
        [Test]
        public static void CardTargetedTriggerAppliesConditionAndExpiresByRounds()
        {
            var world = new TestWorld();
            BattleUnit marked = world.AddEnemy(2, 0, hp: 20, name: "Marked");
            BattleUnit unmarked = world.AddEnemy(3, 0, hp: 20, name: "Unmarked");
            world.Engine.StartBattle();

            ActionDefinition statusCardDefinition =
                TestCards.Noop("dao_wen_card", 0, TargetMode.SingleEnemy, range: 5);
            statusCardDefinition.AddEffect(
                BasicEffects.ApplyStatus,
                new ApplyStatusParameters("dao_wen", 2));
            statusCardDefinition.AddEffect(
                BasicEffects.RefundTimeRuler,
                new RefundTimeRulerParameters(2),
                EffectMetadata.Trigger(
                    TriggerType.CardTargeted,
                    EffectDuration.Rounds(2),
                    EffectConditions.TargetHasStatus("dao_wen")));

            ActionInstance statusCard = world.GiveCard(statusCardDefinition);
            ActionInstance markedAttack =
                world.GiveCard(TestCards.Noop("marked_attack", 5, TargetMode.SingleEnemy, range: 5));
            ActionInstance unmarkedAttack =
                world.GiveCard(TestCards.Noop("unmarked_attack", 5, TargetMode.SingleEnemy, range: 5));

            world.Engine.PlayCard(statusCard.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = marked.Id
            });
            Assert.True(marked.HasStatus("dao_wen"), "The status card must mark its target.");
            Assert.Equal(50, world.Engine.TimeRuler.Current, "The installing card does not trigger itself.");
            Assert.Equal(1, CountTriggers(world.Engine, TriggerType.CardTargeted));
            Assert.Equal(2, FindTrigger(world.Engine, TriggerType.CardTargeted).RemainingRounds);

            world.Engine.PlayCard(markedAttack.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = marked.Id
            });
            Assert.Equal(47, world.Engine.TimeRuler.Current, "Targeting a marked unit refunds 2.");

            world.Engine.PlayCard(unmarkedAttack.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = unmarked.Id
            });
            Assert.Equal(42, world.Engine.TimeRuler.Current, "Targeting an unmarked unit does not refund.");

            world.Engine.EndPlayerTurn();
            Assert.Equal(1, FindTrigger(world.Engine, TriggerType.CardTargeted).RemainingRounds);
            world.Engine.EndPlayerTurn();
            Assert.Equal(0, CountTriggers(world.Engine, TriggerType.CardTargeted));
        }

        [Test]
        public static void CardTargetedRefundExecutesAfterTargetingCardResolution()
        {
            var world = new TestWorld();
            BattleUnit marked = world.AddEnemy(2, 0, hp: 20);
            world.Engine.StartBattle();
            ActionInstance markCard = world.GiveCard(CreateDaoWenCard("post_resolution_mark"));
            world.Engine.PlayCard(markCard.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = marked.Id
            });

            int timeDuringResolution = -1;
            ActionDefinition attack =
                TestCards.Noop("post_resolution_attack", 5, TargetMode.SingleEnemy, range: 5);
            attack.AddEffect(new DelegateInstruction(delegate(EffectContext context)
            {
                timeDuringResolution = context.Engine.TimeRuler.Current;
            }));
            ActionInstance attackCard = world.GiveCard(attack);
            world.Engine.PlayCard(attackCard.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = marked.Id
            });

            Assert.Equal(45, timeDuringResolution,
                "The refund must not be available during the targeting card's own resolution.");
            Assert.Equal(47, world.Engine.TimeRuler.Current,
                "The refund is applied after the targeting card finishes resolving.");
        }

        [Test]
        public static void CardTargetedTriggersAreBoundToTheirTargets()
        {
            var world = new TestWorld();
            BattleUnit first = world.AddEnemy(2, 0, hp: 20, name: "First");
            BattleUnit second = world.AddEnemy(3, 0, hp: 20, name: "Second");
            world.Engine.StartBattle();
            ActionDefinition mark = CreateDaoWenCard("target_bound_mark");
            ActionInstance firstMark = world.GiveCard(mark);
            ActionInstance secondMark = world.GiveCard(mark);
            world.Engine.PlayCard(firstMark.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = first.Id
            });
            world.Engine.PlayCard(secondMark.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = second.Id
            });

            Assert.Equal(2, CountTriggers(world.Engine, TriggerType.CardTargeted));
            IReadOnlyList<BattleTrigger> triggers = world.Engine.Triggers.Triggers;
            int firstBound = 0;
            int secondBound = 0;
            for (int i = 0; i < triggers.Count; i++)
            {
                if (triggers[i].Type != TriggerType.CardTargeted)
                {
                    continue;
                }
                if (triggers[i].TargetUnit == first)
                {
                    firstBound++;
                }
                else if (triggers[i].TargetUnit == second)
                {
                    secondBound++;
                }
            }
            Assert.Equal(1, firstBound);
            Assert.Equal(1, secondBound);

            ActionInstance attack =
                world.GiveCard(TestCards.Noop("target_bound_attack", 5, TargetMode.SingleEnemy, range: 5));
            world.Engine.PlayCard(attack.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = first.Id
            });

            Assert.Equal(47, world.Engine.TimeRuler.Current,
                "Only the trigger bound to the targeted unit should refund.");
        }

        [Test]
        public static void ReapplyingMarkExtendsDurationWithoutStacking()
        {
            var world = new TestWorld();
            BattleUnit marked = world.AddEnemy(2, 0, hp: 20);
            world.Engine.StartBattle();
            ActionDefinition mark = CreateDaoWenCard("reapplied_mark");
            ActionInstance first = world.GiveCard(mark);
            world.Engine.PlayCard(first.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = marked.Id
            });
            Assert.Equal(1, marked.Statuses.Count);
            Assert.Equal(1, CountTriggers(world.Engine, TriggerType.CardTargeted));
            Assert.Equal(2, FindTrigger(world.Engine, TriggerType.CardTargeted).RemainingRounds);

            world.Engine.EndPlayerTurn();
            Assert.Equal(1, FindTrigger(world.Engine, TriggerType.CardTargeted).RemainingRounds);

            ActionInstance second = world.GiveCard(mark);
            world.Engine.PlayCard(second.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = marked.Id
            });

            Assert.Equal(1, CountTriggers(world.Engine, TriggerType.CardTargeted),
                "Reapplying the mark must not install a second refund trigger.");
            Assert.Equal(1, marked.Statuses.Count,
                "Reapplying the mark must not create a second status instance.");
            Assert.Equal(3, marked.Statuses[0].RemainingRounds,
                "Reapplication adds the new duration to the remaining rounds.");
            Assert.Equal(3, FindTrigger(world.Engine, TriggerType.CardTargeted).RemainingRounds);
        }

        [Test]
        public static void CardPlayedTriggerFromEquipmentFiresOnLaterCardsOnly()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            world.Engine.StartBattle();

            var equipment = new ActionDefinition
            {
                Id = "aura_equipment",
                Name = "Aura Equipment",
                Category = ActionCategory.Equipment,
                BaseCost = 0,
                TargetMode = TargetMode.Self,
                Area = TestCards.Disk("aura", 1)
            };
            equipment.AddEffect(
                BasicEffects.DamageArea,
                new DamageAreaParameters(1, DamageType.Normal),
                EffectMetadata.Trigger(TriggerType.CardPlayed, EffectDuration.Battle));

            ActionInstance equipmentCard = world.GiveCard(equipment);
            ActionInstance secondCard = world.GiveCard(TestCards.Noop("second_card", 0));
            ActionInstance thirdCard = world.GiveCard(TestCards.Noop("third_card", 0));

            world.Engine.PlayCard(equipmentCard.InstanceId);
            Assert.Equal(20, enemy.Hp, "The installing card is excluded from its own CardPlayed event.");
            Assert.Equal(1, CountTriggers(world.Engine, TriggerType.CardPlayed));

            world.Engine.PlayCard(secondCard.InstanceId);
            Assert.Equal(19, enemy.Hp);

            world.Engine.PlayCard(thirdCard.InstanceId);
            Assert.Equal(18, enemy.Hp);
        }

        [Test]
        public static void TurnStartedTriggerFromEquipmentFiresAtNextTurn()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();

            var equipment = new ActionDefinition
            {
                Id = "turn_equipment",
                Name = "Turn Equipment",
                Category = ActionCategory.Equipment,
                BaseCost = 0,
                TargetMode = TargetMode.Self
            };
            equipment.AddEffect(
                BasicEffects.RefundTimeRuler,
                new RefundTimeRulerParameters(5),
                EffectMetadata.Trigger(TriggerType.TurnStarted, EffectDuration.Battle));
            ActionInstance equipmentCard = world.GiveCard(equipment);

            world.Engine.PlayCard(equipmentCard.InstanceId);
            Assert.Equal(50, world.Engine.TimeRuler.Current);

            world.Engine.EndPlayerTurn();

            Assert.Equal(2, world.Engine.TurnNumber);
            Assert.Equal(55, world.Engine.TimeRuler.Current);
        }

        [Test]
        public static void DetachedEquipmentRemovesItsTriggers()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 20);
            world.Engine.StartBattle();

            var equipment = new ActionDefinition
            {
                Id = "detach_equipment",
                Name = "Detach Equipment",
                Category = ActionCategory.Equipment,
                BaseCost = 0,
                TargetMode = TargetMode.Self,
                Area = TestCards.Disk("detach_aura", 1)
            };
            equipment.AddEffect(
                BasicEffects.DamageArea,
                new DamageAreaParameters(1, DamageType.Normal),
                EffectMetadata.Trigger(TriggerType.CardPlayed, EffectDuration.Battle));
            ActionInstance equipmentCard = world.GiveCard(equipment);
            ActionInstance secondCard = world.GiveCard(TestCards.Noop("detach_second", 0));

            world.Engine.PlayCard(equipmentCard.InstanceId);
            Assert.Equal(1, CountTriggers(world.Engine, TriggerType.CardPlayed));
            Assert.Equal(20, enemy.Hp);

            world.Engine.Cards.Discard(equipmentCard);
            Assert.Equal(0, CountTriggers(world.Engine, TriggerType.CardPlayed));

            world.Engine.PlayCard(secondCard.InstanceId);
            Assert.Equal(20, enemy.Hp, "A detached equipment no longer triggers.");
        }

        [Test]
        public static void ConditionalRunsOnKillAndNoKillBranches()
        {
            var killWorld = new TestWorld();
            BattleUnit killTarget = killWorld.AddEnemy(2, 0, hp: 8);
            killWorld.AddEnemy(-2, 0, hp: 20);
            killWorld.Engine.StartBattle();
            ActionInstance killCard = killWorld.GiveCard(CreateInterjectionCard());

            killWorld.Engine.PlayCard(killCard.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = killTarget.Id
            });

            Assert.True(!killTarget.IsAlive);
            Assert.Equal(CardZone.Draw, killCard.Zone);
            Assert.Equal(killCard.InstanceId, killWorld.Engine.Cards.DrawPile[0].InstanceId);
            Assert.Equal(0, killCard.InstanceCostOverride ?? -1);
            Assert.Equal(0, killWorld.Engine.CalculateCost(killCard));

            var surviveWorld = new TestWorld();
            BattleUnit surviveTarget = surviveWorld.AddEnemy(2, 0, hp: 20);
            surviveWorld.AddEnemy(-2, 0, hp: 20);
            surviveWorld.Engine.StartBattle();
            ActionInstance surviveCard = surviveWorld.GiveCard(CreateInterjectionCard());

            surviveWorld.Engine.PlayCard(surviveCard.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = surviveTarget.Id
            });

            Assert.Equal(12, surviveTarget.Hp);
            Assert.Equal(CardZone.Discard, surviveCard.Zone);
            Assert.Contains(surviveWorld.Engine.Cards.DiscardPile, surviveCard);
            Assert.Equal(20, surviveCard.InstanceCostOverride ?? -1);
            Assert.Equal(20, surviveWorld.Engine.CalculateCost(surviveCard));
        }

        [Test]
        public static void RepeatUsesPlayedCardsBeforeAndRepeatsNestedDamage()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(2, 0, hp: 50);
            world.Engine.StartBattle();
            ActionInstance warmup = world.GiveCard(TestCards.Noop("warmup", 0));
            world.Engine.PlayCard(warmup.InstanceId);

            ActionDefinition card =
                TestCards.Noop("repeat_damage", 0, TargetMode.SingleEnemy, range: 5);
            card.AddEffect(BasicEffects.DamageSingle, new DamageSingleParameters(5, DamageType.Normal));
            card.AddEffect(
                BasicEffects.Repeat,
                new RepeatEffectParameters(
                    ValueExpression.PlayedCardsBefore,
                    new[]
                    {
                        new EffectUse(
                            BasicEffects.DamageSingle,
                            new DamageSingleParameters(3, DamageType.Normal))
                    }));
            ActionInstance played = world.GiveCard(card);

            world.Engine.PlayCard(played.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = enemy.Id
            });

            Assert.Equal(42, enemy.Hp, "5 base damage plus one repeated 3-damage segment.");
        }

        [Test]
        public static void SequenceCarriesStepVariablesBetweenNestedEffects()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();
            ActionDefinition filler = TestCards.Noop("filler", 0);
            for (int i = 0; i < 3; i++)
            {
                world.GiveCard(filler);
            }

            ActionDefinition card =
                TestCards.Noop("sequence_discard_damage", 0, TargetMode.SingleEnemy, range: 5);
            card.AddEffect(
                BasicEffects.Sequence,
                new SequenceEffectParameters(
                    new[]
                    {
                        new EffectUse(
                            BasicEffects.DiscardAllHand,
                            new DiscardAllHandParameters("x")),
                        new EffectUse(
                            BasicEffects.DamageSingle,
                            new DamageSingleParameters(ValueExpression.Variable("x"), DamageType.Normal))
                    }));
            Assert.True(ActionEffectQueries.HasEffect(card, EffectKind.DamageSingle),
                "Queries must see effects nested inside a higher-order primitive.");

            ActionInstance played = world.GiveCard(card);
            world.Engine.PlayCard(played.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = enemy.Id
            });

            Assert.Equal(17, enemy.Hp, "Three discarded cards should feed x into nested damage.");
            Assert.Empty(world.Engine.Cards.Hand);
        }

        [Test]
        public static void ResolveMetadataConditionGatesOnlyMatchingTarget()
        {
            var world = new TestWorld();
            BattleUnit marked = world.AddEnemy(2, 0, hp: 20);
            BattleUnit unmarked = world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();

            ActionDefinition firstDefinition =
                TestCards.Noop("mark_card", 0, TargetMode.SingleEnemy, range: 5);
            firstDefinition.AddEffect(
                BasicEffects.ApplyStatus,
                new ApplyStatusParameters("test_mark", 2));
            firstDefinition.AddEffect(
                BasicEffects.RefundTimeRuler,
                new RefundTimeRulerParameters(4),
                EffectMetadata.Resolve(EffectConditions.TargetHasStatus("test_mark")));

            ActionDefinition secondDefinition =
                TestCards.Noop("other_status_card", 0, TargetMode.SingleEnemy, range: 5);
            secondDefinition.AddEffect(
                BasicEffects.ApplyStatus,
                new ApplyStatusParameters("other_mark", 2));
            secondDefinition.AddEffect(
                BasicEffects.RefundTimeRuler,
                new RefundTimeRulerParameters(4),
                EffectMetadata.Resolve(EffectConditions.TargetHasStatus("test_mark")));

            ActionInstance first = world.GiveCard(firstDefinition);
            ActionInstance second = world.GiveCard(secondDefinition);
            world.Engine.PlayCard(first.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = marked.Id
            });
            Assert.Equal(54, world.Engine.TimeRuler.Current,
                "The resolve condition is true after this card applied the status.");

            world.Engine.PlayCard(second.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = unmarked.Id
            });
            Assert.Equal(54, world.Engine.TimeRuler.Current,
                "The same condition is false for the unmarked target.");
        }

        private static ActionDefinition CreateInterjectionCard()
        {
            var card = new ActionDefinition
            {
                Id = "interjection_probe",
                Name = "Interjection Probe",
                Category = ActionCategory.Attack,
                BaseCost = 10,
                TargetMode = TargetMode.SingleEnemy,
                Range = 5
            };
            card.AddEffect(BasicEffects.DamageSingle, new DamageSingleParameters(8, DamageType.Normal));
            card.AddEffect(
                BasicEffects.Conditional,
                new ConditionalEffectParameters(
                    EffectConditions.TargetDiedFromThisAttack,
                    new[]
                    {
                        new EffectUse(
                            BasicEffects.SetDisposition,
                            new SetDispositionParameters(CardDisposition.ReturnToDrawPileTop)),
                        new EffectUse(
                            BasicEffects.SetInstanceCost,
                            new SetInstanceCostParameters(0))
                    },
                    new[]
                    {
                        new EffectUse(
                            BasicEffects.SetDisposition,
                            new SetDispositionParameters(CardDisposition.Discard)),
                        new EffectUse(
                            BasicEffects.SetInstanceCost,
                            new SetInstanceCostParameters(20))
                    }));
            return card;
        }

        private static ActionDefinition CreateDaoWenCard(string id)
        {
            ActionDefinition card =
                TestCards.Noop(id, 0, TargetMode.SingleEnemy, range: 5);
            card.AddEffect(
                BasicEffects.ApplyStatus,
                new ApplyStatusParameters("dao_wen", 2));
            card.AddEffect(
                BasicEffects.RefundTimeRuler,
                new RefundTimeRulerParameters(2),
                EffectMetadata.Trigger(
                    TriggerType.CardTargeted,
                    EffectDuration.Rounds(2),
                    EffectConditions.TargetHasStatus("dao_wen")));
            return card;
        }

        private static int CountTriggers(BattleEngine engine, TriggerType type)
        {
            int count = 0;
            IReadOnlyList<BattleTrigger> triggers = engine.Triggers.Triggers;
            for (int i = 0; i < triggers.Count; i++)
            {
                if (triggers[i].Type == type)
                {
                    count++;
                }
            }
            return count;
        }

        private static BattleTrigger FindTrigger(BattleEngine engine, TriggerType type)
        {
            IReadOnlyList<BattleTrigger> triggers = engine.Triggers.Triggers;
            for (int i = 0; i < triggers.Count; i++)
            {
                if (triggers[i].Type == type)
                {
                    return triggers[i];
                }
            }
            return null;
        }
    }
}
