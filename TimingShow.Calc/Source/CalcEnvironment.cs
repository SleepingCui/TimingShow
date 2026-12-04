using System;

namespace TimingShow
{
    public static class CalcEnvironment
    {
        public static Func<bool> XPerfect { get; set; }

        public static Func<bool> R150 { get; set; }

        internal static bool IsXPerfect()
        {
            return XPerfect != null && XPerfect();
        }

        internal static bool IsR150()
        {
            return R150 != null && R150();
        }
    }
}
