using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Serialization
{
    [Serializable]
    public sealed class MapCellDto
    {
        public int id;
        public int plane;
        public int q;
        public int r;
        public List<MapPropertyDto> properties = new List<MapPropertyDto>();
    }
}
