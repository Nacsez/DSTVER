using System.Collections.Concurrent;
using System.Text;

namespace DSTVER.Infrastructure.Settings;

internal interface ISettingsFileSystem
{
    bool FileExists(string path);

    void CreateDirectory(string path);

    void WriteAllBytesAndFlushToDisk(string path, ReadOnlySpan<byte> bytes);

    void ReplaceFile(string sourcePath, string destinationPath, string backupPath);

    void MoveFile(string sourcePath, string destinationPath);

    void DeleteFile(string path);
}

internal sealed class PhysicalSettingsFileSystem : ISettingsFileSystem
{
    public static PhysicalSettingsFileSystem Instance { get; } = new();

    private PhysicalSettingsFileSystem()
    {
    }

    public bool FileExists(string path) => File.Exists(path);

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public void WriteAllBytesAndFlushToDisk(string path, ReadOnlySpan<byte> bytes)
    {
        using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 16 * 1024,
            FileOptions.WriteThrough);
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
    }

    public void ReplaceFile(string sourcePath, string destinationPath, string backupPath)
    {
        try
        {
            File.Replace(sourcePath, destinationPath, backupPath, ignoreMetadataErrors: true);
        }
        catch (PlatformNotSupportedException)
        {
            File.Move(sourcePath, destinationPath, overwrite: true);
        }
    }

    public void MoveFile(string sourcePath, string destinationPath) =>
        File.Move(sourcePath, destinationPath);

    public void DeleteFile(string path) => File.Delete(path);
}

internal static class SettingsFileSynchronization
{
    private static readonly ConcurrentDictionary<string, object> FileLocks =
        new(StringComparer.OrdinalIgnoreCase);

    public static void Execute(string filePath, Action<string> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        string canonicalPath = Canonicalize(filePath);
        lock (FileLocks.GetOrAdd(canonicalPath, static _ => new object()))
        {
            action(canonicalPath);
        }
    }

    public static T Execute<T>(string filePath, Func<string, T> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        string canonicalPath = Canonicalize(filePath);
        lock (FileLocks.GetOrAdd(canonicalPath, static _ => new object()))
        {
            return action(canonicalPath);
        }
    }

    private static string Canonicalize(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A settings file path is required.", nameof(filePath));
        }

        return Path.GetFullPath(filePath);
    }
}

internal static class AtomicSettingsFileWriter
{
    private static readonly UTF8Encoding Utf8WithoutBom = new(false, true);

    public static void WriteText(
        string filePath,
        string content,
        ISettingsFileSystem? fileSystem = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        WriteBytes(filePath, Utf8WithoutBom.GetBytes(content), fileSystem);
    }

    public static void WriteBytes(
        string filePath,
        ReadOnlySpan<byte> bytes,
        ISettingsFileSystem? fileSystem = null)
    {
        ISettingsFileSystem fs = fileSystem ?? PhysicalSettingsFileSystem.Instance;
        string destinationPath = Path.GetFullPath(filePath);
        string directory = Path.GetDirectoryName(destinationPath) ??
            throw new ArgumentException("The settings file must have a parent directory.", nameof(filePath));
        fs.CreateDirectory(directory);

        string fileName = Path.GetFileName(destinationPath);
        string token = $"{Environment.ProcessId}.{Guid.NewGuid():N}";
        string temporaryPath = Path.Combine(directory, $".{fileName}.{token}.tmp");
        string backupPath = Path.Combine(directory, $".{fileName}.{token}.bak");
        bool destinationExisted = fs.FileExists(destinationPath);
        bool committed = false;

        try
        {
            fs.WriteAllBytesAndFlushToDisk(temporaryPath, bytes);
            if (destinationExisted)
            {
                fs.ReplaceFile(temporaryPath, destinationPath, backupPath);
            }
            else
            {
                fs.MoveFile(temporaryPath, destinationPath);
            }

            committed = true;
        }
        catch
        {
            RestoreBackupIfRequired(fs, destinationPath, backupPath);
            throw;
        }
        finally
        {
            TryDelete(fs, temporaryPath);
            if (committed || fs.FileExists(destinationPath))
            {
                TryDelete(fs, backupPath);
            }
        }
    }

    private static void RestoreBackupIfRequired(
        ISettingsFileSystem fileSystem,
        string destinationPath,
        string backupPath)
    {
        if (!fileSystem.FileExists(backupPath))
        {
            return;
        }

        if (!fileSystem.FileExists(destinationPath))
        {
            try
            {
                fileSystem.MoveFile(backupPath, destinationPath);
                return;
            }
            catch
            {
                // Preserve the backup for manual recovery if restoration also fails.
                return;
            }
        }

        TryDelete(fileSystem, backupPath);
    }

    private static void TryDelete(ISettingsFileSystem fileSystem, string path)
    {
        try
        {
            if (fileSystem.FileExists(path))
            {
                fileSystem.DeleteFile(path);
            }
        }
        catch
        {
            // Cleanup must not hide the original write/commit result.
        }
    }
}
