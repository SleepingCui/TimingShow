using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TimingShow.Update;

namespace TimingShow.Bootstrap
{
    internal sealed class StartupIntegrityReport
    {
        public bool Enabled;
        public bool CoreUsable;
        public bool NeedsRepair;
        public string Summary = string.Empty;
        public string WarningSummary = string.Empty;
        public readonly List<string> Problems = new List<string>();
        public readonly List<string> Warnings = new List<string>();

        public void Finish()
        {
            NeedsRepair = Enabled && Problems.Count > 0;
            Summary = string.Join(", ", Problems.ToArray());
            WarningSummary = string.Join(", ", Warnings.ToArray());
        }
    }

    internal static class StartupIntegrity
    {
        public const string SettingKey = "Startup_VerifyFiles";
        public const string SettingsGroup = "Startup";
        public const string GroupedSettingKey = "VerifyFiles";
        public const string RuntimeGuardKey = "Startup_RuntimeGuard";
        public const string RuntimeGuardGroupedKey = "RuntimeGuard";
        public const string BootstrapFileName = "TimingShow.UpdateBootstrap.dll";

        private const string CoreAssemblyName = "TimingShow";
        private const string UpdaterFileName = "TimingShow.Updater.dll";
        private const string UpdaterAssemblyName = "TimingShow.Updater";
        private const string BootstrapAssemblyName = "TimingShow.UpdateBootstrap";
        private const string RequiredLanguageCode = "en_us";

        public static StartupIntegrityReport Check(string modPath, string corePath, string pluginsPath, bool melonLayout, string loaderFileName, string settingsPath)
        {
            string coreDirectory = string.IsNullOrEmpty(corePath) ? modPath : corePath;
            StartupIntegrityReport report = new StartupIntegrityReport();
            report.Enabled = IsEnabled(settingsPath);
            if (report.Enabled)
            {
                string coreProblem = CheckAssembly(Path.Combine(coreDirectory, RepairInstaller.CoreFileName), CoreAssemblyName);
                report.CoreUsable = coreProblem == null;
                Add(report, coreProblem);
                Add(report, CheckAssembly(Path.Combine(coreDirectory, UpdaterFileName), UpdaterAssemblyName));
                Add(report, CheckAssembly(Path.Combine(modPath, loaderFileName), Path.GetFileNameWithoutExtension(loaderFileName)));
                CheckLanguage(coreDirectory, report);
                if (melonLayout)
                {
                    if (!string.IsNullOrEmpty(pluginsPath)) Add(report, CheckAssembly(Path.Combine(pluginsPath, BootstrapFileName), BootstrapAssemblyName));
                }
                else
                {
                    Add(report, CheckInfo(coreDirectory));
                }
            }

            report.Finish();
            return report;
        }

        public static bool IsEnabled(string settingsPath)
        {
            return ReadBool(settingsPath, SettingKey, GroupedSettingKey, GroupedSettingKey);
        }

        public static bool IsRuntimeGuardEnabled(string settingsPath)
        {
            return ReadBool(settingsPath, RuntimeGuardKey, RuntimeGuardGroupedKey, RuntimeGuardGroupedKey);
        }

        private static bool ReadBool(string settingsPath, string flatKey, string groupedKey, string nestedKey)
        {
            if (string.IsNullOrEmpty(settingsPath) || !File.Exists(settingsPath)) return true;

            try
            {
                Dictionary<string, object> settings = JsonText.ParseObject(File.ReadAllText(settingsPath));
                object value;
                Dictionary<string, object> advanced = GetObject(settings, "Advanced");
                Dictionary<string, object> startup = GetObject(advanced, "Startup");
                if (startup != null && startup.TryGetValue(nestedKey, out value) && value is bool) return (bool)value;

                if (!settings.TryGetValue(flatKey, out value))
                {
                    object group;
                    Dictionary<string, object> section = settings.TryGetValue(SettingsGroup, out group) ? group as Dictionary<string, object> : null;
                    if (section == null || !section.TryGetValue(groupedKey, out value)) return true;
                }
                if (!(value is bool)) return true;
                return (bool)value;
            }
            catch (Exception)
            {
                return true;
            }
        }

        private static Dictionary<string, object> GetObject(Dictionary<string, object> values, string key)
        {
            object value;
            if (values == null || !values.TryGetValue(key, out value)) return null;
            return value as Dictionary<string, object>;
        }

        public static string ResolveLoaderFileName(string modPath, string fallback)
        {
            string candidate = null;
            try
            {
                string location = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(location)) candidate = TrimToAssemblyName(Path.GetFileName(location));
            }
            catch (Exception)
            {
            }

            if (candidate != null && File.Exists(Path.Combine(modPath, candidate))) return candidate;
            return fallback;
        }

        internal static string TrimToAssemblyName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            int index = fileName.IndexOf(".dll", StringComparison.OrdinalIgnoreCase);
            if (index < 0) return null;
            return fileName.Substring(0, index + 4);
        }

        private static void Add(StartupIntegrityReport report, string problem)
        {
            if (problem != null) report.Problems.Add(problem);
        }

        private static string CheckAssembly(string path, string expectedName)
        {
            string fileName = Path.GetFileName(path);
            if (!File.Exists(path)) return fileName + " is missing";

            try
            {
                if (new FileInfo(path).Length == 0) return fileName + " is empty";
            }
            catch (Exception)
            {
                return fileName + " could not be read";
            }

            try
            {
                AssemblyName assembly = AssemblyName.GetAssemblyName(path);
                if (assembly == null || !string.Equals(assembly.Name, expectedName, StringComparison.OrdinalIgnoreCase)) return fileName + " is not " + expectedName;
            }
            catch (BadImageFormatException)
            {
                return fileName + " is corrupted";
            }
            catch (FileLoadException)
            {
                return fileName + " is corrupted";
            }
            catch (Exception)
            {
                return fileName + " could not be read";
            }

            return null;
        }

        private static void CheckLanguage(string modPath, StartupIntegrityReport report)
        {
            string directory = Path.Combine(modPath, RepairInstaller.LanguageDirectoryName);
            if (Directory.Exists(directory))
            {
                string[] files;
                try
                {
                    files = Directory.GetFiles(directory, "*.json");
                }
                catch (Exception)
                {
                    Add(report, RepairInstaller.LanguageDirectoryName + " could not be read");
                    return;
                }

                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                bool requiredFound = false;
                foreach (string file in files)
                {
                    string problem = CheckLanguageFile(file);
                    if (IsRequiredLanguageFile(file))
                    {
                        requiredFound = true;
                        Add(report, problem);
                    }
                    else if (problem != null)
                    {
                        report.Warnings.Add(problem);
                    }
                }

                if (!requiredFound) report.Problems.Add(RequiredLanguageFileName());
                return;
            }

            string legacy = Path.Combine(modPath, RepairInstaller.LegacyLanguageFileName);
            if (File.Exists(legacy)) report.Problems.Add(RepairInstaller.LegacyLanguageFileName + " was replaced by " + RepairInstaller.LanguageDirectoryName + "/");
            else report.Problems.Add(RequiredLanguageFileName());
        }

        private static string RequiredLanguageFileName()
        {
            return RepairInstaller.LanguageDirectoryName + "/" + RequiredLanguageCode + ".json is missing";
        }

        private static bool IsRequiredLanguageFile(string path)
        {
            return string.Equals(NormalizeLanguageCode(Path.GetFileNameWithoutExtension(path)), RequiredLanguageCode, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeLanguageCode(string language)
        {
            if (string.IsNullOrWhiteSpace(language)) return string.Empty;

            StringBuilder builder = new StringBuilder(language.Length);
            foreach (char character in language.Trim())
            {
                if (character == '-' || character == '_' || char.IsWhiteSpace(character))
                {
                    if (builder.Length > 0 && builder[builder.Length - 1] != '_') builder.Append('_');
                    continue;
                }
                builder.Append(char.ToLowerInvariant(character));
            }

            return builder.ToString().Trim('_');
        }

        private static string CheckLanguageFile(string path)
        {
            string name = RepairInstaller.LanguageDirectoryName + "/" + Path.GetFileName(path);
            if (SafeLength(path) == 0) return name + " is empty";

            try
            {
                Dictionary<string, object> content = JsonText.ParseObject(File.ReadAllText(path));
                object strings;
                if (!content.TryGetValue("Strings", out strings) || !(strings is Dictionary<string, object> table) || table.Count == 0)
                    return name + " has no Strings";
            }
            catch (FormatException)
            {
                return name + " is not valid JSON";
            }
            catch (Exception)
            {
                return name + " could not be read";
            }

            return null;
        }

        private static string CheckInfo(string modPath)
        {
            string path = Path.Combine(modPath, RepairInstaller.InfoFileName);
            if (!File.Exists(path)) return RepairInstaller.InfoFileName + " is missing";

            try
            {
                Dictionary<string, object> info = JsonText.ParseObject(File.ReadAllText(path));
                if (!HasText(info, "Id")) return RepairInstaller.InfoFileName + " has no Id";
                if (!HasText(info, "EntryMethod")) return RepairInstaller.InfoFileName + " has no EntryMethod";
            }
            catch (FormatException)
            {
                return RepairInstaller.InfoFileName + " is not valid JSON";
            }
            catch (Exception)
            {
                return RepairInstaller.InfoFileName + " could not be read";
            }

            return null;
        }

        private static bool HasText(Dictionary<string, object> values, string key)
        {
            object value;
            return values.TryGetValue(key, out value) && value is string && !string.IsNullOrEmpty((string)value);
        }

        private static long SafeLength(string path)
        {
            try
            {
                return new FileInfo(path).Length;
            }
            catch (Exception)
            {
                return 1;
            }
        }
    }
}
