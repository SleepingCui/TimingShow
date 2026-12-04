namespace TimingShow
{
    public class CalcRatio
    {
        public static string GetRatioString(PlayerSession player)
        {
            Settings settings = ModContext.Settings;

            int targetHits;
            switch (settings.Ratio_Mode)
            {
                case Settings.RatioMode_PerfectFamily:
                    targetHits = player.PerfectFamilyCount;
                    break;
                case Settings.RatioMode_XPerfect:
                    targetHits = player.XPerfectCount;
                    break;
                case Settings.RatioMode_NormalPerfect:
                    targetHits = player.NormalPerfectCount;
                    break;
                default:
                    targetHits = player.NormalPerfectCount;
                    break;
            }

            int total = player.TotalHitsCount;
            int otherHits = total - targetHits;
            if (total == 0) return "0";
            if (otherHits <= 0) return "infinity";

            double ratio = (double)targetHits / otherHits;
            return ratio.ToString("F" + settings.PercRatioHUD);
        }

        public static string GetRatioText(PlayerSession player)
        {
            return GetRatioString(player) + ":1";
        }
    }
}
