using System.Text.Json;

namespace DSTVER.UI.Forms
{
    internal sealed record PartFolderAlias(string Name, string Path);

    /// <summary>
    /// Owns the persisted Parts List folder aliases without depending on any window state.
    /// Entries retain creation order, and invalid persisted entries are ignored so one damaged
    /// preference cannot prevent the Parts List from opening.
    /// </summary>
    internal sealed class PartFolderAliasCatalog
    {
        private readonly List<PartFolderAlias> aliases;
        private readonly IReadOnlyList<PartFolderAlias> readOnlyAliases;

        private PartFolderAliasCatalog(IEnumerable<PartFolderAlias> aliases)
        {
            this.aliases = [.. aliases];
            readOnlyAliases = this.aliases.AsReadOnly();
        }

        public IReadOnlyList<PartFolderAlias> Aliases => readOnlyAliases;

        public static PartFolderAliasCatalog Empty => new([]);

        public static PartFolderAliasCatalog Parse(string? serialized)
        {
            if (string.IsNullOrWhiteSpace(serialized))
            {
                return new PartFolderAliasCatalog([]);
            }

            try
            {
                using JsonDocument document = JsonDocument.Parse(serialized);
                if (document.RootElement.ValueKind != JsonValueKind.Array)
                {
                    return new PartFolderAliasCatalog([]);
                }

                var recovered = new List<PartFolderAlias>();
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (JsonElement element in document.RootElement.EnumerateArray())
                {
                    if (element.ValueKind != JsonValueKind.Object ||
                        !TryReadString(element, "Name", out string? rawName) ||
                        !TryReadString(element, "Path", out string? rawPath) ||
                        !TryNormalizeName(rawName, out string name) ||
                        !TryNormalizePath(rawPath, out string path) ||
                        !names.Add(name))
                    {
                        continue;
                    }

                    recovered.Add(new PartFolderAlias(name, path));
                }

                return new PartFolderAliasCatalog(recovered);
            }
            catch (JsonException)
            {
                return new PartFolderAliasCatalog([]);
            }
        }

        public bool TryAdd(
            string? requestedName,
            string? requestedPath,
            out PartFolderAlias? addedAlias,
            out string validationMessage)
        {
            addedAlias = null;
            if (!TryNormalizeName(requestedName, out string name))
            {
                validationMessage = "Enter a name for this parts-folder alias.";
                return false;
            }

            if (aliases.Any(candidate =>
                    string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                validationMessage = $"An alias named '{name}' already exists.";
                return false;
            }

            if (!TryNormalizePath(requestedPath, out string path) || !Directory.Exists(path))
            {
                validationMessage = "Choose an existing parts folder.";
                return false;
            }

            addedAlias = new PartFolderAlias(name, path);
            aliases.Add(addedAlias);
            validationMessage = string.Empty;
            return true;
        }

        public bool TryRemove(string? requestedName, out PartFolderAlias? removedAlias)
        {
            removedAlias = null;
            if (!TryNormalizeName(requestedName, out string name))
            {
                return false;
            }

            int index = aliases.FindIndex(candidate =>
                string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                return false;
            }

            removedAlias = aliases[index];
            aliases.RemoveAt(index);
            return true;
        }

        public string Serialize()
        {
            return JsonSerializer.Serialize(aliases);
        }

        private static bool TryNormalizeName(string? requestedName, out string normalizedName)
        {
            normalizedName = requestedName?.Trim() ?? string.Empty;
            return normalizedName.Length > 0;
        }

        private static bool TryNormalizePath(string? requestedPath, out string normalizedPath)
        {
            normalizedPath = string.Empty;
            string candidate = requestedPath?.Trim() ?? string.Empty;
            if (candidate.Length == 0 || !Path.IsPathFullyQualified(candidate))
            {
                return false;
            }

            try
            {
                normalizedPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));
                return normalizedPath.Length > 0;
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return false;
            }
        }

        private static bool TryReadString(
            JsonElement element,
            string propertyName,
            out string? value)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (property.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase) &&
                    property.Value.ValueKind == JsonValueKind.String)
                {
                    value = property.Value.GetString();
                    return true;
                }
            }

            value = null;
            return false;
        }
    }
}
