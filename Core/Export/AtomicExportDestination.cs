using System.Security.Cryptography;

namespace DSTVER.Core.Export;

internal sealed record AtomicDestinationResult(
    string DestinationPath,
    long ByteCount,
    string Sha256);

/// <summary>
/// Writes and hashes a temporary file beside the destination, then performs one atomic
/// replacement. Existing destinations remain untouched until serialization succeeds.
/// </summary>
internal static class AtomicExportDestination
{
    internal static async Task<AtomicDestinationResult> WriteAsync(
        string destinationPath,
        Func<Stream, CancellationToken, Task> writeAsync,
        CancellationToken cancellationToken = default)
    {
        return await WriteValidatedAsync(
                destinationPath,
                writeAsync,
                validateTemporaryAsync: null,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Performs optional read-back validation against the completed temporary file before
    /// the destination is replaced. A validation exception preserves any prior destination.
    /// </summary>
    internal static async Task<AtomicDestinationResult> WriteValidatedAsync(
        string destinationPath,
        Func<Stream, CancellationToken, Task> writeAsync,
        Func<string, CancellationToken, Task>? validateTemporaryAsync,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(destinationPath))
        {
            throw new ArgumentException("A destination path is required.", nameof(destinationPath));
        }

        ArgumentNullException.ThrowIfNull(writeAsync);

        string destination = Path.GetFullPath(destinationPath);
        string? directory = Path.GetDirectoryName(destination);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"Export destination directory does not exist: {directory}");
        }

        string fileName = Path.GetFileName(destination);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("The destination must identify a file.", nameof(destinationPath));
        }

        cancellationToken.ThrowIfCancellationRequested();
        string temporaryPath = CreateTemporaryPath(directory, fileName);

        try
        {
            await using (var stream = new FileStream(
                             temporaryPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 64 * 1024,
                             FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await writeAsync(stream, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            if (validateTemporaryAsync is not null)
            {
                await validateTemporaryAsync(temporaryPath, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }

            long byteCount = new FileInfo(temporaryPath).Length;
            string sha256 = await CalculateSha256Async(temporaryPath, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            Commit(temporaryPath, destination);
            return new AtomicDestinationResult(destination, byteCount, sha256);
        }
        catch
        {
            TryDeleteTemporary(temporaryPath);
            throw;
        }
    }

    private static string CreateTemporaryPath(string directory, string destinationFileName)
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            string candidate = Path.Combine(
                directory,
                $".{destinationFileName}.dstver-{Guid.NewGuid():N}.tmp");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException("Unable to allocate a unique temporary export path.");
    }

    private static async Task<string> CalculateSha256Async(
        string filePath,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        byte[] digest = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(digest).ToLowerInvariant();
    }

    private static void Commit(string temporaryPath, string destinationPath)
    {
        if (File.Exists(destinationPath))
        {
            File.Replace(temporaryPath, destinationPath, destinationBackupFileName: null, ignoreMetadataErrors: true);
            return;
        }

        File.Move(temporaryPath, destinationPath);
    }

    private static void TryDeleteTemporary(string temporaryPath)
    {
        try
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
        catch
        {
            // Preserve the original exception. A later support-bundle sweep may collect
            // a locked temporary file, but the destination itself was never replaced.
        }
    }
}
