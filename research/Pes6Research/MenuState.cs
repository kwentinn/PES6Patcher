namespace Pes6Research;

/// <summary>
/// The screen the game shows on the way to an Exhibition match, read from memory (mapped in game on 2026-11-25, see the vault note
/// "Matches sans surveillance"): the game mode, the menu state of mode 4 (title and all the Exhibition menus), the cursors, and on the
/// team select screen the grid of the side that chooses and the id of the team under its cursor.
/// </summary>
sealed record MenuView(uint Mode, int Language, int Top, int Menu, int Level, int Screen, int MainItem, int SubItem, int PadRow,
                       int PadState, int PadSide, int GridIn, int Group, int Index, int Hovered, int[][] Groups, int Ready)
{
    /// <summary>In mode 8: the restart state (7 = goal, half-time, full time), the scene counters (level 0 to 3), the menu of the half-time and
    /// Result screens (cursor and the text id of each entry, a block left filled after the menu closes) and the two teams of the match.</summary>
    public int Restart { get; init; }
    public byte[] Scenes { get; init; } = new byte[4];
    public int BreakCursor { get; init; }
    public int[] BreakTexts { get; init; } = [];
    public (int Home, int Away) MatchTeams { get; init; }

    public const uint RestartState = 0x3BE0AA4, SceneCounters = 0x10104C0, BreakMenuCursor = 0x10D2D78, BreakMenuCount = 0x10D2D80, BreakMenuTexts = 0x10D2DA8;
    public const int ReplayText = 0xC0013, ModeMenuText = 0xC0018, SecondHalfText = 0xA0041;

    public const uint GameMode = 0x3BECC60, LanguageCursor = 0x115E980, TopState = 0x3A79AD0, MenuState = 0x3A79AD2, MenuLevel = 0x3A79AD6;
    public const uint ExhibitionScreen = 0x3A79B00, MainCursor = 0x3A70CA8, SubCursor = 0x3A79B44, PadRowCursor = 0x3A70D4C, Pad0 = 0xD537F8;
    public const uint HomeGrid = 0x3BE6310, HoveredTeam = 0x3BE0940, PadReady = 0x3A70D4E, TeamsReady = 0x3A7B830;
    public const int GroupCount = 5, GroupLength = 0x129;

    /// <summary>The national groups in the order of the team select screen (cursor values 0-4).</summary>
    public static readonly string[] GroupNames = ["Europe A", "Europe B", "Africa", "Americas", "Asia-Oceania"];

    public static MenuView Read(IGameMemory m)
    {
        int U32(uint a) => BitConverter.ToInt32(m.ReadOrZero(a, 4));
        int U16(uint a) => BitConverter.ToUInt16(m.ReadOrZero(a, 2));
        var mode = (uint)U32(GameMode);
        var screen = U32(ExhibitionScreen);
        var level = U16(MenuLevel);
        var pad = m.ReadOrZero(Pad0, 2);
        // on team select the level word is the side that chooses (0 home, 1 away); each side has its own grid object
        int gridIn = 0, group = 0, index = 0, hovered = 0xFFFF;
        int[][] groups = [];
        var menu = U16(MenuState);
        if (mode == 4 && menu == 5 && screen == 1 && level is 0 or 1)
        {
            var w = (uint)U32(HomeGrid + 4 * (uint)level);
            gridIn = U32(w + 0x190C);
            index = U32(w + 0x1910);
            group = U32(w + 0x1914);
            hovered = U16(HoveredTeam + 2 * (uint)level);
            var lists = m.ReadOrZero(w + 0x1944, GroupCount * GroupLength * 4);
            groups = Enumerable.Range(0, GroupCount)
                .Select(g => Enumerable.Range(0, 20).Select(i => (int)BitConverter.ToUInt16(lists, (g * GroupLength + i) * 4)).TakeWhile(id => id != 0xFFFF).ToArray())
                .ToArray();
        }
        var ready = screen switch { 0 => m.ReadOrZero(PadReady, 1)[0] == 2 ? 1 : 0, 1 => U32(TeamsReady) == 2 ? 1 : 0, _ => 1 };
        var count = Math.Clamp(U32(BreakMenuCount), 0, 8);
        return new MenuView(mode, U32(LanguageCursor), U16(TopState), menu, level, screen, U32(MainCursor), U32(SubCursor),
                            U16(PadRowCursor), pad[0], (sbyte)pad[1], gridIn, group, index, hovered, groups, ready)
        {
            Restart = m.ReadOrZero(RestartState, 1)[0],
            Scenes = m.ReadOrZero(SceneCounters, 4),
            BreakCursor = U32(BreakMenuCursor),
            BreakTexts = [.. Enumerable.Range(0, count).Select(i => U32(BreakMenuTexts + 4 * (uint)i))],
            MatchTeams = (U16(HoveredTeam), U16(HoveredTeam + 2)),
        };
    }

    /// <summary>The summary that waits for Esc (scenes 04 0C 01 08): at full time, and sometimes at half-time too (seen 2026-11-26).</summary>
    public bool Summary => Mode == 8 && Restart == 7 && Scenes is [4, 0x0C, 1, 8];

    /// <summary>The half-time menu (Start the second half...): same scenes as the Result menu, its first entry "Start the second half".</summary>
    public bool HalfTimeMenu => Mode == 8 && Restart == 7 && (Scenes is [4, 0x0C, 1, 0x0A] or [4, 0x0C, 2, _]) &&
                                BreakTexts.FirstOrDefault() == SecondHalfText;

    /// <summary>The Result screen's menu (Replay this match, To the Mode menu...): scenes 04 0C 01 0A or 04 0C 02, its first entry "Replay".</summary>
    public bool ResultMenu => Mode == 8 && Restart == 7 && (Scenes is [4, 0x0C, 1, 0x0A] or [4, 0x0C, 2, _]) &&
                              BreakTexts.FirstOrDefault() == ReplayText;

    /// <summary>The screen's name, for the progress lines and the failure message.</summary>
    public string Name => Mode switch
    {
        1 => "language",
        2 => "option file loading",
        3 => "press a key",
        4 when Top == 1 => "title (press start)",
        4 when Menu == 0 && Level == 0 => "main menu",
        4 when Menu == 0 => "Match menu",
        4 when Menu == 5 && Screen == 0 => "player settings",
        4 when Menu == 5 && Screen == 1 => Level == 0 ? "home team select" : "away team select",
        4 when Menu == 5 && Screen == 4 => "kits",
        4 when Menu == 5 && Screen == 5 => "match settings",
        4 => $"menus (state {Top}/{Menu}, screen {Screen})",
        5 => "match loading / line-ups",
        8 when Summary => "summary",
        8 when HalfTimeMenu => "half-time menu",
        8 when ResultMenu => "Result",
        8 => "match",
        0xC => "demo",
        _ => $"mode {Mode:X}",
    };

    /// <summary>What changes when a key takes effect (cursor or screen): the driver re-sends a key that changed none of it.</summary>
    public string Key => $"{Mode}|{Language}|{Top}|{Menu}|{Level}|{Screen}|{MainItem}|{SubItem}|{PadRow}|{PadState}|{PadSide}|{GridIn}|{Group}|{Index}|" +
                         $"{Convert.ToHexString(Scenes)}|{BreakCursor}";

    public override string ToString() =>
        $"{Name}: mode {Mode:X} lang {Language} top {Top} menu {Menu} level {Level} screen {Screen} main {MainItem} sub {SubItem} " +
        $"pad row {PadRow} state {PadState} side {PadSide} grid {GridIn} group {Group} index {Index} team {(Hovered == 0xFFFF ? "-" : $"0x{Hovered:X}")} ready {Ready} " +
        $"restart {Restart} scenes {Convert.ToHexString(Scenes)} break menu {BreakCursor} [{string.Join(" ", BreakTexts.Select(t => $"{t:X}"))}]";
}

/// <summary>What the driver does next on a screen.</summary>
enum MenuAction { None, Wait, Done, Enter, Esc, Up, Down, Left, Right }

static class MenuPlan
{
    /// <summary>
    /// The national teams by name: (group of the team select screen, team id). Ids read on the screen on 2026-11-25; Europe A's ids are
    /// its grid order (0 Austria ... 0x13 Portugal).
    /// </summary>
    public static readonly Dictionary<string, (int Group, int Id)> Teams = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Austria"] = (0, 0), ["Belgium"] = (0, 1), ["Bulgaria"] = (0, 2), ["Croatia"] = (0, 3), ["Czech"] = (0, 4), ["Denmark"] = (0, 5),
        ["England"] = (0, 6), ["Finland"] = (0, 7), ["France"] = (0, 8), ["Germany"] = (0, 9), ["Greece"] = (0, 0xA), ["Hungary"] = (0, 0xB),
        ["Ireland"] = (0, 0xC), ["Italy"] = (0, 0xD), ["Latvia"] = (0, 0xE), ["Netherlands"] = (0, 0xF), ["NorthernIreland"] = (0, 0x10),
        ["Norway"] = (0, 0x11), ["Poland"] = (0, 0x12), ["Portugal"] = (0, 0x13),
        ["Romania"] = (1, 0x14), ["Russia"] = (1, 0x15), ["Scotland"] = (1, 0x16), ["SerbiaMontenegro"] = (1, 0x17), ["Slovakia"] = (1, 0x18),
        ["Slovenia"] = (1, 0x19), ["Spain"] = (1, 0x1A), ["Sweden"] = (1, 0x1B), ["Switzerland"] = (1, 0x1C), ["Turkey"] = (1, 0x1D),
        ["Ukraine"] = (1, 0x1E), ["Wales"] = (1, 0x1F),
        ["CostaRica"] = (3, 0x28), ["Mexico"] = (3, 0x29), ["Trinidad"] = (3, 0x2A), ["USA"] = (3, 0x2B), ["Argentina"] = (3, 0x2C),
        ["Brazil"] = (3, 0x2D), ["Chile"] = (3, 0x2E), ["Colombia"] = (3, 0x2F), ["Ecuador"] = (3, 0x30), ["Paraguay"] = (3, 0x31),
        ["Peru"] = (3, 0x32), ["Uruguay"] = (3, 0x33),
    };

    public static (int Group, int Id) Team(string name) => Teams.TryGetValue(name, out var t) ? t
        : throw new ToolException($"unknown team '{name}': one of {string.Join(", ", Teams.Keys)}");

    const int French = 1, MatchItem = 0, Exhibition = 0, OkRow = 8;

    /// <summary>The entry taken in the Match sub-menu: 0 Exhibition (default), 3 Tirs au but (penalty shoot-out, startmatch -Shootout).</summary>
    public static int MatchSubItem = Exhibition;

    /// <summary>
    /// The next key toward an Exhibition match with nobody at the controls (the keyboard's controller on no side), <paramref name="home"/>
    /// against <paramref name="away"/>; Wait while a screen loads or is not ready, Done in mode 8; None on a screen that is not mapped.
    /// </summary>
    public static MenuAction Next(MenuView v, (int Group, int Id) home, (int Group, int Id) away)
    {
        switch (v.Mode)
        {
            case 1: return v.Language == French ? MenuAction.Enter : v.Language < French ? MenuAction.Down : MenuAction.Up;
            case 2: return MenuAction.Wait;
            case 3: return MenuAction.Enter;
            case 5: return MenuAction.Wait;
            case 8:
                // full time: Esc ends the summary; on the Result screen "Replay this match" keeps the teams (mode 5 then a new match),
                // "To the Mode menu" goes back to the main menu (mode 4) for other teams. Anything else in mode 8 is a match.
                if (v.Summary) return MenuAction.Esc;
                if (v.Restart == 7 && v.Scenes is [4, 0x0C, 1, < 8]) return MenuAction.Wait;    // the whistle, before the summary
                if (v.HalfTimeMenu) return MenuAction.None;   // a match being played: not the end of one
                if (!v.ResultMenu) return MenuAction.Done;
                var wanted = Array.IndexOf(v.BreakTexts, v.MatchTeams == (home.Id, away.Id) ? MenuView.ReplayText : MenuView.ModeMenuText);
                if (wanted < 0) return MenuAction.None;
                return v.BreakCursor == wanted ? MenuAction.Enter : v.BreakCursor > wanted ? MenuAction.Up : MenuAction.Down;
            case 0xC: return MenuAction.Enter;      // the title's demo: a key ends it
            case 4: break;
            default: return MenuAction.None;
        }
        if (v.Top == 1) return MenuAction.Enter;
        if (v.Top != 2) return MenuAction.Wait;     // fades in and out of the menus
        if (v.Menu == 0)
        {
            if (v.Level == 0) return v.MainItem == MatchItem ? MenuAction.Enter : v.MainItem <= 5 ? MenuAction.Up : MenuAction.Down;   // 11 items, wrapping
            if (v.MainItem != MatchItem) return MenuAction.Esc;
            return v.SubItem == MatchSubItem ? MenuAction.Enter : (MatchSubItem - v.SubItem + 4) % 4 <= 2 ? MenuAction.Down : MenuAction.Up;   // 4 items, wrapping
        }
        if (v.Menu != 5) return MenuAction.Wait;
        if (v.Ready == 0) return MenuAction.Wait;
        switch (v.Screen)
        {
            case 0:
                // the controller is moved on its row (state 1) with Left/Right; -1 home, 0 no side, 1 away
                if (v.PadState == 1) return v.PadSide < 0 ? MenuAction.Right : v.PadSide > 0 ? MenuAction.Left : MenuAction.Enter;
                if (v.PadSide != 0) return v.PadRow == 0 ? MenuAction.Enter : MenuAction.Down;
                return v.PadRow == OkRow ? MenuAction.Enter : MenuAction.Up;
            case 1:
                return TeamKey(v, v.Level == 0 ? home : away);
            case 4: case 5:
                return MenuAction.Enter;            // kits and match settings as they are
            default:
                return MenuAction.None;
        }
    }

    static MenuAction TeamKey(MenuView v, (int Group, int Id) want)
    {
        if (v.GridIn == 0)
        {
            // the group list: the four first groups on a row (Left/Right wrap among them), the fifth and the clubs below
            if (v.Group >= 4) return MenuAction.Up;
            if (v.Group == want.Group) return MenuAction.Enter;
            return (want.Group - v.Group + 4) % 4 <= 2 ? MenuAction.Right : MenuAction.Left;
        }
        if (v.Group != want.Group) return MenuAction.Esc;
        if (v.Hovered == want.Id) return MenuAction.Enter;
        var list = v.Groups.ElementAtOrDefault(want.Group) ?? [];
        var target = Array.IndexOf(list, want.Id);
        if (target < 0) return MenuAction.None;     // the team is not in that group on this screen
        // a grid of 4 per row
        if (target / 4 != v.Index / 4) return target / 4 > v.Index / 4 ? MenuAction.Down : MenuAction.Up;
        return target > v.Index ? MenuAction.Right : MenuAction.Left;
    }

    public static int Scan(MenuAction a) => a switch
    {
        MenuAction.Enter => 28, MenuAction.Esc => 1, MenuAction.Up => 328, MenuAction.Down => 336, MenuAction.Left => 331, MenuAction.Right => 333,
        _ => throw new ArgumentException($"no key for {a}"),
    };
}

/// <summary>Logs the menu state each time it changes (read only): to map the screens while someone, or <c>key</c>, walks the menus.</summary>
static class MenusCommand
{
    public const string Usage = "menus [-Seconds 60] [-Every 100]                 logs the screen and the cursors of the menus when they change";

    public static int Run(Options o, string processName)
    {
        var seconds = o.Int("Seconds", 60);
        var every = o.Int("Every", 100);
        o.CheckAllUsed();
        using var game = GameProcess.Open(processName);
        var last = "";
        var start = Environment.TickCount64;
        while (Environment.TickCount64 - start < seconds * 1000L && !game.HasExited)
        {
            var line = MenuView.Read(game).ToString();
            if (line != last) Console.WriteLine($"{(Environment.TickCount64 - start) / 1000.0,7:F1} {line}");
            last = line;
            Thread.Sleep(every);
        }
        return 0;
    }
}
