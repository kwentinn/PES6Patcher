namespace Pes6Research;

/// <summary>
/// Research only: keeps the outfield players of one team but one parked off the pitch (a CPU-vs-CPU match then has no defence to pass through, so the other
/// team has to shoot). Writes their position floats (X +0xE0, Z +0xE8) every few milliseconds; the keeper (slot 0) stays.
/// </summary>
static class ParkCommand
{
    public const string Usage = "park [-Team 1] [-Z 11000] [-Seconds 180] [-Every 5] [-Ids 12]\n" +
                                "                                                 parks the outfield players of a team (the player's +0x12) beside the pitch, to make the other team shoot;\n" +
                                "                                                 -Ids: only these players, keepers included (12: the opposing keeper in training)";

    public static int Run(Options o, string processName)
    {
        var team = o.Int("Team", 1);
        var z = o.Int("Z", 11000);
        var seconds = o.Int("Seconds", 180);
        var every = o.Int("Every", 5);
        var ids = o.List("Ids").Select(int.Parse).ToHashSet();
        o.CheckAllUsed();
        using var game = GameProcess.Open(processName, write: true);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var spot = BitConverter.GetBytes(0f);
        var side = BitConverter.GetBytes((float)z);
        long writes = 0;
        while (!game.HasExited && clock.Elapsed.TotalSeconds < seconds)
        {
            for (var id = 1; id <= GameLayout.PlayerCount; id++)
            {
                var head = game.ReadOrZero(GameLayout.Player(id), 0x20);
                if (ids.Count > 0 ? !ids.Contains(id) : head[GameLayout.Team] != team || head[GameLayout.Slot] <= 1) continue;   // the keeper (slot 0) and one outfielder (slot 1) stay: with only a keeper the game got stuck
                game.Write(GameLayout.Player(id) + GameLayout.X, spot);
                game.Write(GameLayout.Player(id) + GameLayout.Z, side);
                writes++;
            }
            Thread.Sleep(every);
        }
        Console.WriteLine($"{writes} position writes in {clock.Elapsed.TotalSeconds:F0} s");
        return 0;
    }
}
