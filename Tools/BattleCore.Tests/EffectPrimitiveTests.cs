using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace BattleCore.Tests
{
    internal sealed class TestActionDefinitionResolver : IActionDefinitionResolver
    {
        private readonly Dictionary<string, ActionDefinition> _definitions =
            new Dictionary<string, ActionDefinition>(StringComparer.Ordinal);

        public TestActionDefinitionResolver(params ActionDefinition[] definitions)
        {
            if (definitions == null)
            {
                return;
            }
            for (int i = 0; i < definitions.Length; i++)
            {
                if (definitions[i] != null && !string.IsNullOrEmpty(definitions[i].Id))
                {
                    _definitions[definitions[i].Id] = definitions[i];
                }
            }
        }

        public bool TryResolveActionDefinition(string actionId, out ActionDefinition definition)
        {
            if (string.IsNullOrEmpty(actionId))
            {
                definition = null;
                return false;
            }
            return _definitions.TryGetValue(actionId, out definition);
        }
    }

    internal static class EffectPrimitiveTests
    {
        [Test]
        public static void PrimitiveRegistryIsExplicitAndValidatesParameters()
        {
            var registry = new EffectRegistry(BasicEffects.All);
            Assert.Equal(BasicEffects.All.Count, registry.Definitions.Count);
            Assert.True(ReferenceEquals(BasicEffects.DamageSingle, registry.Get(EffectIds.DamageSingle)));
            Assert.True(ReferenceEquals(BasicEffects.MovePath, registry.Get(EffectIds.MovePath)));
            Assert.Throws<KeyNotFoundException>(() => registry.Get("missing.effect"));
            Assert.Throws<ArgumentException>(() => registry.Register(BasicEffects.DamageSingle));

            var card = TestCards.Noop("bad_params", 0);
            Assert.Throws<ArgumentException>(
                () => card.AddEffect(BasicEffects.MovePath, new DamageSingleParameters(1, DamageType.Normal)));
            Assert.Throws<KeyNotFoundException>(
                () => card.AddEffect(registry, "missing.effect"));
            Assert.Equal(0, card.Effects.Count);
        }

        [Test]
        public static void NewCardComposesExistingPrimitivesWithoutNewEffectClasses()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();
            var registry = new EffectRegistry(BasicEffects.All);
            ActionDefinition definition = TestCards.Noop(
                "composed_strike",
                0,
                TargetMode.SingleEnemy,
                range: 5);
            definition.AddEffect(registry, EffectIds.MovePath, new MovePathParameters(1));
            definition.AddEffect(registry, EffectIds.DamageSingle, new DamageSingleParameters(3, DamageType.Normal));
            definition.AddEffect(registry, EffectIds.MovePath, new MovePathParameters(1));
            ActionInstance card = world.GiveCard(definition);

            world.Engine.PlayCard(card.InstanceId, new ActionPlayRequest
            {
                TargetUnitId = enemy.Id,
                MovePath = new List<int> { world.CellId(1, 0), world.CellId(2, 0) }
            });

            Assert.Equal(world.CellId(2, 0), world.Player.CellId);
            Assert.Equal(17, enemy.Hp);
            Assert.Equal(3, card.Definition.Effects.Count);
        }

        [Test]
        public static void GeneratedCardsResolveByIdAndFailBeforePaymentWhenResolverIsMissing()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();
            ActionDefinition child = TestCards.Noop("child", 0);
            ActionDefinition parent = TestCards.Noop("parent", 5);
            parent.AddEffect(BasicEffects.GenerateCards, new GenerateCardsParameters("child", 2));
            ActionInstance card = world.GiveCard(parent);
            int handBefore = world.Engine.Cards.Hand.Count;
            int timeBefore = world.Engine.TimeRuler.Current;

            Assert.Throws<BattleRuleException>(() => world.Engine.PlayCard(card.InstanceId));
            Assert.True(ReferenceEquals(parent, card.Definition), "parent definition");
            Assert.Equal(CardZone.Hand, card.Zone);
            Assert.Equal(handBefore, world.Engine.Cards.Hand.Count);
            Assert.Equal(timeBefore, world.Engine.TimeRuler.Current);
            Assert.Equal(0, CountCards(world, "child"));

            world.Engine.SetActionDefinitionResolver(new TestActionDefinitionResolver(child));
            world.Engine.PlayCard(card.InstanceId);
            Assert.Equal(2, CountCards(world, "child"));
        }

        [Test]
        public static void DamageValueExpressionCanUseCostX()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(2, 0, hp: 20);
            world.Engine.StartBattle();
            var definition = new ActionDefinition
            {
                Id = "x_formula",
                Name = "x_formula",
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
            Assert.Equal(8, enemy.Hp, "floor(X / 4) with X = 50 should deal 12 damage.");
        }

        [Test]
        public static void ValueExpressionCanUsePlayedCardsBeforeAndStepVariables()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();
            ActionInstance warmup = world.GiveCard(TestCards.Noop("warmup", 0));
            world.Engine.PlayCard(warmup.InstanceId);

            ActionDefinition definition = TestCards.Noop(
                "formula_card",
                0,
                TargetMode.SingleEnemy,
                range: 5);
            definition.AddEffect(new DelegateInstruction(delegate(EffectContext context)
            {
                context.SetVariable("focus", 3.5);
            }));
            definition.AddEffect(
                BasicEffects.DamageSingle,
                new DamageSingleParameters(
                    ValueExpression.Variable("focus") * ValueExpression.PlayedCardsBefore,
                    DamageType.Normal));
            ActionInstance card = world.GiveCard(definition);

            world.Engine.PlayCard(card.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });

            Assert.Equal(17, enemy.Hp, "floor(3.5 * 1) should deal 3 damage.");
        }

        private static int CountCards(TestWorld world, string definitionId)
        {
            int count = 0;
            IReadOnlyList<ActionInstance> hand = world.Engine.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Definition.Id == definitionId)
                {
                    count++;
                }
            }
            return count;
        }
    }
}
