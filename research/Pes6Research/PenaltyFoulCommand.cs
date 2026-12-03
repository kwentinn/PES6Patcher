namespace Pes6Research;

/// <summary>
/// Research only (#87): makes a defender foul inside his own box, with no pad. The patch force-foul-players (patches.json) lets the foul
/// function 0x52BCB0 swap its fouler and fouled for the players whose pointers are in the cells 0x3D58F0C / 0x3D58F10 (one call, then the
/// cell is cleared); the foul point is the position of the FOULED player (arg 2; the box test uses the fouler's side), so he is put in front of the fouler's keeper, deep in the box, until the game calls
/// the function (it does for every contact). The score comes from force-foul-score (cell 0x52C2E0), set here when it is 0.
/// </summary>
static class PenaltyFoulCommand
{
    public const uint FoulerCell = 0x3D58F0C, FouledCell = 0x3D58F10, HookSite = 0x52BCB0;
    public const string Usage = "penaltyfoul [-Team 1] [-Score 15] [-Count 3] [-Every 6] [-Seconds 120] [-Depth 1500] [-Same] [-Wait 6]\n" +
                                "                                                 needs the patches force-foul-score and force-foul-players; at each try a defender of -Team (0 or 1) is made the fouler of the next contact, and the fouled opponent is put -Depth units in front of that team's keeper; logs the card decided and the stats";

    public static int Run(Options o, string processName)
    {
        var team = o.Int("Team", 1);
        var score = o.Int("Score", 15);
        var count = o.Int("Count", 3);
        var every = o.Int("Every", 6);
        var seconds = o.Int("Seconds", 120);
        var depth = o.Int("Depth", 1500);
        var same = o.Flag("Same");
        var wait = o.Int("Wait", 6);
        int firstFouler = 0;
        o.CheckAllUsed();
        if (team is < 0 or > 1) throw new ToolException("-Team: 0 or 1");

        using var game = GameProcess.Open(processName, write: true);
        if (game.ReadOrZero(HookSite, 1)[0] != 0xE9) throw new ToolException("patch force-foul-players is not applied (pes6r patch -Apply force-foul-players)");
        if (game.ReadOrZero(FoulWatcher.ForceCell, 4).All(b => b == 0))
            game.Write(FoulWatcher.ForceCell, BitConverter.GetBytes(score));

        var clock = System.Diagnostics.Stopwatch.StartNew();
        double next = 0;
        int done = 0;
        var rng = new Random();
        while (!game.HasExited && clock.Elapsed.TotalSeconds < seconds && done < count)
        {
            Thread.Sleep(50);
            if (clock.Elapsed.TotalSeconds < next) continue;
            int restart = game.ReadOrZero(GameLayout.RestartState, 1)[0];
            int carrier = game.ReadOrZero(GameLayout.Carrier, 1)[0];
            if (restart != 0 || carrier is < 1 or > 22) continue;

            var mine = Enumerable.Range(1, GameLayout.PlayerCount).Where(i => game.ReadU8(GameLayout.Player(i) + GameLayout.Team) == team).ToList();
            var theirs = Enumerable.Range(1, GameLayout.PlayerCount).Where(i => game.ReadU8(GameLayout.Player(i) + GameLayout.Team) != team).ToList();
            var keeper = mine.FirstOrDefault(i => game.ReadU8(GameLayout.Player(i) + GameLayout.Slot) == 0);
            var outfield = mine.Where(i => i != keeper && i != carrier).ToList();
            var victims = theirs.Where(i => game.ReadU8(GameLayout.Player(i) + GameLayout.Slot) != 0).ToList();
            if (keeper == 0 || outfield.Count == 0 || victims.Count == 0) continue;
            var fouler = same && firstFouler != 0 && outfield.Contains(firstFouler) ? firstFouler : outfield[rng.Next(outfield.Count)];
            if (same && firstFouler == 0) firstFouler = fouler;
            var fouled = victims[rng.Next(victims.Count)];

            var k = game.ReadOrZero(GameLayout.Player(keeper), 0x100);
            float kx = BitConverter.ToSingle(k, GameLayout.X), kz = BitConverter.ToSingle(k, GameLayout.Z);
            float x = kx + (kx < 0 ? depth : -depth), z = kz;

            var statsAddress = StatsAddress(game, fouler);
            var before = game.ReadOrZero(statsAddress + FoulWatcher.YellowAt, 0x13);
            var countBefore = BitConverter.ToUInt32(game.ReadOrZero(FoulWatcher.CountCell, 4));
            Console.WriteLine($"{clock.Elapsed.TotalSeconds:F1}s try {done + 1}: P{fouler} (team {team}) fouls P{fouled}, who is put at {x:F0},{z:F0} (keeper P{keeper} at {kx:F0},{kz:F0}) = the foul point");
            game.Write(FoulerCell, BitConverter.GetBytes(GameLayout.Player(fouler)));
            game.Write(FouledCell, BitConverter.GetBytes(GameLayout.Player(fouled)));

            var end = clock.Elapsed.TotalSeconds + 4;
            bool called = false;
            while (clock.Elapsed.TotalSeconds < end && !game.HasExited)
            {
                game.Write(GameLayout.Player(fouled) + GameLayout.X, BitConverter.GetBytes(x));
                game.Write(GameLayout.Player(fouled) + GameLayout.Z, BitConverter.GetBytes(z));
                if (BitConverter.ToUInt32(game.ReadOrZero(FouledCell - 4, 4)) == 0) { called = true; break; }
                Thread.Sleep(5);
            }
            if (!called) { game.Write(FoulerCell, new byte[4]); game.Write(FouledCell, new byte[4]); Console.WriteLine("  the function was not called in 4 s (no contact): cells cleared"); next = clock.Elapsed.TotalSeconds + 1; continue; }

            Thread.Sleep(100);
            var scoreCell = game.ReadOrZero(FoulWatcher.ScoreCell, 2);
            int result = game.ReadOrZero(FoulWatcher.Result, 1)[0];
            Thread.Sleep(wait * 1000);
            var after = game.ReadOrZero(statsAddress + FoulWatcher.YellowAt, 0x13);
            int totalBefore = before[FoulWatcher.TotalAt - FoulWatcher.YellowAt] | before[FoulWatcher.TotalAt - FoulWatcher.YellowAt + 1] << 8;
            int totalAfter = after[FoulWatcher.TotalAt - FoulWatcher.YellowAt] | after[FoulWatcher.TotalAt - FoulWatcher.YellowAt + 1] << 8;
            int restartAfter = game.ReadOrZero(GameLayout.RestartState, 1)[0];
            var calls = BitConverter.ToUInt32(game.ReadOrZero(FoulWatcher.CountCell, 4)) - countBefore;
            Console.WriteLine($"  called (foul function calls since: {calls}); score {scoreCell[0] | scoreCell[1] << 8} at entry; result byte {result} (1 none, 2 warning, 3 yellow, 4 red); " +
                              $"fouler's total {totalBefore} -> {totalAfter}, yellow {before[0]} -> {after[0]}, red {before[1]} -> {after[1]}; restart state {restartAfter}");
            done++;
            next = clock.Elapsed.TotalSeconds + every;
        }
        Console.WriteLine($"{done} fouls");
        return 0;
    }

    static uint StatsAddress(IGameMemory game, int id)
    {
        int t = game.ReadU8(GameLayout.Player(id) + GameLayout.Team), s = game.ReadU8(GameLayout.Player(id) + GameLayout.Slot);
        return FoulWatcher.Stats + (uint)((t * 32 + s) * FoulWatcher.StatsSize);
    }
}
