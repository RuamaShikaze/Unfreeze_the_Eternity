using System;
using System.Collections.Generic;
using System.Linq;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;

namespace MapCore.Tests
{
    internal static class ValidationTests
    {
        [Test]
        public static void ValidMapWithSpecialLinkAndRequiredSlotPasses()
        {
            var map = new HexMap("valid");
            HexCell a = map.AddCell(new HexCoord(0, 0));
            HexCell b = map.AddCell(new HexCoord(1, 0));
            map.AddCell(new HexCoord(5, 0));
            map.AddLink(b.Id, 3, MapLinkKinds.Teleport, true);
            map.AddSlot("start", MapSlotKinds.PlayerSpawn, a.Id);

            var options = new MapValidationOptions
            {
                RequiredSlotNames = new[] { "start" }
            };
            MapValidationReport report = MapValidator.Validate(map, options);
            Assert.True(report.IsValid);
            Assert.Equal(0, report.ErrorCount);
            Assert.Equal(0, report.WarningCount);
            Assert.Equal(0, report.InfoCount);
            Assert.Empty(report.Diagnostics);
        }

        [Test]
        public static void DisconnectedPlayableCellsAreReportedButDecorativeCellsAreAllowed()
        {
            var map = new HexMap("disconnected");
            map.AddCell(new HexCoord(0, 0)); // 1
            HexCell isolated = map.AddCell(new HexCoord(5, 0)); // 2
            HexCell decorative = map.AddCell(new HexCoord(10, 0)); // 3
            decorative.Properties.SetBoolean(CellPropertyKeys.Playable, false);

            MapValidationReport report = MapValidator.Validate(map);
            Assert.False(report.IsValid);
            Assert.Equal(1, report.ErrorCount);
            MapDiagnostic diagnostic = report.Diagnostics.Single(
                item => item.Code == MapDiagnosticCode.DisconnectedPlayableCells);
            Assert.SequenceEqual(new[] { isolated.Id }, diagnostic.CellIds);
            Assert.DoesNotContain(diagnostic.CellIds, decorative.Id);

            map.AddLink(1, isolated.Id, MapLinkKinds.Teleport, true);
            Assert.True(MapValidator.Validate(map).IsValid);
        }

        [Test]
        public static void ConnectivityFollowsDirectedLinksFromTheRequestedRoot()
        {
            var map = new HexMap("direction");
            HexCell a = map.AddCell(new HexCoord(0, 0)); // 1
            HexCell b = map.AddCell(new HexCoord(5, 0)); // 2
            map.AddLink(a.Id, b.Id, MapLinkKinds.Drop, false);

            Assert.True(MapValidator.Validate(map).IsValid);
            MapValidationReport fromB = MapValidator.Validate(
                map,
                new MapValidationOptions { StartCellId = b.Id });
            Assert.False(fromB.IsValid);
            MapDiagnostic diagnostic = fromB.Diagnostics.Single(
                item => item.Code == MapDiagnosticCode.DisconnectedPlayableCells);
            Assert.SequenceEqual(new[] { a.Id }, diagnostic.CellIds);

            MapValidationReport missingStart = MapValidator.Validate(
                map,
                new MapValidationOptions { StartCellId = 999 });
            Assert.Contains(
                missingStart.Diagnostics.Select(item => item.Code),
                MapDiagnosticCode.InvalidConnectivityStart);
        }

        [Test]
        public static void TraversableModeExcludesImpassableCells()
        {
            var map = new HexMap("traversable");
            map.AddCell(new HexCoord(0, 0)); // 1
            HexCell wall = map.AddCell(new HexCoord(1, 0)); // 2
            map.AddCell(new HexCoord(2, 0)); // 3
            wall.Properties.SetBoolean(CellPropertyKeys.Passable, false);

            Assert.True(MapValidator.Validate(map).IsValid,
                "structural connectivity ignores passability");
            MapValidationReport traversable = MapValidator.Validate(
                map,
                new MapValidationOptions { ConnectivityMode = MapConnectivityMode.Traversable });
            Assert.False(traversable.IsValid);
            Assert.Equal(1, traversable.ErrorCount);
            MapDiagnostic diagnostic = traversable.Diagnostics.Single();
            Assert.Equal(MapDiagnosticCode.DisconnectedPlayableCells, diagnostic.Code);
            Assert.SequenceEqual(new[] { 3 }, diagnostic.CellIds);

            MapValidationReport badStart = MapValidator.Validate(
                map,
                new MapValidationOptions
                {
                    ConnectivityMode = MapConnectivityMode.Traversable,
                    StartCellId = wall.Id
                });
            Assert.Contains(
                badStart.Diagnostics.Select(item => item.Code),
                MapDiagnosticCode.InvalidConnectivityStart);
        }

        [Test]
        public static void EmptyMapsNoPlayableCellsAndNoTraversableCellsAreReported()
        {
            MapValidationReport empty = MapValidator.Validate(new HexMap("empty"));
            Assert.Contains(empty.Diagnostics.Select(item => item.Code), MapDiagnosticCode.EmptyMap);
            Assert.Equal(1, empty.ErrorCount);

            var noPlayableMap = new HexMap("no-playable");
            HexCell cell = noPlayableMap.AddCell(new HexCoord(0, 0));
            cell.Properties.SetBoolean(CellPropertyKeys.Playable, false);
            MapValidationReport noPlayable = MapValidator.Validate(noPlayableMap);
            Assert.Equal(1, noPlayable.ErrorCount);
            Assert.Equal(MapDiagnosticCode.NoPlayableCells, noPlayable.Diagnostics.Single().Code);

            var blockedMap = new HexMap("blocked");
            HexCell blockedCell = blockedMap.AddCell(new HexCoord(0, 0));
            blockedCell.Properties.SetBoolean(CellPropertyKeys.Passable, false);
            Assert.True(MapValidator.Validate(blockedMap).IsValid);
            MapValidationReport noTraversable = MapValidator.Validate(
                blockedMap,
                new MapValidationOptions { ConnectivityMode = MapConnectivityMode.Traversable });
            Assert.Equal(1, noTraversable.ErrorCount);
            Assert.Equal(MapDiagnosticCode.NoTraversableCells, noTraversable.Diagnostics.Single().Code);
        }

        [Test]
        public static void SlotsAndRequiredSlotsAreValidated()
        {
            var map = new HexMap("slots");
            HexCell cell = map.AddCell(new HexCoord(0, 0));
            map.AddSlot("empty", MapSlotKinds.Zone);

            MapValidationReport report = MapValidator.Validate(
                map,
                new MapValidationOptions { RequiredSlotNames = new[] { "start" } });
            Assert.False(report.IsValid);
            Assert.Equal(2, report.ErrorCount);
            MapDiagnostic empty = report.Diagnostics.Single(
                item => item.Code == MapDiagnosticCode.EmptySlot);
            Assert.Equal("empty", empty.SlotName);
            MapDiagnostic missing = report.Diagnostics.Single(
                item => item.Code == MapDiagnosticCode.MissingRequiredSlot);
            Assert.Equal("start", missing.SlotName);

            map.RemoveSlot("empty");
            map.AddSlot("start", MapSlotKinds.PlayerSpawn, cell.Id);
            Assert.True(MapValidator.Validate(
                map,
                new MapValidationOptions { RequiredSlotNames = new[] { "start" } }).IsValid);
        }

        [Test]
        public static void InvalidStandardPropertiesDoNotCrashValidation()
        {
            var map = new HexMap("bad-properties");
            HexCell a = map.AddCell(new HexCoord(0, 0));
            HexCell b = map.AddCell(new HexCoord(1, 0));
            a.Properties.SetText(CellPropertyKeys.Passable, "yes");
            b.Properties.SetInteger(CellPropertyKeys.MoveCost, -4);
            b.Properties.SetText(new PropertyKey("custom.wet"), "true");

            MapValidationReport report = MapValidator.Validate(map);
            Assert.Equal(2, report.ErrorCount);
            Assert.Contains(
                report.Diagnostics.Select(item => item.Code),
                MapDiagnosticCode.InvalidStandardPropertyType);
            Assert.Contains(
                report.Diagnostics.Select(item => item.Code),
                MapDiagnosticCode.InvalidStandardPropertyValue);
            MapDiagnostic typeError = report.Diagnostics.Single(
                item => item.Code == MapDiagnosticCode.InvalidStandardPropertyType);
            Assert.SequenceEqual(new[] { a.Id }, typeError.CellIds);
            MapDiagnostic valueError = report.Diagnostics.Single(
                item => item.Code == MapDiagnosticCode.InvalidStandardPropertyValue);
            Assert.SequenceEqual(new[] { b.Id }, valueError.CellIds);

            MapValidationReport traversable = MapValidator.Validate(
                map,
                new MapValidationOptions { ConnectivityMode = MapConnectivityMode.Traversable });
            Assert.Equal(2, traversable.ErrorCount,
                "malformed passable values fall back to their standard default for connectivity");
        }

        [Test]
        public static void FirstMapScaleDiskValidatesAndPaths()
        {
            var map = new HexMap("first-map");
            IReadOnlyList<HexCoord> disk = HexMath.GetDisk(HexCoord.Origin, 9);
            for (int i = 0; i < disk.Count; i++)
            {
                map.AddCell(disk[i]);
            }
            Assert.Equal(271, map.CellCount);
            HexCell center = map.GetCellAt(HexCoord.Origin);
            HexCell far = map.GetCellAt(new HexCoord(9, 0));
            map.AddSlot("player_start", MapSlotKinds.PlayerSpawn, center.Id);

            MapValidationReport report = MapValidator.Validate(
                map,
                new MapValidationOptions { RequiredSlotNames = new[] { "player_start" } });
            Assert.True(report.IsValid);

            PathResult path = PathfindingQuery.FindPath(map, center.Id, far.Id);
            Assert.True(path.Found);
            Assert.Equal(9, path.TotalCost);
            Assert.Equal(10, path.CellIds.Count);
        }

        [Test]
        public static void ValidatorRejectsNullMap()
        {
            Assert.Throws<ArgumentNullException>(() => MapValidator.Validate(null));
        }
    }
}
