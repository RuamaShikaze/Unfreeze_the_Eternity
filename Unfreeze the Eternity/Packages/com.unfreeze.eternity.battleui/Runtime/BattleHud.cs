using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.BattleUI
{
    public sealed class BattleHud : MonoBehaviour
    {
        private const float BottomBarHeight = 300f;
        private const float TooltipWidth = 460f;
        private const float ReferenceCardWidth = 140f;
        private const float ReferenceCardHeight = 196f;
        private const float ReferenceColumnWidth = 154f;
        private const float ReferenceCardGap = 10f;
        private const float TooltipReferenceExpansion = 170f;

        public RectTransform CanvasRect { get; private set; }
        public RectTransform HandRoot { get; private set; }
        public Button EndTurnButton { get; private set; }
        public Button SpeedButton { get; private set; }
        public Button LogButton { get; private set; }

        private BattleUiController _owner;
        private Text _timeValueText;
        private Text _turnPhaseText;
        private Text _heroHeaderText;
        private Text _heroNameText;
        private RectTransform _heroHpFill;
        private Text _heroHpText;
        private Text _heroBodyText;
        private readonly List<Text> _pileLabelsTop = new List<Text>();
        private readonly List<Text> _pileLabelsBottom = new List<Text>();
        private Text _logText;
        private GameObject _logPanel;
        private Text _logButtonText;
        private Text _speedButtonText;
        private Text _toastText;
        private GameObject _toastRoot;
        private float _toastRemaining;
        private RectTransform _popupRoot;
        private RectTransform _aimRoot;
        private Image _aimLine;
        private Text _aimReticle;
        private Vector2 _aimStartScreen;
        private bool _aimActive;
        private bool _aimValid;
        private Image _tooltipPanel;
        private Text _tooltipTitle;
        private Text _tooltipBody;
        private RectTransform _tooltipReferenceRoot;
        private GameObject _resultRoot;
        private Text _resultTitle;
        private Text _resultSubtitle;
        private bool _logOpen;

        internal void Initialize(BattleUiController owner)
        {
            _owner = owner;
            EnsureEventSystem();

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            CanvasRect = (RectTransform)transform;

            BuildBottomBar();
            BuildHandRoot();
            BuildHeroPanel();
            BuildTimePanel();
            BuildTopRightPanel();
            BuildLogPanel();
            BuildPopups();
            BuildAimLayer();
            BuildToast();
            BuildTooltip();
            BuildResultPanel();
            LogButton.onClick.AddListener(ToggleLog);
            SpeedButton.onClick.AddListener(ToggleSpeed);
            EndTurnButton.onClick.AddListener(owner.OnEndTurnClicked);
            SetLogOpen(false);
            UpdateSpeedLabel(1);
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }

        private void BuildBottomBar()
        {
            Image bar = UiFactory.CreatePanel("BottomBar", transform, new Color(0.075f, 0.11f, 0.155f, 1f), true);
            bar.rectTransform.anchorMin = new Vector2(0f, 0f);
            bar.rectTransform.anchorMax = new Vector2(1f, 0f);
            bar.rectTransform.pivot = new Vector2(0.5f, 0f);
            bar.rectTransform.anchoredPosition = Vector2.zero;
            bar.rectTransform.sizeDelta = new Vector2(0f, BottomBarHeight);

            Text hint = UiFactory.CreateText(
                "Hint",
                bar.transform,
                "按住手牌拖出瞄准线，指向目标后松开 · 右键/Esc 取消 · Alt+左键旋转镜头 · 中键/WASD 平移 · 滚轮缩放",
                13,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            hint.rectTransform.anchorMin = new Vector2(0f, 1f);
            hint.rectTransform.anchorMax = new Vector2(1f, 1f);
            hint.rectTransform.pivot = new Vector2(0.5f, 1f);
            hint.rectTransform.offsetMin = new Vector2(260f, -36f);
            hint.rectTransform.offsetMax = new Vector2(-260f, -8f);

            CardZone[] bottomZones = { CardZone.Draw, CardZone.Discard, CardZone.Exhaust };
            for (int i = 0; i < bottomZones.Length; i++)
            {
                Button pile = CreatePileButton(
                    "PileBottom_" + bottomZones[i],
                    bar.transform,
                    bottomZones[i],
                    14,
                    TextAnchor.MiddleLeft,
                    false);
                UiFactory.BottomLeft(
                    (RectTransform)pile.transform,
                    22f,
                    32f + (2 - i) * 30f,
                    210f,
                    26f);
                _pileLabelsBottom.Add(pile.GetComponentInChildren<Text>());
            }

            EndTurnButton = UiFactory.CreateButton(
                "EndTurn",
                bar.transform,
                "结束回合",
                UiPalette.Amber,
                new Color(0.08f, 0.09f, 0.11f, 1f));
            UiFactory.BottomRight((RectTransform)EndTurnButton.transform, 22f, 32f, 206f, 74f);
        }

        private void BuildHandRoot()
        {
            HandRoot = UiFactory.CreateRect("HandRoot", transform);
            HandRoot.anchorMin = new Vector2(0.5f, 0f);
            HandRoot.anchorMax = new Vector2(0.5f, 0f);
            HandRoot.pivot = new Vector2(0.5f, 0f);
            HandRoot.anchoredPosition = new Vector2(0f, 12f);
            HandRoot.sizeDelta = new Vector2(1400f, 246f);
        }

        private void BuildHeroPanel()
        {
            Image panel = UiFactory.CreatePanel("HeroPanel", transform, UiPalette.Panel, true);
            UiFactory.TopLeft(panel.rectTransform, 20f, 20f, 310f, 352f);

            _heroHeaderText = UiFactory.CreateText(
                "HeroHeader",
                panel.transform,
                "主角",
                14,
                UiPalette.Muted,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(_heroHeaderText.rectTransform, 14f, 10f, 282f, 22f);

            _heroNameText = UiFactory.CreateText(
                "HeroName",
                panel.transform,
                "—",
                22,
                UiPalette.Text,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(_heroNameText.rectTransform, 14f, 31f, 282f, 34f);
            _heroNameText.resizeTextForBestFit = true;
            _heroNameText.resizeTextMinSize = 12;
            _heroNameText.resizeTextMaxSize = 22;

            Image hpBack = UiFactory.CreatePanel("HpBack", panel.transform, new Color(0.03f, 0.04f, 0.06f, 1f), false);
            UiFactory.TopLeft(hpBack.rectTransform, 14f, 74f, 282f, 16f);
            Image hpFill = UiFactory.CreatePanel("HpFill", hpBack.transform, UiPalette.Cyan, false);
            hpFill.rectTransform.anchorMin = Vector2.zero;
            hpFill.rectTransform.anchorMax = Vector2.one;
            hpFill.rectTransform.offsetMin = Vector2.zero;
            hpFill.rectTransform.offsetMax = Vector2.zero;
            _heroHpFill = hpFill.rectTransform;

            _heroHpText = UiFactory.CreateText(
                "HpText",
                panel.transform,
                "HP —",
                14,
                UiPalette.Text,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(_heroHpText.rectTransform, 14f, 94f, 282f, 24f);

            _heroBodyText = UiFactory.CreateText(
                "HeroBody",
                panel.transform,
                string.Empty,
                13,
                UiPalette.Text,
                TextAnchor.UpperLeft,
                false);
            UiFactory.TopLeft(_heroBodyText.rectTransform, 14f, 126f, 282f, 212f);
            _heroBodyText.lineSpacing = 1.15f;
            _heroBodyText.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private void BuildTimePanel()
        {
            Image panel = UiFactory.CreatePanel("TimePanel", transform, UiPalette.Panel, true);
            UiFactory.TopCenter(panel.rectTransform, 0f, 18f, 360f, 108f);

            Text caption = UiFactory.CreateText(
                "TimeCaption",
                panel.transform,
                "时尺",
                14,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            caption.rectTransform.anchorMin = new Vector2(0f, 1f);
            caption.rectTransform.anchorMax = new Vector2(1f, 1f);
            caption.rectTransform.pivot = new Vector2(0.5f, 1f);
            caption.rectTransform.offsetMin = new Vector2(0f, -26f);
            caption.rectTransform.offsetMax = new Vector2(0f, -6f);

            _timeValueText = UiFactory.CreateText(
                "TimeValue",
                panel.transform,
                "50",
                46,
                UiPalette.Amber,
                TextAnchor.MiddleCenter,
                true);
            _timeValueText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _timeValueText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _timeValueText.rectTransform.offsetMin = new Vector2(0f, 22f);
            _timeValueText.rectTransform.offsetMax = new Vector2(0f, -12f);

            _turnPhaseText = UiFactory.CreateText(
                "TurnPhase",
                panel.transform,
                "第 1 回合 · 玩家回合",
                14,
                UiPalette.Text,
                TextAnchor.MiddleCenter,
                false);
            _turnPhaseText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _turnPhaseText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _turnPhaseText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _turnPhaseText.rectTransform.offsetMin = new Vector2(0f, 4f);
            _turnPhaseText.rectTransform.offsetMax = new Vector2(0f, 28f);
        }

        private void BuildTopRightPanel()
        {
            Image panel = UiFactory.CreatePanel("TopRightPanel", transform, UiPalette.Panel, true);
            UiFactory.TopRight(panel.rectTransform, 180f, 20f, 388f, 72f);

            CardZone[] topZones = { CardZone.Draw, CardZone.Discard, CardZone.Exhaust };
            for (int i = 0; i < topZones.Length; i++)
            {
                Button pile = CreatePileButton(
                    "PileTop_" + topZones[i],
                    panel.transform,
                    topZones[i],
                    12,
                    TextAnchor.MiddleCenter,
                    true);
                UiFactory.TopLeft(
                    (RectTransform)pile.transform,
                    14f + i * 60f,
                    18f,
                    56f,
                    36f);
                _pileLabelsTop.Add(pile.GetComponentInChildren<Text>());
            }

            SpeedButton = UiFactory.CreateButton(
                "Speed",
                panel.transform,
                "速度 ×1",
                new Color(0.17f, 0.24f, 0.31f, 1f),
                UiPalette.Text);
            UiFactory.TopRight((RectTransform)SpeedButton.transform, 106f, 18f, 86f, 36f);
            _speedButtonText = SpeedButton.GetComponentInChildren<Text>();

            LogButton = UiFactory.CreateButton(
                "Log",
                panel.transform,
                "日志",
                new Color(0.17f, 0.24f, 0.31f, 1f),
                UiPalette.Text);
            UiFactory.TopRight((RectTransform)LogButton.transform, 12f, 18f, 86f, 36f);
            _logButtonText = LogButton.GetComponentInChildren<Text>();

            Button pause = UiFactory.CreateButton(
                "Pause",
                transform,
                "暂停",
                new Color(0.2f, 0.28f, 0.35f, 1f),
                UiPalette.Amber);
            UiFactory.TopRight((RectTransform)pause.transform, 20f, 20f, 72f, 72f);
            pause.onClick.AddListener(OnPauseClicked);

            Button deck = UiFactory.CreateButton(
                "Deck",
                transform,
                "牌组",
                new Color(0.17f, 0.24f, 0.31f, 1f),
                UiPalette.Text);
            UiFactory.TopRight((RectTransform)deck.transform, 100f, 20f, 72f, 72f);
            deck.onClick.AddListener(OnDeckClicked);
        }

        private void BuildLogPanel()
        {
            Image panel = UiFactory.CreatePanel("LogPanel", transform, UiPalette.Panel, true);
            UiFactory.TopRight(panel.rectTransform, 180f, 102f, 388f, 292f);
            _logPanel = panel.gameObject;

            Text title = UiFactory.CreateText(
                "Title",
                panel.transform,
                "战斗日志",
                15,
                UiPalette.Amber,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(title.rectTransform, 12f, 8f, 360f, 24f);

            _logText = UiFactory.CreateText(
                "LogText",
                panel.transform,
                string.Empty,
                12,
                UiPalette.Muted,
                TextAnchor.UpperLeft,
                false);
            UiFactory.TopLeft(_logText.rectTransform, 12f, 38f, 360f, 242f);
            _logText.lineSpacing = 1.1f;
            _logText.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private void BuildToast()
        {
            Image panel = UiFactory.CreatePanel("Toast", transform, new Color(0.07f, 0.09f, 0.13f, 0.94f), false);
            UiFactory.TopCenter(panel.rectTransform, 0f, 138f, 700f, 40f);
            _toastRoot = panel.gameObject;
            _toastText = UiFactory.CreateText(
                "ToastText",
                panel.transform,
                string.Empty,
                16,
                UiPalette.Amber,
                TextAnchor.MiddleCenter,
                false);
            UiFactory.FullStretch(_toastText.rectTransform, 8f, 4f, 8f, 4f);
            _toastRoot.SetActive(false);
        }

        private void BuildPopups()
        {
            _popupRoot = UiFactory.CreateRect("PopupLayer", transform);
            UiFactory.FullStretch(_popupRoot);
        }

        private void BuildAimLayer()
        {
            _aimRoot = UiFactory.CreateRect("AimLayer", transform);
            UiFactory.FullStretch(_aimRoot);

            _aimLine = UiFactory.CreatePanel("AimLine", _aimRoot, UiPalette.Cyan, false);
            RectTransform lineRect = _aimLine.rectTransform;
            lineRect.anchorMin = new Vector2(0.5f, 0.5f);
            lineRect.anchorMax = new Vector2(0.5f, 0.5f);
            lineRect.pivot = new Vector2(0f, 0.5f);
            lineRect.sizeDelta = new Vector2(1f, 3f);

            _aimReticle = UiFactory.CreateText(
                "AimReticle",
                _aimRoot,
                "⊕",
                38,
                UiPalette.Cyan,
                TextAnchor.MiddleCenter,
                true);
            RectTransform reticleRect = _aimReticle.rectTransform;
            reticleRect.anchorMin = new Vector2(0.5f, 0.5f);
            reticleRect.anchorMax = new Vector2(0.5f, 0.5f);
            reticleRect.pivot = new Vector2(0.5f, 0.5f);
            reticleRect.sizeDelta = new Vector2(64f, 64f);
            Shadow shadow = _aimReticle.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.effectDistance = new Vector2(2f, -2f);
            _aimRoot.gameObject.SetActive(false);
        }

        private void BuildTooltip()
        {
            _tooltipPanel = UiFactory.CreatePanel("Tooltip", transform, new Color(0.045f, 0.065f, 0.09f, 0.98f), false);
            _tooltipPanel.rectTransform.anchorMin = new Vector2(0f, 0f);
            _tooltipPanel.rectTransform.anchorMax = new Vector2(0f, 0f);
            _tooltipPanel.rectTransform.pivot = new Vector2(0f, 0f);
            _tooltipPanel.rectTransform.sizeDelta = new Vector2(TooltipWidth, 160f);
            _tooltipPanel.rectTransform.anchoredPosition = new Vector2(20f, 20f);

            _tooltipTitle = UiFactory.CreateText(
                "Title",
                _tooltipPanel.transform,
                string.Empty,
                17,
                UiPalette.Amber,
                TextAnchor.UpperLeft,
                true);
            UiFactory.TopLeft(_tooltipTitle.rectTransform, 14f, 10f, TooltipWidth - 28f, 30f);

            _tooltipBody = UiFactory.CreateText(
                "Body",
                _tooltipPanel.transform,
                string.Empty,
                14,
                UiPalette.Text,
                TextAnchor.UpperLeft,
                false);
            UiFactory.TopLeft(_tooltipBody.rectTransform, 14f, 44f, TooltipWidth - 28f, 100f);
            _tooltipBody.lineSpacing = 1.15f;
            _tooltipReferenceRoot = UiFactory.CreateRect("References", _tooltipPanel.transform);
            _tooltipReferenceRoot.anchorMin = new Vector2(1f, 1f);
            _tooltipReferenceRoot.anchorMax = new Vector2(1f, 1f);
            _tooltipReferenceRoot.pivot = new Vector2(1f, 1f);
            _tooltipReferenceRoot.anchoredPosition = new Vector2(-10f, -10f);
            _tooltipReferenceRoot.sizeDelta = new Vector2(ReferenceColumnWidth, 0f);
            _tooltipReferenceRoot.gameObject.SetActive(false);
            _tooltipPanel.gameObject.SetActive(false);
        }

        private void BuildResultPanel()
        {
            Image dim = UiFactory.CreatePanel("ResultOverlay", transform, new Color(0f, 0f, 0f, 0.72f), true);
            UiFactory.FullStretch(dim.rectTransform);
            _resultRoot = dim.gameObject;

            Image panel = UiFactory.CreatePanel("ResultPanel", dim.transform, UiPalette.PanelRaised, true);
            UiFactory.Anchor(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 344f));

            _resultTitle = UiFactory.CreateText(
                "ResultTitle",
                panel.transform,
                "战斗结束",
                46,
                UiPalette.Amber,
                TextAnchor.MiddleCenter,
                true);
            UiFactory.TopCenter(_resultTitle.rectTransform, 0f, 48f, 560f, 70f);

            _resultSubtitle = UiFactory.CreateText(
                "ResultSubtitle",
                panel.transform,
                string.Empty,
                18,
                UiPalette.Text,
                TextAnchor.MiddleCenter,
                false);
            UiFactory.TopCenter(_resultSubtitle.rectTransform, 0f, 132f, 560f, 60f);

            Button restart = UiFactory.CreateButton(
                "Restart",
                panel.transform,
                "重新开始",
                UiPalette.Amber,
                new Color(0.08f, 0.09f, 0.11f, 1f));
            UiFactory.Anchor((RectTransform)restart.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(230f, 68f));
            restart.onClick.AddListener(OnRestartClicked);
            _resultRoot.SetActive(false);
        }

        private void OnRestartClicked()
        {
            if (_owner != null)
            {
                _owner.RestartBattle();
            }
        }

        private void OnPauseClicked()
        {
            if (_owner != null)
            {
                _owner.OpenPauseMenu();
            }
        }

        private void OnDeckClicked()
        {
            if (_owner != null)
            {
                _owner.OpenDeckView();
            }
        }

        private void ToggleLog()
        {
            SetLogOpen(!_logOpen);
        }

        private void ToggleSpeed()
        {
            if (_owner != null)
            {
                _owner.TogglePresentationSpeed();
            }
        }

        internal void SetLogOpen(bool open)
        {
            _logOpen = open;
            if (_logPanel != null)
            {
                _logPanel.SetActive(open);
            }
            if (_logButtonText != null)
            {
                _logButtonText.text = open ? "收起" : "日志";
            }
        }

        internal void UpdateSpeedLabel(int multiplier)
        {
            if (_speedButtonText != null)
            {
                _speedButtonText.text = "速度 ×" + multiplier;
            }
        }

        internal void SetTimeRuler(int value)
        {
            if (_timeValueText != null)
            {
                _timeValueText.text = value.ToString();
            }
        }

        internal void SetTurnAndPhase(int turn, BattlePhase phase)
        {
            if (_turnPhaseText == null)
            {
                return;
            }
            _turnPhaseText.text = "第 " + turn + " 回合 · " + PhaseLabel(phase);
        }

        internal void SetHeroHeader(string text)
        {
            if (_heroHeaderText != null)
            {
                _heroHeaderText.text = text;
            }
        }

        internal void SetHero(string name, int hp, int maxHp, string details)
        {
            if (_heroNameText != null)
            {
                _heroNameText.text = name;
            }
            if (_heroHpText != null)
            {
                _heroHpText.text = "HP " + hp + " / " + maxHp;
            }
            if (_heroHpFill != null)
            {
                float ratio = maxHp <= 0 ? 0f : Mathf.Clamp01((float)hp / maxHp);
                _heroHpFill.anchorMax = new Vector2(ratio, 1f);
            }
            if (_heroBodyText != null)
            {
                _heroBodyText.text = details;
            }
        }

        internal void SetPiles(int drawCount, int discardCount, int exhaustCount)
        {
            SetPileLabels(_pileLabelsTop, drawCount, discardCount, exhaustCount, true);
            SetPileLabels(_pileLabelsBottom, drawCount, discardCount, exhaustCount, false);
        }

        private static void SetPileLabels(
            List<Text> labels,
            int drawCount,
            int discardCount,
            int exhaustCount,
            bool compact)
        {
            if (labels == null || labels.Count < 3)
            {
                return;
            }
            labels[0].text = PileName(CardZone.Draw, compact) + " " + drawCount;
            labels[1].text = PileName(CardZone.Discard, compact) + " " + discardCount;
            labels[2].text = PileName(CardZone.Exhaust, compact) + " " + exhaustCount;
        }

        private Button CreatePileButton(
            string name,
            Transform parent,
            CardZone zone,
            int fontSize,
            TextAnchor alignment,
            bool compact)
        {
            Button button = UiFactory.CreateButton(
                name,
                parent,
                PileName(zone, compact) + " 0",
                new Color(0.12f, 0.18f, 0.24f, 1f),
                UiPalette.Text);
            Text label = button.GetComponentInChildren<Text>();
            label.fontSize = fontSize;
            label.alignment = alignment;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(8, fontSize - 3);
            label.resizeTextMaxSize = fontSize;
            if (alignment == TextAnchor.MiddleLeft)
            {
                UiFactory.FullStretch(label.rectTransform, 12f, 2f, 6f, 2f);
            }
            else
            {
                UiFactory.FullStretch(label.rectTransform, 2f, 2f, 2f, 2f);
            }
            CardZone capturedZone = zone;
            button.onClick.AddListener(delegate { OpenPile(capturedZone); });
            return button;
        }

        private void OpenPile(CardZone zone)
        {
            if (_owner != null)
            {
                _owner.OpenPileView(zone);
            }
        }

        private static string PileName(CardZone zone, bool compact)
        {
            switch (zone)
            {
                case CardZone.Draw:
                    return compact ? "抽牌" : "抽牌堆";
                case CardZone.Discard:
                    return compact ? "弃牌" : "弃牌堆";
                case CardZone.Exhaust:
                    return compact ? "消耗" : "消耗牌堆";
                default:
                    return "牌堆";
            }
        }

        internal void SetLogEntries(IReadOnlyList<string> entries)
        {
            if (_logText == null || entries == null)
            {
                return;
            }
            int start = Mathf.Max(0, entries.Count - 12);
            var lines = new List<string>();
            for (int i = start; i < entries.Count; i++)
            {
                lines.Add(entries[i]);
            }
            _logText.text = string.Join("\n", lines.ToArray());
        }

        internal void SetEndTurnInteractable(bool interactable)
        {
            if (EndTurnButton != null)
            {
                EndTurnButton.interactable = interactable;
            }
        }

        internal void ShowToast(string message, float seconds = 2.2f)
        {
            if (_toastText == null)
            {
                return;
            }
            _toastText.text = message;
            _toastRoot.SetActive(true);
            _toastRemaining = Mathf.Max(0.1f, seconds);
        }

        internal void ShowTooltip(string title, string body, IReadOnlyList<ActionDefinition> references = null)
        {
            if (_tooltipPanel == null)
            {
                return;
            }
            _tooltipTitle.text = title ?? string.Empty;
            _tooltipBody.text = body ?? string.Empty;
            _tooltipPanel.gameObject.SetActive(true);
            _tooltipPanel.transform.SetAsLastSibling();
            ClearTooltipReferences();

            float width = TooltipWidth - 28f;
            _tooltipBody.rectTransform.sizeDelta = new Vector2(width, 100f);
            float preferred = _tooltipBody.preferredHeight;
            float bodyHeight = Mathf.Clamp(preferred, 24f, 310f);
            _tooltipBody.rectTransform.sizeDelta = new Vector2(width, bodyHeight);

            float panelWidth = TooltipWidth;
            float panelHeight = 44f + bodyHeight + 16f;
            if (references != null)
            {
                int referenceCount = 0;
                for (int i = 0; i < references.Count; i++)
                {
                    if (references[i] != null)
                    {
                        referenceCount++;
                    }
                }
                if (referenceCount > 0)
                {
                    float referencesHeight =
                        referenceCount * ReferenceCardHeight + (referenceCount - 1) * ReferenceCardGap;
                    _tooltipReferenceRoot.sizeDelta = new Vector2(ReferenceColumnWidth, referencesHeight);
                    _tooltipReferenceRoot.gameObject.SetActive(true);
                    int referenceIndex = 0;
                    for (int i = 0; i < references.Count; i++)
                    {
                        if (references[i] == null)
                        {
                            continue;
                        }
                        BuildReferenceCard(references[i], referenceIndex++);
                    }
                    panelWidth = TooltipWidth + TooltipReferenceExpansion;
                    panelHeight = Mathf.Max(panelHeight, 10f + referencesHeight + 16f);
                }
            }
            _tooltipPanel.rectTransform.sizeDelta = new Vector2(panelWidth, panelHeight);
            FollowMouse();
        }

        internal void HideTooltip()
        {
            if (_tooltipPanel != null)
            {
                _tooltipPanel.gameObject.SetActive(false);
            }
        }

        private void ClearTooltipReferences()
        {
            if (_tooltipReferenceRoot == null)
            {
                return;
            }
            for (int i = _tooltipReferenceRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = _tooltipReferenceRoot.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            _tooltipReferenceRoot.gameObject.SetActive(false);
        }

        private void BuildReferenceCard(ActionDefinition definition, int index)
        {
            Color categoryColor = BattleUiVisuals.CategoryColor(definition.Category);
            Image background = UiFactory.CreatePanel(
                "Reference_" + definition.Id,
                _tooltipReferenceRoot,
                new Color(0.09f, 0.13f, 0.18f, 1f),
                false);
            RectTransform rect = background.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(ReferenceCardWidth, ReferenceCardHeight);
            rect.anchoredPosition = new Vector2(
                (ReferenceColumnWidth - ReferenceCardWidth) * 0.5f,
                -index * (ReferenceCardHeight + ReferenceCardGap));

            Image accent = UiFactory.CreatePanel("Accent", background.transform, categoryColor, false);
            UiFactory.StretchTop(accent.rectTransform, 0f, 0f, 0f, 4f);

            Image costBadge = UiFactory.CreatePanel("Cost", background.transform, categoryColor, false);
            UiFactory.TopLeft(costBadge.rectTransform, 7f, 10f, 26f, 26f);
            Text costText = UiFactory.CreateText(
                "CostText",
                costBadge.transform,
                CardInfoFormatter.CostPreviewLabel(definition),
                14,
                Color.white,
                TextAnchor.MiddleCenter,
                true);
            UiFactory.FullStretch(costText.rectTransform);
            costText.resizeTextForBestFit = true;
            costText.resizeTextMinSize = 8;
            costText.resizeTextMaxSize = 14;

            Text nameText = UiFactory.CreateText(
                "Name",
                background.transform,
                definition.Name,
                13,
                UiPalette.Text,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(nameText.rectTransform, 39f, 7f, ReferenceCardWidth - 45f, 32f);
            nameText.resizeTextForBestFit = true;
            nameText.resizeTextMinSize = 8;
            nameText.resizeTextMaxSize = 13;
            nameText.verticalOverflow = VerticalWrapMode.Truncate;

            Text descriptionText = UiFactory.CreateText(
                "Description",
                background.transform,
                CardInfoFormatter.Description(definition),
                12,
                new Color(0.85f, 0.9f, 0.94f, 1f),
                TextAnchor.UpperLeft,
                false);
            RectTransform descriptionRect = descriptionText.rectTransform;
            descriptionRect.anchorMin = Vector2.zero;
            descriptionRect.anchorMax = Vector2.one;
            descriptionRect.offsetMin = new Vector2(8f, 32f);
            descriptionRect.offsetMax = new Vector2(-8f, -42f);
            descriptionText.resizeTextForBestFit = true;
            descriptionText.resizeTextMinSize = 8;
            descriptionText.resizeTextMaxSize = 12;
            descriptionText.lineSpacing = 1.0f;
            descriptionText.verticalOverflow = VerticalWrapMode.Truncate;

            Text footerText = UiFactory.CreateText(
                "Footer",
                background.transform,
                CardInfoFormatter.CategoryLabel(definition.Category) + " · " +
                CardInfoFormatter.TargetModeLabel(definition),
                8,
                UiPalette.Cyan,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.StretchBottom(footerText.rectTransform, 8f, 8f, 6f, 20f);
            footerText.resizeTextForBestFit = true;
            footerText.resizeTextMinSize = 6;
            footerText.resizeTextMaxSize = 8;
            footerText.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        internal void SetAim(Vector2 startScreenPosition, bool valid)
        {
            if (_aimRoot == null)
            {
                return;
            }
            _aimStartScreen = startScreenPosition;
            _aimValid = valid;
            _aimActive = true;
            if (!_aimRoot.gameObject.activeSelf)
            {
                _aimRoot.gameObject.SetActive(true);
            }
            UpdateAimVisuals();
        }

        internal void HideAim()
        {
            _aimActive = false;
            if (_aimRoot != null)
            {
                _aimRoot.gameObject.SetActive(false);
            }
        }

        private void UpdateAimVisuals()
        {
            if (!_aimActive || _aimRoot == null)
            {
                return;
            }
            Vector2 startLocal;
            Vector2 endLocal;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    CanvasRect,
                    _aimStartScreen,
                    null,
                    out startLocal) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    CanvasRect,
                    Input.mousePosition,
                    null,
                    out endLocal))
            {
                return;
            }

            Color color = _aimValid
                ? UiPalette.Cyan
                : new Color(0.95f, 0.35f, 0.35f, 1f);
            Vector2 delta = endLocal - startLocal;
            float length = delta.magnitude;
            RectTransform lineRect = _aimLine.rectTransform;
            lineRect.anchoredPosition = startLocal;
            lineRect.sizeDelta = new Vector2(Mathf.Max(1f, length), 3f);
            lineRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            _aimLine.color = color;

            _aimReticle.rectTransform.anchoredPosition = endLocal;
            _aimReticle.color = color;
        }

        internal void SpawnFloatingText(string text, Vector2 screenPosition, Color color)
        {
            if (_popupRoot == null)
            {
                return;
            }
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    CanvasRect,
                    screenPosition,
                    null,
                    out local))
            {
                return;
            }
            Text label = UiFactory.CreateText(
                "Popup",
                _popupRoot,
                text,
                22,
                color,
                TextAnchor.MiddleCenter,
                true);
            RectTransform rect = label.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = local;
            rect.sizeDelta = new Vector2(280f, 40f);
            Shadow shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            BattleFloatingText floating = label.gameObject.AddComponent<BattleFloatingText>();
            floating.Lifetime = 1.1f;
            floating.Rise = 58f;
        }

        internal void ShowResult(BattleOutcome outcome, int turn)
        {
            if (_resultRoot == null)
            {
                return;
            }
            _resultRoot.SetActive(true);
            if (outcome == BattleOutcome.PlayerVictory)
            {
                _resultTitle.text = "战斗胜利";
                _resultTitle.color = UiPalette.Green;
            }
            else if (outcome == BattleOutcome.PlayerDefeat)
            {
                _resultTitle.text = "战斗失败";
                _resultTitle.color = UiPalette.Red;
            }
            else
            {
                _resultTitle.text = "战斗结束";
                _resultTitle.color = UiPalette.Amber;
            }
            _resultSubtitle.text = "第 " + turn + " 回合\n本场战斗已结束";
        }

        private void Update()
        {
            if (_toastRemaining > 0f)
            {
                _toastRemaining -= Time.deltaTime;
                if (_toastRemaining <= 0f && _toastRoot != null)
                {
                    _toastRoot.SetActive(false);
                }
            }
            if (_tooltipPanel != null && _tooltipPanel.gameObject.activeSelf)
            {
                FollowMouse();
            }
            if (_aimActive)
            {
                UpdateAimVisuals();
            }
        }

        private void FollowMouse()
        {
            if (_tooltipPanel == null || CanvasRect == null)
            {
                return;
            }
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    CanvasRect,
                    Input.mousePosition,
                    null,
                    out local))
            {
                return;
            }
            Rect rect = CanvasRect.rect;
            Vector2 size = _tooltipPanel.rectTransform.sizeDelta;
            float x = Mathf.Clamp(local.x + rect.width * 0.5f + 18f, 16f, rect.width - size.x - 16f);
            float y = Mathf.Clamp(local.y + rect.height * 0.5f + 18f, 16f, rect.height - size.y - 16f);
            _tooltipPanel.rectTransform.anchoredPosition = new Vector2(x, y);
        }

        private static string PhaseLabel(BattlePhase phase)
        {
            switch (phase)
            {
                case BattlePhase.NotStarted:
                    return "等待开始";
                case BattlePhase.PlayerTurn:
                    return "玩家回合";
                case BattlePhase.EnemyPhase:
                    return "敌方阶段";
                case BattlePhase.Ended:
                    return "战斗结束";
                default:
                    return phase.ToString();
            }
        }
    }
}
