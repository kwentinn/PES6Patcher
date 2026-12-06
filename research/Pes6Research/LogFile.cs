using System.IO.Compression;

namespace Pes6Research;

/// <summary>Text logs that may be gzip-compressed: a path ending in .gz is written and read through gzip (a positions log is
/// about 5 times smaller), any other path as plain text. A .zip is read as a match recorded by <c>record</c>: its positions.csv.</summary>
static class LogFile
{
    static bool Gzip(string path) => path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase);

    public static StreamWriter CreateText(string path) =>
        Gzip(path) ? new StreamWriter(new GZipStream(File.Create(path), CompressionLevel.Optimal)) : new StreamWriter(path);

    public static StreamReader OpenText(string path) =>
        path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? OpenZipEntry(path, "positions.csv")
        : Gzip(path) ? new StreamReader(new GZipStream(File.OpenRead(path), CompressionMode.Decompress)) : new StreamReader(path);

    public static string[] ReadAllLines(string path)
    {
        using var r = OpenText(path);
        var lines = new List<string>();
        while (r.ReadLine() is { } line) lines.Add(line);
        return [.. lines];
    }

    static StreamReader OpenZipEntry(string path, string name)
    {
        var zip = ZipFile.OpenRead(path);
        if (zip.GetEntry(name) is { } entry) return new ZipEntryReader(zip, entry.Open());
        zip.Dispose();
        throw new ToolException($"no {name} in {path}");
    }

    /// <summary>A file of a zip, read as text; closing it closes the zip.</summary>
    sealed class ZipEntryReader(ZipArchive zip, Stream entry) : StreamReader(entry)
    {
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) zip.Dispose();
        }
    }
}
