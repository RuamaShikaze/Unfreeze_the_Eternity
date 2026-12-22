using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>
    /// In-battle inspection modal for the draw, discard and exhaust piles. Cards are sorted by
    /// catalog id instead of pile position, so the viewer never reveals the draw order.
    /// </summary>
    public sealed class BattlePilePanel : MonoBehaviour
    {
        private BattleUiController _owner;
        private Image _accent;
        private Text _title;
        private Text _subtitle;
        private ScrollRect _scroll;
        private RectTransform _content;
        private bool _open;

        public bool IsOpen
        {
            get { return _open; }
        }

        internal static BattlePilePanel Create(Transform parent, BattleUiController owner)
        {
            RectTransform rect = UiFactory.CreateRect("BattlePilePanel", parent);
            UiFactory.FullStretch(rect);
            BattlePilePanel panel = rect.gameObject.AddComponent<BattlePilePanel>();
            panel.Build(owner);
            rect.gameObject.SetActive(false);
            return panel;
        }

        private void Build(BattleUiController owner)
        {
            _owner = owner;

            Image dim = UiFactory.CreatePanel("Dim", transform, new Color(0f, 0f, 0f, 0.75f), true);
            UiFactory.FullStretch(dim.rectTransform);

            Image panel = UiFactory.CreatePanel("Panel", transform, UiPalette.PanelRaised, true);
            UiFactory.Anchor(
                panel.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(1180f, 790f));

            _accent = UiFactory.CreatePanel("Accent", panel.transform, UiPalette.Cyan, false);
            UiFactory.StretchTop(_accent.rectTransform, 0f, 0f, 0f, 4f);

            _title = UiFactory.CreateText(
                "Title",
                panel.transform,
                "牌堆",
                34,
                UiPalette.Cyan,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(_title.rectTransform, 28f, 20f, 500f, 48f);

            _subtitle = UiFactory.CreateText(
                "Subtitle",
                panel.transform,
                string.Empty,
                15,
                UiPalette.Muted,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(_subtitle.rectTransform, 30f, 72f, 900f, 26f);

            Button close = UiFactory.CreateButton(
                "Close",
                panel.transform,
                "关闭",
                new Color(0.17f, 0.24f, 0.31f, 1f),
                UiPalette.Text);
            UiFactory.TopRight((RectTransform)close.transform, 22f, 22f, 156f, 48f);
            close.onClick.AddListener(OnCloseClicked);

            RectTransform scrollRect = UiFactory.CreateRect("PileScroll", panel.transform);
            UiFactory.TopLeft(scrollRect, 26f, 112f, 1128f, 620f);
            _scroll = scrollRect.gameObject.AddComponent<ScrollRect>();

            Image viewportImage = UiFactory.CreatePanel(
                "Viewport",
                scrollRect,
                new Color(0.025f, 0.035f, 0.05f, 0.38f),
                true);
            UiFactory.FullStretch(viewportImage.rectTransform);
            RectMask2D mask = viewportImage.gameObject.AddComponent<RectMask2D>();
            mask.padding = Vector4.zero;

            _content = UiFactory.CreateRect("Content", viewportImage.transform);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 10f;
            layout.padding = new RectOffset(12, 12, 12, 12);

            ContentSizeFitter fitter = _content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll.viewport = viewportImage.rectTransform;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 36f;

            Text hint = UiFactory.CreateText(
                "Hint",
                panel.transform,
                "Esc 关闭",
                13,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            UiFactory.TopCenter(hint.rectTransform, 0f, 746f, 800f, 26f);
        }

        internal void Show(CardZone zone, IReadOnlyList<ActionInstance> cards)
        {
            _open = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();

            Color accent = PileColor(zone);
            _accent.color = accent;
            _title.color = accent;
            _title.text = PileTitle(zone);

            var displayCards = new List<ActionInstance>();
            if (cards != null)
            {
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i] != null && cards[i].Definition != null)
                    {
                        displayCards.Add(cards[i]);
                    }
                }
            }
            _subtitle.text = "共 " + displayCards.Count + " 张  ·  牌堆顺序不显示";
            ClearContent();

            if (displayCards.Count == 0)
            {
                AddEmptyState("这个牌堆是空的");
            }
            else
            {
                displayCards.Sort(CompareForDisplay);
                for (int i = 0; i < displayCards.Count; i++)
                {
                    BuildCardEntry(displayCards[i]);
                }
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            _scroll.verticalNormalizedPosition = 1f;
        }

        public void Hide()
        {
            _open = false;
            gameObject.SetActive(false);
        }

        private void OnCloseClicked()
        {
            if (_owner != null)
            {
                _owner.ClosePileView();
            }
        }

        private void ClearContent()
        {
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                GameObject child = _content.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        private void AddEmptyState(string message)
        {
            Text empty = UiFactory.CreateText(
                "Empty",
                _content,
                message,
                20,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            LayoutElement layout = empty.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 72f;
            layout.preferredWidth = 900f;
        }

        private void BuildCardEntry(ActionInstance card)
        {
            ActionDefinition definition = card.Definition;
            Image row = UiFactory.CreatePanel(
                "PileCard_" + card.InstanceId,
                _content,
                new Color(0.065f, 0.095f, 0.13f, 0.92f),
                false);
            RectTransform rowRect = row.rectTransform;
            rowRect.anchorMin = new Vector2(0f, 1f);
            rowRect.anchorMax = new Vector2(0f, 1f);
            rowRect.pivot = new Vector2(0f, 1f);
            rowRect.sizeDelta = new Vector2(0f, 108f);

            LayoutElement rowLayout = row.gameObject.AddComponent<LayoutElement>();
            rowLayout.preferredHeight = 108f;
            rowLayout.minHeight = 108f;
            rowLayout.flexibleHeight = 0f;

            Image categoryBar = UiFactory.CreatePanel(
                "Category",
                row.transform,
                BattleUiVisuals.CategoryColor(definition.Category),
                false);
            UiFactory.TopLeft(categoryBar.rectTransform, 0f, 0f, 4f, 108f);

            Text name = UiFactory.CreateText(
                "Name",
                row.transform,
                definition.Name,
                20,
                UiPalette.Text,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(name.rectTransform, 20f, 8f, 380f, 32f);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 12;
            name.resizeTextMaxSize = 20;

            string metaText = "费用 " + CardInfoFormatter.CostLabel(_owner != null ? _owner.Engine : null, card) +
                              "  ·  " + CardInfoFormatter.CategoryLabel(definition.Category) +
                              "  ·  " + CardInfoFormatter.TargetModeLabel(definition);
            Text meta = UiFactory.CreateText(
                "Meta",
                row.transform,
                metaText,
                12,
                UiPalette.Cyan,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(meta.rectTransform, 20f, 42f, 390f, 22f);
            meta.resizeTextForBestFit = true;
            meta.resizeTextMinSize = 9;
            meta.resizeTextMaxSize = 12;

            string tagsText = CardInfoFormatter.TagLine(card, _owner != null ? _owner.CounterModule : null);
            string referenceNames = CardInfoFormatter.ReferenceNames(
                CardInfoFormatter.GetReferencedCards(definition));
            if (!string.IsNullOrEmpty(referenceNames))
            {
                string referenceTag = "引用·" + referenceNames;
                tagsText = string.IsNullOrEmpty(tagsText) ? referenceTag : tagsText + " · " + referenceTag;
            }
            Text tags = UiFactory.CreateText(
                "Tags",
                row.transform,
                tagsText,
                12,
                CardInfoFormatter.IsMarked(card, _owner != null ? _owner.CounterModule : null)
                    ? UiPalette.Purple
                    : UiPalette.Amber,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(tags.rectTransform, 20f, 68f, 390f, 26f);
            tags.resizeTextForBestFit = true;
            tags.resizeTextMinSize = 8;
            tags.resizeTextMaxSize = 12;
            tags.verticalOverflow = VerticalWrapMode.Truncate;

            string description = CardInfoFormatter.Description(definition);
            if (string.IsNullOrEmpty(description))
            {
                description = "（无描述）";
            }
            Text descriptionText = UiFactory.CreateText(
                "Description",
                row.transform,
                description,
                15,
                new Color(0.84f, 0.89f, 0.93f, 1f),
                TextAnchor.MiddleLeft,
                false);
            RectTransform descriptionRect = descriptionText.rectTransform;
            descriptionRect.anchorMin = Vector2.zero;
            descriptionRect.anchorMax = Vector2.one;
            descriptionRect.offsetMin = new Vector2(430f, 8f);
            descriptionRect.offsetMax = new Vector2(-18f, -8f);
            descriptionText.resizeTextForBestFit = true;
            descriptionText.resizeTextMinSize = 11;
            descriptionText.resizeTextMaxSize = 15;
            descriptionText.lineSpacing = 1.05f;
            descriptionText.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private static int CompareForDisplay(ActionInstance left, ActionInstance right)
        {
            string leftId = left != null && left.Definition != null ? left.Definition.Id : string.Empty;
            string rightId = right != null && right.Definition != null ? right.Definition.Id : string.Empty;
            int byId = string.CompareOrdinal(leftId, rightId);
            if (byId != 0)
            {
                return byId;
            }
            int leftInstance = left != null ? left.InstanceId : 0;
            int rightInstance = right != null ? right.InstanceId : 0;
            return leftInstance.CompareTo(rightInstance);
        }

        private static string PileTitle(CardZone zone)
        {
            switch (zone)
            {
                case CardZone.Draw:
                    return "抽牌堆";
                case CardZone.Discard:
                    return "弃牌堆";
                case CardZone.Exhaust:
                    return "消耗牌堆";
                default:
                    return "牌堆";
            }
        }

        private static Color PileColor(CardZone zone)
        {
            switch (zone)
            {
                case CardZone.Draw:
                    return UiPalette.Cyan;
                case CardZone.Discard:
                    return UiPalette.Amber;
                case CardZone.Exhaust:
                    return UiPalette.Purple;
                default:
                    return UiPalette.Text;
            }
        }
    }
}
