namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Rule contract used by path/reachability queries. Static map data is read from the map;
    /// dynamic battle state (occupancy, temporary blockers, link locks) can be layered in by
    /// implementing this interface in the battle module.
    /// </summary>
    public interface ITraversalRules
    {
        /// <summary>Whether a cell may be entered (as an intermediate cell or as a destination).</summary>
        bool CanEnterCell(HexMap map, HexCell cell);

        /// <summary>Whether a path/range result may end on this cell.</summary>
        bool CanStopOnCell(HexMap map, HexCell cell);

        /// <summary>Cost of entering a cell via ordinary hex adjacency. Must be non-negative.</summary>
        int GetEnterCost(HexMap map, HexCell cell);

        /// <summary>Whether a special link may be traversed away from <paramref name="fromCellId"/>.</summary>
        bool CanUseLink(HexMap map, MapLink link, int fromCellId);

        /// <summary>
        /// Total cost of traversing a special link. The destination's enter cost is not added
        /// automatically. Must be non-negative.
        /// </summary>
        int GetLinkCost(HexMap map, MapLink link, int fromCellId);
    }
}
