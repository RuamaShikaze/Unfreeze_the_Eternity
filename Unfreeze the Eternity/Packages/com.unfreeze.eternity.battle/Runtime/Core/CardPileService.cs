using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Battle
{
    /// <summary>
    /// Owns every action instance and the draw / hand / discard / exhaust / attached piles.
    /// Prepared cards are owned by a character module; this service only provides the neutral
    /// "prepared" zone transition.
    /// </summary>
    public sealed class CardPileService
    {
        private readonly BattleEngine _engine;
        private readonly SortedDictionary<int, ActionInstance> _instances = new SortedDictionary<int, ActionInstance>();
        private readonly List<ActionInstance> _drawPile = new List<ActionInstance>();
        private readonly List<ActionInstance> _hand = new List<ActionInstance>();
        private readonly List<ActionInstance> _discardPile = new List<ActionInstance>();
        private readonly List<ActionInstance> _exhaustPile = new List<ActionInstance>();
        private readonly List<ActionInstance> _attached = new List<ActionInstance>();
        private int _nextInstanceId = 1;

        internal CardPileService(BattleEngine engine)
        {
            _engine = engine;
        }

        /// <summary>Top of the draw pile is index 0.</summary>
        public IReadOnlyList<ActionInstance> DrawPile
        {
            get { return _drawPile; }
        }

        public IReadOnlyList<ActionInstance> Hand
        {
            get { return _hand; }
        }

        public IReadOnlyList<ActionInstance> DiscardPile
        {
            get { return _discardPile; }
        }

        public IReadOnlyList<ActionInstance> ExhaustPile
        {
            get { return _exhaustPile; }
        }

        public IReadOnlyList<ActionInstance> Attached
        {
            get { return _attached; }
        }

        public IEnumerable<ActionInstance> AllCards
        {
            get { return _instances.Values; }
        }

        public ActionInstance CreateCard(ActionDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }
            var card = new ActionInstance(definition)
            {
                InstanceId = _nextInstanceId++,
                Zone = CardZone.None
            };
            _instances.Add(card.InstanceId, card);
            _engine.Events.Record(BattleEventType.CardCreated, "Created " + definition.Name, cardInstanceId: card.InstanceId);
            return card;
        }

        public ActionInstance CreateCardInDrawPile(ActionDefinition definition, bool top = false)
        {
            ActionInstance card = CreateCard(definition);
            AddToDrawPile(card, top);
            return card;
        }

        public ActionInstance CreateCardInZone(ActionDefinition definition, CardZone zone, bool topOfDrawPile = true)
        {
            ActionInstance card = CreateCard(definition);
            PlaceCard(card, zone, topOfDrawPile);
            return card;
        }

        public bool TryGetCard(int instanceId, out ActionInstance card)
        {
            return _instances.TryGetValue(instanceId, out card);
        }

        public ActionInstance GetCard(int instanceId)
        {
            ActionInstance card;
            if (!_instances.TryGetValue(instanceId, out card))
            {
                throw new KeyNotFoundException("Action instance #" + instanceId + " does not exist.");
            }
            return card;
        }

        public void AddToDrawPile(ActionInstance card, bool top = false)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            RemoveFromAllPiles(card);
            if (top)
            {
                _drawPile.Insert(0, card);
            }
            else
            {
                _drawPile.Add(card);
            }
            card.Zone = CardZone.Draw;
        }

        public void ReturnToDrawPileTop(ActionInstance card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            RemoveFromAllPiles(card);
            _drawPile.Insert(0, card);
            card.Zone = CardZone.Draw;
            _engine.Events.Record(BattleEventType.CardReturnedToDraw, "Returned " + card.Definition.Name + " to top of draw pile",
                cardInstanceId: card.InstanceId);
        }

        public void AddToHand(ActionInstance card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            if (_hand.Count >= _engine.Rules.HandLimit)
            {
                Discard(card);
                _engine.Events.Record(BattleEventType.ModuleEvent,
                    "Hand limit reached; generated card " + card.Definition.Name + " went to discard",
                    cardInstanceId: card.InstanceId, tag: "hand.overflow");
                return;
            }
            RemoveFromAllPiles(card);
            _hand.Add(card);
            card.Zone = CardZone.Hand;
            _engine.Events.Record(BattleEventType.CardGenerated, "Card " + card.Definition.Name + " added to hand",
                cardInstanceId: card.InstanceId);
        }

        public void PlaceCard(ActionInstance card, CardZone zone, bool topOfDrawPile = true)
        {
            switch (zone)
            {
                case CardZone.Draw:
                    AddToDrawPile(card, topOfDrawPile);
                    break;
                case CardZone.Hand:
                    AddToHand(card);
                    break;
                case CardZone.Discard:
                    Discard(card);
                    break;
                case CardZone.Exhaust:
                    Exhaust(card);
                    break;
                case CardZone.Attached:
                    Attach(card);
                    break;
                default:
                    throw new BattleRuleException("Cannot place a card into zone " + zone + " directly.");
            }
        }

        public IReadOnlyList<ActionInstance> Draw(int count)
        {
            var drawn = new List<ActionInstance>();
            if (count <= 0)
            {
                return drawn;
            }
            for (int i = 0; i < count; i++)
            {
                if (_engine.TurnState.DrawBlockedThisTurn)
                {
                    _engine.Events.Record(BattleEventType.DrawStopped, "Drawing is blocked this turn");
                    break;
                }
                if (_hand.Count >= _engine.Rules.HandLimit)
                {
                    _engine.Events.Record(BattleEventType.DrawStopped, "Hand limit reached (" + _hand.Count + ")");
                    break;
                }
                if (_drawPile.Count == 0)
                {
                    if (_discardPile.Count == 0)
                    {
                        _engine.Events.Record(BattleEventType.DrawStopped, "Draw pile and discard pile are both empty");
                        break;
                    }
                    ReshuffleDiscardIntoDraw();
                }

                ActionInstance card = _drawPile[0];
                _drawPile.RemoveAt(0);
                _hand.Add(card);
                card.Zone = CardZone.Hand;
                drawn.Add(card);
                _engine.Events.Record(BattleEventType.CardDrawn, "Drew " + card.Definition.Name, cardInstanceId: card.InstanceId);
            }
            return drawn;
        }

        public void DiscardAllHand()
        {
            if (_hand.Count == 0)
            {
                return;
            }
            var cards = new List<ActionInstance>(_hand);
            for (int i = 0; i < cards.Count; i++)
            {
                Discard(cards[i]);
            }
        }

        public void Discard(ActionInstance card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            bool discardedFromHand = card.Zone == CardZone.Hand;
            RemoveFromAllPiles(card);
            _discardPile.Add(card);
            card.Zone = CardZone.Discard;
            if (discardedFromHand)
            {
                _engine.TurnState.CardsDiscardedThisTurn++;
            }
            _engine.Events.Record(BattleEventType.CardDiscarded, card.Definition.Name + " discarded", cardInstanceId: card.InstanceId);
            if (discardedFromHand && HasPlayWhenDiscardedRule(card.Definition))
            {
                _engine.ResolveDiscardedCard(card);
            }
        }

        private static bool HasPlayWhenDiscardedRule(ActionDefinition definition)
        {
            if (definition == null)
            {
                return false;
            }
            IReadOnlyList<EffectUse> effects = definition.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i].Definition is IPlayWhenDiscardedEffect)
                {
                    return true;
                }
            }
            return false;
        }

        public void Exhaust(ActionInstance card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            RemoveFromAllPiles(card);
            _exhaustPile.Add(card);
            card.Zone = CardZone.Exhaust;
            _engine.Events.Record(BattleEventType.CardExhausted, card.Definition.Name + " exhausted", cardInstanceId: card.InstanceId);
        }

        public void Attach(ActionInstance card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            RemoveFromAllPiles(card);
            _attached.Add(card);
            card.Zone = CardZone.Attached;
            _engine.Events.Record(BattleEventType.CardAttached, card.Definition.Name + " attached", cardInstanceId: card.InstanceId);
        }

        public void MarkCardPrepared(ActionInstance card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            RemoveFromAllPiles(card);
            card.Zone = CardZone.Prepared;
        }

        internal void TakeFromHand(ActionInstance card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }
            if (!_hand.Remove(card))
            {
                throw new BattleRuleException("Card " + card.Definition.Name + "#" + card.InstanceId + " is not in hand.");
            }
            card.Zone = CardZone.Resolving;
        }

        internal void ApplyDisposition(ActionInstance card, CardDisposition disposition)
        {
            switch (disposition)
            {
                case CardDisposition.Discard:
                    Discard(card);
                    break;
                case CardDisposition.Exhaust:
                    Exhaust(card);
                    break;
                case CardDisposition.Attach:
                    Attach(card);
                    break;
                case CardDisposition.ReturnToDrawPileTop:
                    ReturnToDrawPileTop(card);
                    break;
                default:
                    throw new BattleRuleException("Unknown card disposition " + disposition + ".");
            }
        }

        private void ReshuffleDiscardIntoDraw()
        {
            if (_discardPile.Count == 0)
            {
                return;
            }
            for (int i = 0; i < _discardPile.Count; i++)
            {
                ActionInstance card = _discardPile[i];
                card.Zone = CardZone.Draw;
                _drawPile.Add(card);
            }
            _discardPile.Clear();

            for (int i = _drawPile.Count - 1; i > 0; i--)
            {
                int j = _engine.Random.NextInt(i + 1);
                ActionInstance swap = _drawPile[i];
                _drawPile[i] = _drawPile[j];
                _drawPile[j] = swap;
            }
            _engine.Events.Record(BattleEventType.DeckShuffled, "Shuffled discard pile into draw pile (" + _drawPile.Count + " cards)");
        }

        private void RemoveFromAllPiles(ActionInstance card)
        {
            if (card.Zone == CardZone.Attached)
            {
                // Equipment triggers are installed while the card resolves and remain bound to
                // the attached card. Any later zone transition detaches it, so drop those
                // triggers before moving the card.
                _engine.Triggers.RemoveBySource(card);
            }
            _drawPile.Remove(card);
            _hand.Remove(card);
            _discardPile.Remove(card);
            _exhaustPile.Remove(card);
            _attached.Remove(card);
        }
    }
}
