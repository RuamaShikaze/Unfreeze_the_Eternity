namespace Unfreeze.Eternity.Map.Regions
{
    /// <summary>
    /// Declares which standard map blocking property should clip a placed region. The editor can
    /// preview the result and runtime callers can override the filter in the placement query.
    /// </summary>
    public enum RegionObstacleFilter
    {
        None = 0,

        /// <summary>Filter with cell property "cell.blocks_attack_range".</summary>
        AttackRange = 1,

        /// <summary>Filter with cell property "cell.blocks_line_of_sight".</summary>
        LineOfSight = 2
    }
}
