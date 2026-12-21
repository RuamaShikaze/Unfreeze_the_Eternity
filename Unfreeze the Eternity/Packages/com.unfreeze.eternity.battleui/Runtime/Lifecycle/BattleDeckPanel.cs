using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.Run;

namespace Unfreeze.Eternity.BattleUI
{
    internal sealed class DeckCardEntry
    {
        public RuntimeActionInfo Info;
        public int Count;
    }

    /// <summary>Current-run deck viewer opened from the button left of Pause.</summary>
    public sealed class BattleDeckPanel : MonoBehaviour
    {
        private BattleUiController _owner;
        private RectTransform _content;
        private ScrollRect _scroll;
        private Text _subtitle;
        private bool _open;
        private RunDeck _watchedDeck;
        private bool _deckSubscribed;

        public bool IsOpen
        {
            get { return _open; }
        }

        internal static BattleDeckPanel Create(Transform parent, BattleUiController owner)
        {
            RectTransform rect = UiFactory.CreateRect("BattleDeckPanel", parent);
            UiFactory.FullStretch(rect);
            BattleDeckPanel panel = rect.gameObject.AddComponent<BattleDeckPanel>();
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

            Image accent = UiFactory.CreatePanel("Accent", panel.transform, UiPalette.Cyan, false);
            UiFactory.StretchTop(accent.rectTransform, 0f, 0f, 0f, 4f);

            Text title = UiFactory.CreateText(
                "Title",
                panel.transform,
                "本次闯关构筑",
                34,
                UiPalette.Amber,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(title.rectTransform, 28f, 20f, 500f, 48f);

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

            Button console = UiFactory.CreateButton(
                "Console",
                panel.transform,
                "控制台",
                new Color(0.12f, 0.28f, 0.32f, 1f),
                UiPalette.Cyan);
            UiFactory.TopRight((RectTransform)console.transform, 188f, 22f, 190f, 48f);
            console.onClick.AddListener(DeckConsoleOverlay.Open);

            RectTransform scrollRect = UiFactory.CreateRect("DeckScroll", panel.transform);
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
                "本次闯关构筑  ·  控制台 F9  ·  Esc 关闭",
                13,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            UiFactory.TopCenter(hint.rectTransform, 0f, 746f, 800f, 26f);
        }

        internal void Show(IReadOnlyList<DeckCardEntry> entries, string subtitle)
        {
            _open = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            AttachDeckWatch();
            _subtitle.text = subtitle ?? string.Empty;
            ClearContent();

            if (entries == null || entries.Count == 0)
            {
                AddEmptyState("当前没有闯关牌组数据");
            }
            else
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i] != null && entries[i].Info != null)
                    {
                        BuildEntry(entries[i]);
                    }
                }
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            _scroll.verticalNormalizedPosition = 1f;
        }

        public void Hide()
        {
            DetachDeckWatch();
            _open = false;
            gameObject.SetActive(false);
        }

        private void AttachDeckWatch()
        {
            RunDeck deck = RunSession.Deck;
            if (object.ReferenceEquals(deck, _watchedDeck) && _deckSubscribed)
            {
                return;
            }
            DetachDeckWatch();
            _watchedDeck = deck;
            if (_watchedDeck != null)
            {
                _watchedDeck.Changed += OnDeckChanged;
                _deckSubscribed = true;
            }
        }

        private void DetachDeckWatch()
        {
            if (_deckSubscribed && _watchedDeck != null)
            {
                _watchedDeck.Changed -= OnDeckChanged;
            }
            _watchedDeck = null;
            _deckSubscribed = false;
        }

        private void OnDeckChanged(object sender, RunDeckChangedEventArgs args)
        {
            if (_open && _owner != null)
            {
                _owner.RefreshDeckView();
            }
        }

        private void OnDestroy()
        {
            DetachDeckWatch();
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
                18,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            LayoutElement layout = empty.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 72f;
            layout.preferredWidth = 900f;
        }

        private void BuildEntry(DeckCardEntry entry)
        {
            RuntimeActionInfo info = entry.Info;
            Image row = UiFactory.CreatePanel(
                "DeckRow_" + info.Id,
                _content,
                new Color(0.065f, 0.095f, 0.13f, 0.92f),
                false);
            RectTransform rowRect = row.rectTransform;
            rowRect.anchorMin = new Vector2(0f, 1f);
            rowRect.anchorMax = new Vector2(0f, 1f);
            rowRect.pivot = new Vector2(0f, 1f);
            rowRect.sizeDelta = new Vector2(0f, 84f);

            LayoutElement rowLayout = row.gameObject.AddComponent<LayoutElement>();
            rowLayout.preferredHeight = 84f;
            rowLayout.minHeight = 84f;
            rowLayout.flexibleHeight = 0f;

            Image categoryBar = UiFactory.CreatePanel(
                "Category",
                row.transform,
                BattleUiVisuals.CategoryColor(info.Category),
                false);
            UiFactory.TopLeft(categoryBar.rectTransform, 0f, 0f, 4f, 84f);

            Text count = UiFactory.CreateText(
                "Count",
                row.transform,
                "×" + entry.Count,
                23,
                UiPalette.Amber,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(count.rectTransform, 18f, 18f, 72f, 42f);

            Text name = UiFactory.CreateText(
                "Name",
                row.transform,
                info.NameZh,
                20,
                UiPalette.Text,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(name.rectTransform, 94f, 10f, 320f, 30f);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 12;
            name.resizeTextMaxSize = 20;

            Text meta = UiFactory.CreateText(
                "Meta",
                row.transform,
                "费用 " + info.CostDisplay + "  ·  " +
                CardInfoFormatter.CategoryLabel(info.Category) + "  ·  " +
                CardInfoFormatter.TargetModeLabel(info),
                12,
                UiPalette.Cyan,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(meta.rectTransform, 94f, 42f, 330f, 24f);
            meta.resizeTextForBestFit = true;
            meta.resizeTextMinSize = 8;
            meta.resizeTextMaxSize = 12;

            Text description = UiFactory.CreateText(
                "Description",
                row.transform,
                string.IsNullOrEmpty(info.Description) ? "（无描述）" : info.Description,
                13,
                new Color(0.84f, 0.89f, 0.93f, 1f),
                TextAnchor.MiddleLeft,
                false);
            RectTransform descriptionRect = description.rectTransform;
            descriptionRect.anchorMin = Vector2.zero;
            descriptionRect.anchorMax = Vector2.one;
            descriptionRect.offsetMin = new Vector2(432f, 8f);
            descriptionRect.offsetMax = new Vector2(-16f, -8f);
            description.resizeTextForBestFit = true;
            description.resizeTextMinSize = 8;
            description.resizeTextMaxSize = 13;
            description.lineSpacing = 1.0f;
            description.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private void OnCloseClicked()
        {
            if (_owner != null)
            {
                _owner.CloseDeckView();
            }
        }

    }
}
