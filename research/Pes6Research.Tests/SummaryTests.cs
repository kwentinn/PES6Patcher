using Pes6Research;

namespace Pes6Research.Tests;

public class SummaryTests
{
    const string Header = "ms,carrier,bx,bz,id,team,slot,state,px,pz,tx,tz,speed,patch,restart\n";

    /// <summary>One open-play sample: home keeper at -13000, away at +13000, outfield at the given x (metres); carrier 2 (home).</summary>
    static string Sample(int ms, string patch, double homeBack, double awayBack)
    {
        var w = new StringWriter();
        void Team(int first, double keeper, double back)
        {
            w.WriteLine($"{ms},2,0,0,{first},0,0,1,{keeper},0,0,0,0,{patch},0");
            for (var i = 1; i <= 10; i++) w.WriteLine($"{ms},2,0,0,{first + i},0,{i},1,{(back + i) * 256},{i * 256},0,0,0,{patch},0");
        }
        Team(1, -13000, homeBack);
        Team(12, 13000, awayBack);
        return w.ToString();
    }

    static List<PositionsLog.Frame> Frames(string body) => PositionsLog.Read(new StringReader(Header + body));

    [Fact]
    public void A_log_with_a_patch_column_gives_one_column_per_arm_and_blocks_give_the_error()
    {
        // 2 blocks of 1 s per arm (20 samples of 50 ms each, enough for a metric); the lines are apart by 10 then 14 m in arm A
        var body = string.Concat(Enumerable.Range(0, 40).Select(k => Sample(k * 50, "A", -30, k < 20 ? -20 : -16)))
                 + string.Concat(Enumerable.Range(40, 40).Select(k => Sample(k * 50, "B", -30, -10)));
        var cols = SummaryCommand.Columns("x", Frames(body), 1000, 0);
        Assert.Equal(["x:A", "x:B"], cols.Select(c => c.Name));
        var a = SummaryCommand.Stat(cols[0].Blocks["lines apart (m)"]);
        var b = SummaryCommand.Stat(cols[1].Blocks["lines apart (m)"]);
        Assert.Equal(2, a.N);
        Assert.True(a.Error > 0);
        Assert.True(b.Mean < a.Mean || b.Mean > a.Mean);                                    // the arms differ
        Assert.Contains("lines apart (m)", SummaryCommand.Table(cols, 0));
    }

    [Fact]
    public void A_log_without_a_patch_column_is_one_column_named_after_the_file()
    {
        var body = string.Concat(Enumerable.Range(0, 40).Select(k => Sample(k * 50, "", -30, -20)));
        var cols = SummaryCommand.Columns("y.csv", Frames(body), 1000, 0);
        Assert.Equal("y.csv", cols.Single().Name);
    }
}
