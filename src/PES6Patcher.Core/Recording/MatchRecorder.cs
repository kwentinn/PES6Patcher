using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using static PES6Patcher.Core.Recording.GameLayout;

namespace PES6Patcher.Core.Recording;

/// <summary>Why a recorded match was closed.</summary>
public enum MatchEndReason { Ended, NewMatch, GameClosed, Stopped }

/// <summary>What the recorder is doing, for a status line.</summary>
public enum RecorderState { WaitingForGame, WaitingForMatch, Recording }

/// <summary>
/// Records every match played, one zip per match (a single file to send), without being told when a match starts:
/// positions.csv (<see cref="PositionsCsv"/>), match.txt with what produced the match (date, SHA-256 of the exe, the patcher's options
/// from PES6.exe.patcher.ini) and the moments marked with F9 during the match, players.csv with the two squads as the match has them
/// (names and stats: many players use patches that change the players), and from <see cref="MatchTracker"/>: inputs.csv (the
/// controllers and the keyboard, read about every 16 ms), events.csv (goals, restarts, substitutions, fouls, cards, kicks) and stats.csv.
/// The files are written into a folder of the match's name, zipped and removed when the match is closed: a recording stopped
/// halfway leaves the folder, still readable. Read-only, no debugger: it can be stopped any time.
/// A match is recorded while the match timer moves; it is closed at the end-of-match summary, or when the timer goes back (a new
/// match after one left halfway). Samples are only written while the timer moves or within 2 s of its last move, so a long pause or
/// the half-time screens add little. Used by the patcher (Recording page) and by pes6r record.
/// </summary>
public sealed class MatchRecorder(string folder, int everyMs = 100)
{
    const int VkF9 = 0x78, InputEvery = 10;

    /// <summary>A match starts being recorded: the zip it will become.</summary>
    public event Action<string>? MatchStarted;
    /// <summary>A match is closed: its zip (or its folder when it could not be zipped), samples written, why.</summary>
    public event Action<string, int, MatchEndReason>? MatchSaved;
    /// <summary>F9 marked a moment: the mark's number and its time from the start of the match (ms).</summary>
    public event Action<int, long>? Marked;
    public event Action<RecorderState>? StateChanged;

    public string Folder { get; } = folder;
    public int Matches { get; private set; }

    /// <summary>Records the matches of the game until <paramref name="stop"/>: waits for the game, records while it runs, waits again
    /// after it closes. Runs on the calling thread (the patcher gives it one of its own).</summary>
    public void RunWhileGameRuns(string processName, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            StateChanged?.Invoke(RecorderState.WaitingForGame);
            using (var game = GameReader.TryOpen(processName))
                if (game != null)
                    Record(game, game.ExePath, () => stop.IsCancellationRequested);
            stop.WaitHandle.WaitOne(2000);
        }
    }

    /// <summary>Records until the game exits or <paramref name="stop"/> says so; a match being recorded is then closed and zipped.</summary>
    internal void Record(IRunningGame game, string? exePath, Func<bool> stop)
    {
        // the CSV are read by scripts: numbers with a decimal point whatever the Windows language
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Directory.CreateDirectory(Folder);
        var clock = Stopwatch.StartNew();
        var all = new byte[PlayerCount * PlayerSize];
        Match? match = null;
        int lastTimer = -1;
        long lastMove = long.MinValue / 2, nextSample = 0;
        bool f9Was = false;
        var state = (RecorderState)(-1);
        void Say(RecorderState s) { if (s != state) StateChanged?.Invoke(state = s); }
        void Close(long ms, MatchEndReason why)
        {
            var (path, samples) = match!.Close(ms, why);
            match = null;
            MatchSaved?.Invoke(path, samples, why);
        }
        TimeBeginPeriod(1);   // Sleep(10) would otherwise last about 16 ms: a kick's record, which lives one or four frames, could be missed
        try
        {
            Say(RecorderState.WaitingForMatch);
            while (!stop() && !game.HasExited)
            {
                var ms = clock.ElapsedMilliseconds;
                // the inputs at every pass (about every 16 ms: a short press is not missed), the rest every everyMs
                if (match != null) match.Tracker.Inputs(game, ms - match.StartMs, match.Inputs);
                if (match != null) match.Tracker.Kicks(game, ms - match.StartMs, match.Events);
                // F9, only with the game in front: a mark at this moment (and its match time), confirmed by a beep
                var f9 = (GetAsyncKeyState(VkF9) & 0x8000) != 0;
                if (f9 && !f9Was && match != null && GetForegroundWindow() == game.MainWindow)
                {
                    Marked?.Invoke(match.Mark(ms, BitConverter.ToInt32(game.ReadOrZero(MatchTimer, 4)), game.ReadOrZero(MatchHalf, 1)[0]), ms - match.StartMs);
                    Beep(1500, 120);
                }
                f9Was = f9;
                if (ms >= nextSample)
                {
                    nextSample = ms + everyMs;
                    var timer = BitConverter.ToInt32(game.ReadOrZero(MatchTimer, 4));
                    var inMatch = BallAddress(game) != 0 && game.TryRead(Players, all);
                    var ended = PositionsCsv.IsMatchEnd(game);
                    if (match != null && (ended || (timer < lastTimer - 30 && timer < 200)))
                    {
                        Close(ms, ended ? MatchEndReason.Ended : MatchEndReason.NewMatch);
                        Say(RecorderState.WaitingForMatch);
                    }
                    var moved = timer != lastTimer;
                    if (moved) { lastTimer = timer; lastMove = ms; }
                    // a match starts when the timer moves with the players and the ball in memory, and the summary is not on screen
                    if (match == null && inMatch && moved && timer > 0 && !ended)
                    {
                        match = new Match(Folder, exePath, ms, game);
                        Matches++;
                        MatchStarted?.Invoke(match.ZipPath);
                        Say(RecorderState.Recording);
                    }
                    if (match != null && inMatch && ms - lastMove <= 2000)
                    {
                        PositionsCsv.WriteSample(game, match.Csv, ms - match.StartMs, all);
                        match.Tracker.Sample(game, ms - match.StartMs, all, match.Events, match.Stats);
                        if (++match.Samples % 10 == 0) match.Flush();
                    }
                }
                Thread.Sleep(InputEvery);
            }
        }
        finally
        {
            TimeEndPeriod(1);
            if (match != null) Close(clock.ElapsedMilliseconds, game.HasExited ? MatchEndReason.GameClosed : MatchEndReason.Stopped);
            CultureInfo.CurrentCulture = culture;
        }
    }

    /// <summary>One match being recorded: its folder (positions.csv, players.csv, inputs.csv, events.csv, stats.csv, match.txt), zipped
    /// when it is closed.</summary>
    sealed class Match
    {
        public readonly string ZipPath;
        public readonly StreamWriter Csv, Inputs, Events, Stats;
        public readonly MatchTracker Tracker = new();
        public readonly long StartMs;
        public int Samples;
        readonly string dir;
        readonly StreamWriter info;
        int marks;

        public Match(string folder, string? exe, long startMs, IMemoryReader game)
        {
            StartMs = startMs;
            var name = $"match-{DateTime.Now:yyyy-MM-dd-HHmmss}";
            ZipPath = Path.Combine(folder, name + ".zip");
            dir = Directory.CreateDirectory(Path.Combine(folder, name)).FullName;
            Csv = new StreamWriter(Path.Combine(dir, "positions.csv"));
            Csv.WriteLine(PositionsCsv.Header(false));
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
            // the exe by its hash only: its path could show the Windows user name of whoever sends the file
            if (exe != null && File.Exists(exe))
            {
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

        public int Mark(long ms, int timer, int half)
        {
            info.WriteLine($"mark {++marks}: ms={ms - StartMs} match_timer={timer} half={half}");
            info.Flush();
            return marks;
        }

        public void Flush() { Csv.Flush(); Inputs.Flush(); Events.Flush(); Stats.Flush(); }

        /// <summary>Closes the files and zips the folder: the zip, or the folder when it could not be zipped; and the samples written.</summary>
        public (string Path, int Samples) Close(long ms, MatchEndReason why)
        {
            info.WriteLine($"ended={DateTime.Now:yyyy-MM-dd HH:mm:ss} ({why}), {Samples} samples, {marks} marks, {(ms - StartMs) / 1000} s");
            info.Dispose();
            Csv.Dispose(); Inputs.Dispose(); Events.Dispose(); Stats.Dispose();
            try
            {
                ZipFile.CreateFromDirectory(dir, ZipPath, CompressionLevel.SmallestSize, includeBaseDirectory: false);
                Directory.Delete(dir, recursive: true);
                return (ZipPath, Samples);
            }
            catch (IOException) { return (dir, Samples); }
            catch (UnauthorizedAccessException) { return (dir, Samples); }
        }
    }

    /// <summary>The two squads, the 32 slots of each (the size of a squad is not known: an empty slot carries the game's filler name,
    /// "Non inscrit" in French), one line per slot: team and slot (as the positions CSV's team and slot columns), name, strong foot
    /// (bit 0 of +0x0), the 24 stats, and the first 0x2C bytes in hex (what is not decoded yet: weak foot, position, form...).</summary>
    internal static void WriteSquads(IMemoryReader game, TextWriter w)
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

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("kernel32.dll")] static extern bool Beep(int frequency, int ms);
    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")] static extern uint TimeBeginPeriod(uint ms);
    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")] static extern uint TimeEndPeriod(uint ms);
}
