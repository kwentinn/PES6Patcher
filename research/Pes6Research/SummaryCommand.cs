using System.Globalization;
using static Pes6Research.PositionsLog;

namespace Pes6Research;

/// <summary>
/// One table for several <c>positions</c> logs (one per setting): the <c>midfield</c> metrics as mean ± standard error over blocks of
/// log time (5 minutes by default), so a difference can be read against the noise. Columns: each log, then the difference to the first
/// log in standard errors. Within a log the A and B arms of a patch column are separate columns (name:A, name:B), so one ab run gives
/// the reference and the variant. The game need not run.
/// </summary>
static class SummaryCommand
{
    public const string Usage = "summary -In a.csv[.gz],b.csv[.gz],... [-Block 300] [-Settle 10] [-Ref 0]\n" +
                                "                                                 midfield metrics per log (and per A/B arm) as mean ± standard error over blocks, difference to column -Ref in errors";

    internal sealed record Column(string Name, Dictionary<string, List<double>> Blocks);

    public static int Run(Options o, string _)
    {
        var ins = o.List("In");
        var block = o.Int("Block", 300) * 1000;
        var settle = o.Int("Settle", 10) * 1000;
        var reference = o.Int("Ref", 0);
        o.CheckAllUsed();
        if (ins.Count == 0) throw new ToolException("-In is required");
        var columns = ins.SelectMany(p => Columns(Path.GetFileName(p), Read(p), block, settle)).ToList();
        if (reference < 0 || reference >= columns.Count) throw new ToolException($"-Ref {reference}: there are {columns.Count} columns");
        Console.WriteLine(Table(columns, reference));
        return 0;
    }

    /// <summary>One column per arm found in the frames (a log with a patch column gives A and B); each arm's metrics are measured per block of log time.</summary>
    internal static List<Column> Columns(string name, List<Frame> frames, int blockMs, int settleMs)
    {
        var result = new List<Column>();
        var arms = frames.Select(f => f.Patch).Distinct().OrderBy(p => p).ToList();
        foreach (var arm in arms)
        {
            var mine = frames.Where(f => f.Patch == arm).ToList();
            var t0 = mine[0].Ms;
            var col = new Column(arms.Count > 1 ? $"{name}:{arm}" : name, []);
            foreach (var g in mine.Where(f => f.Ms - t0 >= settleMs).GroupBy(f => (f.Ms - t0) / blockMs))
            {
                // frames of one arm are not contiguous across phases: Compute opens a phase on every change of arm, here there is none
                var r = MidfieldCommand.Compute(g.ToList(), 0);
                foreach (var (m, byArm) in r.Phases)
                    foreach (var v in byArm.Values.SelectMany(x => x))
                    {
                        if (!col.Blocks.TryGetValue(m, out var l)) col.Blocks[m] = l = [];
                        l.Add(v);
                    }
            }
            result.Add(col);
        }
        return result;
    }

    internal static (double Mean, double Error, int N) Stat(List<double>? v)
    {
        if (v == null || v.Count == 0) return (double.NaN, double.NaN, 0);
        var mean = v.Average();
        var sd = v.Count > 1 ? Math.Sqrt(v.Sum(x => (x - mean) * (x - mean)) / (v.Count - 1)) : double.NaN;
        return (mean, sd / Math.Sqrt(v.Count), v.Count);
    }

    internal static string Table(List<Column> columns, int reference)
    {
        var s = new System.Text.StringBuilder();
        var w = Math.Max(22, columns.Max(c => c.Name.Length) + 1);
        s.AppendLine($"{"metric (mean ± error, blocks)",-40}" + string.Concat(columns.Select(c => c.Name.PadLeft(w))) + $"{"",4}diff to {columns[reference].Name} (errors)");
        foreach (var m in MidfieldCommand.Metrics)
        {
            var stats = columns.Select(c => Stat(c.Blocks.GetValueOrDefault(m))).ToList();
            s.Append($"{m,-40}");
            foreach (var (mean, err, n) in stats)
                s.Append((double.IsNaN(mean) ? "-" : string.Create(CultureInfo.InvariantCulture, $"{mean:F1} ± {err:F1} ({n})")).PadLeft(w));
            s.Append("    ");
            var rf = stats[reference];
            for (var i = 0; i < stats.Count; i++)
            {
                if (i == reference || double.IsNaN(stats[i].Mean) || double.IsNaN(rf.Mean)) continue;
                var se = Math.Sqrt(stats[i].Error * stats[i].Error + rf.Error * rf.Error);
                var d = stats[i].Mean - rf.Mean;
                var f = CultureInfo.InvariantCulture;
                s.Append(d.ToString("+0.0;-0.0;0.0", f) + (double.IsNaN(se) || se == 0 ? " " : $" ({(d / se).ToString("+0.0;-0.0;0.0", f)}σ) "));
            }
            s.AppendLine();
        }
        return s.ToString();
    }
}
