namespace Unfreeze.Eternity.Map.Queries
{
    public enum MapDiagnosticCode
    {
        EmptyMapId = 0,
        EmptyMap = 1,
        NoPlayableCells = 2,
        NoTraversableCells = 3,
        InvalidCellId = 4,
        DuplicateCellPosition = 5,
        InvalidStandardPropertyType = 6,
        InvalidStandardPropertyValue = 7,
        InvalidLink = 8,
        InvalidSlot = 9,
        EmptySlot = 10,
        SlotCellMissing = 11,
        MissingRequiredSlot = 12,
        InvalidConnectivityStart = 13,
        DisconnectedPlayableCells = 14
    }
}
