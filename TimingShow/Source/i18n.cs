using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;

namespace TimingShow
{
    public static class i18n
    {
        public const string LanguageDirectoryName = "Lang";
        public const string DefaultLanguageCode = "en_us";
        private const string LegacyLanguageFileName = "lang.json";

        private const string StartupHintLanguageField = "StartupHintLanguage";

        private static readonly Dictionary<string, Dictionary<string, string>> _strings = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _displayNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _startupHintLanguages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> _languageCodes = new List<string>();
        private static string _defaultLanguage = DefaultLanguageCode;

        public static IEnumerable<string> AvailableLanguages => _languageCodes;

        public static string DisplayName(string language)
        {
            return !string.IsNullOrEmpty(language) && _displayNames.TryGetValue(language, out string name) ? name : language;
        }

        public static string StartupHintLanguage(string language)
        {
            return !string.IsNullOrEmpty(language)
                && _startupHintLanguages.TryGetValue(language, out string hintLanguage)
                && !string.IsNullOrEmpty(hintLanguage)
                ? hintLanguage
                : language;
        }

        public static bool UsesHangul(string language)
        {
            if (string.IsNullOrEmpty(language) || !_strings.TryGetValue(language, out Dictionary<string, string> table)) return false;

            foreach (string text in table.Values)
            {
                if (ContainsHangul(text)) return true;
            }

            return false;
        }

        public static void LoadLanguages(string modPath)
        {
            _strings.Clear();
            _displayNames.Clear();
            _startupHintLanguages.Clear();
            _languageCodes.Clear();

            try
            {
                string directory = Path.Combine(modPath, LanguageDirectoryName);
                if (Directory.Exists(directory))
                {
                    string[] files = Directory.GetFiles(directory, "*.json");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (string file in files) LoadLanguageFile(file);
                }

                int loadedLanguageCount = _languageCodes.Count;
                int loadedEntryCount = 0;
                foreach (Dictionary<string, string> table in _strings.Values) loadedEntryCount += table.Count;
                if (loadedLanguageCount == 0)
                {
                    ModContext.Logger.Error(LanguageDirectoryName + " contains no language files!");
                    _strings[DefaultLanguageCode] = new Dictionary<string, string>();
                    _languageCodes.Add(DefaultLanguageCode);
                }

                _languageCodes.Sort(StringComparer.OrdinalIgnoreCase);
                if (_strings.ContainsKey(DefaultLanguageCode))
                {
                    _languageCodes.Remove(DefaultLanguageCode);
                    _languageCodes.Insert(0, DefaultLanguageCode);
                }

                _defaultLanguage = _strings.ContainsKey(DefaultLanguageCode) ? DefaultLanguageCode : _languageCodes[0];
                DeleteLegacyLanguageFile(modPath);
                ModContext.Logger.Log($"Loaded {loadedLanguageCount} languages with {loadedEntryCount} entries.");
            }
            catch (Exception e)
            {
                ModContext.Logger.Error($"Failed to load languages: {e.Message}");
            }

            ApplyAutoLanguage();
        }

        private static void DeleteLegacyLanguageFile(string modPath)
        {
            if (string.IsNullOrEmpty(modPath) || !_strings.ContainsKey(DefaultLanguageCode)) return;

            string path = Path.Combine(modPath, LegacyLanguageFileName);
            if (!File.Exists(path)) return;

            try
            {
                File.Delete(path);
                ModContext.Logger.Log("Removed legacy " + LegacyLanguageFileName + ".");
            }
            catch (Exception e)
            {
                ModContext.Logger.Warning("Failed to remove legacy " + LegacyLanguageFileName + ": " + e.Message);
            }
        }

        public static void ApplyAutoLanguage()
        {
            Settings settings = ModContext.Settings;
            if (settings == null) return;

            settings.Language = settings.AutoLanguage ? DetectSystemLanguage() : ResolveLanguage(settings.Language) ?? _defaultLanguage;
        }

        public static string T(string key)
        {
            return T(key, ModContext.Settings?.Language);
        }

        public static string T(string key, string language)
        {
            if (!string.IsNullOrEmpty(language)
                && _strings.TryGetValue(language, out var languageStrings)
                && languageStrings.TryGetValue(key, out string text))
            {
                return text;
            }

            if (_strings.TryGetValue(_defaultLanguage, out var defaultStrings) && defaultStrings.TryGetValue(key, out string defaultText))
            {
                return defaultText;
            }

            return key;
        }

        private static void LoadLanguageFile(string file)
        {
            string code = NormalizeLanguageCode(Path.GetFileNameWithoutExtension(file));
            if (code.Length == 0 || _strings.ContainsKey(code)) return;

            JObject root;
            try
            {
                root = JObject.Parse(File.ReadAllText(file, Encoding.UTF8));
            }
            catch (Exception e)
            {
                LogLanguageProblem(code, $"Failed to load {LanguageDirectoryName}/{Path.GetFileName(file)}: {e.Message}");
                return;
            }

            if (!(root["Strings"] is JObject strings))
            {
                LogLanguageProblem(code, $"{LanguageDirectoryName}/{Path.GetFileName(file)} has no Strings object!");
                return;
            }

            Dictionary<string, string> table = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (JProperty property in strings.Properties())
            {
                table[property.Name] = property.Value.Type == JTokenType.String ? (string)property.Value : property.Value.ToString();
            }

            string displayName = (string)root["DisplayName"];
            string startupHintLanguage = (string)root[StartupHintLanguageField];
            _strings[code] = table;
            _displayNames[code] = string.IsNullOrWhiteSpace(displayName) ? code : displayName;
            if (!string.IsNullOrWhiteSpace(startupHintLanguage)) _startupHintLanguages[code] = startupHintLanguage.Trim();
            _languageCodes.Add(code);
        }

        private static void LogLanguageProblem(string code, string message)
        {
            if (string.Equals(code, DefaultLanguageCode, StringComparison.OrdinalIgnoreCase)) ModContext.Logger.Error(message);
            else ModContext.Logger.Warning(message);
        }

        private static string DetectSystemLanguage()
        {
            string matched = MatchLanguage(CultureInfo.CurrentUICulture) ?? MatchLanguage(CultureInfo.CurrentCulture);
            return matched ?? _defaultLanguage;
        }

        private static string MatchLanguage(CultureInfo culture)
        {
            if (culture == null) return null;

            return ResolveLanguage(culture.Name) ?? ResolveLanguage(culture.TwoLetterISOLanguageName);
        }

        private static string ResolveLanguage(string language)
        {
            string normalized = NormalizeLanguageCode(language);
            if (normalized.Length == 0) return null;

            foreach (string code in _languageCodes)
            {
                if (string.Equals(code, normalized, StringComparison.OrdinalIgnoreCase)) return code;
            }

            int separator = normalized.IndexOf('_');
            string tag = separator > 0 ? normalized.Substring(0, separator) : normalized;
            foreach (string code in _languageCodes)
            {
                if (string.Equals(code, tag, StringComparison.OrdinalIgnoreCase)) return code;
                if (code.StartsWith(tag + "_", StringComparison.OrdinalIgnoreCase)) return code;
            }

            foreach (KeyValuePair<string, string> pair in _displayNames)
            {
                if (string.Equals(pair.Value.Trim(), language?.Trim(), StringComparison.OrdinalIgnoreCase)) return pair.Key;
            }

            return null;
        }

        private static bool ContainsHangul(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;

            foreach (char character in text)
            {
                if ((character >= '\uAC00' && character <= '\uD7A3')
                    || (character >= '\u1100' && character <= '\u11FF')
                    || (character >= '\u3130' && character <= '\u318F'))
                {
                    return true;
                }
            }

            return false;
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
    }
}
