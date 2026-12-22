using System.Collections.Generic;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.BattleUI
{
    public sealed partial class BattleUiController
    {
        private BattlePilePanel _pilePanel;

        private void SetupPileUi()
        {
            if (_hud == null)
            {
                return;
            }
            _pilePanel = BattlePilePanel.Create(_hud.CanvasRect, this);
        }

        internal void OpenPileView(CardZone zone)
        {
            if (_engine == null || _pilePanel == null)
            {
                return;
            }
            if (IsHandSelectionActive())
            {
                _hud.ShowToast("请先完成或取消当前的手牌选择。");
                return;
            }
            if (IsLifecycleModalOpen())
            {
                return;
            }

            IReadOnlyList<ActionInstance> cards;
            switch (zone)
            {
                case CardZone.Draw:
                    cards = _engine.Cards.DrawPile;
                    break;
                case CardZone.Discard:
                    cards = _engine.Cards.DiscardPile;
                    break;
                case CardZone.Exhaust:
                    cards = _engine.Cards.ExhaustPile;
                    break;
                default:
                    return;
            }

            if (_draggingHandCard)
            {
                CancelCardDrag();
            }
            if (_hud != null)
            {
                _hud.HideTooltip();
                _hud.HideAim();
            }
            _pilePanel.Show(zone, cards);
        }

        internal void ClosePileView()
        {
            if (_pilePanel != null)
            {
                _pilePanel.Hide();
            }
        }

        private bool IsPileModalOpen()
        {
            return _pilePanel != null && _pilePanel.IsOpen;
        }
    }
}
