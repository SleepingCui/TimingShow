using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace TimingShow.HUD
{
    public static class HUDMan
    {
        private static readonly HashSet<string> _badFormats = new HashSet<string>();

        private static GameObject _hudObj;
        private static TextUI _hudInstance;

        private static GameObject _avghudObj;
        private static TextUI _avgHudInstance;

        private static GameObject _urhudObj;
        private static TextUI _urHudInstance;

        private static GameObject _ratiohudObj;
        private static TextUI _ratioHudInstance;

        private static GameObject _xaccGraphObject;
        private static XACCGraphDrawer _xaccGraphInstance;

        private static GameObject _timingScatterObject;
        private static TimingScatterDrawer _timingScatterInstance;

        public static void Destroy()
        {
            DestroyHUD(ref _hudObj, ref _hudInstance);
            DestroyHUD(ref _avghudObj, ref _avgHudInstance);
            DestroyHUD(ref _urhudObj, ref _urHudInstance);
            DestroyHUD(ref _ratiohudObj, ref _ratioHudInstance);
            DestroyHUD(ref _xaccGraphObject, ref _xaccGraphInstance);
            DestroyHUD(ref _timingScatterObject, ref _timingScatterInstance);
        }

        public static void Update()
        {
            bool isPlayBase = ModContext.IsPlaying && scrController.instance != null && scrController.instance.gameworld && (!scrController.instance.paused || ModContext.IsConfigOpen);
            bool applyFont = ModContext.UIDirty;

            bool isTimingPlay = isPlayBase && ModContext.Settings.ShowTimingHUD;
            bool created = EnsureUI(ref _hudObj, ref _hudInstance, "TimingShow_HUD", isTimingPlay);
            if ((applyFont || created) && _hudInstance != null)
                _hudInstance.ApplyFont(ModContext.Settings.HUD_UseCustomFont, ModContext.Settings.HUD_FontPath);

            bool isAvgPlay = isPlayBase && ModContext.Settings.ShowAvgHUD;
            created = EnsureUI(ref _avghudObj, ref _avgHudInstance, "TimingShow_AvgHUD", isAvgPlay);
            if ((applyFont || created) && _avgHudInstance != null)
                _avgHudInstance.ApplyFont(ModContext.Settings.AvgHUD_UseCustomFont, ModContext.Settings.AvgHUD_FontPath);

            bool isURPlay = isPlayBase && ModContext.Settings.ShowURHUD;
            created = EnsureUI(ref _urhudObj, ref _urHudInstance, "TimingShow_URHUD", isURPlay);
            if ((applyFont || created) && _urHudInstance != null)
                _urHudInstance.ApplyFont(ModContext.Settings.URHUD_UseCustomFont, ModContext.Settings.URHUD_FontPath);

            bool isRatioPlay = isPlayBase && ModContext.Settings.ShowRatioHUD;
            created = EnsureUI(ref _ratiohudObj, ref _ratioHudInstance, "TimingShow_RatioHUD", isRatioPlay);
            if ((applyFont || created) && _ratioHudInstance != null)
                _ratioHudInstance.ApplyFont(ModContext.Settings.RatioHUD_UseCustomFont, ModContext.Settings.RatioHUD_FontPath);

            bool isXACCPlay = isPlayBase && ModContext.Settings.ShowXACCGraph;
            if (ModContext.Settings.XACCGraph_ShowEnd) isXACCPlay = isXACCPlay && ModContext.IsLevelFinished;
            if (isXACCPlay && _xaccGraphObject == null)
            {
                _xaccGraphObject = new GameObject("TimingShow_XACCCanvas");
                Canvas canvas = _xaccGraphObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;

                GameObject drawerObj = new GameObject("XACCGraphDrawer");
                drawerObj.transform.SetParent(_xaccGraphObject.transform, false);

                _xaccGraphInstance = drawerObj.AddComponent<XACCGraphDrawer>();
            }
            if (_xaccGraphObject != null && _xaccGraphObject.activeSelf != isXACCPlay) _xaccGraphObject.SetActive(isXACCPlay);


            bool isScatterBase = ModContext.IsPlaying && scrController.instance != null && scrController.instance.gameworld;
            bool isScatterPlay = isScatterBase && ModContext.Settings.ShowTimingScatter;
            if (ModContext.Settings.TimingScatter_ShowEnd) isScatterPlay = isScatterPlay && ModContext.IsLevelFinished;
            if (isScatterPlay && _timingScatterObject == null)
            {
                _timingScatterObject = new GameObject("TimingShow_TimingScatterCanvas");
                Canvas scatterCanvas = _timingScatterObject.AddComponent<Canvas>();
                scatterCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                scatterCanvas.sortingOrder = 101;
                _timingScatterObject.AddComponent<GraphicRaycaster>();

                GameObject scatterDrawerObj = new GameObject("TimingScatterDrawer");
                scatterDrawerObj.transform.SetParent(_timingScatterObject.transform, false);

                _timingScatterInstance = scatterDrawerObj.AddComponent<TimingScatterDrawer>();
            }
            if (_timingScatterObject != null && _timingScatterObject.activeSelf != isScatterPlay) _timingScatterObject.SetActive(isScatterPlay);

            bool dirty = ModContext.UIDirty;

            // timing hud
            if (isTimingPlay && dirty)
            {
                string timing = Coop.Join(ModContext.Settings.Coop_TimingHUD, FormatTiming);
                BumpTrigger.Timing(timing);
                UpdateTextHUD(_hudInstance, ModContext.Settings.HUD_Format, timing, ModContext.Settings.HUD_x, ModContext.Settings.HUD_y, ModContext.Settings.HUD_scale, ModContext.Settings.HUD_align, ModContext.Settings.HUD_bold);
                UpdateXPerfectBorder(_hudInstance, ModContext.Settings.HUD_Format, timing);
            }

            // avg offset hud
            if (isAvgPlay && dirty)
            {
                string avgStr = Coop.Join(ModContext.Settings.Coop_AvgHUD, FormatAvg);
                BumpTrigger.Avg(avgStr);
                UpdateTextHUD(_avgHudInstance, ModContext.Settings.AvgHUD_Format, avgStr, ModContext.Settings.AvgHUD_x, ModContext.Settings.AvgHUD_y, ModContext.Settings.AvgHUD_scale, ModContext.Settings.AvgHUD_align, ModContext.Settings.AvgHUD_bold);
            }

            // ur hud
            if (isURPlay && dirty)
            {
                string urStr = Coop.Join(ModContext.Settings.Coop_URHUD, FormatUr);
                BumpTrigger.UR(urStr);
                UpdateTextHUD(_urHudInstance, ModContext.Settings.URHUD_Format, urStr, ModContext.Settings.URHUD_x, ModContext.Settings.URHUD_y, ModContext.Settings.URHUD_scale, ModContext.Settings.URHUD_align, ModContext.Settings.URHUD_bold);
            }

            // ratio hud
            if (isRatioPlay && dirty)
            {
                string ratioStr = Coop.Join(ModContext.Settings.Coop_RatioHUD, FormatRatio);
                BumpTrigger.Ratio(ratioStr);
                UpdateTextHUD(_ratioHudInstance, ModContext.Settings.RatioHUD_Format, ratioStr, ModContext.Settings.RatioHUD_x, ModContext.Settings.RatioHUD_y, ModContext.Settings.RatioHUD_scale, ModContext.Settings.RatioHUD_align, ModContext.Settings.RatioHUD_bold);
            }

            if (dirty) ModContext.UIDirty = false;
            
            ApplyBumpSize(_hudInstance, isTimingPlay, ModContext.Settings.HUD_scale, ModContext.Settings.HUD_Bump, HitBump.Timing);
            ApplyBumpSize(_avgHudInstance, isAvgPlay, ModContext.Settings.AvgHUD_scale, ModContext.Settings.AvgHUD_Bump, HitBump.Avg);
            ApplyBumpSize(_urHudInstance, isURPlay, ModContext.Settings.URHUD_scale, ModContext.Settings.URHUD_Bump, HitBump.UR);
            ApplyBumpSize(_ratioHudInstance, isRatioPlay, ModContext.Settings.RatioHUD_scale, ModContext.Settings.RatioHUD_Bump, HitBump.Ratio);
        }
        
        private static string FormatTiming(PlayerSession player)
        {
            Settings s = ModContext.Settings;
            string number = s.HUD_ShowAngle
                ? player.LastAngle.ToString("F" + s.PercHUD)
                : player.LastTiming.ToString("F" + s.PercHUD);

            string value = number + (s.HUD_ShowAngle ? "°" : "ms");
            if (s.HUD_UseJudgeColor)
            {
                Color color = ResolveJudgeColor(player, s);
                value = $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>" + value + "</color>";
            }

            return value;
        }

        private static Color ResolveJudgeColor(PlayerSession player, Settings s)
        {
            if (s.HUD_FollowGameColor)
                return JColors.GetReplacementTextColor(player.LastJudge, player.IsXPerfect(player.LastJudge), s.HUD_EnableXPerfect, player.LastTiming);
            return JColors.GetColor(player.LastJudge, player.IsXPerfect(player.LastJudge), s.HUD_EnableXPerfect);
        }

        private static void UpdateXPerfectBorder(TextUI instance, string format, string value)
        {
            if (instance == null) return;

            Settings s = ModContext.Settings;
            PlayerSession player = Players.Get(0);
            bool show = s.HUD_UseJudgeColor && !(Coop.IsCoop && s.Coop_TimingHUD) && player.LastJudge == HitMan.XPerfect && JColors.ShowsXPerfect;
            instance.SetXPerfectBorder(show, show ? ResolveJudgeColor(player, s) : Color.white, show ? BuildXPerfectBorderText(format, value) : null);
        }

        private static string BuildXPerfectBorderText(string format, string value)
        {
            if (string.IsNullOrEmpty(format))
                return "<alpha=#FF>" + value;

            const string marker = "\u0001";
            string template;
            try
            {
                template = string.Format(format, marker);
            }
            catch
            {
                return "<alpha=#FF>" + value;
            }

            if (!template.Contains(marker))
                return "<alpha=#00>" + template;

            // Keep the formatted literal text in place for layout, but hide it on the border layer.
            string[] parts = template.Split(new[] { marker }, System.StringSplitOptions.None);
            StringBuilder builder = new StringBuilder(template.Length + value.Length * parts.Length + 64);
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0)
                    builder.Append("<alpha=#FF>").Append(value);
                if (parts[i].Length > 0)
                    builder.Append("<alpha=#00>").Append(parts[i]);
            }

            return builder.ToString();
        }

        private static string FormatAvg(PlayerSession player)
        {
            Settings s = ModContext.Settings;
            string precision = "F" + s.PercAvgHUD;
            string recent = player.Recent.Mean().ToString(precision) + "ms";
            if (!s.AvgHUD_ShowSessionAvg) return recent;
            return recent + " (" + player.Ur.Mean().ToString(precision) + "ms)";
        }

        private static string FormatUr(PlayerSession player)
        {
            return player.Ur.StdDev().ToString("F" + ModContext.Settings.PercURHUD);
        }

        private static string FormatRatio(PlayerSession player)
        {
            return CalcRatio.GetRatioText(player);
        }

        private static void ApplyBumpSize(TextUI instance, bool active, float scale, bool bump, BumpAnim anim)
        {
            if (!active || instance == null) return;
            int baseSize = (int)(24 * scale);
            instance.SetSize(bump ? BumpAnim.Scale(baseSize, anim.Ease) : baseSize);
        }


        private static bool EnsureUI<T>(ref GameObject obj, ref T instance, string name, bool active) where T : Component
        {
            if (obj == null)
            {
                if (!active) return false;
                obj = new GameObject(name);
                instance = obj.AddComponent<T>();
                return true;
            }

            if (obj.activeSelf != active) obj.SetActive(active);
            return false;
        }

        private static void UpdateTextHUD(TextUI instance, string format, string value, float x, float y, float scale, int align, bool bold)
        {
            instance.SetText(SafeFormat(format, value));
            instance.SetPosition(x, y);
            instance.SetSize((int)(24 * scale));
            instance.SetAlignment(align);
            instance.SetBold(bold);
        }
        
        private static string SafeFormat(string format, string value)
        {
            if (format == null || _badFormats.Contains(format)) return value;
            try
            {
                return string.Format(format, value);
            }
            catch
            {
                _badFormats.Add(format);
                return value;
            }
        }

        private static void DestroyHUD<T>(ref GameObject obj, ref T instance) where T : class
        {
            if (obj != null)
            {
                Object.Destroy(obj);
                obj = null;
                instance = null;
            }
        }
    }
}
