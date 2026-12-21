using System.Collections.Generic;

namespace Unfreeze.Eternity.Run
{
    /// <summary>
    /// Temporary run configuration for the test hero. Card IDs and initial deck counts follow the
    /// current test contract (01002×3, 01001×1, 01009×4, 01028×1, 01014×1); the order mirrors the
    /// existing BattleTest1 draw order so its opening hand stays unchanged.
    /// </summary>
    public static class TestRunContent
    {
        public const string HeroId = "test_hero";
        public const string LibraryOwnerHeroId = "01";
        public const int DefaultRandomSeed = 20261218;
        public const string StrikeActionId = "01001";
        public const string EvadeActionId = "01009";

        private static readonly string[] InitialDeckOrder =
        {
            "01028",
            "01014",
            "01002",
            "01009",
            "01001",
            "01002",
            "01002",
            "01009",
            "01009",
            "01009"
        };

        private static readonly IReadOnlyList<string> InitialDeckView =
            System.Array.AsReadOnly(InitialDeckOrder);

        public static IReadOnlyList<string> InitialDeckActionIds
        {
            get { return InitialDeckView; }
        }

        public static RunStartConfig CreateStartConfig(int randomSeed = DefaultRandomSeed)
        {
            return new RunStartConfig(
                HeroId,
                LibraryOwnerHeroId,
                InitialDeckOrder,
                RunRewardSettings.CreateDefault(),
                randomSeed);
        }
    }
}
