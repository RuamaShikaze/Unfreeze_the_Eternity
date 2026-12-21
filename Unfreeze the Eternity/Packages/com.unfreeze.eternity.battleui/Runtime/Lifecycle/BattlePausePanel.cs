using UnityEngine;
using UnityEngine.UI;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>In-battle pause modal with resume, restart and return-to-level-select actions.</summary>
    public sealed class BattlePausePanel : MonoBehaviour
    {
        private BattleUiController _owner;
        private bool _open;

        public bool IsOpen
        {
            get { return _open; }
        }

        internal static BattlePausePanel Create(Transform parent, BattleUiController owner)
        {
            RectTransform rect = UiFactory.CreateRect("BattlePausePanel", parent);
            UiFactory.FullStretch(rect);
            BattlePausePanel panel = rect.gameObject.AddComponent<BattlePausePanel>();
            panel.Build(owner);
            rect.gameObject.SetActive(false);
            return panel;
        }

        private void Build(BattleUiController owner)
        {
            _owner = owner;

            Image dim = UiFactory.CreatePanel("Dim", transform, new Color(0f, 0f, 0f, 0.72f), true);
            UiFactory.FullStretch(dim.rectTransform);

            Image panel = UiFactory.CreatePanel("Panel", transform, UiPalette.PanelRaised, true);
            UiFactory.Anchor(
                panel.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(460f, 500f));

            Image accent = UiFactory.CreatePanel("Accent", panel.transform, UiPalette.Amber, false);
            UiFactory.StretchTop(accent.rectTransform, 0f, 0f, 0f, 4f);

            Text title = UiFactory.CreateText(
                "Title",
                panel.transform,
                "暂停",
                42,
                UiPalette.Amber,
                TextAnchor.MiddleCenter,
                true);
            UiFactory.TopCenter(title.rectTransform, 0f, 42f, 380f, 58f);

            Text subtitle = UiFactory.CreateText(
                "Subtitle",
                panel.transform,
                "第 " + LifecycleRunState.CurrentLevelIndex + " 关  ·  战斗暂停",
                15,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            UiFactory.TopCenter(subtitle.rectTransform, 0f, 102f, 380f, 28f);

            Button resume = UiFactory.CreateButton(
                "Resume",
                panel.transform,
                "继续游戏",
                UiPalette.Amber,
                new Color(0.08f, 0.09f, 0.11f, 1f));
            UiFactory.Anchor(
                (RectTransform)resume.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -150f),
                new Vector2(330f, 66f));
            resume.onClick.AddListener(OnResumeClicked);

            Button restart = UiFactory.CreateButton(
                "Restart",
                panel.transform,
                "重开本局",
                new Color(0.17f, 0.24f, 0.31f, 1f),
                UiPalette.Text);
            UiFactory.Anchor(
                (RectTransform)restart.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -232f),
                new Vector2(330f, 62f));
            restart.onClick.AddListener(OnRestartClicked);

            Button selectLevel = UiFactory.CreateButton(
                "SelectLevel",
                panel.transform,
                "回到选关",
                new Color(0.17f, 0.24f, 0.31f, 1f),
                UiPalette.Text);
            UiFactory.Anchor(
                (RectTransform)selectLevel.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -310f),
                new Vector2(330f, 62f));
            selectLevel.onClick.AddListener(OnSelectLevelClicked);

            Text hint = UiFactory.CreateText(
                "Hint",
                panel.transform,
                "Esc 继续游戏",
                13,
                UiPalette.Muted,
                TextAnchor.MiddleCenter,
                false);
            UiFactory.TopCenter(hint.rectTransform, 0f, 404f, 300f, 26f);
        }

        public void Show()
        {
            _open = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Hide()
        {
            _open = false;
            gameObject.SetActive(false);
        }

        private void OnResumeClicked()
        {
            if (_owner != null)
            {
                _owner.ResumePauseMenu();
            }
        }

        private void OnRestartClicked()
        {
            if (_owner != null)
            {
                _owner.RestartBattle();
            }
        }

        private void OnSelectLevelClicked()
        {
            if (_owner != null)
            {
                _owner.ReturnToLevelSelect();
            }
        }
    }
}
