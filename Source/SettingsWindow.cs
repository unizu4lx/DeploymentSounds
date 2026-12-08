using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeploymentSounds
{
    internal sealed class SettingsWindow
    {
        private const string LockId = "DeploymentSounds.Settings";
        private static readonly string[] Tabs = { "General", "Mechanisms", "Audio", "Advanced" };
        private readonly DeploymentSoundsAddon addon;
        private readonly Localization locale;
        private readonly List<Category> categories;
        private readonly List<string> profiles = new List<string> { "" };
        private readonly int windowId;
        private Texture2D background;
        private GUIStyle window, heading, smallButton;
        private Rect rect;
        private Vector2 scroll;
        private int tab, managedCategory;
        private bool resetPending, inputLocked;

        public SettingsWindow(DeploymentSoundsAddon addon, Catalog catalog, Localization locale)
        {
            this.addon = addon;
            this.locale = locale;
            categories = new List<Category>(catalog.Categories.Values);
            profiles.AddRange(catalog.Profiles.Keys);
            profiles.Sort(StringComparer.Ordinal);
            windowId = addon.GetInstanceID();
            rect = new Rect(Mathf.Max(4, Screen.width - 440), 52, 418, 390);
        }

        private Settings S => addon.Options;
        private string T(string key) => locale.Get(key, S.Language);

        private void CreateStyles()
        {
            background = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            background.SetPixel(0, 0, new Color(0.018f, 0.021f, 0.024f, 0.90f));
            background.Apply(false, true);
            window = new GUIStyle(GUI.skin.window)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(12, 12, 27, 10)
            };
            window.normal.background = background;
            window.onNormal.background = background;
            window.focused.background = background;
            window.onFocused.background = background;
            window.active.background = background;
            window.onActive.background = background;
            window.normal.textColor = Color.white;
            window.focused.textColor = Color.white;
            window.onNormal.textColor = Color.white;
            window.onFocused.textColor = Color.white;
            heading = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            smallButton = new GUIStyle(GUI.skin.button) { fontSize = 12 };
        }

        public void Draw()
        {
            if (window == null) CreateStyles();
            float width = Mathf.Min(418f, Screen.width - 8f);
            float height = Mathf.Min(390f, Screen.height - 8f);
            rect.width = width;
            rect.height = height;
            rect.x = Mathf.Clamp(rect.x, 4f, Screen.width - width - 4f);
            rect.y = Mathf.Clamp(rect.y, 4f, Screen.height - height - 4f);
            rect = GUILayout.Window(windowId, rect, DrawContents, "Deployment Sounds", window,
                GUILayout.Width(width), GUILayout.Height(height));
            var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            bool inside = addon.WindowOpen && rect.Contains(mouse);
            if (inside && !inputLocked)
            {
                InputLockManager.SetControlLock(ControlTypes.ALLBUTCAMERAS, LockId);
                inputLocked = true;
            }
            else if (!inside) Unlock();
        }

        private void DrawContents(int id)
        {
            if (GUI.Button(new Rect(rect.width - 34, 3, 25, 21), "×", smallButton))
                addon.CloseWindow();

            GUILayout.BeginHorizontal();
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool wasSelected = i == tab;
                if (GUILayout.Toggle(wasSelected, T(Tabs[i]), smallButton, GUILayout.Height(24)) && !wasSelected)
                {
                    tab = i;
                    scroll = Vector2.zero;
                    resetPending = false;
                    addon.StopPreview();
                }
            }
            GUILayout.EndHorizontal();

            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(rect.height - 65f));
            bool changedBefore = GUI.changed;
            GUI.changed = false;
            switch (tab)
            {
                case 0: General(); break;
                case 1: Mechanisms(); break;
                case 2: Audio(); break;
                case 3: Advanced(); break;
            }
            if (GUI.changed) addon.SettingsChanged();
            GUI.changed |= changedBefore;
            GUILayout.EndScrollView();
            GUI.DragWindow(new Rect(0, 0, rect.width - 40f, 24));
        }

        private void General()
        {
            S.Enabled = GUILayout.Toggle(S.Enabled, T("Enabled"));
            S.Muted = GUILayout.Toggle(S.Muted, T("Mute"));
            S.Master = Slider("Master", S.Master, 0, 5);
            S.Distance = Slider("Distance", S.Distance, 10, 500, "m", 1f);
            S.Voices = Mathf.RoundToInt(Slider("Voices", S.Voices, 1, 24, "", 1f));
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("Language"));
            if (GUILayout.Button(S.Language == "ru" ? "Русский" : "English", smallButton, GUILayout.Width(100)))
            {
                S.Language = S.Language == "ru" ? "en-us" : "ru";
                addon.SettingsChanged();
            }
            GUILayout.EndHorizontal();
        }

        private void Mechanisms()
        {
            foreach (Category category in categories)
            {
                CategorySettings options = S.For(category.Id);
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.BeginHorizontal();
                GUILayout.Label(T(category.Label), heading);
                options.Enabled = GUILayout.Toggle(options.Enabled, T("On"), GUILayout.Width(60));
                GUILayout.EndHorizontal();
                options.Volume = Slider("Volume", options.Volume, 0, 5);
                options.Open = Slider("OpenVolume", options.Open, 0, 5);
                options.Close = Slider("CloseVolume", options.Close, 0, 5);
                GUILayout.BeginHorizontal();
                bool before = GUI.enabled;
                GUI.enabled = before && S.Enabled && !S.Muted && options.Enabled;
                if (GUILayout.Button(T("ListenOpen"), smallButton)) addon.Preview(category, true);
                if (GUILayout.Button(T("ListenClose"), smallButton)) addon.Preview(category, false);
                GUI.enabled = before;
                if (GUILayout.Button(T("Stop"), smallButton, GUILayout.Width(67))) addon.StopPreview();
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }
        }

        private void Audio()
        {
            S.Interior = Slider("Interior", S.Interior, 0, 5);
            S.Exterior = Slider("Exterior", S.Exterior, 0, 5);
            S.Vacuum = GUILayout.Toggle(S.Vacuum, T("Vacuum"));
            S.Pressure = Slider("Pressure", S.Pressure, 0, 1);
            S.Vibration = Slider("Vibration", S.Vibration, 0, 1);
            S.PitchRandom = Slider("PitchRandom", S.PitchRandom, 0, 0.25f);
            S.GainRandom = Slider("GainRandom", S.GainRandom, 0, 0.5f);
            S.Fade = Slider("Fade", S.Fade, 0.02f, 0.6f, "ms", 1000f);
            S.Spatial = Slider("Spatial", S.Spatial, 0, 1);
        }

        private void Advanced()
        {
            S.Debug = GUILayout.Toggle(S.Debug, T("Debug"));
            S.Nearby = GUILayout.Toggle(S.Nearby, T("Nearby"));
            S.IdleHz = Mathf.Round(Slider("IdleHz", S.IdleHz, 4, 30, "Hz", 1f));
            GUILayout.Space(6);
            GUILayout.Label(T("Profiles"), heading);
            if (categories.Count > 0)
            {
                Category category = categories[managedCategory];
                managedCategory = Cycle(managedCategory, categories.Count, T(category.Label));
                category = categories[managedCategory];
                CategorySettings options = S.For(category.Id);
                int index = Math.Max(0, profiles.IndexOf(options.Profile));
                string display = index == 0 ? T("Default") + " (" + category.Default.Id + ")" : profiles[index];
                int selected = Cycle(index, profiles.Count, display);
                if (selected != index)
                {
                    options.Profile = profiles[selected];
                    addon.SettingsChanged();
                    addon.StopPreview();
                }
            }
            GUILayout.Space(6);
            if (GUILayout.Button(T(resetPending ? "ConfirmReset" : "Reset"), smallButton))
            {
                if (resetPending)
                {
                    resetPending = false;
                    addon.RestoreDefaults();
                }
                else resetPending = true;
            }
        }

        private int Cycle(int current, int count, string label)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("‹", smallButton, GUILayout.Width(28))) current = (current + count - 1) % count;
            GUILayout.Label(label);
            if (GUILayout.Button("›", smallButton, GUILayout.Width(28))) current = (current + 1) % count;
            GUILayout.EndHorizontal();
            return current;
        }

        private float Slider(string key, float value, float min, float max, string unit = "%", float scale = 100f)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(T(key));
            string suffix = unit == "m" ? T("Meters") : unit == "ms" ? T("Millis") : unit == "Hz" ? T("Hertz") : unit;
            GUILayout.Label(Mathf.RoundToInt(value * scale).ToString(CultureInfo.InvariantCulture) + (suffix.Length == 0 || suffix == "%" ? suffix : " " + suffix), GUILayout.Width(65f));
            value = GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(117f));
            GUILayout.EndHorizontal();
            return value;
        }

        public void Unlock()
        {
            if (!inputLocked) return;
            InputLockManager.RemoveControlLock(LockId);
            inputLocked = false;
        }

        public void Dispose()
        {
            Unlock();
            if (background != null) Object.Destroy(background);
        }
    }
}
