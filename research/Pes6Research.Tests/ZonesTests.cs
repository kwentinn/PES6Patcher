using Pes6Research;

namespace Pes6Research.Tests;

public class ZonesTests
{
    const string Header = "ms,carrier,bx,bz,id,team,slot,state,px,pz,tx,tz,speed,patch,restart\n";

    /// <summary>Home keeper at -x, away at +x; all outfield players of each team at the given x (metres), z = 0.</summary>
    static string Sample(int ms, string patch, double homeX, double awayX)
    {
        var w = new StringWriter();
        void Team(int first, double keeper, double x)
        {
            w.WriteLine($"{ms},2,0,0,{first},0,0,1,{keeper},0,0,0,0,{patch},0");
            for (var i = 1; i <= 10; i++) w.WriteLine($"{ms},2,0,0,{first + i},0,{i},1,{x * 256},0,0,0,0,{patch},0");
        }
        Team(1, -13000, homeX);
        Team(12, 13000, awayX);
        return w.ToString();
    }

    static List<PositionsLog.Frame> Frames(string body) => PositionsLog.Read(new StringReader(Header + body));

    [Fact]
    public void Both_teams_are_turned_to_attack_the_same_way()
    {
        // home attacks +x and stands at +30 m, away attacks -x and stands at -30 m: both in their attack end
        var g = ZonesCommand.Compute(Frames(string.Concat(Enumerable.Range(0, 20).Select(k => Sample(k * 50, "", 30, -30)))));
        Assert.Equal(100, g.Cells[2][1, 3], 3);
        Assert.Equal(100, g.Cells[2].Cast<double>().Sum(), 3);
    }

    [Fact]
    public void The_team_with_the_ball_is_the_carriers_team()
    {
        // carrier 2 is home, in its own end (-30 m); away stands at 0 m (column 2 once turned: 52.5 m of 105 is the start of column 2)
        var g = ZonesCommand.Compute(Frames(string.Concat(Enumerable.Range(0, 20).Select(k => Sample(k * 50, "", -30, 0)))));
        Assert.Equal(100, g.Cells[0][1, 0], 3);
        Assert.Equal(100, g.Cells[1].Cast<double>().Sum(), 3);
        Assert.Equal(0, g.Cells[1][1, 0], 3);
    }

    [Fact]
    public void Samples_in_the_settle_time_are_left_out()
    {
        var g = ZonesCommand.Compute(Frames(string.Concat(Enumerable.Range(0, 20).Select(k => Sample(k * 50, "", 30, -30)))), 500);
        Assert.Equal(10, g.Samples);                                                        // ms 500..950
    }

    [Fact]
    public void The_radar_page_has_the_zones_overlay()
    {
        var page = RadarCommand.Page(Frames(Sample(0, "", 30, -30)), "t");
        Assert.Contains("id=\"zones\"", page);
        Assert.Contains("zoneShare", page);
    }
}
