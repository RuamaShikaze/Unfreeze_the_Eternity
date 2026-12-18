using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Serialization;

namespace MapCore.Tests
{
    internal static class SerializationTests
    {
        [Test]
        public static void RoundTripPreservesMapDataAndReferences()
        {
            HexMap map = BuildRichMap();
            MapDocumentDto document = MapDocumentMapper.FromMap(map);

            Assert.Equal(MapDocumentMapper.CurrentFormatVersion, document.formatVersion);
            Assert.Equal("rich_map", document.map.id);
            Assert.Equal("Rich Map", document.map.displayName);
            Assert.Equal(3, document.map.version);
            Assert.Equal(4, document.map.metadata.Count);
            Assert.Equal(3, document.map.cells.Count);
            Assert.Equal(2, document.map.links.Count);
            Assert.Equal(2, document.map.slots.Count);

            HexMap restored = MapDocumentMapper.ToMap(document);
            AssertMapsEquivalent(map, restored);

            MapDocumentDto again = MapDocumentMapper.FromMap(restored);
            HexMap secondRestore = MapDocumentMapper.ToMap(again);
            AssertMapsEquivalent(map, secondRestore);
        }

        [Test]
        public static void ToMapAcceptsNullCollectionsAsEmpty()
        {
            var document = new MapDocumentDto
            {
                formatVersion = MapDocumentMapper.CurrentFormatVersion,
                map = new MapDataDto
                {
                    id = "minimal",
                    displayName = "Minimal",
                    version = 1,
                    metadata = null,
                    links = null,
                    slots = null,
                    cells = new List<MapCellDto>
                    {
                        new MapCellDto
                        {
                            id = 5,
                            plane = 0,
                            q = 0,
                            r = 0,
                            properties = null
                        }
                    }
                }
            };

            HexMap map = MapDocumentMapper.ToMap(document);
            Assert.Equal("minimal", map.Id);
            Assert.Equal(1, map.CellCount);
            Assert.Equal(5, map.GetCell(5).Id);
            Assert.Equal(0, map.Metadata.Count);
            Assert.Equal(0, map.LinkCount);
            Assert.Equal(0, map.SlotCount);

            MapDocumentDto rewritten = MapDocumentMapper.FromMap(map);
            Assert.Equal(0, rewritten.map.metadata.Count);
            Assert.Equal(1, rewritten.map.cells.Count);
            Assert.Equal(0, rewritten.map.links.Count);
            Assert.Equal(0, rewritten.map.slots.Count);
        }

        [Test]
        public static void UnsupportedVersionsAndMissingMapAreRejected()
        {
            Assert.Throws<ArgumentNullException>(() => MapDocumentMapper.ToMap(null));
            MapDocumentDto old = MapDocumentMapper.FromMap(BuildRichMap());
            old.formatVersion = 0;
            Assert.Throws<NotSupportedException>(() => MapDocumentMapper.ToMap(old));
            old.formatVersion = MapDocumentMapper.CurrentFormatVersion + 1;
            Assert.Throws<NotSupportedException>(() => MapDocumentMapper.ToMap(old));

            var missingMap = new MapDocumentDto
            {
                formatVersion = MapDocumentMapper.CurrentFormatVersion,
                map = null
            };
            Assert.Throws<InvalidDataException>(() => MapDocumentMapper.ToMap(missingMap));
        }

        [Test]
        public static void MalformedPropertyRecordsAreRejectedWithClearErrors()
        {
            Assert.Throws<InvalidDataException>(() => MapDocumentMapper.ToMap(DocumentWithProperties(
                new List<MapPropertyDto> { null })));
            Assert.Throws<InvalidDataException>(() => MapDocumentMapper.ToMap(DocumentWithProperties(
                new List<MapPropertyDto> { new MapPropertyDto { key = " ", kind = PropertyValueKind.Text } })));
            Assert.Throws<InvalidDataException>(() => MapDocumentMapper.ToMap(DocumentWithProperties(
                new List<MapPropertyDto>
                {
                    new MapPropertyDto { key = "dup", kind = PropertyValueKind.Integer, integerValue = 1 },
                    new MapPropertyDto { key = "dup", kind = PropertyValueKind.Integer, integerValue = 2 }
                })));
            Assert.Throws<InvalidDataException>(() => MapDocumentMapper.ToMap(DocumentWithProperties(
                new List<MapPropertyDto>
                {
                    new MapPropertyDto { key = "bad", kind = (PropertyValueKind)99 }
                })));
        }

        [Test]
        public static void MalformedTopLevelRecordsAreRejected()
        {
            MapDocumentDto baseDocument = MapDocumentMapper.FromMap(BuildRichMap());

            var nullCell = DocumentWithCell(new MapCellDto());
            nullCell.map.cells[0] = null;
            Assert.Throws<InvalidDataException>(() => MapDocumentMapper.ToMap(nullCell));

            MapDocumentDto nullLink = DocumentWithCell(new MapCellDto { id = 1, q = 0, r = 0 });
            nullLink.map.links.Add(null);
            Assert.Throws<InvalidDataException>(() => MapDocumentMapper.ToMap(nullLink));

            MapDocumentDto nullSlot = DocumentWithCell(new MapCellDto { id = 1, q = 0, r = 0 });
            nullSlot.map.slots.Add(null);
            Assert.Throws<InvalidDataException>(() => MapDocumentMapper.ToMap(nullSlot));

            MapDocumentDto duplicateCell = DocumentWithCell(new MapCellDto { id = 1, q = 0, r = 0 });
            duplicateCell.map.cells.Add(new MapCellDto { id = 1, q = 1, r = 0 });
            Assert.Throws<InvalidOperationException>(() => MapDocumentMapper.ToMap(duplicateCell));

            Assert.Equal("rich_map", baseDocument.map.id);
        }

        private static MapDocumentDto DocumentWithProperties(List<MapPropertyDto> properties)
        {
            MapDocumentDto document = DocumentWithCell(new MapCellDto
            {
                id = 1,
                plane = 0,
                q = 0,
                r = 0,
                properties = properties
            });
            return document;
        }

        private static MapDocumentDto DocumentWithCell(MapCellDto cell)
        {
            return new MapDocumentDto
            {
                formatVersion = MapDocumentMapper.CurrentFormatVersion,
                map = new MapDataDto
                {
                    id = "doc",
                    displayName = "Doc",
                    version = 1,
                    cells = new List<MapCellDto> { cell }
                }
            };
        }

        private static HexMap BuildRichMap()
        {
            var map = new HexMap("rich_map", "Rich Map", 3);
            map.Metadata.SetText(new PropertyKey("theme"), "frost");
            map.Metadata.SetBoolean(new PropertyKey("explored"), true);
            map.Metadata.SetInteger(new PropertyKey("seed"), 42);
            map.Metadata.SetNumber(new PropertyKey("temperature"), -12.5d);

            var aProperties = new PropertyBag();
            aProperties.SetText(CellPropertyKeys.Terrain, "grass");
            aProperties.SetBoolean(CellPropertyKeys.Playable, false);
            aProperties.SetBoolean(CellPropertyKeys.Passable, false);
            aProperties.SetInteger(CellPropertyKeys.MoveCost, 3);
            aProperties.SetBoolean(CellPropertyKeys.BlocksLineOfSight, true);
            aProperties.SetBoolean(CellPropertyKeys.BlocksAttackRange, true);
            aProperties.SetInteger(CellPropertyKeys.Elevation, -1);
            aProperties.SetInteger(CellPropertyKeys.Cover, 2);
            aProperties.SetNumber(new PropertyKey("custom.ratio"), 0.125d);
            aProperties.SetBoolean(new PropertyKey("custom.flag"), true);
            aProperties.SetInteger(new PropertyKey("custom.count"), 7);
            aProperties.SetText(new PropertyKey("custom.note"), "hello");

            map.AddCellWithId(10, new HexCoord(0, 0), 0, aProperties);
            HexCell b = map.AddCellWithId(20, new HexCoord(1, 0), 0);
            b.Properties.SetInteger(CellPropertyKeys.MoveCost, 5);
            map.AddCellWithId(30, new HexCoord(0, 0), 1);

            var linkProperties = new PropertyBag();
            linkProperties.SetText(new PropertyKey("door"), "locked");
            linkProperties.SetBoolean(new PropertyKey("secret"), true);
            map.AddLinkWithId(7, 10, 30, MapLinkKinds.Stairs, true, 2, linkProperties);
            map.AddLinkWithId(9, 20, 10, MapLinkKinds.Teleport, false, 0);

            var slotProperties = new PropertyBag();
            slotProperties.SetBoolean(new PropertyKey("required"), true);
            map.AddSlot("start", MapSlotKinds.PlayerSpawn, new[] { 10 }, slotProperties);
            map.AddSlot("zones", MapSlotKinds.Zone, new[] { 20, 30, 20 });

            return map;
        }

        private static void AssertMapsEquivalent(HexMap expected, HexMap actual)
        {
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.DisplayName, actual.DisplayName);
            Assert.Equal(expected.Version, actual.Version);
            AssertBagEquivalent(expected.Metadata, actual.Metadata, "map metadata");

            Assert.Equal(expected.CellCount, actual.CellCount);
            foreach (HexCell expectedCell in expected.Cells)
            {
                HexCell actualCell;
                Assert.True(actual.TryGetCell(expectedCell.Id, out actualCell));
                Assert.Equal(expectedCell.Plane, actualCell.Plane);
                Assert.Equal(expectedCell.Coord, actualCell.Coord);
                AssertBagEquivalent(expectedCell.Properties, actualCell.Properties, "cell " + expectedCell.Id);
            }

            Assert.Equal(expected.LinkCount, actual.LinkCount);
            foreach (MapLink expectedLink in expected.Links)
            {
                MapLink actualLink;
                Assert.True(actual.TryGetLink(expectedLink.Id, out actualLink));
                Assert.Equal(expectedLink.FromCellId, actualLink.FromCellId);
                Assert.Equal(expectedLink.ToCellId, actualLink.ToCellId);
                Assert.Equal(expectedLink.Kind, actualLink.Kind);
                Assert.Equal(expectedLink.IsBidirectional, actualLink.IsBidirectional);
                Assert.Equal(expectedLink.Cost, actualLink.Cost);
                AssertBagEquivalent(expectedLink.Properties, actualLink.Properties, "link " + expectedLink.Id);
            }

            Assert.Equal(expected.SlotCount, actual.SlotCount);
            Assert.SequenceEqual(expected.Slots.Select(slot => slot.Name), actual.Slots.Select(slot => slot.Name));
            foreach (MapSlot expectedSlot in expected.Slots)
            {
                MapSlot actualSlot;
                Assert.True(actual.TryGetSlot(expectedSlot.Name, out actualSlot));
                Assert.Equal(expectedSlot.Kind, actualSlot.Kind);
                Assert.SequenceEqual(expectedSlot.CellIds, actualSlot.CellIds);
                AssertBagEquivalent(expectedSlot.Properties, actualSlot.Properties, "slot " + expectedSlot.Name);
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
