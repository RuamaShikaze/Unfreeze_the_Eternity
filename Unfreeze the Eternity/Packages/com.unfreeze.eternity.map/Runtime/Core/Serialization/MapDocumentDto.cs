using System;

namespace Unfreeze.Eternity.Map.Serialization
{
    /// <summary>
    /// Root of the versioned, engine-neutral map data document. All fields are public so both
    /// Unity's JsonUtility and the Unity asset serializer can store it without custom adapters.
    /// </summary>
    [Serializable]
    public sealed class MapDocumentDto
    {
        public int formatVersion = MapDocumentMapper.CurrentFormatVersion;
        public MapDataDto map = new MapDataDto();
    }
}
