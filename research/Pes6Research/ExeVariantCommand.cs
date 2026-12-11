using System.Globalization;
using System.Text;
using PES6Patcher.Core;
using PES6Patcher.Core.Patching;

namespace Pes6Research;

/// <summary>
/// An A/B patch for options already in the installed exe: rebuilds the exe from its original with the settings of its
/// PES6.exe.patcher.ini (checked equal to the installed exe byte for byte), then with some options changed (-Set SpeedGap=100,...),
/// and writes the bytes that differ as a patches.json entry (original = the installed exe, patched = the variant). Written in the
/// running game, it gives the variant without reinstalling: in ab, A = the installed exe, B = the variant.
/// </summary>
static class ExeVariantCommand
{
    public const string Usage = "exevariant -Set SpeedGap=100,AccelerationGap=False [-Add] [-SkipCheck] [-Out exe file] [-Name name] [-About text] [-Folder game folder]\n" +
                                "                                                 patches.json entry turning the installed exe into the same build with some\n" +
                                "                                                 options changed (PatchOptions names), checked against the installed exe;\n" +
                                "                                                 -Add: for an option turned on, also its hooks over game bytes no other\n" +
                                "                                                 option touched and its caves in padding still free in the installed exe";

    public static int Run(Options o, string _)
    {
        var sets = o.List("Set");
        var name = o.String("Name") ?? "variant";
        var about = o.String("About") ?? "";
        var folder = o.String("Folder") ?? InstalledFolder();
        var add = o.Flag("Add");
        var skipCheck = o.Flag("SkipCheck");
        var outFile = o.String("Out");
        o.CheckAllUsed();
        if (sets.Count == 0) throw new ToolException("-Set is required (PatchOptions names, e.g. SpeedGap=100)");

        var game = new GameInstall(folder);
        var original = game.ReadOriginalExe();
        var installed = File.ReadAllBytes(game.Exe);
        var record = ReadRecord(game.PatchRecordFile);
        var options = OptionsFrom(record);
        // some options write the patcher's texts into the exe (the close dribbling switch's message): rebuild in each of its languages
        if (!skipCheck && !Languages().Any(language =>
            {
                CultureInfo.CurrentUICulture = language;
                return ExePatcher.Build(original, options).AsSpan().SequenceEqual(installed);
            }))
            throw new ToolException("the exe rebuilt from the saved settings differs from the installed exe: settings mapping out of date?");

        var variant = ExePatcher.Build(original, With(options, sets));
        if (outFile != null)
        {
            File.WriteAllBytes(outFile, variant);   // the built exe itself, next to nothing: the installed exe is not touched
            Console.Error.WriteLine($"{outFile}: {variant.Length} bytes, {variant.Where((b, i) => i < installed.Length && b != installed[i]).Count()} bytes differ from the installed exe");
            return 0;
        }
        if (variant.Length != installed.Length) throw new ToolException("the variant has another size: cannot be written in memory");
        var pe = new PeFile(game.Exe);
        var entries = new StringBuilder();
        var count = 0; var moved = 0;
        for (var i = 0; i < installed.Length;)
        {
            if (installed[i] == variant[i]) { i++; continue; }
            var start = i;
            // join differences less than 8 bytes apart into one range
            for (var gap = 0; i < installed.Length && gap < 8; i++) gap = installed[i] == variant[i] ? gap + 1 : 0;
            var end = i >= installed.Length ? installed.Length : i - 8;
            while (end > start && installed[end - 1] == variant[end - 1]) end--;
            // only the hooks the variant takes out (its bytes are the original game's): the caves of the other options move
            // when one is left out, and rewriting them in the running game is not needed for an A/B
            // (padding 0xCC in the original exe is cave space: another option's code may sit there in the installed exe)
            // (beyond the original's end: the section the patcher adds for its caves)
            // -Add: an option turned on writes its hook over game bytes no other option touched (installed = original), and its cave
            // (allocated last, so the other caves stay) in padding still free in the installed exe
            bool inFile = end <= original.Length;
            bool padding = inFile && original.AsSpan(start, end - start).IndexOfAnyExcept((byte)0xCC) < 0;
            bool takenOut = inFile && !padding && variant.AsSpan(start, end - start).SequenceEqual(original.AsSpan(start, end - start));
            bool added = add && inFile && (padding ? installed.AsSpan(start, end - start).IndexOfAnyExcept((byte)0xCC) < 0
                : installed.AsSpan(start, end - start).SequenceEqual(original.AsSpan(start, end - start)));
            if (!takenOut && !added) { moved++; i = end; continue; }
            var s = pe.SectionAtOffset(start) ?? throw new ToolException($"offset 0x{start:X} is outside the sections");
            if (count++ > 0) entries.Append(",\n");
            entries.Append($"      {{ \"address\": \"0x{pe.VirtualAddress(s, start):X}\", \"original\": \"{Hex(installed, start, end)}\", \"patched\": \"{Hex(variant, start, end)}\" }}");
            i = end;
        }
        if (count == 0) throw new ToolException("no difference: these settings give the installed exe");
        Console.WriteLine($"  \"{name}\": {{\n    \"about\": \"{about.Replace("\"", "'")} Built by pes6r exevariant -Set {string.Join(",", sets)} from the installed exe's settings. In ab: A = installed exe, B = variant. Specific to that installed exe.\",\n    \"bytes\": [\n{entries}\n    ]\n  }},");
        Console.Error.WriteLine($"{count} hook range(s) back to the game's bytes ({moved} moved cave range(s) left as installed); the installed exe was rebuilt identically from its settings");
        return 0;
    }

    /// <summary>English, then every language the patcher has a translation for (a satellite folder next to pes6r).</summary>
    static IEnumerable<CultureInfo> Languages() =>
        new[] { "en" }.Concat(Directory.GetDirectories(AppContext.BaseDirectory)
            .Where(d => File.Exists(Path.Combine(d, "PES6Patcher.Core.resources.dll"))).Select(Path.GetFileName)!)
        .Select(name => CultureInfo.GetCultureInfo(name!));

    static string Hex(byte[] b, int from, int to) => string.Join(" ", b[from..to].Select(x => x.ToString("X2")));

    static Dictionary<string, string> ReadRecord(string path)
    {
        if (!File.Exists(path)) throw new ToolException($"{path}: not found");
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadAllLines(path))
        {
            var eq = line.IndexOf('=');
            if (line.TrimStart().StartsWith(';') || eq <= 0) continue;
            values[line[..eq].Trim()] = line[(eq + 1)..].Trim();
        }
        return values;
    }

    /// <summary>The PatchOptions the patcher builds from these settings (Gameplay on): each parameter by its name, Half from the resolution, the team shape factors from Spread;
    /// a Debug flag only counts when its option changes something, as in Installer.Apply. The byte check against the installed exe
    /// catches any difference.</summary>
    static PatchOptions OptionsFrom(Dictionary<string, string> r)
    {
        var ctor = typeof(PatchOptions).GetConstructors().Single();
        var args = ctor.GetParameters().Select(p =>
        {
            if (p.Name == "Half") return (object?)(int)Math.Round(224.0 * int.Parse(r["Width"], CultureInfo.InvariantCulture) / int.Parse(r["Height"], CultureInfo.InvariantCulture));
            if (p.Name == "LobPower") return int.Parse(r["ShotAccuracy"], CultureInfo.InvariantCulture) < 100 ? Parse(r["LobPower"], p.ParameterType) : 100;
            // the spread option also sets the team shape factors (Installer.Apply: spacing)
            bool spacing = int.Parse(r["Spread"], CultureInfo.InvariantCulture) > 0;
            if (p.Name == "CentralWidth") return spacing ? PatchOptions.DefaultCentralWidth : 100;
            if (p.Name == "FullbackWidth") return spacing ? PatchOptions.DefaultFullbackWidth : 100;
            if (p.Name == "MarkingWidth") return spacing ? PatchOptions.DefaultMarkingWidth : 100;
            return r.TryGetValue(p.Name!, out var text) ? Parse(text, p.ParameterType) : p.DefaultValue;
        }).ToArray();
        return Normalize((PatchOptions)ctor.Invoke(args));
    }

    static PatchOptions Normalize(PatchOptions options)
    {
        bool On(string debug, bool active) => active && options.GetType().GetProperty(debug)!.GetValue(options) is true;
        return options with
        {
            FreeKickDebug = On("FreeKickDebug", options.FreeKick), ShotPowerDebug = On("ShotPowerDebug", options.ShotPower < 100),
            ShotAccuracyDebug = On("ShotAccuracyDebug", options.ShotAccuracy < 100), SpreadDebug = On("SpreadDebug", options.Spread > 0),
            SpeedGapDebug = On("SpeedGapDebug", options.SpeedGap != 100), SprintTurnDebug = On("SprintTurnDebug", options.SprintTurn > 0),
            TackleDebug = On("TackleDebug", options.Tackle != 100), PassLeadDebug = On("PassLeadDebug", options.PassLead < 100),
            CloseDribbleStrengthDebug = On("CloseDribbleStrengthDebug", options.CloseDribble), HeadersDebug = On("HeadersDebug", options.Headers < 100),
            SuperShotDebug = On("SuperShotDebug", options.SuperShot > 0),
        };
    }

    static PatchOptions With(PatchOptions options, IEnumerable<string> sets)
    {
        var ctor = typeof(PatchOptions).GetConstructors().Single();
        var ps = ctor.GetParameters();
        var args = ps.Select(p => typeof(PatchOptions).GetProperty(p.Name!)!.GetValue(options)).ToArray();
        foreach (var set in sets)
        {
            var eq = set.IndexOf('=');
            var i = eq > 0 ? Array.FindIndex(ps, p => string.Equals(p.Name, set[..eq], StringComparison.OrdinalIgnoreCase)) : -1;
            if (i < 0) throw new ToolException($"-Set {set}: not a PatchOptions parameter (Name=value)");
            args[i] = Parse(set[(eq + 1)..], ps[i].ParameterType);
        }
        return Normalize((PatchOptions)ctor.Invoke(args));
    }

    static object Parse(string text, Type t) =>
        t == typeof(bool) ? bool.Parse(text) : t == typeof(int) ? int.Parse(text, CultureInfo.InvariantCulture) : throw new ToolException($"{t.Name}: unsupported");

    static string InstalledFolder()
    {
        using var key = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry32)
            .OpenSubKey(@"SOFTWARE\KONAMIPES6\PES6");
        return key?.GetValue("installdir") as string ?? throw new ToolException("the game's folder is not in the registry: use -Folder");
    }
}
