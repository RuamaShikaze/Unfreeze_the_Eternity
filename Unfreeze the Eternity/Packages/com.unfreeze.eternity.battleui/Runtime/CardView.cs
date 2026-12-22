using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;

namespace Unfreeze.Eternity.BattleUI
{
    public sealed class CardView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public BattleUiController Owner;
        public ActionInstance Card;
        public RectTransform Rect;
        public CanvasGroup Group;
        public Vector2 HomePosition;
        public bool CanPlay;

        private bool _dragging;
        private int _siblingOnHover;
        private bool _rootRaycastBeforeDrag;
        private bool _rootRaycastChanged;

        public static CardView Create(
            BattleUiController owner,
            ActionInstance card,
            bool canPlay,
            Transform parent)
        {
            Image background = UiFactory.CreatePanel("Card_" + card.InstanceId, parent, new Color(0.09f, 0.13f, 0.18f, 1f), true);
            CardView view = background.gameObject.AddComponent<CardView>();
            view.Owner = owner;
            view.Card = card;
            view.Rect = background.rectTransform;
            view.Rect.anchorMin = new Vector2(0.5f, 0f);
            view.Rect.anchorMax = new Vector2(0.5f, 0f);
            view.Rect.pivot = new Vector2(0.5f, 0.5f);
            view.Rect.sizeDelta = new Vector2(160f, 224f);
            view.Group = background.gameObject.AddComponent<CanvasGroup>();
            view.CanPlay = canPlay;

            ActionDefinition definition = card.Definition;
            CounterModule counter = owner.CounterModule;
            Color categoryColor = BattleUiVisuals.CategoryColor(definition.Category);
            bool marked = CardInfoFormatter.IsMarked(card, counter);

            Image accent = UiFactory.CreatePanel("Accent", background.transform, marked ? UiPalette.Purple : categoryColor, false);
            UiFactory.StretchTop(accent.rectTransform, 0f, 0f, 0f, 4f);

            Image costBadge = UiFactory.CreatePanel(
                "Cost",
                background.transform,
                canPlay ? categoryColor : new Color(0.35f, 0.35f, 0.38f, 1f),
                false);
            UiFactory.TopLeft(costBadge.rectTransform, 7f, 10f, 32f, 32f);
            Text costText = UiFactory.CreateText(
                "CostText",
                costBadge.transform,
                CardInfoFormatter.CostLabel(owner.Engine, card),
                20,
                Color.white,
                TextAnchor.MiddleCenter,
                true);
            UiFactory.FullStretch(costText.rectTransform);
            costText.resizeTextForBestFit = true;
            costText.resizeTextMinSize = 11;
            costText.resizeTextMaxSize = 20;

            Text categoryText = UiFactory.CreateText(
                "Category",
                background.transform,
                CardInfoFormatter.CategoryLabel(definition.Category),
                11,
                categoryColor,
                TextAnchor.UpperRight,
                true);
            UiFactory.TopRight(categoryText.rectTransform, 7f, 9f, 76f, 20f);

            Text nameText = UiFactory.CreateText(
                "Name",
                background.transform,
                definition.Name,
                17,
                canPlay ? UiPalette.Text : UiPalette.Muted,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.StretchTop(nameText.rectTransform, 8f, 8f, 44f, 26f);
            nameText.resizeTextForBestFit = true;
            nameText.resizeTextMinSize = 10;
            nameText.resizeTextMaxSize = 17;

            // Keep the runtime description as authored (including its own line breaks; do not
            // insert extra hard line breaks). The text wraps at the card width. The larger rect
            // and font range keep long descriptions readable instead of shrinking them to the
            // old 8px minimum.
            Text descriptionText = UiFactory.CreateText(
                "Description",
                background.transform,
                CardInfoFormatter.Description(definition),
                16,
                canPlay ? new Color(0.85f, 0.9f, 0.94f, 1f) : new Color(0.55f, 0.6f, 0.65f, 1f),
                TextAnchor.UpperLeft,
                false);
            descriptionText.rectTransform.anchorMin = Vector2.zero;
            descriptionText.rectTransform.anchorMax = Vector2.one;
            descriptionText.rectTransform.offsetMin = new Vector2(8f, 58f);
            descriptionText.rectTransform.offsetMax = new Vector2(-8f, -72f);
            descriptionText.resizeTextForBestFit = true;
            descriptionText.resizeTextMinSize = 10;
            descriptionText.resizeTextMaxSize = 16;

            Text targetText = UiFactory.CreateText(
                "Target",
                background.transform,
                CardInfoFormatter.TargetModeLabel(definition),
                11,
                UiPalette.Cyan,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.StretchBottom(targetText.rectTransform, 8f, 8f, 30f, 24f);
            targetText.horizontalOverflow = HorizontalWrapMode.Overflow;
            targetText.resizeTextForBestFit = true;
            targetText.resizeTextMinSize = 7;
            targetText.resizeTextMaxSize = 11;

            string tagLine = CardInfoFormatter.TagLine(card, counter);
            var references = CardInfoFormatter.GetReferencedCards(definition);
            string referenceNames = CardInfoFormatter.ReferenceNames(references);
            if (!string.IsNullOrEmpty(referenceNames))
            {
                string referenceTag = "引用·" + referenceNames;
                tagLine = string.IsNullOrEmpty(tagLine) ? referenceTag : tagLine + " · " + referenceTag;
            }
            Text tagsText = UiFactory.CreateText(
                "Tags",
                background.transform,
                tagLine,
                11,
                marked ? UiPalette.Purple : UiPalette.Amber,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.StretchBottom(tagsText.rectTransform, 8f, 8f, 6f, 24f);
            tagsText.horizontalOverflow = HorizontalWrapMode.Overflow;

            if (!canPlay)
            {
                background.color = new Color(0.07f, 0.095f, 0.13f, 1f);
                view.Group.alpha = 0.82f;
            }
            return view;
        }

        public void SetHome(Vector2 position)
        {
            HomePosition = position;
            Rect.anchoredPosition = position;
        }

        public void SetCardSize(float width, float height)
        {
            Rect.sizeDelta = new Vector2(width, height);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_dragging)
            {
                return;
            }
            _siblingOnHover = transform.GetSiblingIndex();
            transform.SetAsLastSibling();
            transform.localScale = new Vector3(1.045f, 1.045f, 1f);
            if (Owner != null)
            {
                Owner.CardHovered(this);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_dragging)
            {
                return;
            }
            transform.localScale = Vector3.one;
            RestoreHoverSibling();
            if (Owner != null)
            {
                Owner.CardUnhovered(this);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!CanPlay)
            {
                if (Owner != null)
                {
                    Owner.CardUnplayable(this);
                }
                return;
            }
            _dragging = true;
            transform.SetAsLastSibling();
            transform.localScale = new Vector3(1.08f, 1.08f, 1f);
            Group.blocksRaycasts = false;
            Image rootImage = GetComponent<Image>();
            if (rootImage != null)
            {
                _rootRaycastBeforeDrag = rootImage.raycastTarget;
                rootImage.raycastTarget = false;
                _rootRaycastChanged = true;
            }
            if (Owner != null)
            {
                Owner.BeginCardDrag(this, eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_dragging && Owner != null)
            {
                Owner.UpdateCardDrag(this, eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging)
            {
                return;
            }
            _dragging = false;
            if (Owner != null)
            {
                Owner.EndCardDrag(this, eventData);
            }
            RestoreDragRaycast();
            Group.blocksRaycasts = true;
            transform.localScale = Vector3.one;
            Rect.anchoredPosition = HomePosition;
        }

        public void CancelDrag()
        {
            if (!_dragging)
            {
                return;
            }
            _dragging = false;
            RestoreDragRaycast();
            Group.blocksRaycasts = true;
            transform.localScale = Vector3.one;
            Rect.anchoredPosition = HomePosition;
        }

        private void RestoreHoverSibling()
        {
            if (transform.parent == null)
            {
                return;
            }
            int count = transform.parent.childCount;
            transform.SetSiblingIndex(Mathf.Clamp(_siblingOnHover, 0, count - 1));
        }

        private void RestoreDragRaycast()
        {
            if (!_rootRaycastChanged)
            {
                return;
            }
            Image rootImage = GetComponent<Image>();
            if (rootImage != null)
            {
                rootImage.raycastTarget = _rootRaycastBeforeDrag;
            }
            _rootRaycastChanged = false;
        }
    }
}
