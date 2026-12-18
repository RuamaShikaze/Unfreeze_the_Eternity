using System;

namespace Unfreeze.Eternity.Map.Serialization
{
    [Serializable]
    public sealed class RegionDocumentDto
    {
        public int formatVersion = RegionDocumentMapper.CurrentFormatVersion;
        public RegionDataDto region = new RegionDataDto();
    }
}
