using System.Globalization;

namespace Pes6Research;

/// <summary>A <c>positions</c> CSV read back as frames (one per ms value), columns found by their header names.</summary>
static class PositionsLog
{
    internal sealed record Player(int Id, int Slot, double X, double Z)
    {
        public int Team => Id <= 11 ? 0 : 1;
    }

    /// <summary>One sample: the ball, the carrier (0 = nobody), the A/B patch column ("" without -Patch), the restart byte, the 22 players.</summary>
    internal sealed record Frame(int Ms, double Bx, double Bz, int Carrier, string Patch, int Restart, List<Player> Players);

    /// <summary>Frames whose ms is within [from, to]; unreadable lines (a run cut short) are skipped.</summary>
    internal static List<Frame> Read(TextReader r, int from = 0, int to = int.MaxValue)
    {
        var header = (r.ReadLine() ?? "").Split(',');
        int Col(string name, bool required = true)
        {
            var i = Array.IndexOf(header, name);
            if (i < 0 && required) throw new ToolException($"positions CSV: no '{name}' column");
            return i;
        }
        var (ms, carrier, bx, bz, id, slot, px, pz, patch, restart) =
            (Col("ms"), Col("carrier"), Col("bx"), Col("bz"), Col("id"), Col("slot"), Col("px"), Col("pz"), Col("patch", false), Col("restart", false));
        var frames = new List<Frame>();
        Frame? current = null;
        for (var line = r.ReadLine(); line != null; line = r.ReadLine())
        {
            var f = line.Split(',');
            if (f.Length < header.Length || !int.TryParse(f[ms], out var t)) continue;
            if (t < from) continue;
            if (t > to) break;
            static double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);
            try
            {
                if (current == null || current.Ms != t)
                {
                    current = new Frame(t, D(f[bx]), D(f[bz]), int.Parse(f[carrier]), patch >= 0 ? f[patch] : "", restart >= 0 ? int.Parse(f[restart]) : 0, []);
                    frames.Add(current);
                }
                current.Players.Add(new Player(int.Parse(f[id]), int.Parse(f[slot]), D(f[px]), D(f[pz])));
            }
            catch (FormatException) { }
        }
        return frames;
    }

    internal static List<Frame> Read(string path, int from = 0, int to = int.MaxValue)
    {
        if (!File.Exists(path)) throw new ToolException($"{path}: no such file");
        using var r = new StreamReader(path);
        return Read(r, from, to);
    }
}
