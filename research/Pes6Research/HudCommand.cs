using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;
using static PES6Patcher.Core.Recording.GameLayout;

namespace Pes6Research;

/// <summary>
/// <c>pes6r hud</c>: a debug overlay for the running game, drawn by a separate click-through window that only reads the game's memory
/// (no debugger, nothing written to the exe). Shows the live match state (restart state, carrier, pad, ball, placement lines, a mini map)
/// and one line per kick (shot or pass: type, buttons, gauge, receiver, target, ball speed). Every kick is also appended to a log
/// file so the user can send it back. Insert shows or hides the overlay, Delete clears the kick list.
/// </summary>
static class HudCommand
{
    public const string Usage = "hud [-Text] [-Calls] [-Guide] [-GuideRun] [-GuideCross] [-GuideCrossRun] [-GuideSteer] [-GuidePass] [-GuideLofted] [-GuidePassTypes] [-GuideShotTypes] [-GuideFreeKicks] [-GuidePenalties] [-GuideCorners] [-GuideFirstTime] [-GuideSuper] [-GuideAim] [-GuideCurl] [-GuideGroundCurve] [-GuideGroundLift] [-GuideFinesse] [-GuideAgility [-Trial a,b]] [-GuideDefend] [-GuideSlide] [-GuideSubs] [-GuideHeaders] [-GuideStepOver] [-GuideStepOverRs] [-CurlLog] [-BoxRush] [-At X,Y] [-Beside] [-Size W,H] [-Seconds N] [-Log hud-events.log] [-Every 15]\n" +
                                "                                                 debug overlay over the game window (Insert = show/hide, Delete = clear); -Text prints the kicks in the console instead;\n" +
                                "                                                 -Guide shows on screen, with a beep at each step, what to do with the pad (right stick, R1) and logs the raw pad changes;\n" +
                                "                                                 -GuidePassTypes: one pass gesture per step (implies -Calls), logs each change of the passer's state, +0x1A, genre, receiver and gauge;\n" +
                                "                                                 -GuideShotTypes: one shot gesture per step (implies -Calls), same log as -GuidePassTypes plus one SHOT line per call of the shot function 0x5B9130 (return address = which shot type, phase +0x18);\n" +
                                "                                                 -GuideFreeKicks / -GuidePenalties / -GuideCorners: -GuideShotTypes for the training mode's free kicks, penalties or corners (one at a time); -GuideFirstTime: first-time shots on a received pass (types 0x18 / 0x1B);\n" +
                                "                                                 -GuideCurl: two free kicks and two wrapped shots (short), each kick logs the ball's curl +0x6A, side +0x6C and spin +0x74 and, 100 ms later, the flight copy (+0x144C, +0x144E, +0x1440);\n" +
                                "                                                 -GuideAgility: blind A/B by feel of the reaction and agility memory patches (react-window, agility-window, agility-stride, or the patches.json names given to -Trial), toggled by the guide;\n" +
                                "                                                 -GuideSlide (issue #41): sliding tackles (circle) standing, running, sprinting and close to the CPU carrier; logs one line per 30 ms while pad 0's player is in state 13 (phase +0x18, speed, animation, distance run since the start) and a DEBUT / FIN summary (hud-events.log, lines slide)\n" +
                                "                                                 -GuideDefend: X, R2 + X, stick alone and R2 alone against the CPU carrier, logs pad 0's player every 45 ms (state, +0x3A, speed, directions, buttons, stick, carrier, interception point);\n" +
                                "                                                 -At X,Y puts the overlay at those screen coordinates (a second screen, say), -Beside just to the right of the game window, -Size W,H sets its size (640,560 by default);\n" +
                                "                                                 -Calls attaches the debugger to the ball kick function 0x478020 and adds the Ctrl+K page: every call with its callers";

    const uint KickFunction = 0x478020;
    const uint ShotFunction = 0x5B9130;

    public static int Run(Options o, string processName)
    {
        var text = o.Flag("Text");
        var seconds = o.Int("Seconds", 0);
        var at = o.String("At"); var size = o.String("Size");
        HudForm.Beside = o.Flag("Beside");
        HudForm.BoxRushOnly = o.Flag("BoxRush");   // only the SURFACE line (the BoxRush option at work), in a small overlay
        if (HudForm.BoxRushOnly) HudForm.OverlaySize = new Size(560, 30);
        if (at != null) { var a = at.Split(','); HudForm.At = new Point(int.Parse(a[0]), int.Parse(a[1])); }
        if (size != null) { var z = size.Split(','); HudForm.OverlaySize = new Size(int.Parse(z[0]), int.Parse(z[1])); }
        var every = o.Int("Every", 15);
        var setPiece = o.Flag("GuideFreeKicks") ? "freekick" : o.Flag("GuidePenalties") ? "penalty" : o.Flag("GuideCorners") ? "corner" : o.Flag("GuideFirstTime") ? "firsttime" : o.Flag("GuideSuper") ? "super" : o.Flag("GuideAim") ? "aim" : o.Flag("GuideGroundCurve") ? "groundcurve" : o.Flag("GuideGroundLift") ? "groundlift" : o.Flag("GuideCurl") ? "curl" : o.Flag("GuideFinesse") ? "finesse" : null;
        HudTracker.LogBallEffect = setPiece is "curl" or "finesse" or "groundcurve" || o.Flag("CurlLog");
        var guideShotTypes = o.Flag("GuideShotTypes") || setPiece != null;
        var guidePassTypes = o.Flag("GuidePassTypes") || guideShotTypes;
        var calls = o.Flag("Calls") || guidePassTypes || HudTracker.LogBallEffect;   // the kick's return address tells which code path the pass took
        var guideRun = o.Flag("GuideRun");
        var guideCross = o.Flag("GuideCross");
        var guideSteer = o.Flag("GuideSteer");
        var guideCrossRun = o.Flag("GuideCrossRun");
        guideCross |= guideCrossRun;
        var guidePass = o.Flag("GuidePass");
        var guideLofted = o.Flag("GuideLofted");
        var guideAgility = o.Flag("GuideAgility");
        var trial = o.String("Trial")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var guideDefend = o.Flag("GuideDefend");
        var guideSlide = o.Flag("GuideSlide");
        var guideSubs = o.Flag("GuideSubs");
        var guideHeaders = o.Flag("GuideHeaders");
        var guideStepOver = o.Flag("GuideStepOver");
        var guideStepOverRs = o.Flag("GuideStepOverRs");
        HudTracker.AnimLog = guideStepOver || guideStepOverRs;
        var guide = o.Flag("Guide") || guideRun || guideCross || guideSteer || guidePass || guideLofted || guidePassTypes || guideAgility || guideDefend || guideSlide || guideSubs || guideHeaders || guideStepOver || guideStepOverRs;
        var log = Path.GetFullPath(o.String("Log") ?? Path.Combine(AppContext.BaseDirectory, "hud-events.log"));
        o.CheckAllUsed();
        using var game = GameProcess.Open(processName, write: guideAgility);
        var tracker = new HudTracker();
        void Record(string line) { try { File.AppendAllText(log, line + Environment.NewLine); } catch (IOException) { } }
        tracker.KickLogged += line => { Record(line); if (text) Console.WriteLine(line); };
        Record($"# hud started {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        if (!text) Console.WriteLine($"overlay on; kicks logged to {log}. Insert = show/hide, Delete = clear, Ctrl+C here to stop.");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        using var stop = new CancellationTokenSource();
        Thread? debugger = null;
        tracker.CallLogged += line => Record("call " + line);
        tracker.PadLogged += line => Record("pad " + line);
        tracker.RunLogged += line => Record("run " + line);
        tracker.RunLog = guideRun;
        tracker.PassLogged += line => Record("pass " + line);
        tracker.AnimLogged += line => Record("anim " + line);
        tracker.PassLog = guidePass;
        tracker.DefendLogged += line => Record("def " + line);
        tracker.DefendLog = guideDefend;
        tracker.SlideLogged += line => Record("slide " + line);
        tracker.SlideLog = guideSlide;
        tracker.Fouls.Logged += line => { Record("foul " + line); if (text) Console.WriteLine(line); };
        if (calls)
        {
            debugger = new Thread(() =>
            {
                // #67: after the ground pass direction draw (0x5A4C44 in 0x5A2A50: EAX = the signed error, [esp] = its range, [esp+0x48] = the clean angle)
                // and after the lofted pass one (0x56A303 in 0x5697B0). Never put a breakpoint next to the protected code (0x56A272, 0x587A97):
                // the game froze twice with one there (2026-11-25).
                // -GuideShotTypes adds the shot function 0x5B9130 (plain code, already used by `calls` for hours): [esp] = the return address inside the state code, which tells the shot type.
                uint[] watched = guideShotTypes ? [KickFunction, 0x5A4C44, 0x56A303, ShotFunction] : [KickFunction, 0x5A4C44, 0x56A303];
                try { HardwareBreakpoints.Run(game, game.Id, watched, HardwareBreakpoints.ExecuteDr7(watched.Length), execute: true, seconds > 0 ? seconds : 1e9,
                          hit => { if (hit.Eip == ShotFunction) tracker.AddShot(game, hit.Esp, clock.ElapsedMilliseconds);
                                   else if (hit.Eip == KickFunction) tracker.AddCall(game, hit.Esp, clock.ElapsedMilliseconds);
                                   else if (hit.Eip == 0x5A4C44) tracker.PassDraw = $"tirage=M propre={hit.Stack(0x48) & 0xFFFF} erreur={(int)hit.Eax} marge={hit.Stack(0)}";
                                   else tracker.PassDraw = $"tirage=H propre={hit.Stack(0x38) & 0xFFFF} erreur={(int)hit.Eax} marge={hit.Stack(0)}"; },
                          () => stop.IsCancellationRequested); }
                catch (ToolException e) { Console.Error.WriteLine(e.Message); }
            }) { IsBackground = true };
            debugger.Start();
        }
        try
        {
            if (text)
            {
                while (!game.HasExited && (seconds == 0 || clock.Elapsed.TotalSeconds < seconds))
                {
                    tracker.Update(game, clock.ElapsedMilliseconds);
                    Thread.Sleep(every);
                }
                return 0;
            }
            Application.EnableVisualStyles();
            Application.Run(new HudForm(game, tracker, clock, every, seconds, guide, guideRun, guideCross, guideSteer, guideCrossRun, guidePass, guideLofted, guidePassTypes,
                guideAgility ? new AgilityTrial(PatchSet.Load(null), Record, trial) : null, guideShotTypes, guideDefend ? "defend" : guideSlide ? "slide" : guideSubs ? "subs" : guideHeaders ? "headers" : guideStepOver ? "stepover" : guideStepOverRs ? "stepoverrs" : setPiece));
            return 0;
        }
        finally { stop.Cancel(); debugger?.Join(); }   // the debugger must detach cleanly, or the game crashes on the leftover breakpoint
    }
}

/// <summary>One kick being measured: the state change that starts it, then the ball's launch over the next 500 ms.</summary>
sealed class PendingKick
{
    public long StartMs; public int Player, State, Receiver, Genre, Gauge;
    public uint Buttons, Pressed;
    public float TargetX, TargetZ, StartBallX, StartBallZ, EndBallX, EndBallZ;
    public int PeakSpeed, VzAtPeak, Run;
    public float VzFloatAtPeak;
}

/// <summary>Reads the match state each tick and turns it into live lines and a kick history.</summary>
sealed class HudTracker
{
    public const uint PadMemory = 0x3BCEE40;           // pressed at +0, held at +8, 24 bytes per controller (see the vault, Passes)
    public const uint PlacementWords = 0x3BCDCA0;      // runner ids, defensive-line word at +0xE (int16 per side)
    public const uint OffsideLines = 0x3BE0A10;        // one float per side
    public const uint AttackLevels = 0x3BE0A6E;        // one byte per side
    const int KickWindowMs = 500, HistoryMs = 400;

    public readonly byte[] Data = new byte[PlayerCount * PlayerSize];
    public readonly byte[] Ball = new byte[0x80];
    public readonly byte[] Pad = new byte[56];
    public readonly byte[] Words = new byte[0x20];
    public readonly byte[] Offside = new byte[8];
    public readonly byte[] Attack = new byte[2];
    public readonly byte[] OtherSideHasBall = new byte[2];   // 0x3BE09E7 + team: 0 = that team has the ball
    public byte Carrier, Restart;
    public bool Ok, BallOk;
    public long Ms;
    public readonly List<string> Kicks = [];
    public event Action<string>? KickLogged;
    /// <summary>Each foul (#87): score, card decided, card really shown (needs the patch force-foul-score); and the match's referee, read every 2 s.</summary>
    public readonly FoulWatcher Fouls = new();
    public string Referee = ""; long refereeAt;

    readonly Queue<(long Ms, uint Buttons, int Receiver, int Gauge, int Genre, uint Pressed)>[] history =
        Enumerable.Range(0, PlayerCount).Select(_ => new Queue<(long, uint, int, int, int, uint)>()).ToArray();
    readonly byte[] lastState = new byte[PlayerCount];
    readonly long[] lastCarried = Enumerable.Repeat(long.MinValue / 2, PlayerCount).ToArray();   // only a player who just had the ball kicks it
    readonly List<PendingKick> pending = [];

    public int Int(int id, int offset) => BitConverter.ToInt32(Data, (id - 1) * PlayerSize + offset);
    public float Float(int id, int offset) => BitConverter.ToSingle(Data, (id - 1) * PlayerSize + offset);
    public byte Byte(int id, int offset) => Data[(id - 1) * PlayerSize + offset];
    public int BallSpeed => BitConverter.ToInt32(Ball, BallSpeed0);
    const int BallSpeed0 = GameLayout.BallSpeed;
    public float BallX => BitConverter.ToSingle(Ball, 0x10);
    public float BallH => BitConverter.ToSingle(Ball, 0x14);
    public float BallZ => BitConverter.ToSingle(Ball, 0x18);
    public int BallVzInt => BitConverter.ToInt32(Ball, 0x30);
    public float BallVzFloat => BitConverter.ToSingle(Ball, 0x30);

    /// <summary>Unit direction the ball is moving in (from its position change between two reads; no angle convention needed); held while it moves.</summary>
    public float DirX, DirZ;
    float prevBallX, prevBallZ;

    /// <summary>The raw pad structures (decompiled 0x8B7D10): per pad 0x58 bytes, a button word (0 = pressed) then 4 raw axes (0x80 = centre).</summary>
    public const uint RawPad = 0x3A5C390; const int RawSize = 0x58;
    public readonly byte[] Raw = new byte[RawSize * 2];
    readonly byte[] loggedRaw = new byte[RawSize * 2];
    public string Label = "";
    public event Action<string>? PadLogged;

    /// <summary>The game's own stick tables (written by 0x4B2300): per pad 4 bytes, angle word, amplitude 0-8, direction bits. Left at 0x1016680, right at 0x10165A0.</summary>
    public readonly byte[] LeftTable = new byte[8], RightTable = new byte[8];

    /// <summary>Both sticks' angle and amplitude from the tables, and the orientation words of the carrier (+0x26, +0x28, +0x42).</summary>
    public string StickText(int pad)
    {
        var c = Carrier is >= 1 and <= 22 ? Carrier : 0;
        var heading = c == 0 ? "-" : $"{BitConverter.ToUInt16(Data, (c - 1) * PlayerSize + 0x26):X4}/{BitConverter.ToUInt16(Data, (c - 1) * PlayerSize + 0x28):X4}/{BitConverter.ToUInt16(Data, (c - 1) * PlayerSize + 0x42):X4}";
        return $"gauche={BitConverter.ToUInt16(LeftTable, pad * 4):X4}/{LeftTable[pad * 4 + 2]} droit={BitConverter.ToUInt16(RightTable, pad * 4):X4}/{RightTable[pad * 4 + 2]} porteur{c}+26/28/42={heading}";
    }

    public static string RawText(byte[] raw, int pad) =>
        $"manette{pad} boutons={(ushort)~BitConverter.ToUInt16(raw, pad * RawSize):X4} axes={raw[pad * RawSize + 2]:X2} {raw[pad * RawSize + 3]:X2} {raw[pad * RawSize + 4]:X2} {raw[pad * RawSize + 5]:X2}";

    /// <summary>Logs a pad line when a button changes or an axis moves by 8 or more since the last logged line.</summary>
    void LogRaw()
    {
        for (var pad = 0; pad < 2; pad++)
        {
            var o = pad * RawSize;
            var changed = BitConverter.ToUInt16(Raw, o) != BitConverter.ToUInt16(loggedRaw, o);
            for (var a = 2; a < 6; a++) changed |= Math.Abs(Raw[o + a] - loggedRaw[o + a]) >= 8;
            if (!changed) continue;
            Array.Copy(Raw, o, loggedRaw, o, 6);
            PadLogged?.Invoke($"{TimeSpan.FromMilliseconds(Ms):mm\\:ss\\.ff} [{Label}] {RawText(Raw, pad)} {StickText(pad)}");
        }
    }

    /// <summary>
    /// -GuidePass: while a button other than the d-pad, L1 and R1 is down (and 700 ms after), every byte that changes in the passer's record (the
    /// carrier when the window opened) and in pad 0's raw structure, one line per frame, to see what counts the time the pass button is held.
    /// </summary>
    public bool PassLog;
    public event Action<string>? PassLogged;
    readonly byte[] prevCar = new byte[PlayerSize], prevPad = new byte[RawSize];
    int passer;
    long passUntil = -1;

    void LogPass()
    {
        if (!PassLog) return;
        var held = (ushort)~BitConverter.ToUInt16(Raw, 0);
        if ((held & 0xF3FF & ~0xF0) != 0) passUntil = Ms + 700;
        if (Ms > passUntil) { passer = 0; return; }
        var c = passer != 0 ? passer : Carrier is >= 1 and <= 22 ? Carrier : 0;
        if (c == 0) return;
        var car = new byte[PlayerSize];
        Array.Copy(Data, (c - 1) * PlayerSize, car, 0, PlayerSize);
        var changes = new List<string>();
        if (passer == 0)
        {
            passer = c;
            changes.Add($"start boutons={held:X4}");
        }
        else
        {
            for (var i = 0; i < PlayerSize; i++) if (car[i] != prevCar[i]) changes.Add($"+{i:X3}={prevCar[i]:X2}>{car[i]:X2}");
            for (var i = 0; i < RawSize; i++) if (Raw[i] != prevPad[i]) changes.Add($"pad+{i:X2}={prevPad[i]:X2}>{Raw[i]:X2}");
        }
        Array.Copy(car, prevCar, PlayerSize);
        Array.Copy(Raw, prevPad, RawSize);
        if (changes.Count > 0) PassLogged?.Invoke($"{TimeSpan.FromMilliseconds(Ms):mm\\:ss\\.fff} [{Label}] P{c} {string.Join(' ', changes)}");
    }

    /// <summary>-GuideRun: one line every 45 ms about the carrier (state, speed, position), the ball, the left stick and the F1 toggle byte of the patcher's debug build (0xBC3FF0).</summary>
    public bool RunLog;
    public event Action<string>? RunLogged;
    long lastRunMs = -1000;
    readonly byte[] toggle = new byte[1];

    void LogRun()
    {
        if (Ms - lastRunMs < 45) return;
        lastRunMs = Ms;
        var c = Carrier is >= 1 and <= 22 ? Carrier : 0;
        if (c == 0) return;
        if (gameForRun != null) gameForRun.TryRead(0xBC3FF0, toggle);
        // what the dribble state's handler (0x5ADA90) compares to end the dribble (decompiled 2026-11-21): the ball's +0x30 against the float
        // at 0xB8AD5C, and a threshold from the player's stat word (+0x3BCF5CC, bits 2-7) against the ball's +0x7FC; 0x3BE09FC is read first
        var extra = new byte[16]; var stat = new byte[4]; var thr0 = new byte[4]; var input = new byte[4]; var b7fc = new byte[4];
        if (gameForRun != null && ballAddress != 0)
        {
            gameForRun.TryRead(ballAddress + 0x7FC, b7fc); gameForRun.TryRead(0xB8AD5C, thr0); gameForRun.TryRead(0x3BE09FC, input);
            gameForRun.TryRead(0x3BCF5CC + (uint)((Byte(c, Team) * 0x20 + Byte(c, Slot)) * 0x348), stat);
        }
        int s = (BitConverter.ToInt32(stat, 0) >> 2) & 0x3F, thr = (-0x94 - s) * 0x60 / 0xB7;
        var cond = $" vz={BallVzFloat:F0}<={BitConverter.ToSingle(thr0, 0):F0}:{(BallVzFloat <= BitConverter.ToSingle(thr0, 0) ? 1 : 0)} thr={thr}<=b7fc={BitConverter.ToSingle(b7fc, 0):F0}:{(thr <= BitConverter.ToSingle(b7fc, 0) ? 1 : 0)} in09fc={BitConverter.ToInt32(input, 0)}";
        float dx = Float(c, X) - BallX, dz = Float(c, Z) - BallZ;
        RunLogged?.Invoke($"{TimeSpan.FromMilliseconds(Ms):mm\\:ss\\.ff} [{Label}] P{c} etat={Byte(c, State)} vit={Int(c, Speed)} pos=({Float(c, X):F0},{Float(c, Z):F0}) balle=({BallX:F0},{BallZ:F0}) d={MathF.Sqrt(dx * dx + dz * dz):F0} vballe={BallSpeed} " +
                          $"gauche={BitConverter.ToUInt16(LeftTable, 0):X4}/{LeftTable[2]} brut={Raw[4]:X2} {Raw[5]:X2} R1={((~BitConverter.ToUInt16(Raw, 0) & 0x800) != 0 ? 1 : 0)} f1={toggle[0]} b={Int(c, Buttons):X8} t={DateTime.Now:HH:mm:ss.f}{cond}");
    }
    IGameMemory? gameForRun;
    uint ballAddress;

    /// <summary>
    /// -GuideDefend: one line every 45 ms about pad 0's player (+0x47 = 0) when he does not have the ball: state +0x16, pressing sub-mode +0x3A,
    /// speed, facing/move/heading, held and pressed buttons (X held = 0x40000, R2 = 0x200), left stick, the carrier and the distance to him,
    /// and the interception point the pressing state 0x572A90 runs to (ball +0x1454 / +0x145C).
    /// </summary>
    public bool DefendLog;
    public event Action<string>? DefendLogged;
    long lastDefendMs = -1000;

    void LogDefend()
    {
        if (Ms - lastDefendMs < 45) return;
        lastDefendMs = Ms;
        var me = 0;
        for (var id = 1; id <= PlayerCount && me == 0; id++) if (Byte(id, 0x47) == 0) me = id;
        if (me == 0 || me == Carrier) return;
        var c = Carrier is >= 1 and <= 22 ? Carrier : 0;
        var point = new byte[12];
        if (gameForRun != null && ballAddress != 0) gameForRun.TryRead(ballAddress + 0x1454, point);
        float px = BitConverter.ToSingle(point, 0), pz = BitConverter.ToSingle(point, 8);
        float x = Float(me, X), z = Float(me, Z);
        var carrier = c == 0 ? "porteur=-" : $"porteur=P{c} cpos=({Float(c, X):F0},{Float(c, Z):F0}) cvit={Int(c, Speed)} dporteur={MathF.Sqrt((x - Float(c, X)) * (x - Float(c, X)) + (z - Float(c, Z)) * (z - Float(c, Z))):F0}";
        ushort W(int o) => BitConverter.ToUInt16(Data, (me - 1) * PlayerSize + o);
        DefendLogged?.Invoke($"{TimeSpan.FromMilliseconds(Ms):mm\\:ss\\.ff} [{Label}] P{me} etat={Byte(me, State)} sous3A={W(0x3A)} vit={Int(me, Speed)} " +
                             $"26/28/2C={W(Facing):X4}/{W(Move):X4}/{W(Heading):X4} b={Int(me, Buttons):X8} b4={Int(me, 0xB4):X8} " +
                             $"gauche={BitConverter.ToUInt16(LeftTable, 0):X4}/{LeftTable[2]} pos=({x:F0},{z:F0}) {carrier} " +
                             $"point=({px:F0},{pz:F0}) dpoint={MathF.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)):F0} balle=({BallX:F0},{BallZ:F0})");
    }

    /// <summary>
    /// -GuideSlide (issue #41): pad 0's player (+0x47 = 0) in state 13 (sliding tackle, handler 0x5184C0). A DEBUT line at the start (position,
    /// speed, facing +0x26, run +0x28, the carrier and the distance to him, the ball), one line every 30 ms (phase +0x18, speed, animation id,
    /// distance run since the start, ball), and a FIN line with the duration, the distance run, the peak speed and the ball's distance to him.
    /// </summary>
    public bool SlideLog;
    public event Action<string>? SlideLogged;
    long lastSlideMs = -1000, slideStartMs;
    int slideMe, slidePeakSpeed;
    float slideX0, slideZ0, slideMaxDist;

    void LogSlide()
    {
        var me = slideMe;
        for (var id = 1; id <= PlayerCount && me == 0; id++) if (Byte(id, 0x47) == 0) me = id;
        if (me == 0) return;
        bool inSlide = Byte(me, State) == 13;
        if (!inSlide && slideMe == 0) return;
        float x = Float(me, X), z = Float(me, Z);
        ushort W(int o) => BitConverter.ToUInt16(Data, (me - 1) * PlayerSize + o);
        var c = Carrier is >= 1 and <= 22 ? Carrier : 0;
        float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
        var stamp = $"{TimeSpan.FromMilliseconds(Ms):mm\\:ss\\.ff} [{Label}]";
        if (slideMe == 0)
        {
            slideMe = me; slideX0 = x; slideZ0 = z; slideStartMs = Ms; slideMaxDist = 0; slidePeakSpeed = Int(me, Speed); lastSlideMs = Ms;
            var carrier = c == 0 ? "porteur=-" : $"porteur=P{c} cpos=({Float(c, X):F0},{Float(c, Z):F0}) cvit={Int(c, Speed)} dporteur={D(x, z, Float(c, X), Float(c, Z)):F0}";
            SlideLogged?.Invoke($"{stamp} DEBUT P{me} vit={Int(me, Speed)} 26/28={W(Facing):X4}/{W(Move):X4} b={Int(me, Buttons):X8} b4={Int(me, 0xB4):X8} " +
                                $"pos=({x:F0},{z:F0}) {carrier} balle=({BallX:F0},{BallZ:F0}) dballe={D(x, z, BallX, BallZ):F0}");
            return;
        }
        var dist = D(x, z, slideX0, slideZ0);
        if (dist > slideMaxDist) slideMaxDist = dist;
        if (Int(me, Speed) > slidePeakSpeed) slidePeakSpeed = Int(me, Speed);
        if (!inSlide)
        {
            SlideLogged?.Invoke($"{stamp} FIN P{me} duree={Ms - slideStartMs} ms distance={dist:F0} max={slideMaxDist:F0} vitmax={slidePeakSpeed} etat={Byte(me, State)} " +
                                $"pos=({x:F0},{z:F0}) balle=({BallX:F0},{BallZ:F0}) dballe={D(x, z, BallX, BallZ):F0}");
            slideMe = 0;
            return;
        }
        if (Ms - lastSlideMs < 30) return;
        lastSlideMs = Ms;
        var anim = new byte[2];
        gameForRun?.TryRead(BitConverter.ToUInt32(Data, (me - 1) * PlayerSize + 4) + 0x30, anim);
        SlideLogged?.Invoke($"{stamp} fase={W(0x18)} vit={Int(me, Speed)} anim={BitConverter.ToUInt16(anim, 0)} dist={dist:F0} 26/28={W(Facing):X4}/{W(Move):X4} " +
                            $"pos=({x:F0},{z:F0}) balle=({BallX:F0},{BallZ:F0}) dballe={D(x, z, BallX, BallZ):F0}");
    }

    public void Clear() { Kicks.Clear(); lock (Calls) Calls.Clear(); }

    /// <summary>The last calls of the ball kick function 0x478020 (filled by the debugger thread, shown on the Ctrl+K page).</summary>
    public readonly List<string> Calls = [];
    /// <summary>#67: the last ground pass direction draw seen by the debugger, added to the next pass kick line.</summary>
    public volatile string? PassDraw;
    public event Action<string>? CallLogged;

    /// <summary>A marker line in the call list and log (Ctrl+1 to Ctrl+4), to tell which gesture the next calls belong to.</summary>
    public void Mark(string label, long ms)
    {
        var line = $"{TimeSpan.FromMilliseconds(ms):mm\\:ss\\.f} ==== {label} ====";
        lock (Calls) { Calls.Add(line); if (Calls.Count > 14) Calls.RemoveAt(0); }
        CallLogged?.Invoke(line);
    }

    /// <summary>One call of the shot function 0x5B9130, seen at its entry (-GuideShotTypes): <paramref name="esp"/> points at the return address (the call site = the shot type),
    /// then the shooter and the power argument. Logged with the shooter's state, phase +0x18, gauge +0x4D, buttons and right stick.</summary>
    public void AddShot(IGameMemory game, uint esp, long ms)
    {
        var st = game.ReadOrZero(esp, 24);
        uint ret = BitConverter.ToUInt32(st, 0), p = BitConverter.ToUInt32(st, 4);
        var pl = game.ReadOrZero(p, 0x120);
        // #82: the shooter's and the opposing keeper's places and the left stick of the shooter's pad (angle, amplitude), to compare with the direction the ball leaves in
        var sx = BitConverter.ToSingle(pl, 0xE0); var sz = BitConverter.ToSingle(pl, 0xE8);
        string keeper = "gk=-";
        for (var gid = 1; gid <= 22; gid++)
        {
            var k = game.ReadOrZero(0x3BDC980 + (uint)(gid * PlayerSize), 0x100);
            if (k[0x11] != 0) continue;
            keeper = (keeper == "gk=-" ? "gk=" : keeper + ";") + $"({BitConverter.ToSingle(k, 0xE0):F0},{BitConverter.ToSingle(k, 0xE8):F0})";
        }
        int pad = pl[0x47] < 8 ? pl[0x47] : 0;
        var stick = game.ReadOrZero(0x1016680 + (uint)(pad * 4), 4);
        var line = $"{TimeSpan.FromMilliseconds(ms):mm\\:ss\\.f} SHOT P{((long)p - 0x3BDC980) / PlayerSize} etat={pl[State]} ret={ret:X} phase={BitConverter.ToUInt16(pl, 0x18):X} +1A={BitConverter.ToUInt16(pl, 0x1A):X} " +
                   $"anim={AnimText(game, pl)} puiss={BitConverter.ToInt32(st, 8)} jauge={pl[0x4D]} boutons={BitConverter.ToUInt32(pl, 0xB0):X8} droit={BitConverter.ToUInt16(pl, 0xFC):X4}/{pl[0x100]} pos=({sx:F0},{sz:F0}) {keeper} gauche={BitConverter.ToUInt16(stick, 0):X4}/{stick[2]} pad={pad} a3={BitConverter.ToUInt32(st, 12):X} a4={BitConverter.ToInt32(st, 16)} face={BitConverter.ToUInt16(pl, 0x26):X4} cap={BitConverter.ToUInt16(pl, 0x28):X4} vise={BitConverter.ToUInt16(pl, 0x2C):X4} p94={BitConverter.ToInt32(pl, 0x94)} s14={BitConverter.ToInt16(pl, 0x14)} p9C={BitConverter.ToInt32(pl, 0x9C):X} pA0={BitConverter.ToInt32(pl, 0xA0):X} p10C={BitConverter.ToUInt16(pl, 0x10C):X4}";
        lock (Calls) { Calls.Add(line); if (Calls.Count > 14) Calls.RemoveAt(0); }
        CallLogged?.Invoke(line);
        // the shot's own animation may start just after the call: read it again 120 ms and 400 ms later
        var id = ((long)p - 0x3BDC980) / PlayerSize;
        Task.Run(async () => { foreach (var d in new[] { 120, 280 }) { await Task.Delay(d); CallLogged?.Invoke($"SHOT+ P{id} ret={ret:X} anim={AnimText(game, game.ReadOrZero(p, 0x20))}"); } });
    }

    /// <summary>The player's current animation id and frame ([[player+4]+0x30] and +0x34), as "id:frame".</summary>
    static string AnimText(IGameMemory game, byte[] player)
    {
        var reader = BitConverter.ToUInt32(player, 4);
        var a = game.ReadOrZero(reader + 0x30, 8);
        return $"{BitConverter.ToInt32(a, 0) & 0xFFFF}:{BitConverter.ToInt32(a, 4)}";
    }

    /// <summary>-GuideCurl: the ball's effect fields (curl +0x6A, side +0x6C, spin +0x74), read at a kick and again 100 ms later together with the copy the flight code
    /// uses (+0x144C, +0x144E, +0x1440), with the speed (+0x50) and the player's foot byte ([[player+4]+0x2D]).</summary>
    public static bool LogBallEffect;
    void LogEffect(IGameMemory game, uint esp, long ms)
    {
        var st = game.ReadOrZero(esp, 8);
        uint ret = BitConverter.ToUInt32(st, 0), p = BitConverter.ToUInt32(st, 4);
        var foot = game.ReadOrZero(BitConverter.ToUInt32(game.ReadOrZero(p + 4, 4)) + 0x2D, 1)[0];
        string Read()
        {
            var ball = BitConverter.ToUInt32(game.ReadOrZero(0xBCCE94, 4));
            var b = game.ReadOrZero(ball, 0x1460);
            var held = BitConverter.ToUInt32(game.ReadOrZero(p + 0xB0, 4));
            var who = game.ReadOrZero(p + 0x11, 2);
            var courbe = game.ReadOrZero(0x3BCF5BC + (uint)((who[1] * 32 + who[0]) * 0x348), 1)[0] & 0x7F;
            return $"courbe_stat={courbe} R2={((held & 0x200) != 0 ? 1 : 0)} drapeau={game.ReadOrZero(0x3D59F40, 1)[0]} etatballon={b[0x62]} dir={BitConverter.ToUInt16(b, 0x58)} curl={BitConverter.ToUInt16(b, 0x6A)} cote={b[0x6C]} rot={BitConverter.ToInt32(b, 0x74)} vit={BitConverter.ToInt32(b, 0x50)} | vol: curl={BitConverter.ToUInt16(b, 0x144C)} cote={b[0x144E]} rot={BitConverter.ToInt32(b, 0x1440)} vit={BitConverter.ToInt32(b, 0x1444)}";
        }
        var id = ((long)p - 0x3BDC980) / PlayerSize;
        var line = $"{TimeSpan.FromMilliseconds(ms):mm\\:ss\\.f} FX P{id} ret={ret:X} pied={foot} {Read()}";
        lock (Calls) { Calls.Add(line); if (Calls.Count > 14) Calls.RemoveAt(0); }
        CallLogged?.Invoke(line);
        Task.Run(async () => { await Task.Delay(100); CallLogged?.Invoke($"FX+ P{id} ret={ret:X} pied={foot} {Read()}"); await Task.Delay(400); CallLogged?.Invoke($"FX++ P{id} ret={ret:X} {Read()}"); });
    }

    /// <summary>One call of the kick function, seen at its entry: <paramref name="esp"/> points at the return address, then the player and the arguments.</summary>
    public void AddCall(IGameMemory game, uint esp, long ms)
    {
        if (LogBallEffect) LogEffect(game, esp, ms);
        var st = game.ReadOrZero(esp, 64);
        uint ret = BitConverter.ToUInt32(st, 0), p = BitConverter.ToUInt32(st, 4);
        var pl = game.ReadOrZero(p, 0x20);
        int Arg(int i) => BitConverter.ToInt32(st, 8 + 4 * i);
        var callers = new List<string>();
        for (var i = 2; i < 16 && callers.Count < 2; i++) { var v = BitConverter.ToUInt32(st, 4 * i); if (v is > 0x401000 and < 0x8C0000) callers.Add($"{v:X}"); }
        var buttons = BitConverter.ToUInt32(game.ReadOrZero(p + 0xB0, 4), 0);
        var pad = game.ReadOrZero(PadMemory, 16);   // pad 1: pressed at +0, held at +8
        var line = $"{TimeSpan.FromMilliseconds(ms):mm\\:ss\\.f} P{((long)p - 0x3BDC980) / PlayerSize} etat={pl[State]} ret={ret:X} par={string.Join(",", callers)} " +
                   $"dir={Arg(0)} vit={Arg(1)} haut={Arg(2)} drap={Arg(3)} boutons={buttons:X8} manette={BitConverter.ToUInt32(pad, 8):X8}/{BitConverter.ToUInt32(pad, 0):X8}";
        if (ret != 0x478230 && ret != 0x5BBC9F) { line += " " + PassAim(game, p) + (PassDraw is { } d ? " " + d : ""); PassDraw = null; }   // #67: a pass, keep what it aimed at and who kicked it
        var passKind = game.ReadOrZero(p + 0x4C, 1)[0];
        var loftedThrough = ((ret & 0xFFFF) == 0x2D7E || ret == 0x5A6386) && passKind is 3 or 7;   // L1 + triangle: the ground pass code 0x5A2A50 (via the physics mod's call, or the game's own at 0x5A6381 without it), kind 3 or 7
        if (ret is 0x56A585 or 0x587C90 || loftedThrough)   // #67: a lofted pass, a lofted through ball or a cross (or a set piece): follow the ball to where it comes down
        {
            int ix = BitConverter.ToInt32(game.ReadOrZero(p + 0x9C, 4)), iz = BitConverter.ToInt32(game.ReadOrZero(p + 0xA0, 4));
            var who = game.ReadOrZero(p + 0x11, 2);
            var stats = game.ReadOrZero(0x3BCF5A8 + (uint)((who[1] * 32 + who[0]) * 0x348), 0x14);
            var b = GameLayout.Ball(game);
            var rb = game.ReadOrZero(p + 0x48, 1)[0];
            var held = BitConverter.ToUInt32(game.ReadOrZero(p + 0xB0, 4));
            lock (flights) flights.Add(new Flight(ms, (int)(((long)p - 0x3BDC980) / PlayerSize), pl[State], ret == 0x587C90 ? "centre" : loftedThrough ? "profondeur_lobee" : "hauteur",
                stats[0xE] & 0x7F, stats[0x13] & 0x7F, b.X, b.Z, ix, iz) { Receiver = rb is >= 1 and <= 22 ? rb : 0, L1 = (held & 0x400) != 0 });
        }
        lock (Calls) { Calls.Add(line); if (Calls.Count > 14) Calls.RemoveAt(0); }
        CallLogged?.Invoke(line);
    }

    /// <summary>Issue #67: at a pass kick, the passer, the ball, the receiver (+0x48) and the aimed point (+0x9C/+0xA0), with the passer's
    /// pass stats (short accuracy +0xC, short speed +0xD, long accuracy +0xE, long speed +0xF) and the angles (16-bit) to the receiver and the point.</summary>
    static string PassAim(IGameMemory game, uint p)
    {
        var pl = game.ReadOrZero(p, PlayerSize);
        float F(byte[] b, int o) => BitConverter.ToSingle(b, o);
        float px = F(pl, X), pz = F(pl, Z), tx = F(pl, 0x9C), tz = F(pl, 0xA0);
        var ball = GameLayout.Ball(game);
        var stats = game.ReadOrZero(0x3BCF5A8 + (uint)((pl[Team] * 32 + pl[Slot]) * 0x348), 0x10);
        int Ang(float dx, float dz) => (int)Math.Round(Math.Atan2(dz, dx) * 32768 / Math.PI) & 0xFFFF;
        int r = pl[0x48];
        var s = $"| aim t{pl[Team]}s{pl[Slot]} cp={stats[0xC] & 0x7F}/{stats[0xD] & 0x7F} lp={stats[0xE] & 0x7F}/{stats[0xF] & 0x7F} " +
                $"joueur=({px:F0},{pz:F0}) balle=({ball.X:F0},{ball.Z:F0}) point=({tx:F0},{tz:F0}) a_point={Ang(tx - ball.X, tz - ball.Z)} " +
                $"face={BitConverter.ToUInt16(pl, Facing)} genre={pl[0x4C]} jauge={pl[0x4D]} rec={r}";
        // the aimed point is two integers (read with FILD by the lofted pass and the cross): the angle to it in the kick's own convention, atan2(-dz, dx)
        int ix = BitConverter.ToInt32(pl, 0x9C), iz = BitConverter.ToInt32(pl, 0xA0);
        s += $" pointi=({ix},{iz}) a_pointi={(int)Math.Round(Math.Atan2(-(iz - ball.Z), ix - ball.X) * 32768 / Math.PI) & 0xFFFF}";
        if (r is >= 1 and <= 22)
        {
            var q = game.ReadOrZero(GameLayout.Player(r), PlayerSize);
            float qx = F(q, X), qz = F(q, Z);
            s += $" recpos=({qx:F0},{qz:F0}) a_rec={Ang(qx - ball.X, qz - ball.Z)} recmove={BitConverter.ToUInt16(q, Move)} recvit={BitConverter.ToInt32(q, Speed)}";
        }
        return s;
    }

    /// <summary>#67: a lofted pass or a cross on its way: kicker, state, his long pass (+0xE) and free kick (+0x13) accuracy, ball start, aimed point.</summary>
    sealed record Flight(long Ms, int Player, int State, string Kind, int LongPass, int FreeKick, float X0, float Z0, int Ax, int Az) { public bool Up, L1; public int Receiver; }
    readonly List<Flight> flights = [];

    /// <summary>Each tick: a flight ends at the first bounce (the ball back near the ground after it went up) or at the first touch by a player, at most 5 s after the kick.
    /// The line gives the landing point, its distance to the aimed point, and that miss split along the kick (long +) and across it (left +).</summary>
    /// <summary>At the landing: the receiver the game chose and his distance to the ball, and the nearest keeper (slot 0 of either team) with his distance.</summary>
    string Around(Flight f)
    {
        float D(int id) { float dx = Float(id, X) - BallX, dz = Float(id, Z) - BallZ; return MathF.Sqrt(dx * dx + dz * dz); }
        var s = f.Receiver != 0 ? $" receveur=P{f.Receiver} d_receveur={D(f.Receiver):F0}" : " receveur=aucun";
        var keeper = Enumerable.Range(1, PlayerCount).Where(id => Byte(id, Slot) == 0 && Byte(id, Team) != Byte(f.Player, Team)).Select(id => (id, d: D(id))).OrderBy(k => k.d).FirstOrDefault();
        return keeper.id != 0 ? s + $" gardien=P{keeper.id} d_gardien={keeper.d:F0}" : s;
    }

    void TrackFlights()
    {
        Flight[] now; lock (flights) now = [.. flights];
        foreach (var f in now)
        {
            var y = BitConverter.ToSingle(Ball, 0x14);   // height grows downwards: about -23 on the ground
            if (y < -300) f.Up = true;
            var touched = Ms - f.Ms > 250 && Carrier is >= 1 and <= 22;
            var landed = f.Up && y > -80;
            if (!touched && !landed && Ms - f.Ms < 5000) continue;
            lock (flights) flights.Remove(f);
            float ux = f.Ax - f.X0, uz = f.Az - f.Z0, len = MathF.Max(1, MathF.Sqrt(ux * ux + uz * uz)); ux /= len; uz /= len;
            float ex = BallX - f.Ax, ez = BallZ - f.Az;
            KickLogged?.Invoke($"chute {TimeSpan.FromMilliseconds(f.Ms):mm\\:ss\\.f} P{f.Player} {f.Kind} etat={f.State} lp={f.LongPass} cf={f.FreeKick} vise=({f.Ax},{f.Az}) " +
                $"dist={len:F0} chute=({BallX:F0},{BallZ:F0}) par={(touched ? $"touche P{Carrier}" : landed ? "rebond" : "temps")} apres={Ms - f.Ms} ms " +
                $"rate={MathF.Sqrt(ex * ex + ez * ez):F0} long={ex * ux + ez * uz:F0} lateral={ex * -uz + ez * ux:F0}{(f.L1 ? " L1" : "")}{Around(f)}");
        }
    }

    /// <summary>-GuideStepOver: one line each time the carrier's animation id changes (id, state +0x16, facing +0x26, run +0x28), to see which moves the pad commands start.</summary>
    public static bool AnimLog;
    public event Action<string>? AnimLogged;
    int loggedAnimCarrier, loggedAnim = -1;
    void LogCarrierAnim(IGameMemory game)
    {
        if (Carrier is < 1 or > 22) return;
        var o = (Carrier - 1) * PlayerSize;
        var a = game.ReadOrZero(BitConverter.ToUInt32(Data, o + 4) + 0x30, 2);
        int id = BitConverter.ToUInt16(a, 0);
        if (id == loggedAnim && Carrier == loggedAnimCarrier) return;
        loggedAnim = id; loggedAnimCarrier = Carrier;
        AnimLogged?.Invoke($"{TimeSpan.FromMilliseconds(Ms):mm\\:ss\\.ff} [{Label}] P{Carrier} anim={id} etat={Data[o + 0x16]} face={BitConverter.ToUInt16(Data, o + 0x26):X4} cap={BitConverter.ToUInt16(Data, o + 0x28):X4}");
    }

    public void Update(IGameMemory game, long ms)
    {
        Ms = ms;
        Ok = game.TryRead(GameLayout.Players, Data);
        if (!Ok) return;
        var one = new byte[1];
        if (game.TryRead(GameLayout.Carrier, one)) Carrier = one[0];
        if (game.TryRead(RestartState, one)) Restart = one[0];
        game.TryRead(PadMemory, Pad);
        game.TryRead(0x1016680, LeftTable); game.TryRead(0x10165A0, RightTable);
        if (game.TryRead(RawPad, Raw)) { LogRaw(); LogPass(); }
        game.TryRead(PlacementWords, Words);
        game.TryRead(OffsideLines, Offside);
        game.TryRead(AttackLevels, Attack);
        game.TryRead(0x3BE09E7, OtherSideHasBall);
        var bp = BallAddress(game);
        ballAddress = bp;
        BallOk = bp != 0 && game.TryRead(bp, Ball);
        if (!BallOk) Array.Clear(Ball);
        else
        {
            float dx = BallX - prevBallX, dz = BallZ - prevBallZ, len = MathF.Sqrt(dx * dx + dz * dz);
            if (len > 30 && len < 5000) { DirX = dx / len; DirZ = dz / len; }
            prevBallX = BallX; prevBallZ = BallZ;
        }
        Track(); TrackFlights();
        if (RunLog) { gameForRun = game; LogRun(); }
        if (DefendLog) { gameForRun = game; LogDefend(); }
        if (SlideLog) { gameForRun = game; LogSlide(); }
        if (AnimLog) LogCarrierAnim(game);
        Fouls.Update(game, ms, Data);
        if (refereeAt <= ms) { Referee = FoulWatcher.Referee(game); refereeAt = ms + 2000; }
    }

    void Track()
    {
        for (var id = 1; id <= PlayerCount; id++)
        {
            var h = history[id - 1];
            var receiver = Byte(id, 0x48);
            h.Enqueue((Ms, (uint)Int(id, Buttons), receiver is >= 1 and <= 22 ? receiver : 0, Byte(id, 0x4D), Byte(id, 0x4C), (uint)Int(id, 0xB4)));
            while (h.Count > 0 && Ms - h.Peek().Ms > HistoryMs) h.Dequeue();
            var state = Byte(id, State);
            if (Carrier == id) lastCarried[id - 1] = Ms;
            if (state != lastState[id - 1] && IsKickState(state) && Ms - lastCarried[id - 1] <= 500 && !pending.Any(p => p.Player == id))
            {
                var p = new PendingKick { StartMs = Ms, Player = id, State = state, Run = Int(id, Speed), StartBallX = BallX, StartBallZ = BallZ };
                foreach (var e in h) { p.Buttons |= e.Buttons; p.Pressed |= e.Pressed; p.Gauge = Math.Max(p.Gauge, e.Gauge); if (e.Receiver != 0) { p.Receiver = e.Receiver; p.Genre = e.Genre; } }
                pending.Add(p);
            }
            lastState[id - 1] = state;
        }
        for (var i = pending.Count - 1; i >= 0; i--)
        {
            var p = pending[i];
            if (BallSpeed > p.PeakSpeed) { p.PeakSpeed = BallSpeed; p.VzAtPeak = BallVzInt; p.VzFloatAtPeak = BallVzFloat; }
            var r = Byte(p.Player, 0x48);
            if (r is >= 1 and <= 22) p.Receiver = r;
            p.Gauge = Math.Max(p.Gauge, Byte(p.Player, 0x4D));
            p.TargetX = Float(p.Player, 0x9C); p.TargetZ = Float(p.Player, 0xA0);
            if (Ms - p.StartMs < KickWindowMs) continue;
            pending.RemoveAt(i);
            p.EndBallX = BallX; p.EndBallZ = BallZ;
            var line = Describe(p);
            Kicks.Add(line);
            if (Kicks.Count > 12) Kicks.RemoveAt(0);
            KickLogged?.Invoke(line);
        }
    }

    static bool IsKickState(byte s) => s is 4 or 5 or 6 or 8 or 9 or 27 or 30 or 34 or 44 or 48;

    public static string KickKind(int state, uint buttons, int receiver, bool towardGoal = false)
    {
        var kind = state switch
        {
            4 => "tir",
            5 => towardGoal ? "tir en course" : "passe courte",
            6 => "passe en profondeur",
            8 => "passe en hauteur",
            9 => "centre",
            27 => "passe au sol",
            30 or 34 => "tete",
            44 or 48 => "coup de pied arrete",
            _ => $"etat {state}",
        };
        if ((buttons & 0x01000C00) == 0x01000C00) kind += " +L1+R1";
        else if ((buttons & 0x400) != 0) kind += " +L1";
        return kind;
    }

    string Describe(PendingKick p)
    {
        var who = $"P{p.Player}(t{Byte(p.Player, Team)}s{Byte(p.Player, Slot)})";
        // The caller of the kick function (measured 2026-11-20 with calls 0x478020) says the gesture: 0x5BBC9F is a shot (state 4), 0x71042D7E a short or
        // through pass (state 5 / 6), 0x56A585 a lofted pass (8), 0x587C90 a cross (9), 0x562A70 a header (34). State 5 with the shot button (0x8000) is a shot on the run.
        var goal = (p.Buttons | p.Pressed) is var b && p.State == 5 && (b & 0x8000) != 0 && (b & 0x4000) == 0;
        var receiver = p.Receiver != 0 && p.State != 4 && !goal ? $" -> P{p.Receiver}" : "";
        return $"{TimeSpan.FromMilliseconds(p.StartMs):mm\\:ss\\.f} {who} {KickKind(p.State, p.Buttons, p.Receiver, goal)}{receiver} | state={p.State} " +
               $"buttons={p.Buttons:X8} pressed={p.Pressed:X8} run={p.Run} gauge={p.Gauge} genre={p.Genre} target=({p.TargetX:F0},{p.TargetZ:F0}) " +
               $"ball speed={p.PeakSpeed} vz={p.VzFloatAtPeak:F0} from ({p.StartBallX:F0},{p.StartBallZ:F0})";
    }

    public static string ModeName(int m) => m switch
    {
        1 or 2 or 3 => "arret", 7 => "general", 8 => "attaque", 9 => "dedoubl.1", 0xA => "dedoubl.2", 0xB => "dedoubl.3",
        0xF => "COURSE", 0x1D => "couloirs", 0x24 => "defense", 0x25 => "gardien", 0x27 => "marquage", 0x35 => "couverture", _ => $"0x{m:X}",
    };

    public static string PadNames(uint v)
    {
        var s = new StringBuilder();
        void Bit(uint mask, string name) { if ((v & mask) == mask) s.Append(name).Append(' '); }
        Bit(0x4000, "PASSE"); Bit(0x400, "L1"); Bit(0x800, "R*"); Bit(0x80, "D"); Bit(0x20, "G"); Bit(0x10, "-z"); Bit(0x40, "+z");
        return s.ToString().TrimEnd();
    }

    public static bool IsShotLine(string kick) => kick.Contains(") tir") || kick.Contains(") tete") || kick.Contains(") coup de pied");

    /// <summary>The kicks of the page: shots (shot, header, set piece) or passes (pass, cross); all of them on the other pages.</summary>
    public IEnumerable<string> KicksFor(HudPage page) => page switch
    {
        HudPage.Shots => Kicks.Where(IsShotLine),
        HudPage.Passes => Kicks.Where(k => !IsShotLine(k)),
        _ => Kicks,
    };

    /// <summary>
    /// The BoxRush option's conditions, read the way its cave reads them: in play, the team has the ball, the ball more than 4480 into the half the
    /// team attacks and wider than 5161. Then the players it moves (role 0x18 and up, placing themselves, not the runner), with a * on those whose
    /// target is at a post now (z = ±1000), and the team's attack level (below 2: cut, as box-rush-level does). Null when no team qualifies.
    /// </summary>
    /// <summary>The lowest attack level (0x3BE0A6E + team, 0 defensive to 4 offensive) at which the box-rush-level prototype acts.</summary>
    const int BoxRushMinLevel = 2;

    string? BoxRushLine()
    {
        if (Restart != 0 || !BallOk) return null;
        for (int team = 0; team < 2; team++)
        {
            if (OtherSideHasBall[team] != 0) continue;
            var mates = Enumerable.Range(1, PlayerCount).Where(i => Byte(i, 0x12) == team).ToList();
            if (mates.Count == 0) continue;
            int dir = BitConverter.ToInt16(Data, (mates[0] - 1) * PlayerSize + 0x14);
            if (BallX * dir <= 4480 || Math.Abs(BallZ) <= 5161) continue;
            var movers = mates.Where(i => Byte(i, 0x10) >= 0x18 && Byte(i, State) == 7 && Byte(i, PlacementMode) != 0xF)
                .Select(i => $"P{i}{(Math.Abs(Math.Abs(Float(i, 0x70)) - 1000) < 1 ? "*" : "")}");
            if (Attack[team] < BoxRushMinLevel) return $"SURFACE equipe {team} : coupee (strategie {Attack[team]})";
            return $"SURFACE equipe {team} (strategie {Attack[team]}) : {string.Join(" ", movers)}  (* = cible au poteau)";
        }
        return null;
    }

    /// <summary>The text of the live panel for a page (the kicks follow it).</summary>
    public List<string> LiveLines(HudPage page)
    {
        var l = new List<string>();
        if (!Ok) { l.Add("pas de match (memoire illisible)"); return l; }
        var c = Carrier is >= 1 and <= 22 ? Carrier : 0;
        var hp = BitConverter.ToUInt32(Pad, 8); var pp = BitConverter.ToUInt32(Pad, 0);
        var state = $"arret={Restart}  porteur={(c == 0 ? "-" : $"P{c}")}  etat={(c == 0 ? "-" : Byte(c, State).ToString())}  mode={(c == 0 ? "-" : ModeName(Byte(c, PlacementMode)))}";
        var ball = $"balle x={BallX:F0} z={BallZ:F0} h={-BallH:F0}  vit={BallSpeed}  vz={BallVzFloat:F0}";
        var pad = $"manette1 tenu={hp:X8} {PadNames(hp)}  appui={pp:X8}";
        var carrier = c == 0 ? null : $"porteur: jauge+4D={Byte(c, 0x4D)} recev+48={Byte(c, 0x48):X2} genre+4C={Byte(c, 0x4C)} boutons={Int(c, Buttons):X8} {PadNames((uint)Int(c, Buttons))}";
        var lines = $"ligne def mot  camp0={BitConverter.ToInt16(Words, 0xE)} camp1={BitConverter.ToInt16(Words, 0x10)}  hors-jeu {BitConverter.ToSingle(Offside, 0):F0} / {BitConverter.ToSingle(Offside, 4):F0}  attaque {Attack[0]}/{Attack[1]}";
        var runners = Enumerable.Range(1, PlayerCount).Where(i => Byte(i, PlacementMode) is 0xF or 9 or 0xA or 0xB)
            .Select(i => $"P{i}:{ModeName(Byte(i, PlacementMode))}");
        var runnerLine = "coureurs: " + (string.Join(" ", runners) is { Length: > 0 } r ? r : "-");
        switch (page)
        {
            case HudPage.Shots:
                l.Add("TIRS  " + (c == 0 ? "porteur -" : $"porteur P{c}  jauge={Byte(c, 0x4D)}/128  boutons={Int(c, Buttons):X8} {PadNames((uint)Int(c, Buttons))}"));
                l.Add($"balle vit={BallSpeed}  vz={BallVzFloat:F0}  h={-BallH:F0}");
                break;
            case HudPage.Passes:
                l.Add("PASSES  " + (c == 0 ? "porteur -" : $"porteur P{c}  etat={Byte(c, State)}  jauge={Byte(c, 0x4D)}/128  receveur={Byte(c, 0x48):X2}  genre={Byte(c, 0x4C)}"));
                l.Add(pad);
                l.Add($"balle vit={BallSpeed}  vz={BallVzFloat:F0}  h={-BallH:F0}");
                break;
            case HudPage.Calls:
                l.Add("APPELS de la frappe 0x478020  (lancer hud -Calls)");
                l.Add(pad);
                if (carrier != null) l.Add(carrier);
                break;
            case HudPage.Lines:
                l.Add("LIGNES / PLACEMENT"); l.Add(lines); l.Add(runnerLine);
                break;
            case HudPage.Ball:
                l.Add(state); l.Add(ball); l.Add(pad);
                if (carrier != null) l.Add(carrier);
                break;
            default:
                l.Add(state); l.Add(ball); l.Add(pad);
                if (carrier != null) l.Add(carrier);
                l.Add(lines); l.Add(runnerLine);
                break;
        }
        var up = Enumerable.Range(1, PlayerCount).Where(i => Byte(i, PlacementMode) == 0xF).Select(i => $"P{i} (camp {(i <= 11 ? 0 : 1)})").ToList();
        if (up.Count > 0) l.Insert(0, "MONTE : " + string.Join("  ", up));
        if (BoxRushLine() is { } rush) l.Insert(0, rush);
   // the forward runner (placement mode 0x0F), drawn in magenta by the overlay
        return l;
    }
}

/// <summary>What the overlay shows (Ctrl+S, Ctrl+P, Ctrl+L, Ctrl+B, Ctrl+A).</summary>
enum HudPage { All, Shots, Passes, Lines, Ball, Calls }
/// <summary>The overlay window: a transparent-to-clicks topmost panel placed over the game window.</summary>
sealed class HudForm : Form
{
    /// <summary>Where the overlay goes instead of over the game window: screen coordinates (-At), or just right of the game window (-Beside); size (-Size).</summary>
    public static Point? At; public static bool Beside, BoxRushOnly; public static Size? OverlaySize;
    const int WsExLayered = 0x80000, WsExTransparent = 0x20, WsExNoActivate = 0x08000000, WsExToolWindow = 0x80;
    const int VkInsert = 0x2D, VkDelete = 0x2E;
    readonly GameProcess game;
    readonly HudTracker tracker;
    readonly System.Diagnostics.Stopwatch clock;
    readonly System.Windows.Forms.Timer timer = new();
    readonly long until;
    readonly Font font = new("Consolas", 9f), small = new("Consolas", 8f);
    bool shown = true, insertWas, deleteWas;
    HudPage page = HudPage.Shots;
    readonly Dictionary<int, bool> keyWas = [];

    // The guided capture (-Guide): what to do with the pad, step by step, with a beep at each change.
    static readonly (string Label, int Seconds)[] StickSteps =
    [
        ("PREPARE-TOI : balle au pied, immobile", 8),
        ("COURS tout droit, stick GAUCHE tenu (une direction)", 8),
        ("en courant: stick DROIT dans la MEME direction (3 fois)", 14),
        ("en courant: stick DROIT dans la direction OPPOSEE (3 fois)", 14),
        ("en courant: stick DROIT sur le COTE (3 fois)", 14),
        ("FINI, merci", 5),
    ];
    // -GuideStepOver: the game's own step-over commands, running and standing, with the carrier's animations logged (anim lines), before a right-stick gesture is added.
    static readonly (string Label, int Seconds)[] StepOverSteps =
    [
        ("PREPARE-TOI : balle au pied, en entrainement", 10),
        ("en COURANT (sans R1) : R2 deux fois vite, 3 fois de suite", 15),
        ("joueur ARRETE : R2 deux fois vite, 3 fois de suite", 15),
        ("en COURANT : stick DROIT deux fois VERS L'ARRIERE, 3 fois", 15),
        ("en COURANT : stick DROIT deux fois VERS L'AVANT, 3 fois", 15),
        ("en COURANT : L1 deux fois vite, 3 fois de suite", 15),
        ("en COURANT : R2 deux fois, stick GAUCHE a 45 deg a GAUCHE", 15),
        ("en COURANT : R2 deux fois, stick GAUCHE a 45 deg a DROITE", 15),
        ("en SPRINT (R1 tenu) : R2 deux fois vite, 3 fois", 15),
        ("FINI, merci", 5),
    ];
    // -GuideStepOverRs: the right-stick gesture prototype (patch stepover-rs): from the front of the player, sweep to a side (step-over) or a full turn (roulette); a forward flick alone pushes the ball on release.
    static readonly (string Label, int Seconds)[] StepOverRsSteps =
    [
        ("PREPARE-TOI : balle au pied, en entrainement", 10),
        ("en COURANT : stick DROIT de l'AVANT vers la GAUCHE, 4 fois", 20),
        ("en COURANT : stick DROIT de l'AVANT vers la DROITE, 4 fois", 20),
        ("joueur ARRETE : stick DROIT de l'AVANT vers un COTE, 4 fois", 20),
        ("en COURANT : stick DROIT vers l'AVANT puis RELACHE (poussee), 4 fois", 20),
        ("en SPRINT (R1 tenu) : stick DROIT de l'AVANT vers un COTE, 4 fois", 20),
        ("en COURANT : stick DROIT, un TOUR COMPLET (roulette), 4 fois", 20),
        ("joueur ARRETE : stick DROIT, un TOUR COMPLET, 4 fois", 20),
        ("LIBRE : joue avec, dribble comme tu veux", 30),
        ("FINI, merci", 5),
    ];
    // -GuideRun (bugs #58 and #59): run with the left stick, let go, again; then the same with R1 (sprint).
    static readonly (string Label, int Seconds)[] RunSteps =
    [
        ("PREPARE-TOI : balle au pied, immobile", 8),
        ("COURS : stick GAUCHE a fond, une direction", 5), ("RELACHE le stick, ne touche plus a rien", 4),
        ("COURS : CROIX a fond, une direction", 5), ("RELACHE la croix, ne touche plus a rien", 4),
        ("COURS : stick GAUCHE a fond, une direction", 5), ("RELACHE le stick, ne touche plus a rien", 4),
        ("COURS : CROIX a fond, une direction", 5), ("RELACHE la croix, ne touche plus a rien", 4),
        ("COURS : stick GAUCHE a fond, une direction", 5), ("RELACHE le stick, ne touche plus a rien", 4),
        ("COURS : CROIX a fond, une direction", 5), ("RELACHE la croix, ne touche plus a rien", 4),
        ("FINI, merci", 5),
    ];
    // -GuideDefend: X held (pressing, state 15) against X + R2, with and without the stick, then the stick alone and R2 alone, twice, in a match against the CPU.
    static readonly (string Label, int Seconds)[] DefendSteps =
    [
        ("PREPARE-TOI : match contre l'ordinateur, l'IA a le ballon, sois pres du porteur", 15),
        ("CROIX tenue, stick LACHE", 12), ("CROIX tenue + stick vers TON BUT", 12),
        ("R2 + CROIX tenus, stick LACHE", 12), ("R2 + CROIX tenus + stick vers TON BUT", 12),
        ("STICK seul : suis le porteur, aucun bouton", 12), ("R2 tenu + STICK : suis le porteur", 12),
        ("CROIX tenue, stick LACHE", 12), ("CROIX tenue + stick vers TON BUT", 12),
        ("R2 + CROIX tenus, stick LACHE", 12), ("R2 + CROIX tenus + stick vers TON BUT", 12),
        ("STICK seul : suis le porteur, aucun bouton", 12), ("R2 tenu + STICK : suis le porteur", 12),
        ("FINI, merci", 5),
    ];
    // -GuideSlide (issue #41): sliding tackles (circle) against the CPU carrier, standing, running, sprinting and from close; the SlideLog sampler logs each one.
    static readonly (string Label, int Seconds)[] SlideSteps =
    [
        ("PREPARE-TOI : match contre l'ordinateur, l'IA a le ballon, sois pres du porteur", 15),
        ("TACLES (rond) A L'ARRET, stick LACHE : un tacle, attends, recommence", 18),
        ("TACLES (rond) en COURSE vers le porteur, sans sprint", 18),
        ("TACLES (rond) en SPRINT (R1 tenu) vers le porteur", 18),
        ("TACLES (rond) de PRES (moins de 2 m du porteur)", 18),
        ("TACLES (rond) A L'ARRET, stick LACHE : un tacle, attends, recommence", 18),
        ("TACLES (rond) en COURSE vers le porteur, sans sprint", 18),
        ("TACLES (rond) en SPRINT (R1 tenu) vers le porteur", 18),
        ("TACLES (rond) de PRES (moins de 2 m du porteur)", 18),
        ("FINI, merci", 5),
    ];
    // -GuideSubs (issue #88): substitutions in a competition match with the memory patch five-subs; SampleSubs logs the limit byte 0x3BE0953
    // and the per-team bytes 0x3BE0A74..0x3BE0A7B (read against the limit by the bench code) whenever they change.
    static readonly (string Label, int Seconds)[] SubsSteps =
    [
        ("Lance un match de LIGUE ou de COUPE (pas un amical), puis regarde la ligne LIMITE", 240),
        ("Fais 3 REMPLACEMENTS dans ton equipe", 150),
        ("Essaie un 4e REMPLACEMENT", 60),
        ("Essaie un 5e REMPLACEMENT", 60),
        ("Essaie un 6e REMPLACEMENT (devrait etre refuse)", 60),
        ("FINI, merci", 5),
    ];
    readonly bool subsProbe;
    // -GuideHeaders (issue #138): a match against the computer with the memory patch header-rise; SampleHeaders logs its counters (0x3D59C00:
    // kicks, headers, headers at goal, capped, ..., +0x28 rise before, +0x2C rise after the cap, in game units, 256 per metre) at each new header.
    static readonly (string Label, int Seconds)[] HeaderSteps =
    [
        ("Match contre l'ordinateur : CENTRES (ROND sur une aile) et TETES au but (CARRE) dans la surface", 600),
        ("Continue : centres, corners, coups francs lobes, et TETES au but", 600),
        ("FINI, merci", 5),
    ];
    readonly bool headersProbe;
    string headersLine = "";
    int headersLast = -1;

    void SampleHeaders()
    {
        var b = game.ReadOrZero(0x3D59C00, 48);
        int I(int k) => BitConverter.ToInt32(b, 4 * k);
        headersLine = $"TETES {I(1)}  au but {I(2)}  montee plafonnee {I(3)}  derniere montee {I(10) / 256.0:0.00} m -> {I(11) / 256.0:0.00} m";
        if (I(1) == headersLast) return;
        headersLast = I(1);
        tracker.Mark($"HEADER tetes={I(1)} au_but={I(2)} plafonnees={I(3)} montee_avant={I(10)} montee_apres={I(11)} | etape: {guideText}", clock.ElapsedMilliseconds);
    }
    string subsLine = "", subsLast = "";

    void SampleSubs()
    {
        var limit = game.ReadOrZero(0x3BE0953, 1)[0];
        var teams = game.ReadOrZero(0x3BE0A74, 8);
        subsLine = $"LIMITE={limit}  0x3BE0A74..7B = {Convert.ToHexString(teams)}";
        if (subsLine == subsLast) return;
        subsLast = subsLine;
        tracker.Mark($"SUBS {subsLine} | etape: {guideText}", clock.ElapsedMilliseconds);
    }

    // -GuidePass (issue #49): ground passes held for set times, to find what the game counts while the pass button is down.
    static readonly (string Label, int Seconds)[] PassSteps =
    [
        ("PREPARE-TOI : balle au pied, immobile", 8),
        ("PASSE COURTE : appui BREF (tap)", 6), ("PASSE COURTE : appui BREF (tap)", 6), ("PASSE COURTE : appui BREF (tap)", 6),
        ("PASSE COURTE : appui MOYEN, 0,5 s", 6), ("PASSE COURTE : appui MOYEN, 0,5 s", 6), ("PASSE COURTE : appui MOYEN, 0,5 s", 6),
        ("PASSE COURTE : appui LONG, 1 s", 7), ("PASSE COURTE : appui LONG, 1 s", 7), ("PASSE COURTE : appui LONG, 1 s", 7),
        ("FINI, merci", 5),
    ];
    // -GuideLofted (issue #67): L1 + triangle at three gauges, standing, running and sprinting, to measure where the ball lands against the aimed point (chute lines, needs -Calls).
    static readonly (string Label, int Seconds)[] LoftedSteps =
    [
        ("PREPARE-TOI : balle au pied, un coequipier devant toi", 10),
        ("L1 + TRIANGLE : appui BREF, a l'ARRET", 12), ("L1 + TRIANGLE : appui BREF, a l'ARRET", 12), ("L1 + TRIANGLE : appui BREF, a l'ARRET", 12),
        ("L1 + TRIANGLE : appui MOYEN (0,5 s), en COURSE", 12), ("L1 + TRIANGLE : appui MOYEN (0,5 s), en COURSE", 12), ("L1 + TRIANGLE : appui MOYEN (0,5 s), en COURSE", 12),
        ("L1 + TRIANGLE : appui LONG (1 s), en SPRINT (R1)", 12), ("L1 + TRIANGLE : appui LONG (1 s), en SPRINT (R1)", 12), ("L1 + TRIANGLE : appui LONG (1 s), en SPRINT (R1)", 12),
        ("FINI, merci", 5),
    ];
    // -GuidePassTypes: every pass gesture of the official guide, to see which state, requested action +0x1A, genre +0x4C and kick return address
    // each one gives (map of the pass types in the vault note Passes; R2 + circle, circle + down, header pass and secret cross not found in the code).
    static readonly (string Label, int Seconds)[] PassTypeSteps =
    [
        ("PREPARE-TOI : entrainement, balle au pied au milieu du terrain, des coequipiers autour", 12),
        ("CROIX : appui BREF, 2 fois", 15),
        ("CROIX : appui LONG (1 s), 2 fois", 15),
        ("L1 tenu + CROIX, 2 fois", 15),
        ("TRIANGLE : appui BREF, 2 fois", 15),
        ("L1 + TRIANGLE, 2 fois", 15),
        ("ROND au milieu du terrain : appui BREF, 2 fois", 15),
        ("ROND au milieu du terrain : appui LONG, 2 fois", 15),
        ("R2 tenu + ROND (passe flottante), 2 fois", 15),
        ("ROND + stick BAS (passe a ras de terre), 2 fois", 15),
        ("STICK DROIT dans une direction puis R3 (passe manuelle), 2 fois", 15),
        ("L1 + STICK DROIT puis R3 (passe longue manuelle), 2 fois", 15),
        ("CROIX juste AVANT de recevoir une passe (sans controle), 2 fois", 20),
        ("Va sur une AILE : ROND (centre), 2 fois", 20),
        ("Pres de la ligne de but adverse, face a elle : stick vers la ligne + CROIX (centre secret), 2 fois", 20),
        ("Ballon en l'AIR qui arrive : CROIX (passe de la tete), si tu y arrives", 20),
        ("FINI, merci", 5),
    ];
    // -GuideShotTypes: every shot gesture of the official guide (vault note Commandes du jeu, "Tirs" and "Mouvements secrets"), to see which call site of the shot function
    // 0x5B9130 (= which shot type) and which state/phase each one gives. Set pieces (free kicks, penalties) are left for a later guide.
    static readonly (string Label, int Seconds)[] ShotTypeSteps =
    [
        ("PREPARE-TOI : entrainement, balle au pied, a 20 m du but adverse, des coequipiers autour", 12),
        ("CARRE : appui BREF, A L'ARRET, 20 m du but, 2 fois", 15),
        ("CARRE : appui LONG (jauge pleine), A L'ARRET, 20 m du but, 2 fois", 15),
        ("CARRE en COURSE, 2 fois", 15),
        ("CARRE en SPRINT (R1 tenu), 2 fois", 15),
        ("CARRE dans la SURFACE (10 m du but), 2 fois", 15),
        ("CARRE de LOIN (30 m et plus), 2 fois", 15),
        ("TIR ENVELOPPE : CARRE + stick, puis R2 PENDANT la jauge, 2 fois", 15),
        ("LOBE 1 : L1 + CARRE, 2 fois", 15),
        ("LOBE 2 : CARRE + stick, puis R1 PENDANT la jauge, 2 fois", 15),
        ("LOB ENVELOPPE : cours PARALLELEMENT au but, L1 tenu + CARRE, 2 fois", 20),
        ("TIR SECRET : un coequipier te passe le ballon, tu es IMMOBILE, CARRE + stick juste avant de le recevoir, 2 fois", 25),
        ("LOB SECRET : a 25-30 m, oriente a 45 degres du but, L1 + CARRE + stick vers le but, jauge pleine, 2 fois", 25),
        ("REPRISE : stick + CARRE juste avant l'arrivee d'un ballon en l'AIR (centre), 2 fois si tu peux", 25),
        ("TETE : CARRE sur un ballon en l'air dans la surface, si tu y arrives", 25),
        ("REPRISE AU SOL : stick + CARRE juste avant l'arrivee d'une passe au sol, sans controle, 2 fois", 25),
        ("FINI, merci", 5),
    ];
    // -GuideFreeKicks / -GuidePenalties / -GuideCorners: the dead-ball shots and kicks of the official guide (vault note Commandes du jeu), one set piece at a time, in the training
    // mode (Entrainement: coups francs, penalties, corners). Same log as -GuideShotTypes (SHOT line per call of 0x5B9130, kick calls with their return address).
    static readonly (string Label, int Seconds)[] FreeKickSteps =
    [
        ("PREPARE-TOI : entrainement, COUPS FRANCS, a 20 m du but", 12),
        ("COUP FRANC : CARRE seul (tir classique), 2 fois", 20),
        ("COUP FRANC : CARRE + stick HAUT (tres puissant), 2 fois", 20),
        ("COUP FRANC : CARRE + stick BAS (tres faible), 2 fois", 20),
        ("COUP FRANC : CARRE puis TRIANGLE pendant la jauge (puissant), 2 fois", 20),
        ("COUP FRANC : CARRE puis CROIX pendant la jauge (faible), 2 fois", 20),
        ("COUP FRANC : CARRE, stick GAUCHE ou DROITE pendant la jauge (brosse), 2 fois", 20),
        ("COUP FRANC : ROND (passe longue, centre), 2 fois", 20),
        ("COUP FRANC : CROIX (passe courte) puis TRIANGLE (balle en profondeur), 1 fois chacun", 20),
        ("COUP FRANC de LOIN (30 m et plus) : CARRE, 2 fois", 20),
        ("FINI, merci", 5),
    ];
    static readonly (string Label, int Seconds)[] PenaltySteps =
    [
        ("PREPARE-TOI : entrainement, PENALTYS", 12),
        ("PENALTY : stick vers le COIN BAS GAUCHE + CARRE, 3 fois", 25),
        ("PENALTY : stick vers le COIN HAUT DROIT + CARRE, 3 fois", 25),
        ("PENALTY : stick vers le CENTRE ou sans stick + CARRE, 3 fois", 25),
        ("PENALTY : CARRE BREF (tir faible), 3 fois", 25),
        ("PENALTY : CARRE LONG (tir fort), 3 fois", 25),
        ("FINI, merci", 5),
    ];
    // -GuideFirstTime: Ghidra read (vault note Tirs, "Types 0x1B et 0x1C"): a shot taken as the pass arrives is type 0x18 after a through ball / one-two (+0x221 & 6), 0x1B after an ordinary pass,
    // and needs an angle between the ball and the shooter. You pass, the receiver is picked up, and you press the shot button just before the ball arrives.
    static readonly (string Label, int Seconds)[] FirstTimeSteps =
    [
        ("PREPARE-TOI : entrainement, joueurs autour, balle au pied a 25 m du but", 12),
        ("PASSE CROIX a un coequipier DEVANT le but, puis CARRE juste AVANT que la balle arrive, 3 fois", 30),
        ("PASSE CROIX a un coequipier sur le COTE (ballon de cote), puis CARRE juste avant l'arrivee, 3 fois", 30),
        ("PASSE CROIX en RETRAIT vers un coequipier qui vient vers toi, puis CARRE juste avant, 3 fois", 30),
        ("PASSE CROIX a un coequipier qui COURT vers le but, puis CARRE juste avant, 3 fois", 30),
        ("PASSE CROIX longue (passe appuyee), puis CARRE juste avant l'arrivee, 3 fois", 30),
        ("PASSE ROND (en hauteur) a un coequipier, puis CARRE juste avant l'arrivee, 3 fois", 30),
        ("PASSE TRIANGLE (en profondeur), puis CARRE juste avant, 3 fois", 30),
        ("UNE-DEUX : L1 + CROIX, puis CARRE a la remise, 3 fois", 30),
        ("FINI, merci", 5),
    ];
    // -GuideSuper: super shots (L1 + R1 + shot) in many situations, to see the type and animation each one gets (prototype super-shot-type10 forces type 0x10 / animation 239).
    static readonly (string Label, int Seconds)[] SuperSteps =
    [
        ("PREPARE-TOI : entrainement, balle au pied a 25 m du but", 10),
        ("SUPER FRAPPE (L1 + R1 + CARRE) a l'ARRET, 3 fois", 25),
        ("SUPER FRAPPE en COURSE (sans R1 d'abord, puis L1 + R1 + CARRE), 3 fois", 25),
        ("SUPER FRAPPE en SPRINT, 3 fois", 25),
        ("SUPER FRAPPE de COTE, dans la SURFACE (10 m), 3 fois", 25),
        ("SUPER FRAPPE de LOIN (30 m et plus), 3 fois", 25),
        ("SUPER FRAPPE avec une JAUGE TRES COURTE (appui bref), 3 fois", 25),
        ("SUPER FRAPPE sur une passe, SANS CONTROLE (L1 + R1 + CARRE juste avant de recevoir), 3 fois", 30),
        ("FINI, merci", 5),
    ];
    // -GuideCurl (issue #90): the curl of two free kicks and two wrapped shots, to read the ball's effect fields at the kick (FX lines)
    static readonly (string Label, int Seconds)[] CurlSteps =
    [
        ("PREPARE-TOI : entrainement, balle au pied a 22 m du but, face au but", 10),
        ("COUP FRANC : CARRE + stick vers la GAUCHE pendant la jauge, 3 fois", 30),
        ("COUP FRANC : CARRE + stick vers la DROITE pendant la jauge, 3 fois", 30),
        ("COUP FRANC : CARRE + stick vers le HAUT ou le BAS pendant la jauge, 2 fois", 25),
        ("FINI, merci", 5),
    ];
    // -GuideGroundCurve (issue #91): ground passes with and without R2, to check the flag of the ground-pass-curve patch and the bend of the ball (FX lines)
    static readonly (string Label, int Seconds)[] GroundCurveSteps =
    [
        ("PREPARE-TOI : balle au pied, un coequipier a 15-20 m devant, un peu sur le cote", 10),
        ("PASSE AU SOL (CROIX) SANS R2, 4 fois", 35),
        ("R2 TENU, puis CROIX : passe au sol courbee, 4 fois", 35),
        ("PASSE EN PROFONDEUR (TRIANGLE) SANS R2, 3 fois", 30),
        ("R2 TENU, puis TRIANGLE, 3 fois", 30),
        ("FINI, merci", 5),
    ];
    // -GuideGroundLift (issue #97): ground passes without and with the ground-pass-lift patch; a script switches the patch on the step labels (SANS LEVEE / AVEC LEVEE) of the log
    static readonly (string Label, int Seconds)[] GroundLiftSteps =
    [
        ("PREPARE-TOI : balle au pied, des coequipiers a 10-25 m", 10),
        ("SANS LEVEE (jeu) : passes au sol (CROIX), 5 fois", 40),
        ("AVEC LEVEE : passes au sol (CROIX), 5 fois", 40),
        ("SANS LEVEE (jeu) : passes appuyees et en profondeur (TRIANGLE)", 40),
        ("AVEC LEVEE : passes appuyees et en profondeur (TRIANGLE)", 40),
        ("FINI, merci", 5),
    ];
    // -GuideFinesse (issue #90): wrapped shots in open play (square + stick, then R2) against a plain shot, to read the ball's effect fields (FX lines)
    static readonly (string Label, int Seconds)[] FinesseSteps =
    [
        ("PREPARE-TOI : entrainement, balle au pied a 20 m du but, un peu sur le cote", 10),
        ("TIR NORMAL (CARRE), 3 fois", 25),
        ("FINESSE : CARRE + stick vers le but, puis R2, 3 fois", 30),
        ("FINESSE : meme chose, mais depuis l'AUTRE cote du terrain, 3 fois", 30),
        ("FINI, merci", 5),
    ];
    // -GuideAim (issue #82): shots aimed with the left stick at a corner of the goal, from several places, to compare the stick's direction with the direction the ball leaves in
    // and with where the keeper stands. Each SHOT line then carries the shooter, the keeper and the left stick.
    static readonly (string Label, int Seconds)[] AimSteps =
    [
        ("PREPARE-TOI : entrainement, balle au pied a 20 m du but, un GARDIEN dans le but", 10),
        ("TIR avec le STICK vers le POTEAU GAUCHE du but, stick tenu jusqu'au tir, 4 fois", 30),
        ("TIR avec le STICK vers le POTEAU DROIT, 4 fois", 30),
        ("TIR avec le STICK au CENTRE du but (droit devant), 4 fois", 30),
        ("TIR de PLUS LOIN (30 m), stick vers un POTEAU, 4 fois", 30),
        ("TIR de PRES (10 m, dans la surface), stick vers un POTEAU, 4 fois", 30),
        ("TIR avec le stick vers le POTEAU le plus ELOIGNE du gardien, 4 fois", 30),
        ("FINI, merci", 5),
    ];
    static readonly (string Label, int Seconds)[] CornerSteps =
    [
        ("PREPARE-TOI : entrainement, CORNERS", 12),
        ("CORNER : ROND (classique), 2 fois", 20),
        ("CORNER : R2 tenu + ROND (flottant), 2 fois", 20),
        ("CORNER : ROND + stick HAUT (mi-hauteur), 2 fois", 20),
        ("CORNER : ROND + stick BAS (ras de terre), 2 fois", 20),
        ("CORNER : ROND, stick GAUCHE ou DROITE pendant la jauge (brosse), 2 fois", 20),
        ("CORNER : CROIX (court), 2 fois", 20),
        ("FINI, merci", 5),
    ];
    readonly bool passTypeProbe;
    int lastPassKey;

    /// <summary>-GuidePassTypes: for the human carrier (pad below 8) and while he keeps state 4, 5, 6, 8, 9 or 27 after the ball left, one line at each change of
    /// state +0x16, phase +0x18, requested action +0x1A, genre +0x4C, receiver +0x48, gauge +0x4D and held buttons +0xB0, with the right stick's state (+0xFC/+0x100).</summary>
    int passTypePlayer;
    string AnimOf(int p)
    {
        var reader = BitConverter.ToUInt32(game.ReadOrZero(GameLayout.Player(p) + 4, 4));
        var a = game.ReadOrZero(reader + 0x30, 8);
        return $"{BitConverter.ToInt32(a, 0) & 0xFFFF}:{BitConverter.ToInt32(a, 4)}";
    }
    void SamplePassTypes()
    {
        var c = tracker.Carrier is >= 1 and <= 22 && tracker.Byte(tracker.Carrier, 0x47) < 8 ? tracker.Carrier : 0;
        if (c != 0) passTypePlayer = c;
        var p = passTypePlayer;
        if (p == 0) return;
        int st = tracker.Byte(p, 0x16);
        if (c == 0 && st is not (4 or 5 or 6 or 8 or 9 or 27 or 30 or 34)) { passTypePlayer = 0; lastPassKey = 0; return; }
        int ph = tracker.Int(p, 0x18) & 0xFFFF, act = tracker.Int(p, 0x1A) & 0xFFFF, genre = tracker.Byte(p, 0x4C), rec = tracker.Byte(p, 0x48), gauge = tracker.Byte(p, 0x4D);
        int held = tracker.Int(p, 0xB0), stick = tracker.Int(p, 0xFC) & 0xFFFF, stickOn = tracker.Byte(p, 0x100);
        var key = HashCode.Combine(st, ph, act, genre, rec, gauge, held, stickOn);
        if (key == lastPassKey) return;
        lastPassKey = key;
        tracker.Mark($"PT P{p} etat={st} phase={ph:X} +1A={act:X} genre={genre} rec={rec:X} jauge={gauge} boutons={held:X8} droit={stick:X4}/{stickOn} anim={AnimOf(p)} +221={tracker.Byte(p, 0x221)}", clock.ElapsedMilliseconds);
    }

    // -GuideCross (issue #56): crosses from the wings at set distances, to read the cross probe's log (ring at 0x3D59E00, count at 0x3D59F08).
    static readonly (string Label, int Seconds)[] CrossSteps =
    [
        ("PREPARE-TOI : balle a l'aile, joueur arrete", 8),
        ("CENTRE 1 : APPUI BREF sur rond", 12), ("CENTRE 2 : APPUI LONG sur rond (1 s, relache apres)", 12),
        ("CENTRE 3 : APPUI BREF sur rond", 12), ("CENTRE 4 : APPUI LONG sur rond (1 s, relache apres)", 12),
        ("CENTRE 5 : APPUI BREF sur rond", 12), ("CENTRE 6 : APPUI LONG sur rond (1 s, relache apres)", 12),
        ("CENTRE 7 : APPUI BREF sur rond", 12), ("CENTRE 8 : APPUI LONG sur rond (1 s, relache apres)", 12),
        ("FINI, merci", 5),
    ];
    // -GuideSteer (issue #56): crosses aimed with the left stick (memory patch cross-steer); each started cross is logged by SampleSteer.
    static readonly (string Label, int Seconds)[] SteerSteps =
    [
        ("PREPARE-TOI : balle a l'aile", 10),
        ("CENTRE 1 : SANS stick, joueur TOURNE vers la surface, appui BREF", 20),
        ("CENTRE 2 : SANS stick, joueur TOURNE vers la surface, appui MOYEN", 20),
        ("CENTRE 3 : SANS stick, joueur FACE a la ligne de fond, appui BREF", 20),
        ("CENTRE 4 : stick PREMIER poteau, appui BREF", 20),
        ("CENTRE 5 : stick SECOND poteau, appui MOYEN", 20),
        ("CENTRE 6 : stick EN RETRAIT, appui BREF", 20),
        ("CENTRE 7 : stick vers une zone VIDE, appui MOYEN", 20),
        ("FINI, merci", 5),
    ];
    readonly bool steerProbe;
    readonly bool[] steerWas = new bool[23];
    readonly List<string> steerLines = [];
    (int Passer, int Receiver, float X, float Z, int Gauge, bool High, long Ms)? steerFlight;

    /// <summary>Logs each cross that starts (a player enters state 9 with a kick phase): passer, stick, receiver, aimed point, and the angle between the stick and the aimed point.</summary>
    void SampleSteer()
    {
        // the fall of the last cross: the ball back near the ground (its height grows downwards, about -23 on the ground) after having been up
        if (steerFlight is { } f)
        {
            if (tracker.BallH < -300) steerFlight = f with { High = true };
            else if (f.High && tracker.BallH > -80)
            {
                float dx = tracker.BallX - f.X, dz = tracker.BallZ - f.Z;
                var miss = f.Receiver is >= 1 and <= 22 ? MathF.Sqrt(MathF.Pow(tracker.BallX - tracker.Float(f.Receiver, 0xE0), 2) + MathF.Pow(tracker.BallZ - tracker.Float(f.Receiver, 0xE8), 2)) : -1;
                var line = $"CHUTE P{f.Passer} jauge={f.Gauge} en ({tracker.BallX:F0},{tracker.BallZ:F0}) distance={MathF.Sqrt(dx * dx + dz * dz):F0} a {miss:F0} de P{f.Receiver} apres {(clock.ElapsedMilliseconds - f.Ms) / 1000.0:F1} s";
                tracker.Mark($"{line} | etape: {guideText}", clock.ElapsedMilliseconds);
                steerLines.Add(line); if (steerLines.Count > 8) steerLines.RemoveAt(0);
                steerFlight = null;
            }
            else if (clock.ElapsedMilliseconds - f.Ms > 6000) steerFlight = null;
        }
        for (var id = 1; id <= 22; id++)
        {
            var on = tracker.Byte(id, 0x16) == 9 && (tracker.Int(id, 0x18) & 0xFFFF) >= 0x10;
            var was = steerWas[id]; steerWas[id] = on;
            if (!on || was) continue;
            int pad = tracker.Byte(id, 0x47), receiver = tracker.Byte(id, 0x48), aim = tracker.Int(id, 0x90) & 0xFFFF;
            var stick = pad < 8 ? game.ReadOrZero((uint)(0x1016680 + pad * 4), 4) : new byte[4];
            // the stick's angle in the pitch frame, as 0x4B2F70 gives it
            var angle = (BitConverter.ToUInt16(stick, 0) + (BitConverter.ToUInt16(game.ReadOrZero(0x3BE091A, 2), 0) == 0 ? 0xC000 : 0)) & 0xFFFF;
            var off = (short)(aim - angle) * 360.0 / 65536;
            var to = receiver is >= 1 and <= 22 ? $"P{receiver} en ({tracker.Float(receiver, 0xE0):F0},{tracker.Float(receiver, 0xE8):F0})" : $"{receiver:X2}";
            var line = $"P{id} manette={pad} de ({tracker.Float(id, 0xE0):F0},{tracker.Float(id, 0xE8):F0}) -> {to} vise=({tracker.Int(id, 0x9C)},{tracker.Int(id, 0xA0)}) " +
                       $"stick={angle:X4} force={stick[2]} bits={stick[3]:X2} angleVise={aim:X4} ecart={off:F0} deg jauge={tracker.Byte(id, 0x4D)} phase={tracker.Int(id, 0x18) & 0xFFFF:X} boutons={tracker.Int(id, 0xB0):X}";
            tracker.Mark($"STEER {line} | etape: {guideText}", clock.ElapsedMilliseconds);
            steerLines.Add(line); if (steerLines.Count > 8) steerLines.RemoveAt(0);
            steerFlight = (id, receiver, tracker.Float(id, 0xE0), tracker.Float(id, 0xE8), tracker.Byte(id, 0x4D), false, clock.ElapsedMilliseconds);
        }
    }

    // -GuideCrossRun (issue #56): held crosses on the run and standing, to see frame by frame (SampleCross) why the hold is sometimes skipped.
    static readonly (string Label, int Seconds)[] CrossRunSteps =
    [
        ("PREPARE-TOI : balle a l aile", 10),
        ("CENTRE 1 : EN COURSE, appui COURT sur rond", 15), ("CENTRE 2 : EN COURSE, appui COURT sur rond", 15), ("CENTRE 3 : EN COURSE, appui COURT sur rond", 15),
        ("CENTRE 4 : EN COURSE, rond TENU jusqu au depart", 15), ("CENTRE 5 : EN COURSE, rond TENU jusqu au depart", 15),
        ("CENTRE 6 : EN SPRINT (R1), appui COURT sur rond", 15), ("CENTRE 7 : EN SPRINT (R1), appui COURT sur rond", 15), ("CENTRE 8 : EN SPRINT (R1), appui MOYEN", 15),
        ("FINI, merci", 5),
    ];
    // -GuideAgility (#73, #74): blind A/B by feel. A and B are "with" and "without" the three patches, in an order drawn at the start
    // and only told at the end (log and last step); the guide applies or reverts them at each step change.
    static readonly (string Label, int Seconds)[] AgilitySteps =
    [
        ("PREPARE-TOI : en match, joueur humain", 10),
        ("ESSAI A : joue, dribble, change de direction, controle", 90), ("ESSAI B : joue, dribble, change de direction, controle", 90),
        ("ESSAI A : joue, dribble, change de direction, controle", 90), ("ESSAI B : joue, dribble, change de direction, controle", 90),
        ("FINI : lequel etait le plus vif, A ou B ?", 30),
    ];
    readonly AgilityTrial? agility;
    string agilityNote = "";
    const uint CrossRing = 0x3D59E00, CrossCount = 0x3D59F08;
    int crossSeen;
    readonly bool crossProbe;
    readonly (string Label, int Seconds)[] steps;
    readonly bool guide;

    int lastCross = -1;

    /// <summary>While the carrier is in state 9: logs each change of the hold gauge (+0x4D), the wait counter (+0x4E) and the phase (+0x18) with the time, to measure how fast the gauge really moves.</summary>
    void SampleCross()
    {
        var c = tracker.Carrier;
        var st = c is >= 1 and <= 22 ? tracker.Byte(c, 0x16) : 0;
        if (st != 8 && st != 9 && (c == 0 || (tracker.Int(c, 0xB0) & 0x2000) == 0)) { lastCross = -1; return; }
        int g = tracker.Byte(c, 0x4D), e = tracker.Byte(c, 0x4E), ph = tracker.Int(c, 0x18) & 0xFFFF, sub = tracker.Int(c, 0x1A) & 0xFFFF, c220 = tracker.Byte(c, 0x220);
        var bar = BitConverter.ToSingle(game.ReadOrZero(0x10104E0, 4), 0); var barFlags = BitConverter.ToInt32(game.ReadOrZero(0x10104DC, 4), 0) & 7;
        var key = HashCode.Combine(st, g, e, ph, sub, c220, bar, barFlags);
        if (key == lastCross) return;
        lastCross = key;
        tracker.Mark($"S9 P{c} vit={tracker.Int(c, 0x1C)} barre={bar * 128:F0}/{barFlags} etat={st} jauge={g} 4E={e} phase={ph:X} +1A={sub:X} +220={c220} boutons={tracker.Int(c, 0xB0):X}", clock.ElapsedMilliseconds);
    }

    /// <summary>Reads the cross probe's ring: each new entry is logged with the guide step, the last ones are shown on the overlay.</summary>
    string[] CrossLines()
    {
        var count = BitConverter.ToInt32(game.ReadOrZero(CrossCount, 4), 0);
        if (count < 0 || count > 100000) return ["sonde centres: compteur illisible"];
        var ring = game.ReadOrZero(CrossRing, 256);
        var lines = new List<string> { $"SONDE CENTRES : {count} centre(s)   (brut du jeu | plafond | stat | stat2 | fatigue)" };
        for (var n = Math.Max(0, count - 8); n < count; n++)
        {
            var o = (n & 15) * 16;
            int raw = BitConverter.ToInt32(ring, o), fat = BitConverter.ToInt32(ring, o + 4), s1 = BitConverter.ToInt32(ring, o + 8), s2 = BitConverter.ToUInt16(ring, o + 12);
            int gauge = ring[o + 14], g4e = ring[o + 15];   // the probe's second version: the player's +0x4D (hold gauge) and +0x4E at the kick
            var cap = (s1 * 5 + 0x1E00) * 4 + (s2 >= 0x5F ? 0x800 : 0) + fat * -0x20;
            var line = $"#{n + 1}  brut {raw}  plafond {cap}  jauge {gauge}  (+4E {g4e})  stat {s1}/{s2}  fatigue {fat}  {(raw > cap ? "-> PLAFONNE" : "-> libre")}";
            lines.Add(line);
            if (n >= crossSeen) tracker.Mark($"CENTRE #{n + 1} {line} | etape: {guideText}", clock.ElapsedMilliseconds);
        }
        crossSeen = Math.Max(crossSeen, count);
        return [.. lines];
    }
    long guideStart = -1;
    int guideStep = -1;
    string guideText = "";

    void Guide()
    {
        if (!guide) return;
        if (guideStart < 0)
        {
            guideText = "Ctrl+G pour COMMENCER le guide";
            if ((GetAsyncKeyState(0x11) & 0x8000) == 0 || (GetAsyncKeyState(0x47) & 0x8000) == 0) return;
            guideStart = clock.ElapsedMilliseconds;
        }
        var t = (clock.ElapsedMilliseconds - guideStart) / 1000.0;
        var step = 0; var begin = 0.0;
        while (step < steps.Length - 1 && t >= begin + steps[step].Seconds) { begin += steps[step].Seconds; step++; }
        var left = Math.Max(0, begin + steps[step].Seconds - t);
        guideText = $"{steps[step].Label}   {left:F0} s{agilityNote}";
        if (step == guideStep) return;
        guideStep = step;
        if (agility != null) agilityNote = agility.Step(game, steps[step].Label, step == steps.Length - 1) is { } told ? $"   ({told})" : "";
        tracker.Label = steps[step].Label;
        tracker.Mark(steps[step].Label, clock.ElapsedMilliseconds);
        Task.Run(() => { try { if (step == steps.Length - 1) { Console.Beep(660, 150); Console.Beep(880, 150); Console.Beep(1100, 300); } else Console.Beep(880 + 120 * step, 250); } catch (Exception) { } });
    }

    public HudForm(GameProcess game, HudTracker tracker, System.Diagnostics.Stopwatch clock, int every, int seconds, bool guide = false, bool runSteps = false, bool crossSteps = false, bool steerSteps = false, bool crossRunSteps = false, bool passSteps = false, bool loftedSteps = false, bool passTypeSteps = false, AgilityTrial? agility = null, bool shotTypeSteps = false, string? setPiece = null)
    {
        this.game = game; this.tracker = tracker; this.clock = clock; this.guide = guide; crossProbe = crossSteps; steerProbe = steerSteps; subsProbe = setPiece == "subs"; headersProbe = setPiece == "headers"; passTypeProbe = passTypeSteps;
        this.agility = agility;
        steps = agility != null ? AgilitySteps : setPiece == "defend" ? DefendSteps : setPiece == "slide" ? SlideSteps : setPiece == "subs" ? SubsSteps : setPiece == "headers" ? HeaderSteps : setPiece == "stepover" ? StepOverSteps : setPiece == "stepoverrs" ? StepOverRsSteps : setPiece == "freekick" ? FreeKickSteps : setPiece == "penalty" ? PenaltySteps : setPiece == "corner" ? CornerSteps : setPiece == "firsttime" ? FirstTimeSteps : setPiece == "super" ? SuperSteps : setPiece == "aim" ? AimSteps : setPiece == "groundcurve" ? GroundCurveSteps : setPiece == "groundlift" ? GroundLiftSteps : setPiece == "curl" ? CurlSteps : setPiece == "finesse" ? FinesseSteps : shotTypeSteps ? ShotTypeSteps : passTypeSteps ? PassTypeSteps : loftedSteps ? LoftedSteps : passSteps ? PassSteps : steerSteps ? SteerSteps : crossRunSteps ? CrossRunSteps : crossSteps ? CrossSteps : runSteps ? RunSteps : StickSteps;
        until = seconds > 0 ? seconds * 1000L : long.MaxValue;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(16, 16, 20); Opacity = 0.86; DoubleBuffered = true;
        Size = OverlaySize ?? new Size(640, 560);
        timer.Interval = Math.Max(5, every);
        timer.Tick += (_, _) => Tick();
        FormClosed += (_, _) => { if (!game.HasExited) agility?.Off(game); };
        timer.Start();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= WsExLayered | WsExTransparent | WsExNoActivate | WsExToolWindow; return cp; }
    }

    void Tick()
    {
        if (game.HasExited || clock.ElapsedMilliseconds > until) { Close(); return; }
        var insert = (GetAsyncKeyState(VkInsert) & 0x8000) != 0;
        if (insert && !insertWas) { shown = !shown; Visible = shown; }
        insertWas = insert;
        var delete = (GetAsyncKeyState(VkDelete) & 0x8000) != 0;
        if (delete && !deleteWas) tracker.Clear();
        deleteWas = delete;
        if ((GetAsyncKeyState(0x11) & 0x8000) != 0)   // Ctrl + S / P / L / B / A picks the page
            foreach (var (key, p) in new[] { (0x53, HudPage.Shots), (0x50, HudPage.Passes), (0x4C, HudPage.Lines), (0x42, HudPage.Ball), (0x41, HudPage.All), (0x4B, HudPage.Calls) })
            {
                var down = (GetAsyncKeyState(key) & 0x8000) != 0;
                if (down && !keyWas.GetValueOrDefault(key)) page = p;
                keyWas[key] = down;
            }
        else keyWas.Clear();
        if ((GetAsyncKeyState(0x11) & 0x8000) != 0)   // Ctrl + 1..4 marks the call log: 1 normal dribble, 2 R1 x3, 3 right stick, 4 other
            foreach (var (key, label) in new[] { (0x31, "dribble normal"), (0x32, "R1 x3"), (0x33, "stick droit avant"), (0x34, "autre") })
            {
                var down = (GetAsyncKeyState(key) & 0x8000) != 0;
                if (down && !keyWas.GetValueOrDefault(key)) tracker.Mark(label, clock.ElapsedMilliseconds);
                keyWas[key] = down;
            }
        tracker.Update(game, clock.ElapsedMilliseconds);
        if (crossProbe) SampleCross();
        if (steerProbe) SampleSteer();
        if (subsProbe) SampleSubs();
        if (headersProbe) SampleHeaders();
        if (passTypeProbe) SamplePassTypes();
        Guide();
        if (!shown) return;
        if (At is { } fixedAt) Location = fixedAt;
        else if (game.MainWindow != IntPtr.Zero && GetWindowRect(game.MainWindow, out var r) && r.Left > -10000) Location = Beside ? new Point(r.Right + 8, r.Top) : new Point(r.Left + 8, r.Top + 70);
        else Location = new Point(20, 70);   // game minimised or without a window
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var y = 4f;
        if (BoxRushOnly)
        {
            var rush = tracker.LiveLines(page).FirstOrDefault(l => l.StartsWith("SURFACE"));
            if (rush != null) { using var mid = new Font("Consolas", 12f, FontStyle.Bold); g.DrawString(rush.Replace("  (* = cible au poteau)", ""), mid, Brushes.Cyan, 4, y); }
            return;
        }
        if (guide)
        {
            // big, wrapped text: the step must be readable from the sofa (14 pt was too small on a large screen)
            using var big = new Font("Consolas", 28f, FontStyle.Bold); using var bold14 = new Font("Consolas", 14f, FontStyle.Bold); using var lime = new SolidBrush(Color.LimeGreen);
            g.DrawString(guideText, big, lime, new RectangleF(4, y, ClientSize.Width - 8, 150)); y += 154;
            if (subsProbe) { g.DrawString(subsLine, bold14, Brushes.Gold, 4, y); y += 26; }
            if (headersProbe) { g.DrawString(headersLine, bold14, Brushes.Gold, 4, y); y += 26; }
            else if (steerProbe)
                foreach (var l in steerLines) { g.DrawString(l.Length > 95 ? l[..95] : l, font, Brushes.Gold, 4, y); y += 15; }
            else if (crossProbe)
                foreach (var l in CrossLines()) { g.DrawString(l, font, Brushes.Gold, 4, y); y += 15; }
            else
                g.DrawString(HudTracker.RawText(tracker.Raw, 0) + "  |  " + HudTracker.RawText(tracker.Raw, 1), font, Brushes.White, 4, y); y += 18;
        }
        using var white = new SolidBrush(Color.White); using var yellow = new SolidBrush(Color.Gold); using var grey = new SolidBrush(Color.LightGray);
        using var magenta = new SolidBrush(Color.Magenta); using var bold = new Font(font, FontStyle.Bold);
        foreach (var line in tracker.LiveLines(page)) { if (line.StartsWith("SURFACE")) { using var big = new Font("Consolas", 16f, FontStyle.Bold); g.DrawString(line, big, Brushes.Cyan, 4, y); y += 14; } else if (line.StartsWith("MONTE")) g.DrawString(line, bold, magenta, 4, y); else g.DrawString(line, font, white, 4, y); y += 15; }
        using var orange = new SolidBrush(Color.Orange);
        if (tracker.Referee.Length > 0) { g.DrawString(tracker.Referee.Length > 112 ? tracker.Referee[..112] : tracker.Referee, small, orange, 4, y); y += 14; }
        foreach (var l in tracker.Fouls.Lines.TakeLast(4)) { g.DrawString(l.Length > 112 ? l[..112] : l, small, orange, 4, y); y += 14; }
        y += 4;
        if (page != HudPage.Lines && page != HudPage.Ball) { g.DrawString("Ctrl+S tirs  P passes  L lignes  B balle  K appels  A tout | Insert cacher, Suppr effacer", small, yellow, 4, y); y += 14; }
        if (page == HudPage.Calls)
        {
            string[] calls; lock (tracker.Calls) calls = [.. tracker.Calls];
            foreach (var k in calls) { g.DrawString(k.Length > 112 ? k[..112] : k, small, grey, 4, y); y += 13; }
        }
        else if (page != HudPage.Lines && page != HudPage.Ball)
            foreach (var k in tracker.KicksFor(page).TakeLast(6)) { g.DrawString(k.Length > 112 ? k[..112] : k, small, grey, 4, y); y += 13; }
        if (page is HudPage.Lines or HudPage.Passes or HudPage.All)
            DrawMap(g, new Rectangle(4, (int)y + 6, Width - 8, Height - (int)y - 10));
    }

    void DrawMap(Graphics g, Rectangle r)
    {
        if (!tracker.Ok || r.Height < 40) return;
        using var line = new Pen(Color.FromArgb(120, 120, 120)); using var red = new SolidBrush(Color.OrangeRed); using var blue = new SolidBrush(Color.LimeGreen);
        g.DrawRectangle(line, r);
        const float halfX = 15000, halfZ = 10000;
        PointF Map(float x, float z) => new(r.Left + (Math.Clamp(x, -halfX, halfX) + halfX) / (2 * halfX) * r.Width,
                                            r.Top + (Math.Clamp(z, -halfZ, halfZ) + halfZ) / (2 * halfZ) * r.Height);
        using var dash = new Pen(Color.Gold) { DashStyle = DashStyle.Dash };
        for (var side = 0; side < 2; side++)
        {
            var x = BitConverter.ToSingle(tracker.Offside, side * 4);
            if (float.IsFinite(x)) { var a = Map(x, -halfZ); g.DrawLine(side == 0 ? dash : line, a.X, r.Top, a.X, r.Bottom); }
        }
        for (var id = 1; id <= PlayerCount; id++)
        {
            var p = Map(tracker.Float(id, X), tracker.Float(id, Z));
            var mode = tracker.Byte(id, PlacementMode);
            var brush = id <= 11 ? red : blue;
            g.FillEllipse(brush, p.X - 4, p.Y - 4, 8, 8);
            if (mode == 0xF)   // the runner: thick magenta ring, a line to where he is heading, a bold label
            {
                using var ring = new Pen(Color.Magenta, 3); g.DrawEllipse(ring, p.X - 9, p.Y - 9, 18, 18);
                var to = Map(tracker.Float(id, 0x6C), tracker.Float(id, 0x70));
                if (float.IsFinite(to.X) && float.IsFinite(to.Y)) g.DrawLine(ring, p.X, p.Y, to.X, to.Y);
            }
            if (id == tracker.Carrier) g.DrawEllipse(Pens.Yellow, p.X - 6, p.Y - 6, 12, 12);
            g.DrawString(id.ToString(), small, Brushes.White, p.X + 4, p.Y - 6);
        }
        var b = Map(tracker.BallX, tracker.BallZ);
        // blue arrow from the ball: direction of travel, length = ball speed (35000 = 150 px)
        if (tracker.BallSpeed > 3000 && (tracker.DirX != 0 || tracker.DirZ != 0))
        {
            var len = Math.Min(tracker.BallSpeed, 40000) / 35000f * 150f;
            using var arrow = new Pen(Color.FromArgb(90, 150, 255), 3) { EndCap = LineCap.ArrowAnchor };
            float ax = tracker.DirX * r.Width / (2 * halfX), az = tracker.DirZ * r.Height / (2 * halfZ), al = MathF.Sqrt(ax * ax + az * az);
            if (al > 0) g.DrawLine(arrow, b.X, b.Y, b.X + ax / al * len, b.Y + az / al * len);
        }
        g.FillEllipse(Brushes.White, b.X - 3, b.Y - 3, 6, 6);
    }

    protected override void Dispose(bool disposing) { if (disposing) { timer.Dispose(); font.Dispose(); small.Dispose(); } base.Dispose(disposing); }

    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
}

/// <summary>-GuideAgility: the patches tried by feel, "A" and "B" drawn at random as with or without, applied at each step of the guide.</summary>
sealed class AgilityTrial(PatchSet patches, Action<string> record, string[]? names = null)
{
    readonly string[] Names = names is { Length: > 0 } ? names : ["react-window", "agility-window", "agility-stride"];
    readonly bool aIsWith = Random.Shared.Next(2) == 0;
    bool drawLogged;

    /// <summary>Sets the patches for the step (at the last step, puts the game back); returns a note for the overlay when a patch fails.</summary>
    public string? Step(IGameMemory game, string label, bool last)
    {
        if (!drawLogged) { record($"# agility essais {string.Join(",", Names)} ; A = {(aIsWith ? "AVEC" : "SANS")} les essais, B = {(aIsWith ? "SANS" : "AVEC")}"); drawLogged = true; }
        if (last) { Off(game); return null; }   // the draw stays in the log: told only after the player's answer
        bool? on = label.StartsWith("ESSAI A") ? aIsWith : label.StartsWith("ESSAI B") ? !aIsWith : null;
        if (on is not { } want) return null;
        var ok = Names.All(n => patches.Set(game, n, want, force: false));
        record($"# agility {label[..7]} -> essais {(want ? "poses" : "retires")}{(ok ? "" : " (ECHEC, voir la console)")}");
        return ok ? null : "ECHEC des essais";
    }

    public void Off(IGameMemory game) { foreach (var n in Names) patches.Set(game, n, on: false, force: false); }
}
