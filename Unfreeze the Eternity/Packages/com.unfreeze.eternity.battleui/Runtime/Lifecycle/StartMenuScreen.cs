using UnityEngine;
using UnityEngine.UI;
using Unfreeze.Eternity.Run;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>
    /// Start screen. Only "开始游戏" is functional in this first pass; the other buttons open
    /// placeholder dialogs.
    /// </summary>
    public sealed class StartMenuScreen : MonoBehaviour
    {
        private LifecycleMessageDialog _dialog;

        public void Initialize()
        {
            BuildBackground();
            BuildMenu();
            BuildRunPanel();
            BuildFooter();
            _dialog = LifecycleMessageDialog.Create(transform);
        }

        private void BuildBackground()
        {
            Image background = UiFactory.CreatePanel("Background", transform, UiPalette.Background, false);
            UiFactory.FullStretch(background.rectTransform);

            Image leftShade = UiFactory.CreatePanel(
                "LeftShade",
                transform,
                new Color(0.035f, 0.055f, 0.08f, 0.92f),
                false);
            UiFactory.TopLeft(leftShade.rectTransform, 0f, 0f, 1000f, 1080f);

            Image accent = UiFactory.CreatePanel("Accent", transform, UiPalette.Cyan, false);
            UiFactory.TopLeft(accent.rectTransform, 0f, 0f, 8f, 1080f);

            Image amberBar = UiFactory.CreatePanel("AmberBar", transform, UiPalette.Amber, false);
            UiFactory.TopLeft(amberBar.rectTransform, 142f, 142f, 92f, 6f);

            Image gridBand = UiFactory.CreatePanel(
                "RightBand",
                transform,
                new Color(0.08f, 0.12f, 0.17f, 0.55f),
                false);
            UiFactory.TopLeft(gridBand.rectTransform, 1000f, 0f, 920f, 1080f);
        }

        private void BuildMenu()
        {
            Text title = UiFactory.CreateText(
                "Title",
                transform,
                "UNFREEZE",
                82,
                UiPalette.Text,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(title.rectTransform, 138f, 154f, 900f, 96f);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 40;
            title.resizeTextMaxSize = 82;

            Text title2 = UiFactory.CreateText(
                "Title2",
                transform,
                "THE ETERNITY",
                44,
                UiPalette.Cyan,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(title2.rectTransform, 142f, 250f, 900f, 58f);
            title2.resizeTextForBestFit = true;
            title2.resizeTextMinSize = 26;
            title2.resizeTextMaxSize = 44;

            Text subtitle = UiFactory.CreateText(
                "Subtitle",
                transform,
                "PROTOTYPE  //  LIFECYCLE UI",
                16,
                UiPalette.Muted,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(subtitle.rectTransform, 146f, 320f, 760f, 30f);

            Button start = UiFactory.CreateButton(
                "StartGame",
                transform,
                "开始游戏",
                UiPalette.Amber,
                new Color(0.08f, 0.09f, 0.11f, 1f));
            UiFactory.TopLeft((RectTransform)start.transform, 142f, 416f, 560f, 88f);
            start.onClick.AddListener(OnStartClicked);

            Button continueButton = UiFactory.CreateButton(
                "ContinueGame",
                transform,
                "继续游戏",
                UiPalette.PanelRaised,
                UiPalette.Text);
            UiFactory.TopLeft((RectTransform)continueButton.transform, 142f, 520f, 560f, 68f);
            continueButton.onClick.AddListener(OnContinueClicked);

            Button saveSelect = UiFactory.CreateButton(
                "SaveSelect",
                transform,
                "存档选择",
                new Color(0.13f, 0.19f, 0.25f, 1f),
                UiPalette.Text);
            UiFactory.TopLeft((RectTransform)saveSelect.transform, 142f, 604f, 272f, 62f);
            saveSelect.onClick.AddListener(OnSaveSelectClicked);

            Button encyclopedia = UiFactory.CreateButton(
                "CardEncyclopedia",
                transform,
                "卡牌百科",
                new Color(0.13f, 0.19f, 0.25f, 1f),
                UiPalette.Text);
            UiFactory.TopLeft((RectTransform)encyclopedia.transform, 430f, 604f, 272f, 62f);
            encyclopedia.onClick.AddListener(OnEncyclopediaClicked);

            Text note = UiFactory.CreateText(
                "PlaceholderNote",
                transform,
                "继续游戏 / 存档选择 / 卡牌百科 当前为占位",
                13,
                UiPalette.Muted,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(note.rectTransform, 146f, 682f, 620f, 26f);
        }

        private void BuildRunPanel()
        {
            Image panel = UiFactory.CreatePanel(
                "RunPanel",
                transform,
                new Color(0.055f, 0.085f, 0.12f, 0.94f),
                false);
            UiFactory.TopLeft(panel.rectTransform, 1120f, 248f, 650f, 528f);

            Image accent = UiFactory.CreatePanel("PanelAccent", panel.transform, UiPalette.Cyan, false);
            UiFactory.StretchTop(accent.rectTransform, 0f, 0f, 0f, 4f);

            Text caption = UiFactory.CreateText(
                "PanelCaption",
                panel.transform,
                "RUN TERMINAL  //  PROTOTYPE",
                14,
                UiPalette.Muted,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.TopLeft(caption.rectTransform, 28f, 24f, 590f, 24f);

            Text heading = UiFactory.CreateText(
                "PanelHeading",
                panel.transform,
                "开始一次闯关",
                32,
                UiPalette.Amber,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(heading.rectTransform, 28f, 54f, 590f, 48f);

            Text body = UiFactory.CreateText(
                "PanelBody",
                panel.transform,
                 "开始游戏  →  选择关卡\n" +
                 "完成关卡  →  三选一奖励  →  解锁下一关\n" +
                 "战斗内：暂停 / 本次闯关构筑\n" +
                 "构筑控制台：F9，或牌组 / 选关按钮\n\n" +
                 "本次闯关牌组、货币与关卡奖励由流程会话提供。\n" +
                "关卡列表与解锁暂为占位，关卡调用统一使用 BattleTest1。\n" +
                "继续游戏、存档选择与卡牌百科暂为占位。",
                16,
                UiPalette.Text,
                TextAnchor.UpperLeft,
                false);
            UiFactory.TopLeft(body.rectTransform, 28f, 118f, 590f, 370f);
            body.lineSpacing = 1.28f;
        }

        private void BuildFooter()
        {
            Text footer = UiFactory.CreateText(
                "Footer",
                transform,
                "LIFECYCLE UI 0.3.0  //  RunSession in memory  //  F9 deck console  //  Level list & saves placeholder",
                12,
                UiPalette.Muted,
                TextAnchor.MiddleLeft,
                false);
            UiFactory.BottomLeft(footer.rectTransform, 146f, 34f, 1100f, 26f);
        }

        private void OnStartClicked()
        {
            // Formal character/save integration will supply a RunStartConfig from the character layer.
            RunSession.StartTestRun();
            LifecycleRunState.ResetLevelProgress();
            LifecycleSceneNavigator.LoadLevelSelect();
        }

        private void OnContinueClicked()
        {
            _dialog.Show(
                "继续游戏",
                "继续游戏依赖角色存档与存档系统。\n\n当前版本只实现了「开始游戏」，该功能为占位。");
        }

        private void OnSaveSelectClicked()
        {
            _dialog.Show(
                "存档选择",
                "存档槽位界面为占位。\n\n" +
                "存档槽 1  ·  占位\n" +
                "存档槽 2  ·  占位\n" +
                "存档槽 3  ·  占位");
        }

        private void OnEncyclopediaClicked()
        {
            _dialog.Show(
                "卡牌百科",
                "卡牌百科界面为占位。\n\n运行时卡牌目录（29 张行动）已经可用；后续可在这里接入筛选、详情与来源展示。");
        }
    }
}
