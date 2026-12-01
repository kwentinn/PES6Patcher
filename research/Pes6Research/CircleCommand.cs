using System.Diagnostics;

namespace Pes6Research;

/// <summary>
/// Drives the controlled player in a circle with the arrow keys (a training session, the game in front): the direction goes round the
/// eight arrow combinations, one every period / 8, for the given time. -Hold keeps other keys down all along (scan codes, for example a
/// shoulder button). Nothing is sent when the game cannot take the focus. Releases every key at the end, or on Ctrl+C.
/// </summary>
static class CircleCommand
{
    public const string Usage = "circle [-Seconds 20] [-Period 2000] [-Hold 0,0] [-Reverse] [-StartDelay 2]\n" +
                                "                                                   a circle with the arrow keys (training, the game in front): one turn every -Period ms; -Hold scan codes kept down";

    // arrows: up 328, right 333, down 336, left 331 (extended)
    static readonly int[][] Steps =
    [
        [328], [328, 333], [333], [336, 333], [336], [336, 331], [331], [328, 331],
    ];

    public static int Run(Options o, string processName)
    {
        var seconds = o.Int("Seconds", 20);
        var period = o.Int("Period", 2000);
        var hold = o.List("Hold").Select(s => Options.ParseInt(s, "Hold")).Where(s => s > 0).ToArray();
        var reverse = o.Flag("Reverse");
        var delay = o.Int("StartDelay", 2);
        o.CheckAllUsed();
        using var game = GameProcess.Open(processName);
        if (!SkipKey.Focus(game)) { Console.WriteLine("NOT sent: the game did not take the focus"); return 1; }
        Thread.Sleep(delay * 1000);
        foreach (var k in hold) SkipKey.Key(k, true);
        var step = Math.Max(20, period / Steps.Length);
        var clock = Stopwatch.StartNew();
        int[] down = [];
        try
        {
            for (var i = 0; clock.Elapsed.TotalSeconds < seconds; i++)
            {
                var keys = Steps[reverse ? (Steps.Length - 1 - i % Steps.Length) : i % Steps.Length];
                foreach (var k in down.Except(keys)) SkipKey.Key(k, false);
                foreach (var k in keys.Except(down)) SkipKey.Key(k, true);
                down = keys;
                Thread.Sleep(step);
            }
        }
        finally
        {
            foreach (var k in down) SkipKey.Key(k, false);
            foreach (var k in hold) SkipKey.Key(k, false);
        }
        Console.WriteLine($"circle done: {seconds} s, one turn every {period} ms");
        return 0;
    }
}
