using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Serialization
{
    [Serializable]
    public sealed class MapLinkDto
    {
        public int id;
        public int fromCellId;
        public int toCellId;
        public string kind = string.Empty;
        public bool isBidirectional;
        public int cost = 1;
        public List<MapPropertyDto> properties = new List<MapPropertyDto>();
    }
}
