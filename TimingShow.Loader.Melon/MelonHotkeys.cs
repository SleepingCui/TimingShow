using MelonLoader;
using UnityEngine;

namespace TimingShow.Melon
{
    public static class MelonHotkeys
    {
        private const string CategoryName = "TimingShow";
        private const string ConfigKeyIdentifier = "ConfigKey";
        private const KeyCode FallbackKey = KeyCode.F9;

        private static MelonPreferences_Entry<KeyCode> _configKey;

        public static void Initialize(Settings settings)
        {
            var category = MelonPreferences.CreateCategory(CategoryName, "TimingShow");
            string label = i18n.T("Label_ConfigKey").TrimEnd(' ', ':', '：');
            _configKey = category.CreateEntry(ConfigKeyIdentifier, settings.ConfigKey, label, i18n.T("Melon_ConfigKey_Desc"));
            _configKey.OnEntryValueChanged.Subscribe((oldKey, newKey) =>
            {
                if (newKey != KeyCode.None)
                    settings.ConfigKey = newKey;
            });
            Apply(settings);
            MelonPreferences.Save();
        }

        public static void Apply(Settings settings)
        {
            if (settings == null || _configKey == null) return;

            KeyCode key = _configKey.Value;
            if (key != KeyCode.None)
            {
                settings.ConfigKey = key;
                return;
            }

            settings.ConfigKey = FallbackKey;
            _configKey.Value = FallbackKey;
        }

        public static void SetConfigKey(KeyCode key)
        {
            if (_configKey == null) return;

            _configKey.Value = key;
            MelonPreferences.Save();
        }

        public static bool IsPressed(KeyCode key, HotkeyModifiers modifiers)
        {
            if (key == KeyCode.None || !Input.GetKeyDown(key)) return false;
            return IsModifierKey(key) || ModifiersMatch(modifiers);
        }

        public static bool ModifiersMatch(HotkeyModifiers modifiers)
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            return ctrl == ((modifiers & HotkeyModifiers.Ctrl) != 0)
                && shift == ((modifiers & HotkeyModifiers.Shift) != 0)
                && alt == ((modifiers & HotkeyModifiers.Alt) != 0);
        }

        public static HotkeyModifiers ModifiersFromEvent(Event evt)
        {
            HotkeyModifiers modifiers = HotkeyModifiers.None;
            if (evt.control) modifiers |= HotkeyModifiers.Ctrl;
            if (evt.shift) modifiers |= HotkeyModifiers.Shift;
            if (evt.alt) modifiers |= HotkeyModifiers.Alt;
            return modifiers;
        }

        public static bool IsModifierKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.LeftControl:
                case KeyCode.RightControl:
                case KeyCode.LeftShift:
                case KeyCode.RightShift:
                case KeyCode.LeftAlt:
                case KeyCode.RightAlt:
                case KeyCode.LeftCommand:
                case KeyCode.RightCommand:
                case KeyCode.LeftWindows:
                case KeyCode.RightWindows:
                    return true;
                default:
                    return false;
            }
        }

        public static string DescribeConfigKey()
        {
            Settings settings = ModContext.Settings;
            if (settings == null) return i18n.T("Status_Disabled");
            return Format(settings.ConfigKey, settings.ConfigKeyModifiers);
        }

        public static string Format(KeyCode key, HotkeyModifiers modifiers)
        {
            if (key == KeyCode.None) return i18n.T("Status_Disabled");
            string text = key.ToString();
            if ((modifiers & HotkeyModifiers.Alt) != 0) text = "Alt+" + text;
            if ((modifiers & HotkeyModifiers.Shift) != 0) text = "Shift+" + text;
            if ((modifiers & HotkeyModifiers.Ctrl) != 0) text = "Ctrl+" + text;
            return text;
        }
    }
}
