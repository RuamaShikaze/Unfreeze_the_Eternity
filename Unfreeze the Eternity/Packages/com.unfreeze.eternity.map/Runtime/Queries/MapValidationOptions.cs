using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Queries
{
    public sealed class MapValidationOptions
    {
        public MapConnectivityMode ConnectivityMode { get; set; } = MapConnectivityMode.Structural;

        /// <summary>
        /// Optional cell from which connectivity is checked. When null, the lowest-id playable
        /// node is used as the root. Directed one-way links therefore matter.
        /// </summary>
        public int? StartCellId { get; set; }

        /// <summary>Slot names that must exist, for example a player-start slot.</summary>
        public IReadOnlyList<string> RequiredSlotNames { get; set; } = Array.Empty<string>();

        public bool RequirePlayableCellsConnected { get; set; } = true;
    }
}
