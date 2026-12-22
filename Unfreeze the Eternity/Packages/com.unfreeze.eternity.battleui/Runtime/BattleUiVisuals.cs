using System.Collections.Generic;
using UnityEngine;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.BattleUI
{
    internal static class UiPalette
    {
        public static readonly Color Background = new Color(0.055f, 0.078f, 0.11f, 1f);
        public static readonly Color Panel = new Color(0.075f, 0.11f, 0.155f, 0.94f);
        public static readonly Color PanelSoft = new Color(0.075f, 0.11f, 0.155f, 0.78f);
        public static readonly Color PanelRaised = new Color(0.11f, 0.16f, 0.22f, 0.98f);
        public static readonly Color Text = new Color(0.91f, 0.94f, 0.97f, 1f);
        public static readonly Color Muted = new Color(0.61f, 0.69f, 0.76f, 1f);
        public static readonly Color Amber = new Color(0.96f, 0.73f, 0.33f, 1f);
        public static readonly Color Cyan = new Color(0.35f, 0.83f, 0.86f, 1f);
        public static readonly Color Red = new Color(0.91f, 0.29f, 0.29f, 1f);
        public static readonly Color Green = new Color(0.42f, 0.83f, 0.48f, 1f);
        public static readonly Color Purple = new Color(0.64f, 0.53f, 0.95f, 1f);
        public static readonly Color Attack = new Color(0.88f, 0.36f, 0.34f, 1f);
        public static readonly Color Insight = new Color(0.26f, 0.65f, 0.65f, 1f);
        public static readonly Color Equipment = new Color(0.78f, 0.59f, 0.28f, 1f);
        public static readonly Color CellPlain = new Color(0.15f, 0.22f, 0.29f, 1f);
        public static readonly Color CellStone = new Color(0.27f, 0.34f, 0.39f, 1f);
        public static readonly Color CellWall = new Color(0.35f, 0.24f, 0.2f, 1f);
        public static readonly Color CellMud = new Color(0.34f, 0.29f, 0.21f, 1f);
        public static readonly Color CellImpassable = new Color(0.23f, 0.19f, 0.17f, 1f);
        public static readonly Color CellNonPlayable = new Color(0.13f, 0.15f, 0.18f, 1f);
    }

    internal static class BattleUiVisuals
    {
        private static readonly Dictionary<string, Material> OpaqueCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> TransparentCache = new Dictionary<string, Material>();
        private static Font _font;
        private static Shader _opaqueShader;
        private static Shader _transparentShader;

        public static Font UiFont
        {
            get
            {
                if (_font != null)
                {
                    return _font;
                }
                _font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" },
                    32);
                if (_font == null)
                {
                    _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                if (_font == null)
                {
                    _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                return _font;
            }
        }

        public static Material Opaque(Color color)
        {
            string key = ColorKey(color);
            Material material;
            if (OpaqueCache.TryGetValue(key, out material))
            {
                return material;
            }
            Shader shader = OpaqueShader();
            material = new Material(shader);
            material.name = "BattleUi Opaque " + key;
            material.color = color;
            material.SetColor("_Color", color);
            OpaqueCache.Add(key, material);
            return material;
        }

        public static Material Transparent(Color color)
        {
            string key = ColorKey(color);
            Material material;
            if (TransparentCache.TryGetValue(key, out material))
            {
                return material;
            }
            Shader shader = TransparentShader();
            material = new Material(shader);
            material.name = "BattleUi Transparent " + key;
            material.color = color;
            material.SetColor("_Color", color);
            TransparentCache.Add(key, material);
            return material;
        }

        public static Color CategoryColor(ActionCategory category)
        {
            switch (category)
            {
                case ActionCategory.Attack:
                    return UiPalette.Attack;
                case ActionCategory.Insight:
                    return UiPalette.Insight;
                case ActionCategory.Equipment:
                    return UiPalette.Equipment;
                case ActionCategory.Status:
                    return UiPalette.Purple;
                case ActionCategory.Quest:
                    return UiPalette.Green;
                case ActionCategory.Story:
                    return UiPalette.Amber;
                case ActionCategory.Special:
                    return UiPalette.Red;
                case ActionCategory.Assist:
                    return UiPalette.Cyan;
                default:
                    return UiPalette.Cyan;
            }
        }

        private static Shader OpaqueShader()
        {
            if (_opaqueShader != null)
            {
                return _opaqueShader;
            }
            _opaqueShader = Shader.Find("Unfreeze/BattleUI/Opaque");
            if (_opaqueShader == null)
            {
                _opaqueShader = Shader.Find("Unlit/Color");
            }
            return _opaqueShader;
        }

        private static Shader TransparentShader()
        {
            if (_transparentShader != null)
            {
                return _transparentShader;
            }
            _transparentShader = Shader.Find("Unfreeze/BattleUI/Transparent");
            if (_transparentShader == null)
            {
                _transparentShader = Shader.Find("Sprites/Default");
            }
            return _transparentShader;
        }

        private static string ColorKey(Color color)
        {
            return ColorUtility.ToHtmlStringRGBA(color);
        }
    }
}
