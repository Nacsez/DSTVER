using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace DSTVER.Core.Diagnostics
{
    internal static class OverlayDebugLogger
    {
        private static readonly object Sync = new();
        private static readonly DateTime SessionStartedUtc = DateTime.UtcNow;
        private static readonly bool HasCustomLogPath = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DSTVER_OVERLAY_DEBUG_LOG_PATH"));
        private static readonly bool Enabled = ParseEnabledFlag();
        private static readonly HashSet<string> ProfileFilter = ParseProfileFilter();
        private static readonly string LogPath = ResolveLogPath();
        private static readonly string? LatestLogPath = ResolveLatestLogPath();
        private static bool _headerWritten;
        private static bool _writeFaulted;

        public static bool IsEnabled => Enabled;
        public static string CurrentLogPath => LogPath;
        public static string? CurrentLatestLogPath => LatestLogPath;

        public static bool ShouldLogProfile(string? profileCode)
        {
            if (!Enabled)
            {
                return false;
            }

            if (ProfileFilter.Count == 0)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(profileCode))
            {
                return false;
            }

            return ProfileFilter.Contains(profileCode.Trim().ToUpperInvariant());
        }

        public static void Write(string message)
        {
            if (!Enabled || _writeFaulted)
            {
                return;
            }

            lock (Sync)
            {
                try
                {
                    EnsureHeaderNoLock();
                    AppendLineNoLock($"{DateTime.UtcNow:O} {message}{Environment.NewLine}");
                }
                catch (Exception ex)
                {
                    _writeFaulted = true;
                    Debug.WriteLine($"OverlayDebugLogger disabled after write failure: {ex}");
                }
            }
        }

        private static void EnsureHeaderNoLock()
        {
            if (_headerWritten)
            {
                return;
            }

            string? directory = Path.GetDirectoryName(LogPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (!string.IsNullOrWhiteSpace(LatestLogPath))
            {
                string? latestDirectory = Path.GetDirectoryName(LatestLogPath);
                if (!string.IsNullOrWhiteSpace(latestDirectory))
                {
                    Directory.CreateDirectory(latestDirectory);
                }
            }

            string filterSummary = ProfileFilter.Count == 0
                ? "*"
                : string.Join(",", ProfileFilter.OrderBy(profile => profile, StringComparer.OrdinalIgnoreCase));

            string header =
                $"{Environment.NewLine}===== Overlay Debug Session {SessionStartedUtc:O} ====={Environment.NewLine}" +
                $"sessionLog={LogPath}{Environment.NewLine}" +
                (!string.IsNullOrWhiteSpace(LatestLogPath)
                    ? $"latestLog={LatestLogPath}{Environment.NewLine}"
                    : string.Empty) +
                $"processId={Environment.ProcessId}{Environment.NewLine}" +
                $"baseDirectory={AppContext.BaseDirectory}{Environment.NewLine}" +
                $"currentDirectory={Environment.CurrentDirectory}{Environment.NewLine}" +
                $"profileFilter={filterSummary}{Environment.NewLine}";

            File.AppendAllText(LogPath, header);
            if (!string.IsNullOrWhiteSpace(LatestLogPath))
            {
                File.WriteAllText(LatestLogPath, header);
            }
            _headerWritten = true;
        }

        private static bool ParseEnabledFlag()
        {
#if DEBUG
            string? raw = Environment.GetEnvironmentVariable("DSTVER_OVERLAY_DEBUG");
            if (string.IsNullOrWhiteSpace(raw))
            {
                return true;
            }

            if (TryParseFlagToken(raw, out bool enabled))
            {
                return enabled;
            }

            return true;
#else
            return false;
#endif
        }

        private static HashSet<string> ParseProfileFilter()
        {
            var profiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string? raw = Environment.GetEnvironmentVariable("DSTVER_OVERLAY_DEBUG_PROFILE");
            if (string.IsNullOrWhiteSpace(raw))
            {
                return profiles;
            }

            string[] separators = { ",", ";", " " };
            string[] tokens = raw.Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                profiles.Add(tokens[i].ToUpperInvariant());
            }

            return profiles;
        }

        private static string ResolveLogPath()
        {
            string? custom = Environment.GetEnvironmentVariable("DSTVER_OVERLAY_DEBUG_LOG_PATH");
            if (!string.IsNullOrWhiteSpace(custom))
            {
                string fullCustom = Path.GetFullPath(custom);
                if (Path.HasExtension(fullCustom))
                {
                    return fullCustom;
                }

                return Path.Combine(
                    fullCustom,
                    $"overlay-debug-{SessionStartedUtc:yyyyMMdd-HHmmss}-pid{Environment.ProcessId}.log");
            }

            string projectRoot = ResolveProjectRoot();
            return Path.Combine(
                projectRoot,
                "build-logs",
                "overlay-debug",
                $"overlay-debug-{SessionStartedUtc:yyyyMMdd-HHmmss}-pid{Environment.ProcessId}.log");
        }

        private static string? ResolveLatestLogPath()
        {
            if (HasCustomLogPath)
            {
                return null;
            }

            string? directory = Path.GetDirectoryName(LogPath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                return null;
            }

            return Path.Combine(directory, "overlay-debug.latest.log");
        }

        private static string ResolveProjectRoot()
        {
            DirectoryInfo? current = new(AppContext.BaseDirectory);
            while (current is not null)
            {
                if (File.Exists(Path.Combine(current.FullName, "DSTVER.csproj")))
                {
                    return current.FullName;
                }

                current = current.Parent;
            }

            return AppContext.BaseDirectory;
        }

        private static bool TryParseFlagToken(string raw, out bool enabled)
        {
            string token = raw.Trim();
            if (token.Equals("1", StringComparison.OrdinalIgnoreCase) ||
                token.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                token.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
                token.Equals("on", StringComparison.OrdinalIgnoreCase))
            {
                enabled = true;
                return true;
            }

            if (token.Equals("0", StringComparison.OrdinalIgnoreCase) ||
                token.Equals("false", StringComparison.OrdinalIgnoreCase) ||
                token.Equals("no", StringComparison.OrdinalIgnoreCase) ||
                token.Equals("off", StringComparison.OrdinalIgnoreCase))
            {
                enabled = false;
                return true;
            }

            enabled = false;
            return false;
        }

        private static void AppendLineNoLock(string text)
        {
            File.AppendAllText(LogPath, text);
            if (!string.IsNullOrWhiteSpace(LatestLogPath))
            {
                File.AppendAllText(LatestLogPath, text);
            }
        }
    }
}
