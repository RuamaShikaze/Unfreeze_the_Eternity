namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// The six axial neighbour directions. The logical geometry is independent of how the
    /// presentation layer rotates or projects the board onto the screen.
    /// </summary>
    public enum HexDirection
    {
        East = 0,
        SouthEast = 1,
        SouthWest = 2,
        West = 3,
        NorthWest = 4,
        NorthEast = 5
    }
}
