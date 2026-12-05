using System;
using System.Reflection;
using UnityEngine;

namespace TimingShow.HUD
{
    public static class JColors
    {
        public static readonly Color Gray = new Color(0.5f, 0.5f, 0.5f, 1f);
        
        private static readonly Color TooEarlyColor = new Color32(255, 0, 0, byte.MaxValue);
        private static readonly Color VeryEarlyColor = new Color32(255, 111, 78, byte.MaxValue);
        private static readonly Color EarlyPerfectColor = new Color32(160, 255, 78, byte.MaxValue);
        private static readonly Color PerfectColor = new Color32(96, 255, 78, byte.MaxValue);
        private static readonly Color XPerfectColor = new Color32(255, 255, 255, byte.MaxValue);
        private static readonly Color LatePerfectColor = EarlyPerfectColor;
        private static readonly Color VeryLateColor = VeryEarlyColor;
        private static readonly Color TooLateColor = TooEarlyColor;
        private static readonly Color MultipressColor = new Color32(0, 255, 237, byte.MaxValue);
        private static readonly Color FailColor = new Color32(217, 88, 255, byte.MaxValue);

        private static readonly Color FastColor = Color.blue;
        private static readonly Color SlowColor = Color.red;

        private static bool _showXPerfect;
        private static bool _showXPerfectResolved;

        public static Color GetColor(HitMan judge, bool isXP, bool enableXP)
        {
            if (judge == HitMan.XPerfect) return XPerfectOrDefault();

            if (HitMarginCompat.IsPerfectFamily(judge))
            {
                if (!HitMarginCompat.IsR150 && enableXP && isXP) return XPerfectOrDefault();
                if (judge == HitMan.EarlyPerfect) return EarlyPerfectColor;
                if (judge == HitMan.LatePerfect) return LatePerfectColor;
                return PerfectColor;
            }

            if (HitMarginCompat.IsFailFamily(judge)) return judge == HitMan.FailedFloor ? Gray : FailColor;

            switch (judge)
            {
                case HitMan.TooEarly: return TooEarlyColor;
                case HitMan.VeryEarly: return VeryEarlyColor;
                case HitMan.VeryLate: return VeryLateColor;
                case HitMan.TooLate: return TooLateColor;
                case HitMan.Multipress: return MultipressColor;
                case HitMan.Midspin:
                case HitMan.Auto: return PerfectColor;
                default: return Gray;
            }
        }

        private static Color XPerfectOrDefault() => ShowsXPerfect ? XPerfectColor : PerfectColor;

        public static bool ShowsXPerfect
        {
            get
            {
                if (!_showXPerfectResolved)
                {
                    _showXPerfect = ReadShowXPerfect();
                    _showXPerfectResolved = true;
                }
                return _showXPerfect;
            }
        }

        // scrHitTextMesh shows colourXPerfect only while "X完美判定文本" includes X perfect.
        private static bool ReadShowXPerfect()
        {
            object value = ReadMember(typeof(Persistence), null, "hitMarginPerfectText", BindingFlags.Public | BindingFlags.Static);
            if (value == null) return true;
            string preset = value.ToString();
            return preset == "ShowXPerfectWithParticle" || preset == "ShowXPerfectWithParticleAndSignedPerfects"
                || preset == "ShowXPerfect" || preset == "ShowXPerfectAndSignedPerfects";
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
            if (preset == 0) return color;
            if (preset == 1)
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

        public static void ResetCache() => _showXPerfectResolved = false;
    }
}
