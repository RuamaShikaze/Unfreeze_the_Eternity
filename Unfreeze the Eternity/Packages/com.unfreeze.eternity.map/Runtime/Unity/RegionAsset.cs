using UnityEngine;
using Unfreeze.Eternity.Map.Regions;
using Unfreeze.Eternity.Map.Serialization;

namespace Unfreeze.Eternity.Map.Unity
{
    /// <summary>
    /// Unity asset wrapper for a reusable region template (enemy attack pattern, action range,
    /// movement/teleport range, zone, ...). Live RegionDefinition instances are created on
    /// demand; the asset stores only serialized DTO data.
    /// </summary>
    public sealed class RegionAsset : ScriptableObject
    {
        [SerializeField] private RegionDocumentDto document = new RegionDocumentDto();

        public int FormatVersion
        {
            get { return document == null ? 0 : document.formatVersion; }
        }

        public string RegionId
        {
            get { return document == null || document.region == null ? string.Empty : document.region.id; }
        }

        public string DisplayName
        {
            get
            {
                return document == null || document.region == null
                    ? string.Empty
                    : document.region.displayName;
            }
        }

        public RegionDefinition ToRegion()
        {
            return RegionDocumentMapper.ToRegion(document);
        }

        public void SetFromRegion(RegionDefinition region)
        {
            document = RegionDocumentMapper.FromRegion(region);
        }

        public string ToJson(bool prettyPrint = true)
        {
            return RegionJson.FromDocument(document, prettyPrint);
        }

        /// <summary>Parses and validates JSON, then replaces the asset payload.</summary>
        public void ApplyJson(string json)
        {
            RegionDefinition region = RegionJson.Deserialize(json);
            document = RegionDocumentMapper.FromRegion(region);
        }

        private void OnEnable()
        {
            if (document == null)
            {
                document = new RegionDocumentDto();
            }
            if (document.region == null)
            {
                document.region = new RegionDataDto();
            }
        }
    }
}
