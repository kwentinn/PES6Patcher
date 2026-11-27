using System.IO.Compression;

namespace Pes6Research;

/// <summary>Text logs that may be gzip-compressed: a path ending in .gz is written and read through gzip (a positions log is
/// about 5 times smaller), any other path as plain text.</summary>
static class LogFile
{
    static bool Gzip(string path) => path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase);

    public static StreamWriter CreateText(string path) =>
        Gzip(path) ? new StreamWriter(new GZipStream(File.Create(path), CompressionLevel.Optimal)) : new StreamWriter(path);

    public static StreamReader OpenText(string path) =>
        Gzip(path) ? new StreamReader(new GZipStream(File.OpenRead(path), CompressionMode.Decompress)) : new StreamReader(path);

    public static string[] ReadAllLines(string path)
    {
        using var r = OpenText(path);
        var lines = new List<string>();
        while (r.ReadLine() is { } line) lines.Add(line);
        return [.. lines];
    }
}
