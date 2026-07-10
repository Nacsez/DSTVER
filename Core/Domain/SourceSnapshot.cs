using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;

namespace DSTVER.Core.Domain
{
    /// <summary>
    /// Describes how source bytes were decoded into the immutable text snapshot.
    /// </summary>
    public enum SourceEncodingDetection
    {
        ByteOrderMark,
        ValidUtf8,
        Latin1Fallback
    }

    /// <summary>
    /// Describes the line-ending convention present in a source document.
    /// Counts for individual terminators remain available when
    /// <see cref="SourceNewlineStyle.Mixed"/> is used.
    /// </summary>
    public enum SourceNewlineStyle
    {
        None,
        CrLf,
        Lf,
        Cr,
        Mixed
    }

    public sealed record SourceEncodingMetadata(
        string WebName,
        int CodePage,
        bool HasByteOrderMark,
        int PreambleLength,
        SourceEncodingDetection Detection,
        bool HadDecodingErrors);

    public sealed record SourceNewlineMetadata(
        SourceNewlineStyle Style,
        int CrLfCount,
        int LfCount,
        int CrCount,
        bool EndsWithNewline)
    {
        public int TotalCount => CrLfCount + LfCount + CrCount;
    }

    /// <summary>
    /// File-system observations captured with a source snapshot. Nullable fields are used for
    /// snapshots created from supplied bytes rather than an existing file.
    /// </summary>
    public sealed record SourceFileMetadata(
        long Length,
        DateTimeOffset? CreationTimeUtc,
        DateTimeOffset? LastWriteTimeUtc,
        FileAttributes? Attributes)
    {
        public static SourceFileMetadata ForSuppliedBytes(long length)
        {
            if (length < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(length));
            }

            return new SourceFileMetadata(length, null, null, null);
        }
    }

    /// <summary>
    /// One one-based logical source line. Character offsets and lengths refer to
    /// <see cref="SourceSnapshot.Text"/> and exclude the line terminator.
    /// </summary>
    public readonly record struct SourceLineInfo(
        int LineNumber,
        int StartCharacterIndex,
        int CharacterLength,
        int TerminatorLength)
    {
        public int EndCharacterIndex => StartCharacterIndex + CharacterLength;
    }

    /// <summary>
    /// An immutable, content-addressed view of a source file. Exact bytes, decoded text,
    /// metadata, and line offsets are captured once so downstream stages cannot observe
    /// different versions of the same path.
    /// </summary>
    public sealed class SourceSnapshot
    {
        private SourceSnapshot(
            string canonicalPath,
            ImmutableArray<byte> bytes,
            string text,
            SourceEncodingMetadata encoding,
            SourceNewlineMetadata newlines,
            ImmutableArray<SourceLineInfo> lineIndex,
            SourceFileMetadata fileMetadata,
            DateTimeOffset capturedAtUtc)
        {
            CanonicalPath = canonicalPath;
            Bytes = bytes;
            Text = text;
            Encoding = encoding;
            Newlines = newlines;
            LineIndex = lineIndex;
            FileMetadata = fileMetadata;
            CapturedAtUtc = capturedAtUtc;
            Sha256 = Convert.ToHexString(SHA256.HashData(bytes.AsSpan())).ToLowerInvariant();
        }

        public string CanonicalPath { get; }
        public string FileName => Path.GetFileName(CanonicalPath);
        public ImmutableArray<byte> Bytes { get; }
        public string Text { get; }
        public SourceEncodingMetadata Encoding { get; }
        public SourceNewlineMetadata Newlines { get; }
        public ImmutableArray<SourceLineInfo> LineIndex { get; }
        public SourceFileMetadata FileMetadata { get; }
        public DateTimeOffset CapturedAtUtc { get; }
        public string Sha256 { get; }
        public int ByteLength => Bytes.Length;
        public bool FileLengthMatchesContent => FileMetadata.Length == ByteLength;

        /// <summary>
        /// Reads a file once and captures its exact content and current file-system metadata.
        /// </summary>
        public static SourceSnapshot Load(string filePath)
        {
            string canonicalPath = CanonicalizePath(filePath);
            byte[] bytes = File.ReadAllBytes(canonicalPath);

            var fileInfo = new FileInfo(canonicalPath);
            fileInfo.Refresh();
            var metadata = new SourceFileMetadata(
                fileInfo.Length,
                new DateTimeOffset(fileInfo.CreationTimeUtc),
                new DateTimeOffset(fileInfo.LastWriteTimeUtc),
                fileInfo.Attributes);

            return Create(canonicalPath, bytes, metadata, DateTimeOffset.UtcNow);
        }

        /// <summary>
        /// Creates a snapshot from supplied bytes. The input is copied before it is retained.
        /// This is useful for tests, streams, and callers that already performed the only file read.
        /// </summary>
        public static SourceSnapshot FromBytes(
            string sourcePath,
            ReadOnlySpan<byte> bytes,
            SourceFileMetadata? fileMetadata = null,
            DateTimeOffset? capturedAtUtc = null)
        {
            string canonicalPath = CanonicalizePath(sourcePath);
            SourceFileMetadata metadata = fileMetadata ?? SourceFileMetadata.ForSuppliedBytes(bytes.Length);
            return Create(canonicalPath, bytes, metadata, capturedAtUtc ?? DateTimeOffset.UtcNow);
        }

        public string GetLineText(int lineNumber)
        {
            if (lineNumber < 1 || lineNumber > LineIndex.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(lineNumber));
            }

            SourceLineInfo line = LineIndex[lineNumber - 1];
            return Text.Substring(line.StartCharacterIndex, line.CharacterLength);
        }

        private static SourceSnapshot Create(
            string canonicalPath,
            ReadOnlySpan<byte> sourceBytes,
            SourceFileMetadata metadata,
            DateTimeOffset capturedAtUtc)
        {
            if (metadata.Length < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(metadata), "File length cannot be negative.");
            }

            byte[] copiedBytes = sourceBytes.ToArray();
            ImmutableArray<byte> bytes = ImmutableArray.Create(copiedBytes);
            DecodedSource decoded = Decode(bytes.AsSpan());
            (SourceNewlineMetadata newlines, ImmutableArray<SourceLineInfo> lineIndex) = BuildLineIndex(decoded.Text);

            return new SourceSnapshot(
                canonicalPath,
                bytes,
                decoded.Text,
                decoded.Metadata,
                newlines,
                lineIndex,
                metadata,
                capturedAtUtc.ToUniversalTime());
        }

        private static string CanonicalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A source path is required.", nameof(path));
            }

            return Path.GetFullPath(path);
        }

        private static DecodedSource Decode(ReadOnlySpan<byte> bytes)
        {
            if (HasPrefix(bytes, 0x00, 0x00, 0xFE, 0xFF))
            {
                return DecodeKnownEncoding(bytes, new UTF32Encoding(true, false, true), 4);
            }

            if (HasPrefix(bytes, 0xFF, 0xFE, 0x00, 0x00))
            {
                return DecodeKnownEncoding(bytes, new UTF32Encoding(false, false, true), 4);
            }

            if (HasPrefix(bytes, 0xEF, 0xBB, 0xBF))
            {
                return DecodeKnownEncoding(bytes, new UTF8Encoding(false, true), 3);
            }

            if (HasPrefix(bytes, 0xFE, 0xFF))
            {
                return DecodeKnownEncoding(bytes, new UnicodeEncoding(true, false, true), 2);
            }

            if (HasPrefix(bytes, 0xFF, 0xFE))
            {
                return DecodeKnownEncoding(bytes, new UnicodeEncoding(false, false, true), 2);
            }

            var strictUtf8 = new UTF8Encoding(false, true);
            try
            {
                string text = strictUtf8.GetString(bytes);
                return new DecodedSource(
                    text,
                    CreateEncodingMetadata(strictUtf8, false, 0, SourceEncodingDetection.ValidUtf8, false));
            }
            catch (DecoderFallbackException)
            {
                string text = global::System.Text.Encoding.Latin1.GetString(bytes);
                return new DecodedSource(
                    text,
                    CreateEncodingMetadata(global::System.Text.Encoding.Latin1, false, 0, SourceEncodingDetection.Latin1Fallback, false));
            }
        }

        private static bool HasPrefix(ReadOnlySpan<byte> bytes, params byte[] prefix)
        {
            return bytes.Length >= prefix.Length && bytes[..prefix.Length].SequenceEqual(prefix);
        }

        private static DecodedSource DecodeKnownEncoding(
            ReadOnlySpan<byte> bytes,
            Encoding strictEncoding,
            int preambleLength)
        {
            ReadOnlySpan<byte> content = bytes[preambleLength..];
            try
            {
                string text = strictEncoding.GetString(content);
                return new DecodedSource(
                    text,
                    CreateEncodingMetadata(
                        strictEncoding,
                        true,
                        preambleLength,
                        SourceEncodingDetection.ByteOrderMark,
                        false));
            }
            catch (DecoderFallbackException)
            {
                Encoding replacementEncoding = CreateReplacementEncoding(strictEncoding.CodePage);
                string text = replacementEncoding.GetString(content);
                return new DecodedSource(
                    text,
                    CreateEncodingMetadata(
                        replacementEncoding,
                        true,
                        preambleLength,
                        SourceEncodingDetection.ByteOrderMark,
                        true));
            }
        }

        private static Encoding CreateReplacementEncoding(int codePage)
        {
            return codePage switch
            {
                65001 => new UTF8Encoding(false, false),
                1200 => new UnicodeEncoding(false, false, false),
                1201 => new UnicodeEncoding(true, false, false),
                12000 => new UTF32Encoding(false, false, false),
                12001 => new UTF32Encoding(true, false, false),
                _ => global::System.Text.Encoding.Latin1
            };
        }

        private static SourceEncodingMetadata CreateEncodingMetadata(
            Encoding encoding,
            bool hasByteOrderMark,
            int preambleLength,
            SourceEncodingDetection detection,
            bool hadDecodingErrors)
        {
            return new SourceEncodingMetadata(
                encoding.WebName,
                encoding.CodePage,
                hasByteOrderMark,
                preambleLength,
                detection,
                hadDecodingErrors);
        }

        private static (SourceNewlineMetadata, ImmutableArray<SourceLineInfo>) BuildLineIndex(string text)
        {
            var lines = ImmutableArray.CreateBuilder<SourceLineInfo>();
            int crLfCount = 0;
            int lfCount = 0;
            int crCount = 0;
            int lineNumber = 1;
            int lineStart = 0;

            for (int index = 0; index < text.Length; index++)
            {
                int terminatorLength;
                if (text[index] == '\r')
                {
                    if (index + 1 < text.Length && text[index + 1] == '\n')
                    {
                        terminatorLength = 2;
                        crLfCount++;
                    }
                    else
                    {
                        terminatorLength = 1;
                        crCount++;
                    }
                }
                else if (text[index] == '\n')
                {
                    terminatorLength = 1;
                    lfCount++;
                }
                else
                {
                    continue;
                }

                lines.Add(new SourceLineInfo(lineNumber++, lineStart, index - lineStart, terminatorLength));
                index += terminatorLength - 1;
                lineStart = index + 1;
            }

            lines.Add(new SourceLineInfo(lineNumber, lineStart, text.Length - lineStart, 0));

            int usedStyles = (crLfCount > 0 ? 1 : 0) + (lfCount > 0 ? 1 : 0) + (crCount > 0 ? 1 : 0);
            SourceNewlineStyle style = usedStyles switch
            {
                0 => SourceNewlineStyle.None,
                > 1 => SourceNewlineStyle.Mixed,
                _ when crLfCount > 0 => SourceNewlineStyle.CrLf,
                _ when lfCount > 0 => SourceNewlineStyle.Lf,
                _ => SourceNewlineStyle.Cr
            };

            bool endsWithNewline = text.EndsWith("\r", StringComparison.Ordinal) ||
                                   text.EndsWith("\n", StringComparison.Ordinal);
            var metadata = new SourceNewlineMetadata(
                style,
                crLfCount,
                lfCount,
                crCount,
                endsWithNewline);
            return (metadata, lines.ToImmutable());
        }

        private sealed record DecodedSource(string Text, SourceEncodingMetadata Metadata);
    }
}
