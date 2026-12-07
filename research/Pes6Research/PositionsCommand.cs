using static PES6Patcher.Core.Recording.GameLayout;

namespace Pes6Research;

/// <summary>
/// The 22 players and the ball every ~100 ms, one CSV line per sample and player (was pes6positions.ps1). Read-only, safe during
/// a whole match; feed the file to <c>pes6r depth</c>. Columns: ms, carrier, ball x/z, then per player: id (1-11 and 12-22 are the
/// two teams), team, slot (0 = keeper), state, x, z, target x/z, speed.
/// Lines are written as they come, so Ctrl+C or the game closing (it crashes by itself now and then) keeps what was sampled.
/// </summary>
static class PositionsCommand
{
    public const string Usage = "positions [-Seconds 60] [-Out positions.csv] [-Every 100] [-StartDelay 5] [-Patch name] [-StopAtEnd]\n" +
                                "                                                 -StopAtEnd: stops at the end-of-match summary (demo or real match)\n" +
                                "                                                 CSV of the 22 players and the ball, with role, placement mode, angles and the restart state; -Patch adds whether that patch is on (A/B)\n" +
                                "                                                 per sample: attack level and defending flag by team, line word and offside line by camp,\n" +
                                "                                                 goals by side, match timer, half; per player: animation id and frame;\n" +
                                "                                                 -Out x.csv.gz writes gzip";

    public static int Run(Options o, string processName)
    {
        var seconds = o.Int("Seconds", 60);
        var every = o.Int("Every", 100);
        var startDelay = o.Int("StartDelay", 0);
        var outPath = Path.GetFullPath(o.String("Out") ?? "positions.csv");
        var patchName = o.String("Patch");
        var stopAtEnd = o.Flag("StopAtEnd");
        var patches = patchName != null ? PatchSet.Load(o.String("File")) : null;
        o.CheckAllUsed();
        if (patchName != null && !patches!.Contains(patchName)) throw new ToolException($"unknown patch '{patchName}'");

        using var game = GameProcess.Open(processName);
        using var run = new Sampling();
        run.Start(startDelay, beep: startDelay > 0);
        using var w = LogFile.CreateText(outPath);
        w.WriteLine(PositionsCsv.Header(patchName != null));
        var all = new byte[PlayerCount * PlayerSize];
        var samples = 0;
        while (run.Running(game, seconds))
        {
            var ms = run.Clock.ElapsedMilliseconds;
            // No line without the players (a sample of zeros would bias depth); the carrier and the ball read as 0 when
            // unreadable, as the ball does before a match (null pointer).
            if (game.TryRead(Players, all))
            {
                // end of the match: restart 7 and the scene counters on 04 0C 01 08, the summary screen (only at the final whistle,
                // measured 2026-11-29 on a demo; the demo then stays on a black screen)
                if (stopAtEnd && PositionsCsv.IsMatchEnd(game))
                {
                    Console.WriteLine("the match ended");
                    break;
                }
                // A: the patch is off, B: it is on (for an A/B run beside pes6r ab)
                var phase = patchName == null ? "" : patches!.State(game, patchName) == "applied" ? ",B" : ",A";
                PositionsCsv.WriteSample(game, w, ms, all, phase);
                if (++samples % 10 == 0) w.Flush();
            }
            run.Pace(every, ms);
        }
        w.Flush();
        if (startDelay > 0) Sampling.End();
        Console.WriteLine($"{samples} samples -> {outPath}");
        return 0;
    }
}
