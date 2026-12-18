using System;
using System.IO;
using UnityEngine;
using Unfreeze.Eternity.Map.Serialization;

namespace Unfreeze.Eternity.Map.Unity
{
    /// <summary>
    /// JsonUtility adapter for the engine-neutral map document DTOs. All format and data
    /// validation remains in MapDocumentMapper; this class only handles text conversion.
    /// </summary>
    public static class MapJson
    {
        public static string FromDocument(MapDocumentDto document, bool prettyPrint = true)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }
            return JsonUtility.ToJson(document, prettyPrint);
        }

        public static MapDocumentDto ParseDocument(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("Map JSON text is empty.", nameof(json));
            }
            MapDocumentDto document;
            try
            {
                document = JsonUtility.FromJson<MapDocumentDto>(json);
            }
            catch (Exception exception)
            {
                throw new InvalidDataException("Invalid map JSON: " + exception.Message, exception);
            }
            if (document == null)
            {
                throw new InvalidDataException("Invalid map JSON: no document was produced.");
            }
            return document;
        }

        public static string Serialize(HexMap map, bool prettyPrint = true)
        {
            return FromDocument(MapDocumentMapper.FromMap(map), prettyPrint);
        }

        public static HexMap Deserialize(string json)
        {
            return MapDocumentMapper.ToMap(ParseDocument(json));
        }

        public static bool TryDeserialize(string json, out HexMap map, out string error)
        {
            try
            {
                map = Deserialize(json);
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                map = null;
                error = exception.Message;
                return false;
            }
        }
    }
}
