using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DeploymentSounds
{
    internal static class Values
    {
        public static string Text(ConfigNode node, string key, string fallback = null) =>
            node?.GetValue(key)?.Trim() ?? fallback;

        public static float? Number(string value, float min, float max)
        {
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) ||
                float.IsNaN(parsed) || float.IsInfinity(parsed)) return null;
            return Mathf.Clamp(parsed, min, max);
        }

        public static float Number(ConfigNode node, string key, float fallback, float min, float max) =>
            Number(Text(node, key), min, max) ?? fallback;

        public static bool Flag(ConfigNode node, string key, bool fallback = false) =>
            bool.TryParse(Text(node, key), out bool value) ? value : fallback;
    }

    internal static class Log
    {
        private static readonly HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);
        public static bool DebugEnabled { get; set; }

        public static void WarnOnce(string key, string message)
        {
            if (reported.Add(key)) Debug.LogWarning("[DeploymentSounds] " + message);
        }

        public static void Trace(string message)
        {
            if (DebugEnabled) Debug.Log("[DeploymentSounds] " + message);
        }
    }

    internal sealed class ClipSet
    {
        public readonly string Start, Loop, End;
        public ClipSet(ConfigNode data)
        {
            Start = Values.Text(data, "start");
            Loop = Values.Text(data, "loop");
            End = Values.Text(data, "end");
        }
    }

    internal sealed class Profile
    {
        public readonly string Id;
        public readonly ClipSet Opening, Closing;
        public readonly float Gain, Pitch;
        public Profile(ConfigNode data)
        {
            Id = Values.Text(data, "id");
            Opening = new ClipSet(data.GetNode("OPEN"));
            Closing = data.HasNode("CLOSE") ? new ClipSet(data.GetNode("CLOSE")) : Opening;
            Gain = Values.Number(data, "gain", 1f, 0f, 5f);
            Pitch = Values.Number(data, "pitch", 1f, 0.25f, 3f);
        }
    }

    internal sealed class Category
    {
        public readonly string Id, Label;
        public readonly Profile Default;
        public Category(string id, string label, Profile profile)
        {
            Id = id;
            Label = label;
            Default = profile;
        }
    }

    internal sealed class Rule
    {
        public readonly string Part, Module, Animation, AnimationField, Category;
        public readonly string MotionField, OpeningValue, ClosingValue;
        public readonly int Index, Priority;
        public readonly Profile Profile;
        public readonly bool Exclude;
        public readonly float Volume, Pitch;
        public readonly float? Closed, Opened;

        public Rule(ConfigNode data, Dictionary<string, Profile> profiles)
        {
            Part = Values.Text(data, "part");
            Module = Values.Text(data, "module");
            Animation = Values.Text(data, "animation");
            AnimationField = Values.Text(data, "animationField");
            MotionField = Values.Text(data, "motionField");
            OpeningValue = Values.Text(data, "openingValue", "Deploying");
            ClosingValue = Values.Text(data, "closingValue", "Retracting");
            Category = Values.Text(data, "category");
            string profile = Values.Text(data, "profile");
            if (!string.IsNullOrEmpty(profile) && !profiles.TryGetValue(profile, out Profile))
                Log.WarnOnce("profile:" + profile, "Unknown sound profile " + profile);
            Index = (int)Values.Number(data, "moduleIndex", -1, -1, 2000);
            Priority = (int)Values.Number(data, "priority", 0, -10000, 10000);
            Exclude = Values.Flag(data, "exclude");
            Volume = Values.Number(data, "volume", 1, 0, 5);
            Pitch = Values.Number(data, "pitch", 1, 0.25f, 3);
            Closed = Values.Number(Values.Text(data, "closed"), 0, 1);
            Opened = Values.Number(Values.Text(data, "opened"), 0, 1);
        }

        public bool Matches(string part, PartModule module, int index, string animation)
        {
            if (!AppliesTo(part, module, index)) return false;
            if (string.IsNullOrEmpty(Animation) && string.IsNullOrEmpty(AnimationField)) return true;
            return !string.IsNullOrEmpty(animation) && ClipFor(module) == animation;
        }

        public bool AppliesTo(string part, PartModule module, int index) =>
            (string.IsNullOrEmpty(Part) || Part == part || Part.Replace('_', '.') == part) &&
            (Index < 0 || Index == index) && (string.IsNullOrEmpty(Module) || IsType(module, Module));

        public string ClipFor(PartModule module) => string.IsNullOrEmpty(AnimationField)
            ? Animation : Compatibility.ReadClipField(module, AnimationField);

        private static bool IsType(PartModule module, string name)
        {
            if (module.moduleName == name) return true;
            for (Type type = module.GetType(); type != null; type = type.BaseType)
                if (type.Name == name || type.FullName == name) return true;
            return false;
        }
    }

    // ModuleManager can attach this declarative marker to a part prefab.
    public sealed class DeploymentSoundRule : PartModule
    {
        internal ConfigNode RuleData { get; private set; }

        public override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);
            if (node.HasValue("category") || node.HasValue("exclude") || node.HasValue("profile") ||
                node.HasValue("volume") || node.HasValue("pitch") || node.HasValue("closed") || node.HasValue("opened"))
                RuleData = node.CreateCopy();
        }
    }

    internal sealed class Catalog
    {
        public readonly Dictionary<string, Profile> Profiles = new Dictionary<string, Profile>(StringComparer.Ordinal);
        public readonly Dictionary<string, Category> Categories = new Dictionary<string, Category>(StringComparer.Ordinal);
        private readonly List<Rule> rules = new List<Rule>();
        private readonly Dictionary<AvailablePart, Rule[]> partRules = new Dictionary<AvailablePart, Rule[]>();

        public Catalog()
        {
            foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes("DEPLOYMENT_SOUND_PROFILE"))
            {
                var profile = new Profile(node);
                if (!string.IsNullOrEmpty(profile.Id)) Profiles[profile.Id] = profile;
            }

            foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes("DEPLOYMENT_SOUND_CATEGORY"))
            {
                string id = Values.Text(node, "id");
                string profile = Values.Text(node, "profile", "");
                if (!string.IsNullOrEmpty(id) && Profiles.TryGetValue(profile, out Profile definition))
                    Categories[id] = new Category(id, Values.Text(node, "label", id), definition);
                else Log.WarnOnce("category:" + id, "Category " + id + " has no valid default profile");
            }

            foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes("DEPLOYMENT_SOUND_RULE"))
                rules.Add(new Rule(node, Profiles));
        }

        public Rule Match(Part part, PartModule module, int i, string clip, bool explicitClip)
        {
            Rule best = null;
            foreach (Rule rule in RulesFor(part))
            {
                if (explicitClip && string.IsNullOrEmpty(rule.Animation) &&
                    string.IsNullOrEmpty(rule.AnimationField) && !rule.Exclude) continue;
                if (rule.Matches(part.partInfo?.name, module, i, clip) &&
                    (best == null || rule.Priority >= best.Priority)) best = rule;
            }

            if (best?.Category != null && !Categories.ContainsKey(best.Category))
                Log.WarnOnce("category-rule:" + best.Category, "Rule uses unknown category " + best.Category);
            return best;
        }

        public IEnumerable<string> ExtraClips(Part part, PartModule module, int index, string known)
        {
            foreach (Rule rule in RulesFor(part))
            {
                if (rule.Exclude || !rule.AppliesTo(part.partInfo?.name, module, index)) continue;
                string clip = rule.ClipFor(module);
                if (!string.IsNullOrEmpty(clip) && clip != known) yield return clip;
            }
        }

        private IEnumerable<Rule> RulesFor(Part part)
        {
            foreach (Rule rule in rules) yield return rule;
            AvailablePart info = part.partInfo;
            if (info == null) yield break;
            if (!partRules.TryGetValue(info, out Rule[] compiled))
            {
                var local = new List<Rule>();
                if (info.partPrefab != null)
                    foreach (PartModule module in info.partPrefab.Modules)
                        if (module is DeploymentSoundRule marker && marker.RuleData != null)
                            local.Add(new Rule(marker.RuleData, Profiles));
                compiled = local.ToArray();
                partRules.Add(info, compiled);
            }
            foreach (Rule rule in compiled) yield return rule;
        }
    }
}
