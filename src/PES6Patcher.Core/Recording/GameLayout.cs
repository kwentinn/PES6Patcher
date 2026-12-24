namespace PES6Patcher.Core.Recording;

/// <summary>Where the game keeps the match state (see research/NOTES.md). Shared by the match recorder and the research commands (pes6r).</summary>
internal static class GameLayout
{
    /// <summary>Byte: id (1-22) of the player who has the ball, 0 or more than 22 when nobody has it.</summary>
    public const uint Carrier = 0x3BE09CC;
    /// <summary>The byte of the restart state (read 2026-11-16 against screenshots): 0 in play, 1 stoppage time announced, 2 free kick,
    /// 6 throw-in, 3 and 5 other restarts (a corner among them, not yet seen), 7 the long breaks with no HUD: a goal, half-time, full time.</summary>
    public const uint RestartState = 0x3BE0AA4;
    /// <summary>The scene counters of the menus (pes6r MenuView): 04 0C 01 08 on the summary screens of half-time and full time.</summary>
    public const uint SceneCounters = 0x10104C0;

    /// <summary>The last foul judged (0x52BCB0): its result (1 nothing, 2 warning, 3 yellow, 4 red), then the ids of fouler and fouled.</summary>
    public const uint FoulResult = 0x3BCDC11, FoulFouler = 0x3BCDC12, FoulFouled = 0x3BCDC13;
    /// <summary>In a squad slot: yellow card byte, red card byte, total of foul points (word), written by the foul code.</summary>
    public const int SquadYellow = 0x6D, SquadRed = 0x6E, SquadFoulTotal = 0x7E;

    /// <summary>Byte per team (the player's +0x12): attack level 0 (defensive) to 4 (offensive); the CPU changes it with possession.</summary>
    public const uint AttackLevel = 0x3BE0A6E;
    /// <summary>Byte per team (the player's +0x12): 1 when the other side has the ball (the team defends).</summary>
    public const uint Defending = 0x3BE09E7;
    /// <summary>Int16 per camp (the player's +0x13): the defensive line word, a floor for the defenders (compute_defence_lines 0x5E1BD0).</summary>
    public const uint LineWords = 0x3BCDCAE;
    /// <summary>Float per camp (the player's +0x13): the offside line (last defender).</summary>
    public const uint OffsideLines = 0x3BE0A10;

    /// <summary>Int16 each: goals of the home side (ids 1-11), then of the away side (ids 12-22); kept by side, not swapped at half-time
    /// (found 2026-11-27 against the screen: 1-1 on a result screen, 0-0 at kick-off, 0-1 at half-time and in play).</summary>
    public const uint Goals = 0x3A873A0;
    /// <summary>Int32: match timer, about 3.35 per game second (45 game minutes = about 9045), added time and breaks included, 0 at kick-off.
    /// The clock on screen is the half's start minute plus the time since that half's kick-off.</summary>
    public const uint MatchTimer = 0x3A87258;
    /// <summary>Byte: 0 in the first half, 1 in the second (0x3BE1480 holds the half's start minute, 0 or 45).</summary>
    public const uint MatchHalf = 0x3BE148C;

    /// <summary>Byte: id (1-22) of the player who touched the ball last (kick_ball 0x478020 sets it at every touch, pass and shot; 0xFF before the first).</summary>
    public const uint LastKicker = 0x3BE0999;

    /// <summary>Pointer to the ball; its x, y, z floats are at +0x10. Null before a match.</summary>
    public const uint BallPointer = 0xBCCE94;

    /// <summary>The 22 players, 0x240 bytes each: ids 1-11 and 12-22 are the two teams, slot 0 is the keeper.</summary>
    public const uint Players = 0x3BDC980 + PlayerSize;
    public const int PlayerSize = 0x240, PlayerCount = 22;

    // Offsets in a player. Angles are 16-bit (0x10000 = 360 degrees).
    public const int AnimationPointer = 0x04, Role = 0x10, Slot = 0x11, Team = 0x12, Camp = 0x13, State = 0x16, Timer = 0x18, Speed = 0x1C,
        Facing = 0x26, Move = 0x28, Heading = 0x2C, Asked = 0x2E, TargetX = 0x6C, TargetZ = 0x70, Buttons = 0xB0, X = 0xE0, Z = 0xE8,
        PlacementMode = 0x1DD;   // the positioning dispatcher 0x528580 switches on it (one placement routine per mode)

    // Offsets in the animation a player's +0x04 points to.
    public const int AnimationId = 0x30, AnimationFrame = 0x34;

    // Offsets in the ball (from the pointer): position floats at +0x10, vertical speed float at +0x30, speed int32 at +0x50,
    // direction (angle) at +0x58.
    public const int BallPosition = 0x10, BallVerticalSpeed = 0x30, BallSpeed = 0x50, BallDirection = 0x58;

    /// <summary>The players' stats of the match, by (team x 32 + slot) x 0x348 (team and slot as the player's +0x12 and +0x11): +0x0 bit 0
    /// strong foot, +0x2 to +0x19 one stat per byte (7 bits) in the order of the player screen, +0x2C a second copy that the match lowers
    /// (fatigue), +0xE0 the name (UTF-8, ends with 0). An empty slot reads "Non inscrit" (in French).</summary>
    public const uint SquadStats = 0x3BCF5A8;
    public const int SquadStatsSize = 0x348, SquadStatsName = 0xE0, SquadSlots = 32, SquadStatsCurrent = 0x2C;
    /// <summary>Three ints of a squad slot that move during the match (seen 2026-12-06 over 40 s): +0x70 goes down for the 22 on the pitch
    /// (likely the stamina left), +0x74 not known (a few players), +0x78 the sprint gauge.</summary>
    public const int SquadEnergy = 0x70;

    /// <summary>Byte per team: substitutions made in the match (0x3BE0A79 the second team).</summary>
    public const uint Substitutions = 0x3BE0A78;

    /// <summary>The raw controllers the game reads (0x8B7D10), 0x58 bytes each: word of buttons, active at 0 (0xFFFF at rest), then 4 raw
    /// axes (0-255, centre 0x80), then a pressure per button. The keyboard lands in the first one too (seen 2026-12-06: arrows and keys
    /// as button bits, the axes stay at 0x80).</summary>
    public const uint RawPads = 0x3A5C390;
    public const int RawPadSize = 0x58, RawPadCount = 4, RawPadRead = 0x10;
    /// <summary>Controller 1: stick angle (16-bit), then its magnitude (byte, 0 = at rest).</summary>
    public const uint Pad = 0x1016680;

    /// <summary>A 16-bit game angle in degrees, rounded as the scripts did (to even).</summary>
    public static double Degrees(ushort angle, int decimals = 0) => Math.Round(angle * 360.0 / 65536, decimals);

    /// <summary>Address of a player by id (1-22).</summary>
    public static uint Player(int id) => Players + (uint)((id - 1) * PlayerSize);

    /// <summary>The ball pointer, or 0 (before a match, or unreadable).</summary>
    public static uint BallAddress(IMemoryReader game) => BitConverter.ToUInt32(game.ReadOrZero(BallPointer, 4));

    /// <summary>The ball's x, y, z; zeros when it cannot be read (before a match).</summary>
    public static (float X, float Y, float Z) Ball(IMemoryReader game)
    {
        var pointer = new byte[4];
        var ball = new byte[12];
        var bp = game.TryRead(BallPointer, pointer) ? BitConverter.ToUInt32(pointer) : 0;
        if (bp == 0 || !game.TryRead(bp + 0x10, ball)) return (0, 0, 0);
        return (BitConverter.ToSingle(ball, 0), BitConverter.ToSingle(ball, 4), BitConverter.ToSingle(ball, 8));
    }
}
