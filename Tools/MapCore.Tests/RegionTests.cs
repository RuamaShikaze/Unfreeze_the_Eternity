using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Regions;
using Unfreeze.Eternity.Map.Serialization;

namespace MapCore.Tests
{
    internal static class RegionTests
    {
        [Test]
        public static void RegionDefinitionStoresCellsAndMetadata()
        {
            var region = new RegionDefinition("r1", "Region One");
            Assert.Equal("r1", region.Id);
            Assert.Equal("Region One", region.DisplayName);
            Assert.Equal(1, region.Version);
            Assert.Equal(RegionKinds.Generic, region.Kind);
            Assert.Equal(RegionAnchors.Actor, region.Anchor);
            Assert.Equal(RegionObstacleFilter.None, region.ObstacleFilter);
            Assert.Equal(0, region.CellCount);
            Assert.Equal("Region 'r1' (0 cells, generic)", region.ToString());

            Assert.Throws<ArgumentException>(() => new RegionDefinition(""));
            Assert.Throws<ArgumentException>(() => new RegionDefinition("  "));
            Assert.Throws<ArgumentOutOfRangeException>(() => region.Version = 0);
            Assert.Throws<ArgumentException>(() => region.Kind = "");
            Assert.Throws<ArgumentException>(() => region.Anchor = " ");
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                region.ObstacleFilter = (RegionObstacleFilter)99);

            region.DisplayName = null;
            Assert.Equal(string.Empty, region.DisplayName);
            region.DisplayName = "Attack Wing";
            region.Version = 3;
            region.Kind = RegionKinds.EnemyAttack;
            region.Anchor = RegionAnchors.Trigger;
            region.ObstacleFilter = RegionObstacleFilter.AttackRange;
            region.Metadata.SetText(new PropertyKey("owner"), "enemy");

            RegionCellData east = region.AddCell(new HexCoord(1, 0));
            RegionCellData origin = region.AddCell(new HexCoord(0, 0));
            Assert.Throws<InvalidOperationException>(() => region.AddCell(new HexCoord(1, 0)));
            Assert.SequenceEqual(new[] { new HexCoord(0, 0), new HexCoord(1, 0) }, region.Coordinates);
            Assert.True(region.HasCell(new HexCoord(1, 0)));
            Assert.True(region.TryGetCell(new HexCoord(0, 0), out RegionCellData lookedUp));
            Assert.True(ReferenceEquals(origin, lookedUp));
            Assert.Throws<KeyNotFoundException>(() => region.GetCell(new HexCoord(9, 9)));

            east.AddValue(3);
            east.AddValue(5);
            east.SetValue(1, 6);
            east.RemoveValueAt(0);
            east.AddValue(7.5d);
            Assert.SequenceEqual(new[] { 6d, 7.5d }, east.Values);
            Assert.Equal(2, east.ValueCount);
            east.Properties.SetText(new PropertyKey("role"), "wing");
            RegionCellData clone = east.Clone();
            clone.AddValue(99d);
            clone.Properties.SetText(new PropertyKey("role"), "clone");
            Assert.Equal(2, east.ValueCount);
            Assert.Equal("wing", east.Properties.GetText(new PropertyKey("role"), string.Empty));
            Assert.Equal(3, clone.ValueCount);
            Assert.Equal("clone", clone.Properties.GetText(new PropertyKey("role"), string.Empty));

            RegionCellData newlyAdded = region.GetOrAddCell(new HexCoord(-1, 0));
            Assert.True(ReferenceEquals(newlyAdded, region.GetOrAddCell(new HexCoord(-1, 0))));
            Assert.Equal(3, region.CellCount);
            Assert.True(region.RemoveCell(new HexCoord(1, 0)));
            Assert.False(region.RemoveCell(new HexCoord(1, 0)));
            region.ClearCells();
            Assert.Equal(0, region.CellCount);
            Assert.Equal("enemy", region.Metadata.GetText(new PropertyKey("owner"), string.Empty));
        }

        [Test]
        public static void RegionDocumentRoundTripPreservesAllFields()
        {
            RegionDefinition region = BuildTestRegion();
            RegionDocumentDto document = RegionDocumentMapper.FromRegion(region);

            Assert.Equal(RegionDocumentMapper.CurrentFormatVersion, document.formatVersion);
            Assert.Equal("attack_wing", document.region.id);
            Assert.Equal("Attack Wing", document.region.displayName);
            Assert.Equal(4, document.region.version);
            Assert.Equal(RegionKinds.EnemyAttack, document.region.kind);
            Assert.Equal(RegionAnchors.Trigger, document.region.anchor);
            Assert.Equal(RegionObstacleFilter.AttackRange, document.region.obstacleFilter);
            Assert.Equal(4, document.region.metadata.Count);
            Assert.Equal(3, document.region.cells.Count);

            RegionDefinition restored = RegionDocumentMapper.ToRegion(document);
            AssertRegionsEquivalent(region, restored);

            RegionDocumentDto again = RegionDocumentMapper.FromRegion(restored);
            RegionDefinition secondRestore = RegionDocumentMapper.ToRegion(again);
            AssertRegionsEquivalent(region, secondRestore);
        }

        [Test]
        public static void RegionDocumentRejectsMalformedInput()
        {
            Assert.Throws<ArgumentNullException>(() => RegionDocumentMapper.ToRegion(null));

            RegionDocumentDto document = RegionDocumentMapper.FromRegion(BuildTestRegion());
            document.formatVersion = 0;
            Assert.Throws<NotSupportedException>(() => RegionDocumentMapper.ToRegion(document));
            document.formatVersion = RegionDocumentMapper.CurrentFormatVersion + 1;
            Assert.Throws<NotSupportedException>(() => RegionDocumentMapper.ToRegion(document));

            var missingRegion = new RegionDocumentDto
            {
                formatVersion = RegionDocumentMapper.CurrentFormatVersion,
                region = null
            };
            Assert.Throws<InvalidDataException>(() => RegionDocumentMapper.ToRegion(missingRegion));

            var nullCell = new RegionDocumentDto
            {
                formatVersion = RegionDocumentMapper.CurrentFormatVersion,
                region = new RegionDataDto
                {
                    id = "doc",
                    cells = new List<RegionCellDto> { null }
                }
            };
            Assert.Throws<InvalidDataException>(() => RegionDocumentMapper.ToRegion(nullCell));

            var duplicateCoords = new RegionDocumentDto
            {
                formatVersion = RegionDocumentMapper.CurrentFormatVersion,
                region = new RegionDataDto
                {
                    id = "doc",
                    cells = new List<RegionCellDto>
                    {
                        new RegionCellDto { q = 0, r = 0 },
                        new RegionCellDto { q = 0, r = 0 }
                    }
                }
            };
            Assert.Throws<InvalidOperationException>(() => RegionDocumentMapper.ToRegion(duplicateCoords));

            var nonFinite = new RegionDocumentDto
            {
                formatVersion = RegionDocumentMapper.CurrentFormatVersion,
                region = new RegionDataDto
                {
                    id = "doc",
                    cells = new List<RegionCellDto>
                    {
                        new RegionCellDto
                        {
                            q = 0,
                            r = 0,
                            values = new List<double> { double.NaN }
                        }
                    }
                }
            };
            Assert.Throws<InvalidDataException>(() => RegionDocumentMapper.ToRegion(nonFinite));

            var nullCollections = new RegionDocumentDto
            {
                formatVersion = RegionDocumentMapper.CurrentFormatVersion,
                region = new RegionDataDto
                {
                    id = "minimal",
                    kind = RegionKinds.ActionRange,
                    anchor = RegionAnchors.Actor,
                    metadata = null,
                    cells = new List<RegionCellDto>
                    {
                        new RegionCellDto
                        {
                            q = 2,
                            r = -1,
                            values = null,
                            properties = null
                        }
                    }
                }
            };
            RegionDefinition minimal = RegionDocumentMapper.ToRegion(nullCollections);
            Assert.Equal(1, minimal.CellCount);
            RegionCellData minimalCell = minimal.GetCell(new HexCoord(2, -1));
            Assert.Equal(0, minimalCell.ValueCount);
            Assert.Equal(0, minimalCell.Properties.Count);
            Assert.Equal(0, minimal.Metadata.Count);
        }

        [Test]
        public static void PlacementTranslatesCellsAndPreservesData()
        {
            HexMap map = BuildPlacementMap();
            RegionDefinition region = BuildPlacementRegion();
            HexCell actor = map.GetCellAt(new HexCoord(0, 0));
            HexCell blocker = map.GetCellAt(new HexCoord(1, 0));
            HexCell target = map.GetCellAt(new HexCoord(2, 0));
            HexCell behind = map.GetCellAt(new HexCoord(3, 0));
            HexCell decor = map.GetCellAt(new HexCoord(2, 1));

            Assert.True(blocker.Properties.GetBoolean(CellPropertyKeys.BlocksAttackRange, false));
            RegionPlacementResult result = RegionPlacementQuery.Resolve(map, region, target.Id);

            Assert.Equal(target.Id, result.AnchorCellId);
            Assert.Equal(target.Id, result.FilterOriginCellId);
            Assert.Equal(RegionObstacleFilter.AttackRange, result.Filter);
            Assert.Equal(4, result.RawCells.Count);
            Assert.Equal(3, result.EffectiveCells.Count);
            Assert.Equal(1, result.BlockedCount);
            Assert.True(result.HasBlockedCells);

            Assert.SequenceEqual(
                new[] { blocker.Id, target.Id, behind.Id },
                result.EffectiveCells.Select(cell => cell.MapCellId));
            Assert.False(result.EffectiveCells.Any(cell => cell.MapCellId == actor.Id));
            Assert.False(result.RawCells.Any(cell => cell.MapCellId == decor.Id));

            RegionPlacement behindPlacement = result.EffectiveCells.Single(cell => cell.MapCellId == behind.Id);
            Assert.Equal(new HexCoord(1, 0), behindPlacement.RegionCoord);
            Assert.Equal(new HexCoord(3, 0), behindPlacement.MapCoord);
            Assert.SequenceEqual(new[] { 4d, 5d }, behindPlacement.Data.Values);
            Assert.Equal("behind", behindPlacement.Data.Properties.GetText(new PropertyKey("role"), string.Empty));

            RegionPlacementResult none = RegionPlacementQuery.Resolve(
                map,
                region,
                target.Id,
                RegionObstacleFilter.None);
            Assert.Equal(4, none.RawCells.Count);
            Assert.Equal(4, none.EffectiveCells.Count);
            Assert.Equal(0, none.BlockedCount);
            Assert.False(none.HasBlockedCells);

            RegionPlacementResult withDecor = RegionPlacementQuery.Resolve(
                map,
                region,
                target.Id,
                RegionObstacleFilter.None,
                includeNonPlayable: true);
            Assert.Equal(5, withDecor.RawCells.Count);
            Assert.Equal(5, withDecor.EffectiveCells.Count);
            Assert.True(withDecor.EffectiveCells.Any(cell => cell.MapCellId == decor.Id));

            // The same area centered on the target, but filtered from the actor's cell.
            RegionPlacementResult fromActor = RegionPlacementQuery.Resolve(
                map,
                region,
                target.Id,
                RegionObstacleFilter.AttackRange,
                filterOriginCellId: actor.Id);
            Assert.Equal(actor.Id, fromActor.FilterOriginCellId);
            Assert.SequenceEqual(
                new[] { actor.Id, blocker.Id },
                fromActor.EffectiveCells.Select(cell => cell.MapCellId));
            Assert.Equal(2, fromActor.BlockedCount);
        }

        [Test]
        public static void PlacementUsesTheSelectedBlockingProperty()
        {
            HexMap map = BuildPlacementMap();
            HexCell blocker = map.GetCellAt(new HexCoord(1, 0));
            HexCell target = map.GetCellAt(new HexCoord(2, 0));
            RegionDefinition region = BuildPlacementRegion();

            blocker.Properties.SetBoolean(CellPropertyKeys.BlocksAttackRange, false);
            blocker.Properties.SetBoolean(CellPropertyKeys.BlocksLineOfSight, true);

            RegionPlacementResult attackFilter = RegionPlacementQuery.Resolve(
                map,
                region,
                target.Id,
                RegionObstacleFilter.AttackRange);
            Assert.Equal(4, attackFilter.EffectiveCells.Count);
            Assert.Equal(0, attackFilter.BlockedCount);

            RegionPlacementResult sightFilter = RegionPlacementQuery.Resolve(
                map,
                region,
                target.Id,
                RegionObstacleFilter.LineOfSight);
            Assert.Equal(3, sightFilter.EffectiveCells.Count);
            Assert.Equal(1, sightFilter.BlockedCount);
        }

        [Test]
        public static void PlacementRejectsInvalidArguments()
        {
            HexMap map = BuildPlacementMap();
            RegionDefinition region = BuildPlacementRegion();
            HexCell target = map.GetCellAt(new HexCoord(2, 0));
            HexCell planeOne = map.AddCell(new HexCoord(0, 0), 1);

            Assert.Throws<ArgumentNullException>(() =>
                RegionPlacementQuery.Resolve(null, region, target.Id));
            Assert.Throws<ArgumentNullException>(() =>
                RegionPlacementQuery.Resolve(map, null, target.Id));
            Assert.Throws<KeyNotFoundException>(() =>
                RegionPlacementQuery.Resolve(map, region, 999));
            Assert.Throws<ArgumentException>(() =>
                RegionPlacementQuery.Resolve(
                    map,
                    region,
                    target.Id,
                    RegionObstacleFilter.AttackRange,
                    filterOriginCellId: planeOne.Id));
        }

        private static RegionDefinition BuildTestRegion()
        {
            var region = new RegionDefinition("attack_wing", "Attack Wing")
            {
                Version = 4,
                Kind = RegionKinds.EnemyAttack,
                Anchor = RegionAnchors.Trigger,
                ObstacleFilter = RegionObstacleFilter.AttackRange
            };
            region.Metadata.SetText(new PropertyKey("description"), "test region");
            region.Metadata.SetNumber(new PropertyKey("weight"), 1.5d);
            region.Metadata.SetBoolean(new PropertyKey("important"), true);
            region.Metadata.SetInteger(new PropertyKey("rank"), 3);

            RegionCellData origin = region.AddCell(new HexCoord(0, 0));
            origin.AddValue(2d);
            origin.AddValue(3d);
            origin.Properties.SetText(new PropertyKey("phase"), "impact");

            RegionCellData east = region.AddCell(new HexCoord(1, 0));
            east.AddValue(1.5d);
            east.Properties.SetInteger(new PropertyKey("layer"), 2);

            RegionCellData west = region.AddCell(new HexCoord(-1, 1));
            west.Properties.SetBoolean(new PropertyKey("trap"), true);
            return region;
        }

        private static HexMap BuildPlacementMap()
        {
            var map = new HexMap("placement_map");
            map.AddCell(new HexCoord(0, 0)); // actor, id 1
            HexCell blocker = map.AddCell(new HexCoord(1, 0)); // blocker, id 2
            map.AddCell(new HexCoord(2, 0)); // target, id 3
            map.AddCell(new HexCoord(3, 0)); // behind, id 4
            HexCell decor = map.AddCell(new HexCoord(2, 1)); // decorative, id 5
            blocker.Properties.SetBoolean(CellPropertyKeys.BlocksAttackRange, true);
            blocker.Properties.SetBoolean(CellPropertyKeys.BlocksLineOfSight, true);
            decor.Properties.SetBoolean(CellPropertyKeys.Playable, false);
            return map;
        }

        private static RegionDefinition BuildPlacementRegion()
        {
            var region = new RegionDefinition("action_at_target", "Action At Target")
            {
                Kind = RegionKinds.ActionRange,
                Anchor = RegionAnchors.Target,
                ObstacleFilter = RegionObstacleFilter.AttackRange
            };

            RegionCellData actorCell = region.AddCell(new HexCoord(-2, 0));
            actorCell.AddValue(1d);
            actorCell.Properties.SetText(new PropertyKey("role"), "actor");
            RegionCellData blockerCell = region.AddCell(new HexCoord(-1, 0));
            blockerCell.AddValue(2d);
            RegionCellData targetCell = region.AddCell(new HexCoord(0, 0));
            targetCell.AddValue(3d);
            RegionCellData behindCell = region.AddCell(new HexCoord(1, 0));
            behindCell.AddValue(4d);
            behindCell.AddValue(5d);
            behindCell.Properties.SetText(new PropertyKey("role"), "behind");
            RegionCellData decorCell = region.AddCell(new HexCoord(0, 1));
            decorCell.AddValue(9d);
            region.AddCell(new HexCoord(10, 10)); // far outside the map
            return region;
        }

        private static void AssertRegionsEquivalent(RegionDefinition expected, RegionDefinition actual)
        {
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.DisplayName, actual.DisplayName);
            Assert.Equal(expected.Version, actual.Version);
            Assert.Equal(expected.Kind, actual.Kind);
            Assert.Equal(expected.Anchor, actual.Anchor);
            Assert.Equal(expected.ObstacleFilter, actual.ObstacleFilter);
            AssertBagEquivalent(expected.Metadata, actual.Metadata, "region metadata");

            Assert.Equal(expected.CellCount, actual.CellCount);
            foreach (KeyValuePair<HexCoord, RegionCellData> entry in expected.Cells)
            {
                RegionCellData actualCell;
                Assert.True(actual.TryGetCell(entry.Key, out actualCell));
                Assert.SequenceEqual(entry.Value.Values, actualCell.Values);
                AssertBagEquivalent(entry.Value.Properties, actualCell.Properties, "region cell " + entry.Key);
            }
        }

        private static void AssertBagEquivalent(PropertyBag expected, PropertyBag actual, string context)
        {
            Assert.Equal(expected.Count, actual.Count, context);
            foreach (KeyValuePair<PropertyKey, PropertyValue> entry in expected)
            {
                Assert.True(actual.ContainsKey(entry.Key), context + " missing " + entry.Key);
                Assert.Equal(entry.Value, actual.Get(entry.Key), context + " key " + entry.Key);
            }
        }
    }
}
