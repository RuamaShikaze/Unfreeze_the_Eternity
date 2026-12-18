using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.Cards
{
    /// <summary>
    /// Runtime card metadata for one action. Values are generated from 卡牌库/test.db (v0.2) by
    /// 卡牌库/tools/generate_runtime_catalog.py. Display fields (names, rarity, description, etc.)
    /// are available for every card; battle execution is only available for IDs in
    /// <see cref="ActionCatalog.SupportedIds"/>.
    /// </summary>
    public sealed class RuntimeActionInfo
    {
        public string Id { get; internal set; }

        public string NameZh { get; internal set; }

        public string NameEn { get; internal set; }

        public string Rarity { get; internal set; }

        public string RarityZh { get; internal set; }

        public ActionCategory Category { get; internal set; }

        public CardCostKind CostKind { get; internal set; }

        /// <summary>Fixed base cost. Zero for X-cost actions (consult <see cref="CostDisplay"/>).</summary>
        public int BaseCost { get; internal set; }

        public string CostDisplay { get; internal set; }

        public TargetMode TargetMode { get; internal set; }

        /// <summary>Integer range, or null when this action uses <see cref="RangeFormula"/>.</summary>
        public int? Range { get; internal set; }

        public string RangeFormula { get; internal set; }

        public string AreaTemplateId { get; internal set; }

        public bool Exhaust { get; internal set; }

        public MovementTraits MovementTraits { get; internal set; }

        public string Description { get; internal set; }

        public string PlayRestriction { get; internal set; }

        public IReadOnlyList<string> Keywords { get; internal set; }

        public string LibraryScope { get; internal set; }

        public string OwnerHero { get; internal set; }
    }
}
