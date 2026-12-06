using Pes6Research;

namespace Pes6Research.Tests;

public class RecordTests
{
    [Fact]
    public void The_squads_give_name_foot_and_stats_of_every_slot()
    {
        var m = new FakeMemory(GameLayout.SquadStats, 2 * GameLayout.SquadSlots * GameLayout.SquadStatsSize);
        // team 1, slot 3: strong foot bit set, top speed (+0x6) 0x3F with the high bit set, a UTF-8 name with a quote
        var at = GameLayout.SquadStats + (uint)((1 * GameLayout.SquadSlots + 3) * GameLayout.SquadStatsSize);
        m.Set(at, 0x01);
        m.Set(at + 6, 0xBF);
        m.Set(at + (uint)GameLayout.SquadStatsName, [.. System.Text.Encoding.UTF8.GetBytes("Tré\"zé"), 0, (byte)'x']);
        var w = new StringWriter();
        RecordCommand.WriteSquads(m, w);
        var lines = w.ToString().TrimEnd().Split(Environment.NewLine);
        Assert.Equal(1 + 2 * GameLayout.SquadSlots, lines.Length);
        Assert.StartsWith("team,slot,name,foot,attack,defence,balance,stamina,top_speed,", lines[0]);
        var line = lines[1 + GameLayout.SquadSlots + 3];
        Assert.StartsWith("1,3,\"Tré\"\"zé\",1,0,0,0,0,63,", line);
        Assert.EndsWith(",010000000000BF" + new string('0', (0x2C - 7) * 2), line);   // the raw bytes, high bits kept
    }
}
