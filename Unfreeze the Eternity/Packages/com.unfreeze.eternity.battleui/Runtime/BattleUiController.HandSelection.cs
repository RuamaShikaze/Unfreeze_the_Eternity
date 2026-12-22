using System;
using System.Collections.Generic;
using UnityEngine;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.BattleUI
{
    public sealed partial class BattleUiController
    {
        private sealed class HandSelectionContext
        {
            public ActionInstance Card;
            public HandSelectionSpec Spec;
            public List<ActionInstance> Candidates;
            public List<int> SelectedCardIds = new List<int>();
            public ActionPlayRequest TargetRequest;
            public bool TargetAlreadyChosen;
            public bool WaitingForTarget;
            public bool PendingDiscard;
        }

        private BattleHandSelectionPanel _handSelectionPanel;
        private HandSelectionContext _handSelection;

        private void SetupHandSelectionUi()
        {
            if (_hud == null)
            {
                return;
            }
            _handSelectionPanel = BattleHandSelectionPanel.Create(_hud.CanvasRect);
        }

        private bool IsHandSelectionActive()
        {
            return _handSelection != null;
        }

        private string GetHandSelectionBlockReason(ActionInstance card)
        {
            if (card == null)
            {
                return null;
            }
            HandSelectionSpec spec = HandSelectionSpec.Analyze(card.Definition);
            if (spec == null)
            {
                return null;
            }
            List<ActionInstance> candidates = BuildHandSelectionCandidates(card, spec);
            if (candidates.Count < spec.MinimumCount)
            {
                return "没有足够的手牌可供选择";
            }
            return null;
        }

        private List<ActionInstance> BuildHandSelectionCandidates(ActionInstance source, HandSelectionSpec spec)
        {
            var candidates = new List<ActionInstance>();
            if (_engine == null || source == null || spec == null)
            {
                return candidates;
            }

            bool markOnly = spec.UsesMarkCounter &&
                            !spec.UsesExhaustSelected &&
                            !spec.NeedsSelectionForRangeFormula;
            IReadOnlyList<ActionInstance> hand = _engine.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                ActionInstance candidate = hand[i];
                if (candidate == null || candidate.InstanceId == source.InstanceId)
                {
                    continue;
                }
                if (markOnly && _counter != null && _counter.IsMarked(candidate))
                {
                    continue;
                }
                candidates.Add(candidate);
            }
            return candidates;
        }

        private static bool ContainsCandidate(List<ActionInstance> candidates, int instanceId)
        {
            if (candidates == null)
            {
                return false;
            }
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i] != null && candidates[i].InstanceId == instanceId)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Handles the drag-start side of the two-stage selection flow. Selection-first cards
        /// (whose target range is calculated from SelectedCardIds) open the selector before target
        /// aiming. Target-first cards keep their existing drag-to-target gesture.
        /// </summary>
        private bool TryInterceptHandSelectionDrag(CardView view)
        {
            if (view == null || view.Card == null || _handSelectionPanel == null)
            {
                return false;
            }

            if (_handSelection != null)
            {
                if (_handSelection.WaitingForTarget && _handSelection.Card == view.Card)
                {
                    return false;
                }
                _hud.ShowToast("请先完成或取消当前的手牌选择。");
                view.CancelDrag();
                return true;
            }

            HandSelectionSpec spec = HandSelectionSpec.Analyze(view.Card.Definition);
            if (spec == null || !spec.NeedsSelectionForRangeFormula)
            {
                return false;
            }

            List<ActionInstance> candidates = BuildHandSelectionCandidates(view.Card, spec);
            if (candidates.Count < spec.MinimumCount)
            {
                _hud.ShowToast("可选手牌不足，无法打出「" + view.Card.Definition.Name + "」。");
                view.CancelDrag();
                return true;
            }
            if (candidates.Count == 0)
            {
                // Nothing can be selected and the effect allows zero; keep the normal target flow.
                return false;
            }

            view.CancelDrag();
            OpenSelectionFirst(view.Card, spec, candidates);
            return true;
        }

        private void OpenSelectionFirst(
            ActionInstance card,
            HandSelectionSpec spec,
            List<ActionInstance> candidates)
        {
            var context = new HandSelectionContext
            {
                Card = card,
                Spec = spec,
                Candidates = candidates,
                TargetAlreadyChosen = false,
                WaitingForTarget = false
            };
            bool needsTargetAfterSelection = GetDragMode(card) != DragMode.Self;
            var data = new HandSelectionViewData
            {
                SourceCard = card,
                Spec = spec,
                Candidates = candidates,
                SelectedInstanceIds = null,
                ConfirmLabel = needsTargetAfterSelection ? "确认选牌并选择目标" : "确认并打出"
            };
            OpenSelectionPanel(context, data);
        }

        private bool TryOpenTargetFirstSelection(
            ActionInstance card,
            ActionInstance handTarget,
            ActionPlayRequest request)
        {
            HandSelectionSpec spec = HandSelectionSpec.Analyze(card.Definition);
            if (spec == null || spec.NeedsSelectionForRangeFormula ||
                _handSelectionPanel == null)
            {
                return false;
            }

            List<ActionInstance> candidates = BuildHandSelectionCandidates(card, spec);
            if (candidates.Count < spec.MinimumCount)
            {
                _hud.ShowToast("可选手牌不足，无法打出「" + card.Definition.Name + "」。");
                return true;
            }
            if (candidates.Count == 0)
            {
                return false;
            }

            var preselected = new List<int>();
            if (handTarget != null && ContainsCandidate(candidates, handTarget.InstanceId))
            {
                preselected.Add(handTarget.InstanceId);
            }

            // The existing hand-target shortcut pre-fills SelectedCardIds. The selector takes over
            // that choice, so only the target fields remain in the pending request.
            request.SelectedCardIds.Clear();

            var context = new HandSelectionContext
            {
                Card = card,
                Spec = spec,
                Candidates = candidates,
                TargetRequest = request,
                TargetAlreadyChosen = true,
                WaitingForTarget = false
            };
            var data = new HandSelectionViewData
            {
                SourceCard = card,
                Spec = spec,
                Candidates = candidates,
                SelectedInstanceIds = preselected,
                ConfirmLabel = "确认并打出"
            };
            OpenSelectionPanel(context, data);
            return true;
        }

        private void OpenSelectionPanel(HandSelectionContext context, HandSelectionViewData data)
        {
            _handSelection = context;
            _hoveringHandCard = false;
            _hoveredCardView = null;
            _tooltipKey = string.Empty;
            if (_hud != null)
            {
                _hud.HideTooltip();
                _hud.HideAim();
            }
            _handSelectionPanel.ShowSelector(data, OnHandSelectionConfirmed, CancelHandSelection);
        }

        private bool TryOpenPendingDiscardSelection()
        {
            if (_engine == null || _handSelectionPanel == null ||
                !_engine.HasPendingDiscard || _handSelection != null)
            {
                return false;
            }
            int count = _engine.PendingDiscardCount;
            var candidates = new List<ActionInstance>();
            IReadOnlyList<ActionInstance> hand = _engine.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i] != null && hand[i].Definition != null)
                {
                    candidates.Add(hand[i]);
                }
            }
            if (candidates.Count < count)
            {
                return false;
            }
            HandSelectionSpec spec = HandSelectionSpec.ForDeferredDiscard(count);
            ActionInstance source = _engine.PendingDiscardSource;
            var context = new HandSelectionContext
            {
                Card = source,
                Spec = spec,
                Candidates = candidates,
                PendingDiscard = true,
                TargetAlreadyChosen = false,
                WaitingForTarget = false
            };
            var data = new HandSelectionViewData
            {
                SourceCard = source,
                Spec = spec,
                Candidates = candidates,
                ConfirmLabel = "确认丢弃"
            };
            OpenSelectionPanel(context, data);
            return true;
        }

        private IReadOnlyList<int> GetPendingTargetSelectionIds(ActionInstance card)
        {
            if (_handSelection != null &&
                _handSelection.WaitingForTarget &&
                _handSelection.Card == card)
            {
                return _handSelection.SelectedCardIds;
            }
            return null;
        }

        /// <summary>
        /// Called immediately before PlayCard. Returns true when the drag was intercepted by the
        /// target-first selector (so the card must not be submitted yet).
        /// </summary>
        private bool TryHandleHandSelectionAtDrop(
            ActionInstance card,
            ActionInstance handTarget,
            ActionPlayRequest request)
        {
            if (_handSelection != null)
            {
                if (_handSelection.WaitingForTarget && _handSelection.Card == card)
                {
                    request.SelectedCardIds.Clear();
                    for (int i = 0; i < _handSelection.SelectedCardIds.Count; i++)
                    {
                        request.SelectedCardIds.Add(_handSelection.SelectedCardIds[i]);
                    }
                    _handSelection = null;
                    if (_handSelectionPanel != null)
                    {
                        _handSelectionPanel.Hide();
                    }
                    return false;
                }

                _hud.ShowToast("请先完成当前的手牌选择。");
                return true;
            }

            return TryOpenTargetFirstSelection(card, handTarget, request);
        }

        private void OnHandSelectionConfirmed(IReadOnlyList<int> selectedIds)
        {
            HandSelectionContext context = _handSelection;
            if (context == null || _handSelectionPanel == null)
            {
                return;
            }
            if (!ValidateHandSelection(context, selectedIds))
            {
                _hud.ShowToast("选牌结果已失效，请重新选择。");
                return;
            }

            if (context.PendingDiscard)
            {
                try
                {
                    _engine.ResolvePendingDiscard(selectedIds);
                }
                catch (BattleRuleException exception)
                {
                    _hud.ShowToast("无法丢弃：" + exception.Message, 3f);
                    return;
                }
                _handSelection = null;
                _handSelectionPanel.Hide();
                _dirty = true;
                return;
            }

            if (context.TargetAlreadyChosen)
            {
                ActionPlayRequest request = context.TargetRequest;
                request.SelectedCardIds.Clear();
                for (int i = 0; i < selectedIds.Count; i++)
                {
                    request.SelectedCardIds.Add(selectedIds[i]);
                }
                ActionInstance card = context.Card;
                _handSelection = null;
                _handSelectionPanel.Hide();
                PlayCardWithRequest(card, request);
                return;
            }

            context.SelectedCardIds.Clear();
            for (int i = 0; i < selectedIds.Count; i++)
            {
                context.SelectedCardIds.Add(selectedIds[i]);
            }

            if (GetDragMode(context.Card) != DragMode.Self)
            {
                context.WaitingForTarget = true;
                _handSelectionPanel.ShowTargetPrompt(
                    BuildSelectionTargetPrompt(context),
                    CancelHandSelection);
                return;
            }

            var selfRequest = new ActionPlayRequest();
            for (int i = 0; i < selectedIds.Count; i++)
            {
                selfRequest.SelectedCardIds.Add(selectedIds[i]);
            }
            ActionInstance selfCard = context.Card;
            _handSelection = null;
            _handSelectionPanel.Hide();
            PlayCardWithRequest(selfCard, selfRequest);
        }

        private bool ValidateHandSelection(HandSelectionContext context, IReadOnlyList<int> selectedIds)
        {
            if (context == null || selectedIds == null)
            {
                return false;
            }
            if (selectedIds.Count < context.Spec.MinimumCount ||
                (context.Spec.MaximumCount >= 0 && selectedIds.Count > context.Spec.MaximumCount))
            {
                return false;
            }

            var seen = new HashSet<int>();
            for (int i = 0; i < selectedIds.Count; i++)
            {
                int instanceId = selectedIds[i];
                if (!seen.Add(instanceId) || !ContainsCandidate(context.Candidates, instanceId))
                {
                    return false;
                }
                ActionInstance card;
                if (_engine == null || !_engine.Cards.TryGetCard(instanceId, out card) ||
                    card == null || card.Zone != CardZone.Hand)
                {
                    return false;
                }
            }
            return true;
        }

        private string BuildSelectionTargetPrompt(HandSelectionContext context)
        {
            DragMode mode = GetDragMode(context.Card);
            string target;
            if (mode == DragMode.SingleEnemy)
            {
                target = "敌人";
            }
            else if (mode == DragMode.Cell)
            {
                target = "目标格";
            }
            else if (mode == DragMode.Move)
            {
                target = "移动路径";
            }
            else
            {
                target = "目标";
            }

            string cardName = context.Card != null && context.Card.Definition != null
                ? context.Card.Definition.Name
                : "行动";
            return "已选 " + context.SelectedCardIds.Count + " 张：拖拽「" + cardName +
                   "」选择" + target;
        }

        private void CancelHandSelection()
        {
            if (_handSelectionPanel != null)
            {
                _handSelectionPanel.Hide();
            }
            _handSelection = null;
            if (_draggingHandCard)
            {
                CancelCardDrag();
            }
            if (_hud != null)
            {
                _hud.HideTooltip();
                _hud.HideAim();
            }
            _dirty = true;
        }

        private void PlayCardWithRequest(ActionInstance card, ActionPlayRequest request)
        {
            if (_engine == null || card == null)
            {
                return;
            }
            try
            {
                _engine.PlayCard(card.InstanceId, request);
                _dirty = true;
            }
            catch (BattleRuleException exception)
            {
                _hud.ShowToast("无法打出「" + card.Definition.Name + "」：" + exception.Message, 3.2f);
                _logLines.Add("[UI] " + exception.Message);
                TrimLog();
                _hud.SetLogEntries(_logLines);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                _hud.ShowToast("打出行动时出现异常，详情见 Console。", 3f);
            }
        }
    }
}
