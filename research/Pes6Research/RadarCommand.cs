using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Pes6Research;

/// <summary>
/// Replays a stretch of a <c>positions</c> CSV as a radar like the game's (one dot per player, home blue, away red, the ball white,
/// the carrier ringed), in a standalone HTML page (template radar.html, embedded); the game need not run.
/// </summary>
static class RadarCommand
{
    public const string Usage = "radar -In positions.csv [-From 0] [-Seconds 15] [-Out radar.html]\n" +
                                "                                                 a radar replay of the players and the ball, as an HTML page (-From in ms)";

    public static int Run(Options o, string _)
    {
        var input = o.String("In") ?? throw new ToolException("-In is required");
        var from = o.Int("From", 0);
        var seconds = o.Int("Seconds", 15);
        var output = o.String("Out") ?? Path.ChangeExtension(input, null) + $"-radar-{from}.html";
        o.CheckAllUsed();
        var frames = PositionsLog.Read(input, from, from + seconds * 1000);
        if (frames.Count == 0) throw new ToolException($"{input}: no sample between {from} and {from + seconds * 1000} ms");
        File.WriteAllText(output, Page(frames, $"{Path.GetFileName(input)} — de {from} ms, {seconds} s (temps réel du relevé)"));
        Console.WriteLine($"{frames.Count} frames -> {output}");
        return 0;
    }

    /// <summary>The page: the template with the title and the frames as JSON, times counted from the first frame.</summary>
    internal static string Page(List<PositionsLog.Frame> frames, string title)
    {
        var t0 = frames[0].Ms;
        var json = new StringBuilder("[");
        foreach (var f in frames)
        {
            if (json.Length > 1) json.Append(",\n");
            json.Append(CultureInfo.InvariantCulture, $"{{\"m\":{f.Ms - t0},\"b\":[{f.Bx},{f.Bz}],\"c\":{f.Carrier},\"k\":{JsonSerializer.Serialize(f.Patch)},\"r\":{f.Restart},\"p\":[");
            json.Append(string.Join(',', f.Players.Select(p => string.Create(CultureInfo.InvariantCulture, $"[{p.Id},{p.X},{p.Z},{p.Slot}]"))));
            json.Append("]}");
        }
        json.Append(']');
        using var s = typeof(RadarCommand).Assembly.GetManifestResourceStream("Pes6Research.radar.html")!;
        var page = new StreamReader(s).ReadToEnd();
        return page.Replace("/*TITLE*/\"\"", JsonSerializer.Serialize(title)).Replace("/*FRAMES*/[]", json.ToString());
    }
}
