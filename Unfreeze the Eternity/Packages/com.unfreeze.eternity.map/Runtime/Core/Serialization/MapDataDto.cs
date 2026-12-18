using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Serialization
{
    [Serializable]
    public sealed class MapDataDto
    {
        public string id = string.Empty;
        public string displayName = string.Empty;
        public int version = 1;
        public List<MapPropertyDto> metadata = new List<MapPropertyDto>();
        public List<MapCellDto> cells = new List<MapCellDto>();
        public List<MapLinkDto> links = new List<MapLinkDto>();
        public List<MapSlotDto> slots = new List<MapSlotDto>();
    }
}
