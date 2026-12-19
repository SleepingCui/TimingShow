using UnityEngine;

namespace TimingShow.HUD
{
    internal static class LogGraphIconTextures
    {
        private const int TextureSize = 64;
        private const int Supersample = 4;
        private const float StrokeRadius = 0.052f;

        private static Texture2D _clear;
        private static Texture2D _help;

        internal static Texture2D Clear
        {
            get
            {
                if (_clear == null) _clear = Build("SearchClear", SampleClear);
                return _clear;
            }
        }

        internal static Texture2D Help
        {
            get
            {
                if (_help == null) _help = Build("SearchHelp", SampleHelp);
                return _help;
            }
        }

        private static Texture2D Build(string name, System.Func<float, float, bool> contains)
        {
            Color32[] pixels = new Color32[TextureSize * TextureSize];
            float samples = Supersample * Supersample;
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < Supersample; sy++)
                    {
                        for (int sx = 0; sx < Supersample; sx++)
                        {
                            float px = (x + (sx + 0.5f) / Supersample) / TextureSize;
                            float py = (y + (sy + 0.5f) / Supersample) / TextureSize;
                            if (contains(px, py)) hits++;
                        }
                    }

                    byte alpha = (byte)Mathf.RoundToInt(255f * hits / samples);
                    pixels[y * TextureSize + x] = new Color32(255, 255, 255, alpha);
                }
            }

            Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
            texture.name = name;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.DontSave;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static bool SampleClear(float x, float y)
        {
            float radiusSq = StrokeRadius * StrokeRadius;
            return SegmentDistanceSq(x, y, 0.25f, 0.25f, 0.75f, 0.75f) <= radiusSq
                || SegmentDistanceSq(x, y, 0.25f, 0.75f, 0.75f, 0.25f) <= radiusSq;
        }

        private static bool SampleHelp(float x, float y)
        {
            const float centerX = 0.5f;
            const float centerY = 0.64f;
            const float arcRadius = 0.17f;
            float radiusSq = StrokeRadius * StrokeRadius;

            float dx = x - centerX;
            float dy = y - centerY;
            float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            if ((angle >= 335f || angle <= 205f) && Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - arcRadius) <= StrokeRadius)
                return true;

            Vector2 p0 = new Vector2(0.654f, 0.568f);
            Vector2 p1 = new Vector2(0.636f, 0.515f);
            Vector2 p2 = new Vector2(0.5f, 0.505f);
            Vector2 p3 = new Vector2(0.5f, 0.43f);
            Vector2 previous = p0;
            for (int i = 1; i <= 16; i++)
            {
                float t = i / 16f;
                float u = 1f - t;
                Vector2 point = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                if (SegmentDistanceSq(x, y, previous.x, previous.y, point.x, point.y) <= radiusSq) return true;
                previous = point;
            }

            dx = x - 0.5f;
            dy = y - 0.235f;
            return dx * dx + dy * dy <= 0.068f * 0.068f;
        }

        private static float SegmentDistanceSq(float px, float py, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax;
            float aby = by - ay;
            float t = Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby));
            float dx = px - (ax + abx * t);
            float dy = py - (ay + aby * t);
            return dx * dx + dy * dy;
        }
    }
}
