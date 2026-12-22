using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Battle.Unity;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>
    /// Battle-only UI prototype. It reads <see cref="BattleHost.Engine"/>, never creates
    /// characters/cards/enemies itself, and expects content and battle setup to be supplied by
    /// the battle/flow/content sessions.
    /// </summary>
    public sealed partial class BattleUiController : MonoBehaviour
    {
        private const float HandCardHeight = 246f;
        private const float HandAreaWidth = 1400f;

        private enum DragMode
        {
            None,
            Self,
            SingleEnemy,
            Cell,
            Move,
            Unsupported
        }

        private sealed class PopupEntry
        {
            public string Text;
            public Vector3 WorldPosition;
            public Color Color;
        }

        private sealed class ThreatGroup
        {
            public int SourceUnitId;
            public int SourceCellId;
            public string SourceName;
            public DamageType DamageType;
            public double TotalValue;
            public int Segments;
        }

        private BattleHost _host;
        private BattleEngine _engine;
        private CounterModule _counter;
        private BattleSceneOverlay _overlay;
        private BattleHud _hud;
        private Camera _camera;
        private BattleUnit _player;

        private readonly List<string> _logLines = new List<string>();
        private readonly List<PopupEntry> _popupQueue = new List<PopupEntry>();
        private readonly List<CardView> _handViews = new List<CardView>();
        private readonly List<EnemyIntentPreview> _intentPreviews = new List<EnemyIntentPreview>();
        private readonly Dictionary<int, List<IntentThreatHit>> _threatByCell =
            new Dictionary<int, List<IntentThreatHit>>();

        private float _popupTimer;
        private int _presentationSpeed = 1;
        private bool _dirty;
        private bool _resultShown;
        private bool _setupComplete;
        private bool _hoveringHandCard;
        private bool _draggingHandCard;
        private CardView _hoveredCardView;

        private CardView _dragView;
        private ActionInstance _dragCard;
        private DragMode _dragMode = DragMode.None;
        private HashSet<int> _dragValidCells = new HashSet<int>();
        private List<int> _dragMovePath = new List<int>();
        private int _dragHoverCellId;
        private bool _dragHoverValid;
        private Vector2 _aimStartScreen;
        private BattleUnit _dragHoverEnemy;
        private ActionInstance _dragHoverHandCard;

        private string _tooltipKey = string.Empty;
        private int _anchorRevision = -1;

        internal BattleEngine Engine
        {
            get { return _engine; }
        }

        internal CounterModule CounterModule
        {
            get { return _counter; }
        }

        private IEnumerator Start()
        {
            _host = FindObjectOfType<BattleHost>();
            if (_host == null)
            {
                yield break;
            }
            float waited = 0f;
            while (_host.Engine == null && waited < 5f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            _engine = _host.Engine;
            if (_engine == null)
            {
                Debug.LogError("[BattleUI] BattleHost.Engine is null; cannot build battle UI.");
                yield break;
            }
            _counter = _engine.GetModule<CounterModule>();
            _player = _engine.Player;

            _camera = Camera.main;
            SetupOverlay();
            SetupHud();
            SetupPileUi();
            SetupLifecyclePanels();
            SetupHandSelectionUi();
            EnsureLifecycleRun();
            SeedLog();
            _engine.Events.Published += OnBattleEvent;
            _setupComplete = true;
            RefreshAll();
            RestorePendingRewardIfAny();
        }

        private void OnDestroy()
        {
            if (_engine != null)
            {
                _engine.Events.Published -= OnBattleEvent;
            }
        }

        private void SetupOverlay()
        {
            // The 3D battlefield, unit prefabs and camera belong to the scene/lifecycle session.
            // UI only draws transient hint markers, lines and intent icons over scene cells.
            var overlayGo = new GameObject("Battle Scene Hints");
            overlayGo.transform.SetParent(transform, false);
            _overlay = overlayGo.AddComponent<BattleSceneOverlay>();
            _overlay.Initialize(_engine, _camera);
            _anchorRevision = _overlay.AnchorRevision;
        }

        private void SetupHud()
        {
            var hudGo = new GameObject("Battle UI Canvas", typeof(RectTransform));
            hudGo.layer = 5;
            hudGo.transform.SetParent(transform, false);
            _hud = hudGo.AddComponent<BattleHud>();
            _hud.Initialize(this);
        }

        private void SeedLog()
        {
            _logLines.Clear();
            IReadOnlyList<BattleEvent> events = _engine.Events.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == BattleEventType.CardCreated)
                {
                    continue;
                }
                _logLines.Add(FormatLogLine(events[i]));
            }
            TrimLog();
            _hud.SetLogEntries(_logLines);
        }

        private void Update()
        {
            UpdatePopups();
            if (!_setupComplete)
            {
                return;
            }

            if (DeckConsoleOverlay.IsOpen)
            {
                if (_draggingHandCard)
                {
                    CancelCardDrag();
                }
                return;
            }

            if (IsLifecycleModalOpen())
            {
                HandleLifecycleModalInput();
                return;
            }

            if (_overlay != null && _overlay.AnchorRevision != _anchorRevision)
            {
                _anchorRevision = _overlay.AnchorRevision;
                _dirty = true;
            }

            if (_draggingHandCard)
            {
                if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
                {
                    CancelCardDrag();
                }
                return;
            }

            if (_dirty)
            {
                RefreshAll();
            }

            if (!_engine.IsBattleEnded)
            {
                UpdateMapHover();
            }
        }

        private void OnBattleEvent(BattleEvent battleEvent)
        {
            if (battleEvent.Type != BattleEventType.CardCreated)
            {
                _logLines.Add(FormatLogLine(battleEvent));
                TrimLog();
                _hud.SetLogEntries(_logLines);
            }
            QueueEventPopup(battleEvent);
            _dirty = true;
        }

        private void TrimLog()
        {
            while (_logLines.Count > 160)
            {
                _logLines.RemoveAt(0);
            }
        }

        private static string FormatLogLine(BattleEvent evt)
        {
            string type = LogTypeLabel(evt.Type);
            string message = string.IsNullOrEmpty(evt.Message) ? evt.Type.ToString() : evt.Message;
            return "T" + evt.Turn + " [" + type + "] " + message;
        }

        private static string LogTypeLabel(BattleEventType type)
        {
            switch (type)
            {
                case BattleEventType.BattleStarted:
                    return "开战";
                case BattleEventType.BattleEnded:
                    return "结束";
                case BattleEventType.TurnStarted:
                    return "回合";
                case BattleEventType.TimeRulerChanged:
                case BattleEventType.TimeRulerReset:
                    return "时尺";
                case BattleEventType.CardDrawn:
                    return "抽牌";
                case BattleEventType.CardPlayed:
                    return "出牌";
                case BattleEventType.CardResolved:
                    return "结算";
                case BattleEventType.CardDiscarded:
                    return "弃牌";
                case BattleEventType.CardExhausted:
                    return "消耗";
                case BattleEventType.CardAttached:
                    return "附着";
                case BattleEventType.CardGenerated:
                    return "生成";
                case BattleEventType.UnitMoved:
                    return "移动";
                case BattleEventType.UnitSpawned:
                    return "单位";
                case BattleEventType.UnitDied:
                    return "阵亡";
                case BattleEventType.EnemyAttack:
                    return "敌方攻击";
                case BattleEventType.EnemyIntentLocked:
                    return "意图";
                case BattleEventType.Damage:
                    return "伤害";
                case BattleEventType.StatusAdded:
                case BattleEventType.StatusRemoved:
                    return "状态";
                case BattleEventType.ModuleEvent:
                    return "模块";
                default:
                    return type.ToString();
            }
        }

        private void QueueEventPopup(BattleEvent evt)
        {
            if (evt.Type == BattleEventType.Damage)
            {
                if (evt.Tag == "intercepted")
                {
                    AddPopup(evt.UnitId, "逆构拦截", UiPalette.Purple);
                    return;
                }
                int shieldDamage = ParseDamage(evt.Message, "shield -(\\d+)");
                int bodyDamage = ParseDamage(evt.Message, "body -(\\d+)");
                if (shieldDamage <= 0 && bodyDamage <= 0)
                {
                    return;
                }
                string text;
                Color color;
                if (shieldDamage > 0 && bodyDamage > 0)
                {
                    text = "盾 -" + shieldDamage + "  HP -" + bodyDamage;
                    color = UiPalette.Red;
                }
                else if (shieldDamage > 0)
                {
                    text = "盾 -" + shieldDamage;
                    color = UiPalette.Cyan;
                }
                else
                {
                    bool emp = evt.Message != null && evt.Message.IndexOf("Emp", StringComparison.OrdinalIgnoreCase) >= 0;
                    text = (emp ? "EMP -" : "HP -") + bodyDamage;
                    color = UiPalette.Red;
                }
                AddPopup(evt.UnitId, text, color);
                return;
            }

            if (evt.Type == BattleEventType.ModuleEvent)
            {
                if (evt.Tag == "enemy_shield")
                {
                    AddPopup(evt.UnitId, "护盾 +" + evt.Amount, UiPalette.Cyan);
                }
                else if (evt.Tag == "enemy_attack_damage_bonus")
                {
                    AddPopup(evt.UnitId, "攻击 +" + evt.Amount, UiPalette.Amber);
                }
                return;
            }

            if (evt.Type == BattleEventType.UnitDied)
            {
                AddPopup(evt.UnitId, "阵亡", UiPalette.Amber);
            }
        }

        private static int ParseDamage(string message, string pattern)
        {
            if (string.IsNullOrEmpty(message))
            {
                return 0;
            }
            Match match = Regex.Match(message, pattern);
            int value;
            return match.Success && int.TryParse(match.Groups[1].Value, out value) ? value : 0;
        }

        private void AddPopup(int unitId, string text, Color color)
        {
            BattleUnit unit;
            if (!_engine.TryGetUnit(unitId, out unit) || unit == null || unit.CellId <= 0)
            {
                return;
            }
            Vector3 worldPosition;
            if (!_overlay.TryGetCellHeadPosition(unit.CellId, out worldPosition))
            {
                return;
            }
            _popupQueue.Add(new PopupEntry
            {
                Text = text,
                WorldPosition = worldPosition,
                Color = color
            });
        }

        private void UpdatePopups()
        {
            if (_popupQueue.Count == 0 || _hud == null || _camera == null)
            {
                return;
            }
            _popupTimer -= Time.unscaledDeltaTime;
            if (_popupTimer > 0f)
            {
                return;
            }
            PopupEntry entry = _popupQueue[0];
            _popupQueue.RemoveAt(0);
            Vector3 screen = _camera.WorldToScreenPoint(entry.WorldPosition);
            if (screen.z > 0f)
            {
                _hud.SpawnFloatingText(entry.Text, new Vector2(screen.x, screen.y), entry.Color);
            }
            _popupTimer = 0.12f / Mathf.Max(1, _presentationSpeed);
        }

        private void RefreshAll()
        {
            if (_engine == null || _hud == null || _overlay == null)
            {
                return;
            }
            _player = _engine.Player;
            _hud.SetTimeRuler(_engine.TimeRuler.Current);
            _hud.SetTurnAndPhase(_engine.TurnNumber, _engine.Phase);
            _hud.SetHeroHeader("当前主角（占位）");
            if (_player != null)
            {
                _hud.SetHero(_player.Name, _player.Hp, _player.MaxHp, BuildHeroDetails(_player));
            }
            else
            {
                _hud.SetHero("—", 0, 0, "尚无主角单位");
            }
            _hud.SetPiles(
                _engine.Cards.DrawPile.Count,
                _engine.Cards.DiscardPile.Count,
                _engine.Cards.ExhaustPile.Count);
            _hud.SetEndTurnInteractable(_engine.Phase == BattlePhase.PlayerTurn && !_engine.IsBattleEnded);

            RefreshWorldState();
            RebuildHand();

            if (_engine.HasPendingDiscard && _handSelection == null)
            {
                TryOpenPendingDiscardSelection();
            }

            if (_engine.IsBattleEnded)
            {
                HandleBattleEnded();
            }
            _dirty = false;
            _tooltipKey = string.Empty;
        }

        private string BuildHeroDetails(BattleUnit player)
        {
            var builder = new StringBuilder();
            builder.Append("护盾：").Append(player.Shield).Append("    速度：").Append(player.Speed).AppendLine();
            builder.Append("状态：").Append(BuildStatusSummary(player));
            builder.AppendLine();
            if (_counter != null)
            {
                builder.Append("准备区 ").Append(_counter.PreparedCards.Count).Append("/").Append(_counter.Capacity);
                if (_counter.PreparedCards.Count > 0)
                {
                    builder.Append("：");
                    for (int i = 0; i < _counter.PreparedCards.Count; i++)
                    {
                        if (i > 0)
                        {
                            builder.Append("、");
                        }
                        builder.Append(_counter.PreparedCards[i].Definition.Name);
                    }
                }
                builder.AppendLine();
            }
            else
            {
                builder.AppendLine("准备区：—");
            }
            builder.Append("武备：");
            IReadOnlyList<ActionInstance> attached = _engine.Cards.Attached;
            if (attached.Count == 0)
            {
                builder.Append("无");
            }
            else
            {
                for (int i = 0; i < attached.Count; i++)
                {
                    if (i > 0)
                    {
                        builder.Append("、");
                    }
                    builder.Append(attached[i].Definition.Name);
                }
            }
            return builder.ToString();
        }

        private static string BuildStatusSummary(BattleUnit unit)
        {
            if (unit == null || unit.Statuses.Count == 0)
            {
                return "无";
            }
            var parts = new List<string>();
            for (int i = 0; i < unit.Statuses.Count; i++)
            {
                StatusInstance status = unit.Statuses[i];
                string label = CardInfoFormatter.StatusLabel(status.StatusId);
                if (!status.IsPermanent)
                {
                    label += " " + status.RemainingRounds;
                }
                if (status.Stacks > 1)
                {
                    label += "×" + status.Stacks;
                }
                parts.Add(label);
            }
            return string.Join("、", parts.ToArray());
        }

        private void RefreshWorldState()
        {
            _intentPreviews.Clear();
            _intentPreviews.AddRange(IntentPreviewBuilder.Build(_engine));
            _overlay.SetIntentIndicators(_intentPreviews);
            _overlay.SetIntentMoves(_intentPreviews);

            _threatByCell.Clear();
            var threatCells = new HashSet<int>();
            for (int i = 0; i < _intentPreviews.Count; i++)
            {
                EnemyIntentPreview preview = _intentPreviews[i];
                for (int hitIndex = 0; hitIndex < preview.Hits.Count; hitIndex++)
                {
                    IntentThreatHit hit = preview.Hits[hitIndex];
                    threatCells.Add(hit.CellId);
                    List<IntentThreatHit> list;
                    if (!_threatByCell.TryGetValue(hit.CellId, out list))
                    {
                        list = new List<IntentThreatHit>();
                        _threatByCell.Add(hit.CellId, list);
                    }
                    list.Add(hit);
                }
            }
            _overlay.SetOverlayCells("threat", threatCells, new Color(1f, 0.19f, 0.2f, 0.44f), 0.035f, 0.9f);
            _overlay.ClearOverlay("actionRange");
            _overlay.ClearOverlay("areaPreview");
            _overlay.ClearOverlay("path");
            _overlay.ClearOverlay("destination");
            _overlay.ClearOverlay("hover");
            _overlay.SetHoverLines(null);
        }

        private void RebuildHand()
        {
            for (int i = 0; i < _handViews.Count; i++)
            {
                if (_handViews[i] != null)
                {
                    _handViews[i].gameObject.SetActive(false);
                    Destroy(_handViews[i].gameObject);
                }
            }
            _handViews.Clear();

            IReadOnlyList<ActionInstance> hand = _engine.Cards.Hand;
            int count = hand.Count;
            if (count == 0)
            {
                return;
            }
            float spacing = count > 7 ? 6f : 10f;
            float width = Mathf.Min(196f, (HandAreaWidth - spacing * (count - 1)) / count);
            width = Mathf.Max(84f, width);
            float total = width * count + spacing * (count - 1);
            float x = -total * 0.5f + width * 0.5f;
            float y = HandCardHeight * 0.5f;
            for (int i = 0; i < count; i++)
            {
                ActionInstance card = hand[i];
                string reason = GetPlayBlockReason(card);
                CardView view = CardView.Create(this, card, reason == null, _hud.HandRoot);
                view.SetCardSize(width, HandCardHeight);
                view.SetHome(new Vector2(x, y));
                _handViews.Add(view);
                x += width + spacing;
            }
        }

        private string GetPlayBlockReason(ActionInstance card)
        {
            if (_engine == null)
            {
                return "战斗尚未开始";
            }
            if (_engine.IsBattleEnded)
            {
                return "战斗已结束";
            }
            if (_engine.Phase != BattlePhase.PlayerTurn)
            {
                return "现在不是玩家回合";
            }
            DragMode mode = GetDragMode(card);
            if (mode == DragMode.Unsupported)
            {
                return "该牌的顺序操作需要卡牌交互字段支持";
            }
            string restrictionFailure = _engine.GetPlayRestrictionFailure(card);
            if (restrictionFailure != null)
            {
                if (card.Definition.PlayRestriction == PlayRestrictionKind.DrawPileEmpty)
                {
                    return "抽牌堆必须为空";
                }
                return "不满足打出条件";
            }
            string selectionFailure = GetHandSelectionBlockReason(card);
            if (selectionFailure != null)
            {
                return selectionFailure;
            }
            if (!CardInfoFormatter.CanAfford(_engine, card))
            {
                return "时尺不足";
            }
            return null;
        }

        private DragMode GetDragMode(ActionInstance card)
        {
            if (card == null)
            {
                return DragMode.Unsupported;
            }
            ActionDefinition definition = card.Definition;
            if (ActionEffectQueries.HasMovementEffect(definition))
            {
                if (definition.TargetMode == TargetMode.Self)
                {
                    // A marked movement card records its path at preparation and executes it when
                    // the enemy attack triggers the counter; choosing the path now does not move yet.
                    return DragMode.Move;
                }
                return CardInfoFormatter.IsMarked(card, _counter)
                    ? DragMode.Self
                    : DragMode.Unsupported;
            }
            if (CardInfoFormatter.IsMarked(card, _counter))
            {
                return DragMode.Self;
            }
            switch (definition.TargetMode)
            {
                case TargetMode.Self:
                    return DragMode.Self;
                case TargetMode.SingleEnemy:
                    return DragMode.SingleEnemy;
                case TargetMode.Cell:
                    return DragMode.Cell;
                default:
                    return DragMode.Unsupported;
            }
        }

        internal void CardHovered(CardView view)
        {
            if (_dragView != null || view == null)
            {
                return;
            }
            _hoveringHandCard = true;
            _hoveredCardView = view;
            string reason = GetPlayBlockReason(view.Card);
            string body = CardInfoFormatter.FullTooltip(_engine, view.Card, _counter);
            if (reason != null)
            {
                body += "\n当前无法打出：" + reason;
            }
            var references = CardInfoFormatter.GetReferencedCards(view.Card.Definition);
            _hud.ShowTooltip(view.Card.Definition.Name, body, references);
            _tooltipKey = string.Empty;
        }

        internal void CardUnhovered(CardView view)
        {
            if (_dragView == null && _hoveredCardView == view)
            {
                _hoveringHandCard = false;
                _hoveredCardView = null;
                _hud.HideTooltip();
            }
        }

        internal void CardUnplayable(CardView view)
        {
            string reason = GetPlayBlockReason(view.Card);
            _hud.ShowToast("无法打出「" + view.Card.Definition.Name + "」：" + (reason ?? "当前不可用"));
        }

        internal void BeginCardDrag(CardView view, PointerEventData eventData)
        {
            if (_engine == null)
            {
                view.CancelDrag();
                return;
            }
            string reason = GetPlayBlockReason(view.Card);
            if (reason != null)
            {
                _hud.ShowToast("无法打出「" + view.Card.Definition.Name + "」：" + reason);
                view.CancelDrag();
                return;
            }

            if (TryInterceptHandSelectionDrag(view))
            {
                return;
            }

            _dragView = view;
            _dragCard = view.Card;
            _dragMode = GetDragMode(view.Card);
            _dragValidCells = BuildValidCells(
                view.Card,
                _dragMode,
                GetPendingTargetSelectionIds(view.Card));
            _dragMovePath = new List<int>();
            _dragHoverCellId = 0;
            _dragHoverValid = false;
            _dragHoverEnemy = null;
            _dragHoverHandCard = null;

            Vector3 cardTopWorld = view.Rect.TransformPoint(
                new Vector3(0f, view.Rect.rect.height * 0.5f, 0f));
            _aimStartScreen = RectTransformUtility.WorldToScreenPoint(null, cardTopWorld);

            _hoveringHandCard = false;
            _hoveredCardView = null;
            _tooltipKey = string.Empty;
            _hud.HideTooltip();
            _overlay.ClearOverlay("actionRange");
            _overlay.SetOverlayCells("actionRange", _dragValidCells,
                new Color(0.33f, 0.78f, 0.9f, 0.28f), 0.055f, 0.92f);
            _overlay.ClearOverlay("areaPreview");
            _overlay.ClearOverlay("path");
            _overlay.ClearOverlay("destination");
            _overlay.ClearOverlay("hover");
            _overlay.SetHoverLines(null);
            _hud.SetAim(_aimStartScreen, false);
            _draggingHandCard = true;
            UpdateCardDrag(view, eventData);
        }

        private HashSet<int> BuildValidCells(
            ActionInstance card,
            DragMode mode,
            IReadOnlyList<int> selectedCardIds)
        {
            var cells = new HashSet<int>();
            if (_player == null)
            {
                return cells;
            }
            if (mode == DragMode.Self)
            {
                cells.Add(_player.CellId);
                return cells;
            }
            if (mode == DragMode.SingleEnemy || mode == DragMode.Cell)
            {
                HexCell actorCell = _engine.Map.GetCell(_player.CellId);
                IReadOnlyList<HexCell> planeCells = _engine.Map.GetCellsOnPlane(actorCell.Plane);
                bool requireOpenCell = mode == DragMode.Cell &&
                                       ActionEffectQueries.RequiresOpenTargetCell(card.Definition);
                int range = card.Definition.Range;
                if (card.Definition.RangeFormula != null)
                {
                    var rangeRequest = new ActionPlayRequest();
                    if (selectedCardIds != null)
                    {
                        for (int i = 0; i < selectedCardIds.Count; i++)
                        {
                            rangeRequest.SelectedCardIds.Add(selectedCardIds[i]);
                        }
                    }
                    range = card.Definition.ResolveRange(_engine, card, rangeRequest);
                }
                for (int i = 0; i < planeCells.Count; i++)
                {
                    HexCell cell = planeCells[i];
                    if (cell.IsPlayable &&
                        ActionTargeting.IsCenterSelectable(
                            _engine, _player, cell.Id, range, requireOpenCell))
                    {
                        cells.Add(cell.Id);
                    }
                }
                return cells;
            }
            if (mode == DragMode.Move)
            {
                int maxSteps = TotalMoveSteps(card.Definition);
                if (maxSteps <= 0)
                {
                    return cells;
                }
                var rules = new BattleTraversalRules(_engine.Board, _player, ActionEffectQueries.GetMovementTraits(card.Definition));
                ReachableResult reachable = ReachabilityQuery.GetReachable(
                    _engine.Map, _player.CellId, maxSteps, rules);
                for (int i = 0; i < reachable.CellIds.Count; i++)
                {
                    if (reachable.CellIds[i] != _player.CellId)
                    {
                        cells.Add(reachable.CellIds[i]);
                    }
                }
            }
            return cells;
        }

        private int TotalMoveSteps(ActionDefinition definition)
        {
            int steps = ActionEffectQueries.TotalMoveSteps(definition);
            return _engine != null ? _engine.GetMovementStepLimit(steps) : steps;
        }

        internal void UpdateCardDrag(CardView view, PointerEventData eventData)
        {
            if (_dragView != view || _dragCard == null)
            {
                return;
            }
            ActionInstance handTarget = FindHandCardUnderPointer(eventData.position, view);
            if (handTarget != null && _dragMode == DragMode.Self)
            {
                _dragHoverHandCard = handTarget;
                _dragHoverValid = false;
                _dragHoverCellId = 0;
                _dragHoverEnemy = null;
                _overlay.ClearOverlay("areaPreview");
                _overlay.ClearOverlay("path");
                _overlay.ClearOverlay("destination");
                _overlay.ClearOverlay("hover");
                _hud.SetAim(_aimStartScreen, true);
                HandSelectionSpec dragSelection = HandSelectionSpec.Analyze(_dragCard.Definition);
                if (dragSelection != null && !dragSelection.NeedsSelectionForRangeFormula)
                {
                    _hud.ShowTooltip("预选手牌",
                        "松开后将打开「" + _dragCard.Definition.Name + "」的手牌选择，并预选「" +
                        handTarget.Definition.Name + "」。\n右键取消。");
                }
                else
                {
                    _hud.ShowTooltip("选择手牌",
                        "将「" + handTarget.Definition.Name + "」作为「" + _dragCard.Definition.Name + "」的目标。\n松开以确认，右键取消。");
                }
                return;
            }

            _dragHoverHandCard = null;
            _hud.HideTooltip();
            if (IsPointerOverUi(eventData.position))
            {
                _dragHoverValid = false;
                _dragHoverCellId = 0;
                _dragHoverEnemy = null;
                _dragMovePath = new List<int>();
                _overlay.ClearOverlay("areaPreview");
                _overlay.ClearOverlay("path");
                _overlay.ClearOverlay("destination");
                _overlay.ClearOverlay("hover");
                _hud.SetAim(_aimStartScreen, false);
                return;
            }

            int cellId;
            if (!TryPickMapCell(eventData.position, out cellId))
            {
                _dragHoverValid = false;
                _dragHoverCellId = 0;
                _dragHoverEnemy = null;
                _dragMovePath = new List<int>();
                _overlay.ClearOverlay("areaPreview");
                _overlay.ClearOverlay("path");
                _overlay.ClearOverlay("destination");
                _overlay.ClearOverlay("hover");
                _hud.SetAim(_aimStartScreen, false);
                return;
            }

            _dragHoverCellId = cellId;
            _dragHoverEnemy = null;
            _dragMovePath = new List<int>();
            bool valid = false;
            ActionDefinition definition = _dragCard.Definition;

            if (_dragMode == DragMode.Self)
            {
                valid = _player != null && cellId == _player.CellId;
                if (valid)
                {
                    PreviewArea(definition, cellId);
                }
                else
                {
                    _overlay.ClearOverlay("areaPreview");
                }
                _overlay.ClearOverlay("path");
            }
            else if (_dragMode == DragMode.SingleEnemy)
            {
                BattleUnit occupant = _engine.Board.GetUnitAt(cellId);
                if (_dragValidCells.Contains(cellId) && occupant != null &&
                    occupant.IsAlive && occupant.Team == Team.Enemy)
                {
                    valid = true;
                    _dragHoverEnemy = occupant;
                    PreviewArea(definition, cellId);
                }
                else
                {
                    _overlay.ClearOverlay("areaPreview");
                }
                _overlay.ClearOverlay("path");
            }
            else if (_dragMode == DragMode.Cell)
            {
                valid = _dragValidCells.Contains(cellId);
                if (valid)
                {
                    PreviewArea(definition, cellId);
                }
                else
                {
                    _overlay.ClearOverlay("areaPreview");
                }
                _overlay.ClearOverlay("path");
            }
            else if (_dragMode == DragMode.Move)
            {
                valid = _dragValidCells.Contains(cellId);
                _overlay.ClearOverlay("areaPreview");
                if (valid)
                {
                    var rules = new BattleTraversalRules(_engine.Board, _player, ActionEffectQueries.GetMovementTraits(definition));
                    PathResult path = PathfindingQuery.FindPath(_engine.Map, _player.CellId, cellId, rules);
                    if (!path.Found)
                    {
                        valid = false;
                    }
                    else
                    {
                        _dragMovePath = new List<int>(path.CellIds);
                        _overlay.SetOverlayCells("path", _dragMovePath,
                            new Color(0.35f, 0.85f, 0.48f, 0.34f), 0.06f, 0.9f);
                        _overlay.SetOverlayCells("destination", new[] { cellId },
                            new Color(0.35f, 0.95f, 0.55f, 0.62f), 0.085f, 0.86f);
                    }
                }
                if (!valid)
                {
                    _overlay.ClearOverlay("path");
                    _overlay.ClearOverlay("destination");
                }
            }

            _dragHoverValid = valid;
            _hud.SetAim(_aimStartScreen, valid);
            _overlay.SetOverlayCells("hover", new[] { cellId },
                valid
                    ? new Color(0.85f, 0.95f, 1f, 0.24f)
                    : new Color(1f, 0.25f, 0.25f, 0.42f),
                0.11f, 0.86f);
        }

        private ActionInstance FindHandCardUnderPointer(Vector2 screenPosition, CardView draggedView)
        {
            for (int i = 0; i < _handViews.Count; i++)
            {
                CardView view = _handViews[i];
                if (view == null || view == draggedView)
                {
                    continue;
                }
                if (RectTransformUtility.RectangleContainsScreenPoint(view.Rect, screenPosition, null))
                {
                    return view.Card;
                }
            }
            return null;
        }

        internal void EndCardDrag(CardView view, PointerEventData eventData)
        {
            if (_dragView != view || _dragCard == null)
            {
                return;
            }
            UpdateCardDrag(view, eventData);

            ActionInstance card = _dragCard;
            DragMode mode = _dragMode;
            bool valid = _dragHoverValid;
            int cellId = _dragHoverCellId;
            ActionInstance handTarget = _dragHoverHandCard;
            BattleUnit enemyTarget = _dragHoverEnemy;
            var movePath = new List<int>(_dragMovePath);

            ClearCardDragState();

            var request = new ActionPlayRequest();
            if (handTarget != null && mode == DragMode.Self)
            {
                request.SelectedCardIds.Add(handTarget.InstanceId);
            }
            else if (!valid)
            {
                _hud.ShowToast("未选择合法目标，行动已取消。");
                return;
            }
            else
            {
                switch (mode)
                {
                    case DragMode.Self:
                        break;
                    case DragMode.SingleEnemy:
                        if (enemyTarget == null)
                        {
                            _hud.ShowToast("请将瞄准线指向合法敌人。");
                            return;
                        }
                        request.TargetUnitId = enemyTarget.Id;
                        break;
                    case DragMode.Cell:
                        request.TargetCellId = cellId;
                        break;
                    case DragMode.Move:
                        if (movePath.Count < 2)
                        {
                            _hud.ShowToast("请将移动牌瞄准可到达的地格。");
                            return;
                        }
                        for (int i = 1; i < movePath.Count; i++)
                        {
                            request.MovePath.Add(movePath[i]);
                        }
                        break;
                    default:
                        return;
                }
            }

            if (TryHandleHandSelectionAtDrop(card, handTarget, request))
            {
                return;
            }
            PlayCardWithRequest(card, request);
        }

        private void CancelCardDrag()
        {
            if (_dragView != null)
            {
                _dragView.CancelDrag();
            }
            ClearCardDragState();
        }

        private void ClearCardDragState()
        {
            _dragView = null;
            _dragCard = null;
            _dragMode = DragMode.None;
            _dragValidCells.Clear();
            _dragMovePath = new List<int>();
            _dragHoverCellId = 0;
            _dragHoverValid = false;
            _dragHoverEnemy = null;
            _dragHoverHandCard = null;
            _draggingHandCard = false;
            if (_overlay != null)
            {
                _overlay.ClearOverlay("actionRange");
                _overlay.ClearOverlay("areaPreview");
                _overlay.ClearOverlay("path");
                _overlay.ClearOverlay("destination");
                _overlay.ClearOverlay("hover");
                _overlay.SetHoverLines(null);
            }
            if (_hud != null)
            {
                _hud.HideTooltip();
                _hud.HideAim();
            }
            _tooltipKey = string.Empty;
        }

        private void PreviewArea(ActionDefinition definition, int centerCellId)
        {
            if (definition.Area == null)
            {
                _overlay.ClearOverlay("areaPreview");
                return;
            }
            int? filterOrigin = null;
            if (_player != null)
            {
                HexCell center;
                HexCell actor;
                if (_engine.Map.TryGetCell(centerCellId, out center) &&
                    _engine.Map.TryGetCell(_player.CellId, out actor) &&
                    center.Plane == actor.Plane)
                {
                    filterOrigin = actor.Id;
                }
            }
            RegionPlacementResult placement = RegionPlacementQuery.Resolve(
                _engine.Map, definition.Area, centerCellId, null, filterOrigin, false);
            var cells = new List<int>();
            for (int i = 0; i < placement.EffectiveCells.Count; i++)
            {
                cells.Add(placement.EffectiveCells[i].MapCellId);
            }
            _overlay.SetOverlayCells("areaPreview", cells,
                new Color(1f, 0.7f, 0.24f, 0.42f), 0.075f, 0.93f);
        }

        internal void OnEndTurnClicked()
        {
            if (_engine == null)
            {
                return;
            }
            if (IsHandSelectionActive())
            {
                _hud.ShowToast("请先完成或取消当前的手牌选择。");
                return;
            }
            if (_engine.Phase != BattlePhase.PlayerTurn || _engine.IsBattleEnded)
            {
                _hud.ShowToast("现在无法结束回合。");
                return;
            }
            try
            {
                _engine.EndPlayerTurn();
                _dirty = true;
            }
            catch (BattleRuleException exception)
            {
                _hud.ShowToast("无法结束回合：" + exception.Message);
            }
        }

        internal void TogglePresentationSpeed()
        {
            _presentationSpeed = _presentationSpeed == 1 ? 2 : _presentationSpeed == 2 ? 4 : 1;
            if (_hud != null)
            {
                _hud.UpdateSpeedLabel(_presentationSpeed);
            }
        }

        internal void RestartBattle()
        {
            Scene active = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                active.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            if (active.buildIndex >= 0)
            {
                SceneManager.LoadScene(active.buildIndex);
            }
            else
            {
                _hud.ShowToast("请手动重新加载当前场景以重新开始。", 4f);
            }
#endif
        }

        private void UpdateMapHover()
        {
            if (_hoveringHandCard)
            {
                return;
            }
            if (IsPointerOverUi(Input.mousePosition))
            {
                ClearMapHover();
                return;
            }
            int cellId;
            if (!TryPickMapCell(Input.mousePosition, out cellId))
            {
                ClearMapHover();
                return;
            }
            _overlay.SetOverlayCells("hover", new[] { cellId },
                new Color(0.9f, 0.95f, 1f, 0.2f), 0.11f, 0.87f);

            BattleUnit occupant = _engine.Board.GetUnitAt(cellId);
            EnemyIntentPreview intentPreview = null;
            if (occupant != null)
            {
                for (int i = 0; i < _intentPreviews.Count; i++)
                {
                    if (_intentPreviews[i].Enemy.Id == occupant.Id)
                    {
                        intentPreview = _intentPreviews[i];
                        break;
                    }
                }
            }

            List<IntentThreatHit> hits;
            _threatByCell.TryGetValue(cellId, out hits);
            bool hasThreat = hits != null && hits.Count > 0;
            if (occupant == null && !hasThreat)
            {
                HideMapTooltip();
                return;
            }

            string title;
            var body = new StringBuilder();
            if (occupant != null)
            {
                title = occupant.Name;
                if (intentPreview != null)
                {
                    title += " · 意图：" + intentPreview.IntentName;
                }
                body.Append("HP ").Append(occupant.Hp).Append("/").Append(occupant.MaxHp)
                    .Append("    盾 ").Append(occupant.Shield)
                    .Append("    速 ").Append(occupant.Speed).AppendLine();
                if (occupant.Statuses.Count > 0)
                {
                    body.Append("状态：").Append(BuildStatusSummary(occupant)).AppendLine();
                }
                if (intentPreview != null && intentPreview.MoveSegments.Count > 0)
                {
                    body.Append("预测移动至：地格 #")
                        .Append(intentPreview.MoveSegments[intentPreview.MoveSegments.Count - 1].ToCellId)
                        .AppendLine();
                }
            }
            else
            {
                title = "地格 #" + cellId + " · 预计受击";
            }

            List<ThreatGroup> groups = AggregateThreat(hits);
            if (groups.Count > 0)
            {
                if (body.Length > 0)
                {
                    body.AppendLine("—— 预计受击（锁定意图）——");
                }
                for (int i = 0; i < groups.Count; i++)
                {
                    ThreatGroup group = groups[i];
                    body.Append(group.SourceName).Append("：")
                        .Append(CardInfoFormatter.DamageLabel(group.DamageType)).Append(" ")
                        .Append(FormatValue(group.TotalValue)).Append("（")
                        .Append(group.Segments).Append(" 段）").AppendLine();
                }
            }
            string text = body.ToString().TrimEnd();
            string key = title + "\n" + text;
            if (key != _tooltipKey)
            {
                _tooltipKey = key;
                _hud.ShowTooltip(title, text);
            }

            if (groups.Count > 0)
            {
                var lines = new List<WorldLine>();
                var seen = new HashSet<string>();
                for (int i = 0; i < groups.Count; i++)
                {
                    ThreatGroup group = groups[i];
                    string lineKey = group.SourceUnitId + ":" + group.SourceCellId;
                    if (!seen.Add(lineKey))
                    {
                        continue;
                    }
                    lines.Add(new WorldLine
                    {
                        FromCellId = group.SourceCellId,
                        ToCellId = cellId,
                        Color = group.DamageType == DamageType.Emp
                            ? new Color(0.65f, 0.55f, 1f, 0.95f)
                            : new Color(1f, 0.3f, 0.3f, 0.95f)
                    });
                }
                _overlay.SetHoverLines(lines);
            }
            else
            {
                _overlay.SetHoverLines(null);
            }
        }

        private void ClearMapHover()
        {
            _overlay.ClearOverlay("hover");
            _overlay.SetHoverLines(null);
            HideMapTooltip();
        }

        private void HideMapTooltip()
        {
            _tooltipKey = string.Empty;
            _hud.HideTooltip();
        }

        private static List<ThreatGroup> AggregateThreat(List<IntentThreatHit> hits)
        {
            var groups = new List<ThreatGroup>();
            if (hits == null)
            {
                return groups;
            }
            var index = new Dictionary<string, ThreatGroup>();
            for (int i = 0; i < hits.Count; i++)
            {
                IntentThreatHit hit = hits[i];
                string key = hit.SourceUnitId + ":" + (int)hit.DamageType;
                ThreatGroup group;
                if (!index.TryGetValue(key, out group))
                {
                    group = new ThreatGroup
                    {
                        SourceUnitId = hit.SourceUnitId,
                        SourceCellId = hit.SourceCellId,
                        SourceName = hit.SourceName,
                        DamageType = hit.DamageType
                    };
                    index.Add(key, group);
                    groups.Add(group);
                }
                group.TotalValue += hit.TotalValue;
                group.Segments += hit.Segments;
            }
            return groups;
        }

        private static string FormatValue(double value)
        {
            return Math.Abs(value - Math.Round(value)) < 0.0001d
                ? Math.Round(value).ToString("0")
                : value.ToString("0.##");
        }

        private bool TryPickMapCell(Vector2 screenPosition, out int cellId)
        {
            cellId = 0;
            if (_camera == null || _overlay == null)
            {
                return false;
            }
            Ray ray = _camera.ScreenPointToRay(screenPosition);
            return _overlay.TryPickCell(ray, out cellId);
        }

        private static bool IsPointerOverUi(Vector2 screenPosition)
        {
            if (EventSystem.current == null)
            {
                return false;
            }
            var data = new PointerEventData(EventSystem.current);
            data.position = screenPosition;
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, results);
            return results.Count > 0;
        }
    }
}
