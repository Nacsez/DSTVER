using System.Collections.ObjectModel;
using System.Text;

namespace DSTVER.Infrastructure.Settings
{
    internal sealed class IniStore
    {
        private readonly Dictionary<string, Dictionary<string, string>> sections =
            new(StringComparer.OrdinalIgnoreCase);

        public static IniStore Load(string filePath)
        {
            var store = new IniStore();
            if (!File.Exists(filePath))
            {
                return store;
            }

            string currentSection = string.Empty;
            foreach (string rawLine in File.ReadAllLines(filePath))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#'))
                {
                    continue;
                }

                if (line.StartsWith('[') && line.EndsWith(']'))
                {
                    currentSection = NormalizeSectionName(line[1..^1]);
                    store.EnsureSection(currentSection);
                    continue;
                }

                int separatorIndex = line.IndexOf('=');
                if (separatorIndex <= 0)
                {
                    continue;
                }

                string key = NormalizeKey(line[..separatorIndex]);
                if (key.Length == 0)
                {
                    continue;
                }

                string value = line[(separatorIndex + 1)..].Trim();
                store.SetValue(currentSection, key, value);
            }

            return store;
        }

        public void Save(string filePath)
        {
            Save(filePath, PhysicalSettingsFileSystem.Instance);
        }

        internal void Save(string filePath, ISettingsFileSystem fileSystem)
        {
            ArgumentNullException.ThrowIfNull(fileSystem);
            SettingsFileSynchronization.Execute(
                filePath,
                canonicalPath => AtomicSettingsFileWriter.WriteText(
                    canonicalPath,
                    Serialize(),
                    fileSystem));
        }

        internal string Serialize()
        {
            var output = new StringBuilder();
            bool firstSection = true;
            foreach ((string sectionName, Dictionary<string, string> entries) in sections.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (!firstSection)
                {
                    output.Append("\r\n");
                }

                firstSection = false;
                if (sectionName.Length > 0)
                {
                    output.Append('[').Append(sectionName).Append("]\r\n");
                }

                foreach ((string key, string value) in entries.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
                {
                    output.Append(key).Append('=').Append(value).Append("\r\n");
                }
            }

            return output.ToString();
        }

        public void EnsureSection(string sectionName)
        {
            sectionName = NormalizeSectionName(sectionName);
            if (!sections.ContainsKey(sectionName))
            {
                sections[sectionName] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }
        }

        public bool TryGetValue(string sectionName, string key, out string value)
        {
            sectionName = NormalizeSectionName(sectionName);
            key = NormalizeKey(key);
            if (sections.TryGetValue(sectionName, out Dictionary<string, string>? section) &&
                section.TryGetValue(key, out string? existingValue))
            {
                value = existingValue;
                return true;
            }

            value = string.Empty;
            return false;
        }

        public void SetValue(string sectionName, string key, string value)
        {
            sectionName = NormalizeSectionName(sectionName);
            key = NormalizeKey(key);
            EnsureSection(sectionName);
            sections[sectionName][key] = value ?? string.Empty;
        }

        public IEnumerable<KeyValuePair<string, string>> GetSectionEntries(string sectionName)
        {
            sectionName = NormalizeSectionName(sectionName);
            if (!sections.TryGetValue(sectionName, out Dictionary<string, string>? section))
            {
                return [];
            }

            return new ReadOnlyDictionary<string, string>(section);
        }

        private static string NormalizeSectionName(string sectionName)
        {
            return sectionName?.Trim() ?? string.Empty;
        }

        private static string NormalizeKey(string key)
        {
            return key?.Trim() ?? string.Empty;
        }
    }
}
