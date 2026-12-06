using Pes6Research;

namespace Pes6Research.Tests;

public class MatchTrackerTests
{
    // one fake block from the raw pads (0x3A5C390) to the half byte (0x3BE148C)
    static FakeMemory Memory() => new(0x3A50000, 0x1A0000);

    static uint SlotAt(int team, int slot) => GameLayout.SquadStats + (uint)((team * GameLayout.SquadSlots + slot) * GameLayout.SquadStatsSize);

    static string[] Lines(StringWriter w) => w.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void Inputs_write_every_pad_once_then_only_the_changes()
    {
        var m = Memory();
        for (var n = 0; n < GameLayout.RawPadCount; n++)
            m.Set(GameLayout.RawPads + (uint)(n * GameLayout.RawPadSize), 0xFF, 0xFF, 0x80, 0x80, 0x80, 0x80);
        var tracker = new MatchTracker();
        var w = new StringWriter();
        tracker.Inputs(m, 0, w);
        Assert.Equal(GameLayout.RawPadCount, Lines(w).Length);
        Assert.Equal("0,0,0,128,128,128,128,00000000000000000000", Lines(w)[0]);

        w = new StringWriter();
        tracker.Inputs(m, 16, w);
        Assert.Empty(Lines(w));

        m.Set(GameLayout.RawPads, 0xEF, 0xFF, 0x80, 0x80, 0x80, 0x80, 0xFF);   // a button down (active at 0), its pressure
        tracker.Inputs(m, 32, w);
        Assert.Equal(["32,0,16,128,128,128,128,FF000000000000000000"], Lines(w));
    }

    [Fact]
    public void Sample_writes_the_events_and_the_changed_stats()
    {
        var m = Memory();
        m.Set(SlotAt(1, 2) + (uint)GameLayout.SquadStatsName, [.. "Terry"u8]);
        var players = new byte[GameLayout.PlayerCount * GameLayout.PlayerSize];
        var tracker = new MatchTracker();
        var (events, stats) = (new StringWriter(), new StringWriter());
        tracker.Sample(m, 0, players, events, stats);
        Assert.Empty(Lines(events));
        Assert.Equal(2 * GameLayout.SquadSlots, Lines(stats).Length);   // every slot at the first read

        m.Set(GameLayout.Goals, 1, 0);                                   // home scores
        m.Set(GameLayout.RestartState, 7);
        m.Set(GameLayout.MatchTimer, BitConverter.GetBytes(500));
        m.Set(SlotAt(1, 2) + FoulWatcher.TotalAt, 15, 0);                // Terry: a foul counted, then a yellow
        m.Set(SlotAt(1, 2) + FoulWatcher.YellowAt, 1);
        m.Set(SlotAt(1, 2) + (uint)GameLayout.SquadStatsCurrent + 6, 0x50);   // and his top speed lowered to 80
        players[3 * GameLayout.PlayerSize + GameLayout.Slot] = 14;       // id 4 is now slot 14
        (events, stats) = (new StringWriter(), new StringWriter());
        tracker.Sample(m, 100, players, events, stats);

        Assert.Equal([
            "100,500,0,goal,,,,,1-0,",
            "100,500,0,restart,,,,,7,goal or half-time or full time",
            "100,500,0,player_change,0,14,4,\"\",0/0,",
            "100,500,0,foul,1,2,,\"Terry\",15,result=0 fouler=0 fouled=0",
            "100,500,0,yellow,1,2,,\"Terry\",1,",
        ], Lines(events));
        var line = Assert.Single(Lines(stats));
        Assert.StartsWith("100,500,1,2,\"Terry\",0,0,0,0,80,", line);
    }
}
