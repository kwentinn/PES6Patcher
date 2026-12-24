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

    /// <summary>The block of the match state plus the ball (its pointer lives far below, at 0xBCCE94).</summary>
    sealed class WithBall(FakeMemory state, FakeMemory ball) : IMemoryReader
    {
        public bool TryRead(uint address, byte[] buffer) => ball.TryRead(address, buffer) || state.TryRead(address, buffer);
    }

    [Fact]
    public void Kicks_write_one_event_for_each_jump_of_the_ball_s_speed_while_nobody_has_it()
    {
        var m = Memory();
        var b = new FakeMemory(0xBCC000, 0x2000);                        // the pointer at 0xBCCE94 and a ball at 0xBCD000
        b.Set(GameLayout.BallPointer, BitConverter.GetBytes(0xBCD000u));
        var game = new WithBall(m, b);
        const uint ball = 0xBCD000;
        m.Set(SlotAt(0, 2) + (uint)GameLayout.SquadStatsName, [.. "Terry"u8]);
        var player = GameLayout.Player(3);
        m.Set(player + GameLayout.Slot, 2);
        m.Set(player + GameLayout.State, 5);
        m.Set(player + GameLayout.Timer, 66);
        m.Set(player + 0x14, 1, 0);
        m.Set(player + GameLayout.X, BitConverter.GetBytes(2566f));
        m.Set(player + GameLayout.Z, BitConverter.GetBytes(-1296f));
        m.Set(player + GameLayout.AnimationPointer, BitConverter.GetBytes(0x3A60000u));
        m.Set(0x3A60000u + GameLayout.AnimationId, [.. BitConverter.GetBytes((ushort)443)]);
        m.Set(0x3A60000u + GameLayout.AnimationFrame, BitConverter.GetBytes(9));
        m.Set(GameLayout.MatchTimer, BitConverter.GetBytes(500));
        m.Set(GameLayout.LastKicker, 3);
        void Ball(int speed) => b.Set(ball + (uint)GameLayout.BallSpeed, BitConverter.GetBytes(speed));

        var tracker = new MatchTracker();
        var w = new StringWriter();
        Ball(0); tracker.Kicks(game, 0, w);
        Ball(9000); tracker.Kicks(game, 16, w);                          // a jump: a kick
        Assert.Equal(["16,500,0,kick,0,2,3,\"Terry\",kick,state=5 phase=66 anim=443 frame=9 speed=9000 from=0 dir=0 vz=0 x=2566 z=-1296"], Lines(w));
        Ball(8900); tracker.Kicks(game, 32, w);                          // then it slows down
        Ball(8800); tracker.Kicks(game, 48, w);
        Assert.Single(Lines(w));

        m.Set(GameLayout.Carrier, 3);                                    // the player keeps the ball: dribble touches
        Ball(500); tracker.Kicks(game, 64, w);
        Ball(7000); tracker.Kicks(game, 80, w);
        Assert.Single(Lines(w));

        m.Set(GameLayout.Carrier, 0);
        Ball(1000); tracker.Kicks(game, 96, w);
        Ball(3500); tracker.Kicks(game, 112, w);                         // too small a change
        Assert.Single(Lines(w));
        Ball(26000); tracker.Kicks(game, 128, w);                        // a second one
        Assert.Equal(2, Lines(w).Length);
    }

    [Theory]
    [InlineData(1, 8000, 0, 25000, 0, true)]        // straight at the goal from 6 m
    [InlineData(1, 8000, 0, 12000, 0, false)]       // too slow: a pass
    [InlineData(1, 8000, 0, 25000, 180, false)]     // towards his own goal
    [InlineData(1, 8000, 0, 25000, 20, false)]      // at the corner flag: 6 m away, 20 degrees crosses at z = -2200
    [InlineData(1, 8000, 0, 25000, 6, true)]        // across the goal, 6 degrees crosses at z = -650
    [InlineData(1, 5500, 0, 25000, 0, true)]        // from 34 m
    [InlineData(1, 5000, 0, 25000, 0, false)]       // from 36 m: too far
    [InlineData(-1, -8000, 0, 25000, 180, true)]    // the other way round
    [InlineData(1, -12000, 0, 25000, 0, false)]     // from the own half: more than 35 m
    public void A_kick_is_a_shot_when_it_is_fast_and_crosses_the_goal_line_within_the_goal(int attack, double x, double z, int speed, double angle, bool shot) =>
        Assert.Equal(shot, MatchTracker.IsShot(attack, x, z, speed, angle));
}
