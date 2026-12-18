namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>One edge of a concrete path.</summary>
    public readonly struct PathStep
    {
        public int FromCellId { get; }
        public int ToCellId { get; }
        public int? LinkId { get; }
        public int Cost { get; }

        public bool IsLink
        {
            get { return LinkId.HasValue; }
        }

        public PathStep(int fromCellId, int toCellId, int? linkId, int cost)
        {
            FromCellId = fromCellId;
            ToCellId = toCellId;
            LinkId = linkId;
            Cost = cost;
        }
    }
}
