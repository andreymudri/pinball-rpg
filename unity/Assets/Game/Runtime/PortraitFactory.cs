using System.Collections.Generic;
using PinballRpg.Data;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Character portraits. Uses CharacterDef.portrait when art has been supplied
    /// (the art slot), otherwise generates a stylized placeholder: a gradient in the
    /// character's colour, their silhouette shape, and a frame tinted by rarity.
    public static class PortraitFactory
    {
        const int Size = 256;
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        public static Color RarityColor(int stars) =>
            stars >= 5 ? new Color(1f, 0.8f, 0.3f) : stars == 4 ? new Color(0.75f, 0.8f, 0.95f) : new Color(0.75f, 0.55f, 0.4f);

        public static Texture Get(CharacterDef c)
        {
            if (c.portrait != null) return c.portrait.texture;
            string key = $"{c.id}|{c.stars}|{c.shape}|{ColorUtility.ToHtmlStringRGB(c.color)}";
            if (Cache.TryGetValue(key, out var tex) && tex != null) return tex;
            tex = Generate(c);
            Cache[key] = tex;
            return tex;
        }

        static Texture2D Generate(CharacterDef c)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, name = $"Portrait_{c.id}" };
            var px = new Color32[Size * Size];
            Color top = Color.Lerp(c.color, Color.white, 0.25f);
            Color bottom = Color.Lerp(c.color, Color.black, 0.55f);
            Color frame = RarityColor(c.stars);
            Color silhouette = Color.Lerp(c.color, Color.white, 0.85f);
            const float frameWidth = 10f;

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float u = (x + 0.5f) / Size * 2f - 1f;    // -1..1
                    float v = (y + 0.5f) / Size * 2f - 1f;
                    Color col = Color.Lerp(bottom, top, (v + 1f) / 2f);

                    // Soft radial glow behind the figure.
                    float glow = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + (v - 0.1f) * (v - 0.1f)) / 0.9f);
                    col = Color.Lerp(col, Color.white, glow * 0.25f);

                    // Silhouette with a 2-pixel anti-aliased edge and a drop shadow.
                    float d = ShapeDistance(c.shape, u, v - 0.08f);
                    float shadow = ShapeDistance(c.shape, u - 0.04f, v - 0.08f + 0.05f);
                    if (shadow < 0f) col = Color.Lerp(col, Color.black, 0.35f);
                    float edge = Mathf.Clamp01(0.5f - d * Size / 4f);
                    col = Color.Lerp(col, silhouette, edge);

                    // Rarity frame.
                    float border = Mathf.Min(Mathf.Min(x, y), Mathf.Min(Size - 1 - x, Size - 1 - y));
                    if (border < frameWidth) col = Color.Lerp(frame, Color.white, border < 2f ? 0.4f : 0f);

                    px[y * Size + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// Approximate signed distance (negative inside) in -1..1 portrait space.
        static float ShapeDistance(PortraitShape shape, float u, float v)
        {
            switch (shape)
            {
                case PortraitShape.Diamond:
                    return (Mathf.Abs(u) + Mathf.Abs(v)) * 0.7071f - 0.45f;
                case PortraitShape.Triangle:
                    // Equilateral, apex up (v grows upward in texture space).
                    return Mathf.Max(Mathf.Abs(u) * 0.866f + v * 0.5f, -v) - 0.28f;
                case PortraitShape.Hexagon:
                {
                    float ax = Mathf.Abs(u), ay = Mathf.Abs(v);
                    return Mathf.Max(ax * 0.866f + ay * 0.5f, ay) - 0.45f;
                }
                case PortraitShape.Star:
                {
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u) + Mathf.PI / 2f;
                    float spikes = 0.33f + 0.17f * Mathf.Cos(ang * 5f);
                    return r - spikes;
                }
                case PortraitShape.Shield:
                {
                    // Rounded top, pointed bottom.
                    float top = Mathf.Max(Mathf.Abs(u) - 0.4f, v - 0.45f);
                    float bottom = Mathf.Abs(u) * 1.1f - (v + 0.55f) * 0.75f;
                    return v >= -0.05f ? top : Mathf.Max(bottom, Mathf.Abs(u) - 0.4f);
                }
                default:
                    return Mathf.Sqrt(u * u + v * v) - 0.45f;
            }
        }
    }
}
