namespace PES6Patcher.Core.Patching;

/// <summary>
/// Referees ranked from the softest (Mario) to the strictest (Kazuki): the foul values and the card lines of the ten referees of the
/// exhibition menu are rewritten in the game's referee table (data, no code). Values from the reporter of #81 (issue #87), checked in game
/// on 2026-12-03 for Mario and Kazuki (research/patches.json: referee-ladder).
/// </summary>
internal static class RefereeLadder
{
	/// <summary>Size of a record of the referee table; the id word is at +0.</summary>
	public const int RecordSize = 0x68;

	/// <summary>Seven foul values from +0x3E ("whistle": how easily a contact becomes a foul).</summary>
	private const int Whistle = 0x3E;

	/// <summary>One more whistle value at +0x46 (equal to the others in every original referee).</summary>
	private const int Whistle2 = 0x46;

	/// <summary>Warning, yellow, second yellow and red bytes from +0x4C. A limit is base + (base / 4) * (49.5 - byte) / 49.5: the higher the byte, the stricter.</summary>
	private const int Cards = 0x4C;

	/// <summary>The ten referees of the exhibition menu (Mario, Martin, Jose, Johann, Francois, Johan, Alverto, Cart, Piere, Kazuki).</summary>
	public static readonly int[] Ids = [0, 10, 20, 30, 39, 49, 69, 72, 74, 78];

	/// <summary>Whistle, from 30 to 99 (the game's own referees go up to 99).</summary>
	private static readonly byte[] WhistleValues = [30, 38, 46, 54, 61, 69, 77, 84, 92, 99];

	/// <summary>Yellow byte (also warning and second yellow): the first yellow card comes at a foul total of 54 (Mario) down to 35 (Kazuki).</summary>
	private static readonly byte[] YellowBytes = [32, 40, 50, 56, 68, 76, 84, 92, 103, 111];

	/// <summary>Red byte: a straight red comes at a foul score of 110 (Mario) down to 71 (Kazuki).</summary>
	private static readonly byte[] RedBytes = [29, 37, 47, 55, 65, 73, 81, 91, 100, 108];

	/// <summary>The box byte at +0x50: with the box cut, a light foul in the box loses clamp(((110 - byte) * 9 + 40) / 80, 0, 9).</summary>
	private const int Box = 0x50;

	/// <summary>Box byte of the ten referees, 30 (cut 9) for Mario to 110 (cut 0) for Kazuki.</summary>
	private static readonly byte[] BoxBytes = [30, 39, 48, 57, 66, 74, 83, 92, 101, 110];

	/// <summary>Adds the box byte of the ten records to <paramref name="plan"/> (for the box cut).</summary>
	public static void PlanBox(RefereeSites sites, List<(int Va, byte[] Bytes)> plan)
	{
		for (int i = 0; i < Ids.Length; i++) plan.Add((sites.Table + Ids[i] * RecordSize + Box, [BoxBytes[i]]));
	}

	/// <summary>Adds the writes of the ten records to <paramref name="plan"/>.</summary>
	public static void Plan(RefereeSites sites, List<(int Va, byte[] Bytes)> plan)
	{
		for (int i = 0; i < Ids.Length; i++)
		{
			int record = sites.Table + Ids[i] * RecordSize;
			plan.Add((record + Whistle, Enumerable.Repeat(WhistleValues[i], 7).ToArray()));
			plan.Add((record + Whistle2, [WhistleValues[i]]));
			plan.Add((record + Cards, [YellowBytes[i], YellowBytes[i], YellowBytes[i], RedBytes[i]]));
		}
	}
}
