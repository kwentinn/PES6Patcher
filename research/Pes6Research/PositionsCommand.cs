using static Pes6Research.GameLayout;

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
        w.WriteLine(Header(patchName != null));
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
                if (stopAtEnd && IsMatchEnd(game))
                {
                    Console.WriteLine("the match ended");
                    break;
                }
                // A: the patch is off, B: it is on (for an A/B run beside pes6r ab)
                var phase = patchName == null ? "" : patches!.State(game, patchName) == "applied" ? ",B" : ",A";
                WriteSample(game, w, ms, all, phase);
                if (++samples % 10 == 0) w.Flush();
            }
            run.Pace(every, ms);
        }
        w.Flush();
        if (startDelay > 0) Sampling.End();
        Console.WriteLine($"{samples} samples -> {outPath}");
        return 0;
    }

    /// <summary>The CSV header (the patch column only for an A/B run). lvl/def by team (the team column), line/offside by camp (the camp
    /// column), goals by side (home = ids 1-11), match timer (about 3.35 per game second) and half (0, 1). Then the ball's speed (+0x50),
    /// direction (+0x58, degrees) and vertical speed (+0x30), and the player's held keys (+0xB0: the input of the player a pad or the
    /// keyboard controls; direction bits 0x80 right, 0x20 left, 0x10 -z, 0x40 +z). Last, three ints of the player's squad slot that
    /// move during the match: +0x70 (energy: goes down for the 22 on the pitch, likely the stamina left), +0x74 (not known) and
    /// +0x78 (sprint gauge).</summary>
    public static string Header(bool patch) =>
        "ms,carrier,bx,bz,id,team,slot,state,px,pz,tx,tz,speed,role,mode,facing,run,heading,by" + (patch ? ",patch" : "") +
        ",restart,camp,lvl0,lvl1,def0,def1,line0,line1,offside0,offside1,home_goals,away_goals,match_timer,half,zone,anim,aframe," +
        "bspeed,bdir,bvy,keys,energy,s74,sprint";

    /// <summary>The end-of-match summary: restart 7 and the scene counters on 04 0C 01 08, in the second half (the half-time summary
    /// shows the same counters: seen 2026-12-06, a recorded match cut in two at half-time).</summary>
    public static bool IsMatchEnd(IGameMemory game) =>
        game.ReadOrZero(RestartState, 1)[0] == 7 && game.ReadOrZero(MenuView.SceneCounters, 4) is [4, 0x0C, 1, 8] &&
        game.ReadOrZero(MatchHalf, 1)[0] == 1;

    /// <summary>Writes one sample (22 lines) from the players already read into <paramref name="all"/>.</summary>
    public static void WriteSample(IGameMemory game, TextWriter w, long ms, byte[] all, string phase = "")
    {
        var carrier = game.ReadOrZero(Carrier, 1)[0];
        var (bx, by, bz) = Ball(game);
        var restart = game.ReadOrZero(RestartState, 1)[0];   // 0 in play, 2 free kick, 6 throw-in, 7 goal / half-time ...
        var lvl = game.ReadOrZero(AttackLevel, 2);
        var def = game.ReadOrZero(Defending, 2);
        var line = game.ReadOrZero(LineWords, 4);
        var offside = game.ReadOrZero(OffsideLines, 8);
        var shared = $"{lvl[0]},{lvl[1]},{def[0]},{def[1]},{BitConverter.ToInt16(line, 0)},{BitConverter.ToInt16(line, 2)}," +
                     $"{BitConverter.ToSingle(offside, 0):F0},{BitConverter.ToSingle(offside, 4):F0}";
        var goals = game.ReadOrZero(Goals, 4);
        shared += $",{BitConverter.ToInt16(goals, 0)},{BitConverter.ToInt16(goals, 2)}," +
                  $"{BitConverter.ToInt32(game.ReadOrZero(MatchTimer, 4))},{game.ReadOrZero(MatchHalf, 1)[0]}";
        // the ball from its vertical speed (+0x30) to its direction (+0x58); zeros before a match (null pointer)
        var ballAt = BallAddress(game);
        var ball = ballAt == 0 ? new byte[0x2A] : game.ReadOrZero(ballAt + BallVerticalSpeed, 0x2A);
        var ballText = $"{BitConverter.ToInt32(ball, BallSpeed - BallVerticalSpeed)},{Degrees(BitConverter.ToUInt16(ball, BallDirection - BallVerticalSpeed))}," +
                       $"{BitConverter.ToSingle(ball, 0):F0}";
        for (var i = 0; i < PlayerCount; i++)
        {
            var p = i * PlayerSize;
            // the animation the player plays: id (16 bits) and current frame (0x7FFF = finished), -1 when unreadable
            var anim = game.ReadOrZero(BitConverter.ToUInt32(all, p + AnimationPointer) + AnimationId, 8);
            var animText = BitConverter.ToUInt32(all, p + AnimationPointer) == 0 ? "-1,-1"
                : $"{BitConverter.ToUInt16(anim, 0)},{BitConverter.ToInt32(anim, 4)}";
            var slotAt = all[p + Team] > 1 || all[p + Slot] >= SquadSlots ? 0
                : SquadStats + (uint)((all[p + Team] * SquadSlots + all[p + Slot]) * SquadStatsSize) + SquadEnergy;
            var energy = slotAt == 0 ? new byte[12] : game.ReadOrZero(slotAt, 12);
            w.WriteLine($"{ms},{carrier},{bx:F0},{bz:F0},{i + 1},{all[p + Team]},{all[p + Slot]},{all[p + State]}," +
                        $"{BitConverter.ToSingle(all, p + X):F0},{BitConverter.ToSingle(all, p + Z):F0}," +
                        $"{BitConverter.ToSingle(all, p + TargetX):F0},{BitConverter.ToSingle(all, p + TargetZ):F0}," +
                        $"{BitConverter.ToInt32(all, p + Speed)},{all[p + Role]},{all[p + PlacementMode]}," +
                        $"{Degrees(BitConverter.ToUInt16(all, p + Facing))},{Degrees(BitConverter.ToUInt16(all, p + Move))}," +
                        $"{Degrees(BitConverter.ToUInt16(all, p + Heading))},{by:F0}{phase},{restart},{all[p + Camp]},{shared},{all[p + 0x20D]},{animText}," +
                        $"{ballText},{BitConverter.ToInt32(all, p + Buttons)}," +
                        $"{BitConverter.ToInt32(energy, 0)},{BitConverter.ToInt32(energy, 4)},{BitConverter.ToInt32(energy, 8)}");
        }
    }
}
