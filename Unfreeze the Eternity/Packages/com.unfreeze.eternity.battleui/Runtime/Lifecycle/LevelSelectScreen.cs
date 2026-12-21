using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Unfreeze.Eternity.Run;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>
    /// Level-select screen. Progress is backed by the placeholder LifecycleRunState until the
    /// run-flow session supplies a real progression source.
    /// </summary>
    public sealed class LevelSelectScreen : MonoBehaviour
    {
        private const float CardWidth = 298f;
        private const float CardHeight = 360f;
        private const float CardGap = 28f;

        public void Initialize()
        {
            BuildBackground();
            BuildHeader();
            IReadOnlyList<LifecycleLevelInfo> levels = LifecycleRunState.GetLevels();
            BuildLevelCards(levels);
            BuildFooter(levels);
        }

        private void BuildBackground()
        {
            Image background = UiFactory.CreatePanel("Background", transform, UiPalette.Background, false);
            UiFactory.FullStretch(background.rectTransform);

            Image headerBand = UiFactory.CreatePanel(
                "HeaderBand",
                transform,
                new Color(0.035f, 0.055f, 0.082f, 0.92f),
                false);
            UiFactory.TopLeft(headerBand.rectTransform, 0f, 0f, 1920f, 250f);

            Image accent = UiFactory.CreatePanel("HeaderAccent", transform, UiPalette.Cyan, false);
            UiFactory.TopLeft(accent.rectTransform, 142f, 122f, 88f, 6f);

            Image bandLine = UiFactory.CreatePanel(
                "HeaderLine",
                transform,
                new Color(0.16f, 0.25f, 0.32f, 0.9f),
                false);
            UiFactory.TopLeft(bandLine.rectTransform, 0f, 246f, 1920f, 2f);
        }

        private void BuildHeader()
        {
            Text title = UiFactory.CreateText(
                "Title",
                transform,
                "选择关卡",
                52,
                UiPalette.Text,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(title.rectTransform, 138f, 100f, 700f, 72f);

            int cleared = 0;
            IReadOnlyList<LifecycleLevelInfo> currentLevels = LifecycleRunState.GetLevels();
            for (int i = 0; i < currentLevels.Count; i++)
            {
                if (currentLevels[i].Cleared)
                {
                    cleared++;
                }
            }
            Text subtitle = UiFactory.CreateText(
                "Subtitle",
                transform,
                "本次闯关  ·  已通关 " + cleared + " / " + LifecycleRunState.LevelCount +
                "  ·  完成关卡后解锁下一关",
                17,
                UiPalette.Muted,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(subtitle.rectTransform, 144f, 170f, 1000f, 30f);

            Text currency = UiFactory.CreateText(
                "Currency",
                transform,
                RunSession.HasActiveRun
                    ? "货币  " + RunSession.Current.Currency
                    : "尚无当前闯关",
                22,
                UiPalette.Amber,
                TextAnchor.MiddleRight,
                true);
            UiFactory.TopRight(currency.rectTransform, 42f, 36f, 320f, 48f);
        }

        private void BuildLevelCards(IReadOnlyList<LifecycleLevelInfo> levels)
        {
            float totalWidth = levels.Count * CardWidth + Mathf.Max(0, levels.Count - 1) * CardGap;
            float startX = (1920f - totalWidth) * 0.5f;
            for (int i = 0; i < levels.Count; i++)
            {
                LifecycleLevelInfo level = levels[i];
                float x = startX + i * (CardWidth + CardGap);
                BuildLevelCard(level, x, 326f);
            }
        }

        private void BuildLevelCard(LifecycleLevelInfo level, float x, float y)
        {
            bool unlocked = level.Unlocked;
            bool cleared = level.Cleared;
            Color background = unlocked
                ? new Color(0.095f, 0.14f, 0.19f, 1f)
                : new Color(0.05f, 0.07f, 0.1f, 0.94f);
            Color accent = !unlocked
                ? new Color(0.26f, 0.31f, 0.36f, 0.75f)
                : cleared
                    ? UiPalette.Green
                    : UiPalette.Cyan;
            Color titleColor = unlocked ? UiPalette.Text : UiPalette.Muted;

            Image card = UiFactory.CreatePanel("LevelCard_" + level.Index, transform, background, true);
            UiFactory.TopLeft(card.rectTransform, x, y, CardWidth, CardHeight);

            Button button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card;
            button.interactable = unlocked;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (unlocked)
            {
                button.transition = Selectable.Transition.ColorTint;
                ColorBlock colors = button.colors;
                colors.normalColor = new Color(0.96f, 0.96f, 0.96f, 1f);
                colors.highlightedColor = Color.white;
                colors.pressedColor = new Color(0.78f, 0.82f, 0.86f, 1f);
                colors.selectedColor = Color.white;
                colors.disabledColor = Color.white;
                button.colors = colors;
            }
            else
            {
                button.transition = Selectable.Transition.None;
            }

            int capturedLevel = level.Index;
            if (unlocked)
            {
                button.onClick.AddListener(() => OnLevelClicked(capturedLevel));
            }

            Image accentBar = UiFactory.CreatePanel("Accent", card.transform, accent, false);
            UiFactory.StretchTop(accentBar.rectTransform, 0f, 0f, 0f, 5f);

            Text index = UiFactory.CreateText(
                "Index",
                card.transform,
                level.Index.ToString("00"),
                64,
                accent,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(index.rectTransform, 22f, 24f, 180f, 74f);
            index.color = unlocked ? accent : new Color(0.3f, 0.36f, 0.42f, 1f);

            string stateText;
            Color stateColor;
            if (!unlocked)
            {
                stateText = "未解锁";
                stateColor = UiPalette.Muted;
            }
            else if (cleared)
            {
                stateText = "已完成";
                stateColor = UiPalette.Green;
            }
            else if (level.IsCurrent)
            {
                stateText = "当前关卡";
                stateColor = UiPalette.Amber;
            }
            else
            {
                stateText = "可进入";
                stateColor = UiPalette.Cyan;
            }
            Text state = UiFactory.CreateText(
                "State",
                card.transform,
                stateText,
                14,
                stateColor,
                TextAnchor.MiddleRight,
                true);
            UiFactory.TopRight(state.rectTransform, 22f, 30f, 140f, 24f);

            Text levelTitle = UiFactory.CreateText(
                "LevelTitle",
                card.transform,
                level.DisplayName,
                27,
                titleColor,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(levelTitle.rectTransform, 24f, 124f, CardWidth - 48f, 42f);

            Text subtitleText = UiFactory.CreateText(
                "LevelSubtitle",
                card.transform,
                level.Subtitle,
                15,
                unlocked ? UiPalette.Muted : new Color(0.4f, 0.46f, 0.52f, 1f),
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(subtitleText.rectTransform, 24f, 168f, CardWidth - 48f, 26f);

            Image divider = UiFactory.CreatePanel(
                "Divider",
                card.transform,
                new Color(0.25f, 0.32f, 0.39f, 0.55f),
                false);
            UiFactory.TopLeft(divider.rectTransform, 24f, 214f, CardWidth - 48f, 2f);

            Text call = UiFactory.CreateText(
                "CallToAction",
                card.transform,
                !unlocked
                    ? "完成上一关后解锁"
                    : cleared
                        ? "再次进入"
                        : "点击进入",
                15,
                !unlocked ? UiPalette.Muted : accent,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.StretchBottom(call.rectTransform, 24f, 24f, 24f, 28f);
            call.horizontalOverflow = HorizontalWrapMode.Overflow;

            if (unlocked)
            {
                Image bottomLine = UiFactory.CreatePanel(
                    "HoverLine",
                    card.transform,
                    new Color(0.35f, 0.83f, 0.86f, 0.5f),
                    false);
                UiFactory.StretchBottom(bottomLine.rectTransform, 0f, 0f, 0f, 3f);
                bottomLine.gameObject.SetActive(false);
                var hover = card.gameObject.AddComponent<LevelCardHover>();
                hover.HoverLine = bottomLine.gameObject;
            }
        }

        private void BuildFooter(IReadOnlyList<LifecycleLevelInfo> levels)
        {
            Button back = UiFactory.CreateButton(
                "Back",
                transform,
                "返回标题",
                new Color(0.13f, 0.19f, 0.25f, 1f),
                UiPalette.Text);
            UiFactory.BottomLeft((RectTransform)back.transform, 142f, 44f, 220f, 56f);
            back.onClick.AddListener(OnBackClicked);

            Button console = UiFactory.CreateButton(
                "DeckConsole",
                transform,
                "构筑控制台",
                new Color(0.12f, 0.28f, 0.32f, 1f),
                UiPalette.Cyan);
            UiFactory.BottomLeft((RectTransform)console.transform, 380f, 44f, 240f, 56f);
            console.onClick.AddListener(DeckConsoleOverlay.Open);

            Text note = UiFactory.CreateText(
                "PlaceholderNote",
                transform,
                "关卡内容与解锁进度暂为占位；关卡调用统一进入 BattleTest1",
                13,
                UiPalette.Muted,
                TextAnchor.MiddleRight,
                false);
            UiFactory.BottomRight(note.rectTransform, 40f, 54f, 900f, 30f);
        }

        private void OnLevelClicked(int levelIndex)
        {
            RunSession.EnsureTestRun();
            if (!LifecycleRunState.TrySetCurrentLevel(levelIndex))
            {
                return;
            }
            LifecycleSceneNavigator.LoadBattlePlaceholder();
        }

        private void OnBackClicked()
        {
            LifecycleSceneNavigator.LoadStartMenu();
        }
    }

    /// <summary>Tiny hover helper for the level cards; keeps the card's bottom line visible.</summary>
    public sealed class LevelCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public GameObject HoverLine;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (HoverLine != null)
            {
                HoverLine.SetActive(true);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (HoverLine != null)
            {
                HoverLine.SetActive(false);
            }
        }
    }
}
