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

    [Fact]
    public void A_match_zip_reads_as_its_positions_csv()
    {
        var dir = Directory.CreateTempSubdirectory("pes6r-logfile-");
        try
        {
            var lines = new[] { "ms,carrier,bx,bz", "0,2,10,20", "100,3,11,21" };
            var zip = Path.Combine(dir.FullName, "match.zip");
            using (var z = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create))
            {
                using (var w = new StreamWriter(z.CreateEntry("players.csv").Open())) w.WriteLine("team,slot,name");
                using (var w = new StreamWriter(z.CreateEntry("positions.csv").Open())) foreach (var l in lines) w.WriteLine(l);
            }
            Assert.Equal(lines, LogFile.ReadAllLines(zip));
            File.Delete(zip);   // the zip was closed with the reader

            using (var z = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create)) z.CreateEntry("match.txt");
            Assert.Throws<ToolException>(() => LogFile.ReadAllLines(zip));
        }
        finally { dir.Delete(true); }
    }
}
