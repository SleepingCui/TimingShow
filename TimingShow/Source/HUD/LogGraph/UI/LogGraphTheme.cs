using UnityEngine;
using UnityEngine.UI;

namespace TimingShow.HUD
{
    internal static class LogGraphTheme
    {
        internal static readonly Color PanelTop = Rgb(13, 13, 13);
        internal static readonly Color PanelBottom = Rgb(5, 5, 5);
        internal static readonly Color Panel = Rgb(8, 8, 8);
        internal static readonly Color HeaderTop = Rgb(24, 24, 24);
        internal static readonly Color HeaderBottom = Rgb(15, 15, 15);
        internal static readonly Color Header = Rgb(18, 18, 18);
        internal static readonly Color Section = Rgb(8, 8, 8);
        internal static readonly Color Border = Rgb(54, 54, 54);
        internal static readonly Color Separator = Rgb(34, 34, 34);
        internal static readonly Color Surface = Rgb(20, 20, 20);
        internal static readonly Color SurfaceHover = Rgb(30, 30, 30);
        internal static readonly Color SurfaceRaised = Header;
        internal static readonly Color Sunken = Rgb(3, 3, 3);
        internal static readonly Color ChipBackground = Rgb(22, 22, 22);
        internal static readonly Color ChipBorder = Rgb(52, 52, 52);
        internal static readonly Color RowHover = Rgb(32, 32, 32);
        internal static readonly Color FieldBackground = Rgb(5, 5, 5);
        internal static readonly Color Track = Rgb(5, 5, 5);
        internal static readonly Color Knob = Rgb(188, 188, 188);
        internal static readonly Color Accent = Rgb(66, 116, 179);
        internal static readonly Color AccentSoft = Rgb(66, 116, 179, 0.28f);
        internal static readonly Color AccentDisabled = Rgb(66, 116, 179, 0.35f);
        internal static readonly Color TextMain = Rgb(232, 232, 232);
        internal static readonly Color TextMuted = Rgb(160, 160, 160);
        internal static readonly Color TextFaint = Rgb(126, 126, 126);
        internal static readonly Color TextDisabled = Rgb(108, 108, 108);
        internal static readonly Color Hair = new Color(1f, 1f, 1f, 0.08f);
        internal static readonly Color HairStrong = new Color(1f, 1f, 1f, 0.14f);
        internal static readonly Color Shadow = new Color(0f, 0f, 0f, 0f);
        internal static readonly Color DangerHover = Rgb(122, 46, 46);

        internal static Color Rgb(int r, int g, int b, float a = 1f)
        {
            return new Color(r / 255f, g / 255f, b / 255f, a);
        }

        internal static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        internal static Color Mix(Color from, Color to, float t)
        {
            return Color.Lerp(from, to, Mathf.Clamp01(t));
        }

        internal static void DrawLine(VertexHelper vh, Vector2 from, Vector2 to, float thickness, Color color,
            bool roundCaps = true)
        {
            Vector2 delta = to - from;
            float length = delta.magnitude;
            float half = Mathf.Max(0.01f, thickness * 0.5f);
            if (length < 0.0001f)
            {
                DrawCircle(vh, from, half, color, 10);
                return;
            }

            Vector2 normal = new Vector2(-delta.y, delta.x) / length * half;
            AddQuad(vh, from + normal, to + normal, to - normal, from - normal, color);

            if (!roundCaps) return;

            DrawCircle(vh, from, half, color, 10);
            DrawCircle(vh, to, half, color, 10);
        }

        internal static void DrawCircle(VertexHelper vh, Vector2 center, float radius, Color color, int segments = 16,
            float feather = 0f)
        {
            if (radius <= 0f) return;

            int count = Mathf.Max(6, segments);
            if (feather > 0f)
            {
                count = Mathf.Max(count, Mathf.Clamp(Mathf.CeilToInt(radius * 7f), 8, 64));
            }

            int start = vh.currentVertCount;
            vh.AddVert(new Vector3(center.x, center.y, 0f), color, Vector2.zero);

            for (int i = 0; i <= count; i++)
            {
                float angle = Mathf.PI * 2f * i / count;
                Vector2 point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                vh.AddVert(new Vector3(point.x, point.y, 0f), color, Vector2.zero);
            }

            for (int i = 0; i < count; i++)
            {
                vh.AddTriangle(start, start + 1 + i, start + 2 + i);
            }

            if (feather <= 0f) return;

            // Outer rim fades to transparent so the polygon edge reads as a curve instead of a staircase.
            Color fade = color;
            fade.a = 0f;

            int rim = vh.currentVertCount;
            for (int i = 0; i <= count; i++)
            {
                float angle = Mathf.PI * 2f * i / count;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 inner = center + direction * radius;
                Vector2 outer = center + direction * (radius + feather);
                vh.AddVert(new Vector3(inner.x, inner.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(outer.x, outer.y, 0f), fade, Vector2.zero);
            }

            for (int i = 0; i < count; i++)
            {
                int index = rim + i * 2;
                vh.AddTriangle(index, index + 2, index + 3);
                vh.AddTriangle(index, index + 3, index + 1);
            }
        }

        internal static void DrawRing(VertexHelper vh, Vector2 center, float radius, float thickness, Color color,
            int segments = 20)
        {
            float outer = radius + thickness * 0.5f;
            float inner = Mathf.Max(0.01f, radius - thickness * 0.5f);
            int count = Mathf.Max(8, segments);

            int start = vh.currentVertCount;
            for (int i = 0; i <= count; i++)
            {
                float angle = Mathf.PI * 2f * i / count;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                vh.AddVert(new Vector3(center.x + direction.x * outer, center.y + direction.y * outer, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(center.x + direction.x * inner, center.y + direction.y * inner, 0f), color, Vector2.zero);
            }

            for (int i = 0; i < count; i++)
            {
                int index = start + i * 2;
                vh.AddTriangle(index, index + 1, index + 3);
                vh.AddTriangle(index, index + 3, index + 2);
            }
        }

        internal static void DrawChevronDown(VertexHelper vh, Vector2 center, float width, float thickness, Color color)
        {
            float half = width * 0.5f;
            Vector2 left = new Vector2(center.x - half, center.y + half * 0.42f);
            Vector2 middle = new Vector2(center.x, center.y - half * 0.52f);
            Vector2 right = new Vector2(center.x + half, center.y + half * 0.42f);
            DrawLine(vh, left, middle, thickness, color);
            DrawLine(vh, middle, right, thickness, color);
        }

        internal static void DrawClose(VertexHelper vh, Vector2 center, float size, float thickness, Color color)
        {
            float half = size * 0.5f;
            DrawLine(vh, new Vector2(center.x - half, center.y - half), new Vector2(center.x + half, center.y + half),
                thickness, color);
            DrawLine(vh, new Vector2(center.x - half, center.y + half), new Vector2(center.x + half, center.y - half),
                thickness, color);
        }

        internal static void DrawSliders(VertexHelper vh, Vector2 center, float width, float height, float thickness,
            Color color)
        {
            float halfWidth = width * 0.5f;
            float knob = thickness * 1.15f;
            float[] rows = { 0.5f, 0f, -0.5f };
            float[] knobs = { -0.30f, 0.24f, -0.02f };

            for (int i = 0; i < rows.Length; i++)
            {
                float y = center.y + height * rows[i];
                DrawLine(vh, new Vector2(center.x - halfWidth, y), new Vector2(center.x + halfWidth, y), thickness, color);
                DrawCircle(vh, new Vector2(center.x + width * knobs[i], y), knob, color, 12);
            }
        }

        internal static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int start = vh.currentVertCount;
            vh.AddVert(new Vector3(a.x, a.y, 0f), color, Vector2.zero);
            vh.AddVert(new Vector3(b.x, b.y, 0f), color, Vector2.zero);
            vh.AddVert(new Vector3(c.x, c.y, 0f), color, Vector2.zero);
            vh.AddVert(new Vector3(d.x, d.y, 0f), color, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
