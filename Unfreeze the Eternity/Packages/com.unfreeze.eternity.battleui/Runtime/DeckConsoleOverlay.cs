using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Unfreeze.Eternity.Run;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>
    /// Developer console for the current run's deck. It is a persistent overlay so it can be
    /// opened with F9 at any time, including outside BattleTest1. Commands are executed by
    /// <see cref="DeckConsole"/> against RunSession.Current; changes take effect in later battles,
    /// not in a battle that is already running.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class DeckConsoleOverlay : MonoBehaviour
    {
        private const int MaxLogEntries = 200;

        private static DeckConsoleOverlay _instance;
        private static bool _isOpen;

        public static bool IsOpen
        {
            get { return _isOpen; }
        }

        private GameObject _windowRoot;
        private InputField _inputField;
        private Text _logText;
        private ScrollRect _logScroll;
        private Text _statusText;
        private readonly List<string> _log = new List<string>();
        private bool _logDirty;
        private bool _hasShownHelp;
        private bool _initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            EnsureInstance();
        }

        public static DeckConsoleOverlay EnsureInstance()
        {
            if (_instance != null)
            {
                return _instance;
            }

            var root = new GameObject("Deck Console", typeof(RectTransform));
            if (Application.isPlaying)
            {
                Object.DontDestroyOnLoad(root);
            }

            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();

            DeckConsoleOverlay overlay = root.AddComponent<DeckConsoleOverlay>();
            overlay.Initialize();
            return overlay;
        }

        public static void Open()
        {
            DeckConsoleOverlay overlay = _instance != null ? _instance : EnsureInstance();
            if (overlay != null)
            {
                overlay.OpenInternal();
            }
        }

        public static void Close()
        {
            if (_instance != null)
            {
                _instance.CloseInternal();
            }
        }

        public static void Toggle()
        {
            if (_isOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Initialize();
        }

        private void Initialize()
        {
            if (_initialized)
            {
                return;
            }
            _initialized = true;
            _instance = this;
            _isOpen = false;
            Build();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
                _isOpen = false;
            }
        }

        private void OpenInternal()
        {
            if (_windowRoot == null)
            {
                return;
            }
            if (_isOpen)
            {
                FocusInput();
                return;
            }

            EnsureEventSystem();
            _isOpen = true;
            _windowRoot.SetActive(true);
            if (!_hasShownHelp)
            {
                AppendLog(DeckConsole.HelpText);
                _hasShownHelp = true;
            }
            else
            {
                AppendLog("—— 控制台已打开 ——");
            }
            if (RunSession.Current == null)
            {
                AppendLog("当前没有活动闯关。请在开始界面点击「开始游戏」。");
            }
            RefreshStatus();
            FocusInput();
        }

        private void CloseInternal()
        {
            if (!_isOpen)
            {
                return;
            }
            _isOpen = false;
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject != null &&
                eventSystem.currentSelectedGameObject.transform.IsChildOf(transform))
            {
                eventSystem.SetSelectedGameObject(null);
            }
            if (_inputField != null)
            {
                _inputField.text = string.Empty;
            }
            if (_windowRoot != null)
            {
                _windowRoot.SetActive(false);
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F9))
            {
                Toggle();
            }
            if (!_isOpen)
            {
                return;
            }

            EnsureEventSystem();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }

            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if (enter)
            {
                ExecuteCurrentCommand();
            }
        }

        private void LateUpdate()
        {
            if (!_isOpen || _windowRoot == null)
            {
                return;
            }
            EnsureEventSystem();
            FocusInput();
            FlushLog();
        }

        private void ExecuteCurrentCommand()
        {
            if (_inputField == null)
            {
                return;
            }
            string commandLine = _inputField.text;
            if (string.IsNullOrWhiteSpace(commandLine))
            {
                FocusInput();
                return;
            }

            _inputField.text = string.Empty;
            AppendLog("> " + commandLine.Trim());
            DeckConsoleResult result = DeckConsole.Execute(RunSession.Current, commandLine);
            AppendLog(result.Message);
            RefreshStatus();
            FocusInput();
        }

        private void RefreshStatus()
        {
            if (_statusText == null)
            {
                return;
            }
            RunState run = RunSession.Current;
            if (run == null)
            {
                _statusText.text = "尚无活动闯关 · 请先在开始界面点击「开始游戏」";
            }
            else
            {
                _statusText.text = "当前闯关 " + run.HeroId + " · 构筑 " + run.Deck.Count +
                                   " 张 · 修改只影响之后的战斗";
            }
        }

        private void FocusInput()
        {
            if (!_isOpen || _inputField == null)
            {
                return;
            }
            EventSystem eventSystem = EnsureEventSystem();
            if (eventSystem == null)
            {
                return;
            }
            if (eventSystem.currentSelectedGameObject != _inputField.gameObject ||
                !_inputField.isFocused)
            {
                eventSystem.SetSelectedGameObject(_inputField.gameObject);
                _inputField.ActivateInputField();
            }
        }

        private static EventSystem EnsureEventSystem()
        {
            EventSystem existing = EventSystem.current;
            if (existing != null)
            {
                return existing;
            }
            var eventSystemObject = new GameObject("Deck Console EventSystem");
            if (Application.isPlaying)
            {
                Object.DontDestroyOnLoad(eventSystemObject);
            }
            EventSystem eventSystem = eventSystemObject.AddComponent<EventSystem>();
            eventSystemObject.AddComponent<StandaloneInputModule>();
            return eventSystem;
        }

        private void AppendLog(string message)
        {
            _log.Add(message ?? string.Empty);
            while (_log.Count > MaxLogEntries)
            {
                _log.RemoveAt(0);
            }
            _logDirty = true;
        }

        private void FlushLog()
        {
            if (!_logDirty || _logText == null)
            {
                return;
            }
            _logDirty = false;
            _logText.text = string.Join("\n", _log);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_logText.rectTransform);
            if (_logScroll != null)
            {
                _logScroll.verticalNormalizedPosition = 0f;
            }
        }

        private void Build()
        {
            RectTransform window = UiFactory.CreateRect("ConsoleWindow", transform);
            UiFactory.FullStretch(window);
            _windowRoot = window.gameObject;

            Image dim = UiFactory.CreatePanel("Dim", window, new Color(0f, 0f, 0f, 0.82f), true);
            UiFactory.FullStretch(dim.rectTransform);

            Image panel = UiFactory.CreatePanel("Panel", window, UiPalette.PanelRaised, true);
            UiFactory.Anchor(
                panel.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(1240f, 760f));

            Image accent = UiFactory.CreatePanel("Accent", panel.transform, UiPalette.Amber, false);
            UiFactory.StretchTop(accent.rectTransform, 0f, 0f, 0f, 4f);

            Text title = UiFactory.CreateText(
                "Title",
                panel.transform,
                "构筑控制台",
                34,
                UiPalette.Amber,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(title.rectTransform, 28f, 20f, 500f, 46f);

            _statusText = UiFactory.CreateText(
                "Status",
                panel.transform,
                string.Empty,
                14,
                UiPalette.Muted,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(_statusText.rectTransform, 30f, 68f, 1000f, 24f);

            Button close = UiFactory.CreateButton(
                "Close",
                panel.transform,
                "关闭",
                new Color(0.17f, 0.24f, 0.31f, 1f),
                UiPalette.Text);
            UiFactory.TopRight((RectTransform)close.transform, 22f, 22f, 150f, 46f);
            close.onClick.AddListener(Close);

            Image logBackground = UiFactory.CreatePanel(
                "Log",
                panel.transform,
                new Color(0.025f, 0.035f, 0.05f, 0.92f),
                true);
            UiFactory.TopLeft(logBackground.rectTransform, 28f, 102f, 1184f, 486f);
            _logScroll = logBackground.gameObject.AddComponent<ScrollRect>();
            _logScroll.horizontal = false;
            _logScroll.vertical = true;
            _logScroll.movementType = ScrollRect.MovementType.Clamped;
            _logScroll.scrollSensitivity = 34f;

            Image viewport = UiFactory.CreatePanel(
                "Viewport",
                logBackground.transform,
                new Color(0f, 0f, 0f, 0f),
                false);
            UiFactory.FullStretch(viewport.rectTransform, 12f, 10f, 12f, 10f);
            viewport.gameObject.AddComponent<RectMask2D>();

            _logText = UiFactory.CreateText(
                "Text",
                viewport.transform,
                string.Empty,
                15,
                UiPalette.Text,
                TextAnchor.UpperLeft,
                false);
            _logText.supportRichText = false;
            _logText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _logText.verticalOverflow = VerticalWrapMode.Overflow;
            _logText.lineSpacing = 1.08f;
            RectTransform logTextRect = _logText.rectTransform;
            logTextRect.anchorMin = new Vector2(0f, 1f);
            logTextRect.anchorMax = new Vector2(1f, 1f);
            logTextRect.pivot = new Vector2(0.5f, 1f);
            logTextRect.anchoredPosition = Vector2.zero;
            logTextRect.sizeDelta = Vector2.zero;
            ContentSizeFitter logFitter = _logText.gameObject.AddComponent<ContentSizeFitter>();
            logFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            logFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _logScroll.viewport = viewport.rectTransform;
            _logScroll.content = logTextRect;

            Image inputBackground = UiFactory.CreatePanel(
                "CommandInput",
                panel.transform,
                new Color(0.04f, 0.06f, 0.085f, 0.98f),
                true);
            UiFactory.TopLeft(inputBackground.rectTransform, 28f, 610f, 1000f, 60f);
            _inputField = inputBackground.gameObject.AddComponent<InputField>();
            _inputField.targetGraphic = inputBackground;
            _inputField.lineType = InputField.LineType.SingleLine;
            _inputField.characterLimit = 200;
            _inputField.customCaretColor = true;
            _inputField.caretColor = UiPalette.Amber;
            _inputField.selectionColor = new Color(0.35f, 0.83f, 0.86f, 0.4f);

            Text inputText = UiFactory.CreateText(
                "Text",
                inputBackground.transform,
                string.Empty,
                18,
                UiPalette.Text,
                TextAnchor.MiddleLeft,
                false);
            inputText.supportRichText = false;
            inputText.horizontalOverflow = HorizontalWrapMode.Overflow;
            inputText.verticalOverflow = VerticalWrapMode.Truncate;
            UiFactory.FullStretch(inputText.rectTransform, 14f, 6f, 14f, 6f);

            Text placeholder = UiFactory.CreateText(
                "Placeholder",
                inputBackground.transform,
                "输入命令，例如：add 01002 2",
                16,
                UiPalette.Muted,
                TextAnchor.MiddleLeft,
                false);
            placeholder.supportRichText = false;
            placeholder.horizontalOverflow = HorizontalWrapMode.Overflow;
            placeholder.verticalOverflow = VerticalWrapMode.Truncate;
            UiFactory.FullStretch(placeholder.rectTransform, 14f, 6f, 14f, 6f);

            _inputField.textComponent = inputText;
            _inputField.placeholder = placeholder;
            _inputField.text = string.Empty;

            Button execute = UiFactory.CreateButton(
                "Execute",
                panel.transform,
                "执行",
                UiPalette.Amber,
                new Color(0.08f, 0.09f, 0.11f, 1f));
            UiFactory.TopLeft((RectTransform)execute.transform, 1040f, 610f, 172f, 60f);
            execute.onClick.AddListener(ExecuteCurrentCommand);

            Text hint = UiFactory.CreateText(
                "Hint",
                panel.transform,
                "F9 / Esc 关闭  ·  Enter 执行  ·  修改只影响之后的战斗",
                13,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            UiFactory.TopCenter(hint.rectTransform, 0f, 690f, 1100f, 26f);

            _windowRoot.SetActive(false);
        }
    }
}
