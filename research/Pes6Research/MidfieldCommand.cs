using static Pes6Research.PositionsLog;

namespace Pes6Research;

/// <summary>
/// How close the two teams play (the crowded midfield of 2026-11-26), from a <c>positions</c> CSV; the game need not run. Only open
/// play (restart 0, a carrier, 22 players), the first seconds of each A/B phase left out. Per sample: the gap between the two back
/// lines (mean of each side's 4 deepest outfield players) by ball third, both teams' lengths, the attack's most advanced player
/// against the defending line, opponents and players around the carrier, outfield players in the middle third. Prints, per arm,
/// the mean of the phase means and their range; without a patch column the whole log is one arm.
/// </summary>
static class MidfieldCommand
{
    public const string Usage = "midfield -In positions.csv [-Settle 10] [-To ms]  space between the two teams in open play, per A/B arm";

    const double U = 256;              // game units per metre
    const double Third = 105.0 / 6;    // half of the middle third, in metres

    internal static readonly string[] Metrics =
    [
        "lines apart (m)", "lines apart, ball in attack's third", "lines apart, ball in middle third", "lines apart, ball in defence's third",
        "length with ball (m)", "length without ball (m)", "attack front past defence line (m)", "opponents < 5 m of carrier",
        "opponents < 10 m of carrier", "players < 15 m of carrier", "outfield players in middle third",
    ];

    /// <summary>Per metric, the phase means of each arm (false = A, true = B); and the open-play minutes of each arm (log time).</summary>
    internal sealed record Result(Dictionary<string, Dictionary<bool, List<double>>> Phases, Dictionary<bool, double> Minutes);

    public static int Run(Options o, string _)
    {
        var input = o.String("In") ?? throw new ToolException("-In is required");
        var settle = o.Int("Settle", 10);
        var to = o.Int("To", int.MaxValue);
        o.CheckAllUsed();
        var r = Compute(Read(input, 0, to), settle * 1000);
        Console.WriteLine($"{Path.GetFileName(input),-40} {"A",22} {"B",22} {"B-A",7}");
        foreach (var m in Metrics)
        {
            string Arm(bool b) => r.Phases.TryGetValue(m, out var a) && a.TryGetValue(b, out var v) && v.Count > 0
                ? $"{v.Average(),6:F1} [{v.Min(),5:F1}-{v.Max(),5:F1}] {v.Count,2}" : $"{"-",22}";
            var d = r.Phases.TryGetValue(m, out var x) && x.TryGetValue(false, out var a) && x.TryGetValue(true, out var b) && a.Count > 0 && b.Count > 0
                ? $"{Math.Round(b.Average() - a.Average(), 1),7:+0.0;-0.0;0.0}" : "";
            Console.WriteLine($"{m,-40} {Arm(false)} {Arm(true)} {d}");
        }
        foreach (var (b, min) in r.Minutes.OrderBy(k => k.Key))
            Console.WriteLine($"{(b ? "B" : "A")}: {min:F1} min of open play (log time; x2 in the game's own time at speed-x2)");
        return 0;
    }

    internal static Result Compute(List<Frame> frames, int settleMs)
    {
        var sums = new Dictionary<(int Phase, string Metric), (double Sum, int N)>();
        var arms = new Dictionary<int, bool>();
        var minutes = new Dictionary<bool, double>();
        void Add(int ph, string m, double v) { var k = (ph, m); sums.TryGetValue(k, out var s); sums[k] = (s.Sum + v, s.N + 1); }
        int phase = -1, start = 0; bool? prev = null; int last = -1;
        foreach (var f in frames)
        {
            var b = f.Patch == "B";
            if (prev != b) { phase++; start = f.Ms; prev = b; arms[phase] = b; }
            var gap = last < 0 ? 0 : f.Ms - last; last = f.Ms;
            if (f.Ms - start < settleMs || f.Restart != 0 || f.Players.Count != 22) continue;
            var car = f.Players.FirstOrDefault(p => p.Id == f.Carrier);
            if (car == null) continue;
            var keepers = f.Players.Where(p => p.Slot == 0).ToList();
            var dKeeper = keepers.FirstOrDefault(p => p.Team != car.Team);
            var pKeeper = keepers.FirstOrDefault(p => p.Team == car.Team);
            if (dKeeper == null || pKeeper == null || Math.Sign(dKeeper.X) == Math.Sign(pKeeper.X)) continue;
            if (gap is > 0 and < 500) minutes[b] = minutes.GetValueOrDefault(b) + gap / 60000.0;

            var dir = dKeeper.X >= 0 ? 1 : -1;                    // towards the defending team's goal
            double U_(Player p) => p.X * dir / U;
            var def = f.Players.Where(p => p.Team != car.Team && p.Slot != 0).ToList();
            var att = f.Players.Where(p => p.Team == car.Team && p.Slot != 0).ToList();
            var dLine = def.Select(U_).OrderDescending().Take(4).Average();
            var pLine = att.Select(U_).Order().Take(4).Average();
            var ball = f.Bx * dir / U;
            var zone = Math.Abs(ball) < Third ? "middle" : ball > 0 ? "defence's" : "attack's";
            var front = att.Max(U_);
            Add(phase, "lines apart (m)", dLine - pLine);
            Add(phase, $"lines apart, ball in {zone} third", dLine - pLine);
            Add(phase, "length with ball (m)", front - att.Min(U_));
            Add(phase, "length without ball (m)", def.Max(U_) - def.Min(U_));
            Add(phase, "attack front past defence line (m)", front - dLine);
            double Dist(Player a, Player c) => Math.Sqrt((a.X - c.X) * (a.X - c.X) + (a.Z - c.Z) * (a.Z - c.Z)) / U;
            Add(phase, "opponents < 5 m of carrier", def.Count(p => Dist(p, car) < 5));
            Add(phase, "opponents < 10 m of carrier", def.Count(p => Dist(p, car) < 10));
            Add(phase, "players < 15 m of carrier", def.Concat(att).Count(p => p != car && Dist(p, car) < 15));
            Add(phase, "outfield players in middle third", def.Concat(att).Count(p => Math.Abs(p.X / U) < Third));
        }
        var phases = new Dictionary<string, Dictionary<bool, List<double>>>();
        foreach (var ((ph, m), (sum, n)) in sums.OrderBy(k => k.Key.Phase))
        {
            if (n < 20) continue;                                 // a phase with too few samples for this metric
            if (!phases.TryGetValue(m, out var a)) phases[m] = a = [];
            if (!a.TryGetValue(arms[ph], out var l)) a[arms[ph]] = l = [];
            l.Add(sum / n);
        }
        return new Result(phases, minutes);
    }
}
