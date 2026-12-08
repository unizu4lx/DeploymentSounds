using System;
using System.Collections.Generic;

namespace DeploymentSounds
{
    internal sealed class Localization
    {
        private readonly Dictionary<string, Dictionary<string, string>> languages =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        public Localization()
        {
            foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes("DEPLOYMENT_SOUND_LANGUAGE"))
            {
                string language = Values.Text(node, "id");
                if (string.IsNullOrEmpty(language)) continue;
                if (!languages.TryGetValue(language, out Dictionary<string, string> table))
                {
                    table = new Dictionary<string, string>(StringComparer.Ordinal);
                    languages.Add(language, table);
                }
                foreach (ConfigNode.Value item in node.values)
                    if (item.name != "id") table[item.name] = item.value;
            }
        }

        public string Get(string key, string language)
        {
            if (languages.TryGetValue(language, out var selected) && selected.TryGetValue(key, out string value))
                return value;
            if (languages.TryGetValue("en-us", out var fallback) && fallback.TryGetValue(key, out value))
                return value;
            return key;
        }
    }
}
