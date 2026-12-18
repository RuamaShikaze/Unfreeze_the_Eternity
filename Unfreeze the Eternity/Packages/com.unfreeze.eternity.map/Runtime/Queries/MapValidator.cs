using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map.Queries
{
    /// <summary>
    /// Validates authored map data. Two connectivity modes are provided: Structural (default)
    /// checks that the playable cell graph, including directed links, is reachable from a root;
    /// Traversable additionally excludes non-passable cells. Dynamic combat state is never
    /// part of this validation.
    /// </summary>
    public static class MapValidator
    {
        public static MapValidationReport Validate(HexMap map, MapValidationOptions options = null)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }
            options = options ?? new MapValidationOptions();
            var diagnostics = new List<MapDiagnostic>();

            if (string.IsNullOrWhiteSpace(map.Id))
            {
                AddError(diagnostics, MapDiagnosticCode.EmptyMapId, "Map id must not be empty.");
            }
            if (map.CellCount == 0)
            {
                AddError(diagnostics, MapDiagnosticCode.EmptyMap, "Map contains no cells.");
            }

            var cells = new List<HexCell>(map.Cells);
            ValidateCells(cells, diagnostics);
            ValidateLinks(map, diagnostics);
            ValidateSlots(map, diagnostics);
            ValidateRequiredSlots(map, options, diagnostics);

            int playableCount = 0;
            for (int i = 0; i < cells.Count; i++)
            {
                if (ReadBoolean(cells[i], CellPropertyKeys.Playable, true))
                {
                    playableCount++;
                }
            }
            if (cells.Count > 0 && playableCount == 0)
            {
                AddError(diagnostics, MapDiagnosticCode.NoPlayableCells, "Map has no playable cells.");
            }

            if (options.RequirePlayableCellsConnected)
            {
                ValidateConnectivity(map, cells, options, playableCount, diagnostics);
            }

            return new MapValidationReport(diagnostics);
        }

        private static void ValidateCells(List<HexCell> cells, List<MapDiagnostic> diagnostics)
        {
            var positions = new HashSet<MapCellPosition>();
            for (int i = 0; i < cells.Count; i++)
            {
                HexCell cell = cells[i];
                if (cell.Id <= 0)
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.InvalidCellId,
                        "Cell id must be positive.",
                        new[] { cell.Id });
                }
                if (!positions.Add(cell.Position))
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.DuplicateCellPosition,
                        "Two cells occupy " + cell.Position + ".",
                        new[] { cell.Id });
                }

                IReadOnlyList<PropertyKey> standardKeys = CellPropertyKeys.StandardKeys;
                for (int k = 0; k < standardKeys.Count; k++)
                {
                    PropertyKey key = standardKeys[k];
                    PropertyValue value;
                    if (!cell.Properties.TryGetValue(key, out value))
                    {
                        continue;
                    }
                    PropertyValueKind expectedKind;
                    if (!CellPropertyKeys.TryGetExpectedKind(key, out expectedKind))
                    {
                        continue;
                    }
                    if (value.Kind != expectedKind)
                    {
                        AddError(
                            diagnostics,
                            MapDiagnosticCode.InvalidStandardPropertyType,
                            "Cell #" + cell.Id + " property '" + key + "' must be " + expectedKind +
                            " but is " + value.Kind + ".",
                            new[] { cell.Id });
                        continue;
                    }
                    if (key == CellPropertyKeys.MoveCost && value.AsInteger() < 0)
                    {
                        AddError(
                            diagnostics,
                            MapDiagnosticCode.InvalidStandardPropertyValue,
                            "Cell #" + cell.Id + " move cost must be non-negative; got " + value.AsInteger() + ".",
                            new[] { cell.Id });
                    }
                }
            }
        }

        private static void ValidateLinks(HexMap map, List<MapDiagnostic> diagnostics)
        {
            foreach (MapLink link in map.Links)
            {
                if (string.IsNullOrWhiteSpace(link.Kind))
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.InvalidLink,
                        "Link #" + link.Id + " has an empty kind.",
                        linkId: link.Id);
                }
                if (link.FromCellId == link.ToCellId)
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.InvalidLink,
                        "Link #" + link.Id + " connects a cell to itself.",
                        linkId: link.Id);
                }
                if (link.Cost < 0)
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.InvalidLink,
                        "Link #" + link.Id + " has negative cost " + link.Cost + ".",
                        linkId: link.Id);
                }
                HexCell ignored;
                if (!map.TryGetCell(link.FromCellId, out ignored) || !map.TryGetCell(link.ToCellId, out ignored))
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.InvalidLink,
                        "Link #" + link.Id + " references a missing endpoint cell.",
                        new[] { link.FromCellId, link.ToCellId },
                        linkId: link.Id);
                }
            }
        }

        private static void ValidateSlots(HexMap map, List<MapDiagnostic> diagnostics)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (MapSlot slot in map.Slots)
            {
                if (string.IsNullOrWhiteSpace(slot.Name))
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.InvalidSlot,
                        "A slot has an empty name.",
                        slotName: slot.Name);
                }
                else if (!names.Add(slot.Name))
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.InvalidSlot,
                        "Slot name '" + slot.Name + "' appears more than once.",
                        slotName: slot.Name);
                }

                if (string.IsNullOrWhiteSpace(slot.Kind))
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.InvalidSlot,
                        "Slot '" + slot.Name + "' has an empty kind.",
                        slotName: slot.Name);
                }

                if (slot.IsEmpty)
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.EmptySlot,
                        "Slot '" + slot.Name + "' references no cells.",
                        slotName: slot.Name);
                }

                for (int i = 0; i < slot.CellIds.Count; i++)
                {
                    int cellId = slot.CellIds[i];
                    HexCell ignored;
                    if (!map.TryGetCell(cellId, out ignored))
                    {
                        AddError(
                            diagnostics,
                            MapDiagnosticCode.SlotCellMissing,
                            "Slot '" + slot.Name + "' references missing cell #" + cellId + ".",
                            new[] { cellId },
                            slot.Name);
                    }
                }
            }
        }

        private static void ValidateRequiredSlots(
            HexMap map,
            MapValidationOptions options,
            List<MapDiagnostic> diagnostics)
        {
            if (options.RequiredSlotNames == null)
            {
                return;
            }
            for (int i = 0; i < options.RequiredSlotNames.Count; i++)
            {
                string name = options.RequiredSlotNames[i];
                MapSlot ignored;
                if (!map.TryGetSlot(name, out ignored))
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.MissingRequiredSlot,
                        "Required slot '" + name + "' is missing.",
                        slotName: name);
                }
            }
        }

        private static void ValidateConnectivity(
            HexMap map,
            List<HexCell> cells,
            MapValidationOptions options,
            int playableCount,
            List<MapDiagnostic> diagnostics)
        {
            if (playableCount == 0)
            {
                return;
            }

            if (options.ConnectivityMode != MapConnectivityMode.Structural &&
                options.ConnectivityMode != MapConnectivityMode.Traversable)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    options.ConnectivityMode,
                    "Unknown connectivity mode.");
            }

            var nodes = new HashSet<int>();
            for (int i = 0; i < cells.Count; i++)
            {
                HexCell cell = cells[i];
                if (!ReadBoolean(cell, CellPropertyKeys.Playable, true))
                {
                    continue;
                }
                if (options.ConnectivityMode == MapConnectivityMode.Traversable &&
                    !ReadBoolean(cell, CellPropertyKeys.Passable, true))
                {
                    continue;
                }
                nodes.Add(cell.Id);
            }

            if (nodes.Count == 0)
            {
                AddError(
                    diagnostics,
                    MapDiagnosticCode.NoTraversableCells,
                    "No playable and passable cells exist for traversable connectivity.");
                return;
            }

            int root;
            if (options.StartCellId.HasValue)
            {
                int requestedRoot = options.StartCellId.Value;
                if (!nodes.Contains(requestedRoot))
                {
                    AddError(
                        diagnostics,
                        MapDiagnosticCode.InvalidConnectivityStart,
                        "Connectivity start cell #" + requestedRoot +
                        " is missing, not playable, or (in Traversable mode) not passable.",
                        new[] { requestedRoot });
                    return;
                }
                root = requestedRoot;
            }
            else
            {
                root = int.MaxValue;
                foreach (int id in nodes)
                {
                    if (id < root)
                    {
                        root = id;
                    }
                }
            }

            var visited = Traverse(map, root, nodes);
            var orderedNodes = new List<int>(nodes);
            orderedNodes.Sort();
            var remaining = new HashSet<int>(orderedNodes);
            remaining.ExceptWith(visited);
            while (remaining.Count > 0)
            {
                int componentRoot = int.MaxValue;
                foreach (int id in remaining)
                {
                    if (id < componentRoot)
                    {
                        componentRoot = id;
                    }
                }

                HashSet<int> component = Traverse(map, componentRoot, nodes);
                component.IntersectWith(remaining);
                var componentCells = new List<int>(component);
                componentCells.Sort();
                remaining.ExceptWith(component);

                string mode = options.ConnectivityMode == MapConnectivityMode.Structural
                    ? "structural"
                    : "traversable";
                AddError(
                    diagnostics,
                    MapDiagnosticCode.DisconnectedPlayableCells,
                    "Playable cells are not " + mode + "-reachable from cell #" + root + " via hex adjacency/links.",
                    componentCells);
            }
        }

        private static HashSet<int> Traverse(HexMap map, int start, HashSet<int> nodes)
        {
            var visited = new HashSet<int>();
            var queue = new Queue<int>();
            visited.Add(start);
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                IReadOnlyList<MapEdge> edges = MapTopologyQuery.GetOutgoingEdges(map, current);
                for (int i = 0; i < edges.Count; i++)
                {
                    int next = edges[i].ToCellId;
                    if (nodes.Contains(next) && visited.Add(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }
            return visited;
        }

        private static bool ReadBoolean(HexCell cell, PropertyKey key, bool fallback)
        {
            PropertyValue value;
            if (cell.Properties.TryGetValue(key, out value) &&
                value.Kind == PropertyValueKind.Boolean)
            {
                return value.AsBoolean();
            }
            return fallback;
        }

        private static void AddError(
            List<MapDiagnostic> diagnostics,
            MapDiagnosticCode code,
            string message,
            IEnumerable<int> cellIds = null,
            string slotName = null,
            int? linkId = null)
        {
            diagnostics.Add(new MapDiagnostic(
                code,
                MapDiagnosticSeverity.Error,
                message,
                cellIds,
                slotName,
                linkId));
        }
    }
}
