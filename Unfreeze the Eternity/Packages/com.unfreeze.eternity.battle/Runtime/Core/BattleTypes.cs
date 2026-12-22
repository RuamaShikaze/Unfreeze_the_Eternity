using System;

namespace Unfreeze.Eternity.Battle
{
    public static class BattleTags
    {
        public const string CounterPrepared = "counter_prepared";
    }

    /// <summary>Faction that owns a battle unit.</summary>
    public enum Team
    {
        Player = 0,
        Enemy = 1
    }

    /// <summary>
    /// Gameplay role of a unit. Only <see cref="Player"/> is the character protected by
    /// character modules; decoys and other summons are ordinary units on a team.
    /// </summary>
    public enum UnitKind
    {
        Player = 0,
        Enemy = 1,
        Decoy = 2,
        Other = 3
    }

    public enum BattlePhase
    {
        NotStarted = 0,
        PlayerTurn = 1,
        EnemyPhase = 2,
        Ended = 3
    }

    public enum BattleOutcome
    {
        None = 0,
        PlayerVictory = 1,
        PlayerDefeat = 2,
        EndedExternally = 3
    }

    public enum DamageType
    {
        Normal = 0,
        Emp = 1
    }

    /// <summary>Where a damage segment came from; used for counter interception and logs.</summary>
    public enum DamageOrigin
    {
        CardEffect = 0,
        EnemyAttack = 1,
        Other = 2
    }

    // Status/Quest/Story/Special/Assist are reserved classification labels;
    // they currently have no dedicated battle mechanics.
    public enum ActionCategory
    {
        Attack = 0,
        Insight = 1,
        Equipment = 2,
        Status = 3,
        Quest = 4,
        Story = 5,
        Special = 6,
        Assist = 7
    }

    public enum TargetMode
    {
        Self = 0,
        SingleEnemy = 1,
        Cell = 2
    }

    public enum CardCostKind
    {
        Fixed = 0,
        X = 1
    }

    /// <summary>Extra precondition checked before an action can be played.</summary>
    public enum PlayRestrictionKind
    {
        None = 0,
        DrawPileEmpty = 1
    }

    public enum CardZone
    {
        None = 0,
        Draw = 1,
        Hand = 2,
        Discard = 3,
        Exhaust = 4,
        Attached = 5,
        Prepared = 6,
        Resolving = 7
    }

    [Flags]
    public enum MovementTraits
    {
        None = 0,

        /// <summary>
        /// "幽灵": may pass through unit-occupied cells, but still cannot pass obstacles and
        /// cannot stop on an occupied cell.
        /// </summary>
        Ghost = 1
    }

    public enum TriggerType
    {
        TurnStarted = 0,
        TurnEnding = 1,
        CardPlayed = 2,
        CardResolved = 3,
        UnitDied = 4,
        RoundEnded = 5,
        CardTargeted = 6
    }

    public enum TriggerLifetime
    {
        Turn = 0,
        Battle = 1
    }

    public enum CostModifierKind
    {
        Percent = 0,
        Flat = 1,
        SetToZero = 2
    }

    public enum CardDisposition
    {
        Discard = 0,
        Exhaust = 1,
        Attach = 2,
        ReturnToDrawPileTop = 3
    }

    public enum StatusTargetKind
    {
        TargetUnit = 0,
        Actor = 1
    }
}
