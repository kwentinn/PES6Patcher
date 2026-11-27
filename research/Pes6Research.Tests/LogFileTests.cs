using Pes6Research;

namespace Pes6Research.Tests;

public class LogFileTests
{
    [Fact]
    public void A_gz_log_is_compressed_and_reads_back_like_a_plain_one()
    {
        var dir = Directory.CreateTempSubdirectory("pes6r-logfile-");
        try
        {
            var lines = new[] { "ms,carrier,bx,bz,id,team,slot,state,px,pz,tx,tz,speed,patch,restart" }
                .Concat(Enumerable.Range(0, 2000).Select(k => $"{k * 50},2,0,0,{k % 22 + 1},0,{k % 11},1,{k},0,0,0,0,A,0")).ToArray();
            string Write(string name)
            {
                var path = Path.Combine(dir.FullName, name);
                using (var w = LogFile.CreateText(path)) foreach (var l in lines) w.WriteLine(l);
                return path;
            }
            var plain = Write("pos.csv");
            var gz = Write("pos.csv.gz");

            Assert.Equal(lines, LogFile.ReadAllLines(plain));
            Assert.Equal(lines, LogFile.ReadAllLines(gz));
            Assert.True(new FileInfo(gz).Length * 4 < new FileInfo(plain).Length);
            Assert.Equal(new byte[] { 0x1F, 0x8B }, File.ReadAllBytes(gz)[..2]);   // a real gzip file, readable by gzip -dc
        }
        finally { dir.Delete(true); }
    }
}
