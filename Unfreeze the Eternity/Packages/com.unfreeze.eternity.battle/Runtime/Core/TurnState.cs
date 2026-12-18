using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    public sealed class CostModifier
    {
        public CostModifier(CostModifierKind kind, int value, string source)
        {
            Kind = kind;
            Value = value;
            Source = source ?? string.Empty;
        }

        public CostModifierKind Kind { get; }

        public int Value { get; }

        public string Source { get; }
    }

    /// <summary>State that only lasts for the current player turn.</summary>
    public sealed class TurnState
    {
        private readonly BattleEngine _engine;
        private readonly List<CostModifier> _costModifiers = new List<CostModifier>();

        internal TurnState(BattleEngine engine)
        {
            _engine = engine;
        }

        /// <summary>Number of actions that entered resolving/prepared state this turn.</summary>
        public int CardsPlayedThisTurn { get; internal set; }

        public bool DrawBlockedThisTurn { get; internal set; }

        public IReadOnlyList<CostModifier> CostModifiers
        {
            get { return _costModifiers; }
        }

        public void AddCostModifier(CostModifierKind kind, int value, string source = null)
        {
            _costModifiers.Add(new CostModifier(kind, value, source));
        }

        public void BlockDraw()
        {
            DrawBlockedThisTurn = true;
        }

        internal void BeginPlayerTurn()
        {
            CardsPlayedThisTurn = 0;
            DrawBlockedThisTurn = false;
            _costModifiers.Clear();
        }

        internal void EndPlayerTurn()
        {
            DrawBlockedThisTurn = false;
            _costModifiers.Clear();
        }
    }
}
