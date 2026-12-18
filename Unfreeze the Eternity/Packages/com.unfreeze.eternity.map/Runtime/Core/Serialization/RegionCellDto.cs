using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Serialization
{
    [Serializable]
    public sealed class RegionCellDto
    {
        public int q;
        public int r;
        public List<double> values = new List<double>();
        public List<MapPropertyDto> properties = new List<MapPropertyDto>();
    }
}
