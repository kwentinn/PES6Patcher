using System.Diagnostics;
using Microsoft.Win32;
using static PES6Patcher.Core.Recording.GameLayout;

namespace Pes6Research;

/// <summary>
/// Starts a match nobody plays (CPU against CPU) through the game's menus, reading the screen and the cursor in memory before each key
/// (MenuView, mapped in game on 2026-11-25): language Français, title, MATCH, Exhibition, the keyboard's controller moved to no side,
/// the two teams picked by name (the team under the cursor is read, so a lost key or a wrong team is corrected), kits and settings as
/// they are, line-ups. A key that changes nothing on screen is sent again; a screen it cannot get past stops the run with its name and
/// its state. Launches the game when it is not running; when it runs, carries on from where it is (the title, the menus, the end of a
/// finished match), so the next match starts without closing the game. A screenshot is kept after each key when -Shots gives a folder.
/// </summary>
static class StartMatchCommand
{
    public const string Usage = "startmatch [-Fast] [-Home France] [-Away England] [-PadSide -1] [-Exe PES6.exe] [-Shots folder] [-Timeout 240] [-Window 1024x768]\n" +
                                "                                                 a CPU-vs-CPU match through the menus, read in memory; carries on\n" +
                                "                                                 from the screen the game shows (-Fast: about 37 s, the game's demo; on an open game: no key, waits for the title;\n" +
                                "                                                 -Window: starts the game in a window of that size)";

    const int Enter = 28, Down = 336;

    public static int Run(Options o, string processName)
    {
        var exe = o.String("Exe") ?? InstalledExe();
        var shots = o.String("Shots");
        var fast = o.Flag("Fast");
        var timeout = o.Int("Timeout", 240);
        var window = o.String("Window");
        var padSide = o.Int("PadSide", 0);   // -1: the keyboard keeps the home team
        var (homeName, awayName) = (o.String("Home") ?? "France", o.String("Away") ?? "England");   // two of the best sides by default
        o.CheckAllUsed();
        var home = MenuPlan.Team(homeName);
        var away = MenuPlan.Team(awayName);
        if (shots != null) Directory.CreateDirectory(shots);

        // a game closed just before can linger a few seconds as a second process: wait for it, or the wrong one is driven
        for (var i = 0; i < 60 && Process.GetProcessesByName(processName).Length > 1; i++) Thread.Sleep(250);
        if (Process.GetProcessesByName(processName).Length > 1) throw new ToolException($"{processName} runs twice: close the extra one first.");
        var running = GameProcess.IsRunning(processName);
        if (window != null && running) throw new ToolException($"{processName} already runs: -Window applies when startmatch starts the game. Close it first.");
        if (!running)
        {
            if (!File.Exists(exe)) throw new ToolException($"{exe}: not found (use -Exe)");
            if (window != null) LaunchInWindow(exe, window, processName);
            else Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = true })?.Dispose();
            Console.WriteLine($"Started {exe}.");
        }
        if (fast) return RunFast(processName, homeName, awayName, launched: !running);

        using var game = OpenWhenUp(processName);
        var clock = Stopwatch.StartNew();
        if (MenuView.Read(game) is { Mode: 8, Restart: not 7 } && InMatch(game))
            throw new ToolException("a match is being played: startmatch carries on from the menus or the end of a match, not during one.");
        Drive(game, home, away, shots, clock, timeout, padSide);
        Console.WriteLine($"Menus done in {clock.Elapsed.TotalSeconds:F0} s; waiting for the kick-off.");

        // the entrance goes by with Enter; the match is there when both keepers stand near their goals
        for (var i = 0; i < 15 && !InMatch(game); i++)
        {
            WaitFor(game, () => InMatch(game), 6, null);
            if (!InMatch(game)) SkipKey.Press(game, Enter);
        }
        if (!InMatch(game)) throw new ToolException($"no match after the menus (screen: {MenuView.Read(game)}); look at the screenshots (-Shots)");
        var carrier = game.ReadOrZero(Carrier, 1)[0];
        Console.WriteLine($"Match started in {clock.Elapsed.TotalSeconds:F0} s: {homeName} against {awayName} (carrier {carrier}).");
        return 0;
    }

    static GameProcess OpenWhenUp(string processName)
    {
        for (var i = 0; i < 240; i++)
        {
            try
            {
                var game = GameProcess.Open(processName);
                if (game.MainWindow != IntPtr.Zero && MenuView.Read(game).Mode != 0) return game;
                game.Dispose();
            }
            catch (ToolException) { }
            Thread.Sleep(250);
        }
        throw new ToolException("the game did not come up within 60 s");
    }

    /// <summary>
    /// Reads the screen, asks MenuPlan for the key, sends it and waits up to 1.5 s for the screen or a cursor to change; a key without
    /// effect (lost when the game takes the focus back, or sent while a screen is still opening) is sent again, up to 8 times.
    /// </summary>
    static void Drive(GameProcess game, (int Group, int Id) home, (int Group, int Id) away, string? shots, Stopwatch clock, int timeout, int padSide)
    {
        var lastState = "";
        var stateSince = clock.Elapsed;
        var tries = 0;
        var n = 0;
        while (true)
        {
            if (game.HasExited) throw new ToolException("the game closed");
            var v = MenuView.Read(game);
            if (v.Key != lastState)
            {
                lastState = v.Key; stateSince = clock.Elapsed; tries = 0;
            }
            var action = MenuPlan.Next(v, home, away, padSide);
            if (action == MenuAction.Done) return;
            if (clock.Elapsed.TotalSeconds > timeout) throw new ToolException($"timeout ({timeout} s), on the screen '{v.Name}' ({v})");
            if (action == MenuAction.None && v.HalfTimeMenu)
                throw new ToolException("this is half-time of a match being played: startmatch carries on from the end of a match, not during one.");
            if (action == MenuAction.None) throw new ToolException($"stopped on a screen startmatch does not know: '{v.Name}' ({v})");
            if (action == MenuAction.Wait)
            {
                if ((clock.Elapsed - stateSince).TotalSeconds > 90) throw new ToolException($"the screen '{v.Name}' did not move for 90 s ({v})");
                Thread.Sleep(200);
                continue;
            }
            if (tries >= 8) throw new ToolException($"stuck on the screen '{v.Name}': {action} sent 8 times without effect ({v})");
            if (!SkipKey.Press(game, MenuPlan.Scan(action)))
                throw new ToolException($"the game did not take the focus on the screen '{v.Name}': nothing sent. Leave the PC alone during startmatch.");
            tries++;
            Console.WriteLine($"{clock.Elapsed.TotalSeconds,5:F1} s  {v.Name,-20} {action}{(tries > 1 ? $" (again, {tries})" : "")}");
            var before = v.Key;
            WaitFor(game, () => MenuView.Read(game).Key != before, 1.5, null);
            if (shots != null)
                try { if (game.MainWindow is var w && w != IntPtr.Zero) WindowCommands.Shot(w, Path.Combine(shots, $"start-{++n:00}.png")); } catch (Exception) { }
        }
    }

    // Addresses of the fast path (read in Ghidra and validated in game on 2026-11-19, see the vault note "Matches sans surveillance"):
    const uint GameMode = 0x3BECC60;                 // 1 language, 2 option file, 3 logos, 4 title, 5 menus, 8 match, 0xC demo
    const uint DemoTable = 0xD4F8F0;                 // 13 entries of 12 bytes: home id, away id (dwords), settings
    const uint DemoStep = 0x3A6ADE4, MatchStep = 0x10C9938, DemoLimit = 0x9AE5E5;
    const uint ResetPad = 0x78F220;                  // function that zeroes a pad object the demo path never creates (null write after ~50 s)
    const uint LanguageStep = 0x115E124, LanguageMenuStep = 0x115E990, LanguageCursor = 0x115E980;   // language screen: its step, its menu's, the cursor
    const uint LogoCounter = 0x1031354, DemoScene = 0x3A6ADE2, DemoEntry = 0x3A6ADE1, TitleIdle = 0x3A79B50;

    static uint Mode(GameProcess game) => BitConverter.ToUInt32(game.ReadOrZero(GameMode, 4));

    /// <summary>Polls every 100 ms; false at the timeout, or an error naming <paramref name="what"/> when it is given.</summary>
    static bool WaitFor(GameProcess game, Func<bool> done, double seconds, string? what)
    {
        for (var t = 0; t < seconds * 10; t++)
        {
            if (game.HasExited) throw new ToolException($"the game closed{(what == null ? "" : $" while waiting for {what}")}");
            if (done()) return true;
            Thread.Sleep(100);
        }
        return what == null ? false : throw new ToolException($"timeout waiting for {what}");
    }

    /// <summary>
    /// The menus take 40 s of the 82 s of the slow path. Here, with no key, so that the PC can be used meanwhile: the language
    /// written in memory, the logos left to go by (Enter only if they stay), then at the title the idle counter is set to its
    /// threshold so the game starts its own demo (a CPU-vs-CPU match loaded as a real one) with the two teams written in the demo's
    /// table; the demo then plays on (mode 0xC: the match mode 8 crashes on pad objects only the menus create), its 70 s limit
    /// removed. On a game already open it waits for the title screen (a demo that ends goes back to it) and starts the next demo.
    /// </summary>
    static int RunFast(string processName, string home, string away, bool launched)
    {
        var ids = new[] { home, away }.Select(t => MenuPlan.Team(t).Id).ToArray();
        GameProcess? opened = null;
        for (var i = 0; i < 120 && opened == null; i++)
            try { opened = GameProcess.Open(processName, write: true); } catch (ToolException) { Thread.Sleep(250); }
        using var game = opened ?? throw new ToolException("the game did not start");
        void Dword(uint address, uint value) => game.Write(address, BitConverter.GetBytes(value));

        if (launched)
        {
            // the language screen, without a key (read in Ghidra): its step 0x115E124 is 3 while the menu 0x871900 runs, whose own
            // step 0x115E990 waits at 2 for the choice; 3 closes the menu and applies the language under the cursor 0x115E980
            // (1 = Français, what Down chose), as Enter does. Writing the screen's step instead left the menu drawn on the demo.
            WaitFor(game, () => Mode(game) == 1 && game.ReadU8(LanguageStep) == 3 && game.ReadU8(LanguageMenuStep) == 2, 60, "the language menu");
            Thread.Sleep(1000);
            Dword(LanguageCursor, 1);
            Dword(LanguageMenuStep, 3);
            Console.WriteLine("language: Français (written in memory, no key)");
        }

        // the demo's table holds the two teams, its scene the match (as the title's path sets them)
        void SetUpDemo()
        {
            for (var k = 0; k < 13; k++)
            {
                Dword(DemoTable + (uint)(12 * k), (uint)ids[0]);
                Dword(DemoTable + (uint)(12 * k) + 4, (uint)ids[1]);
            }
            game.Write(ResetPad, [0xC3]);
            Dword(LogoCounter, 2);
            game.Write(DemoScene, [2]);
            game.Write(DemoEntry, [0]);
        }
        bool DemoKickedOff() => Mode(game) == 0xC && game.ReadU8(DemoStep) == 8 && game.ReadU8(MatchStep) == 8;

        if (!launched && Mode(game) == 0xC)
        {
            // a demo is still playing on the open game: wait for its end (no key: a key would end it at once)
            Console.WriteLine("a demo is playing; waiting for its end");
            WaitFor(game, () => Mode(game) != 0xC, 1200, "the end of the demo being played");
        }
        // after the logos (mode 3) the game starts its idle demo by itself when no key comes: set up now, it is our match
        SetUpDemo();
        Console.WriteLine($"screen {Mode(game)}; waiting for the game's own demo, with the teams");
        if (!WaitFor(game, () => { if (Mode(game) == 3) SetUpDemo(); return DemoKickedOff() || Mode(game) == 4; }, 300, null))
            throw new ToolException($"no demo and no title screen (screen {Mode(game)})");
        if (!DemoKickedOff())
        {
            Console.WriteLine("title; starting the demo with the teams");
            Thread.Sleep(3000);
            SetUpDemo();
            Dword(TitleIdle, 3000);
        }

        WaitFor(game, DemoKickedOff, 90, "the demo to kick off");
        // the demo ends after 70 s of play: its "JLE continue" (0F 8E rel32) becomes "JMP continue" so the match lasts to the final whistle
        var jle = game.Read(DemoLimit, 6);
        if (jle[0] == 0x0F && jle[1] == 0x8E)
        {
            var jmp = BitConverter.GetBytes(BitConverter.ToInt32(jle, 2) + 1);
            game.Write(DemoLimit, [0xE9, jmp[0], jmp[1], jmp[2], jmp[3], 0x90]);
        }
        else Console.WriteLine("warning: the demo time limit was not found, the match stops after about 70 s");
        WaitFor(game, () => InMatch(game), 20, "the match");
        Thread.Sleep(3000);
        var carrier = game.ReadOrZero(Carrier, 1)[0];
        Console.WriteLine($"Match started (carrier {carrier}), {home} against {away}, no menus.");
        return 0;
    }

    static bool InMatch(GameProcess game) =>
        Math.Abs(BitConverter.ToSingle(game.ReadOrZero(Player(1) + X, 4))) > 8000 &&
        Math.Abs(BitConverter.ToSingle(game.ReadOrZero(Player(12) + X, 4))) > 8000;

    /// <summary>
    /// Starts the game in a titled window of the given size at the top left of the screen: Kitserver reads its dx.window lines from
    /// kitserver\kload.cfg when the game starts, so the file is changed for the launch and put back as soon as the window is up.
    /// </summary>
    static void LaunchInWindow(string exe, string size, string processName)
    {
        var m = System.Text.RegularExpressions.Regex.Match(size, @"^(\d+)x(\d+)$");
        if (!m.Success) throw new ToolException($"-Window {size}: expected a size like 1024x768");
        var cfg = Path.Combine(Path.GetDirectoryName(exe)!, "kitserver", "kload.cfg");
        if (!File.Exists(cfg)) throw new ToolException($"{cfg}: not found, -Window needs Kitserver");
        var original = File.ReadAllText(cfg);
        var text = original;
        foreach (var (key, value) in new[] { ("dx.window.x", "0"), ("dx.window.y", "0"), ("dx.window.width", m.Groups[1].Value),
                     ("dx.window.height", m.Groups[2].Value), ("dx.window.style", "0x10CA0000"),   // WS_VISIBLE | WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX
                     ("dx.window.exstyle", "0x0") })
        {
            var line = new System.Text.RegularExpressions.Regex($@"(?m)^#?{System.Text.RegularExpressions.Regex.Escape(key)}\s*=[^\r\n]*");
            text = line.IsMatch(text) ? line.Replace(text, $"{key} = {value}", 1) : text.TrimEnd() + Environment.NewLine + $"{key} = {value}" + Environment.NewLine;
        }
        File.WriteAllText(cfg, text);
        try
        {
            using var started = Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = true });
            for (var i = 0; i < 240; i++)
            {
                var p = Process.GetProcessesByName(processName).FirstOrDefault();
                if (p != null && p.MainWindowHandle != IntPtr.Zero) break;
                Thread.Sleep(250);
            }
        }
        finally { File.WriteAllText(cfg, original); }
        Console.WriteLine($"Window {size}; kload.cfg put back.");
    }

    static string InstalledExe()
    {
        using var key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32).OpenSubKey(@"SOFTWARE\KONAMIPES6\PES6");
        var dir = key?.GetValue("installdir") as string ?? throw new ToolException("the game's folder is not in the registry: use -Exe");
        return Path.Combine(dir, "PES6.exe");
    }
}
