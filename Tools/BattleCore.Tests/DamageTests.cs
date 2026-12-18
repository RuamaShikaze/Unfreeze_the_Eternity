using Unfreeze.Eternity.Battle;

namespace BattleCore.Tests
{
    internal static class DamageTests
    {
        private static DamageResult Deal(TestWorld world, BattleUnit target, int amount, DamageType type)
        {
            return world.Engine.Damage.Deal(new DamageSegment
            {
                Target = target,
                Source = world.Player,
                Amount = amount,
                Type = type,
                Origin = DamageOrigin.Other
            });
        }

        [Test]
        public static void NormalAndEmpOnUnshieldedBody()
        {
            var world = new TestWorld();
            BattleUnit normalTarget = world.AddEnemy(1, 0, hp: 30, shield: 0);
            BattleUnit empTarget = world.AddEnemy(2, 0, hp: 30, shield: 0);

            DamageResult normal = Deal(world, normalTarget, 6, DamageType.Normal);
            DamageResult emp = Deal(world, empTarget, 6, DamageType.Emp);

            Assert.Equal(6, normal.BodyDamage);
            Assert.Equal(24, normalTarget.Hp);
            Assert.Equal(3, emp.BodyDamage);
            Assert.Equal(27, empTarget.Hp);
        }

        [Test]
        public static void NormalIsHalvedAgainstShieldAndEmpIsFullAgainstShield()
        {
            var world = new TestWorld();
            BattleUnit normalTarget = world.AddEnemy(1, 0, hp: 30, shield: 10);
            BattleUnit empTarget = world.AddEnemy(2, 0, hp: 30, shield: 10);

            DamageResult normal = Deal(world, normalTarget, 6, DamageType.Normal);
            DamageResult emp = Deal(world, empTarget, 6, DamageType.Emp);

            Assert.Equal(3, normal.ShieldDamage);
            Assert.Equal(0, normal.BodyDamage);
            Assert.Equal(7, normalTarget.Shield);
            Assert.Equal(30, normalTarget.Hp);

            Assert.Equal(6, emp.ShieldDamage);
            Assert.Equal(0, emp.BodyDamage);
            Assert.Equal(4, empTarget.Shield);
            Assert.Equal(30, empTarget.Hp);
        }

        [Test]
        public static void ShieldOverflowUsesBodyCoefficient()
        {
            var world = new TestWorld();
            BattleUnit normalTarget = world.AddEnemy(1, 0, hp: 30, shield: 2);
            BattleUnit empTarget = world.AddEnemy(2, 0, hp: 30, shield: 2);

            DamageResult normal = Deal(world, normalTarget, 6, DamageType.Normal);
            DamageResult emp = Deal(world, empTarget, 6, DamageType.Emp);

            Assert.Equal(2, normal.ShieldDamage);
            Assert.Equal(1, normal.BodyDamage);
            Assert.Equal(0, normalTarget.Shield);
            Assert.Equal(29, normalTarget.Hp);

            Assert.Equal(2, emp.ShieldDamage);
            Assert.Equal(2, emp.BodyDamage);
            Assert.Equal(0, empTarget.Shield);
            Assert.Equal(28, empTarget.Hp);
        }

        [Test]
        public static void CoefficientsRoundDownPerSegment()
        {
            var world = new TestWorld();
            BattleUnit normalTarget = world.AddEnemy(1, 0, hp: 30, shield: 1);
            BattleUnit empTarget = world.AddEnemy(2, 0, hp: 30, shield: 0);

            DamageResult normal = Deal(world, normalTarget, 5, DamageType.Normal);
            DamageResult emp = Deal(world, empTarget, 5, DamageType.Emp);

            Assert.Equal(1, normal.ShieldDamage);
            Assert.Equal(1, normal.BodyDamage);
            Assert.Equal(29, normalTarget.Hp);
            Assert.Equal(2, emp.BodyDamage);
            Assert.Equal(28, empTarget.Hp);
        }

        [Test]
        public static void MultipleSegmentsSettleSequentially()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 30, shield: 5);

            DamageResult first = Deal(world, enemy, 6, DamageType.Normal);
            Assert.Equal(3, first.ShieldDamage);
            Assert.Equal(0, first.BodyDamage);
            Assert.Equal(2, enemy.Shield);

            DamageResult second = Deal(world, enemy, 6, DamageType.Normal);
            Assert.Equal(2, second.ShieldDamage);
            Assert.Equal(1, second.BodyDamage);
            Assert.Equal(0, enemy.Shield);
            Assert.Equal(29, enemy.Hp);
        }

        [Test]
        public static void KillingLastEnemyDuringBattleEndsWithVictory()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(1, 0, hp: 6, shield: 0);
            world.Engine.StartBattle();

            Deal(world, enemy, 6, DamageType.Normal);

            Assert.Equal(0, enemy.Hp);
            Assert.Equal(BattlePhase.Ended, world.Engine.Phase);
            Assert.Equal(BattleOutcome.PlayerVictory, world.Engine.Outcome);
        }

        [Test]
        public static void KillingPlayerDuringBattleEndsWithDefeat()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0);
            world.Engine.StartBattle();

            world.Engine.Damage.Deal(new DamageSegment
            {
                Target = world.Player,
                Amount = 100,
                Type = DamageType.Normal,
                Origin = DamageOrigin.EnemyAttack
            });

            Assert.Equal(BattlePhase.Ended, world.Engine.Phase);
            Assert.Equal(BattleOutcome.PlayerDefeat, world.Engine.Outcome);
        }
    }
}
