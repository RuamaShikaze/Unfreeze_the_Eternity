using System;

namespace Unfreeze.Eternity.Map.Serialization
{
    /// <summary>
    /// One property in serialized form. All value slots are always present because JsonUtility
    /// does not preserve polymorphic value types; only the slot named by kind is meaningful.
    /// </summary>
    [Serializable]
    public sealed class MapPropertyDto
    {
        public string key = string.Empty;
        public PropertyValueKind kind = PropertyValueKind.Boolean;
        public bool booleanValue;
        public int integerValue;
        public double numberValue;
        public string textValue = string.Empty;
    }
}
