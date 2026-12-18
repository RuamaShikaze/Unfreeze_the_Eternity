using System;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// A special traversable connection between two cells: stairs, ladders, teleports,
    /// one-way drops, and future link kinds. Ordinary hex adjacency is not stored as a link;
    /// it is derived from coordinate and plane. Links are explicit graph edges.
    /// </summary>
    public sealed class MapLink
    {
        internal MapLink(
            int id,
            int fromCellId,
            int toCellId,
            string kind,
            bool isBidirectional,
            int cost,
            PropertyBag properties)
        {
            Id = id;
            FromCellId = fromCellId;
            ToCellId = toCellId;
            Kind = kind;
            IsBidirectional = isBidirectional;
            Cost = cost;
            Properties = properties ?? new PropertyBag();
        }

        public int Id { get; }

        public int FromCellId { get; }

        public int ToCellId { get; }

        /// <summary>Extensible link kind, for example <see cref="MapLinkKinds.Stairs"/>.</summary>
        public string Kind { get; }

        public bool IsBidirectional { get; }

        /// <summary>Total cost of traversing this link from one end to the other.</summary>
        public int Cost { get; }

        public PropertyBag Properties { get; }

        public int GetOtherCellId(int cellId)
        {
            int other;
            if (!TryGetOtherCellId(cellId, out other))
            {
                throw new ArgumentException("Cell #" + cellId + " is not an endpoint of link #" + Id + ".", nameof(cellId));
            }
            return other;
        }

        public bool TryGetOtherCellId(int cellId, out int otherCellId)
        {
            if (cellId == FromCellId)
            {
                otherCellId = ToCellId;
                return true;
            }
            if (cellId == ToCellId)
            {
                otherCellId = FromCellId;
                return true;
            }
            otherCellId = 0;
            return false;
        }

        public bool IsIncidentTo(int cellId)
        {
            return cellId == FromCellId || cellId == ToCellId;
        }

        public bool IsOutgoingFrom(int cellId)
        {
            return cellId == FromCellId || (IsBidirectional && cellId == ToCellId);
        }

        public override string ToString()
        {
            return "Link #" + Id + " " + FromCellId + " -> " + ToCellId +
                   " (" + Kind + ", cost " + Cost + (IsBidirectional ? ", bidirectional" : ", one-way") + ")";
        }
    }
}
