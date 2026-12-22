using System;
using System.Collections.Generic;
using UnityEngine;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.Run;

namespace Unfreeze.Eternity.BattleUI
{
    public sealed partial class BattleUiController
    {
        private BattlePausePanel _pausePanel;
        private BattleDeckPanel _deckPanel;
        private BattleRewardPanel _rewardPanel;
        private RewardOffer _pendingRewardOffer;
        private int _pendingRewardLevelIndex = 1;

        private void SetupLifecyclePanels()
        {
            if (_hud == null)
            {
                return;
            }
            _pausePanel = BattlePausePanel.Create(_hud.CanvasRect, this);
            _deckPanel = BattleDeckPanel.Create(_hud.CanvasRect, this);
            _rewardPanel = BattleRewardPanel.Create(_hud.CanvasRect);
        }

        /// <summary>
        /// Battle scenes are also opened directly for testing, without the start-screen flow.
        /// Ensure a test run exists so the reward and deck views always have run data.
        /// </summary>
        private void EnsureLifecycleRun()
        {
            RunSession.EnsureTestRun();
        }

        private bool IsLifecycleModalOpen()
        {
            return (_pausePanel != null && _pausePanel.IsOpen) ||
                   (_deckPanel != null && _deckPanel.IsOpen) ||
                   (_rewardPanel != null && _rewardPanel.IsOpen) ||
                   IsPileModalOpen();
        }

        private void HandleLifecycleModalInput()
        {
            if (!Input.GetKeyDown(KeyCode.Escape))
            {
                return;
            }
            if (IsPileModalOpen())
            {
                ClosePileView();
                return;
            }
            if (_deckPanel != null && _deckPanel.IsOpen)
            {
                CloseDeckView();
                return;
            }
            if (_pausePanel != null && _pausePanel.IsOpen)
            {
                ResumePauseMenu();
            }
        }

        internal void OpenPauseMenu()
        {
            if (_engine == null || _engine.IsBattleEnded || _pausePanel == null)
            {
                return;
            }
            if (IsHandSelectionActive())
            {
                _hud.ShowToast("请先完成或取消当前的手牌选择。");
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
            _pausePanel.Show();
        }

        internal void ResumePauseMenu()
        {
            if (_pausePanel != null)
            {
                _pausePanel.Hide();
            }
        }

        internal void OpenDeckView()
        {
            if (_engine == null || _deckPanel == null)
            {
                return;
            }
            if (IsHandSelectionActive())
            {
                _hud.ShowToast("请先完成或取消当前的手牌选择。");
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
            ShowDeckView();
        }

        private void ShowDeckView()
        {
            if (_deckPanel == null)
            {
                return;
            }
            int total;
            IReadOnlyList<DeckCardEntry> entries = BuildDeckEntries(out total);
            _deckPanel.Show(entries, "共 " + total + " 张");
        }

        internal void CloseDeckView()
        {
            if (_deckPanel != null)
            {
                _deckPanel.Hide();
            }
        }

        internal void RefreshDeckView()
        {
            if (_engine == null || _deckPanel == null || !_deckPanel.IsOpen)
            {
                return;
            }
            ShowDeckView();
        }

        internal void ReturnToLevelSelect()
        {
            if (_pausePanel != null)
            {
                _pausePanel.Hide();
            }
            if (_deckPanel != null)
            {
                _deckPanel.Hide();
            }
            ClosePileView();
            LifecycleSceneNavigator.LoadLevelSelect();
        }

        /// <summary>
        /// The deck button shows the run-level deck from the run package, not the battle engine's
        /// current card instances. Temporary cards generated during this battle are not part of it.
        /// </summary>
        private IReadOnlyList<DeckCardEntry> BuildDeckEntries(out int total)
        {
            var entries = new List<DeckCardEntry>();
            total = 0;
            RunDeck deck = RunSession.Deck;
            if (deck == null)
            {
                return entries;
            }

            IReadOnlyList<RunDeckCount> counts = deck.GetCounts();
            for (int i = 0; i < counts.Count; i++)
            {
                RuntimeActionInfo info;
                if (!ActionCatalog.TryGetInfo(counts[i].ActionId, out info) || info == null)
                {
                    continue;
                }
                entries.Add(new DeckCardEntry { Info = info, Count = counts[i].Count });
            }
            total = deck.Count;
            return entries;
        }

        private void RestorePendingRewardIfAny()
        {
            RunState run = RunSession.Current;
            if (run == null || run.PendingReward == null)
            {
                return;
            }
            ShowPendingReward(run);
        }

        private bool ShowPendingReward(RunState run)
        {
            if (_rewardPanel == null || run == null || run.PendingReward == null)
            {
                return false;
            }
            if (_rewardPanel.IsOpen)
            {
                return true;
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
            if (_pausePanel != null)
            {
                _pausePanel.Hide();
            }
            if (_deckPanel != null)
            {
                _deckPanel.Hide();
            }
            if (_pilePanel != null)
            {
                _pilePanel.Hide();
            }

            _pendingRewardOffer = run.PendingReward;
            _pendingRewardLevelIndex = LifecycleRunState.CurrentLevelIndex;
            _rewardPanel.Show(
                _pendingRewardOffer,
                BuildRewardSubtitle(_pendingRewardLevelIndex),
                OnRewardConfirmed);
            return true;
        }

        private static string BuildRewardSubtitle(int levelIndex)
        {
            int clamped = levelIndex;
            if (clamped < 1 || clamped > LifecycleRunState.LevelCount)
            {
                clamped = 1;
            }
            return "第 " + clamped + " 关  ·  战斗奖励";
        }

        private void HandleBattleEnded()
        {
            if (_handSelection != null)
            {
                CancelHandSelection();
            }
            if (_pilePanel != null)
            {
                _pilePanel.Hide();
            }
            if (_resultShown)
            {
                return;
            }
            _resultShown = true;

            if (_engine.Outcome == BattleOutcome.PlayerVictory && _rewardPanel != null)
            {
                if (_rewardPanel.IsOpen)
                {
                    return;
                }

                RunState run = RunSession.Current;
                if (run != null)
                {
                    if (run.PendingReward == null)
                    {
                        try
                        {
                            run.OpenStageClearReward();
                        }
                        catch (Exception exception)
                        {
                            Debug.LogError(
                                "[LifecycleUI] Could not open stage-clear reward: " + exception.Message,
                                this);
                        }
                    }

                    if (run.PendingReward != null && ShowPendingReward(run))
                    {
                        return;
                    }
                }
            }

            _hud.ShowResult(_engine.Outcome, _engine.TurnNumber);
        }

        private bool OnRewardConfirmed(int optionIndex)
        {
            RunState run = RunSession.Current;
            if (run == null || _pendingRewardOffer == null ||
                !object.ReferenceEquals(run.PendingReward, _pendingRewardOffer) ||
                _rewardPanel == null)
            {
                Debug.LogWarning("[LifecycleUI] The displayed reward is no longer the active pending reward.");
                return false;
            }

            RewardOption chosen;
            if (!run.TryClaimReward(optionIndex, out chosen))
            {
                Debug.LogWarning("[LifecycleUI] Reward option " + optionIndex + " could not be claimed.");
                return false;
            }

            int completedLevel = _pendingRewardLevelIndex;
            _pendingRewardOffer = null;
            LifecycleRunState.CompleteLevel(completedLevel);
            _rewardPanel.Hide();
            LifecycleSceneNavigator.LoadLevelSelect();
            return true;
        }
    }
}
