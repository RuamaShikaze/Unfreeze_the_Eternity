using System;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Static-data traversal rules: a cell is enterable/stoppable when it is both playable and
    /// passable. Ordinary entry costs the cell's move cost; special links cost their own cost.
    /// This class performs no dynamic occupancy or temporary-blocker checks.
    /// </summary>
    public class DefaultTraversalRules : ITraversalRules
    {
        public static readonly DefaultTraversalRules Instance = new DefaultTraversalRules();

        public virtual bool CanEnterCell(HexMap map, HexCell cell)
        {
            return cell != null && cell.IsPlayable && cell.IsPassable;
        }

        public virtual bool CanStopOnCell(HexMap map, HexCell cell)
        {
            return CanEnterCell(map, cell);
        }

        public virtual int GetEnterCost(HexMap map, HexCell cell)
        {
            return cell == null ? 0 : Math.Max(0, cell.MoveCost);
        }

        public virtual bool CanUseLink(HexMap map, MapLink link, int fromCellId)
        {
            return link != null;
        }

        public virtual int GetLinkCost(HexMap map, MapLink link, int fromCellId)
        {
            return link == null ? 0 : Math.Max(0, link.Cost);
        }
    }
}
