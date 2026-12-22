using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.BattleUI
{
    internal sealed class HandSelectionViewData
    {
        public ActionInstance SourceCard;
        public HandSelectionSpec Spec;
        public IReadOnlyList<ActionInstance> Candidates;
        public IReadOnlyList<int> SelectedInstanceIds;
        public string ConfirmLabel = "确认选牌";
    }

    /// <summary>
    /// Hand-card selection overlay used while a card play needs SelectedCardIds. The selector can
    /// be hidden to preview the battlefield (camera and cell hover stay available) and reopened
    /// without losing the current picks. A compact bar also stays visible for the optional
    /// post-selection targeting step.
    /// </summary>
    public sealed class BattleHandSelectionPanel : MonoBehaviour
    {
        private const float PanelWidth = 1540f;
        private const float PanelHeight = 940f;
        private const float ScrollTop = 140f;
        private const float ScrollHeight = 680f;
        private const int GridColumns = 5;

        private sealed class SelectionTile
        {
            public int InstanceId;
            public Image Background;
            public Text NameText;
            public Outline Outline;
        }

        private Image _dim;
        private Image _panel;
        private Text _titleText;
        private Text _subtitleText;
        private Text _countText;
        private Text _emptyText;
        private RectTransform _gridContent;
        private ScrollRect _scroll;
        private Button _confirmButton;
        private Text _confirmLabel;
        private Button _cancelButton;
        private Button _viewButton;
        private Image _previewBar;
        private Text _previewText;
        private Button _previewBackButton;
        private Button _previewCancelButton;

        private readonly List<SelectionTile> _tiles = new List<SelectionTile>();
        private readonly List<ActionInstance> _candidates = new List<ActionInstance>();
        private readonly HashSet<int> _selected = new HashSet<int>();

        private HandSelectionSpec _spec;
        private ActionInstance _source;
        private Action<IReadOnlyList<int>> _onConfirm;
        private Action _onCancel;
        private bool _open;
        private bool _selectorVisible;
        private bool _targetPromptMode;

        public bool IsOpen
        {
            get { return _open; }
        }

        internal bool IsSelectorVisible
        {
            get { return _selectorVisible; }
        }

        internal static BattleHandSelectionPanel Create(Transform parent)
        {
            RectTransform rect = UiFactory.CreateRect("BattleHandSelection", parent);
            UiFactory.FullStretch(rect);
            BattleHandSelectionPanel panel = rect.gameObject.AddComponent<BattleHandSelectionPanel>();
            panel.Build();
            rect.gameObject.SetActive(false);
            return panel;
        }

        private void Build()
        {
            _dim = UiFactory.CreatePanel("Dim", transform, new Color(0f, 0f, 0f, 0.76f), true);
            UiFactory.FullStretch(_dim.rectTransform);

            _panel = UiFactory.CreatePanel("Panel", transform, UiPalette.PanelRaised, true);
            UiFactory.Anchor(
                _panel.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(PanelWidth, PanelHeight));

            Image accent = UiFactory.CreatePanel("Accent", _panel.transform, UiPalette.Amber, false);
            UiFactory.StretchTop(accent.rectTransform, 0f, 0f, 0f, 4f);

            _titleText = UiFactory.CreateText(
                "Title",
                _panel.transform,
                "选择手牌",
                36,
                UiPalette.Amber,
                TextAnchor.MiddleCenter,
                true);
            UiFactory.TopCenter(_titleText.rectTransform, 0f, 18f, 1000f, 54f);

            _subtitleText = UiFactory.CreateText(
                "Subtitle",
                _panel.transform,
                string.Empty,
                15,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            UiFactory.TopCenter(_subtitleText.rectTransform, 0f, 72f, 1400f, 28f);

            _countText = UiFactory.CreateText(
                "Count",
                _panel.transform,
                string.Empty,
                16,
                UiPalette.Cyan,
                TextAnchor.MiddleCenter,
                true);
            UiFactory.TopCenter(_countText.rectTransform, 0f, 100f, 1400f, 28f);

            RectTransform scrollRect = UiFactory.CreateRect("CandidateScroll", _panel.transform);
            UiFactory.TopLeft(scrollRect, 30f, ScrollTop, PanelWidth - 60f, ScrollHeight);
            _scroll = scrollRect.gameObject.AddComponent<ScrollRect>();

            Image viewportImage = UiFactory.CreatePanel(
                "Viewport",
                scrollRect,
                new Color(0.025f, 0.035f, 0.05f, 0.36f),
                true);
            UiFactory.FullStretch(viewportImage.rectTransform);
            RectMask2D mask = viewportImage.gameObject.AddComponent<RectMask2D>();
            mask.padding = Vector4.zero;

            _gridContent = UiFactory.CreateRect("Content", viewportImage.transform);
            _gridContent.anchorMin = new Vector2(0f, 1f);
            _gridContent.anchorMax = new Vector2(1f, 1f);
            _gridContent.pivot = new Vector2(0.5f, 1f);
            _gridContent.anchoredPosition = Vector2.zero;
            _gridContent.sizeDelta = new Vector2(0f, 0f);

            GridLayoutGroup grid = _gridContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = GridColumns;
            grid.cellSize = new Vector2(240f, 316f);
            grid.spacing = new Vector2(18f, 18f);
            grid.padding = new RectOffset(12, 12, 12, 12);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;

            ContentSizeFitter fitter = _gridContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll.viewport = viewportImage.rectTransform;
            _scroll.content = _gridContent;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 36f;

            _emptyText = UiFactory.CreateText(
                "Empty",
                _panel.transform,
                "没有可选择的合法手牌",
                20,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            UiFactory.Anchor(
                _emptyText.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -70f),
                new Vector2(700f, 50f));
            _emptyText.gameObject.SetActive(false);

            _viewButton = UiFactory.CreateButton(
                "ViewBattlefield",
                _panel.transform,
                "查看战场",
                new Color(0.13f, 0.19f, 0.25f, 1f),
                UiPalette.Text);
            UiFactory.TopLeft((RectTransform)_viewButton.transform, 32f, 844f, 260f, 56f);
            _viewButton.onClick.AddListener(OnViewBattlefieldClicked);

            _cancelButton = UiFactory.CreateButton(
                "Cancel",
                _panel.transform,
                "取消",
                new Color(0.17f, 0.24f, 0.31f, 1f),
                UiPalette.Text);
            UiFactory.TopLeft((RectTransform)_cancelButton.transform, 1012f, 844f, 180f, 56f);
            _cancelButton.onClick.AddListener(OnCancelClicked);

            _confirmButton = UiFactory.CreateButton(
                "Confirm",
                _panel.transform,
                "确认选牌",
                UiPalette.Amber,
                new Color(0.08f, 0.09f, 0.11f, 1f));
            UiFactory.TopLeft((RectTransform)_confirmButton.transform, 1208f, 844f, 300f, 56f);
            _confirmButton.onClick.AddListener(OnConfirmClicked);
            _confirmLabel = _confirmButton.GetComponentInChildren<Text>();

            BuildPreviewBar();
        }

        private void Update()
        {
            if (!_open)
            {
                return;
            }
            if (DeckConsoleOverlay.IsOpen)
            {
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape) && _onCancel != null)
            {
                _onCancel();
            }
        }

        private void BuildPreviewBar()
        {
            _previewBar = UiFactory.CreatePanel(
                "PreviewBar",
                transform,
                new Color(0.075f, 0.11f, 0.155f, 0.98f),
                true);
            UiFactory.TopCenter(_previewBar.rectTransform, 0f, 188f, 1040f, 64f);

            Image accent = UiFactory.CreatePanel("Accent", _previewBar.transform, UiPalette.Cyan, false);
            UiFactory.TopLeft(accent.rectTransform, 0f, 0f, 4f, 64f);

            _previewText = UiFactory.CreateText(
                "Text",
                _previewBar.transform,
                string.Empty,
                16,
                UiPalette.Text,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(_previewText.rectTransform, 18f, 8f, 650f, 48f);
            _previewText.resizeTextForBestFit = true;
            _previewText.resizeTextMinSize = 11;
            _previewText.resizeTextMaxSize = 16;

            _previewCancelButton = UiFactory.CreateButton(
                "Cancel",
                _previewBar.transform,
                "取消",
                new Color(0.17f, 0.24f, 0.31f, 1f),
                UiPalette.Text);
            UiFactory.TopRight((RectTransform)_previewCancelButton.transform, 14f, 10f, 128f, 44f);
            _previewCancelButton.onClick.AddListener(OnPreviewCancelClicked);

            _previewBackButton = UiFactory.CreateButton(
                "BackToSelection",
                _previewBar.transform,
                "返回选牌",
                new Color(0.15f, 0.27f, 0.34f, 1f),
                UiPalette.Text);
            UiFactory.TopRight((RectTransform)_previewBackButton.transform, 154f, 10f, 180f, 44f);
            _previewBackButton.onClick.AddListener(OnPreviewBackClicked);

            _previewBar.gameObject.SetActive(false);
        }

        internal void ShowSelector(
            HandSelectionViewData data,
            Action<IReadOnlyList<int>> onConfirm,
            Action onCancel)
        {
            if (data == null || data.Spec == null)
            {
                return;
            }

            _spec = data.Spec;
            _source = data.SourceCard;
            _onConfirm = onConfirm;
            _onCancel = onCancel;
            _open = true;
            _selectorVisible = true;
            _targetPromptMode = false;

            gameObject.SetActive(true);
            _dim.gameObject.SetActive(true);
            _panel.gameObject.SetActive(true);
            _previewBar.gameObject.SetActive(false);

            _titleText.text = "选择手牌";
            string sourceName = _source != null && _source.Definition != null
                ? _source.Definition.Name
                : "行动";
            _subtitleText.text = "为「" + sourceName + "」 · " + _spec.DescribePurpose();
            _confirmLabel.text = string.IsNullOrEmpty(data.ConfirmLabel)
                ? "确认选牌"
                : data.ConfirmLabel;

            _candidates.Clear();
            _selected.Clear();
            _tiles.Clear();
            ClearGrid();

            if (data.Candidates != null)
            {
                for (int i = 0; i < data.Candidates.Count; i++)
                {
                    ActionInstance candidate = data.Candidates[i];
                    if (candidate != null && candidate.Definition != null)
                    {
                        _candidates.Add(candidate);
                    }
                }
            }

            if (data.SelectedInstanceIds != null)
            {
                for (int i = 0; i < data.SelectedInstanceIds.Count; i++)
                {
                    int instanceId = data.SelectedInstanceIds[i];
                    if (_candidates.Exists(delegate(ActionInstance c) { return c.InstanceId == instanceId; }))
                    {
                        _selected.Add(instanceId);
                    }
                }
            }

            bool hasCandidates = _candidates.Count > 0;
            _gridContent.gameObject.SetActive(hasCandidates);
            _emptyText.gameObject.SetActive(!hasCandidates);
            if (hasCandidates)
            {
                for (int i = 0; i < _candidates.Count; i++)
                {
                    BuildTile(_candidates[i]);
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(_gridContent);
                _scroll.verticalNormalizedPosition = 1f;
            }

            RefreshSelectionState();
        }

        internal void ShowTargetPrompt(string text, Action onCancel)
        {
            _onConfirm = null;
            _onCancel = onCancel;
            _open = true;
            _selectorVisible = false;
            _targetPromptMode = true;

            gameObject.SetActive(true);
            _dim.gameObject.SetActive(false);
            _panel.gameObject.SetActive(false);
            _previewBar.gameObject.SetActive(true);
            _previewBackButton.gameObject.SetActive(false);
            _previewCancelButton.gameObject.SetActive(true);
            _previewText.text = text ?? string.Empty;
        }

        internal void Hide()
        {
            _open = false;
            _selectorVisible = false;
            _targetPromptMode = false;
            _onConfirm = null;
            _onCancel = null;
            gameObject.SetActive(false);
        }

        private void ClearGrid()
        {
            for (int i = _gridContent.childCount - 1; i >= 0; i--)
            {
                GameObject child = _gridContent.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        private void RefreshSelectionState()
        {
            if (_countText == null)
            {
                return;
            }

            bool enoughCandidates = _candidates.Count >= (_spec != null ? _spec.MinimumCount : 0);
            bool validCount = _spec != null &&
                              _selected.Count >= _spec.MinimumCount &&
                              (_spec.MaximumCount < 0 || _selected.Count <= _spec.MaximumCount);

            _countText.color = enoughCandidates ? UiPalette.Cyan : UiPalette.Red;
            _countText.text = BuildCountText(enoughCandidates);
            if (_confirmButton != null)
            {
                _confirmButton.interactable = validCount && enoughCandidates && _onConfirm != null;
            }

            for (int i = 0; i < _tiles.Count; i++)
            {
                SelectionTile tile = _tiles[i];
                bool selected = _selected.Contains(tile.InstanceId);
                if (tile.Background != null)
                {
                    tile.Background.color = selected
                        ? new Color(0.13f, 0.23f, 0.28f, 1f)
                        : new Color(0.085f, 0.12f, 0.17f, 1f);
                }
                if (tile.Outline != null)
                {
                    tile.Outline.enabled = selected;
                }
                if (tile.NameText != null)
                {
                    tile.NameText.color = selected ? UiPalette.Amber : UiPalette.Text;
                }
            }
        }

        private string BuildCountText(bool enoughCandidates)
        {
            if (!enoughCandidates && _spec != null)
            {
                return "可选手牌不足：需要至少 " + _spec.MinimumCount +
                       " 张，当前候选 " + _candidates.Count + " 张";
            }

            string requirement;
            if (_spec.MinimumCount > 0 && _spec.MaximumCount >= 0)
            {
                requirement = "至少 " + _spec.MinimumCount + " 张，最多 " + _spec.MaximumCount + " 张";
            }
            else if (_spec.MinimumCount > 0)
            {
                requirement = "至少 " + _spec.MinimumCount + " 张";
            }
            else if (_spec.MaximumCount >= 0)
            {
                requirement = "最多 " + _spec.MaximumCount + " 张";
                if (_spec.UsesMarkCounter && !_spec.UsesExhaustSelected &&
                    !_spec.NeedsSelectionForRangeFormula)
                {
                    requirement += "（可不选）";
                }
            }
            else
            {
                requirement = "数量不限";
            }
            return "已选 " + _selected.Count + " 张  ·  " + requirement;
        }

        private void BuildTile(ActionInstance candidate)
        {
            ActionDefinition definition = candidate.Definition;
            Color categoryColor = BattleUiVisuals.CategoryColor(definition.Category);

            Image background = UiFactory.CreatePanel(
                "SelectionCard_" + candidate.InstanceId,
                _gridContent,
                new Color(0.085f, 0.12f, 0.17f, 1f),
                true);
            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.ColorTint;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.96f, 0.98f, 1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.84f, 0.88f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.65f, 0.68f, 0.72f, 1f);
            button.colors = colors;
            int capturedId = candidate.InstanceId;
            button.onClick.AddListener(delegate { OnTileClicked(capturedId); });

            Outline outline = background.gameObject.AddComponent<Outline>();
            outline.effectColor = UiPalette.Cyan;
            outline.effectDistance = new Vector2(3f, -3f);
            outline.enabled = false;

            Image accent = UiFactory.CreatePanel("Accent", background.transform, categoryColor, false);
            UiFactory.StretchTop(accent.rectTransform, 0f, 0f, 0f, 4f);

            Image costBadge = UiFactory.CreatePanel("Cost", background.transform, categoryColor, false);
            UiFactory.TopLeft(costBadge.rectTransform, 10f, 10f, 34f, 34f);
            Text costText = UiFactory.CreateText(
                "CostText",
                costBadge.transform,
                CardInfoFormatter.CostPreviewLabel(definition),
                19,
                Color.white,
                TextAnchor.MiddleCenter,
                true);
            UiFactory.FullStretch(costText.rectTransform);

            Text category = UiFactory.CreateText(
                "Category",
                background.transform,
                CardInfoFormatter.CategoryLabel(definition.Category),
                11,
                categoryColor,
                TextAnchor.UpperRight,
                true);
            UiFactory.TopRight(category.rectTransform, 10f, 14f, 140f, 20f);

            Text nameText = UiFactory.CreateText(
                "Name",
                background.transform,
                definition.Name,
                21,
                UiPalette.Text,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(nameText.rectTransform, 10f, 50f, 220f, 40f);
            nameText.resizeTextForBestFit = true;
            nameText.resizeTextMinSize = 10;
            nameText.resizeTextMaxSize = 21;
            nameText.verticalOverflow = VerticalWrapMode.Truncate;

            string description = CardInfoFormatter.Description(definition);
            if (string.IsNullOrEmpty(description))
            {
                description = "（无描述）";
            }
            Text descriptionText = UiFactory.CreateText(
                "Description",
                background.transform,
                description,
                15,
                new Color(0.85f, 0.9f, 0.94f, 1f),
                TextAnchor.UpperLeft,
                false);
            RectTransform descriptionRect = descriptionText.rectTransform;
            descriptionRect.anchorMin = Vector2.zero;
            descriptionRect.anchorMax = Vector2.one;
            descriptionRect.offsetMin = new Vector2(10f, 42f);
            descriptionRect.offsetMax = new Vector2(-10f, -94f);
            descriptionText.resizeTextForBestFit = true;
            descriptionText.resizeTextMinSize = 10;
            descriptionText.resizeTextMaxSize = 15;
            descriptionText.verticalOverflow = VerticalWrapMode.Truncate;

            Text target = UiFactory.CreateText(
                "Target",
                background.transform,
                CardInfoFormatter.TargetModeLabel(definition),
                10,
                UiPalette.Cyan,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.StretchBottom(target.rectTransform, 10f, 10f, 10f, 28f);
            target.horizontalOverflow = HorizontalWrapMode.Overflow;
            target.resizeTextForBestFit = true;
            target.resizeTextMinSize = 7;
            target.resizeTextMaxSize = 10;

            _tiles.Add(new SelectionTile
            {
                InstanceId = candidate.InstanceId,
                Background = background,
                NameText = nameText,
                Outline = outline
            });
        }

        private void OnTileClicked(int instanceId)
        {
            if (_spec == null)
            {
                return;
            }
            if (_selected.Contains(instanceId))
            {
                _selected.Remove(instanceId);
            }
            else if (_spec.MaximumCount >= 0 && _selected.Count >= _spec.MaximumCount)
            {
                if (_spec.MaximumCount == 1)
                {
                    _selected.Clear();
                    _selected.Add(instanceId);
                }
                else
                {
                    return;
                }
            }
            else
            {
                _selected.Add(instanceId);
            }
            RefreshSelectionState();
        }

        private void OnViewBattlefieldClicked()
        {
            if (_targetPromptMode)
            {
                return;
            }
            _selectorVisible = false;
            _dim.gameObject.SetActive(false);
            _panel.gameObject.SetActive(false);
            _previewBar.gameObject.SetActive(true);
            _previewBackButton.gameObject.SetActive(true);
            _previewCancelButton.gameObject.SetActive(true);
            _previewText.text = BuildPreviewText();
        }

        private void OnPreviewBackClicked()
        {
            if (_targetPromptMode)
            {
                return;
            }
            _selectorVisible = true;
            _dim.gameObject.SetActive(true);
            _panel.gameObject.SetActive(true);
            _previewBar.gameObject.SetActive(false);
        }

        private void OnPreviewCancelClicked()
        {
            if (_onCancel != null)
            {
                _onCancel();
            }
        }

        private string BuildPreviewText()
        {
            string sourceName = _source != null && _source.Definition != null
                ? _source.Definition.Name
                : "行动";
            return "选牌中：为「" + sourceName + "」选择手牌  ·  已选 " + _selected.Count +
                   " 张  ·  点击「返回选牌」继续";
        }

        private void OnConfirmClicked()
        {
            if (_spec == null || _onConfirm == null)
            {
                return;
            }
            if (_selected.Count < _spec.MinimumCount ||
                (_spec.MaximumCount >= 0 && _selected.Count > _spec.MaximumCount))
            {
                return;
            }

            var ids = new List<int>();
            for (int i = 0; i < _candidates.Count; i++)
            {
                if (_selected.Contains(_candidates[i].InstanceId))
                {
                    ids.Add(_candidates[i].InstanceId);
                }
            }
            _onConfirm(ids);
        }

        private void OnCancelClicked()
        {
            if (_onCancel != null)
            {
                _onCancel();
            }
        }
    }
}
