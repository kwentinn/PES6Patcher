using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using PES6Patcher.Core.Recording;

namespace Pes6Research;

/// <summary>
/// <c>passaim</c> (#143): a transparent, click-through window over the game that draws, on the pitch itself, what decides the direction
/// of a pass: the left stick (cyan), the aim the game keeps for the pass +0x228 (yellow), the chosen receiver (red ring and line), the
/// aimed point +0x9C/+0xA0 (magenta cross), the ball's direction of travel and its trail (white). The camera is read from the game's
/// own matrices (view x projection, set each frame by 0x40CD40), so nothing is written to the game and no debugger is attached.
/// Every pass of a human player also gets a line in the log: stick, aim and receiver at the press, at the kick and the ball's direction after.
/// </summary>
static class PassAimCommand
{
    public const string Usage = "passaim [-Probe] [-Log passaim.log] [-Seconds N]\n" +
                                "                                                 an overlay on the game that draws the pass direction (stick, aim, receiver, ball) on the pitch; -Probe prints the camera matrices and the ball's screen position instead";

    // The game's camera (0x40CD40): projection 0xF840E0, view 0xF84120, view x projection 0xF841E0, world 0xBC41E0 (row vectors, Direct3D 8).
    const uint Projection = 0xF840E0, View = 0xF84120, ViewProjection = 0xF841E0, World = 0xBC41E0;

    public static int Run(Options o, string processName)
    {
        var probe = o.Flag("Probe");
        var log = o.String("Log") ?? "passaim.log";
        var seconds = o.Int("Seconds", 0);
        o.CheckAllUsed();
        using var game = GameProcess.Open(processName);
        if (probe) return Probe(game);
        Application.EnableVisualStyles();
        using var form = new PassAimForm(game, Path.GetFullPath(log), seconds);
        Application.Run(form);
        return 0;
    }

    static float[] Matrix(IMemoryReader game, uint address)
    {
        var b = game.ReadOrZero(address, 64);
        var m = new float[16];
        for (var i = 0; i < 16; i++) m[i] = BitConverter.ToSingle(b, i * 4);
        return m;
    }

    /// <summary>Row vector x matrix: (x, y, z, 1) * M -> (clip x, y, z, w).</summary>
    public static (double X, double Y, double Z, double W) Apply(float[] m, double x, double y, double z) =>
        (x * m[0] + y * m[4] + z * m[8] + m[12], x * m[1] + y * m[5] + z * m[9] + m[13], x * m[2] + y * m[6] + z * m[10] + m[14], x * m[3] + y * m[7] + z * m[11] + m[15]);

    static int Probe(GameProcess game)
    {
        var (bx, by, bz) = GameLayout.Ball(game);
        Console.WriteLine($"ball {bx:F1} {by:F1} {bz:F1}");
        foreach (var (name, addr) in new[] { ("projection", Projection), ("view", View), ("view x projection", ViewProjection), ("world", World) })
        {
            var m = Matrix(game, addr);
            Console.WriteLine($"{name} 0x{addr:X}:");
            for (var r = 0; r < 4; r++) Console.WriteLine("  " + string.Join(" ", Enumerable.Range(0, 4).Select(c => m[r * 4 + c].ToString("F4", CultureInfo.InvariantCulture).PadLeft(12))));
        }
        var vp = Matrix(game, ViewProjection); var w = Matrix(game, World); var v = Matrix(game, View); var p = Matrix(game, Projection);
        void Show(string label, (double X, double Y, double Z, double W) c) =>
            Console.WriteLine($"{label}: clip ({c.X:F2}, {c.Y:F2}, {c.Z:F2}, {c.W:F2})  ndc ({c.X / c.W:F3}, {c.Y / c.W:F3})");
        Show("ball by view x projection", Apply(vp, bx, by, bz));
        var (wx, wy, wz, ww) = Apply(w, bx, by, bz);
        Show("ball by world, view x projection", Apply(vp, wx, wy, wz));
        var (vx, vy, vz, _) = Apply(v, bx, by, bz);
        Show("ball by view, projection (explicit)", Apply(p, vx, vy, vz));
        // which sign convention puts the 22 players and the ball on screen?
        var pts = Enumerable.Range(1, 22).Select(id => { var b = game.ReadOrZero(GameLayout.Player(id) + GameLayout.X, 12); return (X: (double)BitConverter.ToSingle(b, 0), Y: (double)BitConverter.ToSingle(b, 4), Z: (double)BitConverter.ToSingle(b, 8)); }).ToList();
        pts.Add((bx, by, bz));
        foreach (var (sx, sy, sz) in new[] { (1, 1, 1), (1, 1, -1), (-1, 1, 1), (-1, 1, -1), (1, -1, 1), (1, -1, -1), (-1, -1, 1), (-1, -1, -1) })
        foreach (var scale in new[] { 1.0, 1 / 256.0, 1 / 16.0, 1 / 100.0, 1 / 64.0 })
        {
            var inView = pts.Count(q => { var c = Apply(vp, q.X * sx * scale, q.Y * sy * scale, q.Z * sz * scale); return c.W > 0 && Math.Abs(c.X / c.W) < 1 && Math.Abs(c.Y / c.W) < 1; });
            Console.WriteLine($"signs x{sx} y{sy} z{sz} scale {scale:G4}: {inView}/23 on screen");
        }
        Console.WriteLine("players: " + string.Join("; ", pts.Take(4).Select(q => $"({q.X:F0},{q.Y:F0},{q.Z:F0})")));
        return 0;
    }
}

sealed class PassAimForm : Form
{
    const int WsExLayered = 0x80000, WsExTransparent = 0x20, WsExNoActivate = 0x08000000, WsExToolWindow = 0x80;
    static readonly Color Key = Color.FromArgb(255, 0, 255);
    readonly GameProcess game;
    readonly StreamWriter log;
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    readonly long until;
    readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    readonly Font font = new("Consolas", 12f, FontStyle.Bold);
    readonly Queue<(double X, double Y, double Z)> trail = new();
    float[] vp = new float[16];
    string text = "";
    // one pass of a human player: what the stick and the aim were when it started, at each step
    readonly Dictionary<int, Pass> passes = [];

    sealed class Pass
    {
        public long Start, KickAt; public int Pad, Receiver, Gauge, Aim; public string StickAtStart = "-", StickAtKick = "-"; public int StickStartAngle = -1, AimAtKick;
    }

    public PassAimForm(GameProcess game, string logPath, int seconds)
    {
        this.game = game;
        until = seconds > 0 ? seconds * 1000L : long.MaxValue;
        log = new StreamWriter(logPath, append: true) { AutoFlush = true };
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Key; TransparencyKey = Key; DoubleBuffered = true;
        timer.Tick += (_, _) => Tick();
        timer.Start();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= WsExLayered | WsExTransparent | WsExNoActivate | WsExToolWindow; return cp; }
    }

    void FitToGame()
    {
        var h = game.MainWindow;
        if (h == IntPtr.Zero || !GetClientRect(h, out var c)) return;
        var p = new Point(0, 0);
        if (!ClientToScreen(h, ref p)) return;
        if (Location != p || Size.Width != c.R || Size.Height != c.B) { Location = p; Size = new Size(Math.Max(1, c.R), Math.Max(1, c.B)); }
    }

    void Tick()
    {
        if (game.HasExited || clock.ElapsedMilliseconds > until) { Close(); return; }
        FitToGame();
        vp = ReadMatrix(0xF841E0);
        Sample();
        Invalidate();
    }

    float[] ReadMatrix(uint address)
    {
        var b = game.ReadOrZero(address, 64);
        var m = new float[16];
        for (var i = 0; i < 16; i++) m[i] = BitConverter.ToSingle(b, i * 4);
        return m;
    }

    PointF? Project(double x, double y, double z)
    {
        var (cx, cy, _, cw) = PassAimCommand.Apply(vp, x, y, z);
        if (cw <= 1e-6) return null;
        var nx = cx / cw; var ny = cy / cw;
        if (nx is < -3 or > 3 || ny is < -3 or > 3) return null;
        return new PointF((float)((nx * 0.5 + 0.5) * ClientSize.Width), (float)((1 - (ny * 0.5 + 0.5)) * ClientSize.Height));
    }

    /// <summary>A point on the pitch at <paramref name="distance"/> game units from (x, z) in a game angle (65536 = a turn, atan2(-dz, dx)).</summary>
    static (double X, double Z) Along(double x, double z, int angle, double distance)
    {
        var a = angle * 2 * Math.PI / 65536;
        return (x + Math.Cos(a) * distance, z - Math.Sin(a) * distance);
    }

    static string Deg(int angle) => (angle * 360.0 / 65536).ToString("F0", CultureInfo.InvariantCulture) + "°";

    static int Diff(int a, int b) { var d = (a - b) & 0xFFFF; return d > 0x8000 ? d - 0x10000 : d; }

    (double X, double Z, double Y) PlayerPos(int id)
    {
        var b = game.ReadOrZero(GameLayout.Player(id) + GameLayout.X, 12);
        return (BitConverter.ToSingle(b, 0), BitConverter.ToSingle(b, 8), BitConverter.ToSingle(b, 4));
    }

    // Data per frame, for the overlay and the log.
    readonly List<Action<Graphics>> drawing = [];

    void Sample()
    {
        drawing.Clear();
        var lines = new List<string>();
        var ballAddr = GameLayout.BallAddress(game);
        var (bx, by, bz) = GameLayout.Ball(game);
        var ballSpeed = 0; var ballDir = 0;
        if (ballAddr != 0)
        {
            var bb = game.ReadOrZero(ballAddr + GameLayout.BallSpeed, 12);
            ballSpeed = BitConverter.ToInt32(bb, 0); ballDir = BitConverter.ToUInt16(bb, 8);
        }
        trail.Enqueue((bx, by, bz));
        while (trail.Count > 90) trail.Dequeue();
        var trailPts = trail.ToArray();
        drawing.Add(g =>
        {
            using var pen = new Pen(Color.White, 3);
            PointF? prev = null;
            foreach (var t in trailPts)
            {
                var p = Project(t.X, t.Y, t.Z);
                if (p != null && prev != null) g.DrawLine(pen, prev.Value, p.Value);
                prev = p;
            }
        });
        if (ballSpeed > 1500)
        {
            var (ex, ez) = Along(bx, bz, ballDir, ballSpeed * 0.35);
            drawing.Add(g => Arrow(g, Color.Orange, 4, Project(bx, by, bz), Project(ex, by, ez)));
        }

        drawing.Add(g =>
        {
            using var pen = new Pen(Color.Cyan, 3);
            var c = Project(bx, by, bz);
            if (c != null) g.DrawEllipse(pen, c.Value.X - 16, c.Value.Y - 16, 32, 32);
            using var green = new Pen(Color.Lime, 2);
            for (var k = 1; k <= 22; k++)
            {
                var (qx, qz, _) = PlayerPos(k);
                var f = Project(qx, 0, qz);
                if (f != null) g.DrawEllipse(green, f.Value.X - 12, f.Value.Y - 12, 24, 24);
            }
        });
        for (var id = 1; id <= 22; id++)
        {
            var b = game.ReadOrZero(GameLayout.Player(id), 0x240);
            var pad = b[0x47];   // 0x471770: the pad (0-7) that drives him, 8 = nobody
            Track(id, pad, b, ballSpeed, ballDir);   // also after the cursor has left the passer
            if (pad >= 8) continue;
            int state = BitConverter.ToUInt16(b, 0x16), phase = b[0x18];
            var stickAngle = BitConverter.ToUInt16(b, 0xFE); var stickForce = b[0x101];
            var aim = (int)BitConverter.ToUInt32(b, 0x228); var aimRecv = BitConverter.ToUInt16(b, 0x22E);
            int recv = b[0x48], genre = b[0x4C], gauge = b[0x4D];
            var tx = BitConverter.ToInt32(b, 0x9C); var tz = BitConverter.ToInt32(b, 0xA0);
            var (px, pz, py) = PlayerPos(id);
            var inPass = state is 5 or 6;
            if (stickForce > 0 && state != 71)
            {
                var (sx, sz) = Along(px, pz, stickAngle, 1800);
                drawing.Add(g => Arrow(g, Color.Cyan, 5, Project(px, 0, pz), Project(sx, 0, sz)));
            }
            if (inPass)
            {
                var (ax, az) = Along(px, pz, aim & 0xFFFF, 3500);
                drawing.Add(g => Arrow(g, Color.Yellow, 6, Project(px, 0, pz), Project(ax, 0, az)));
                var (qx, qz) = Along(px, pz, aimRecv, 3000);
                drawing.Add(g => Arrow(g, Color.Lime, 3, Project(px, 0, pz), Project(qx, 0, qz)));
                if (recv is >= 1 and <= 22)
                {
                    var (rx, rz, _) = PlayerPos(recv);
                    drawing.Add(g =>
                    {
                        using var pen = new Pen(Color.Red, 4);
                        var c = Project(rx, 0, rz);
                        if (c != null) g.DrawEllipse(pen, c.Value.X - 22, c.Value.Y - 22, 44, 44);
                        Line(g, Color.Red, 2, Project(px, 0, pz), c);
                    });
                }
                if (tx != 0 || tz != 0)
                    drawing.Add(g =>
                    {
                        using var pen = new Pen(Color.Magenta, 3);
                        var c = Project(tx, 0, tz);
                        if (c != null) { g.DrawLine(pen, c.Value.X - 12, c.Value.Y - 12, c.Value.X + 12, c.Value.Y + 12); g.DrawLine(pen, c.Value.X - 12, c.Value.Y + 12, c.Value.X + 12, c.Value.Y - 12); }
                    });
            }
            lines.Add($"P{id} etat {state} ph {phase:X2} stick {(stickForce > 0 ? Deg(stickAngle) : "-")} visee {(inPass ? Deg(aim & 0xFFFF) : "-")} ({(inPass ? Diff(aim & 0xFFFF, stickAngle) * 360.0 / 65536 : 0):F0}°) receveur {recv} genre {genre} jauge {gauge}");
        }
        lastBallSpeed = ballSpeed; lastBallDir = ballDir;
        text = string.Join("\n", lines);
    }

    readonly int[] lastState = new int[23];
    int lastBallSpeed, lastBallDir;

    /// <summary>The left stick of a pad (table 0x1016680: angle word, amplitude byte): the angle, -1 at rest.</summary>
    int PadStick(int pad)
    {
        var b = game.ReadOrZero(GameLayout.Pad + (uint)pad * 4, 4);
        return b[2] == 0 ? -1 : BitConverter.ToUInt16(b, 0);
    }

    static string Stick(int angle) => angle < 0 ? "-" : Deg(angle);

    /// <summary>
    /// One log line per ground pass of a driven player: from the entry in state 5/6 to 150 ms after the kick (the first jump of the
    /// ball's speed or direction), the stick at the start and at the kick, the aim, the receiver and the ball's direction.
    /// </summary>
    void Track(int id, int pad, byte[] b, int ballSpeed, int ballDir)
    {
        var now = clock.ElapsedMilliseconds;
        int state = BitConverter.ToUInt16(b, 0x16), aim = (int)BitConverter.ToUInt32(b, 0x228) & 0xFFFF, recv = b[0x48];
        var inPass = state is 5 or 6;
        var entered = inPass && lastState[id] is not (5 or 6);
        lastState[id] = state;
        if (entered && pad < 8)
        {
            var stick = PadStick(pad);
            passes[id] = new Pass { Start = now, Pad = pad, Receiver = recv, Gauge = b[0x4D], Aim = aim, StickAtStart = Stick(stick), StickStartAngle = stick };
        }
        if (!passes.TryGetValue(id, out var p)) return;
        if (p.KickAt == 0)
        {
            if (recv is >= 1 and <= 22) p.Receiver = recv;   // the last one before the kick
            if (ballSpeed > 3000 && (ballSpeed > lastBallSpeed + 3000 || Math.Abs(Diff(ballDir, lastBallDir)) > 0x1000))
            {
                p.KickAt = now; p.AimAtKick = aim; p.StickAtKick = Stick(PadStick(p.Pad));
            }
            else if (!inPass) passes.Remove(id);   // cancelled
            return;
        }
        if (now - p.KickAt < 150) return;
        string Off(int from) => from < 0 ? "-" : (Diff(ballDir, from) * 360.0 / 65536).ToString("F0", CultureInfo.InvariantCulture);
        log.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{DateTime.Now:HH:mm:ss.fff} P{id} manette {p.Pad} coup {p.KickAt - p.Start} ms stick_debut {p.StickAtStart} stick_coup {p.StickAtKick} visee_debut {Deg(p.Aim)} visee_coup {Deg(p.AimAtKick)} receveur {p.Receiver} jauge {p.Gauge} balle_dir {Deg(ballDir)} balle_vit {ballSpeed} ecart_visee_balle {Off(p.AimAtKick)} ecart_stick_debut_balle {Off(p.StickStartAngle)}"));
        passes.Remove(id);
    }

    static void Line(Graphics g, Color c, float w, PointF? a, PointF? b)
    {
        if (a == null || b == null) return;
        using var pen = new Pen(c, w);
        g.DrawLine(pen, a.Value, b.Value);
    }

    static void Arrow(Graphics g, Color c, float w, PointF? a, PointF? b)
    {
        if (a == null || b == null) return;
        using var pen = new Pen(c, w) { CustomEndCap = new AdjustableArrowCap(4, 5) };
        g.DrawLine(pen, a.Value, b.Value);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.None;
        foreach (var d in drawing.ToArray()) d(g);
        using var back = new SolidBrush(Color.FromArgb(255, 20, 20, 20));
        var size = g.MeasureString(text, font);
        if (text.Length > 0) { g.FillRectangle(back, 6, 6, size.Width + 8, size.Height + 4); g.DrawString(text, font, Brushes.White, 10, 8); }
    }

    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Point p);
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
}
