using System;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>Payment and card information passed to a play handler after the card left hand.</summary>
    public sealed class ActionPlayContext
    {
        internal ActionPlayContext(
            BattleEngine engine,
            ActionInstance card,
            ActionPlayRequest request,
            int paidCost,
            double xValue)
        {
            Engine = engine;
            Card = card;
            Request = request ?? new ActionPlayRequest();
            PaidCost = paidCost;
            XValue = xValue;
        }

        public BattleEngine Engine { get; }

        public ActionInstance Card { get; }

        public ActionPlayRequest Request { get; }

        public int PaidCost { get; }

        public double XValue { get; }
    }

    /// <summary>
    /// Character module hook that may take over an action after payment (for example a module
    /// that puts a marked card into its own prepared queue instead of resolving it now).
    /// </summary>
    public interface IActionPlayHandler
    {
        bool CanHandle(ActionPlayContext context);

        void Handle(ActionPlayContext context);
    }

    /// <summary>Character module hook invoked after the enemy phase, before the next player turn.</summary>
    public interface IRoundEndListener
    {
        void OnRoundEnded(BattleEngine engine);
    }
}
