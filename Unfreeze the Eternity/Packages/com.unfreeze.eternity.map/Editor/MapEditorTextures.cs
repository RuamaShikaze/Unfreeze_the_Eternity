using System;
using UnityEngine;

namespace Unfreeze.Eternity.Map.Editor
{
    /// <summary>
    /// Small generated alpha-mask textures used by the IMGUI hex canvas. Pointy-top hexes are
    /// enough for this tool; the runtime data model is independent from this rendering choice.
    /// </summary>
    internal static class MapEditorTextures
    {
        private const int Width = 128;
        private const int Height = 148;
        private const int Samples = 4;
        private const double Sqrt3 = 1.7320508075688772;
        private const double Stroke = 0.075;

        public static Texture2D Fill { get; private set; }
        public static Texture2D Outline { get; private set; }
        public static Texture2D White { get; private set; }

        public static void EnsureCreated()
        {
            if (Fill != null && Outline != null && White != null)
            {
                return;
            }

            White = CreateWhite();
            Fill = CreateHexTexture(false);
            Outline = CreateHexTexture(true);
        }

        private static Texture2D CreateWhite()
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply(false, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        private static Texture2D CreateHexTexture(bool outlineOnly)
        {
            var pixels = new Color[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < Samples; sy++)
                    {
                        for (int sx = 0; sx < Samples; sx++)
                        {
                            double u = (x + (sx + 0.5) / Samples) / Width;
                            double v = (y + (sy + 0.5) / Samples) / Height;
                            double px = (u - 0.5) * Sqrt3;
                            double py = (v - 0.5) * 2.0;

                            bool outer = IsInsideHex(px, py, 1.0);
                            bool inner = IsInsideHex(px, py, 1.0 - Stroke);
                            if (outlineOnly ? (outer && !inner) : outer)
                            {
                                hits++;
                            }
                        }
                    }

                    float alpha = (float)hits / (Samples * Samples);
                    pixels[y * Width + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            texture.name = outlineOnly ? "HexMapEditorOutline" : "HexMapEditorFill";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        private static bool IsInsideHex(double x, double y, double size)
        {
            double ax = Math.Abs(x);
            double ay = Math.Abs(y);
            return ax <= size * (Sqrt3 * 0.5) && ay <= size - ax / Sqrt3;
        }
    }
}
