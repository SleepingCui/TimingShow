using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace TimingShow.HUD
{
    public static class JColors
    {
        public static readonly Color Gray = new Color(0.5f, 0.5f, 0.5f, 1f);
        public static readonly Color XPerfectFallback = new Color32(77, 204, 255, byte.MaxValue);

        private static readonly Dictionary<string, Color> Cache = new Dictionary<string, Color>(StringComparer.Ordinal);
        private static readonly HashSet<string> Missing = new HashSet<string>(StringComparer.Ordinal);
        
        private const int MaxFastJudgeCode = 20;
        private const int FastSize = (MaxFastJudgeCode + 1) * 4;
        private static readonly Color[] FastColors = new Color[FastSize];
        private static readonly bool[] FastColorsSet = new bool[FastSize];

        private static int FastKey(HitMan judge, bool isXP, bool enableXP)
        {
            int code = (int)judge;
            if (code < -1 || code >= MaxFastJudgeCode) return -1;
            return ((code + 1) << 2) | (isXP ? 2 : 0) | (enableXP ? 1 : 0);
        }

        private static object _colors;
        private static bool _colorsResolved;
        
        public static Color GetColor(HitMan judge, bool isXP, bool enableXP)
        {
            int key = FastKey(judge, isXP, enableXP);
            if (key < 0) return ResolveColor(judge, isXP, enableXP);
            if (FastColorsSet[key]) return FastColors[key];

            Color color = ResolveColor(judge, isXP, enableXP);
            FastColors[key] = color;
            FastColorsSet[key] = true;
            return color;
        }

        private static Color ResolveColor(HitMan judge, bool isXP, bool enableXP)
        {
            if (judge == HitMan.Unknown) return Gray;
            if (judge == HitMan.XPerfect)
                return GetXPerfectColor();

            if (HitMarginCompat.IsPerfectFamily(judge))
            {
                if (!HitMarginCompat.IsR150 && enableXP && isXP)
                    return GetXPerfectColor();
                return GetPerfectFamilyColor(judge);
            }

            if (HitMarginCompat.IsFailFamily(judge)) return GetGameColor("colourFail");

            switch (judge)
            {
                case HitMan.TooEarly: return GetGameColor("colourTooEarly");
                case HitMan.VeryEarly: return GetGameColor("colourVeryEarly");
                case HitMan.VeryLate: return GetGameColor("colourVeryLate");
                case HitMan.TooLate: return GetGameColor("colourTooLate");
                case HitMan.Multipress: return GetGameColor("colourMultipress");
                case HitMan.Midspin: return GetGameColor("colourMidspin");
                case HitMan.FailedFloor: return GetGameColor("colourFailedFloor");
                case HitMan.Auto: return Gray;
                default: return Gray;
            }
        }
        
        private static Color GetXPerfectColor()
        {
            if (TryResolve("colourXPerfect", out Color color)) return color;
            return XPerfectFallback;
        }

        internal static Color GetPerfectFamilyColor(HitMan judge)
        {
            switch (judge)
            {
                case HitMan.PerfectMinus:
                    return HitMarginCompat.IsR150
                        ? GetGameColor("colourPerfectMinus", "colourPerfect")
                        : GetGameColor("colourPerfect");
                case HitMan.PerfectPlus:
                    return GetGameColor("colourPerfectPlus", "colourPerfect");
                case HitMan.EarlyPerfect:
                    return GetGameColor("colourLittleEarly", "colourPerfect");
                case HitMan.LatePerfect:
                    return GetGameColor("colourLittleLate", "colourPerfect");
                default:
                    return GetGameColor("colourPerfect");
            }
        }

        // Native text carries fast/slow <color> tags from HitMargin.FormatWithTextMode; replacing it drops them.
        public static Color GetReplacementTextColor(HitMan judge, bool isXP, bool enableXP, double timing)
        {
            Color color = GetColor(judge, isXP, enableXP);
            if (!HitMarginCompat.IsR150 || double.IsNaN(timing) || double.IsInfinity(timing)) return color;

            int msDiff = Convert.ToInt32(timing);
            if (msDiff == 0) return color;
            if (judge == HitMan.FailMiss || judge == HitMan.FailOverload || judge == HitMan.OverPress) return color;

            int preset = GetHitMarginColorPreset();
            if (preset == 0 || preset == 1)
            {
                if (IsClassicPerfect(judge)) return color;
            }
            else if (preset == 2)
            {
                if (judge == HitMan.XPerfect) return color;
            }
            else
            {
                return color;
            }

            bool late = msDiff > 0;
            if (ReadSwapFastSlowColor()) late = !late;
            return late ? SlowColor : FastColor;
        }

        private static bool IsClassicPerfect(HitMan judge)
        {
            return judge == HitMan.PerfectMinus || judge == HitMan.XPerfect || judge == HitMan.PerfectPlus
                || judge == HitMan.Auto || judge == HitMan.Midspin || judge == HitMan.Multipress;
        }

        private static int GetHitMarginColorPreset()
        {
            object value = ReadMember(typeof(Persistence), null, "hitMarginColor", BindingFlags.Public | BindingFlags.Static);
            return value == null ? 0 : Convert.ToInt32(value);
        }

        private static bool ReadSwapFastSlowColor()
        {
            object value = ReadMember(typeof(Persistence), null, "swapHitMarginFastSlowColor", BindingFlags.Public | BindingFlags.Static);
            return value is bool swap && swap;
        }

        private static Color FastColor => ReadExtendedColor("FastColor", Color.blue);

        private static Color SlowColor => ReadExtendedColor("SlowColor", Color.red);

        private static Color ReadExtendedColor(string name, Color fallback)
        {
            try
            {
                Type extended = typeof(ColourSchemeHitMargin).GetNestedType("Extended", BindingFlags.Public | BindingFlags.NonPublic);
                FieldInfo field = extended?.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (field?.GetValue(null) is Color color) return color;
            }
            catch
            {
            }
            return fallback;
        }
        
        private static Color GetGameColor(string name) => GetGameColor(name, null);
        private static Color GetGameColor(string name, string fallbackName)
        {
            if (TryResolve(name, out Color color)) return color;
            if (fallbackName != null && TryResolve(fallbackName, out Color fallback)) return fallback;
            return Gray;
        }

        private static bool TryResolve(string name, out Color color)
        {
            if (Cache.TryGetValue(name, out color)) return true;
            if (Missing.Contains(name)) return false;

            Color? found = ReadColorField(name);
            if (found.HasValue)
            {
                Cache[name] = found.Value;
                color = found.Value;
                return true;
            }
            Missing.Add(name);
            return false;
        }

        private static Color? ReadColorField(string fieldName)
        {
            try
            {
                object colors = GetColorsObject();
                if (colors == null) return null;

                object v = ReadMember(colors.GetType(), colors, fieldName, BindingFlags.Public | BindingFlags.Instance);
                if (v is Color c) return c;
                if (v is Color32 c32) return c32;
            }
            catch
            {
                
            }
            return null;
        }
        
        private static object ReadMember(Type type, object target, string name, BindingFlags flags)
        {
            try
            {
                FieldInfo f = type.GetField(name, flags);
                if (f != null) return f.GetValue(target);

                PropertyInfo p = type.GetProperty(name, flags);
                if (p != null && p.CanRead && p.GetIndexParameters().Length == 0)
                    return p.GetValue(target, null);
            }
            catch
            {
            }
            return null;
        }

        private static object GetColorsObject()
        {
            if (_colorsResolved) return _colors;
            _colorsResolved = true;
            try
            {

                _colors = ReadMember(typeof(RDC), null, "hitMarginColoursBySettings", BindingFlags.Public | BindingFlags.Static);
                if (_colors != null) return _colors;
                
                object data = ReadMember(typeof(RDConstants), null, "data", BindingFlags.Public | BindingFlags.Static);
                if (data == null) return null;

                _colors = ReadMember(data.GetType(), data, "hitMarginColours", BindingFlags.Public | BindingFlags.Instance);
            }
            catch
            {
                _colors = null;
            }
            return _colors;
        }
        
        public static void ResetCache()
        {
            Cache.Clear();
            Missing.Clear();
            Array.Clear(FastColorsSet, 0, FastColorsSet.Length);
            _colors = null;
            _colorsResolved = false;
        }
    }
}
