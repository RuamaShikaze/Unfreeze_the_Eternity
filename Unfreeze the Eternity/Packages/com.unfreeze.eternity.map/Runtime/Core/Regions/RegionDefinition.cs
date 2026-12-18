using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Regions
{
    /// <summary>
    /// Reusable finite hex region template: cells are relative to an origin (0, 0), not tied to
    /// a map. Maps, enemy attack patterns and action ranges share the same representation; a
    /// consumer places a region at an anchor cell (see RegionPlacementQuery).
    /// </summary>
    public sealed class RegionDefinition
    {
        private readonly HexCellSet<RegionCellData> _cells = new HexCellSet<RegionCellData>();
        private string _displayName;
        private int _version;
        private string _kind = RegionKinds.Generic;
        private string _anchor = RegionAnchors.Actor;
        private RegionObstacleFilter _obstacleFilter = RegionObstacleFilter.None;

        public RegionDefinition(string id, string displayName = null)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Region id must be a non-empty string.", nameof(id));
            }
            Id = id;
            _displayName = displayName ?? string.Empty;
            _version = 1;
        }

        public string Id { get; }

        public string DisplayName
        {
            get { return _displayName; }
            set { _displayName = value ?? string.Empty; }
        }

        public int Version
        {
            get { return _version; }
            set
            {
                if (value < 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Region version must be at least 1.");
                }
                _version = value;
            }
        }

        /// <summary>Extensible consumer category; see <see cref="RegionKinds"/>.</summary>
        public string Kind
        {
            get { return _kind; }
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    throw new ArgumentException("Region kind must be a non-empty string.", nameof(value));
                }
                _kind = value;
            }
        }

        /// <summary>Extensible origin semantic; see <see cref="RegionAnchors"/>.</summary>
        public string Anchor
        {
            get { return _anchor; }
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    throw new ArgumentException("Region anchor must be a non-empty string.", nameof(value));
                }
                _anchor = value;
            }
        }

        public RegionObstacleFilter ObstacleFilter
        {
            get { return _obstacleFilter; }
            set
            {
                if (!Enum.IsDefined(typeof(RegionObstacleFilter), value))
                {
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown region obstacle filter.");
                }
                _obstacleFilter = value;
            }
        }

        public PropertyBag Metadata { get; } = new PropertyBag();

        public int CellCount
        {
            get { return _cells.Count; }
        }

        /// <summary>Region-relative coordinates ordered by Q then R.</summary>
        public IEnumerable<HexCoord> Coordinates
        {
            get { return _cells.Keys; }
        }

        public IEnumerable<KeyValuePair<HexCoord, RegionCellData>> Cells
        {
            get { return _cells; }
        }

        public bool HasCell(HexCoord coord)
        {
            return _cells.ContainsKey(coord);
        }

        public bool TryGetCell(HexCoord coord, out RegionCellData data)
        {
            return _cells.TryGetValue(coord, out data);
        }

        public RegionCellData GetCell(HexCoord coord)
        {
            RegionCellData data;
            if (!_cells.TryGetValue(coord, out data))
            {
                throw new KeyNotFoundException("Region cell " + coord + " does not exist.");
            }
            return data;
        }

        public RegionCellData AddCell(HexCoord coord)
        {
            if (_cells.ContainsKey(coord))
            {
                throw new InvalidOperationException("Region cell " + coord + " already exists.");
            }
            var data = new RegionCellData();
            _cells.Add(coord, data);
            return data;
        }

        public RegionCellData GetOrAddCell(HexCoord coord)
        {
            RegionCellData data;
            if (_cells.TryGetValue(coord, out data))
            {
                return data;
            }
            data = new RegionCellData();
            _cells.Add(coord, data);
            return data;
        }

        public bool RemoveCell(HexCoord coord)
        {
            return _cells.Remove(coord);
        }

        public void ClearCells()
        {
            _cells.Clear();
        }

        public override string ToString()
        {
            return "Region '" + Id + "' (" + _cells.Count + " cells, " + _kind + ")";
        }
    }
}
