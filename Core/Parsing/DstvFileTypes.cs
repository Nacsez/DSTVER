namespace DSTVER.Core.Parsing;

internal static class DstvFileTypes
{
    internal const string Filter = "DSTV parts (*.nc1;*.dstv;*.txt)|*.nc1;*.dstv;*.txt|All files (*.*)|*.*";

    internal static bool Supports(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".nc1" or ".dstv" or ".txt";
}
