using System.Globalization;
using System.Text;
using static Pes6Research.PositionsLog;

namespace Pes6Research;

/// <summary>
/// Where the players stand, as the share of presence in a 3 rows x 4 columns grid of the pitch, from <c>positions</c> CSVs; the game
/// need not run. Open play only (restart 0, a carrier, 22 players). Each team is turned to attack to the right (towards the
/// columns' end), so both teams read the same way. Outfield players only. Views: the team with the ball, the team without it, both
/// together (the crowd). Groups to compare: -In files against -Against files, else the A and B arms of a patch column, else one group.
/// With two groups the page and the text also show the difference (percentage points) in colour.
/// </summary>
static class ZonesCommand
{
    public const string Usage = "zones -In a.csv[,a2.csv] [-Against b.csv[,b2.csv]] [-Settle 10] [-Out zones.html]\n" +
                                "                                                 presence share of the outfield players in 3 rows x 4 columns (both teams attacking right),\n" +
                                "                                                 with ball / without ball / together, as text and an HTML page; two groups add their difference";

    public const int Rows = 3, Cols = 4;
    const double U = 256, Length = 105, Width = 68;

    internal static readonly string[] Views = ["team with the ball", "team without the ball", "both teams"];

    /// <summary>Per view, the share (%) of the outfield player-samples in each cell [row, column]; row 0 = low z, column 0 = own goal's end.</summary>
    internal sealed record Grid(double[][,] Cells, int Samples);

    internal static Grid Compute(IEnumerable<Frame> frames, int settleMs = 0, Func<Frame, bool>? keep = null)
    {
        var counts = Views.Select(_ => new double[Rows, Cols]).ToArray();
        var total = new double[Views.Length];
        var samples = 0;
        var phaseStart = 0; string? arm = null;
        foreach (var f in frames)
        {
            if (arm != f.Patch) { arm = f.Patch; phaseStart = f.Ms; }
            if (f.Ms - phaseStart < settleMs || f.Restart != 0 || f.Players.Count != 22 || (keep != null && !keep(f))) continue;
            var car = f.Players.FirstOrDefault(p => p.Id == f.Carrier);
            if (car == null) continue;
            var keepers = f.Players.Where(p => p.Slot == 0).ToList();
            if (keepers.Count != 2 || Math.Sign(keepers[0].X) == Math.Sign(keepers[1].X)) continue;
            samples++;
            foreach (var p in f.Players.Where(p => p.Slot != 0))
            {
                var own = keepers.First(k => k.Team == p.Team);
                var flip = own.X < 0 ? 1 : -1;                    // own goal on the left after the flip
                var x = p.X * flip / U + Length / 2;
                var z = p.Z * flip / U + Width / 2;
                var c = Math.Clamp((int)(x / Length * Cols), 0, Cols - 1);
                var r = Math.Clamp((int)(z / Width * Rows), 0, Rows - 1);
                var v = p.Team == car.Team ? 0 : 1;
                counts[v][r, c]++; total[v]++;
                counts[2][r, c]++; total[2]++;
            }
        }
        for (var v = 0; v < Views.Length; v++)
            for (var r = 0; r < Rows; r++)
                for (var c = 0; c < Cols; c++)
                    counts[v][r, c] = total[v] > 0 ? 100 * counts[v][r, c] / total[v] : 0;
        return new Grid(counts, samples);
    }

    public static int Run(Options o, string _)
    {
        var ins = o.List("In");
        var against = o.List("Against");
        var settle = o.Int("Settle", 10) * 1000;
        var output = o.String("Out") ?? "zones.html";
        o.CheckAllUsed();
        if (ins.Count == 0) throw new ToolException("-In is required");

        string nameA, nameB = "";
        Grid a, b = null!;
        var hasB = true;
        if (against.Count > 0)
        {
            nameA = string.Join("+", ins.Select(Path.GetFileName)); nameB = string.Join("+", against.Select(Path.GetFileName));
            a = Compute(ins.SelectMany(p => Read(p)), settle);
            b = Compute(against.SelectMany(p => Read(p)), settle);
        }
        else
        {
            var all = ins.SelectMany(p => Read(p)).ToList();
            hasB = all.Any(f => f.Patch == "A") && all.Any(f => f.Patch == "B");
            nameA = string.Join("+", ins.Select(Path.GetFileName));
            if (hasB) { nameB = nameA + " (B)"; nameA += " (A)"; a = Compute(all, settle, f => f.Patch == "A"); b = Compute(all, settle, f => f.Patch == "B"); }
            else a = Compute(all, settle);
        }
        Console.WriteLine(Text(nameA, a, hasB ? nameB : null, hasB ? b : null));
        File.WriteAllText(output, Html(nameA, a, hasB ? nameB : null, hasB ? b : null));
        Console.WriteLine($"-> {output}");
        return 0;
    }

    static string Text(string nameA, Grid a, string? nameB, Grid? b)
    {
        var s = new StringBuilder();
        for (var v = 0; v < Views.Length; v++)
        {
            s.AppendLine($"{Views[v]} (% of outfield presence; own goal on the left)");
            s.AppendLine($"  {nameA} ({a.Samples} samples)" + (b != null ? $"   |   {nameB} ({b.Samples})   |   B-A (points)" : ""));
            for (var r = 0; r < Rows; r++)
            {
                s.Append("  " + Row(a.Cells[v], r));
                if (b != null)
                {
                    s.Append("   |   " + Row(b.Cells[v], r) + "   |   ");
                    for (var c = 0; c < Cols; c++) s.Append((b.Cells[v][r, c] - a.Cells[v][r, c]).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture).PadLeft(6) + " ");
                }
                s.AppendLine();
            }
            s.AppendLine();
        }
        return s.ToString();
    }

    static string Row(double[,] g, int r)
    {
        var s = new StringBuilder();
        for (var c = 0; c < Cols; c++) s.Append(g[r, c].ToString("F1", CultureInfo.InvariantCulture).PadLeft(6) + " ");
        return s.ToString().TrimEnd();
    }

    /// <summary>Presence: white to blue by share (up to the largest cell of the page); difference: blue (less) to red (more).</summary>
    static string Html(string nameA, Grid a, string? nameB, Grid? b)
    {
        var max = Math.Max(1, new[] { a, b }.Where(g => g != null).SelectMany(g => g!.Cells.SelectMany(m => m.Cast<double>())).Max());
        var h = new StringBuilder("<!doctype html><meta charset=utf-8><title>Zones</title><style>body{font:14px sans-serif;margin:16px;background:#fff;color:#222}" +
            "table.g{border-collapse:collapse;margin:4px 12px 4px 0}td.c{width:64px;height:48px;text-align:center;border:2px solid #fff;color:#000}" +
            ".row{display:flex;flex-wrap:wrap}h2{margin:18px 0 2px;font-size:16px}.n{font-size:12px;color:#555}</style>");
        string Presence(double v) => $"background:rgb({255 - (int)(v / max * 200)},{255 - (int)(v / max * 140)},255)";
        string Diff(double d) => d >= 0 ? $"background:rgb(255,{255 - (int)Math.Min(180, d * 18)},{255 - (int)Math.Min(180, d * 18)})"
                                        : $"background:rgb({255 - (int)Math.Min(180, -d * 18)},{255 - (int)Math.Min(180, -d * 18)},255)";
        void Table(string title, string note, Func<int, int, (string Style, string Text)> cell)
        {
            h.Append($"<div><div class=n>{System.Net.WebUtility.HtmlEncode(title)} — {note}</div><table class=g>");
            for (var r = 0; r < Rows; r++)
            {
                h.Append("<tr>");
                for (var c = 0; c < Cols; c++) { var (st, tx) = cell(r, c); h.Append($"<td class=c style=\"{st}\">{tx}</td>"); }
                h.Append("</tr>");
            }
            h.Append("</table></div>");
        }
        h.Append("<p class=n>Presence share of the outfield players per zone, both teams attacking to the right (own goal on the left).</p>");
        for (var v = 0; v < Views.Length; v++)
        {
            h.Append($"<h2>{Views[v]}</h2><div class=row>");
            Table(nameA, $"{a.Samples} samples", (r, c) => (Presence(a.Cells[v][r, c]), a.Cells[v][r, c].ToString("F1", CultureInfo.InvariantCulture)));
            if (b != null)
            {
                Table(nameB!, $"{b.Samples} samples", (r, c) => (Presence(b.Cells[v][r, c]), b.Cells[v][r, c].ToString("F1", CultureInfo.InvariantCulture)));
                Table("difference", "points, B minus A", (r, c) =>
                {
                    var d = b.Cells[v][r, c] - a.Cells[v][r, c];
                    return (Diff(d), d.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture));
                });
            }
            h.Append("</div>");
        }
        return h.ToString();
    }
}
