using Pes6Research;

namespace Pes6Research.Tests;

public class MidfieldRadarTests
{
    const string Header = "ms,carrier,bx,bz,id,team,slot,state,px,pz,tx,tz,speed,patch,restart\n";

    /// <summary>One open-play sample: home (1-11) keeper at -13000, away (12-22) at +13000; outfield x in metres, carrier 2 (home).</summary>
    static string Sample(int ms, string patch, double[] home, double[] away, double ballX = 0)
    {
        var w = new StringWriter();
        void Team(int firstId, double keeper, double[] xs)
        {
            w.WriteLine($"{ms},2,{ballX * 256},0,{firstId},0,0,1,{keeper},0,0,0,0,{patch},0");
            for (var i = 0; i < xs.Length; i++) w.WriteLine($"{ms},2,{ballX * 256},0,{firstId + i + 1},0,{i + 1},1,{xs[i] * 256},{i * 256},0,0,0,{patch},0");
        }
        Team(1, -13000, home);
        Team(12, 13000, away);
        return w.ToString();
    }

    // home deepest four at -30 m, away (defending, goal at +x) deepest four at +20 m: lines 50 m apart
    static readonly double[] Home = [-30, -30, -30, -30, -10, -5, 0, 5, 10, 15];
    static readonly double[] Away = [20, 20, 20, 20, 10, 5, 0, -5, -10, -16];

    static List<PositionsLog.Frame> Frames(string body) => PositionsLog.Read(new StringReader(Header + body));

    [Fact]
    public void Lines_apart_is_the_gap_between_the_two_back_fours_in_metres()
    {
        var body = string.Concat(Enumerable.Range(0, 30).Select(k => Sample(k * 50, "A", Home, Away)));
        var r = MidfieldCommand.Compute(Frames(body), 0);
        Assert.Equal(50, r.Phases["lines apart (m)"][false].Single(), 3);
        Assert.Equal(50, r.Phases["lines apart, ball in middle third"][false].Single(), 3);
        Assert.Equal(45, r.Phases["length with ball (m)"][false].Single(), 3);           // -30 .. 15
        Assert.Equal(-5, r.Phases["attack front past defence line (m)"][false].Single(), 3);
        // |x| < 17.5 m: home -10,-5,0,5,10,15 and away 10,5,0,-5,-10,-16
        Assert.Equal(12, r.Phases["outfield players in middle third"][false].Single(), 3);
    }

    [Fact]
    public void Each_patch_value_is_its_own_arm_and_the_settle_time_is_left_out()
    {
        var body = string.Concat(Enumerable.Range(0, 30).Select(k => Sample(k * 50, "A", Home, Away)))
                 + string.Concat(Enumerable.Range(30, 60).Select(k => Sample(k * 50, "B", Home.Select(x => x - 5).ToArray(), Away)));
        var r = MidfieldCommand.Compute(Frames(body), 1000);
        Assert.False(r.Phases["lines apart (m)"].ContainsKey(false));                     // A: 1.5 s, all within the settle time
        Assert.Equal(55, r.Phases["lines apart (m)"][true].Single(), 3);
    }

    [Fact]
    public void The_radar_page_holds_every_frame_from_time_zero()
    {
        var frames = Frames(Sample(1000, "A", Home, Away) + Sample(1050, "B", Home, Away));
        var page = RadarCommand.Page(frames, "test");
        Assert.Contains("\"m\":0,", page);
        Assert.Contains("\"m\":50,", page);
        Assert.Contains("[22,", page);
        Assert.DoesNotContain("/*FRAMES*/", page);
    }
}
