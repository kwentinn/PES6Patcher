namespace Pes6Research;

/// <summary>
/// Research only: forces dead-ball situations in a CPU-vs-CPU match by putting the ball where the game ends play: past a goal line near a corner
/// (corner or goal kick, by who touched last) and past a touchline (throw-in). Waits for play to be live (restart state 0, someone with the ball),
/// moves the ball, and logs what restart state the game goes to a second later.
/// </summary>
static class ForceCommand
{
    public const string Usage = "force [-Every 20] [-Seconds 200] [-Kinds line,touch]\n" +
                                "                                                 puts the ball out of play every N seconds of live play (past a goal line, past a touchline) to make the CPU take restarts";

    // (name, x, z): x is the long axis (goal lines at +-13440), z the width (touchlines at +-8704); beyond them by ~300
    static readonly (string Name, float X, float Z)[] Spots =
    [
        ("line+x/z+", 13750, 3500), ("touch+z", 4000, 9000), ("line-x/z-", -13750, -3500), ("touch-z", -4000, -9000),
        ("line+x/z-", 13750, -3500), ("line-x/z+", -13750, 3500),
    ];

    public static int Run(Options o, string processName)
    {
        var every = o.Int("Every", 20);
        var seconds = o.Int("Seconds", 200);
        var kinds = (o.String("Kinds") ?? "line,touch").Split(',');
        o.CheckAllUsed();
        using var game = GameProcess.Open(processName, write: true);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var spots = Spots.Where(s => kinds.Any(k => s.Name.StartsWith(k))).ToArray();
        double next = every; var n = 0;
        while (!game.HasExited && clock.Elapsed.TotalSeconds < seconds)
        {
            Thread.Sleep(100);
            if (clock.Elapsed.TotalSeconds < next) continue;
            int restart = game.ReadOrZero(GameLayout.RestartState, 1)[0], carrier = game.ReadOrZero(GameLayout.Carrier, 1)[0];
            var ball = GameLayout.BallAddress(game);
            if (restart != 0 || carrier is < 1 or > 22 || ball == 0) continue;   // wait for live play
            var (name, x, z) = spots[n++ % spots.Length];
            game.Write(ball + 0x10, BitConverter.GetBytes(x));
            game.Write(ball + 0x18, BitConverter.GetBytes(z));
            game.Write(ball + 0x50, BitConverter.GetBytes(0));
            Thread.Sleep(1000);
            Console.WriteLine($"{clock.Elapsed.TotalSeconds:F0}s {name}: carrier before {carrier}, restart state a second later {game.ReadOrZero(GameLayout.RestartState, 1)[0]}");
            next = clock.Elapsed.TotalSeconds + every;
        }
        return 0;
    }
}
