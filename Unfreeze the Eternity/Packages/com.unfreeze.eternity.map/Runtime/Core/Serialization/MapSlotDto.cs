using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Serialization
{
    [Serializable]
    public sealed class MapSlotDto
    {
        public string name = string.Empty;
        public string kind = string.Empty;
        public List<int> cellIds = new List<int>();
        public List<MapPropertyDto> properties = new List<MapPropertyDto>();
    }
}
