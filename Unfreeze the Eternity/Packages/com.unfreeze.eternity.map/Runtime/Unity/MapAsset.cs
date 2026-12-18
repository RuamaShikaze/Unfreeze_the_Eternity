using System;
using UnityEngine;
using Unfreeze.Eternity.Map.Serialization;

namespace Unfreeze.Eternity.Map.Unity
{
    /// <summary>
    /// Unity asset wrapper around the authored map document. The asset stores only serialized
    /// DTO data; live HexMap instances are created on demand so battle state can never be
    /// written back into the authored asset by accident.
    /// </summary>
    public sealed class MapAsset : ScriptableObject
    {
        [SerializeField] private MapDocumentDto document = new MapDocumentDto();

        public int FormatVersion
        {
            get { return document == null ? 0 : document.formatVersion; }
        }

        public string MapId
        {
            get { return document == null || document.map == null ? string.Empty : document.map.id; }
        }

        public string DisplayName
        {
            get { return document == null || document.map == null ? string.Empty : document.map.displayName; }
        }

        public HexMap ToHexMap()
        {
            return MapDocumentMapper.ToMap(document);
        }

        /// <summary>Replaces the asset payload with a serialized copy of the supplied map.</summary>
        public void SetFromHexMap(HexMap map)
        {
            document = MapDocumentMapper.FromMap(map);
        }

        public string ToJson(bool prettyPrint = true)
        {
            return MapJson.FromDocument(document, prettyPrint);
        }

        /// <summary>
        /// Parses and validates JSON, then replaces the asset payload. The asset is unchanged
        /// when parsing or validation fails.
        /// </summary>
        public void ApplyJson(string json)
        {
            HexMap map = MapJson.Deserialize(json);
            document = MapDocumentMapper.FromMap(map);
        }

        private void OnEnable()
        {
            if (document == null)
            {
                document = new MapDocumentDto();
            }
            if (document.map == null)
            {
                document.map = new MapDataDto();
            }
        }
    }
}
