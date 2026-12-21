using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.Run;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>
    /// Level-clear reward window. It renders the current run's pending RewardOffer and reports
    /// the chosen option index; the run-flow package owns claim and deck mutation.
    /// </summary>
    public sealed class BattleRewardPanel : MonoBehaviour
    {
        private const float PanelWidth = 1240f;
        private const float PanelHeight = 720f;
        private const float CardsTop = 176f;
        private const float CardsAreaHeight = 336f;
        private const float CardGap = 22f;
        private const float MaxCardsWidth = 1120f;

        private sealed class RewardTile
        {
            public int Index;
            public Image Background;
            public Text NameText;
            public Outline Outline;
        }

        private RewardOffer _offer;
        private Func<int, bool> _onConfirm;
        private RectTransform _cardsArea;
        private Button _confirmButton;
        private Text _titleText;
        private Text _subtitleText;
        private Text _currencyText;
        private Text _promptText;
        private readonly List<RewardTile> _tiles = new List<RewardTile>();
        private int _selectedIndex = -1;
        private bool _open;

        public bool IsOpen
        {
            get { return _open; }
        }

        internal static BattleRewardPanel Create(Transform parent)
        {
            RectTransform rect = UiFactory.CreateRect("BattleRewardPanel", parent);
            UiFactory.FullStretch(rect);
            BattleRewardPanel panel = rect.gameObject.AddComponent<BattleRewardPanel>();
            panel.Build();
            rect.gameObject.SetActive(false);
            return panel;
        }

        private void Build()
        {
            Image dim = UiFactory.CreatePanel("Dim", transform, new Color(0f, 0f, 0f, 0.78f), true);
            UiFactory.FullStretch(dim.rectTransform);

            Image panel = UiFactory.CreatePanel("Panel", transform, UiPalette.PanelRaised, true);
            UiFactory.Anchor(
                panel.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(PanelWidth, PanelHeight));

            Image accent = UiFactory.CreatePanel("Accent", panel.transform, UiPalette.Amber, false);
            UiFactory.StretchTop(accent.rectTransform, 0f, 0f, 0f, 4f);

            _titleText = UiFactory.CreateText(
                "Title",
                panel.transform,
                "关卡奖励",
                42,
                UiPalette.Amber,
                TextAnchor.MiddleCenter,
                true);
            UiFactory.TopCenter(_titleText.rectTransform, 0f, 24f, 600f, 58f);

            _subtitleText = UiFactory.CreateText(
                "Subtitle",
                panel.transform,
                string.Empty,
                15,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            UiFactory.TopCenter(_subtitleText.rectTransform, 0f, 82f, 900f, 26f);

            _currencyText = UiFactory.CreateText(
                "Currency",
                panel.transform,
                string.Empty,
                24,
                UiPalette.Amber,
                TextAnchor.MiddleRight,
                true);
            UiFactory.TopRight(_currencyText.rectTransform, 30f, 30f, 360f, 46f);

            _promptText = UiFactory.CreateText(
                "Prompt",
                panel.transform,
                string.Empty,
                17,
                UiPalette.Text,
                TextAnchor.MiddleCenter,
                false);
            UiFactory.TopCenter(_promptText.rectTransform, 0f, 122f, 900f, 28f);

            _cardsArea = UiFactory.CreateRect("Cards", panel.transform);
            UiFactory.TopLeft(_cardsArea, 0f, CardsTop, PanelWidth, CardsAreaHeight);

            _confirmButton = UiFactory.CreateButton(
                "Confirm",
                panel.transform,
                "领取奖励并返回选关",
                UiPalette.Amber,
                new Color(0.08f, 0.09f, 0.11f, 1f));
            UiFactory.TopCenter((RectTransform)_confirmButton.transform, 0f, 548f, 360f, 64f);
            _confirmButton.onClick.AddListener(OnConfirmClicked);
        }

        public void Show(RewardOffer offer, string subtitle, Func<int, bool> onConfirm)
        {
            _offer = offer;
            _onConfirm = onConfirm;
            _open = true;
            _selectedIndex = -1;
            ClearCardsArea();

            _titleText.text = "关卡奖励";
            _subtitleText.text = subtitle ?? string.Empty;
            _currencyText.text = "货币  +" + (_offer != null ? _offer.CurrencyAmount : 0);
            _promptText.text = "选择 1 张加入本次闯关构筑";

            BuildCards();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            UpdateSelectionVisuals();
            UpdateConfirmState();
        }

        public void Hide()
        {
            _open = false;
            gameObject.SetActive(false);
        }

        private void ClearCardsArea()
        {
            _tiles.Clear();
            for (int i = _cardsArea.childCount - 1; i >= 0; i--)
            {
                GameObject child = _cardsArea.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        private void BuildCards()
        {
            if (_offer == null || _offer.Options.Count == 0)
            {
                Text empty = UiFactory.CreateText(
                    "NoCards",
                    _cardsArea,
                    "本次没有卡牌奖励",
                    20,
                    UiPalette.Muted,
                    TextAnchor.MiddleCenter,
                    false);
                UiFactory.Anchor(
                    empty.rectTransform,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    Vector2.zero,
                    new Vector2(500f, 50f));
                return;
            }

            int count = _offer.Options.Count;
            float cardWidth = Mathf.Min(
                240f,
                (MaxCardsWidth - (count - 1) * CardGap) / Mathf.Max(1, count));
            cardWidth = Mathf.Max(120f, cardWidth);
            float cardHeight = cardWidth * 1.4f;
            float totalWidth = count * cardWidth + (count - 1) * CardGap;
            float startX = (PanelWidth - totalWidth) * 0.5f;
            float top = (CardsAreaHeight - cardHeight) * 0.5f;

            for (int i = 0; i < count; i++)
            {
                BuildTile(
                    _offer.Options[i],
                    i,
                    startX + i * (cardWidth + CardGap),
                    top,
                    cardWidth,
                    cardHeight);
            }
        }

        private void BuildTile(RewardOption option, int index, float x, float top, float width, float height)
        {
            RuntimeActionInfo info = option.Info;
            Color accentColor = BattleUiVisuals.CategoryColor(info.Category);

            Image background = UiFactory.CreatePanel(
                "RewardCard_" + info.Id + "_" + index,
                _cardsArea,
                new Color(0.085f, 0.12f, 0.17f, 1f),
                true);
            RectTransform rect = background.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -top);

            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.ColorTint;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.82f, 0.85f, 0.88f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.65f, 0.68f, 0.72f, 1f);
            button.colors = colors;
            int capturedIndex = index;
            button.onClick.AddListener(() => OnTileClicked(capturedIndex));

            Outline outline = background.gameObject.AddComponent<Outline>();
            outline.effectColor = UiPalette.Cyan;
            outline.effectDistance = new Vector2(3f, -3f);
            outline.enabled = false;

            Image accent = UiFactory.CreatePanel("Accent", background.transform, accentColor, false);
            UiFactory.StretchTop(accent.rectTransform, 0f, 0f, 0f, 4f);

            Image costBadge = UiFactory.CreatePanel("Cost", background.transform, accentColor, false);
            UiFactory.TopLeft(costBadge.rectTransform, 10f, 12f, 36f, 36f);
            Text costText = UiFactory.CreateText(
                "CostText",
                costBadge.transform,
                !string.IsNullOrEmpty(info.CostDisplay) ? info.CostDisplay : "?",
                20,
                Color.white,
                TextAnchor.MiddleCenter,
                true);
            UiFactory.FullStretch(costText.rectTransform);
            costText.resizeTextForBestFit = true;
            costText.resizeTextMinSize = 10;
            costText.resizeTextMaxSize = 20;

            Text category = UiFactory.CreateText(
                "Category",
                background.transform,
                CardInfoFormatter.CategoryLabel(info.Category),
                11,
                accentColor,
                TextAnchor.UpperRight,
                true);
            UiFactory.TopRight(category.rectTransform, 10f, 15f, Mathf.Max(70f, width - 90f), 20f);

            Text nameText = UiFactory.CreateText(
                "Name",
                background.transform,
                info.NameZh,
                22,
                UiPalette.Text,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(nameText.rectTransform, 10f, 54f, width - 20f, 42f);
            nameText.resizeTextForBestFit = true;
            nameText.resizeTextMinSize = 10;
            nameText.resizeTextMaxSize = 22;
            nameText.verticalOverflow = VerticalWrapMode.Truncate;

            string description = info.Description;
            if (string.IsNullOrEmpty(description))
            {
                description = "（无描述）";
            }
            Text descriptionText = UiFactory.CreateText(
                "Description",
                background.transform,
                description,
                12,
                new Color(0.86f, 0.9f, 0.94f, 1f),
                TextAnchor.UpperLeft,
                false);
            RectTransform descriptionRect = descriptionText.rectTransform;
            descriptionRect.anchorMin = Vector2.zero;
            descriptionRect.anchorMax = Vector2.one;
            descriptionRect.offsetMin = new Vector2(12f, 68f);
            descriptionRect.offsetMax = new Vector2(-12f, -104f);
            descriptionText.resizeTextForBestFit = true;
            descriptionText.resizeTextMinSize = 7;
            descriptionText.resizeTextMaxSize = 12;
            descriptionText.lineSpacing = 1.0f;
            descriptionText.verticalOverflow = VerticalWrapMode.Truncate;

            Text target = UiFactory.CreateText(
                "Target",
                background.transform,
                CardInfoFormatter.TargetModeLabel(info),
                11,
                UiPalette.Cyan,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.StretchBottom(target.rectTransform, 10f, 10f, 30f, 26f);
            target.horizontalOverflow = HorizontalWrapMode.Overflow;
            target.resizeTextForBestFit = true;
            target.resizeTextMinSize = 7;
            target.resizeTextMaxSize = 11;

            _tiles.Add(new RewardTile
            {
                Index = index,
                Background = background,
                NameText = nameText,
                Outline = outline
            });
        }

        private void OnTileClicked(int index)
        {
            if (_offer == null || index < 0 || index >= _offer.Options.Count)
            {
                return;
            }
            _selectedIndex = _selectedIndex == index ? -1 : index;
            UpdateSelectionVisuals();
            UpdateConfirmState();
        }

        private void UpdateSelectionVisuals()
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                RewardTile tile = _tiles[i];
                bool selected = tile.Index == _selectedIndex;
                if (tile.Background != null)
                {
                    tile.Background.color = selected
                        ? new Color(0.13f, 0.21f, 0.26f, 1f)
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

        private void UpdateConfirmState()
        {
            if (_confirmButton == null)
            {
                return;
            }
            _confirmButton.interactable = _offer != null &&
                                          _selectedIndex >= 0 &&
                                          _selectedIndex < _offer.Options.Count;
        }

        private void OnConfirmClicked()
        {
            if (_offer == null || _selectedIndex < 0 || _selectedIndex >= _offer.Options.Count)
            {
                return;
            }

            Func<int, bool> callback = _onConfirm;
            if (callback != null)
            {
                callback(_selectedIndex);
            }
            else
            {
                Hide();
            }
        }
    }
}
