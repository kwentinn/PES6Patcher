using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using static Pes6Research.GameLayout;

namespace Pes6Research;

/// <summary>
/// Records every match played while it runs, one zip per match (a single file to send), without being told when a match starts:
/// positions.csv (the same CSV as <c>positions</c>), match.txt with what produced the match (date, SHA-256 of the exe, the patcher's
/// options from PES6.exe.patcher.ini) and the moments marked with F9 during the match, and players.csv with the two squads as the
/// match has them (names and stats: many players use patches that change the players), and from <see cref="MatchTracker"/>:
/// inputs.csv (the controllers and the keyboard, read about every 16 ms), events.csv (goals, restarts, substitutions, fouls, cards)
/// and stats.csv (the stats the match lowers, at each change). The files are written into a folder of
/// the match's name, zipped and removed when the match is closed: a recording killed halfway leaves the folder, still readable.
/// Read-only, no debugger: it can be stopped any time (Ctrl+C, or closing the game ends it).
/// A match is recorded while the match timer moves; a file is closed at the end-of-match summary, or when the timer goes back
/// (a new match after one left halfway). Samples are only written while the timer moves or within 2 s of its last move, so a long
/// pause or the half-time screens add little.
/// </summary>
static class RecordCommand
{
    public const string Usage = "record [-Folder research/logs/matches] [-Every 100] [-Seconds 0]\n" +
                                "                                                 records every match into its own zip: positions.csv, players.csv (both squads: name, stats),\n" +
                                "                                                 inputs.csv (pads, keyboard), events.csv, stats.csv (stats lowered during the match),\n" +
                                "                                                 match.txt (date, exe SHA-256, the patcher's options, the moments marked with F9, beep)";

    const int VkF9 = 0x78, InputEvery = 10;

    public static int Run(Options o, string processName)
    {
        var folder = Path.GetFullPath(o.String("Folder") ?? Path.Combine(AppContext.BaseDirectory, "..", "..", "logs", "matches"));
        var every = o.Int("Every", 100);
        var seconds = o.Int("Seconds", 0);
        o.CheckAllUsed();
        Directory.CreateDirectory(folder);

        using var game = GameProcess.Open(processName);
        var exe = ExePath(processName);
        using var run = new Sampling();
        run.Start(0, beep: false);
        Console.WriteLine($"recording the matches into {folder}; F9 in a match marks the moment. Ctrl+C to stop.");

        var all = new byte[PlayerCount * PlayerSize];
        Match? match = null;
        int lastTimer = -1;
        long lastMove = long.MinValue / 2;
        bool f9Was = false;
        var matches = 0;
        long nextSample = 0;
        // F9, only with the game in front: a mark at this moment (and its match time), confirmed by a beep
        void F9(long ms)
        {
            var f9 = (GetAsyncKeyState(VkF9) & 0x8000) != 0;
            if (f9 && !f9Was && match != null && GetForegroundWindow() == game.MainWindow)
            {
                match.Mark(ms, BitConverter.ToInt32(game.ReadOrZero(MatchTimer, 4)), game.ReadOrZero(MatchHalf, 1)[0]);
                Sampling.Beep(1500, 120);
            }
            f9Was = f9;
        }
        try
        {
            while (run.Running(game, seconds > 0 ? seconds : double.MaxValue))
            {
                var ms = run.Clock.ElapsedMilliseconds;
                // the inputs at every pass (about every 16 ms: a short press is not missed), the rest every -Every ms
                if (match != null) match.Tracker.Inputs(game, ms - match.StartMs, match.Inputs);
                F9(ms);
                if (ms < nextSample) { run.Pace(InputEvery, ms); continue; }
                nextSample = ms + every;
                var timer = BitConverter.ToInt32(game.ReadOrZero(MatchTimer, 4));
                var inMatch = BallAddress(game) != 0 && game.TryRead(Players, all);
                if (match != null && (PositionsCommand.IsMatchEnd(game) || (timer < lastTimer - 30 && timer < 200)))
                {
                    match.Close(ms, PositionsCommand.IsMatchEnd(game) ? "the match ended" : "a new match started");
                    match = null;
                }
                var moved = timer != lastTimer;
                if (moved) { lastTimer = timer; lastMove = ms; }
                // a match starts when the timer moves with the players and the ball in memory, and the summary is not on screen
                if (match == null && inMatch && moved && timer > 0 && !PositionsCommand.IsMatchEnd(game))
                {
                    match = new Match(folder, exe, ms, game);
                    matches++;
                    Console.WriteLine($"match {matches}: {match.ZipPath}");
                }
                if (match != null && inMatch && ms - lastMove <= 2000)
                {
                    PositionsCommand.WriteSample(game, match.Csv, ms - match.StartMs, all);
                    match.Tracker.Sample(game, ms - match.StartMs, all, match.Events, match.Stats);
                    if (++match.Samples % 10 == 0) match.Flush();
                }
                run.Pace(InputEvery, ms);
            }
        }
        finally { match?.Close(run.Clock.ElapsedMilliseconds, game.HasExited ? "the game closed" : "the recording stopped"); }
        Console.WriteLine($"{matches} match(es) recorded");
        return 0;
    }

    /// <summary>One match being recorded: its folder (positions.csv, players.csv, inputs.csv, events.csv, stats.csv, match.txt), zipped
    /// when it is closed.</summary>
    sealed class Match
    {
        public readonly string ZipPath;
        public readonly StreamWriter Csv, Inputs, Events, Stats;
        public readonly MatchTracker Tracker = new();
        readonly string dir;
        public readonly long StartMs;
        public int Samples;
        readonly StreamWriter info;
        int marks;

        public Match(string folder, string? exe, long startMs, IGameMemory game)
        {
            StartMs = startMs;
            var name = $"match-{DateTime.Now:yyyy-MM-dd-HHmmss}";
            ZipPath = Path.Combine(folder, name + ".zip");
            dir = Directory.CreateDirectory(Path.Combine(folder, name)).FullName;
            Csv = new StreamWriter(Path.Combine(dir, "positions.csv"));
            Csv.WriteLine(PositionsCommand.Header(false));
            using (var squads = new StreamWriter(Path.Combine(dir, "players.csv"))) WriteSquads(game, squads);
            Inputs = new StreamWriter(Path.Combine(dir, "inputs.csv"));
            Inputs.WriteLine(MatchTracker.InputsHeader);
            Events = new StreamWriter(Path.Combine(dir, "events.csv"));
            Events.WriteLine(MatchTracker.EventsHeader);
            Stats = new StreamWriter(Path.Combine(dir, "stats.csv"));
            Stats.WriteLine(MatchTracker.StatsHeader);
            info = new StreamWriter(Path.Combine(dir, "match.txt"));
            info.WriteLine("# PES6 match recording, format 3: positions.csv has 22 lines per sample (positions columns, ms from the start of the match), " +
                           "players.csv both squads (team and slot as in positions.csv), inputs.csv the raw controllers at each change, " +
                           "events.csv the match events, stats.csv the stats lowered by the match at each change");
            info.WriteLine($"started={DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            if (exe != null && File.Exists(exe))
            {
                info.WriteLine($"exe={exe}");
                info.WriteLine($"exe_sha256={Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(exe)))}");
                var record = exe + ".patcher.ini";
                if (File.Exists(record))
                {
                    info.WriteLine("[patcher options, PES6.exe.patcher.ini]");
                    foreach (var line in File.ReadLines(record)) if (!line.StartsWith(';')) info.WriteLine(line);
                    info.WriteLine("[end of patcher options]");
                }
            }
            info.WriteLine("[marks: ms from the start of the match, match timer, half]");
            info.Flush();
        }

        public void Mark(long ms, int timer, int half)
        {
            info.WriteLine($"mark {++marks}: ms={ms - StartMs} match_timer={timer} half={half}");
            info.Flush();
            Console.WriteLine($"  mark {marks} at {(ms - StartMs) / 1000.0:F1} s");
        }

        public void Flush() { Csv.Flush(); Inputs.Flush(); Events.Flush(); Stats.Flush(); }

        public void Close(long ms, string why)
        {
            info.WriteLine($"ended={DateTime.Now:yyyy-MM-dd HH:mm:ss} ({why}), {Samples} samples, {marks} marks, {(ms - StartMs) / 1000} s");
            info.Dispose();
            Csv.Dispose(); Inputs.Dispose(); Events.Dispose(); Stats.Dispose();
            Console.WriteLine($"  {why}: {Samples} samples, {marks} marks");
            try
            {
                ZipFile.CreateFromDirectory(dir, ZipPath, CompressionLevel.SmallestSize, includeBaseDirectory: false);
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException e) { Console.WriteLine($"  not zipped, the files stay in {dir}: {e.Message}"); }
        }
    }

    /// <summary>The two squads, the 32 slots of each (the size of a squad is not known: an empty slot carries the game's filler name,
    /// "Non inscrit" in French), one line per slot: team and slot (as the positions CSV's team and slot columns), name, strong foot
    /// (bit 0 of +0x0), the 24 stats, and the first 0x2C bytes in hex (what is not decoded yet: weak foot, position, form...).</summary>
    public static void WriteSquads(IGameMemory game, TextWriter w)
    {
        w.WriteLine("team,slot,name,foot," + string.Join(",", MatchTracker.StatNames) + ",raw");
        for (var team = 0; team < 2; team++)
            for (var slot = 0; slot < SquadSlots; slot++)
            {
                var r = game.ReadOrZero(SquadStats + (uint)((team * SquadSlots + slot) * SquadStatsSize), SquadStatsSize);
                var name = System.Text.Encoding.UTF8.GetString(r, SquadStatsName, 0x40).Split('\0')[0];
                w.WriteLine($"{team},{slot},{MatchTracker.Quote(name)},{r[0] & 1},{MatchTracker.StatsColumns(r, 0)},{Convert.ToHexString(r, 0, 0x2C)}");
            }
    }

    /// <summary>The game's exe: the process's own file, else the registry's install folder.</summary>
    static string? ExePath(string processName)
    {
        try { return Process.GetProcessesByName(processName).FirstOrDefault()?.MainModule?.FileName; }
        catch (System.ComponentModel.Win32Exception) { }
        using var key = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry32)
            .OpenSubKey(@"SOFTWARE\KONAMIPES6\PES6");
        return key?.GetValue("installdir") is string dir ? Path.Combine(dir, processName + ".exe") : null;
    }

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
}
