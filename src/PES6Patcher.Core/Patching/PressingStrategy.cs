namespace PES6Patcher.Core.Patching;

/// <summary>
/// Pressing strategy: a team with the Pressing strategy on presses with more players.
/// </summary>
/// <remarks>
/// The pressing state 0x43 (67) is entered only by the side's chosen player and its two extra chasers, which pick_extra_chasers
/// (0x4CA6A0 in the reference build) picks each frame among the players closer to the ball than a squared distance of 0x40000
/// (<see cref="PressingStrategySites.Threshold"/>). So few are near enough that a side almost never has two pressers at once, and the
/// Pressing strategy (id 7, "Coller l'adversaire" in the French menus) only moves the formation targets towards the ball. The distance
/// test jumps to a cave first: when one of the 4 active strategies of the player's team (+0x12, as the game reads them) is Pressing, the
/// threshold is 0x400000 (twice the distance), otherwise the game's 0x40000. The cap of one presser per side for the chosen player is kept.
/// Validated in game on 2026-12-14 (research/patches.json: pressing-strategy-wide): France - England at x2, 120 s, Pressing forced for
/// one team: 2 or more pressers of that team in 38 samples against 6 for the other, both ways; and a match played by the user (the
/// computer pressed much more once it was losing). Always on for both teams, it was too much (pressing-wide-designation, rejected).
/// </remarks>
internal static class PressingStrategy
{
	/// <summary>The Pressing strategy's id.</summary>
	public const byte Strategy = 7;

	/// <summary>The game's threshold and the one used with the strategy on (squared distance to the ball).</summary>
	public const int GameThreshold = 0x40000, WideThreshold = 0x400000;

	/// <summary>The hook: cmp ebp,imm32 ; jnc rel8, 8 bytes.</summary>
	public const int HookLength = 8;

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the hook that reaches it.</summary>
	public static void Plan(PressingStrategySites sites, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		int at = cave(Code(0, sites).Length);
		plan.Add((at, Code(at, sites)));
		plan.Add((sites.Threshold, CodeBuilder.JumpPatch(sites.Threshold, at, HookLength)));
	}

	internal static byte[] Code(int at, PressingStrategySites sites) => new CodeBuilder(at)
		.Bytes(0x50)                                                // push eax
		.Bytes(0x0F, 0xB6, 0x47, 0x12)                              // movzx eax,byte [edi+0x12]   (his team: the 4 slots at eax*4)
		.Bytes([0x80, 0x3C, 0x85], sites.ActiveStrategies).Bytes(Strategy)       // cmp byte [eax*4+active strategies],7   (slot 0)
		.Jump(0x74, "wide")                                                     // je .wide
		.Bytes([0x80, 0x3C, 0x85], sites.ActiveStrategies + 1).Bytes(Strategy)   // cmp byte [eax*4+active strategies+1],7
		.Jump(0x74, "wide")                                                     // je .wide
		.Bytes([0x80, 0x3C, 0x85], sites.ActiveStrategies + 2).Bytes(Strategy)   // cmp byte [eax*4+active strategies+2],7
		.Jump(0x74, "wide")                                                     // je .wide
		.Bytes([0x80, 0x3C, 0x85], sites.ActiveStrategies + 3).Bytes(Strategy)   // cmp byte [eax*4+active strategies+3],7
		.Jump(0x74, "wide")                                                     // je .wide
		.Bytes(0x58)                                                // pop eax
		.Bytes([0x81, 0xFD], GameThreshold)                         // cmp ebp,0x40000   (replayed)
		.Jump(0xEB, "check")                                        // jmp .check
		.Mark("wide")
		.Bytes(0x58)                                                // pop eax
		.Bytes([0x81, 0xFD], WideThreshold)                         // cmp ebp,0x400000
		.Mark("check")
		.JumpNear(0x83, sites.Skip)                                 // jae skip   (replayed jnc: too far)
		.JumpTo(sites.Threshold + HookLength)                       // jmp back
		.Build();
}
