using System;
using System.Collections.Generic;
using System.IO;

namespace Unfreeze.Eternity.Map.Serialization
{
    /// <summary>
    /// Converts between live <see cref="HexMap"/> data and the engine-neutral document DTOs.
    /// The DTOs are the shared save/read representation: Unity stores them in MapAsset assets
    /// and can serialize them as JSON without touching map behaviour.
    /// </summary>
    public static class MapDocumentMapper
    {
        public const int CurrentFormatVersion = 1;

        public static MapDocumentDto FromMap(HexMap map)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            var document = new MapDocumentDto
            {
                formatVersion = CurrentFormatVersion,
                map = new MapDataDto
                {
                    id = map.Id,
                    displayName = map.DisplayName,
                    version = map.Version
                }
            };
            MapDataDto data = document.map;
            WriteProperties(map.Metadata, data.metadata);

            foreach (HexCell cell in map.Cells)
            {
                var cellDto = new MapCellDto
                {
                    id = cell.Id,
                    plane = cell.Plane,
                    q = cell.Coord.Q,
                    r = cell.Coord.R
                };
                WriteProperties(cell.Properties, cellDto.properties);
                data.cells.Add(cellDto);
            }

            foreach (MapLink link in map.Links)
            {
                var linkDto = new MapLinkDto
                {
                    id = link.Id,
                    fromCellId = link.FromCellId,
                    toCellId = link.ToCellId,
                    kind = link.Kind,
                    isBidirectional = link.IsBidirectional,
                    cost = link.Cost
                };
                WriteProperties(link.Properties, linkDto.properties);
                data.links.Add(linkDto);
            }

            foreach (MapSlot slot in map.Slots)
            {
                var slotDto = new MapSlotDto
                {
                    name = slot.Name,
                    kind = slot.Kind,
                    cellIds = new List<int>(slot.CellIds)
                };
                WriteProperties(slot.Properties, slotDto.properties);
                data.slots.Add(slotDto);
            }

            return document;
        }

        public static HexMap ToMap(MapDocumentDto document)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }
            if (document.formatVersion != CurrentFormatVersion)
            {
                throw new NotSupportedException(
                    "Unsupported map document format version " + document.formatVersion +
                    "; this build supports version " + CurrentFormatVersion + ".");
            }

            MapDataDto data = document.map;
            if (data == null)
            {
                throw new InvalidDataException("The map document does not contain map data.");
            }

            var map = new HexMap(data.id, data.displayName, data.version);
            PropertyBag metadata = ReadProperties(data.metadata, "map metadata");
            foreach (KeyValuePair<PropertyKey, PropertyValue> entry in metadata)
            {
                map.Metadata.Set(entry.Key, entry.Value);
            }

            if (data.cells != null)
            {
                for (int i = 0; i < data.cells.Count; i++)
                {
                    MapCellDto cellDto = data.cells[i];
                    if (cellDto == null)
                    {
                        throw new InvalidDataException("Cell record at index " + i + " is null.");
                    }
                    PropertyBag properties = ReadProperties(cellDto.properties, "cell #" + cellDto.id);
                    map.AddCellWithId(
                        cellDto.id,
                        new HexCoord(cellDto.q, cellDto.r),
                        cellDto.plane,
                        properties);
                }
            }

            if (data.links != null)
            {
                for (int i = 0; i < data.links.Count; i++)
                {
                    MapLinkDto linkDto = data.links[i];
                    if (linkDto == null)
                    {
                        throw new InvalidDataException("Link record at index " + i + " is null.");
                    }
                    PropertyBag properties = ReadProperties(linkDto.properties, "link #" + linkDto.id);
                    map.AddLinkWithId(
                        linkDto.id,
                        linkDto.fromCellId,
                        linkDto.toCellId,
                        linkDto.kind,
                        linkDto.isBidirectional,
                        linkDto.cost,
                        properties);
                }
            }

            if (data.slots != null)
            {
                for (int i = 0; i < data.slots.Count; i++)
                {
                    MapSlotDto slotDto = data.slots[i];
                    if (slotDto == null)
                    {
                        throw new InvalidDataException("Slot record at index " + i + " is null.");
                    }
                    PropertyBag properties = ReadProperties(slotDto.properties, "slot '" + slotDto.name + "'");
                    IEnumerable<int> cellIds = slotDto.cellIds ?? new List<int>();
                    map.AddSlot(slotDto.name, slotDto.kind, cellIds, properties);
                }
            }

            return map;
        }

        internal static void WriteProperties(PropertyBag source, List<MapPropertyDto> target)
        {
            foreach (KeyValuePair<PropertyKey, PropertyValue> entry in source)
            {
                var dto = new MapPropertyDto
                {
                    key = entry.Key.Value,
                    kind = entry.Value.Kind
                };
                switch (entry.Value.Kind)
                {
                    case PropertyValueKind.Boolean:
                        dto.booleanValue = entry.Value.AsBoolean();
                        break;
                    case PropertyValueKind.Integer:
                        dto.integerValue = entry.Value.AsInteger();
                        break;
                    case PropertyValueKind.Number:
                        dto.numberValue = entry.Value.AsNumber();
                        break;
                    case PropertyValueKind.Text:
                        dto.textValue = entry.Value.AsText();
                        break;
                    default:
                        throw new InvalidOperationException("Unknown property value kind: " + entry.Value.Kind);
                }
                target.Add(dto);
            }
        }

        private static PropertyBag ReadProperties(List<MapPropertyDto> entries, string context)
        {
            var bag = new PropertyBag();
            if (entries == null)
            {
                return bag;
            }

            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < entries.Count; i++)
            {
                MapPropertyDto dto = entries[i];
                if (dto == null)
                {
                    throw new InvalidDataException(
                        "Property record at index " + i + " of " + context + " is null.");
                }
                if (string.IsNullOrWhiteSpace(dto.key))
                {
                    throw new InvalidDataException(
                        "Property record at index " + i + " of " + context + " has an empty key.");
                }
                if (!keys.Add(dto.key))
                {
                    throw new InvalidDataException(
                        "Duplicate property key '" + dto.key + "' in " + context + ".");
                }

                PropertyValue value;
                switch (dto.kind)
                {
                    case PropertyValueKind.Boolean:
                        value = PropertyValue.FromBoolean(dto.booleanValue);
                        break;
                    case PropertyValueKind.Integer:
                        value = PropertyValue.FromInteger(dto.integerValue);
                        break;
                    case PropertyValueKind.Number:
                        value = PropertyValue.FromNumber(dto.numberValue);
                        break;
                    case PropertyValueKind.Text:
                        value = PropertyValue.FromText(dto.textValue ?? string.Empty);
                        break;
                    default:
                        throw new InvalidDataException(
                            "Property '" + dto.key + "' in " + context +
                            " has unsupported value kind " + (int)dto.kind + ".");
                }
                bag.Set(new PropertyKey(dto.key), value);
            }
            return bag;
        }
    }
}
