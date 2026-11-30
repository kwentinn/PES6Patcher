namespace Pes6Research;

/// <summary>
/// Research only: tries to provoke a foul in a CPU-vs-CPU match. When play is live, the nearest opponent outfielder of the ball carrier is held on top of him
/// (position written every 20 ms for a few seconds) so the CPU's tackle logic fires at point-blank range. Logs every change of the restart state.
/// </summary>
static class FoulCommand
{
    public const string Usage = "foul [-Every 8] [-Hold 3] [-Seconds 200]\n" +
                                "                                                 holds the nearest opponent on the ball carrier every N seconds of live play, to provoke tackles and fouls; logs the restart state changes";

    public static int Run(Options o, string processName)
    {
        var every = o.Int("Every", 8);
        var hold = o.Int("Hold", 3);
        var seconds = o.Int("Seconds", 200);
        o.CheckAllUsed();
        using var game = GameProcess.Open(processName, write: true);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double next = every; int lastState = 0, tries = 0;
        string context = "";
        while (!game.HasExited && clock.Elapsed.TotalSeconds < seconds)
        {
            int restart = game.ReadOrZero(GameLayout.RestartState, 1)[0];
            if (restart != lastState) { Console.WriteLine($"{clock.Elapsed.TotalSeconds:F1}s restart state {lastState} -> {restart} {context}"); lastState = restart; }
            Thread.Sleep(20);
            if (clock.Elapsed.TotalSeconds < next) continue;
            int carrier = game.ReadOrZero(GameLayout.Carrier, 1)[0];
            if (restart != 0 || carrier is < 1 or > 22) continue;
            var c = game.ReadOrZero(GameLayout.Player(carrier), 0x100);
            float cx = BitConverter.ToSingle(c, GameLayout.X), cz = BitConverter.ToSingle(c, GameLayout.Z);
            int victim = 0; float best = float.MaxValue;
            for (var id = 1; id <= GameLayout.PlayerCount; id++)
            {
                var p = game.ReadOrZero(GameLayout.Player(id), 0x100);
                if (p[GameLayout.Team] == c[GameLayout.Team] || p[GameLayout.Slot] == 0) continue;
                var d = MathF.Abs(BitConverter.ToSingle(p, GameLayout.X) - cx) + MathF.Abs(BitConverter.ToSingle(p, GameLayout.Z) - cz);
                if (d < best) { best = d; victim = id; }
            }
            if (victim == 0) continue;
            tries++;
            context = $"(try {tries}: P{carrier} at {cx:F0},{cz:F0}, P{victim} held on him)";
            var end = clock.Elapsed.TotalSeconds + hold;
            while (clock.Elapsed.TotalSeconds < end && !game.HasExited)
            {
                game.Write(GameLayout.Player(victim) + GameLayout.X, BitConverter.GetBytes(cx - 100));
                game.Write(GameLayout.Player(victim) + GameLayout.Z, BitConverter.GetBytes(cz));
                int r = game.ReadOrZero(GameLayout.RestartState, 1)[0];
                if (r != lastState) { Console.WriteLine($"{clock.Elapsed.TotalSeconds:F1}s restart state {lastState} -> {r} {context}"); lastState = r; }
                if (r != 0) break;
                Thread.Sleep(20);
            }
            next = clock.Elapsed.TotalSeconds + every;
        }
        Console.WriteLine($"{tries} tries");
        return 0;
    }
}
