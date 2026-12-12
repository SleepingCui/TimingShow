using System;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

namespace TimingShow.Diagnostics
{
    internal enum FailureOrigin
    {
        External,
        Core,
        UiModule,
    }

    /// <summary>
    /// Decides whether a logged exception came from the core assembly or from the UI module assembly.
    /// Unity logs every exception object through DebugLogHandler, so hooking it yields the exception
    /// itself instead of having to guess from the formatted log text.
    /// </summary>
    internal static class CrashInspector
    {
        private static MethodInfo _patchTarget;
        private static bool _installAttempted;

        internal static bool Installed { get; private set; }

        internal static void Install(Harmony harmony)
        {
            if (harmony == null || Installed || _installAttempted) return;
            _installAttempted = true;

            MethodInfo target = FindLogException();
            if (target == null)
            {
                ModContext.Logger?.Error("Crash inspector: DebugLogHandler.LogException not found");
                return;
            }

            try
            {
                MethodInfo prefix = typeof(CrashInspector).GetMethod(nameof(BeforeLogException), BindingFlags.Static | BindingFlags.NonPublic);
                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
                _patchTarget = target;
                Installed = true;
                ModContext.PreciseFailureDetection = true;
                ModContext.Logger?.Log("Crash inspector hook: " + target.DeclaringType?.Name + "." + target.Name);
            }
            catch (Exception e)
            {
                ModContext.Logger?.Error("Crash inspector hook failed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        internal static void Uninstall(Harmony harmony)
        {
            if (harmony == null || _patchTarget == null) return;
            try
            {
                harmony.Unpatch(_patchTarget, HarmonyPatchType.All, harmony.Id);
            }
            catch (Exception e)
            {
                ModContext.Logger?.Error("Crash inspector unhook failed: " + e.GetType().Name);
            }
            _patchTarget = null;
            _installAttempted = false;
            Installed = false;
            ModContext.PreciseFailureDetection = false;
        }

        internal static FailureOrigin OriginOf(Exception e)
        {
            if (e == null) return FailureOrigin.External;
            StackFrame[] frames = new StackTrace(e, false).GetFrames();
            if (frames != null)
            {
                foreach (StackFrame frame in frames)
                {
                    FailureOrigin origin = OriginOfType(frame == null ? null : frame.GetMethod()?.DeclaringType);
                    if (origin != FailureOrigin.External) return origin;
                }
            }
            MethodBase target = e.TargetSite;
            return OriginOfType(target == null ? null : target.DeclaringType);
        }

        private static FailureOrigin OriginOfType(Type type)
        {
            if (type == null) return FailureOrigin.External;
            if (type.Assembly == typeof(ModContext).Assembly) return FailureOrigin.Core;
            if (Ui.UiBridge.OwnsType(type)) return FailureOrigin.UiModule;
            return FailureOrigin.External;
        }

        private static void BeforeLogException(Exception __0)
        {
            try
            {
                FailureOrigin origin = OriginOf(__0);
                if (origin == FailureOrigin.Core) ModContext.ReportRuntimeError(__0);
                else if (origin == FailureOrigin.UiModule) Ui.UiBridge.ReportRuntimeFailure(__0);
            }
            catch (Exception)
            {
                // Inspecting must never interfere with Unity's own exception logging.
            }
        }

        private static MethodInfo FindLogException()
        {
            Type handler = AccessTools.TypeByName("UnityEngine.DebugLogHandler");
            if (handler == null) return null;
            MethodInfo match = FindMethod(handler, "Internal_LogException");
            return match ?? FindMethod(handler, "LogException");
        }

        private static MethodInfo FindMethod(Type handler, string name)
        {
            foreach (MethodInfo method in handler.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                ParameterInfo[] parameters = method.GetParameters();
                if (method.Name == name && parameters.Length == 2 && parameters[0].ParameterType == typeof(Exception)) return method;
            }
            return null;
        }
    }
}
