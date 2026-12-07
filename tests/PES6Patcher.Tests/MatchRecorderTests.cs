using System.IO.Compression;
using PES6Patcher.Core.Recording;

namespace PES6Patcher.Tests;

/// <summary>The match recorder of the Recording page, on a fake game: a match found by its timer, closed at the final summary, zipped.</summary>
public class MatchRecorderTests
{
    /// <summary>The game's memory in a few blocks (ball pointer, scene counters, match data), and a window it never has.</summary>
    sealed class FakeGame : IRunningGame
    {
        readonly (uint Base, byte[] Bytes)[] blocks = [(0xBCC000, new byte[0x1000]), (0x1010000, new byte[0x1000]), (0x3A50000, new byte[0x1A0000])];

        public bool HasExited => false;
        public IntPtr MainWindow => IntPtr.Zero;

        public bool TryRead(uint address, byte[] buffer)
        {
            foreach (var (b, bytes) in blocks)
                if (address >= b && address + buffer.Length <= b + bytes.Length)
                {
                    Array.Copy(bytes, address - b, buffer, 0, buffer.Length);
                    return true;
                }
            return false;
        }

        public void Set(uint address, params byte[] value)
        {
            foreach (var (b, bytes) in blocks)
                if (address >= b && address + value.Length <= b + bytes.Length) { value.CopyTo(bytes, address - b); return; }
            throw new ArgumentOutOfRangeException(nameof(address));
        }
    }

    [Fact]
    public void A_match_is_recorded_from_its_kick_off_to_the_final_summary_into_one_zip()
    {
        var folder = Directory.CreateTempSubdirectory("pes6patcher-rec-").FullName;
        try
        {
            var exe = Path.Combine(folder, "PES6.exe");
            File.WriteAllBytes(exe, [1, 2, 3]);
            var game = new FakeGame();
            game.Set(GameLayout.BallPointer, BitConverter.GetBytes(0x3A60000u));
            game.Set(0x3A60000 + (uint)GameLayout.BallPosition, BitConverter.GetBytes(1.5f));
            var recorder = new MatchRecorder(Path.Combine(folder, "Matches"), everyMs: 0);
            var saved = new List<(string Path, int Samples, MatchEndReason Why)>();
            recorder.MatchSaved += (path, samples, why) => saved.Add((path, samples, why));

            var pass = 0;
            recorder.Record(game, exe, () =>
            {
                pass++;
                if (pass < 20) game.Set(GameLayout.MatchTimer, BitConverter.GetBytes(pass * 10));   // the match runs
                if (pass == 10) game.Set(GameLayout.MatchHalf, 1);                                // second half
                if (pass == 20)                                                                    // the final summary
                {
                    game.Set(GameLayout.RestartState, 7);
                    game.Set(GameLayout.SceneCounters, 4, 0x0C, 1, 8);
                }
                return pass > 25;
            });

            var (zip, samples, why) = Assert.Single(saved);
            Assert.Equal(MatchEndReason.Ended, why);
            Assert.True(samples > 10);
            Assert.True(File.Exists(zip));
            Assert.False(Directory.Exists(Path.ChangeExtension(zip, null)));   // the working folder is gone
            using var archive = ZipFile.OpenRead(zip);
            Assert.Equal(["events.csv", "inputs.csv", "match.txt", "players.csv", "positions.csv", "stats.csv"],
                archive.Entries.Select(e => e.FullName).Order());
            string Text(string name) { using var r = new StreamReader(archive.GetEntry(name)!.Open()); return r.ReadToEnd(); }
            var info = Text("match.txt");
            Assert.Contains("exe_sha256=", info);
            Assert.DoesNotContain(folder, info);   // no path that could show the Windows user name
            Assert.Contains(",half,", Text("events.csv"));
            Assert.Equal(1 + 22 * samples, Text("positions.csv").Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
