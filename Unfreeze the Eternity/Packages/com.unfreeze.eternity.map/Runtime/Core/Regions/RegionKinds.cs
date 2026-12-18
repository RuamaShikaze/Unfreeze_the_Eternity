namespace Unfreeze.Eternity.Map.Regions
{
    /// <summary>
    /// Convention names for <see cref="RegionDefinition.Kind"/>. Any other non-empty string is
    /// valid; these constants only make the intended consumer explicit in the region editor.
    /// </summary>
    public static class RegionKinds
    {
        public const string EnemyAttack = "enemy_attack";
        public const string ActionRange = "action_range";
        public const string MovementRange = "movement_range";
        public const string TeleportRange = "teleport_range";
        public const string Zone = "zone";
        public const string Generic = "generic";
    }
}
