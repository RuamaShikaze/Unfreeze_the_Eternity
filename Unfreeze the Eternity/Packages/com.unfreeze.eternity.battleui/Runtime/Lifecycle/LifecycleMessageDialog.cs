using System;
using UnityEngine;
using UnityEngine.UI;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>Shared modal used by the lifecycle screens for placeholder messages.</summary>
    public sealed class LifecycleMessageDialog : MonoBehaviour
    {
        private RectTransform _root;
        private Text _title;
        private Text _body;
        private Action _onClosed;

        public static LifecycleMessageDialog Create(Transform parent)
        {
            RectTransform rect = UiFactory.CreateRect("MessageDialog", parent);
            UiFactory.FullStretch(rect);
            LifecycleMessageDialog dialog = rect.gameObject.AddComponent<LifecycleMessageDialog>();
            dialog.Build();
            dialog._root.gameObject.SetActive(false);
            return dialog;
        }

        private void Build()
        {
            _root = (RectTransform)transform;
            Image dim = UiFactory.CreatePanel("Dim", transform, new Color(0f, 0f, 0f, 0.74f), true);
            UiFactory.FullStretch(dim.rectTransform);

            Image panel = UiFactory.CreatePanel("Panel", transform, UiPalette.PanelRaised, true);
            UiFactory.Anchor(
                panel.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(640f, 360f));

            Image accent = UiFactory.CreatePanel("Accent", panel.transform, UiPalette.Amber, false);
            UiFactory.StretchTop(accent.rectTransform, 0f, 0f, 0f, 4f);

            _title = UiFactory.CreateText(
                "Title",
                panel.transform,
                string.Empty,
                30,
                UiPalette.Amber,
                TextAnchor.MiddleLeft,
                true);
            UiFactory.TopLeft(_title.rectTransform, 30f, 26f, 580f, 48f);

            _body = UiFactory.CreateText(
                "Body",
                panel.transform,
                string.Empty,
                17,
                UiPalette.Text,
                TextAnchor.UpperLeft,
                false);
            UiFactory.TopLeft(_body.rectTransform, 30f, 86f, 580f, 168f);
            _body.lineSpacing = 1.12f;
            _body.verticalOverflow = VerticalWrapMode.Truncate;

            Button close = UiFactory.CreateButton(
                "Close",
                panel.transform,
                "关闭",
                new Color(0.17f, 0.24f, 0.31f, 1f),
                UiPalette.Text);
            UiFactory.Anchor(
                (RectTransform)close.transform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 26f),
                new Vector2(210f, 56f));
            close.onClick.AddListener(Close);
        }

        public void Show(string title, string body, Action onClosed = null)
        {
            _title.text = title ?? string.Empty;
            _body.text = body ?? string.Empty;
            _onClosed = onClosed;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
        }

        public void Close()
        {
            _root.gameObject.SetActive(false);
            Action callback = _onClosed;
            _onClosed = null;
            if (callback != null)
            {
                callback();
            }
        }

        private void Update()
        {
            if (DeckConsoleOverlay.IsOpen)
            {
                return;
            }
            if (_root != null && _root.gameObject.activeSelf && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
        }
    }
}
