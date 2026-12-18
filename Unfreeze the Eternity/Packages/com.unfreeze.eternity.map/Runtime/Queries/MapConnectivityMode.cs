namespace Unfreeze.Eternity.Map.Queries
{
    public enum MapConnectivityMode
    {
        /// <summary>
        /// All playable cells are checked using structural adjacency and all links, regardless
        /// of passability or costs. This is the default "data structure is connected" check.
        /// </summary>
        Structural = 0,

        /// <summary>
        /// Only playable + passable cells are nodes. Ordinary adjacency and links between those
        /// nodes are checked. This is a stricter static movement check; dynamic blockers are
        /// still outside the map data and are not considered.
        /// </summary>
        Traversable = 1
    }
}
