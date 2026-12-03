namespace Pes6Research;

/// <summary>
/// Forces the referee of the running match (#87): the foul code reads the match's referee record at 0x1018120, a copy of the record of
/// the table (0xBEB5C8 + id * 0x68, copied when the match loads), so writing another record there changes the referee at once. Without
/// -Id / -Name it only shows the referee of the match.
/// </summary>
static class RefereeCommand
{
    public const uint Table = 0xBEB5C8;
    public const int RecordSize = 0x68;
    static readonly (int Id, string Name)[] Menu = [(0, "Mario"), (10, "Martin"), (20, "Jose"), (30, "Johann"), (39, "Francois"), (49, "Johan"), (69, "Alverto"), (72, "Cart"), (74, "Piere"), (78, "Kazuki")];

    public const string Usage = "referee [-Name Kazuki | -Id 78]\n" +
                                "                                                 shows the referee of the match; with -Name (Mario, Martin, Jose, Johann, Francois, Johan, Alverto, Cart, Piere, Kazuki) or -Id, copies that referee's record of the table into the match's (0x1018120)";

    public static string NameOf(int id) => Menu.FirstOrDefault(m => m.Id == id).Name ?? $"#{id}";

    public static int Run(Options o, string processName)
    {
        var name = o.String("Name");
        var id = o.Int("Id", -1);
        o.CheckAllUsed();
        if (name != null)
        {
            var found = Menu.Where(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (found.Count == 0) throw new ToolException($"-Name: one of {string.Join(", ", Menu.Select(m => m.Name))}");
            id = found[0].Id;
        }
        if (id is < -1 or > 80) throw new ToolException("-Id: 0 to 80 (the game's table has 81 referees)");

        using var game = GameProcess.Open(processName, write: id >= 0);
        if (id >= 0)
        {
            var record = game.Read((uint)(Table + id * RecordSize), RecordSize);
            if ((record[0] | record[1] << 8) != id) throw new ToolException($"the table's record {id} does not carry its id: wrong table address (another exe?)");
            game.Write(FoulWatcher.MatchReferee, record);
        }
        Console.WriteLine(FoulWatcher.Referee(game));
        return 0;
    }
}
