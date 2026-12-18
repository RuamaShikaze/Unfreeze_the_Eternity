using Unfreeze.Eternity.Battle;

namespace BattleCore.Tests
{
    internal static class SmokeTests
    {
        [Test]
        public static void CanStartMinimalBattle()
        {
            var world = new TestWorld();
            world.FillDeck(5);
            world.AddEnemy(3, 0, hp: 10);
            world.Engine.StartBattle();
            Assert.Equal(BattlePhase.PlayerTurn, world.Engine.Phase);
            Assert.Equal(50, world.Engine.TimeRuler.Current);
            Assert.Equal(5, world.Engine.Cards.Hand.Count);
        }
    }
}
