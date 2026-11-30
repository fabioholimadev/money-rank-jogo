using System.Collections.Generic;
using UnityEngine;

namespace MoneyRank.V4.Presentation
{
    /// <summary>White rounded-rectangle sprites generated at runtime (9-slice), tinted by each Image. No external assets.</summary>
    public static class V4Sprites
    {
        private static readonly Dictionary<int, Sprite> Cache = new Dictionary<int, Sprite>();

        private static Sprite _ring;

        /// <summary>Keyboard focus ring: 4 units of white outside, 2 dark inside, transparent centre.</summary>
        public static Sprite Ring()
        {
            if (_ring != null) return _ring;
            const int radius = 14, size = radius * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var dx = Mathf.Max(0f, Mathf.Max(radius - (x + 0.5f), x + 0.5f - (size - radius)));
                    var dy = Mathf.Max(0f, Mathf.Max(radius - (y + 0.5f), y + 0.5f - (size - radius)));
                    var corner = Mathf.Sqrt(dx * dx + dy * dy);
                    var edge = Mathf.Min(Mathf.Min(x + 0.5f, size - x - 0.5f), Mathf.Min(y + 0.5f, size - y - 0.5f));
                    var depth = corner > 0f ? radius - corner : edge;       // distance from the outer border, inwards
                    var alpha = depth < 0f || depth > 6f ? 0 : 255;
                    var shade = depth <= 4f ? (byte)255 : (byte)8;
                    pixels[y * size + x] = new Color32(shade, shade, shade, (byte)alpha);
                }
            tex.SetPixels32(pixels); tex.Apply();
            _ring = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
            _ring.hideFlags = HideFlags.HideAndDontSave;
            return _ring;
        }

        public static Sprite Rounded(int radius)
        {
            radius = Mathf.Clamp(radius, 2, 40);
            Sprite sprite;
            if (Cache.TryGetValue(radius, out sprite) && sprite != null) return sprite;
            var size = radius * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var dx = Mathf.Max(0f, Mathf.Max(radius - (x + 0.5f), x + 0.5f - (size - radius)));
                    var dy = Mathf.Max(0f, Mathf.Max(radius - (y + 0.5f), y + 0.5f - (size - radius)));
                    var alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            tex.SetPixels32(pixels); tex.Apply();
            sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            Cache[radius] = sprite;
            return sprite;
        }
    }
}
