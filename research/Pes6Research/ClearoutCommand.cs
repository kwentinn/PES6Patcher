namespace Pes6Research;

/// <summary>
/// Forces corners in a computer-against-computer match: when a team has just touched the ball and it is loose, the ball is put
/// -Depth units inside that team's own goal line, beside the goal, and sent over the line. The corner goes to the other team
/// (if the game counts the last touch as that team's). One clearance every -Every seconds, in play only.
/// </summary>
static class ClearoutCommand
{
    public const string Usage = "clearout [-Every 12] [-Depth 1200] [-Speed 22000] [-Seconds 420] [-Out clearout.log]\n" +
                                "                                                 in play, when a team's player has just had the ball and it is loose, puts it near that team's own goal line (beside the goal) and sends it over the line: a corner for the other team";

    const int BlockStart = (int)GameLayout.BallPosition, BlockLength = GameLayout.BallDirection + 2 - (int)GameLayout.BallPosition, PreviousPosition = 0x20;

    public static int Run(Options o, string processName)
    {
        var every = o.Int("Every", 12);
        var depth = o.Int("Depth", 1200);
        var speed = o.Int("Speed", 22000);
        var seconds = o.Int("Seconds", 420);
        var outPath = o.String("Out") ?? "clearout.log";
        o.CheckAllUsed();

        using var game = GameProcess.Open(processName, write: true);
        using var log = new StreamWriter(outPath, append: true) { AutoFlush = true };
        void Say(string line) { Console.WriteLine(line); log.WriteLine(line); }
        Say($"# clearout {DateTime.Now:yyyy-MM-dd HH:mm:ss} every {every} depth {depth} speed {speed}");

        var clock = System.Diagnostics.Stopwatch.StartNew();
        var rng = new Random();
        double next = every;
        int lastCarrier = 0, done = 0;
        while (!game.HasExited && clock.Elapsed.TotalSeconds < seconds)
        {
            Thread.Sleep(20);
            if (game.ReadOrZero(GameLayout.RestartState, 1)[0] != 0) { lastCarrier = 0; continue; }
            int carrier = game.ReadOrZero(GameLayout.Carrier, 1)[0];
            if (carrier != 0) { lastCarrier = carrier; continue; }
            if (lastCarrier == 0 || clock.Elapsed.TotalSeconds < next) continue;
            var ball = GameLayout.BallAddress(game);
            if (ball == 0) continue;

            var team = game.ReadU8(GameLayout.Player(lastCarrier) + GameLayout.Team);
            var keeper = team == 0 ? 1 : 12;
            float kx = BitConverter.ToSingle(game.Read(GameLayout.Player(keeper) + GameLayout.X, 4), 0);
            int side = kx < 0 ? -1 : 1;
            float x = side * (13433 - depth), z = (rng.Next(2) == 0 ? -1 : 1) * rng.Next(3000, 5000);
            var shot = new SandboxCommand.Shot(x, z, -23, 0, speed, (ushort)(side < 0 ? 0x8000 : 0));
            var block = game.Read(ball + (uint)BlockStart, BlockLength);
            SandboxCommand.Fill(block, shot);
            game.Write(ball + (uint)BlockStart, block);
            done++;
            Say($"{clock.Elapsed.TotalSeconds:F1}s clearout {done}: team {team} (last carrier {lastCarrier}), ball to {x:F0},{z:F0} towards x {(side < 0 ? "-" : "+")}");
            lastCarrier = 0;
            next = clock.Elapsed.TotalSeconds + every;
        }
        Say($"{done} clearouts");
        return 0;
    }
}
