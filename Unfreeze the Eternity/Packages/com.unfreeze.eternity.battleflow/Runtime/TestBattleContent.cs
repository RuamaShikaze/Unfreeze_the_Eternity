namespace Unfreeze.Eternity.BattleFlow
{
    /// <summary>
    /// Fixed draw order for BattleTest1. Battle definitions are supplied by the card package's
    /// Unfreeze.Eternity.Cards.ActionCatalog; this class only holds the test deck sequence.
    /// 01005 and 01015 are generated during play and are intentionally not listed here.
    /// </summary>
    public static class TestBattleContent
    {
        public const string StrikeId = "01001";          // 打击
        public const string VoidStrikeId = "01002";      // 绝空
        public const string MikiriId = "01005";          // 见切 (generated)
        public const string EvadeId = "01009";           // 回避
        public const string NakatoStanceId = "01014";    // 纳刀架势
        public const string IaiId = "01015";             // 居合 (generated)
        public const string KanpoId = "01028";           // 看破

        /// <summary>
        /// Ordered draw pile for the test battle: 01002×3, 01001×1, 01009×4, 01028×1, 01014×1.
        /// The order is chosen so the opening five contain 看破 / 纳刀架势 / one attack / one move.
        /// </summary>
        public static readonly string[] TestDeckOrder =
        {
            KanpoId,
            NakatoStanceId,
            VoidStrikeId,
            EvadeId,
            StrikeId,
            VoidStrikeId,
            VoidStrikeId,
            EvadeId,
            EvadeId,
            EvadeId
        };
    }
}
