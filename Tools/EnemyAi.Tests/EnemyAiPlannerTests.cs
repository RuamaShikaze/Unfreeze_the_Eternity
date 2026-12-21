using BattleCore.Tests;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.EnemyAI;
using Unfreeze.Eternity.Map;

namespace EnemyAi.Tests
{
    internal static class EnemyAiPlannerTests
    {
        [Test]
        public static void TauntStatusRangeProviderReadsRadiusFromStatusStacks()
        {
            var world = new TestWorld();
            BattleUnit decoy = world.Engine.AddUnit(
                "decoy", Team.Player, UnitKind.Decoy, 1, 0, 0, world.CellId(1, 0));
            var provider = new TauntStatusRangeProvider();
            int radius;

            Assert.False(provider.TryGetTauntRadius(decoy, out radius));
            world.Engine.AddStatus(decoy, "taunt", 2, 2, null);

            Assert.True(provider.TryGetTauntRadius(decoy, out radius));
            Assert.Equal(2, radius);
        }

        [Test]
        public static void OutsideAggroDistanceReturnsNoIntentEvenForSelfIntent()
        {
            var world = new TestWorld(radius: 4);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("guard_only", 20, 1, 2);
            EnemyIntentDefinition guard = EnemyAiTestSupport.ShieldIntent("guard", "guard", 5);
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("guard"));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(enemyDef, new[] { guard }, null));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "guard_only", world.CellId(2, 0));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();

            Assert.Null(enemy.CurrentIntent);
            world.Engine.EndPlayerTurn();
            Assert.Equal(0, enemy.Shield);
        }

        [Test]
        public static void InsideAggroDistanceSelfIntentExecutesInPlace()
        {
            var world = new TestWorld(radius: 4);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("guard_only", 20, 2, 2);
            EnemyIntentDefinition guard = EnemyAiTestSupport.ShieldIntent("guard", "guard", 5);
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("guard"));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(enemyDef, new[] { guard }, null));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "guard_only", world.CellId(1, 0));
            world.Engine.SetIntentPlanner(planner);
            int beforeCell = enemy.CellId;

            world.Engine.StartBattle();

            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal(1, enemy.CurrentIntent.Steps.Count);
            Assert.True(enemy.CurrentIntent.Steps[0] is EnemyAiGainShieldStep);
            world.Engine.SetIntentPlanner(null);
            world.Engine.EndPlayerTurn();
            Assert.Equal(5, enemy.Shield);
            Assert.Equal(beforeCell, enemy.CellId);
        }

        [Test]
        public static void NoCoverageAndNoCenterReachableMovesTowardPlayer()
        {
            var world = new TestWorld(radius: 6);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("mover", 20, 10, 2);
            EnemyAttackTemplateDefinition template =
                EnemyAiTestSupport.DiskTemplate("tpl", 0, 0, 4);
            EnemyIntentDefinition attack =
                EnemyAiTestSupport.AttackIntent("attack", "attack", "tpl");
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("attack"));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { attack }, new[] { template }));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "mover", world.CellId(4, 0));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();

            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal(1, enemy.CurrentIntent.Steps.Count);
            Assert.True(enemy.CurrentIntent.Steps[0] is EnemyMoveStep);
            EnemyMoveStep move = (EnemyMoveStep)enemy.CurrentIntent.Steps[0];
            Assert.Equal(2, EnemyAiTestSupport.Distance(world, move.DestinationCellId, world.Player.CellId));

            world.Engine.SetIntentPlanner(null);
            world.Engine.EndPlayerTurn();
            Assert.Equal(move.DestinationCellId, enemy.CellId);
        }

        [Test]
        public static void CoverageWithEnoughBudgetMovesThenAttacksCentered()
        {
            var world = new TestWorld(radius: 6);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("attacker", 20, 10, 2);
            EnemyAttackTemplateDefinition template =
                EnemyAiTestSupport.DiskTemplate("tpl", 1, 2, 5);
            EnemyIntentDefinition attack =
                EnemyAiTestSupport.AttackIntent("attack", "slash", "tpl");
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("attack"));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { attack }, new[] { template }));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "attacker", world.CellId(3, 0));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();

            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal(2, enemy.CurrentIntent.Steps.Count);
            Assert.True(enemy.CurrentIntent.Steps[0] is EnemyMoveStep);
            Assert.True(enemy.CurrentIntent.Steps[1] is EnemyAiAttackStep);
            Assert.True(enemy.CurrentIntent.Name.StartsWith("移动＋"));
            EnemyMoveStep move = (EnemyMoveStep)enemy.CurrentIntent.Steps[0];
            Assert.Equal(2, EnemyAiTestSupport.Distance(world, move.DestinationCellId, world.Player.CellId));

            world.Engine.SetIntentPlanner(null);
            world.Engine.EndPlayerTurn();
            Assert.Equal(move.DestinationCellId, enemy.CellId);
            Assert.Equal(35, world.Player.Hp);
        }

        [Test]
        public static void CoverageWithBudgetJustEnoughAttacksInPlace()
        {
            var world = new TestWorld(radius: 6);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("attacker", 20, 10, 1);
            EnemyAttackTemplateDefinition template =
                EnemyAiTestSupport.DiskTemplate("tpl", 1, 2, 5);
            EnemyIntentDefinition attack =
                EnemyAiTestSupport.AttackIntent("attack", "slash", "tpl");
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("attack"));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { attack }, new[] { template }));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "attacker", world.CellId(3, 0));
            world.Engine.SetIntentPlanner(planner);
            int beforeCell = enemy.CellId;

            world.Engine.StartBattle();

            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal(1, enemy.CurrentIntent.Steps.Count);
            Assert.True(enemy.CurrentIntent.Steps[0] is EnemyAiAttackStep);
            Assert.Equal("slash", enemy.CurrentIntent.Name);

            world.Engine.SetIntentPlanner(null);
            world.Engine.EndPlayerTurn();
            Assert.Equal(beforeCell, enemy.CellId);
            Assert.Equal(35, world.Player.Hp);
        }

        [Test]
        public static void NoCoverageWithRemainingBudgetMovesThenAttacks()
        {
            var world = new TestWorld(radius: 6);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("attacker", 20, 10, 3);
            EnemyAttackTemplateDefinition template =
                EnemyAiTestSupport.DiskTemplate("tpl", 1, 2, 5);
            EnemyIntentDefinition attack =
                EnemyAiTestSupport.AttackIntent("attack", "slash", "tpl");
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("attack"));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { attack }, new[] { template }));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "attacker", world.CellId(4, 0));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();

            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal(2, enemy.CurrentIntent.Steps.Count);
            Assert.True(enemy.CurrentIntent.Steps[0] is EnemyMoveStep);
            Assert.True(enemy.CurrentIntent.Steps[1] is EnemyAiAttackStep);
            Assert.True(enemy.CurrentIntent.Name.StartsWith("移动＋"));

            world.Engine.SetIntentPlanner(null);
            world.Engine.EndPlayerTurn();
            Assert.Equal(35, world.Player.Hp);
        }

        [Test]
        public static void NoCoverageWithCenterCostEqualToBudgetMovesOnly()
        {
            var world = new TestWorld(radius: 6);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("attacker", 20, 10, 2);
            EnemyAttackTemplateDefinition template =
                EnemyAiTestSupport.DiskTemplate("tpl", 1, 2, 5);
            EnemyIntentDefinition attack =
                EnemyAiTestSupport.AttackIntent("attack", "slash", "tpl");
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("attack"));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { attack }, new[] { template }));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "attacker", world.CellId(4, 0));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();

            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal(1, enemy.CurrentIntent.Steps.Count);
            Assert.True(enemy.CurrentIntent.Steps[0] is EnemyMoveStep);
            Assert.Equal("移动", enemy.CurrentIntent.Name);

            world.Engine.SetIntentPlanner(null);
            world.Engine.EndPlayerTurn();
            Assert.Equal(40, world.Player.Hp);
            Assert.Equal(2, EnemyAiTestSupport.Distance(world, enemy.CellId, world.Player.CellId));
        }

        [Test]
        public static void AttackPlacementPrefersHighestDamageToTarget()
        {
            var world = new TestWorld(radius: 6);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("attacker", 20, 10, 1);
            EnemyAttackTemplateDefinition template = EnemyAiTestSupport.CustomTemplate(
                "tpl",
                2,
                HexCoord.Origin,
                new EnemyAttackCellDefinition(new HexCoord(0, 0), new double[] { 1 }),
                new EnemyAttackCellDefinition(new HexCoord(-1, 0), new double[] { 10 }),
                new EnemyAttackCellDefinition(new HexCoord(-2, 0), new double[] { 3 }));
            EnemyIntentDefinition attack =
                EnemyAiTestSupport.AttackIntent("attack", "slash", "tpl");
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("attack"));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { attack }, new[] { template }));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "attacker", world.CellId(3, 0));
            world.Engine.SetIntentPlanner(planner);
            int beforeCell = enemy.CellId;

            world.Engine.StartBattle();
            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal(1, enemy.CurrentIntent.Steps.Count);
            Assert.True(enemy.CurrentIntent.Steps[0] is EnemyAiAttackStep);

            world.Engine.SetIntentPlanner(null);
            world.Engine.EndPlayerTurn();
            Assert.Equal(beforeCell, enemy.CellId);
            Assert.Equal(30, world.Player.Hp);
        }

        [Test]
        public static void AttackCanUseRotatedTemplateInAllSixDirections()
        {
            var world = new TestWorld(radius: 4);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("attacker", 20, 2, 0);
            EnemyAttackTemplateDefinition template = EnemyAiTestSupport.CustomTemplate(
                "tpl",
                0,
                HexCoord.Origin,
                new EnemyAttackCellDefinition(new HexCoord(0, 0), new double[] { 1 }),
                new EnemyAttackCellDefinition(new HexCoord(1, 0), new double[] { 10 }));
            EnemyIntentDefinition attack =
                EnemyAiTestSupport.AttackIntent("attack", "slash", "tpl");
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("attack"));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { attack }, new[] { template }));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "attacker", world.CellId(0, -1));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();
            Assert.NotNull(enemy.CurrentIntent);
            world.Engine.SetIntentPlanner(null);
            world.Engine.EndPlayerTurn();
            Assert.Equal(30, world.Player.Hp);
        }

        [Test]
        public static void AttackCenterFieldIsNormalizedBeforePlacement()
        {
            var world = new TestWorld(radius: 4);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("attacker", 20, 2, 0);
            EnemyAttackTemplateDefinition template = EnemyAiTestSupport.CustomTemplate(
                "tpl",
                0,
                new HexCoord(1, 0),
                new EnemyAttackCellDefinition(new HexCoord(1, 0), new double[] { 1 }),
                new EnemyAttackCellDefinition(new HexCoord(1, 1), new double[] { 10 }));
            EnemyIntentDefinition attack =
                EnemyAiTestSupport.AttackIntent("attack", "slash", "tpl");
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("attack"));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { attack }, new[] { template }));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "attacker", world.CellId(0, -1));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();
            Assert.NotNull(enemy.CurrentIntent);
            world.Engine.SetIntentPlanner(null);
            world.Engine.EndPlayerTurn();
            Assert.Equal(30, world.Player.Hp);
        }

        [Test]
        public static void SelfBuffAppliesToLaterAttackSegments()
        {
            var world = new TestWorld(radius: 4);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("buffer", 20, 5, 0);
            EnemyAttackTemplateDefinition template =
                EnemyAiTestSupport.DiskTemplate("tpl", 1, 0, 5);
            EnemyIntentDefinition attack =
                EnemyAiTestSupport.AttackIntent("attack", "slash", "tpl");
            EnemyIntentDefinition buff = EnemyAiTestSupport.BuffIntent("buff", "rage", 2);
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("buff", priority: 10, maxUsesPerBattle: 1));
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("attack", priority: 1));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { attack, buff }, new[] { template }));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "buffer", world.CellId(1, 0));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();
            Assert.Equal("rage", enemy.CurrentIntent.Name);
            world.Engine.EndPlayerTurn();

            Assert.Equal(40, world.Player.Hp);
            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal("slash", enemy.CurrentIntent.Name);
            world.Engine.EndPlayerTurn();

            Assert.Equal(33, world.Player.Hp);
        }

        [Test]
        public static void AvoidImmediateRepeatChoosesAnotherIntent()
        {
            var world = new TestWorld(radius: 4);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy(
                "guards", 20, 2, 0, EnemyAiMode.Priority, EnemyTargetingRule.NearestHostile,
                avoidImmediateRepeat: true);
            EnemyIntentDefinition guard5 = EnemyAiTestSupport.ShieldIntent("guard5", "guard5", 5);
            EnemyIntentDefinition guard10 = EnemyAiTestSupport.ShieldIntent("guard10", "guard10", 10);
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("guard5", priority: 1));
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("guard10", priority: 1));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { guard5, guard10 }, null));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "guards", world.CellId(1, 0));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();
            Assert.Equal("guard5", enemy.CurrentIntent.Name);
            world.Engine.EndPlayerTurn();

            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal("guard10", enemy.CurrentIntent.Name);
            world.Engine.EndPlayerTurn();
            Assert.Equal(15, enemy.Shield);
        }

        [Test]
        public static void HpPhaseRuleIsSelectedOnlyAtOrBelowThreshold()
        {
            var world = new TestWorld(radius: 4);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("phased", 20, 2, 0);
            EnemyIntentDefinition guard5 = EnemyAiTestSupport.ShieldIntent("guard5", "guard5", 5);
            EnemyIntentDefinition guard10 = EnemyAiTestSupport.ShieldIntent("guard10", "guard10", 10);
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("guard5", priority: 1));
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("guard10", priority: 10, maxHpPct: 50));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { guard5, guard10 }, null));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "phased", world.CellId(1, 0));
            world.Engine.Damage.Deal(new DamageSegment
            {
                Target = enemy,
                Amount = 10,
                Type = DamageType.Normal,
                Origin = DamageOrigin.Other
            });
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();

            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal("guard10", enemy.CurrentIntent.Name);
        }

        [Test]
        public static void GeneratedTestContentCanSpawnAndPlan()
        {
            var world = new TestWorld(radius: 8);
            EnemyAiCatalog catalog = EnemyAiTestContent.CreateCatalog();
            var planner = new EnemyAiPlanner(catalog);
            BattleUnit enemy = EnemyAiSpawner.Spawn(
                world.Engine, planner, "0105", world.CellId(4, 0));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();

            Assert.Equal(150, enemy.MaxHp);
            Assert.Equal(0, enemy.Shield);
            Assert.NotNull(enemy.CurrentIntent);
            Assert.True(enemy.CurrentIntent.Steps.Count > 0);
        }

        [Test]
        public static void ShieldRefreshesEachPlayerTurnAfterBeingBroken()
        {
            var world = new TestWorld(radius: 4);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("shielded", 20, 2, 0);
            EnemyIntentDefinition guard = EnemyAiTestSupport.ShieldIntent("guard", "guard", 5);
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("guard", maxUsesPerBattle: 1));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { guard }, null));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "shielded", world.CellId(1, 0));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();
            world.Engine.EndPlayerTurn();
            Assert.Equal(5, enemy.Shield);

            world.Engine.Damage.Deal(new DamageSegment
            {
                Target = enemy,
                Amount = 10,
                Type = DamageType.Normal,
                Origin = DamageOrigin.Other
            });
            Assert.Equal(0, enemy.Shield);
            world.Engine.EndPlayerTurn();

            Assert.Equal(5, enemy.Shield);
        }

        [Test]
        public static void TauntRangeProviderLimitsTauntTargeting()
        {
            TauntScenarioResult small = RunTauntScenario(3);
            Assert.Equal(1, EnemyAiTestSupport.Distance(
                small.World, small.DestinationCellId, small.World.Player.CellId));

            TauntScenarioResult large = RunTauntScenario(5);
            Assert.Equal(3, EnemyAiTestSupport.Distance(
                large.World, large.DestinationCellId, large.Decoy.CellId));
        }

        [Test]
        public static void MultiStepIntentRequiresEveryAttackStepToCover()
        {
            var world = new TestWorld(radius: 6);
            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy("combo", 20, 10, 0);
            EnemyAttackTemplateDefinition longTemplate =
                EnemyAiTestSupport.DiskTemplate("tpl_long", 1, 2, 5);
            EnemyAttackTemplateDefinition shortTemplate =
                EnemyAiTestSupport.DiskTemplate("tpl_short", 0, 0, 1);
            var combo = new EnemyIntentDefinition { Id = "combo", Name = "combo" };
            combo.Steps.Add(new EnemyIntentStepDefinition
            {
                Kind = EnemyIntentStepKind.Attack,
                AttackTemplateId = "tpl_long",
                DamageType = DamageType.Normal
            });
            combo.Steps.Add(new EnemyIntentStepDefinition
            {
                Kind = EnemyIntentStepKind.Attack,
                AttackTemplateId = "tpl_short",
                DamageType = DamageType.Normal
            });
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("combo"));
            var planner = new EnemyAiPlanner(EnemyAiTestSupport.Catalog(
                enemyDef, new[] { combo }, new[] { longTemplate, shortTemplate }));
            BattleUnit enemy = EnemyAiSpawner.Spawn(world.Engine, planner, "combo", world.CellId(3, 0));
            world.Engine.SetIntentPlanner(planner);

            world.Engine.StartBattle();

            Assert.Null(enemy.CurrentIntent);
        }

        private sealed class TauntScenarioResult
        {
            public TestWorld World;
            public BattleUnit Decoy;
            public int DestinationCellId;
        }

        private static TauntScenarioResult RunTauntScenario(int radius)
        {
            var world = new TestWorld(radius: 8);
            BattleUnit decoy = world.Engine.AddUnit(
                "Decoy", Team.Player, UnitKind.Decoy, 1, 0, 0,
                world.CellId(0, 4), MovementTraits.None);
            world.Engine.AddStatus(decoy, "taunt", -1, radius, null);

            EnemyDefinition enemyDef = EnemyAiTestSupport.Enemy(
                "taunt_test", 20, 10, 1,
                EnemyAiMode.Priority, EnemyTargetingRule.TauntFirstThenNearest);
            EnemyAttackTemplateDefinition template =
                EnemyAiTestSupport.DiskTemplate("tpl", 0, 0, 1);
            EnemyIntentDefinition attack =
                EnemyAiTestSupport.AttackIntent("attack", "attack", "tpl");
            enemyDef.Rules.Add(EnemyAiTestSupport.Rule("attack"));
            var planner = new EnemyAiPlanner(
                EnemyAiTestSupport.Catalog(enemyDef, new[] { attack }, new[] { template }),
                new TauntStatusRangeProvider());
            BattleUnit enemy = EnemyAiSpawner.Spawn(
                world.Engine, planner, "taunt_test", world.CellId(2, 0));
            world.Engine.SetIntentPlanner(planner);
            world.Engine.StartBattle();
            Assert.NotNull(enemy.CurrentIntent);
            Assert.Equal(1, enemy.CurrentIntent.Steps.Count);
            Assert.True(enemy.CurrentIntent.Steps[0] is EnemyMoveStep);
            return new TauntScenarioResult
            {
                World = world,
                Decoy = decoy,
                DestinationCellId = ((EnemyMoveStep)enemy.CurrentIntent.Steps[0]).DestinationCellId
            };
        }

    }
}
