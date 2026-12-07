using PES6Patcher.Core;
using PES6Patcher.Core.Recording;

namespace PES6Patcher;

/// <summary>
/// The match recording of the Recording page, for the whole run of the patcher (the window is rebuilt on a change of language or
/// theme, a match being recorded is not cut): a thread of its own runs <see cref="MatchRecorder"/> while the box is ticked. The choice
/// is kept in %LOCALAPPDATA%\PES6Patcher (off by default); the matches go to Documents\PES6 Patcher\Matches.
/// </summary>
internal static class MatchRecording
{
    private static readonly string File_ = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PES6Patcher", "recording.txt");

    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PES6 Patcher", "Matches");

    private static Thread? _thread;
    private static CancellationTokenSource? _stop;

    /// <summary>What the recorder does, null when it is off.</summary>
    public static RecorderState? State { get; private set; }

    /// <summary>The last match saved in this run (its zip), or null.</summary>
    public static string? LastSaved { get; private set; }

    /// <summary>Raised on the recorder's thread when <see cref="State"/> or <see cref="LastSaved"/> changes.</summary>
    public static event Action? Changed;

    public static bool Enabled => _thread != null;

    public static bool LoadEnabled()
    {
        try { return File.Exists(File_) && File.ReadAllText(File_).Trim() == "on"; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>Switches the recording on or off and keeps the choice.</summary>
    public static void SetEnabled(bool on)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
            File.WriteAllText(File_, on ? "on" : "off");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        if (on) Start(); else Stop();
    }

    public static void Start()
    {
        if (_thread != null) return;
        var stop = _stop = new CancellationTokenSource();
        var recorder = new MatchRecorder(Folder);
        recorder.StateChanged += s => { State = s; Changed?.Invoke(); };
        recorder.MatchSaved += (path, _, _) => { LastSaved = path; Changed?.Invoke(); };
        _thread = new Thread(() => recorder.RunWhileGameRuns(Path.GetFileNameWithoutExtension(GameInstall.DefaultExe), stop.Token))
        {
            IsBackground = true, Name = "Match recording",
        };
        _thread.Start();
    }

    /// <summary>Stops the recording; a match being recorded is closed and zipped first.</summary>
    public static void Stop()
    {
        if (_thread == null) return;
        _stop!.Cancel();
        _thread.Join(TimeSpan.FromSeconds(30));
        _stop.Dispose();
        (_thread, _stop) = (null, null);
        State = null;
        Changed?.Invoke();
    }
}
