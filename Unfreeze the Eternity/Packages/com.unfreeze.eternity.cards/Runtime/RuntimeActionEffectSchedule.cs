namespace Unfreeze.Eternity.Cards
{
    /// <summary>
    /// Generated scheduling data for one ordered action effect row. Values come from
    /// 卡牌库/test.db (action_effects) and are consumed by <see cref="ActionEffectSchedules"/>.
    /// </summary>
    public sealed class RuntimeActionEffectSchedule
    {
        public string ActionId { get; internal set; }

        public int Sequence { get; internal set; }

        public string EffectType { get; internal set; }

        public string Timing { get; internal set; }

        public string TriggerEvent { get; internal set; }

        public string Condition { get; internal set; }

        public string DurationKind { get; internal set; }

        public int? DurationRounds { get; internal set; }

        public bool Repeat { get; internal set; }

        public string RepeatCountFormula { get; internal set; }

        public bool EachRepeatIsSegment { get; internal set; }
    }
}
