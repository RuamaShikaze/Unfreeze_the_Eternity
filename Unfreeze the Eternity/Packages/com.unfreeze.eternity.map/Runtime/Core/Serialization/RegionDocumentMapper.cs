using System;
using System.Collections.Generic;
using System.IO;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.Map.Serialization
{
    /// <summary>
    /// Converts between a live <see cref="RegionDefinition"/> and its engine-neutral document.
    /// Region cells use coordinates relative to the template origin (0, 0).
    /// </summary>
    public static class RegionDocumentMapper
    {
        public const int CurrentFormatVersion = 1;

        public static RegionDocumentDto FromRegion(RegionDefinition region)
        {
            if (region == null)
            {
                throw new ArgumentNullException(nameof(region));
            }

            var document = new RegionDocumentDto
            {
                formatVersion = CurrentFormatVersion,
                region = new RegionDataDto
                {
                    id = region.Id,
                    displayName = region.DisplayName,
                    version = region.Version,
                    kind = region.Kind,
                    anchor = region.Anchor,
                    obstacleFilter = region.ObstacleFilter
                }
            };
            RegionDataDto data = document.region;
            MapDocumentMapper.WriteProperties(region.Metadata, data.metadata);

            foreach (KeyValuePair<HexCoord, RegionCellData> entry in region.Cells)
            {
                RegionCellData cell = entry.Value;
                var cellDto = new RegionCellDto
                {
                    q = entry.Key.Q,
                    r = entry.Key.R,
                    values = new List<double>(cell.Values)
                };
                MapDocumentMapper.WriteProperties(cell.Properties, cellDto.properties);
                data.cells.Add(cellDto);
            }

            return document;
        }

        public static RegionDefinition ToRegion(RegionDocumentDto document)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }
            if (document.formatVersion != CurrentFormatVersion)
            {
                throw new NotSupportedException(
                    "Unsupported region document format version " + document.formatVersion +
                    "; this build supports version " + CurrentFormatVersion + ".");
            }

            RegionDataDto data = document.region;
            if (data == null)
            {
                throw new InvalidDataException("The region document does not contain region data.");
            }
            if (data.id == null)
            {
                throw new InvalidDataException("The region id is missing.");
            }

            var region = new RegionDefinition(data.id, data.displayName)
            {
                Version = data.version,
                Kind = data.kind,
                Anchor = data.anchor,
                ObstacleFilter = data.obstacleFilter
            };
            PropertyBag metadata = ReadProperties(data.metadata, "region metadata");
            foreach (KeyValuePair<PropertyKey, PropertyValue> entry in metadata)
            {
                region.Metadata.Set(entry.Key, entry.Value);
            }

            if (data.cells != null)
            {
                for (int i = 0; i < data.cells.Count; i++)
                {
                    RegionCellDto cellDto = data.cells[i];
                    if (cellDto == null)
                    {
                        throw new InvalidDataException("Region cell record at index " + i + " is null.");
                    }
                    RegionCellData cell = region.AddCell(new HexCoord(cellDto.q, cellDto.r));
                    if (cellDto.values != null)
                    {
                        for (int v = 0; v < cellDto.values.Count; v++)
                        {
                            double value = cellDto.values[v];
                            if (double.IsNaN(value) || double.IsInfinity(value))
                            {
                                throw new InvalidDataException(
                                    "Region cell " + cellDto.q + "," + cellDto.r +
                                    " contains a non-finite value at index " + v + ".");
                            }
                            cell.AddValue(value);
                        }
                    }
                    PropertyBag properties = ReadProperties(
                        cellDto.properties,
                        "region cell (" + cellDto.q + ", " + cellDto.r + ")");
                    foreach (KeyValuePair<PropertyKey, PropertyValue> entry in properties)
                    {
                        cell.Properties.Set(entry.Key, entry.Value);
                    }
                }
            }

            return region;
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
