using System.Globalization;

namespace Pes6Research;

/// <summary>
/// Research sandbox: fires the ball at a player's head on demand, so a rare event (ball in the face) can be tried at many speeds. The ball
/// is put -Distance units in front of the player (along his facing), at -Height, with its direction towards him, the speed of the try and
/// a vertical speed that cancels the drop over the flight; current and previous positions, vertical speed, speed and direction go in one
/// write (separate writes land in different frames). Then the player's state and animation, the ball and the face-hit counters are
/// logged for -Watch ms. Ball layout and units: vault, Méthode/Outils pes6r (bac à sable).
/// </summary>
static class SandboxCommand
{
    public const string Usage = "sandbox [-Target id] [-Speeds 12000,18000,24000,30000] [-Repeat 1] [-Distance 800] [-Height 400] [-Every 4] [-Watch 1500] [-Seconds 300] [-OwnBox 0] [-Out sandbox.log]\n" +
                                "                                                 fires the ball at a player's head (id 1-22, or a random outfield player), one try per speed and repeat, in play only (-OwnBox 1: a random outfield player inside his own penalty box); logs the player's state, animation and the ball after each try";

    // ball block written in one go: from +0x10 (position) to +0x5A (end of the direction)
    const int BlockStart = GameLayout.BallPosition, BlockLength = GameLayout.BallDirection + 2 - GameLayout.BallPosition, PreviousPosition = 0x20;
    // measured 2026-12-11 (ball logs at about 16 ms): the ball moves about speed / 4200 units per ms; gravity adds about 7.7 to the
    // vertical speed per ms
    const double UnitsPerMsPerSpeed = 1 / 4200.0, GravityPerMs = 7.7;
    // face-hit counters (patches.json): calls, last speed, last height, last kind, falls; then face-hit2: reactions, falls, last +0xFC, last height;
    // then face-hit3 (0x3D59EA4): reactions, falls, last +0xFC, last height, injury rolls, injuries, last hits
    const uint FaceHitCounters = 0x3D59E80;

    public static int Run(Options o, string processName)
    {
        var target = o.Int("Target", 0);
        var speeds = o.List("Speeds").Select(s => Options.ParseInt(s, "Speeds")).ToList();
        if (speeds.Count == 0) speeds = [12000, 18000, 24000, 30000];
        var repeat = o.Int("Repeat", 1);
        var distance = o.Int("Distance", 800);
        var height = o.Int("Height", 400);
        var every = o.Int("Every", 4);
        var watch = o.Int("Watch", 1500);
        var seconds = o.Int("Seconds", 300);
        var ownBox = o.Int("OwnBox", 0) != 0;
        var outPath = o.String("Out") ?? "sandbox.log";
        o.CheckAllUsed();
        if (target is < 0 or > GameLayout.PlayerCount) throw new ToolException("-Target: 1 to 22, or 0 for a random outfield player");

        using var game = GameProcess.Open(processName, write: true);
        using var log = new StreamWriter(outPath, append: true) { AutoFlush = true };
        void Say(string line) { Console.WriteLine(line); log.WriteLine(line); }
        Say($"# sandbox {DateTime.Now:yyyy-MM-dd HH:mm:ss} distance {distance} height {height} speeds {string.Join(",", speeds)} repeat {repeat}");

        var tries = Enumerable.Range(0, repeat).SelectMany(_ => speeds).ToList();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var rng = new Random();
        int done = 0;
        double next = 0;
        while (done < tries.Count && !game.HasExited && clock.Elapsed.TotalSeconds < seconds)
        {
            Thread.Sleep(20);
            if (clock.Elapsed.TotalSeconds < next || game.ReadOrZero(GameLayout.RestartState, 1)[0] != 0) continue;
            var ball = GameLayout.BallAddress(game);
            if (ball == 0) continue;
            int carrier = game.ReadOrZero(GameLayout.Carrier, 1)[0];
            if (carrier != 0) continue;   // a carrier's touches overwrite the ball: fire only at a loose ball
            var id = target != 0 ? target : PickOutfield(game, rng, carrier, ownBox);
            if (id == 0) continue;

            var p = game.Read(GameLayout.Player(id), GameLayout.PlayerSize);
            float px = BitConverter.ToSingle(p, GameLayout.X), pz = BitConverter.ToSingle(p, GameLayout.Z);
            var facing = BitConverter.ToUInt16(p, GameLayout.Facing);
            var speed = tries[done];
            var shot = Aim(px, pz, facing, distance, height, speed);
            var block = game.Read(ball + BlockStart, BlockLength);
            Fill(block, shot);
            var before = game.ReadOrZero(FaceHitCounters, 0x40);
            game.Write(ball + BlockStart, block);
            done++;
            Say($"{clock.Elapsed.TotalSeconds:F1}s try {done}/{tries.Count}: P{id} (state {p[GameLayout.State]}, facing {GameLayout.Degrees(facing)}) at {px:F0},{pz:F0}; " +
                $"ball from {shot.X:F0},{shot.Z:F0} height -{height}, speed {speed}, direction {GameLayout.Degrees(shot.Direction)}, vertical {shot.VerticalSpeed:F0}; carrier before {carrier}");
            Watch(game, ball, id, watch, before, Say);
            next = clock.Elapsed.TotalSeconds + every;
        }
        Say($"{done} tries");
        return 0;
    }

    public readonly record struct Shot(float X, float Z, float Height, float VerticalSpeed, int Speed, ushort Direction);

    /// <summary>The ball's start, -<paramref name="distance"/> units in front of a player at (x, z) facing <paramref name="facing"/>,
    /// aimed back at him at <paramref name="height"/> (a positive height above the ground; the game's height grows downwards).
    /// Angles follow atan2(-dz, dx): 0x4000 is -z.</summary>
    public static Shot Aim(float x, float z, ushort facing, int distance, int height, int speed)
    {
        var a = facing * 2 * Math.PI / 65536;
        float bx = x + (float)(distance * Math.Cos(a)), bz = z - (float)(distance * Math.Sin(a));
        var back = (ushort)((facing + 0x8000) & 0xFFFF);
        var ms = distance / Math.Max(0.01, speed * UnitsPerMsPerSpeed);
        // mean vertical speed over the flight = 0: start at -gravity x time / 2 (upwards is negative)
        return new Shot(bx, bz, -height, (float)(-GravityPerMs * ms / 2), speed, back);
    }

    /// <summary>Puts the shot into the ball block read from +0x10: current and previous positions, vertical speed, speed, direction.</summary>
    public static void Fill(byte[] block, Shot s)
    {
        foreach (var at in new[] { 0, PreviousPosition - BlockStart })
        {
            BitConverter.GetBytes(s.X).CopyTo(block, at);
            BitConverter.GetBytes(s.Height).CopyTo(block, at + 4);
            BitConverter.GetBytes(s.Z).CopyTo(block, at + 8);
        }
        BitConverter.GetBytes(s.VerticalSpeed).CopyTo(block, GameLayout.BallVerticalSpeed - BlockStart);
        BitConverter.GetBytes(s.Speed).CopyTo(block, GameLayout.BallSpeed - BlockStart);
        BitConverter.GetBytes(s.Direction).CopyTo(block, GameLayout.BallDirection - BlockStart);
    }

    static int PickOutfield(IGameMemory game, Random rng, int carrier, bool ownBox = false)
    {
        var ids = Enumerable.Range(1, GameLayout.PlayerCount)
            .Where(i => i != carrier && game.ReadU8(GameLayout.Player(i) + GameLayout.Slot) != 0 && game.ReadU8(GameLayout.Player(i) + GameLayout.State) != 0xFF
                        && (!ownBox || InOwnBox(game, i)))
            .ToList();
        return ids.Count == 0 ? 0 : ids[rng.Next(ids.Count)];
    }

    // inside his own penalty box: the game's in_penalty_box 0x48C610 with side (+0x13 ^ 1): |z| <= 5160 and x > 9241 (side 0) or x < -9241 (side 1)
    static bool InOwnBox(IGameMemory game, int id)
    {
        var p = game.Read(GameLayout.Player(id), GameLayout.PlayerSize);
        float x = BitConverter.ToSingle(p, GameLayout.X), z = BitConverter.ToSingle(p, GameLayout.Z);
        var side = p[0x13] ^ 1;
        return Math.Abs(z) <= 5160 && (side == 0 ? x > 9241 : x < -9241);
    }

    // every 5 ms: the player's state and animation when they change, the ball's closest pass, and what the face-hit counters saw
    static void Watch(IGameMemory game, uint ball, int id, int ms, byte[] countersBefore, Action<string> say)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        string last = "";
        double closest = double.MaxValue;
        string atClosest = "";
        var states = new List<string>();
        var heights = new List<string>();
        long nextHeight = 0;
        while (clock.ElapsedMilliseconds < ms)
        {
            var p = game.ReadOrZero(GameLayout.Player(id), GameLayout.PlayerSize);
            var b = game.ReadOrZero(ball, 0x60);
            var anim = BitConverter.ToUInt32(p, GameLayout.AnimationPointer);
            var animId = anim == 0 ? 0 : BitConverter.ToUInt16(game.ReadOrZero(anim + GameLayout.AnimationId, 2));
            var now = $"{p[GameLayout.State]}/{animId}";
            if (now != last) { states.Add($"{clock.ElapsedMilliseconds}ms {now}"); last = now; }
            float bx = BitConverter.ToSingle(b, 0x10), by = BitConverter.ToSingle(b, 0x14), bz = BitConverter.ToSingle(b, 0x18);
            float px = BitConverter.ToSingle(p, GameLayout.X), pz = BitConverter.ToSingle(p, GameLayout.Z);
            if (clock.ElapsedMilliseconds >= nextHeight && heights.Count < 12) { heights.Add($"{-by:F0}"); nextHeight += 50; }
            var d = Math.Sqrt((bx - px) * (bx - px) + (bz - pz) * (bz - pz));
            if (d < closest)
            {
                closest = d;
                atClosest = string.Create(CultureInfo.InvariantCulture,
                    $"{d:F0} at {clock.ElapsedMilliseconds}ms, height {-by:F0}, speed {BitConverter.ToInt32(b, GameLayout.BallSpeed)}, direction {GameLayout.Degrees(BitConverter.ToUInt16(b, GameLayout.BallDirection))}");
            }
            Thread.Sleep(5);
        }
        var b2 = game.ReadOrZero(ball, 0x60);
        var after = game.ReadOrZero(FaceHitCounters, 0x40);
        // handball patches (patches.json handball-*): handballs whistled 0x3D59FA0, fouler id 0x3D59FA4; restart state after the try
        var hand = game.ReadOrZero(0x3D59FA0, 5);
        say($"  handballs {BitConverter.ToInt32(hand, 0)} (last fouler {hand[4]}), touch bone 0x{game.ReadOrZero(0x3BE0E57, 1)[0]:X2}, restart state {game.ReadOrZero(GameLayout.RestartState, 1)[0]}");
        int Delta(int at) => BitConverter.ToInt32(after, at) - BitConverter.ToInt32(countersBefore, at);
        int calls = Delta(0), falls = Delta(16), reactions = Delta(0x14), falls2 = Delta(0x18), falls3 = Delta(0x28), rolls = Delta(0x34), injuries = Delta(0x38);
        say($"  closest {atClosest}; ball after: speed {BitConverter.ToInt32(b2, GameLayout.BallSpeed)}, direction {GameLayout.Degrees(BitConverter.ToUInt16(b2, GameLayout.BallDirection))}, " +
            $"carrier {game.ReadOrZero(GameLayout.Carrier, 1)[0]}; face-hit calls {calls}, falls {falls}; face-hit2 reactions {reactions}, falls {falls2}" +
            (reactions > 0 ? $" (last +0xFC {BitConverter.ToInt32(after, 0x1C)}, height {-BitConverter.ToInt32(after, 0x20)})" : "") +
            $"; face-hit3 falls {falls3}, injury rolls {rolls}, injuries {injuries}" + (falls3 > 0 ? $" (hits {BitConverter.ToInt32(after, 0x3C)})" : ""));
        say($"  P{id} state/animation: {string.Join(", ", states)}");
        say($"  ball height every 50 ms: {string.Join(" ", heights)}");
    }
}
