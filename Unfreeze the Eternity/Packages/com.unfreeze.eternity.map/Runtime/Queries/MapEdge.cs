using System;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// One outgoing graph edge: either ordinary same-plane hex adjacency or a special link.
    /// </summary>
    public readonly struct MapEdge
    {
        public int FromCellId { get; }
        public int ToCellId { get; }
        public int? LinkId { get; }

        public bool IsLink
        {
            get { return LinkId.HasValue; }
        }

        public MapEdge(int fromCellId, int toCellId, int? linkId)
        {
            FromCellId = fromCellId;
            ToCellId = toCellId;
            LinkId = linkId;
        }

        public override string ToString()
        {
            return "#" + FromCellId + " -> #" + ToCellId + (LinkId.HasValue ? " via link #" + LinkId.Value : " (hex)");
        }
    }
}
