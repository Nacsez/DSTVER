using System.Security.Cryptography;
using System.Text;
using DSTVER.Core.Domain;

namespace DSTVER.Tests;

public sealed class SourceSnapshotTests
{
    [Fact]
    public void FromBytes_CopiesExactBytes_AndBuildsStableHashAndLineIndex()
    {
        byte[] sourceBytes = Encoding.UTF8.GetBytes("alpha\r\nβ\nlast\r");
        byte[] expectedBytes = sourceBytes.ToArray();
        string expectedHash = Convert.ToHexString(SHA256.HashData(expectedBytes)).ToLowerInvariant();

        SourceSnapshot snapshot = SourceSnapshot.FromBytes("relative-sample.nc1", sourceBytes);
        sourceBytes[0] = (byte)'X';

        Assert.Equal(expectedBytes, snapshot.Bytes.ToArray());
        Assert.Equal(expectedHash, snapshot.Sha256);
        Assert.Equal(Path.GetFullPath("relative-sample.nc1"), snapshot.CanonicalPath);
        Assert.Equal("relative-sample.nc1", snapshot.FileName);
        Assert.Equal(SourceEncodingDetection.ValidUtf8, snapshot.Encoding.Detection);
        Assert.False(snapshot.Encoding.HasByteOrderMark);
        Assert.False(snapshot.Encoding.HadDecodingErrors);
        Assert.Equal(SourceNewlineStyle.Mixed, snapshot.Newlines.Style);
        Assert.Equal(1, snapshot.Newlines.CrLfCount);
        Assert.Equal(1, snapshot.Newlines.LfCount);
        Assert.Equal(1, snapshot.Newlines.CrCount);
        Assert.True(snapshot.Newlines.EndsWithNewline);
        Assert.Equal(4, snapshot.LineIndex.Length);
        Assert.Equal("alpha", snapshot.GetLineText(1));
        Assert.Equal("β", snapshot.GetLineText(2));
        Assert.Equal("last", snapshot.GetLineText(3));
        Assert.Equal(string.Empty, snapshot.GetLineText(4));
        Assert.Equal(2, snapshot.LineIndex[0].TerminatorLength);
        Assert.Equal(0, snapshot.LineIndex[3].TerminatorLength);
    }

    [Fact]
    public void FromBytes_RemovesUtf8BomFromText_ButPreservesItInExactBytes()
    {
        byte[] preamble = Encoding.UTF8.GetPreamble();
        byte[] body = Encoding.UTF8.GetBytes("ST\r\nEN");
        byte[] bytes = [.. preamble, .. body];

        SourceSnapshot snapshot = SourceSnapshot.FromBytes("bom.nc1", bytes);

        Assert.Equal(bytes, snapshot.Bytes.ToArray());
        Assert.Equal("ST\r\nEN", snapshot.Text);
        Assert.Equal("utf-8", snapshot.Encoding.WebName);
        Assert.Equal(SourceEncodingDetection.ByteOrderMark, snapshot.Encoding.Detection);
        Assert.True(snapshot.Encoding.HasByteOrderMark);
        Assert.Equal(3, snapshot.Encoding.PreambleLength);
        Assert.Equal(SourceNewlineStyle.CrLf, snapshot.Newlines.Style);
    }

    [Fact]
    public void FromBytes_InvalidUtf8_UsesDeterministicLatin1Fallback()
    {
        byte[] bytes = [0x53, 0x54, 0x0A, 0xFF];

        SourceSnapshot snapshot = SourceSnapshot.FromBytes("legacy.nc1", bytes);

        Assert.Equal(SourceEncodingDetection.Latin1Fallback, snapshot.Encoding.Detection);
        Assert.Equal(28591, snapshot.Encoding.CodePage);
        Assert.Equal("ST\nÿ", snapshot.Text);
    }

    [Fact]
    public void Load_CapturesCanonicalPathAndFileMetadata()
    {
        string path = Path.Combine(Path.GetTempPath(), $"dstver-source-{Guid.NewGuid():N}.nc1");
        byte[] bytes = Encoding.ASCII.GetBytes("ST\r\nEN");
        File.WriteAllBytes(path, bytes);

        try
        {
            SourceSnapshot snapshot = SourceSnapshot.Load(path);

            Assert.Equal(Path.GetFullPath(path), snapshot.CanonicalPath);
            Assert.Equal(bytes.Length, snapshot.ByteLength);
            Assert.Equal(bytes.Length, snapshot.FileMetadata.Length);
            Assert.NotNull(snapshot.FileMetadata.CreationTimeUtc);
            Assert.NotNull(snapshot.FileMetadata.LastWriteTimeUtc);
            Assert.NotNull(snapshot.FileMetadata.Attributes);
            Assert.True(snapshot.FileLengthMatchesContent);
            Assert.Equal(bytes, snapshot.Bytes.ToArray());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void GetLineText_RejectsOutOfRangeLineNumbers()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes("one-line.nc1", "ST"u8);

        Assert.Throws<ArgumentOutOfRangeException>(() => snapshot.GetLineText(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => snapshot.GetLineText(2));
    }
}
