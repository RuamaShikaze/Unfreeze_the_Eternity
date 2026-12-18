using System;
using System.IO;
using UnityEngine;
using Unfreeze.Eternity.Map.Regions;
using Unfreeze.Eternity.Map.Serialization;

namespace Unfreeze.Eternity.Map.Unity
{
    /// <summary>JsonUtility adapter for engine-neutral region documents.</summary>
    public static class RegionJson
    {
        public static string FromDocument(RegionDocumentDto document, bool prettyPrint = true)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }
            return JsonUtility.ToJson(document, prettyPrint);
        }

        public static RegionDocumentDto ParseDocument(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("Region JSON text is empty.", nameof(json));
            }
            RegionDocumentDto document;
            try
            {
                document = JsonUtility.FromJson<RegionDocumentDto>(json);
            }
            catch (Exception exception)
            {
                throw new InvalidDataException("Invalid region JSON: " + exception.Message, exception);
            }
            if (document == null)
            {
                throw new InvalidDataException("Invalid region JSON: no document was produced.");
            }
            return document;
        }

        public static string Serialize(RegionDefinition region, bool prettyPrint = true)
        {
            return FromDocument(RegionDocumentMapper.FromRegion(region), prettyPrint);
        }

        public static RegionDefinition Deserialize(string json)
        {
            return RegionDocumentMapper.ToRegion(ParseDocument(json));
        }

        public static bool TryDeserialize(string json, out RegionDefinition region, out string error)
        {
            try
            {
                region = Deserialize(json);
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                region = null;
                error = exception.Message;
                return false;
            }
        }
    }
}
