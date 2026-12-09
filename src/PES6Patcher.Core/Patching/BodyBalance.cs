namespace PES6Patcher.Core.Patching;

/// <summary>
/// Wider Body Balance gaps, issue #99 (from Gureen's analysis): the game's balance checks go through a steeper table.
/// </summary>
/// <remarks>
/// The game turns a stat into a chance with <see cref="BodyBalanceSites.Function"/>: (stat - floor) x 100 / (100 - floor), 0 at the floor or
/// below. Body Balance (stats record +0x04) is passed with a floor of 50, so a 60 gives 20, a 90 gives 80: the gap between two players
/// stays small. The 106 calls of the code section that pass the balance (mov r,[r+balance] ; and r,0x7F ; push r ; call), and the 3 of the
/// protected section (push ; ret, jmp) go to added code that returns clamp(3 x stat - 175, 0, 100) from a table: 60 gives 5, 70 35, 75 50,
/// 80 65, 85 80, 90 95, 92 and up 100. The checks (shoulder contacts, tackles, passes and shots under pressure...) keep their formulas; a
/// higher balance helps its player in all of them that were read, so the table only widens the gaps. The floor argument is ignored.
/// Validated in game on 2026-12-09 (research/patches.json: body-balance-wide): 27 computer-vs-computer matches A/B, no crash; no
/// measurable change in the duels counted there (the effect is left to the pad and to the community's match recordings).
/// </remarks>
internal static class BodyBalance
{
	/// <summary>The chance for a balance of <paramref name="stat"/> (0 to 127): clamp(3 x stat - 175, 0, 100).</summary>
	public static byte Chance(int stat) => (byte)Math.Clamp(3 * stat - 175, 0, 100);

	public static void Plan(BodyBalanceSites sites, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		int at = cave(Code(0).Length);
		plan.Add((at, Code(at)));
		foreach (var call in sites.Calls) plan.Add((call, CodeBuilder.CallPatch(call, at, 5)));
		foreach (var push in sites.Pushes) plan.Add((push, BitConverter.GetBytes(at)));
		foreach (var jump in sites.Jumps) plan.Add((jump, CodeBuilder.JumpPatch(jump, at, 5)));
	}

	/// <summary>The function (cdecl, the stat at [esp+4]) then its 128-byte table, 16 bytes in.</summary>
	private static byte[] Code(int at) => new CodeBuilder(at)
		.Bytes(0x8B, 0x44, 0x24, 0x04)                 // mov eax,[esp+4]        ; the stat
		.Bytes(0x83, 0xE0, 0x7F)                       // and eax,0x7F
		.Bytes([0x0F, 0xB6, 0x80], at + 16)            // movzx eax,byte [eax+table]
		.Bytes(0xC3)                                   // ret
		.Bytes(0xCC)                                   // (padding to the table)
		.Bytes([.. Enumerable.Range(0, 128).Select(Chance)])
		.Build();
}
