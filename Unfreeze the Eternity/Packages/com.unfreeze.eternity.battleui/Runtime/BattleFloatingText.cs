using UnityEngine;
using UnityEngine.UI;

namespace Unfreeze.Eternity.BattleUI
{
    public sealed class BattleFloatingText : MonoBehaviour
    {
        public float Lifetime = 0.9f;
        public float Rise = 54f;
        private Text _text;
        private RectTransform _rect;
        private Vector2 _start;
        private float _elapsed;

        private void Awake()
        {
            _text = GetComponent<Text>();
            _rect = (RectTransform)transform;
            _start = _rect.anchoredPosition;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, Lifetime));
            _rect.anchoredPosition = _start + new Vector2(0f, Rise * t);
            if (_text != null)
            {
                Color color = _text.color;
                color.a = 1f - t;
                _text.color = color;
            }
            if (_elapsed >= Lifetime)
            {
                Destroy(gameObject);
            }
        }
    }
}
