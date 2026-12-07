using System.Globalization;
using static PES6Patcher.Core.Recording.GameLayout;

namespace Pes6Research;

/// <summary>
/// Automatic A/B test of a memory patch during a match nobody plays (CPU against CPU), at x2 speed (was pes6ab.ps1): waits for the
/// match to start, then alternates the game as it is (A) and with the patch (B) every -Phase seconds, logging the 22 players and the
/// ball the whole time, and prints the back line by ball zone for each. Everything is put back at the end (also on Ctrl+C or an error).
/// <para>Goal sequences wait for Start: after the ball has lain still in a goal (|x| &gt; -NetX, |z| &lt; 850, between the posts, outside a restart), and while nothing
/// moves or the players array is not a match's for -StuckAfter seconds, the key of scan code -SkipScan (1 = Esc, the user's Start) is
/// sent to the game, brought to the front (every press is listed in the summary). 0 turns that off. At any other stop over 4 s
/// (half-time summary and menu, full time, the line-ups: never a corner, a throw-in or a free kick, see GameLayout.RestartState) the skip key and the key of scan code -ResumeScan (28 = Enter, the cross
/// on the user's keyboard) alternate 3 s apart until play resumes, each with a screenshot next to -Out: half-time goes on to the
/// second half and full time into a new match with the same teams, so matches follow one another with nobody at the game. The samples taken before -Settle
/// seconds after a phase start or a resume are left out. The run stops after -GiveUpAfter seconds without a match.
/// -Patch none switches nothing (both phases are the game as it is): matches logged as they are, with the stops handled.
/// -SpeedPatch '' keeps the game's own speed. Read-only apart from the named patches (research/patches.json).</para>
/// </summary>
static class AbCommand
{
    public const string Usage = "ab -Patch defence-line [-Phase 90] [-Cycles 3] [-Settle 10] [-SpeedPatch speed-x2] [-Every 250] [-Out ab.csv]\n" +
                                "   [-WaitMinutes 30] [-SkipScan 1] [-ResumeScan 28] [-NetX 13500] [-StuckAfter 4] [-GiveUpAfter 240]\n" +
                                "                                                 A/B of a patch in a CPU-vs-CPU match: back line by ball zone";

    const uint LineWords = 0x3BCDCAE, FrameStep = 0x3BE1740;

    sealed record Row(long Ms, int Cycle, string Label, bool Settled, int Team, string Poss, double Ball, double Back4, double LineWord, float Step);

    public static int Run(Options o, string processName)
    {
        var patchName = o.String("Patch") ?? throw new ToolException("-Patch is required");
        var phase = o.Int("Phase", 90);
        var cycles = o.Int("Cycles", 3);
        var settle = o.Int("Settle", 10);
        var speedPatch = o.String("SpeedPatch") ?? (o.Flag("SpeedPatch") ? "" : "speed-x2"); // -SpeedPatch '' (or alone): no speed patch
        var every = o.Int("Every", 250);
        var waitMinutes = o.Int("WaitMinutes", 30);
        var skipScan = o.Int("SkipScan", 1);
        var resumeScan = o.Int("ResumeScan", 28);   // Enter: the cross on the user's keyboard, "resume the match" being already selected at half-time
        var netX = o.Int("NetX", 13500);
        var stuckAfter = o.Int("StuckAfter", 4);
        var giveUpAfter = o.Int("GiveUpAfter", 240);
        var outPath = Path.GetFullPath(o.String("Out") ?? Path.Combine(Path.GetTempPath(), "pes6-ab.csv"));
        var patches = PatchSet.Load(o.String("File"));
        o.CheckAllUsed();
        foreach (var n in new[] { patchName, speedPatch }.Where(n => n != "" && n != "none" && !patches.Contains(n))) throw new ToolException($"unknown patch '{n}'");

        using var game = GameProcess.Open(processName, write: true);
        using var run = new Sampling();
        // the game as it is now (the patcher may have applied the patch in the exe): put back exactly so at the end
        var before = new[] { patchName, speedPatch }.Where(n => n != "" && n != "none").Select(n => patches.Snapshot(game, n)).ToList();
        var rows = new List<Row>();
        var pressLog = new List<string>();

        // 1. wait for a match
        Console.WriteLine($"Waiting for a match (up to {waitMinutes} min): start CPU against CPU in the game.");
        var deadline = DateTime.Now.AddMinutes(waitMinutes);
        while (!InMatch(game))
        {
            if (DateTime.Now > deadline) throw new ToolException("no match started");
            if (game.HasExited) throw new ToolException("the game closed");
            if (!run.Running(game, double.MaxValue)) return 1;
            Thread.Sleep(2000);
        }
        Thread.Sleep(5000); // past the kick-off set-up
        Sampling.Beep(1200, 300);
        Console.WriteLine("Match found.");

        // 2. the phases
        double? lost = null, netSince = null, goalAt = null, frozenSince = null;
        double lastPress = -100, resumedAt = 0, lastBx = 0;
        int resumePresses = 0;   // presses during the current stop
        byte[]? prevAll = null;
        run.Start(0, beep: false);
        var clock = run.Clock;
        try
        {
            for (var c = 0; c < cycles; c++)
                foreach (var label in new[] { "A", "B" })
                {
                    // a refused patch (other bytes: another build or patch) would make every phase B the same as A
                    if (patchName != "none" && !patches.Set(game, patchName, on: label == "B", force: false)) throw new StopException($"{patchName} could not be set");
                    if (speedPatch != "") patches.Set(game, speedPatch, on: true, force: true);
                    Console.WriteLine($"[{(int)clock.Elapsed.TotalSeconds}] cycle {c + 1}, phase {label}");
                    var phaseStart = clock.Elapsed.TotalSeconds;
                    while (clock.Elapsed.TotalSeconds - phaseStart < phase)
                    {
                        if (run.Stopped) throw new StopException("Ctrl+C");
                        if (game.HasExited) throw new StopException("the game closed");
                        var t0 = clock.ElapsedMilliseconds;
                        var now = clock.Elapsed.TotalSeconds;
                        var all = game.ReadOrZero(Players, PlayerCount * PlayerSize);
                        // nothing moves for a few seconds (celebration waiting, pause) or the players array is not a match's (replay,
                        // menu): press the skip key, at most every 4 s; give up when it lasts too long
                        var moved = 1e9;
                        if (prevAll != null)
                        {
                            moved = 0;
                            for (var i = 0; i < PlayerCount; i++)
                                moved += Math.Abs((double)F(all, i, X) - F(prevAll, i, X)) + Math.Abs((double)F(all, i, Z) - F(prevAll, i, Z));
                        }
                        prevAll = all;
                        if (moved < 20) frozenSince ??= now;
                        else
                        {
                            // the players move again after half-time presses: that break is over (a long one was half-time)
                            if (frozenSince != null && resumePresses > 0 && lost == null)
                            {
                                pressLog.Add($"t={now:F0} play resumed after {resumePresses} stop key(s)");
                                resumePresses = 0;
                            }
                            frozenSince = null;
                        }
                        var inMatch = InMatch(game);
                        if (inMatch) { if (lost != null) { resumedAt = now; if (resumePresses > 0) { pressLog.Add($"t={now:F0} play resumed after {resumePresses} stop key(s)"); } resumePresses = 0; } lost = null; }
                        else lost ??= now;
                        // only after a goal: the ball lying still in a goal (it rested at x = 13919 while a sequence waited for Start);
                        // throw-ins, free kicks and the other waits are left alone
                        // between the posts only (goal 7.32 m wide: |z| < 842, 850 with the ball): a ball out just wide of a post
                        // (x=13859 z=-930 on 2026-11-27) is a corner or a goal kick, and Esc there opened the PAUSE menu; never in a
                        // restart either (1 to 6: corner, goal kick, throw-in, free kick)
                        var (bnx, _, bnz) = Ball(game);
                        var restartNow = game.ReadOrZero(RestartState, 1)[0];
                        if (Math.Abs(bnx) > netX && Math.Abs(bnz) < 850 && restartNow is not (>= 1 and <= 6) && Math.Abs(bnx - lastBx) < 5) netSince ??= now;
                        else if (Math.Abs(bnx) <= netX) netSince = null;
                        if (netSince != null && now - netSince > 2) goalAt = now;
                        lastBx = bnx;
                        var stuck = goalAt != null && now - goalAt < 90 && restartNow is not (>= 1 and <= 6) &&
                                    (lost != null && now - lost > stuckAfter || frozenSince != null && now - frozenSince > stuckAfter);
                        if (stuck && skipScan > 0 && now - lastPress > 4)
                        {
                            var sent = SkipKey.Press(game, skipScan);
                            lastPress = now;
                            pressLog.Add($"t={now:F0} skip key{(sent ? "" : " NOT sent (the game did not take the focus)")}, ball x={bnx:F0} " +
                                         $"z={bnz:F0}, goal seen {now - goalAt:F0} s ago, lost={lost != null}, frozen={frozenSince != null}");
                        }
                        // any stop outside a goal sequence (lost: the players array is not a match's, or frozen: nobody moves for 4 s): the
                        // half-time summary waits for Start and its menu for the cross ("start the second half" is selected), and at full time
                        // the same keys go through the end screens into a new match with the same teams (seen 2026-11-15). So the skip key
                        // and the resume key alternate 3 s apart until the players move: the matches follow one another with nobody at the
                        // game. The screen before each press is kept (-out-stop-1.png to -12.png, the last ones) to see where it stood.
                        // A corner, a throw-in or a free kick also freezes everybody for several seconds, and Esc there opens the PAUSE menu
                        // (2026-11-16: "tu confonds les corners et la mi-temps"): the restart state byte tells them apart, 7 being a goal,
                        // half-time or full time. Nothing is pressed in the other restarts (1 to 6) while a match is on.
                        var restart = game.ReadOrZero(RestartState, 1)[0];
                        // The byte changes about a second after everybody froze for a corner (checked 2026-11-16: three presses fell in that gap,
                        // byte still 0), so only the long breaks (7) are pressed after 4 s; in play (0) a freeze must last 15 s to be a real stall.
                        var deadBall = restart is >= 1 and <= 6;
                        var patience = restart == 7 ? 4 : 15;
                        // "lost" (the keepers not near their goals) can also hold during play, so it only counts in a long break (7); in play the
                        // players must really stand still
                        var stopped = restart == 7 ? lost ?? frozenSince : frozenSince;
                        if (resumeScan > 0 && stopped != null && !deadBall && now - stopped > patience && (goalAt == null || now - goalAt > 30) &&
                            now - lastPress > 3)
                        {
                            var key = resumePresses % 2 == 0 && skipScan > 0 ? skipScan : resumeScan;
                            var shot = Path.ChangeExtension(outPath, null) + $"-stop-{resumePresses % 12 + 1}.png";
                            try { if (game.MainWindow is var hw && hw != IntPtr.Zero) WindowCommands.Shot(hw, shot); } catch (Exception) { shot = "no screenshot"; }
                            var sent = SkipKey.Press(game, key);
                            lastPress = now; resumePresses++;
                            pressLog.Add($"t={now:F0} stop key {key}{(sent ? "" : " NOT sent (the game did not take the focus)")} (before: {Path.GetFileName(shot)})");
                        }
                        if (lost != null && now - lost > giveUpAfter) throw new StopException("the match ended");
                        if (!inMatch) { Thread.Sleep(every); continue; }

                        var carrier = game.ReadOrZero(Carrier, 1)[0];
                        var bx = Ball(game).X;
                        var words = game.ReadOrZero(LineWords, 4);
                        var step = BitConverter.ToSingle(game.ReadOrZero(FrameStep, 4));
                        var settled = now - phaseStart >= settle && now - resumedAt >= settle && frozenSince == null;
                        foreach (var t in new[] { 0, 1 })
                        {
                            var kx = F(all, t * 11, X);
                            var d = kx < 0 ? 1 : -1;
                            var xs = Enumerable.Range(1, 10).Select(i => d * (double)F(all, t * 11 + i, X)).Order().Take(4).Average();
                            var side = all[t * 11 * PlayerSize + 0x13];
                            var poss = carrier is < 1 or > 22 ? "none" : (carrier <= 11) == (t == 0) ? "own" : "opp";
                            var lineWord = side <= 1 ? d * (double)BitConverter.ToInt16(words, 2 * side) : double.NaN;
                            rows.Add(new Row(t0, c + 1, label, settled, t, poss, d * (double)bx, xs, lineWord, step));
                        }
                        run.Pace(every, t0);
                    }
                }
        }
        // a ToolException here is the game closing during a patch write: keep the samples taken so far
        catch (Exception e) when (e is StopException or ToolException) { Console.WriteLine($"Stopped: {e.Message}"); }
        finally
        {
            foreach (var s in before)
            {
                if (game.HasExited) break;
                try { patches.Restore(game, s); }
                catch (ToolException e) { Console.Error.WriteLine($"{s.Name}: NOT put back ({e.Message})"); }
            }
            Sampling.End();
        }

        // 3. summary
        WriteCsv(outPath, rows);
        var use = rows.Where(r => r.Settled && r.Poss == "opp").ToList();
        Console.WriteLine($"{rows.Count / 2.0} samples ({use.Count} used: the side without the ball, settled) -> {outPath}");
        Console.WriteLine("game step seen: " + string.Join(", ", rows.Select(r => r.Step).Distinct().Order()) + $"; skip key pressed {pressLog.Count} time(s)");
        foreach (var p in pressLog) Console.WriteLine("  " + p);
        Console.WriteLine("Back four (mean x of the 4 deepest outfielders) and line word, own goal at -12400, by ball zone:");
        foreach (var z in use.GroupBy(r => (int)(Math.Floor(r.Ball / 4000) * 4000)).OrderBy(g => g.Key))
        {
            var a = z.Where(r => r.Label == "A").ToList();
            var b = z.Where(r => r.Label == "B").ToList();
            double aBack = Avg(a, r => r.Back4), aLine = Avg(a, r => r.LineWord), bBack = Avg(b, r => r.Back4), bLine = Avg(b, r => r.LineWord);
            Console.WriteLine($"ball {z.Key,6}..{z.Key + 4000,6}:  A back4={aBack,6:F0} line={aLine,6:F0} (n={a.Count,3})   " +
                              $"B back4={bBack,6:F0} line={bLine,6:F0} (n={b.Count,3})   B-A back4={bBack - aBack,5:F0} line={bLine - aLine,5:F0}");
        }
        return 0;
    }

    /// <summary>The keepers stand near their goals; in the menus the players array is empty.</summary>
    static bool InMatch(GameProcess game) =>
        Math.Abs(BitConverter.ToSingle(game.ReadOrZero(Player(1) + X, 4))) > 8000 &&
        Math.Abs(BitConverter.ToSingle(game.ReadOrZero(Player(12) + X, 4))) > 8000;

    static float F(byte[] all, int index, int offset) => BitConverter.ToSingle(all, index * PlayerSize + offset);

    static double Avg(List<Row> rows, Func<Row, double> f) => rows.Count > 0 ? rows.Average(f) : double.NaN;

    static void WriteCsv(string path, List<Row> rows)
    {
        using var w = new StreamWriter(path);
        w.WriteLine("\"ms\",\"cycle\",\"label\",\"settled\",\"team\",\"poss\",\"ball\",\"back4\",\"lineWord\",\"step\"");
        foreach (var r in rows)
            w.WriteLine(string.Join(",", new object[] { r.Ms, r.Cycle, r.Label, r.Settled, r.Team, r.Poss, r.Ball, r.Back4, r.LineWord, r.Step }
                .Select(v => $"\"{Convert.ToString(v, CultureInfo.InvariantCulture)}\"")));
    }

    sealed class StopException(string message) : Exception(message);
}
