using System;
using System.Collections.Generic;
using System.Linq;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// Mutable authored map data. Cells, links, named slots and metadata are stored here;
    /// dynamic combat state (unit occupancy, temporary blockers, etc.) is intentionally NOT
    /// part of this type. Query helpers live in the separate Queries assembly.
    /// </summary>
    public sealed class HexMap
    {
        private readonly SortedDictionary<int, HexCell> _cells = new SortedDictionary<int, HexCell>();
        private readonly Dictionary<MapCellPosition, int> _cellIdsByPosition =
            new Dictionary<MapCellPosition, int>();
        private readonly SortedDictionary<int, MapLink> _links = new SortedDictionary<int, MapLink>();
        private readonly Dictionary<int, List<MapLink>> _linksByCell = new Dictionary<int, List<MapLink>>();
        private readonly Dictionary<string, MapSlot> _slots = new Dictionary<string, MapSlot>(StringComparer.Ordinal);
        private int _nextCellId = 1;
        private int _nextLinkId = 1;
        private string _displayName;
        private int _version;

        public HexMap(string id, string displayName = null, int version = 1)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Map id must be a non-empty string.", nameof(id));
            }
            if (version < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(version), version, "Map version must be at least 1.");
            }
            Id = id;
            _displayName = displayName ?? string.Empty;
            _version = version;
            Metadata = new PropertyBag();
        }

        /// <summary>Stable machine identifier; never changed by editing a map.</summary>
        public string Id { get; }

        public string DisplayName
        {
            get { return _displayName; }
            set { _displayName = value ?? string.Empty; }
        }

        /// <summary>Content revision of this map asset.</summary>
        public int Version
        {
            get { return _version; }
            set
            {
                if (value < 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Map version must be at least 1.");
                }
                _version = value;
            }
        }

        public PropertyBag Metadata { get; }

        public int CellCount
        {
            get { return _cells.Count; }
        }

        public int LinkCount
        {
            get { return _links.Count; }
        }

        public int SlotCount
        {
            get { return _slots.Count; }
        }

        /// <summary>Cells ordered by id.</summary>
        public IEnumerable<HexCell> Cells
        {
            get { return _cells.Values; }
        }

        /// <summary>Links ordered by id.</summary>
        public IEnumerable<MapLink> Links
        {
            get { return _links.Values; }
        }

        /// <summary>Slots ordered by name.</summary>
        public IEnumerable<MapSlot> Slots
        {
            get { return _slots.Values.OrderBy(slot => slot.Name, StringComparer.Ordinal); }
        }

        public IReadOnlyList<int> GetPlanes()
        {
            var planes = new SortedSet<int>();
            foreach (HexCell cell in _cells.Values)
            {
                planes.Add(cell.Plane);
            }
            return new List<int>(planes);
        }

        public IReadOnlyList<HexCell> GetCellsOnPlane(int plane)
        {
            var result = new List<HexCell>();
            foreach (HexCell cell in _cells.Values)
            {
                if (cell.Plane == plane)
                {
                    result.Add(cell);
                }
            }
            return result;
        }

        // ---------------------------------------------------------------------
        // Cells
        // ---------------------------------------------------------------------

        public HexCell AddCell(HexCoord coord, int plane = 0)
        {
            return AddCellCore(null, coord, plane, null);
        }

        public HexCell AddCell(HexCoord coord, int plane, PropertyBag properties)
        {
            return AddCellCore(null, coord, plane, properties);
        }

        /// <summary>Adds a cell with an explicit stable id; useful for import and golden data.</summary>
        public HexCell AddCellWithId(int id, HexCoord coord, int plane = 0, PropertyBag properties = null)
        {
            if (id <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(id), id, "Cell ids must be positive.");
            }
            return AddCellCore(id, coord, plane, properties);
        }

        private HexCell AddCellCore(int? requestedId, HexCoord coord, int plane, PropertyBag properties)
        {
            var position = new MapCellPosition(plane, coord);
            int occupyingId;
            if (_cellIdsByPosition.TryGetValue(position, out occupyingId))
            {
                throw new InvalidOperationException(
                    "Cell #" + occupyingId + " already occupies " + position + ".");
            }

            int id = requestedId.HasValue ? requestedId.Value : _nextCellId;
            if (id <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(requestedId), id, "Cell ids must be positive.");
            }
            if (_cells.ContainsKey(id))
            {
                throw new InvalidOperationException("Cell id #" + id + " is already in use.");
            }

            var cell = new HexCell(id, coord, plane, properties != null ? properties.Clone() : null);
            _cells.Add(id, cell);
            _cellIdsByPosition.Add(position, id);
            if (id >= _nextCellId)
            {
                _nextCellId = id + 1;
            }
            return cell;
        }

        public HexCell GetCell(int cellId)
        {
            HexCell cell;
            if (!_cells.TryGetValue(cellId, out cell))
            {
                throw new KeyNotFoundException("Cell #" + cellId + " does not exist.");
            }
            return cell;
        }

        public bool TryGetCell(int cellId, out HexCell cell)
        {
            return _cells.TryGetValue(cellId, out cell);
        }

        public HexCell GetCellAt(HexCoord coord, int plane = 0)
        {
            HexCell cell;
            if (!TryGetCellAt(coord, plane, out cell))
            {
                throw new KeyNotFoundException("No cell exists at plane " + plane + " " + coord + ".");
            }
            return cell;
        }

        public bool TryGetCellAt(HexCoord coord, out HexCell cell)
        {
            return TryGetCellAt(coord, 0, out cell);
        }

        public bool TryGetCellAt(HexCoord coord, int plane, out HexCell cell)
        {
            int id;
            if (_cellIdsByPosition.TryGetValue(new MapCellPosition(plane, coord), out id))
            {
                cell = _cells[id];
                return true;
            }
            cell = null;
            return false;
        }

        public bool HasCellAt(HexCoord coord, int plane = 0)
        {
            return _cellIdsByPosition.ContainsKey(new MapCellPosition(plane, coord));
        }

        /// <summary>
        /// Removes a cell. The cell must not be referenced by a link or a named slot; remove
        /// those references first. This keeps every returned map structurally consistent.
        /// </summary>
        public bool RemoveCell(int cellId)
        {
            HexCell cell;
            if (!_cells.TryGetValue(cellId, out cell))
            {
                return false;
            }

            List<MapLink> incidentLinks;
            if (_linksByCell.TryGetValue(cellId, out incidentLinks) && incidentLinks.Count > 0)
            {
                throw new InvalidOperationException(
                    "Cell #" + cellId + " is referenced by link #" + incidentLinks[0].Id + "; remove the link before removing the cell.");
            }

            MapSlot referencingSlot = null;
            foreach (MapSlot slot in _slots.Values)
            {
                if (slot.ContainsCell(cellId))
                {
                    referencingSlot = slot;
                    break;
                }
            }
            if (referencingSlot != null)
            {
                throw new InvalidOperationException(
                    "Cell #" + cellId + " is referenced by slot '" + referencingSlot.Name + "'; remove it from the slot before removing the cell.");
            }

            _cells.Remove(cellId);
            _cellIdsByPosition.Remove(cell.Position);
            return true;
        }

        /// <summary>
        /// Moves a cell to another coordinate/plane while preserving its id and all links and
        /// slot references. Adjacency is derived from position, so it updates immediately.
        /// </summary>
        public void MoveCell(int cellId, HexCoord newCoord, int newPlane = 0)
        {
            HexCell cell = GetCell(cellId);
            var oldPosition = cell.Position;
            var newPosition = new MapCellPosition(newPlane, newCoord);
            if (oldPosition == newPosition)
            {
                return;
            }

            int occupyingId;
            if (_cellIdsByPosition.TryGetValue(newPosition, out occupyingId) && occupyingId != cellId)
            {
                throw new InvalidOperationException(
                    "Cell #" + occupyingId + " already occupies " + newPosition + ".");
            }

            _cellIdsByPosition.Remove(oldPosition);
            cell.SetPosition(newCoord, newPlane);
            _cellIdsByPosition.Add(newPosition, cellId);
        }

        // ---------------------------------------------------------------------
        // Links
        // ---------------------------------------------------------------------

        public MapLink AddLink(
            int fromCellId,
            int toCellId,
            string kind,
            bool bidirectional = false,
            int cost = 1,
            PropertyBag properties = null)
        {
            return AddLinkCore(null, fromCellId, toCellId, kind, bidirectional, cost, properties);
        }

        /// <summary>Adds a link with an explicit stable id.</summary>
        public MapLink AddLinkWithId(
            int id,
            int fromCellId,
            int toCellId,
            string kind,
            bool bidirectional = false,
            int cost = 1,
            PropertyBag properties = null)
        {
            if (id <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(id), id, "Link ids must be positive.");
            }
            return AddLinkCore(id, fromCellId, toCellId, kind, bidirectional, cost, properties);
        }

        private MapLink AddLinkCore(
            int? requestedId,
            int fromCellId,
            int toCellId,
            string kind,
            bool bidirectional,
            int cost,
            PropertyBag properties)
        {
            if (string.IsNullOrWhiteSpace(kind))
            {
                throw new ArgumentException("Link kind must be a non-empty string.", nameof(kind));
            }
            if (cost < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(cost), cost, "Link cost must be non-negative.");
            }
            if (fromCellId == toCellId)
            {
                throw new ArgumentException("A link cannot connect a cell to itself.");
            }
            GetCell(fromCellId);
            GetCell(toCellId);

            int id = requestedId.HasValue ? requestedId.Value : _nextLinkId;
            if (id <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(requestedId), id, "Link ids must be positive.");
            }
            if (_links.ContainsKey(id))
            {
                throw new InvalidOperationException("Link id #" + id + " is already in use.");
            }

            var link = new MapLink(
                id,
                fromCellId,
                toCellId,
                kind,
                bidirectional,
                cost,
                properties != null ? properties.Clone() : null);
            _links.Add(id, link);
            AddLinkReference(fromCellId, link);
            AddLinkReference(toCellId, link);
            if (id >= _nextLinkId)
            {
                _nextLinkId = id + 1;
            }
            return link;
        }

        private void AddLinkReference(int cellId, MapLink link)
        {
            List<MapLink> links;
            if (!_linksByCell.TryGetValue(cellId, out links))
            {
                links = new List<MapLink>();
                _linksByCell.Add(cellId, links);
            }

            int index = 0;
            while (index < links.Count && links[index].Id < link.Id)
            {
                index++;
            }
            links.Insert(index, link);
        }

        public MapLink GetLink(int linkId)
        {
            MapLink link;
            if (!_links.TryGetValue(linkId, out link))
            {
                throw new KeyNotFoundException("Link #" + linkId + " does not exist.");
            }
            return link;
        }

        public bool TryGetLink(int linkId, out MapLink link)
        {
            return _links.TryGetValue(linkId, out link);
        }

        public bool RemoveLink(int linkId)
        {
            MapLink link;
            if (!_links.TryGetValue(linkId, out link))
            {
                return false;
            }

            _links.Remove(linkId);
            RemoveLinkReference(link.FromCellId, link);
            RemoveLinkReference(link.ToCellId, link);
            return true;
        }

        private void RemoveLinkReference(int cellId, MapLink link)
        {
            List<MapLink> links;
            if (!_linksByCell.TryGetValue(cellId, out links))
            {
                return;
            }
            links.Remove(link);
            if (links.Count == 0)
            {
                _linksByCell.Remove(cellId);
            }
        }

        /// <summary>All links touching the cell, in both directions and ordered by link id.</summary>
        public IReadOnlyList<MapLink> GetIncidentLinks(int cellId)
        {
            GetCell(cellId);
            List<MapLink> links;
            if (!_linksByCell.TryGetValue(cellId, out links))
            {
                return Array.Empty<MapLink>();
            }
            return links.AsReadOnly();
        }

        /// <summary>Links traversable away from the given cell, ordered by link id.</summary>
        public IReadOnlyList<MapLink> GetOutgoingLinks(int cellId)
        {
            IReadOnlyList<MapLink> incident = GetIncidentLinks(cellId);
            var result = new List<MapLink>();
            for (int i = 0; i < incident.Count; i++)
            {
                MapLink link = incident[i];
                if (link.IsOutgoingFrom(cellId))
                {
                    result.Add(link);
                }
            }
            return result.AsReadOnly();
        }

        // ---------------------------------------------------------------------
        // Named slots
        // ---------------------------------------------------------------------

        public MapSlot AddSlot(string name, string kind, params int[] cellIds)
        {
            return AddSlot(name, kind, (IEnumerable<int>)cellIds, null);
        }

        public MapSlot AddSlot(
            string name,
            string kind,
            IEnumerable<int> cellIds,
            PropertyBag properties = null)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Slot name must be a non-empty string.", nameof(name));
            }
            if (string.IsNullOrWhiteSpace(kind))
            {
                throw new ArgumentException("Slot kind must be a non-empty string.", nameof(kind));
            }
            if (cellIds == null)
            {
                throw new ArgumentNullException(nameof(cellIds));
            }
            if (_slots.ContainsKey(name))
            {
                throw new InvalidOperationException("Slot '" + name + "' already exists.");
            }

            List<int> validatedCells = ValidateSlotCells(cellIds);
            var slot = new MapSlot(
                name,
                kind,
                validatedCells,
                properties != null ? properties.Clone() : null);
            _slots.Add(name, slot);
            return slot;
        }

        public MapSlot GetSlot(string name)
        {
            MapSlot slot;
            if (!TryGetSlot(name, out slot))
            {
                throw new KeyNotFoundException("Slot '" + name + "' does not exist.");
            }
            return slot;
        }

        public bool TryGetSlot(string name, out MapSlot slot)
        {
            if (name == null)
            {
                slot = null;
                return false;
            }
            return _slots.TryGetValue(name, out slot);
        }

        public IReadOnlyList<MapSlot> GetSlotsByKind(string kind)
        {
            if (string.IsNullOrWhiteSpace(kind))
            {
                throw new ArgumentException("Slot kind must be a non-empty string.", nameof(kind));
            }
            var result = new List<MapSlot>();
            foreach (MapSlot slot in _slots.Values)
            {
                if (string.Equals(slot.Kind, kind, StringComparison.Ordinal))
                {
                    result.Add(slot);
                }
            }
            result.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return result;
        }

        public bool SetSlotCells(string name, IEnumerable<int> cellIds)
        {
            MapSlot slot;
            if (!TryGetSlot(name, out slot))
            {
                return false;
            }
            if (cellIds == null)
            {
                throw new ArgumentNullException(nameof(cellIds));
            }
            slot.ReplaceCells(ValidateSlotCells(cellIds));
            return true;
        }

        /// <summary>
        /// Renames a slot without changing its id references, kind, cells or properties.
        /// Returns false when the source slot does not exist.
        /// </summary>
        public bool RenameSlot(string name, string newName)
        {
            if (string.IsNullOrWhiteSpace(newName))
            {
                throw new ArgumentException("Slot name must be a non-empty string.", nameof(newName));
            }
            MapSlot slot;
            if (!TryGetSlot(name, out slot))
            {
                return false;
            }
            if (string.Equals(name, newName, StringComparison.Ordinal))
            {
                return true;
            }
            if (_slots.ContainsKey(newName))
            {
                throw new InvalidOperationException("Slot '" + newName + "' already exists.");
            }
            _slots.Remove(name);
            slot.Rename(newName);
            _slots.Add(newName, slot);
            return true;
        }

        public bool SetSlotKind(string name, string kind)
        {
            if (string.IsNullOrWhiteSpace(kind))
            {
                throw new ArgumentException("Slot kind must be a non-empty string.", nameof(kind));
            }
            MapSlot slot;
            if (!TryGetSlot(name, out slot))
            {
                return false;
            }
            slot.Kind = kind;
            return true;
        }

        public bool RemoveSlot(string name)
        {
            if (name == null)
            {
                return false;
            }
            return _slots.Remove(name);
        }

        private List<int> ValidateSlotCells(IEnumerable<int> cellIds)
        {
            var result = new List<int>();
            var seen = new HashSet<int>();
            foreach (int cellId in cellIds)
            {
                if (!_cells.ContainsKey(cellId))
                {
                    throw new KeyNotFoundException("Slot references missing cell #" + cellId + ".");
                }
                if (seen.Add(cellId))
                {
                    result.Add(cellId);
                }
            }
            return result;
        }

        public override string ToString()
        {
            return "HexMap '" + Id + "' (" + _cells.Count + " cells, " + _links.Count +
                   " links, " + _slots.Count + " slots)";
        }
    }
}
