using System;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Tunable rule values that are not card content. Values marked "placeholder" come from the
    /// session's open questions and are expected to be replaced by a numeric data table.
    /// </summary>
    public sealed class BattleRules
    {
        /// <summary>Time ruler restored at the start of each player turn (plus reset modifiers).</summary>
        public int BaseTimeRuler = 50;

        /// <summary>
        /// Upper bound for the time ruler within a turn. Placeholder (999) until a numeric data
        /// table supplies the final value. The ruler may exceed BaseTimeRuler up to this cap.
        /// </summary>
        public int TimeRulerCap = 999;

        public int HandLimit = 10;

        public int OpeningDraw = 5;

        public double NormalVsBody = 1.0;
        public double NormalVsShield = 0.5;
        public double EmpVsBody = 0.5;
        public double EmpVsShield = 1.0;

        /// <summary>
        /// Enemy attacks only damage units on a different team. Set to false to allow friendly
        /// fire for a specific encounter design.
        /// </summary>
        public bool EnemyAttacksHitOpponentsOnly = true;

        public BattleRules Clone()
        {
            return (BattleRules)MemberwiseClone();
        }
    }

    /// <summary>Thrown when a player / module requests an operation that the rules reject.</summary>
    public sealed class BattleRuleException : Exception
    {
        public BattleRuleException(string message) : base(message)
        {
        }
    }
}
