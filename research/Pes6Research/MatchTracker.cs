using static Pes6Research.GameLayout;

namespace Pes6Research;

/// <summary>
/// What <c>record</c> writes beside the positions, from the differences between two reads (read-only, no debugger):
/// inputs.csv, the raw controllers (the keyboard lands in the first one) at each change; events.csv, the match events
/// (goal, restart, half, substitution, player change on the pitch, foul counted, yellow, red); stats.csv, the stats the match
/// lowers (the second copy, +0x2C of a squad slot) at each change, all 64 slots at the first read.
/// </summary>
sealed class MatchTracker
{
    public const string InputsHeader = "ms,pad,buttons,axis0,axis1,axis2,axis3,pressures";
    public const string EventsHeader = "ms,match_timer,half,event,team,slot,id,name,value,detail";

    /// <summary>The stats columns after team, slot, name: +0x2 to +0x19 of a copy, in the order of the player screen.</summary>
    public static readonly string[] StatNames = ["attack", "defence", "balance", "stamina", "top_speed", "acceleration", "response", "agility",
        "dribble_accuracy", "dribble_speed", "short_pass_accuracy", "short_pass_speed", "long_pass_accuracy", "long_pass_speed",
        "shot_accuracy", "shot_power", "shot_technique", "free_kick_accuracy", "curve", "heading", "jump", "stat_17", "technique", "aggression"];

    public static readonly string StatsHeader = "ms,match_timer,team,slot,name," + string.Join(",", StatNames) + ",raw";

    // the per-slot bytes of a foul (FoulWatcher): yellow +0x6D, red +0x6E, total of foul points +0x7E (word)
    const int YellowAt = FoulWatcher.YellowAt, RedAt = FoulWatcher.RedAt, TotalAt = FoulWatcher.TotalAt;
    const int TableSize = 2 * SquadSlots * SquadStatsSize;

    readonly byte[] pads = new byte[RawPadCount * RawPadSize];
    byte[]? lastPads;
    byte[]? lastTable;
    readonly byte[] lastState = new byte[8];   // home goals, away goals (int16), restart, half, substitutions of the two teams
    readonly (int Team, int Slot)[] lastOnPitch = new (int, int)[PlayerCount];

    /// <summary>The raw controllers: a line per controller whose 16 first bytes changed (all at the first call). buttons = the pressed
    /// ones (the word inverted), the 4 raw axes (centre 128), the pressures in hex.</summary>
    public void Inputs(IGameMemory game, long ms, TextWriter w)
    {
        if (!game.TryRead(RawPads, pads)) return;
        for (var n = 0; n < RawPadCount; n++)
        {
            var p = n * RawPadSize;
            if (lastPads != null && pads.AsSpan(p, RawPadRead).SequenceEqual(lastPads.AsSpan(p, RawPadRead))) continue;
            w.WriteLine($"{ms},{n},{~BitConverter.ToUInt16(pads, p) & 0xFFFF},{pads[p + 2]},{pads[p + 3]},{pads[p + 4]},{pads[p + 5]}," +
                        Convert.ToHexString(pads, p + 6, RawPadRead - 6));
        }
        lastPads = (byte[])pads.Clone();
    }

    /// <summary>One read of the match state, with the 22 players already in <paramref name="players"/>: the events since the last call
    /// to <paramref name="events"/>, the changed stats to <paramref name="stats"/>. The first call only takes the state (and all stats).</summary>
    public void Sample(IGameMemory game, long ms, byte[] players, TextWriter events, TextWriter stats)
    {
        var table = game.ReadOrZero(SquadStats, TableSize);
        var goals = game.ReadOrZero(Goals, 4);
        var subs = game.ReadOrZero(Substitutions, 2);
        byte[] state = [goals[0], goals[1], goals[2], goals[3], game.ReadOrZero(RestartState, 1)[0], game.ReadOrZero(MatchHalf, 1)[0], subs[0], subs[1]];
        var timer = BitConverter.ToInt32(game.ReadOrZero(MatchTimer, 4));
        var half = state[5];
        var first = lastTable == null;

        void Event(string name, int team, int slot, int id, object value, string detail = "") =>
            events.WriteLine($"{ms},{timer},{half},{name},{(team < 0 ? "" : team)},{(slot < 0 ? "" : slot)},{(id < 1 ? "" : id)}," +
                             $"{(team < 0 || slot < 0 ? "" : Quote(Name(table, team, slot)))},{value},{detail}");

        if (!first)
        {
            int home = BitConverter.ToInt16(state, 0), away = BitConverter.ToInt16(state, 2);
            if (home != BitConverter.ToInt16(lastState, 0) || away != BitConverter.ToInt16(lastState, 2)) Event("goal", -1, -1, 0, $"{home}-{away}");
            if (state[4] != lastState[4]) Event("restart", -1, -1, 0, state[4], RestartName(state[4]));
            if (state[5] != lastState[5]) Event("half", -1, -1, 0, state[5]);
            for (var t = 0; t < 2; t++)
                if (state[6 + t] != lastState[6 + t]) Event("substitution", t, -1, 0, state[6 + t]);
        }
        state.CopyTo(lastState, 0);

        // the players on the pitch: a new team or slot under an id is a substitution (or the sides changing)
        for (var i = 0; i < PlayerCount; i++)
        {
            var now = (Team: (int)players[i * PlayerSize + Team], Slot: (int)players[i * PlayerSize + Slot]);
            if (!first && now != lastOnPitch[i]) Event("player_change", now.Team, now.Slot, i + 1, $"{lastOnPitch[i].Team}/{lastOnPitch[i].Slot}");
            lastOnPitch[i] = now;
        }

        for (var team = 0; team < 2; team++)
            for (var slot = 0; slot < SquadSlots; slot++)
            {
                var at = (team * SquadSlots + slot) * SquadStatsSize;
                if (!first)
                {
                    // fouls and cards: the bytes the foul code writes in the fouler's slot; the last foul's result and players beside
                    int total = BitConverter.ToUInt16(table, at + TotalAt), before = BitConverter.ToUInt16(lastTable!, at + TotalAt);
                    if (total != before)
                        Event("foul", team, slot, 0, total, $"result={game.ReadOrZero(FoulWatcher.Result, 1)[0]} " +
                              $"fouler={game.ReadOrZero(FoulWatcher.Fouler, 1)[0]} fouled={game.ReadOrZero(FoulWatcher.Fouled, 1)[0]}");
                    if (table[at + YellowAt] != lastTable![at + YellowAt]) Event("yellow", team, slot, 0, table[at + YellowAt]);
                    if (table[at + RedAt] != lastTable[at + RedAt]) Event("red", team, slot, 0, table[at + RedAt]);
                }
                var current = at + SquadStatsCurrent;
                if (first || !table.AsSpan(current, SquadStatsCurrent).SequenceEqual(lastTable.AsSpan(current, SquadStatsCurrent)))
                    stats.WriteLine($"{ms},{timer},{team},{slot},{Quote(Name(table, team, slot))},{StatsColumns(table, current)}," +
                                    Convert.ToHexString(table, current, SquadStatsCurrent));
            }
        lastTable = table;
    }

    /// <summary>The 24 stats of a copy starting at <paramref name="at"/> (7 bits each, from +0x2).</summary>
    public static string StatsColumns(byte[] r, int at) => string.Join(",", Enumerable.Range(2, StatNames.Length).Select(i => r[at + i] & 0x7F));

    public static string Name(byte[] table, int team, int slot) =>
        System.Text.Encoding.UTF8.GetString(table, (team * SquadSlots + slot) * SquadStatsSize + SquadStatsName, 0x40).Split('\0')[0];

    public static string Quote(string text) => $"\"{text.Replace("\"", "\"\"")}\"";

    static string RestartName(int restart) => restart switch
    {
        0 => "in play", 1 => "stoppage time announced", 2 => "free kick", 6 => "throw-in", 7 => "goal or half-time or full time", _ => "",
    };
}
