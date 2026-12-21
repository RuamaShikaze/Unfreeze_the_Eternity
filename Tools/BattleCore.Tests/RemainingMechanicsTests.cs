using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;

namespace BattleCore.Tests
{
    internal static class RemainingMechanicsTests
    {
        [Test]
        public static void DrawPileEmptyRestrictionBlocksBeforePayment()
        {
            var blockedWorld = new TestWorld();
            blockedWorld.AddEnemy(3, 0);
            blockedWorld.Engine.StartBattle();
            blockedWorld.PutInDrawPile(TestCards.Noop("still_in_draw", 0));
            ActionDefinition restricted = TestCards.Noop("ten_thousand_worlds", 0);
            restricted.PlayRestriction = PlayRestrictionKind.DrawPileEmpty;
            ActionInstance blockedCard = blockedWorld.GiveCard(restricted);

            Assert.Throws<BattleRuleException>(delegate
            {
                blockedWorld.Engine.PlayCard(blockedCard.InstanceId);
            });
            Assert.Equal(CardZone.Hand, blockedCard.Zone);
            Assert.Equal(50, blockedWorld.Engine.TimeRuler.Current);

            var openWorld = new TestWorld();
            openWorld.AddEnemy(3, 0);
            openWorld.Engine.StartBattle();
            ActionInstance allowedCard = openWorld.GiveCard(restricted);
            openWorld.Engine.PlayCard(allowedCard.InstanceId);
            Assert.Equal(CardZone.Discard, allowedCard.Zone);
        }

        [Test]
        public static void SummonTargetCellMustBeEmptyAndPassableBeforePayment()
        {
            var occupiedWorld = new TestWorld();
            occupiedWorld.AddEnemy(2, 0);
            occupiedWorld.AddEnemy(-2, 0);
            occupiedWorld.Engine.StartBattle();
            ActionInstance occupiedCard = occupiedWorld.GiveCard(CreateSummonCard("summon_occupied"));

            Assert.Throws<BattleRuleException>(delegate
            {
                occupiedWorld.Engine.PlayCard(occupiedCard.InstanceId, new ActionPlayRequest
                {
                    TargetCellId = occupiedWorld.CellId(2, 0)
                });
            });
            Assert.Equal(CardZone.Hand, occupiedCard.Zone);
            Assert.Equal(50, occupiedWorld.Engine.TimeRuler.Current);

            var wallWorld = new TestWorld();
            wallWorld.AddEnemy(-2, 0);
            TestMaps.MakeWall(
                wallWorld.Map,
                2,
                0,
                blocksAttackRange: false,
                blocksLineOfSight: false);
            wallWorld.Engine.StartBattle();
            ActionInstance wallCard = wallWorld.GiveCard(CreateSummonCard("summon_wall"));

            Assert.Throws<BattleRuleException>(delegate
            {
                wallWorld.Engine.PlayCard(wallCard.InstanceId, new ActionPlayRequest
                {
                    TargetCellId = wallWorld.CellId(2, 0)
                });
            });
            Assert.Equal(CardZone.Hand, wallCard.Zone);
            Assert.Equal(50, wallWorld.Engine.TimeRuler.Current);
        }

        [Test]
        public static void TeleportTargetCellUsesSameOpenLandingRule()
        {
            var world = new TestWorld();
            world.AddEnemy(2, 0);
            world.Engine.StartBattle();
            ActionDefinition card =
                TestCards.Noop("teleport_cell", 0, TargetMode.Cell, range: 2);
            card.AddEffect(BasicEffects.Teleport, TeleportParameters.ToTargetCell());
            ActionInstance played = world.GiveCard(card);

            Assert.Throws<BattleRuleException>(delegate
            {
                world.Engine.PlayCard(played.InstanceId, new ActionPlayRequest
                {
                    TargetCellId = world.CellId(2, 0)
                });
            });
            Assert.Equal(CardZone.Hand, played.Zone);
            Assert.Equal(50, world.Engine.TimeRuler.Current);
        }

        [Test]
        public static void DynamicRangeUsesSelectedHandCardCount()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            ActionInstance firstFiller = world.GiveCard(TestCards.Noop("range_filler_1", 0));
            ActionInstance secondFiller = world.GiveCard(TestCards.Noop("range_filler_2", 0));

            ActionDefinition card =
                TestCards.Noop("range_formula_card", 0, TargetMode.Cell, range: 0);
            card.RangeFormula = ActionRangeFormula.SelectedCardCount();
            ActionInstance played = world.GiveCard(card);

            Assert.Throws<BattleRuleException>(delegate
            {
                world.Engine.PlayCard(played.InstanceId, new ActionPlayRequest
                {
                    TargetCellId = world.CellId(1, 0)
                });
            });
            Assert.Equal(CardZone.Hand, played.Zone);

            var request = new ActionPlayRequest
            {
                TargetCellId = world.CellId(2, 0)
            };
            request.SelectedCardIds.Add(firstFiller.InstanceId);
            request.SelectedCardIds.Add(secondFiller.InstanceId);
            world.Engine.PlayCard(played.InstanceId, request);

            Assert.Equal(CardZone.Discard, played.Zone);
        }

        [Test]
        public static void HandSelectionRequirementAggregatesNestedEffects()
        {
            ActionDefinition nested =
                TestCards.Noop("nested_selection", 0);
            nested.AddEffect(
                BasicEffects.Sequence,
                new SequenceEffectParameters(
                    new[]
                    {
                        new EffectUse(
                            BasicEffects.ExhaustSelectedHandCards,
                            new ExhaustSelectedHandCardsParameters("x", 1, -1))
                    }));
            ActionHandSelectionRequirement nestedRequirement =
                ActionEffectQueries.GetHandSelectionRequirement(nested);
            Assert.True(nestedRequirement.HasSelection);
            Assert.True(nestedRequirement.RequiresSelection);
            Assert.Equal(1, nestedRequirement.MinimumCount);
            Assert.Equal(-1, nestedRequirement.MaximumCount);

            ActionDefinition counterMark = TestCards.Noop("counter_mark_selection", 0);
            counterMark.AddEffect(CounterEffects.MarkCounter, new MarkCounterParameters());
            ActionHandSelectionRequirement counterRequirement =
                ActionEffectQueries.GetHandSelectionRequirement(counterMark);
            Assert.True(counterRequirement.HasSelection);
            Assert.False(counterRequirement.RequiresSelection);
            Assert.Equal(0, counterRequirement.MinimumCount);
            Assert.Equal(1, counterRequirement.MaximumCount);

            ActionHandSelectionRequirement none =
                ActionEffectQueries.GetHandSelectionRequirement(TestCards.Noop("no_selection", 0));
            Assert.False(none.HasSelection);
            Assert.False(none.RequiresSelection);
        }

        [Test]
        public static void DecoyTemplateDefinesStandardDecoyAndSupportsSubclassHook()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            var decoyTemplate = new HookedDecoy();
            ActionDefinition card =
                TestCards.Noop("decoy_template", 10, TargetMode.Cell, range: 2);
            card.AddEffect(
                BasicEffects.SummonUnit,
                new SummonUnitParameters(decoyTemplate));
            ActionInstance played = world.GiveCard(card);
            int targetCell = world.CellId(2, 0);

            world.Engine.PlayCard(played.InstanceId, new ActionPlayRequest
            {
                TargetCellId = targetCell
            });

            BattleUnit decoy = world.Engine.Board.GetUnitAt(targetCell);
            Assert.NotNull(decoy);
            Assert.Equal("诱饵", decoy.Name);
            Assert.Equal(Team.Player, decoy.Team);
            Assert.Equal(UnitKind.Decoy, decoy.Kind);
            Assert.Equal(1, decoy.MaxHp);
            Assert.Equal(0, decoy.Shield);
            Assert.Equal(0, decoy.Speed);
            Assert.Equal(2, decoy.RemainingRounds);
            Assert.Equal(2, decoy.GetStatusStacks("taunt"));
            Assert.Equal(1, decoyTemplate.SummonCount);
        }

        [Test]
        public static void SelfCenteredAreaRestrictionUsesActorCenterAndDrawPileCheck()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 80);
            world.Engine.StartBattle();
            ActionDefinition card = new ActionDefinition
            {
                Id = "world_edge_probe",
                Name = "World Edge Probe",
                Category = ActionCategory.Attack,
                BaseCost = 0,
                TargetMode = TargetMode.Self,
                Range = 0,
                Area = TestCards.Disk("world_probe_area", 2),
            };
            card.PlayRestriction = PlayRestrictionKind.DrawPileEmpty;
            card.AddEffect(
                BasicEffects.DamageArea,
                new DamageAreaParameters(60, DamageType.Normal));
            ActionInstance played = world.GiveCard(card);

            world.Engine.PlayCard(played.InstanceId);

            Assert.Equal(20, enemy.Hp);
        }

        private static ActionDefinition CreateSummonCard(string id)
        {
            ActionDefinition card = TestCards.Noop(id, 10, TargetMode.Cell, range: 2);
            card.AddEffect(
                BasicEffects.SummonUnit,
                new SummonUnitParameters(
                    UnitKind.Decoy,
                    Team.Player,
                    maxHp: 1,
                    durationRounds: 2,
                    name: "Decoy"));
            return card;
        }

        private sealed class HookedDecoy : Decoy
        {
            public int SummonCount { get; private set; }

            public override void OnSummoned(BattleEngine engine, BattleUnit unit)
            {
                SummonCount++;
            }
        }
    }
}
