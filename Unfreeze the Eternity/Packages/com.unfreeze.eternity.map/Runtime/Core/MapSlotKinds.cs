namespace Unfreeze.Eternity.Map
{
    /// <summary>Convenience names for <see cref="MapSlot.Kind"/>. Any other non-empty string is valid.</summary>
    public static class MapSlotKinds
    {
        public const string PlayerSpawn = "spawn.player";
        public const string EnemySpawn = "spawn.enemy";
        public const string ItemSpawn = "spawn.item";
        public const string Zone = "zone";
        public const string Objective = "objective";
        public const string PointOfInterest = "point_of_interest";
    }
}
