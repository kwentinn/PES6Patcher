using System.Diagnostics;
using PES6Patcher.Core.Recording;

namespace Pes6Research;

/// <summary>
/// Records every match played while it runs, one zip per match: the patcher's own recorder (<see cref="MatchRecorder"/>, the
/// Recording page), from the console. It can be stopped any time (Ctrl+C, or closing the game ends it).
/// </summary>
static class RecordCommand
{
    public const string Usage = "record [-Folder research/logs/matches] [-Every 100] [-Seconds 0]\n" +
                                "                                                 records every match into its own zip: positions.csv, players.csv (both squads: name, stats),\n" +
                                "                                                 inputs.csv (pads, keyboard), events.csv, stats.csv (stats lowered during the match),\n" +
                                "                                                 match.txt (date, exe SHA-256, the patcher's options, the moments marked with F9, beep)";

    public static int Run(Options o, string processName)
    {
        var folder = Path.GetFullPath(o.String("Folder") ?? Path.Combine(AppContext.BaseDirectory, "..", "..", "logs", "matches"));
        var every = o.Int("Every", 100);
        var seconds = o.Int("Seconds", 0);
        o.CheckAllUsed();

        using var game = GameProcess.Open(processName);
        using var run = new Sampling();
        run.Start(0, beep: false);
        Console.WriteLine($"recording the matches into {folder}; F9 in a match marks the moment. Ctrl+C to stop.");
        var recorder = new MatchRecorder(folder, every);
        recorder.MatchStarted += zip => Console.WriteLine($"match {recorder.Matches}: {zip}");
        recorder.Marked += (n, ms) => Console.WriteLine($"  mark {n} at {ms / 1000.0:F1} s");
        recorder.MatchSaved += (path, samples, why) => Console.WriteLine($"  {why}: {samples} samples -> {path}");
        recorder.Record(game, ExePath(processName), () => !run.Running(game, seconds > 0 ? seconds : double.MaxValue));
        Console.WriteLine($"{recorder.Matches} match(es) recorded");
        return 0;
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
}
