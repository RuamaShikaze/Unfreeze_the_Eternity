using System;
using System.Collections.Generic;
using System.Linq;
using Unfreeze.Eternity.Map;

namespace MapCore.Tests
{
    internal static class MapDataTests
    {
        [Test]
        public static void ConstructorAndMetadataAreValidated()
        {
            Assert.Throws<ArgumentException>(() => new HexMap(""));
            Assert.Throws<ArgumentException>(() => new HexMap("   "));
            Assert.Throws<ArgumentOutOfRangeException>(() => new HexMap("id", "name", 0));

            var map = new HexMap("id");
            Assert.Equal("id", map.Id);
            Assert.Equal(string.Empty, map.DisplayName);
            map.DisplayName = "First Map";
            Assert.Equal("First Map", map.DisplayName);
            map.DisplayName = null;
            Assert.Equal(string.Empty, map.DisplayName);
            Assert.Throws<ArgumentOutOfRangeException>(() => map.Version = 0);
            map.Version = 2;
            Assert.Equal(2, map.Version);
            map.Metadata.SetText(new PropertyKey("theme"), "frost");
            Assert.Equal("frost", map.Metadata.GetText(new PropertyKey("theme"), string.Empty));
            Assert.Equal("HexMap 'id' (0 cells, 0 links, 0 slots)", map.ToString());
        }

        [Test]
        public static void AddCellAssignsStableIdsAndClonesProperties()
        {
            var map = new HexMap("cells");
            var properties = new PropertyBag();
            properties.SetText(CellPropertyKeys.Terrain, "grass");
            properties.SetInteger(CellPropertyKeys.MoveCost, 3);
            HexCell cell = map.AddCell(new HexCoord(0, 0), 0, properties);

            Assert.Equal(1, cell.Id);
            Assert.Equal("grass", cell.TerrainId);
            Assert.Equal(3, cell.MoveCost);
            Assert.True(cell.IsPlayable);
            Assert.True(cell.IsPassable);
            Assert.False(cell.BlocksLineOfSight);
            Assert.False(cell.BlocksAttackRange);
            Assert.Equal(0, cell.Elevation);
            Assert.Equal(0, cell.Cover);

            properties.SetText(CellPropertyKeys.Terrain, "water");
            Assert.Equal("grass", cell.TerrainId, "AddCell must clone the supplied property bag");
            Assert.Equal("(0, 0)", cell.Coord.ToString());
            Assert.Equal("Cell #1 plane 0 (0, 0)", cell.ToString());
        }

        [Test]
        public static void ExplicitIdsAdvanceAutomaticIdsAndCollisionsThrow()
        {
            var map = new HexMap("ids");
            HexCell first = map.AddCellWithId(10, new HexCoord(5, 5));
            Assert.Equal(10, first.Id);
            Assert.Equal(11, map.AddCell(new HexCoord(6, 5)).Id);
            Assert.Equal(3, map.AddCellWithId(3, new HexCoord(7, 5)).Id);
            Assert.Equal(12, map.AddCell(new HexCoord(8, 5)).Id);

            Assert.Throws<InvalidOperationException>(() => map.AddCellWithId(12, new HexCoord(9, 5)));
            Assert.Throws<InvalidOperationException>(() => map.AddCell(new HexCoord(5, 5)));
            Assert.Throws<ArgumentOutOfRangeException>(() => map.AddCellWithId(0, new HexCoord(12, 12)));
            Assert.Throws<ArgumentOutOfRangeException>(() => map.AddCellWithId(-4, new HexCoord(12, 12)));
            Assert.Equal(4, map.CellCount);
        }

        [Test]
        public static void PlanesIsolateCoordinatesAndMovingKeepsReferences()
        {
            var map = new HexMap("planes");
            HexCell lower = map.AddCell(new HexCoord(0, 0), 0);
            HexCell upper = map.AddCell(new HexCoord(0, 0), 1);
            map.AddCell(new HexCoord(2, 2), 2);

            Assert.SequenceEqual(new[] { 0, 1, 2 }, map.GetPlanes());
            Assert.Equal(1, map.GetCellsOnPlane(0).Count);
            Assert.Equal(1, map.GetCellsOnPlane(1).Count);
            Assert.True(map.TryGetCellAt(new HexCoord(0, 0), 0, out _));
            Assert.True(map.TryGetCellAt(new HexCoord(0, 0), 1, out _));
            Assert.False(map.HasCellAt(new HexCoord(0, 0), 3));

            MapLink link = map.AddLink(lower.Id, upper.Id, MapLinkKinds.Stairs, true, 1);
            map.AddSlot("start", MapSlotKinds.PlayerSpawn, lower.Id);

            map.MoveCell(lower.Id, new HexCoord(2, 2), 3);
            Assert.False(map.HasCellAt(new HexCoord(0, 0), 0));
            Assert.Equal(lower.Id, map.GetCellAt(new HexCoord(2, 2), 3).Id);
            Assert.True(map.TryGetLink(link.Id, out MapLink stillThere));
            Assert.Equal(lower.Id, stillThere.FromCellId);
            Assert.True(map.GetSlot("start").ContainsCell(lower.Id));

            Assert.Throws<InvalidOperationException>(() =>
                map.MoveCell(upper.Id, new HexCoord(2, 2), 3));
            Assert.Throws<InvalidOperationException>(() =>
                map.MoveCell(lower.Id, new HexCoord(0, 0), 1));
            Assert.Throws<KeyNotFoundException>(() =>
                map.MoveCell(999, new HexCoord(4, 4), 0));
            map.MoveCell(lower.Id, new HexCoord(2, 2), 3);
            Assert.Equal(1, map.GetCell(lower.Id).Id);
        }

        [Test]
        public static void RemovingCellsRequiresClearingReferences()
        {
            var map = new HexMap("remove");
            HexCell a = map.AddCell(new HexCoord(0, 0));
            HexCell b = map.AddCell(new HexCoord(1, 0));
            MapLink link = map.AddLink(a.Id, b.Id, MapLinkKinds.Stairs);
            map.AddSlot("zone", MapSlotKinds.Zone, a.Id);

            Assert.Throws<InvalidOperationException>(() => map.RemoveCell(a.Id));
            Assert.True(map.RemoveLink(link.Id));
            Assert.Throws<InvalidOperationException>(() => map.RemoveCell(a.Id));
            Assert.True(map.RemoveSlot("zone"));
            Assert.True(map.RemoveCell(a.Id));
            Assert.False(map.RemoveCell(a.Id));
            Assert.Equal(1, map.CellCount);
            Assert.False(map.TryGetCellAt(new HexCoord(0, 0), out _));
        }

        [Test]
        public static void LinksHaveDirectionKindCostAndStableIds()
        {
            var map = new HexMap("links");
            HexCell a = map.AddCell(new HexCoord(0, 0));
            HexCell b = map.AddCell(new HexCoord(5, 0));
            HexCell c = map.AddCell(new HexCoord(6, 0));

            var oneWayProperties = new PropertyBag();
            oneWayProperties.SetText(new PropertyKey("label"), "cellar door");
            MapLink oneWay = map.AddLink(
                a.Id,
                b.Id,
                MapLinkKinds.Drop,
                false,
                2,
                oneWayProperties);
            MapLink twoWay = map.AddLink(b.Id, c.Id, MapLinkKinds.Teleport, true, 0);

            Assert.Equal(1, oneWay.Id);
            Assert.Equal(2, twoWay.Id);
            Assert.Equal(2, oneWay.Cost);
            Assert.False(oneWay.IsBidirectional);
            Assert.True(twoWay.IsBidirectional);
            Assert.Equal(0, twoWay.Cost);
            Assert.Equal("cellar door", oneWay.Properties.GetText(new PropertyKey("label"), string.Empty));
            oneWayProperties.SetText(new PropertyKey("label"), "changed");
            Assert.Equal("cellar door", oneWay.Properties.GetText(new PropertyKey("label"), string.Empty));

            Assert.Equal(b.Id, oneWay.GetOtherCellId(a.Id));
            Assert.Equal(a.Id, oneWay.GetOtherCellId(b.Id));
            Assert.False(oneWay.IsOutgoingFrom(b.Id));
            Assert.True(oneWay.IsOutgoingFrom(a.Id));
            Assert.True(twoWay.IsOutgoingFrom(c.Id));
            Assert.True(twoWay.IsIncidentTo(c.Id));
            Assert.Throws<ArgumentException>(() => oneWay.GetOtherCellId(c.Id));
            int other;
            Assert.False(oneWay.TryGetOtherCellId(c.Id, out other));
            Assert.Equal(0, other);

            Assert.SequenceEqual(
                new[] { oneWay.Id },
                map.GetOutgoingLinks(a.Id).Select(link => link.Id));
            Assert.SequenceEqual(
                new[] { twoWay.Id },
                map.GetOutgoingLinks(b.Id).Select(link => link.Id));
            Assert.SequenceEqual(
                new[] { twoWay.Id },
                map.GetOutgoingLinks(c.Id).Select(link => link.Id));
            Assert.SequenceEqual(
                new[] { oneWay.Id, twoWay.Id },
                map.GetIncidentLinks(b.Id).Select(link => link.Id));
            Assert.Empty(map.GetIncidentLinks(a.Id).Where(link => link.Id == twoWay.Id));
            Assert.SequenceEqual(new[] { 1, 2 }, map.Links.Select(link => link.Id));

            Assert.Throws<ArgumentException>(() =>
                map.AddLink(a.Id, a.Id, MapLinkKinds.Stairs));
            Assert.Throws<ArgumentException>(() =>
                map.AddLink(a.Id, c.Id, ""));
            Assert.Throws<ArgumentException>(() =>
                map.AddLink(a.Id, c.Id, "   "));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                map.AddLink(a.Id, c.Id, MapLinkKinds.Stairs, false, -1));
            Assert.Throws<KeyNotFoundException>(() =>
                map.AddLink(a.Id, 999, MapLinkKinds.Stairs));
            Assert.Throws<KeyNotFoundException>(() =>
                map.AddLink(999, a.Id, MapLinkKinds.Stairs));
            Assert.Throws<InvalidOperationException>(() =>
                map.AddLinkWithId(oneWay.Id, b.Id, c.Id, MapLinkKinds.Stairs));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                map.AddLinkWithId(0, b.Id, c.Id, MapLinkKinds.Stairs));

            MapLink explicitId = map.AddLinkWithId(7, b.Id, c.Id, MapLinkKinds.Stairs);
            Assert.Equal(7, explicitId.Id);
            MapLink autoAfter = map.AddLink(a.Id, c.Id, MapLinkKinds.Teleport);
            Assert.Equal(8, autoAfter.Id);

            Assert.True(map.RemoveLink(twoWay.Id));
            Assert.False(map.RemoveLink(twoWay.Id));
            Assert.Equal(3, map.LinkCount);
            Assert.DoesNotContain(map.GetIncidentLinks(b.Id), twoWay);
            Assert.Throws<KeyNotFoundException>(() => map.GetLink(twoWay.Id));
        }

        [Test]
        public static void SlotsAreNamedOrderedAndValidated()
        {
            var map = new HexMap("slots");
            HexCell a = map.AddCell(new HexCoord(0, 0));
            HexCell b = map.AddCell(new HexCoord(1, 0));
            HexCell c = map.AddCell(new HexCoord(2, 0));

            MapSlot enemies = map.AddSlot(
                "z_enemies",
                MapSlotKinds.EnemySpawn,
                new[] { c.Id, a.Id, c.Id });
            MapSlot empty = map.AddSlot("a_empty", MapSlotKinds.Zone);
            MapSlot start = map.AddSlot("m_start", MapSlotKinds.PlayerSpawn, b.Id);

            Assert.SequenceEqual(new[] { c.Id, a.Id }, enemies.CellIds);
            Assert.False(enemies.IsPoint);
            Assert.False(enemies.IsEmpty);
            Assert.True(empty.IsEmpty);
            Assert.True(start.IsPoint);
            Assert.SequenceEqual(
                new[] { "a_empty", "m_start", "z_enemies" },
                map.Slots.Select(slot => slot.Name));
            Assert.Equal(3, map.SlotCount);
            Assert.SequenceEqual(new[] { enemies }, map.GetSlotsByKind(MapSlotKinds.EnemySpawn));

            Assert.True(map.SetSlotCells("m_start", new[] { a.Id, b.Id }));
            Assert.SequenceEqual(new[] { a.Id, b.Id }, map.GetSlot("m_start").CellIds);
            Assert.True(map.SetSlotKind("m_start", MapSlotKinds.Objective));
            Assert.True(map.GetSlot("m_start").Kind == MapSlotKinds.Objective);
            Assert.True(map.GetSlotsByKind(MapSlotKinds.PlayerSpawn).Count == 0);
            Assert.False(map.SetSlotCells("missing", new[] { a.Id }));
            Assert.False(map.SetSlotKind("missing", MapSlotKinds.Zone));
            Assert.False(map.RemoveSlot(null));
            Assert.True(map.RemoveSlot("a_empty"));
            Assert.Equal(2, map.SlotCount);

            Assert.Throws<InvalidOperationException>(() =>
                map.AddSlot("m_start", MapSlotKinds.Zone, a.Id));
            Assert.Throws<ArgumentException>(() => map.AddSlot("", MapSlotKinds.Zone, a.Id));
            Assert.Throws<ArgumentException>(() => map.AddSlot("x", "", a.Id));
            Assert.Throws<KeyNotFoundException>(() => map.AddSlot("x", MapSlotKinds.Zone, 999));
            Assert.Throws<ArgumentException>(() => map.SetSlotKind("m_start", ""));
            Assert.Throws<ArgumentException>(() => map.GetSlotsByKind(""));
            Assert.Throws<KeyNotFoundException>(() => map.GetSlot("missing"));
            Assert.False(map.TryGetSlot(null, out _));
            Assert.Throws<ArgumentException>(() => map.SetSlotCells("m_start", null));
            map.AddSlot("z2", MapSlotKinds.EnemySpawn, a.Id);
            map.AddSlot("a2", MapSlotKinds.EnemySpawn, b.Id);
            Assert.SequenceEqual(
                new[] { "a2", "z2", "z_enemies" },
                map.GetSlotsByKind(MapSlotKinds.EnemySpawn).Select(slot => slot.Name));
        }

        [Test]
        public static void SlotsCanBeRenamedAndItemSpawnKindIsDefined()
        {
            var map = new HexMap("rename_slots");
            HexCell a = map.AddCell(new HexCoord(0, 0));
            HexCell b = map.AddCell(new HexCoord(1, 0));

            MapSlot enemy = map.AddSlot("enemy_1", MapSlotKinds.EnemySpawn, a.Id);
            enemy.Properties.SetText(new PropertyKey("enemy_id"), "test_imp");
            Assert.Equal("spawn.item", MapSlotKinds.ItemSpawn);

            Assert.True(map.RenameSlot("enemy_1", "boss"));
            Assert.False(map.TryGetSlot("enemy_1", out _));
            Assert.True(map.TryGetSlot("boss", out MapSlot renamed));
            Assert.True(ReferenceEquals(enemy, renamed));
            Assert.Equal("boss", renamed.Name);
            Assert.Equal(MapSlotKinds.EnemySpawn, renamed.Kind);
            Assert.SequenceEqual(new[] { a.Id }, renamed.CellIds);
            Assert.Equal("test_imp", renamed.Properties.GetText(new PropertyKey("enemy_id"), string.Empty));

            map.AddSlot("enemy_2", MapSlotKinds.EnemySpawn, b.Id);
            Assert.Throws<InvalidOperationException>(() => map.RenameSlot("boss", "enemy_2"));
            Assert.Throws<ArgumentException>(() => map.RenameSlot("boss", " "));
            Assert.True(map.RenameSlot("boss", "boss"));
            Assert.False(map.RenameSlot("missing", "x"));
            Assert.Equal("boss", map.GetSlot("boss").Name);

            MapSlot item = map.AddSlot("item_1", MapSlotKinds.ItemSpawn, b.Id);
            Assert.SequenceEqual(new[] { item }, map.GetSlotsByKind(MapSlotKinds.ItemSpawn));
            Assert.Equal(3, map.SlotCount);
        }

        [Test]
        public static void CellPropertyConvenienceAccessorsReadTheBag()
        {
            var map = new HexMap("props");
            HexCell cell = map.AddCell(new HexCoord(0, 0));
            cell.Properties.SetText(CellPropertyKeys.Terrain, "lava");
            cell.Properties.SetBoolean(CellPropertyKeys.Playable, false);
            cell.Properties.SetBoolean(CellPropertyKeys.Passable, false);
            cell.Properties.SetInteger(CellPropertyKeys.MoveCost, 4);
            cell.Properties.SetBoolean(CellPropertyKeys.BlocksLineOfSight, true);
            cell.Properties.SetBoolean(CellPropertyKeys.BlocksAttackRange, true);
            cell.Properties.SetInteger(CellPropertyKeys.Elevation, -2);
            cell.Properties.SetInteger(CellPropertyKeys.Cover, 3);
            cell.Properties.SetText(new PropertyKey("custom.terrain_effect"), "burn");

            Assert.Equal("lava", cell.TerrainId);
            Assert.False(cell.IsPlayable);
            Assert.False(cell.IsPassable);
            Assert.Equal(4, cell.MoveCost);
            Assert.True(cell.BlocksLineOfSight);
            Assert.True(cell.BlocksAttackRange);
            Assert.Equal(-2, cell.Elevation);
            Assert.Equal(3, cell.Cover);
            Assert.Equal("burn", cell.Properties.GetText(new PropertyKey("custom.terrain_effect"), ""));

            cell.Properties.SetText(CellPropertyKeys.Passable, "yes");
            Assert.Throws<InvalidOperationException>(() =>
            {
                bool ignored = cell.IsPassable;
            });
        }
    }
}
