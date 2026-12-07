namespace Pes6Research;

/// <summary>
/// Shows what the game does with each foul (#87): the score the foul function 0x52BCB0 received, who fouled whom, the card it decided,
/// and, a second later, whether the card was really shown (the fouler's card bytes in the stats) or the foul dropped by the advantage
/// check. The score comes from the patch force-foul-score (patches.json), which records it at 0x3D58F04 (bss, writable) and counts the calls at 0x3D58F08;
/// without that patch nothing is shown.
/// </summary>
sealed class FoulWatcher
{
    public const uint ScoreCell = 0x3D58F04, CountCell = 0x3D58F08, ForceCell = 0x52C2E0;
    public const uint Result = GameLayout.FoulResult, Fouler = GameLayout.FoulFouler, Fouled = GameLayout.FoulFouled, Stats = GameLayout.SquadStats, MatchReferee = 0x1018120;
    public const int StatsSize = GameLayout.SquadStatsSize, YellowAt = GameLayout.SquadYellow, RedAt = GameLayout.SquadRed, TotalAt = GameLayout.SquadFoulTotal, WindowMs = 1500;

    public readonly List<string> Lines = [];
    public event Action<string>? Logged;

    uint count;
    bool started;
    long due = -1;
    int score, result, fouler, fouled, yellowBefore, redBefore, totalBefore;
    uint statsAddress;

    /// <summary>A card limit of the game: base + trunc(base / 4 * (49.5 - byte) / 49.5) (a higher byte is stricter).</summary>
    public static int Limit(int baseValue, int cardByte) => baseValue + (int)(baseValue / 4.0 * (49.5 - cardByte) / 49.5);

    /// <summary>The referee of the match, as the foul code reads him (the record copied to 0x1018120).</summary>
    public static string Referee(IGameMemory game)
    {
        var r = game.ReadOrZero(MatchReferee, 0x68);
        if (r[0x3E] == 0 && r[0x4D] == 0) return "arbitre: ?";
        int yellow = r[0x4D], red = r[0x4F];
        return $"arbitre {RefereeCommand.NameOf(r[0] | r[1] << 8)}: sifflet {r[0x3E]}, jaune si score > {Limit(40, yellow)} (total {Limit(50, yellow)}), rouge si score > {Limit(100, red)} (total {Limit(100, red)})";
    }

    static string CardName(int result) => result switch { 1 => "aucun carton", 2 => "avertissement", 3 => "jaune", 4 => "rouge", _ => $"resultat {result}" };

    static uint StatsOf(int player, byte[] players)
    {
        if (player is < 1 or > GameLayout.PlayerCount) return 0;
        int team = players[(player - 1) * GameLayout.PlayerSize + GameLayout.Team], slot = players[(player - 1) * GameLayout.PlayerSize + GameLayout.Slot];
        return team > 1 || slot >= 32 ? 0 : Stats + (uint)((team * 32 + slot) * StatsSize);
    }

    void Say(string line) { Lines.Add(line); if (Lines.Count > 8) Lines.RemoveAt(0); Logged?.Invoke(line); }

    /// <summary>Per player, yellow, red and the two bytes of the foul total at the last two ticks: the card and the total are written
    /// by the foul code itself, so the "before" of a foul is the tick before the call was seen.</summary>
    readonly byte[][] current = Enumerable.Range(0, GameLayout.PlayerCount).Select(_ => new byte[4]).ToArray();
    readonly byte[][] previous = Enumerable.Range(0, GameLayout.PlayerCount).Select(_ => new byte[4]).ToArray();

    void Snapshot(IGameMemory game, byte[] players)
    {
        for (var id = 1; id <= GameLayout.PlayerCount; id++)
        {
            current[id - 1].CopyTo(previous[id - 1], 0);
            var address = StatsOf(id, players);
            if (address == 0) continue;
            var s = game.ReadOrZero(address + YellowAt, 0x13);
            current[id - 1][0] = s[0]; current[id - 1][1] = s[1]; current[id - 1][2] = s[TotalAt - YellowAt]; current[id - 1][3] = s[TotalAt - YellowAt + 1];
        }
    }

    public void Update(IGameMemory game, long ms, byte[] players)
    {
        Snapshot(game, players);
        var cell = new byte[4];
        if (!game.TryRead(CountCell, cell)) return;
        var now = BitConverter.ToUInt32(cell);
        if (!started) { started = true; count = now; }
        if (now != count && due < 0)
        {
            // a foul reached the function: its score, the card decided and the players are in memory at once
            count = now;
            var scoreCell = game.ReadOrZero(ScoreCell, 2);
            score = scoreCell[0] | scoreCell[1] << 8;
            result = game.ReadOrZero(Result, 1)[0];
            fouler = game.ReadOrZero(Fouler, 1)[0];
            fouled = game.ReadOrZero(Fouled, 1)[0];
            statsAddress = StatsOf(fouler, players);
            var s = fouler is >= 1 and <= GameLayout.PlayerCount ? previous[fouler - 1] : new byte[4];
            yellowBefore = s[0]; redBefore = s[1]; totalBefore = s[2] | s[3] << 8;
            due = ms + WindowMs;
            return;
        }
        if (due < 0 || ms < due) return;
        due = -1;
        var after = statsAddress == 0 ? new byte[StatsSize] : game.ReadOrZero(statsAddress, StatsSize);
        int total = after[TotalAt] | after[TotalAt + 1] << 8;
        var forced = BitConverter.ToUInt32(game.ReadOrZero(ForceCell, 4)) != 0 ? " (score force)" : "";
        var shown = after[RedAt] > redBefore ? "ROUGE DONNE" : after[YellowAt] > yellowBefore ? "JAUNE DONNE" : null;
        var verdict = shown ?? (result is 3 or 4 && total == totalBefore ? $"{CardName(result)} prevu mais faute annulee (avantage)"
            : result is 3 or 4 ? $"{CardName(result)} decide (octet de carton des stats non modifie a 1.5 s: le jaune est pourtant montre en jeu)"
            : total != totalBefore ? "faute comptee, pas de carton"
            : result >= 3 ? $"{CardName(result)} prevu, pas vu dans les stats" : "faute annulee (avantage) ou sans suite");
        Say($"FAUTE #{count} score {score}{forced}: P{fouler} sur P{fouled}, carton decide: {CardName(result)}; total du fautif {totalBefore} -> {total}; {verdict}");
    }
}
