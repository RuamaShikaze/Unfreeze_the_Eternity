# Changelog

## 0.4.0 — 2026-12-18

- Added explicit spawn/slot editing in the map editor: create player/enemy/item spawn slots from the selected cell, select and edit an existing slot's name/kind/cells, apply or revert edits, edit slot properties, and highlight the selected slot in the canvas.
- Added canvas markers for point slots (`P` player, `E` enemy, `I` item, `Z` zone, `O` objective, `S` other) and slot outlines.
- Added `MapSlotKinds.ItemSpawn` (`spawn.item`) and `HexMap.RenameSlot`; slot rename keeps cell references and properties.
- Added offline coverage for slot rename, duplicate-name/empty-name validation and item-spawn kind lookup (51 tests total).

## 0.3.0 — 2026-12-18

- Added reusable region templates (`RegionDefinition`, `RegionCellData`) with arbitrary or algorithmic shapes, ordered per-cell values, extensible cell properties, kind/anchor/obstacle-filter metadata and format-versioned DTO mapping.
- Added region placement queries: translate relative cells to an anchor, clip to map cells, optionally apply AttackRange/LineOfSight filtering from an independently selectable origin cell.
- Added Unity `RegionAsset` / `RegionJson`, region document round-trip tests, and a Region Editor window with disk/ring/line generation, paint/erase, per-cell values/properties, map preview and undo/redo.
- Added two demo region assets under `Assets/GameData/Regions/` for action-range and enemy-attack examples.

## 0.2.0 — 2026-12-18

- Added engine-neutral serialization DTOs (`formatVersion = 1`) and `MapDocumentMapper` for lossless `HexMap` round trips.
- Added Unity runtime adapter assembly: `MapAsset` (ScriptableObject) and `MapJson` (JsonUtility).
- Added Unity editor assembly with the IMGUI hex map editor window: pan/zoom canvas, paint/erase/property toggles, drag strokes, batch radius fill, cell property editing, links, slots, validation, JSON import/export and snapshot undo/redo.
- Added the fixed 290-cell debug arena asset (`Assets/GameData/Maps/DebugArena.asset`) with two planes, stairs, walls, mud, cover and named slots.
- Added 5 offline serialization tests (48 total) and executed Unity 2022.3 batch verification in an isolated copy, including asset creation and disk reload.

## 0.1.0 — 2026-12-18

- Added pure C# axial hex geometry, disk/ring/line algorithms and neighbor helpers.
- Added shared `HexCellSet<T>` region container and collection operations.
- Added `HexMap` with stable cell ids, planes, extensible property bags, directed/bidirectional links, named slots and metadata.
- Added separate query assembly: topology, traversal rules, Dijkstra pathfinding, reachability, radius/region resolution, line-of-sight/attack filtering and validation.
- Added offline test runner with 43 checks and netstandard2.1 compile checks.
- No Unity editor window or persistence adapter yet.
