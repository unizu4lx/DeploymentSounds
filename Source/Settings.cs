using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEngine;

namespace DeploymentSounds
{
    internal sealed class CategorySettings
    {
        public bool Enabled = true;
        public float Volume = 1f, Open = 1f, Close = 1f;
        public string Profile = "";
    }

    internal sealed class Settings
    {
        public bool Enabled = true, Muted, Vacuum = true, Debug, Nearby = true;
        public float Master = 1f, Distance = 100f, Interior = 0.75f, Exterior = 1f,
            Pressure = 0.8f, Vibration = 0.35f, PitchRandom = 0.055f, GainRandom = 0.10f,
            Fade = 0.12f, Spatial = 1f, IdleHz = 16f;
        public int Voices = 10;
        public string Language = "en-us";
        private readonly Dictionary<string, CategorySettings> categories = new Dictionary<string, CategorySettings>();

        public CategorySettings For(string id)
        {
            if (!categories.TryGetValue(id, out CategorySettings value))
            {
                value = new CategorySettings();
                categories.Add(id, value);
            }
            return value;
        }

        public Profile Select(Category category, Catalog catalog) =>
            catalog.Profiles.TryGetValue(For(category.Id).Profile, out Profile profile) ? profile : category.Default;

        public static Settings Read(ConfigNode node)
        {
            var s = new Settings();
            if (node == null) return s;
            s.Enabled = Values.Flag(node, "enabled", s.Enabled);
            s.Muted = Values.Flag(node, "muted", s.Muted);
            s.Vacuum = Values.Flag(node, "vacuum", s.Vacuum);
            s.Debug = Values.Flag(node, "debug", s.Debug);
            s.Nearby = Values.Flag(node, "nearby", s.Nearby);
            s.Master = Values.Number(node, "master", s.Master, 0, 5);
            s.Distance = Values.Number(node, "distance", s.Distance, 10, 500);
            s.Interior = Values.Number(node, "interior", s.Interior, 0, 5);
            s.Exterior = Values.Number(node, "exterior", s.Exterior, 0, 5);
            s.Pressure = Values.Number(node, "pressure", s.Pressure, 0, 1);
            s.Vibration = Values.Number(node, "vibration", s.Vibration, 0, 1);
            s.PitchRandom = Values.Number(node, "pitchRandom", s.PitchRandom, 0, 0.25f);
            s.GainRandom = Values.Number(node, "gainRandom", s.GainRandom, 0, 0.5f);
            s.Fade = Values.Number(node, "fade", s.Fade, 0.02f, 0.6f);
            s.Spatial = Values.Number(node, "spatial", s.Spatial, 0, 1);
            s.IdleHz = Values.Number(node, "idleHz", s.IdleHz, 4, 30);
            s.Voices = (int)Values.Number(node, "voices", s.Voices, 1, 24);
            s.Language = Values.Text(node, "language", s.Language) == "ru" ? "ru" : "en-us";

            foreach (ConfigNode item in node.GetNodes("CATEGORY"))
            {
                string id = Values.Text(item, "id");
                if (string.IsNullOrEmpty(id)) continue;
                CategorySettings category = s.For(id);
                category.Enabled = Values.Flag(item, "enabled", category.Enabled);
                category.Volume = Values.Number(item, "volume", category.Volume, 0, 5);
                category.Open = Values.Number(item, "open", category.Open, 0, 5);
                category.Close = Values.Number(item, "close", category.Close, 0, 5);
                category.Profile = Values.Text(item, "profile", "");
            }
            return s;
        }

        public ConfigNode Write()
        {
            var node = new ConfigNode("DEPLOYMENT_SOUNDS_SETTINGS");
            node.AddValue("schema", 1);
            node.AddValue("enabled", Enabled);
            node.AddValue("muted", Muted);
            node.AddValue("vacuum", Vacuum);
            node.AddValue("debug", Debug);
            node.AddValue("nearby", Nearby);
            WriteFloat(node, "master", Master);
            WriteFloat(node, "distance", Distance);
            WriteFloat(node, "interior", Interior);
            WriteFloat(node, "exterior", Exterior);
            WriteFloat(node, "pressure", Pressure);
            WriteFloat(node, "vibration", Vibration);
            WriteFloat(node, "pitchRandom", PitchRandom);
            WriteFloat(node, "gainRandom", GainRandom);
            WriteFloat(node, "fade", Fade);
            WriteFloat(node, "spatial", Spatial);
            WriteFloat(node, "idleHz", IdleHz);
            node.AddValue("voices", Voices);
            node.AddValue("language", Language);

            foreach (var category in categories)
            {
                ConfigNode item = node.AddNode("CATEGORY");
                item.AddValue("id", category.Key);
                item.AddValue("enabled", category.Value.Enabled);
                WriteFloat(item, "volume", category.Value.Volume);
                WriteFloat(item, "open", category.Value.Open);
                WriteFloat(item, "close", category.Value.Close);
                item.AddValue("profile", category.Value.Profile);
            }

            return node;
        }

        private static void WriteFloat(ConfigNode node, string key, float value) =>
            node.AddValue(key, value.ToString("R", CultureInfo.InvariantCulture));
    }

    internal static class SettingsStore
    {
        private static readonly string Pathname = Path.Combine(KSPUtil.ApplicationRootPath,
            "GameData", "DeploymentSounds", "PluginData", "Settings.cfg");

        public static Settings Load()
        {
            try
            {
                if (File.Exists(Pathname)) return Settings.Read(ConfigNode.Load(Pathname)?.GetNode("DEPLOYMENT_SOUNDS_SETTINGS"));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is FormatException)
            {
                Log.WarnOnce("settings-read", "Cannot read settings: " + ex.Message);
            }
            return new Settings();
        }

        public static bool Save(Settings settings)
        {
            string temporary = Pathname + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Pathname));
                var file = new ConfigNode();
                file.AddNode(settings.Write());
                if (!file.Save(temporary)) throw new IOException("ConfigNode.Save failed");
                if (File.Exists(Pathname)) File.Replace(temporary, Pathname, null);
                else File.Move(temporary, Pathname);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.WarnOnce("settings-write", "Cannot save settings: " + ex.Message);
                return false;
            }
        }
    }
}
