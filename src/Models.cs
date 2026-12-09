using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace MagnetPC
{
    public enum ActionType
    {
        CustomRatio = 0,
        Maximize = 1,
        Center = 2,
        Restore = 3,
        NextDisplay = 4,
        PrevDisplay = 5
    }

    [Flags]
    public enum HotkeyModifiers
    {
        None = 0,
        Alt = 1,
        Ctrl = 2,
        Shift = 4,
        Win = 8
    }

    [DataContract]
    public class ShortcutBinding
    {
        [DataMember]
        public string Id { get; set; }

        [DataMember]
        public string Name { get; set; }

        [DataMember]
        public string Category { get; set; }

        [DataMember]
        public ActionType Action { get; set; }

        [DataMember]
        public HotkeyModifiers Modifiers { get; set; }

        [DataMember]
        public int KeyCode { get; set; }

        [DataMember]
        public double X { get; set; }

        [DataMember]
        public double Y { get; set; }

        [DataMember]
        public double Width { get; set; }

        [DataMember]
        public double Height { get; set; }

        [DataMember]
        public bool Enabled { get; set; }

        public ShortcutBinding()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "";
            Category = "Custom";
            Action = ActionType.CustomRatio;
            Modifiers = HotkeyModifiers.None;
            KeyCode = 0;
            Enabled = true;
        }

        public ShortcutBinding Clone()
        {
            ShortcutBinding copy = new ShortcutBinding();
            copy.Id = Id;
            copy.Name = Name;
            copy.Category = Category;
            copy.Action = Action;
            copy.Modifiers = Modifiers;
            copy.KeyCode = KeyCode;
            copy.X = X;
            copy.Y = Y;
            copy.Width = Width;
            copy.Height = Height;
            copy.Enabled = Enabled;
            return copy;
        }
    }

    [DataContract]
    public class AppConfig
    {
        [DataMember]
        public int WindowGap { get; set; }

        [DataMember]
        public bool DisableWinArrowSnap { get; set; }

        [DataMember]
        public List<ShortcutBinding> Shortcuts { get; set; }

        public AppConfig()
        {
            WindowGap = 0;
            DisableWinArrowSnap = true;
            Shortcuts = new List<ShortcutBinding>();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            DisableWinArrowSnap = true;
        }

        public AppConfig Clone()
        {
            AppConfig copy = new AppConfig();
            copy.WindowGap = WindowGap;
            copy.DisableWinArrowSnap = DisableWinArrowSnap;
            copy.Shortcuts = new List<ShortcutBinding>();
            if (Shortcuts != null)
            {
                for (int i = 0; i < Shortcuts.Count; i++)
                {
                    if (Shortcuts[i] != null)
                    {
                        copy.Shortcuts.Add(Shortcuts[i].Clone());
                    }
                }
            }
            return copy;
        }
    }

    public static class ConfigManager
    {
        public static string GetDefaultConfigPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(Path.Combine(appData, "MagnetPC"), "config.json");
        }

        public static AppConfig CreateDefaultConfig()
        {
            AppConfig cfg = new AppConfig();
            cfg.WindowGap = 0;
            cfg.DisableWinArrowSnap = true;

            HotkeyModifiers winAlt = HotkeyModifiers.Win | HotkeyModifiers.Alt;
            HotkeyModifiers winAltShift = HotkeyModifiers.Win | HotkeyModifiers.Alt | HotkeyModifiers.Shift;

            // Halves
            cfg.Shortcuts.Add(MakeRatio("left-half", "Left Half", "Halves", winAlt, 0x25, 0.0, 0.0, 0.5, 1.0));
            cfg.Shortcuts.Add(MakeRatio("right-half", "Right Half", "Halves", winAlt, 0x27, 0.5, 0.0, 0.5, 1.0));
            cfg.Shortcuts.Add(MakeRatio("top-half", "Top Half", "Halves", winAlt, 0x26, 0.0, 0.0, 1.0, 0.5));
            cfg.Shortcuts.Add(MakeRatio("bottom-half", "Bottom Half", "Halves", winAlt, 0x28, 0.0, 0.5, 1.0, 0.5));

            // Quarters
            cfg.Shortcuts.Add(MakeRatio("top-left", "Top Left", "Quarters", winAlt, (int)'U', 0.0, 0.0, 0.5, 0.5));
            cfg.Shortcuts.Add(MakeRatio("top-right", "Top Right", "Quarters", winAlt, (int)'I', 0.5, 0.0, 0.5, 0.5));
            cfg.Shortcuts.Add(MakeRatio("bottom-left", "Bottom Left", "Quarters", winAlt, (int)'J', 0.0, 0.5, 0.5, 0.5));
            cfg.Shortcuts.Add(MakeRatio("bottom-right", "Bottom Right", "Quarters", winAlt, (int)'K', 0.5, 0.5, 0.5, 0.5));

            // Thirds
            double oneThird = 1.0 / 3.0;
            double twoThirds = 2.0 / 3.0;
            cfg.Shortcuts.Add(MakeRatio("left-third", "Left Third", "Thirds", winAlt, (int)'D', 0.0, 0.0, oneThird, 1.0));
            cfg.Shortcuts.Add(MakeRatio("center-third", "Center Third", "Thirds", winAlt, (int)'F', oneThird, 0.0, oneThird, 1.0));
            cfg.Shortcuts.Add(MakeRatio("right-third", "Right Third", "Thirds", winAlt, (int)'G', twoThirds, 0.0, oneThird, 1.0));

            // Two-Thirds
            cfg.Shortcuts.Add(MakeRatio("first-two-thirds", "First Two-Thirds", "Two-Thirds", winAlt, (int)'E', 0.0, 0.0, twoThirds, 1.0));
            cfg.Shortcuts.Add(MakeRatio("last-two-thirds", "Last Two-Thirds", "Two-Thirds", winAlt, (int)'T', oneThird, 0.0, twoThirds, 1.0));

            // Actions
            cfg.Shortcuts.Add(MakeAction("maximize", "Maximize", "Actions", ActionType.Maximize, winAlt, 0x0D));
            cfg.Shortcuts.Add(MakeAction("center", "Center", "Actions", ActionType.Center, winAlt, (int)'C'));
            cfg.Shortcuts.Add(MakeAction("restore", "Restore", "Actions", ActionType.Restore, winAlt, 0x08));

            // Display
            cfg.Shortcuts.Add(MakeAction("next-display", "Next Display", "Display", ActionType.NextDisplay, winAltShift, 0x27));
            cfg.Shortcuts.Add(MakeAction("prev-display", "Previous Display", "Display", ActionType.PrevDisplay, winAltShift, 0x25));

            return cfg;
        }

        private static ShortcutBinding MakeRatio(
            string id,
            string name,
            string category,
            HotkeyModifiers mods,
            int keyCode,
            double x,
            double y,
            double w,
            double h)
        {
            ShortcutBinding b = new ShortcutBinding();
            b.Id = id;
            b.Name = name;
            b.Category = category;
            b.Action = ActionType.CustomRatio;
            b.Modifiers = mods;
            b.KeyCode = keyCode;
            b.X = x;
            b.Y = y;
            b.Width = w;
            b.Height = h;
            b.Enabled = true;
            return b;
        }

        private static ShortcutBinding MakeAction(
            string id,
            string name,
            string category,
            ActionType action,
            HotkeyModifiers mods,
            int keyCode)
        {
            ShortcutBinding b = new ShortcutBinding();
            b.Id = id;
            b.Name = name;
            b.Category = category;
            b.Action = action;
            b.Modifiers = mods;
            b.KeyCode = keyCode;
            b.Enabled = true;
            return b;
        }

        public static AppConfig Load()
        {
            return Load(GetDefaultConfigPath());
        }

        public static AppConfig Load(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    AppConfig defaults = CreateDefaultConfig();
                    Save(defaults, path);
                    return defaults;
                }

                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length == 0)
                {
                    return CreateDefaultConfig();
                }

                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppConfig));
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    AppConfig loaded = serializer.ReadObject(ms) as AppConfig;
                    if (loaded == null || loaded.Shortcuts == null || loaded.Shortcuts.Count == 0)
                    {
                        return CreateDefaultConfig();
                    }

                    loaded.WindowGap = ClampInt(loaded.WindowGap, 0, 48);
                    for (int i = 0; i < loaded.Shortcuts.Count; i++)
                    {
                        ShortcutBinding s = loaded.Shortcuts[i];
                        if (string.IsNullOrEmpty(s.Id))
                        {
                            s.Id = Guid.NewGuid().ToString("N");
                        }
                        if (string.IsNullOrEmpty(s.Category))
                        {
                            s.Category = "Custom";
                        }
                    }
                    return loaded;
                }
            }
            catch
            {
                return CreateDefaultConfig();
            }
        }

        public static void Save(AppConfig config)
        {
            Save(config, GetDefaultConfigPath());
        }

        public static void Save(AppConfig config, string path)
        {
            if (config == null)
            {
                return;
            }

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            config.WindowGap = ClampInt(config.WindowGap, 0, 48);

            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppConfig));
            using (MemoryStream ms = new MemoryStream())
            {
                serializer.WriteObject(ms, config);
                string json = Encoding.UTF8.GetString(ms.ToArray());
                File.WriteAllText(path, json, new UTF8Encoding(false));
            }
        }

        public static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static string FormatHotkey(HotkeyModifiers mods, int keyCode)
        {
            if (keyCode <= 0)
            {
                return "None";
            }

            List<string> parts = new List<string>();
            if ((mods & HotkeyModifiers.Win) != 0) parts.Add("Win");
            if ((mods & HotkeyModifiers.Ctrl) != 0) parts.Add("Ctrl");
            if ((mods & HotkeyModifiers.Alt) != 0) parts.Add("Alt");
            if ((mods & HotkeyModifiers.Shift) != 0) parts.Add("Shift");
            parts.Add(FormatKeyName(keyCode));
            return string.Join(" + ", parts.ToArray());
        }

        public static string FormatKeyName(int vk)
        {
            if (vk >= (int)'A' && vk <= (int)'Z')
            {
                return ((char)vk).ToString();
            }
            if (vk >= (int)'0' && vk <= (int)'9')
            {
                return ((char)vk).ToString();
            }
            if (vk >= 0x70 && vk <= 0x87)
            {
                return "F" + (vk - 0x6F).ToString();
            }
            if (vk >= 0x60 && vk <= 0x69)
            {
                return "Num" + (vk - 0x60).ToString();
            }

            switch (vk)
            {
                case 0x08: return "Backspace";
                case 0x09: return "Tab";
                case 0x0D: return "Enter";
                case 0x1B: return "Esc";
                case 0x20: return "Space";
                case 0x21: return "PageUp";
                case 0x22: return "PageDown";
                case 0x23: return "End";
                case 0x24: return "Home";
                case 0x25: return "Left";
                case 0x26: return "Up";
                case 0x27: return "Right";
                case 0x28: return "Down";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0xBA: return ";";
                case 0xBB: return "=";
                case 0xBC: return ",";
                case 0xBD: return "-";
                case 0xBE: return ".";
                case 0xBF: return "/";
                case 0xC0: return "`";
                case 0xDB: return "[";
                case 0xDC: return "\\";
                case 0xDD: return "]";
                case 0xDE: return "'";
                default: return string.Format("Key(0x{0:X2})", vk);
            }
        }

        public static string FormatActionLabel(ActionType action)
        {
            switch (action)
            {
                case ActionType.CustomRatio: return "Custom Ratio";
                case ActionType.Maximize: return "Maximize";
                case ActionType.Center: return "Center";
                case ActionType.Restore: return "Restore";
                case ActionType.NextDisplay: return "Next Display";
                case ActionType.PrevDisplay: return "Previous Display";
                default: return action.ToString();
            }
        }

        public static string FormatRatioSummary(ShortcutBinding b)
        {
            if (b == null) return "";
            if (b.Action != ActionType.CustomRatio)
            {
                return FormatActionLabel(b.Action);
            }

            return string.Format(
                "{0:0.#}%, {1:0.#}% ({2:0.#}% x {3:0.#}%)",
                b.X * 100.0,
                b.Y * 100.0,
                b.Width * 100.0,
                b.Height * 100.0);
        }
    }
}
