using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Map.Serialization
{
    [Serializable]
    public sealed class RegionDataDto
    {
        public string id = string.Empty;
        public string displayName = string.Empty;
        public int version = 1;
        public string kind = RegionKinds.Generic;
        public string anchor = RegionAnchors.Actor;
        public RegionObstacleFilter obstacleFilter = RegionObstacleFilter.None;
        public List<MapPropertyDto> metadata = new List<MapPropertyDto>();
        public List<RegionCellDto> cells = new List<RegionCellDto>();
    }
}
