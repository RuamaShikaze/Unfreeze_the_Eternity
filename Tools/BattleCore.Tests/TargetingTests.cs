using Unfreeze.Eternity.Battle;

namespace BattleCore.Tests
{
    internal static class TargetingTests
    {
        [Test]
        public static void SingleEnemyTargetIsBlockedByTerrainAndCardStaysInHand()
        {
            var world = new TestWorld();
            TestMaps.MakeWall(world.Map, 1, 0);
            BattleUnit blocked = world.AddEnemy(2, 0, hp: 20);
            BattleUnit reachable = world.AddEnemy(0, 1, hp: 20);
            world.Engine.StartBattle();
            ActionInstance strike = world.GiveCard(TestCards.DamageSingle("strike", 0, 5, range: 2));

            Assert.Throws<BattleRuleException>(delegate
            {
                world.Engine.PlayCard(strike.InstanceId, new ActionPlayRequest { TargetUnitId = blocked.Id });
            });
            Assert.Equal(CardZone.Hand, strike.Zone);
            Assert.Equal(20, blocked.Hp);

            world.Engine.PlayCard(strike.InstanceId, new ActionPlayRequest { TargetUnitId = reachable.Id });
            Assert.Equal(15, reachable.Hp);
        }

        [Test]
        public static void RangeRejectsTargetBeyondRange()
        {
            var world = new TestWorld();
            BattleUnit enemy = world.AddEnemy(2, 0, hp: 20);
            world.Engine.StartBattle();
            ActionInstance strike = world.GiveCard(TestCards.DamageSingle("short_strike", 0, 5, range: 1));

            Assert.Throws<BattleRuleException>(delegate
            {
                world.Engine.PlayCard(strike.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            });
            Assert.Equal(20, enemy.Hp);
            Assert.Equal(CardZone.Hand, strike.Zone);
        }

        [Test]
        public static void CellTargetAreaHitsOnlyEnemiesInsideArea()
        {
            var world = new TestWorld();
            BattleUnit inside = world.AddEnemy(1, 0, hp: 20);
            BattleUnit outside = world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();
            ActionInstance card = world.GiveCard(TestCards.DamageArea(
                "aoe", 0, TestCards.Disk("aoe", 1), 4, DamageType.Normal, range: 2, mode: TargetMode.Cell));

            world.Engine.PlayCard(card.InstanceId, new ActionPlayRequest { TargetCellId = world.CellId(1, 0) });

            Assert.Equal(16, inside.Hp);
            Assert.Equal(20, outside.Hp);
            Assert.Equal(40, world.Player.Hp);
            Assert.Equal(CardZone.Discard, card.Zone);
        }

        [Test]
        public static void SelfTargetedAreaCentersOnPlayerCell()
        {
            var world = new TestWorld();
            BattleUnit adjacent = world.AddEnemy(0, 1, hp: 20);
            world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();
            ActionInstance card = world.GiveCard(TestCards.DamageArea(
                "self_aoe", 0, TestCards.Disk("self_aoe", 1), 3, DamageType.Normal, range: 0, mode: TargetMode.Self));

            world.Engine.PlayCard(card.InstanceId);

            Assert.Equal(17, adjacent.Hp);
        }
    }
}
