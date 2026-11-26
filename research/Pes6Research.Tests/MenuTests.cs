using Pes6Research;

namespace Pes6Research.Tests;

/// <summary>Memory made of a few bytes at scattered addresses (the menus live far apart); anything else reads as zero.</summary>
sealed class SparseMemory : IGameMemory
{
    readonly Dictionary<uint, byte> bytes = [];

    public bool TryRead(uint address, byte[] buffer)
    {
        for (var i = 0; i < buffer.Length; i++) buffer[i] = bytes.GetValueOrDefault(address + (uint)i);
        return true;
    }

    public void Write(uint address, byte[] data) { for (var i = 0; i < data.Length; i++) bytes[address + (uint)i] = data[i]; }

    public void U32(uint address, int value) => Write(address, BitConverter.GetBytes(value));
    public void U16(uint address, int value) => Write(address, BitConverter.GetBytes((ushort)value));
}

public class MenuTests
{
    static readonly (int, int) France = MenuPlan.Team("France"), England = MenuPlan.Team("England");

    static MenuView Menus(int menu = 5, int level = 0, int screen = 0) =>
        new(4, 1, 2, menu, level, screen, 0, 0, 8, 6, 0, 0, 0, 0, 0xFFFF, [], 1);

    static MenuAction Next(MenuView v) => MenuPlan.Next(v, France, England);

    [Fact]
    public void Language_goes_to_French_then_Enter()
    {
        var v = Menus() with { Mode = 1, Language = 0 };
        Assert.Equal(MenuAction.Down, Next(v));
        Assert.Equal(MenuAction.Up, Next(v with { Language = 2 }));
        Assert.Equal(MenuAction.Enter, Next(v with { Language = 1 }));
    }

    [Fact]
    public void Main_menu_walks_back_to_Match_the_short_way()
    {
        var v = Menus(menu: 0, level: 0);
        Assert.Equal(MenuAction.Enter, Next(v));
        Assert.Equal(MenuAction.Up, Next(v with { MainItem = 2 }));
        Assert.Equal(MenuAction.Down, Next(v with { MainItem = 9 }));     // 11 items: from Network, down wraps to MATCH sooner
    }

    [Fact]
    public void Match_menu_picks_Exhibition_and_leaves_another_item_s_submenu()
    {
        var v = Menus(menu: 0, level: 1);
        Assert.Equal(MenuAction.Enter, Next(v));
        Assert.Equal(MenuAction.Up, Next(v with { SubItem = 1 }));
        Assert.Equal(MenuAction.Down, Next(v with { SubItem = 3 }));
        Assert.Equal(MenuAction.Esc, Next(v with { MainItem = 2 }));
    }

    [Fact]
    public void Controller_goes_to_no_side_then_OK()
    {
        var home = Menus() with { PadSide = -1, PadRow = 8 };
        Assert.Equal(MenuAction.Down, Next(home));                                   // a lost Down left the cursor on OK: not Enter
        Assert.Equal(MenuAction.Enter, Next(home with { PadRow = 0 }));               // pick the controller up
        Assert.Equal(MenuAction.Right, Next(home with { PadRow = 0, PadState = 1 })); // home -> no side
        Assert.Equal(MenuAction.Left, Next(home with { PadRow = 0, PadState = 1, PadSide = 1 }));
        Assert.Equal(MenuAction.Enter, Next(home with { PadRow = 0, PadState = 1, PadSide = 0 }));
        Assert.Equal(MenuAction.Up, Next(home with { PadRow = 0, PadSide = 0 }));     // then up to OK
        Assert.Equal(MenuAction.Enter, Next(home with { PadSide = 0 }));
        Assert.Equal(MenuAction.Wait, Next(home with { Ready = 0 }));
    }

    static readonly int[][] Groups =
    [
        [.. Enumerable.Range(0, 20)], [.. Enumerable.Range(0x14, 12)], [.. Enumerable.Range(0x20, 8)], [.. Enumerable.Range(0x28, 12)], [.. Enumerable.Range(0x34, 5)],
    ];

    [Fact]
    public void Team_select_goes_to_the_group_then_to_the_team_by_its_id()
    {
        var list = Menus(screen: 1) with { Groups = Groups };
        Assert.Equal(MenuAction.Enter, Next(list));                                    // Europe A
        Assert.Equal(MenuAction.Left, Next(list with { Group = 1 }));
        Assert.Equal(MenuAction.Up, Next(list with { Group = 5 }));                    // the clubs, below
        var grid = list with { GridIn = 1, Index = 0, Hovered = 0 };
        Assert.Equal(MenuAction.Down, Next(grid));                                     // France is index 8: two rows down
        Assert.Equal(MenuAction.Down, Next(grid with { Index = 7, Hovered = 7 }));                // end of the row above: down first
        Assert.Equal(MenuAction.Right, MenuPlan.Next(grid with { Index = 4, Hovered = 4 }, England, England));   // England, 6: same row
        Assert.Equal(MenuAction.Left, Next(grid with { Index = 9, Hovered = 9 }));
        Assert.Equal(MenuAction.Enter, Next(grid with { Index = 8, Hovered = 8 }));
        Assert.Equal(MenuAction.Esc, Next(grid with { Group = 1, Hovered = 0x14 }));   // a wrong group is left
    }

    [Fact]
    public void Away_team_uses_the_away_choice()
    {
        var away = Menus(level: 1, screen: 1) with { Groups = Groups, GridIn = 1, Index = 8, Hovered = 8 };
        Assert.Equal(MenuAction.Up, Next(away));                                       // England is index 6, one row up
        Assert.Equal(MenuAction.Enter, Next(away with { Index = 6, Hovered = 6 }));
        var spain = MenuPlan.Next(away with { Group = 0 }, France, MenuPlan.Team("Spain"));
        Assert.Equal(MenuAction.Esc, spain);                                           // Spain is in Europe B
    }

    [Fact]
    public void Loading_and_match_and_unknown_screens()
    {
        Assert.Equal(MenuAction.Wait, Next(Menus() with { Mode = 5 }));
        Assert.Equal(MenuAction.Done, Next(Menus() with { Mode = 8 }));
        Assert.Equal(MenuAction.Enter, Next(Menus() with { Mode = 0xC }));
        Assert.Equal(MenuAction.None, Next(Menus(screen: 7)));
        Assert.Equal(MenuAction.Enter, Next(Menus() with { Top = 1 }));
        Assert.Throws<ToolException>(() => MenuPlan.Team("Atlantis"));
    }

    static MenuView Result(int cursor, (int, int) teams) => Menus() with
    {
        Mode = 8, Restart = 7, Scenes = [4, 0x0C, 1, 0x0A], BreakCursor = cursor, MatchTeams = teams,
        BreakTexts = [MenuView.ReplayText, MenuView.ModeMenuText, 0xA005E, 0xA0045, 0xA0040],
    };

    [Fact]
    public void Full_time_skips_the_summary_then_replays_the_same_teams_or_goes_back_to_the_menus()
    {
        var summary = Result(0, (8, 6)) with { Scenes = [4, 0x0C, 1, 8] };
        Assert.Equal("summary", summary.Name);
        Assert.Equal(MenuAction.Esc, Next(summary));
        Assert.Equal(MenuAction.Wait, Next(summary with { Scenes = [4, 0x0C, 1, 1] }));      // the whistle, before it
        Assert.Equal("Result", Result(0, (8, 6)).Name);
        Assert.Equal(MenuAction.Enter, Next(Result(0, (8, 6))));                               // Replay this match: France - England again
        Assert.Equal(MenuAction.Up, Next(Result(2, (8, 6))));
        Assert.Equal(MenuAction.Down, Next(Result(0, (0x1A, 0x2D))));                          // other teams: To the Mode menu, entry 1
        Assert.Equal(MenuAction.Enter, Next(Result(1, (0x1A, 0x2D))));
        Assert.Equal(MenuAction.Enter, Next(Result(0, (8, 6)) with { Scenes = [4, 0x0C, 2, 0] }));
    }

    [Fact]
    public void A_match_or_the_half_time_menu_is_not_the_Result_screen()
    {
        Assert.Equal(MenuAction.Done, Next(Result(0, (8, 6)) with { Restart = 0, Scenes = [4, 1, 0, 0] }));
        var halfTime = Result(0, (8, 6)) with { Scenes = [4, 0x0C, 2, 0], BreakTexts = [MenuView.SecondHalfText, 0xC0004, 0xA0045, 0xA0040, 0xC0018] };
        Assert.Equal("half-time menu", halfTime.Name);
        Assert.Equal(MenuAction.None, Next(halfTime));                                           // startmatch stops: a match is being played
        Assert.Equal(MenuAction.None, Next(halfTime with { Scenes = [4, 0x0C, 1, 0x0A] }));
        Assert.Equal(MenuAction.Done, Next(Result(0, (8, 6)) with { Scenes = [0, 2, 1, 0] }));   // a new match loading, the block still filled
    }

    [Fact]
    public void Read_finds_the_team_under_the_away_cursor_in_its_grid()
    {
        var m = new SparseMemory();
        m.U32(MenuView.GameMode, 4);
        m.U16(MenuView.TopState, 2);
        m.U16(MenuView.MenuState, 5);
        m.U16(MenuView.MenuLevel, 1);
        m.U32(MenuView.ExhibitionScreen, 1);
        m.U32(MenuView.TeamsReady, 2);
        const uint w = 0x12000000;
        m.U32(MenuView.HomeGrid + 4, (int)w);
        m.U32(w + 0x190C, 1);
        m.U32(w + 0x1910, 5);
        m.U32(w + 0x1914, 3);
        m.U16(MenuView.HoveredTeam + 2, 0x2D);
        for (var g = 0; g < MenuView.GroupCount; g++)
            for (var i = 0; i < 20; i++)
                m.U32(w + 0x1944 + (uint)((g * MenuView.GroupLength + i) * 4), i < Groups[g].Length ? Groups[g][i] : 0xFFFF);

        var v = MenuView.Read(m);
        Assert.Equal("away team select", v.Name);
        Assert.Equal((1, 3, 5, 0x2D), (v.GridIn, v.Group, v.Index, v.Hovered));
        Assert.Equal(Groups[3], v.Groups[3]);
        Assert.Equal(MenuAction.Enter, MenuPlan.Next(v, France, MenuPlan.Team("Brazil")));
        Assert.Equal(MenuAction.Left, MenuPlan.Next(v, France, MenuPlan.Team("Argentina")));
    }
}
