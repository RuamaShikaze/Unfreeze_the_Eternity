namespace Unfreeze.Eternity.Map.Regions
{
    /// <summary>
    /// Convention names for <see cref="RegionDefinition.Anchor"/>. The anchor describes where
    /// a consumer should place the region's origin (0, 0); geometry and placement queries simply
    /// receive an anchor cell from the caller.
    /// </summary>
    public static class RegionAnchors
    {
        /// <summary>The unit or object that owns the region (caster, enemy, etc.).</summary>
        public const string Actor = "actor";

        /// <summary>A chosen target cell/unit.</summary>
        public const string Target = "target";

        /// <summary>A trigger source such as the enemy that triggered a prepared action.</summary>
        public const string Trigger = "trigger";

        /// <summary>A fixed position; the caller still supplies the corresponding anchor cell.</summary>
        public const string Fixed = "fixed";
    }
}
