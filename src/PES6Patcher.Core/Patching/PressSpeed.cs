namespace PES6Patcher.Core.Patching;

/// <summary>
/// Pressing speed: the player a human controls and who presses with the pressing button alone runs at most at the chosen share of the
/// sprint speed, so he follows the stick instead of rushing past the carrier.
/// </summary>
/// <remarks>
/// In the pressing state (0x523A70 in the reference build) the target speed is fixed to 0x1900, the sprint maximum, when R1 is not held,
/// whatever the stick says, and the current speed is blended towards it ((3 x target + current) / 4 each frame): a defender who holds the
/// button alone sprints at the carrier and is beaten by a feint. The target is loaded at <see cref="PressSpeedSites.Hook"/>
/// (mov eax,0x1900 ; jmp), the hook goes to a cave that loads <see cref="PatchOptions.PressSpeed"/> % of 0x1900 for a human player (byte +0x24
/// of the player is 0) and keeps 0x1900 for the computer, then jumps where the game went on.
/// Validated in game on 2026-12-19 (research/patches.json: press-speed-human): the user played a match with 80 % and found the pressing
/// better; the cave was run on a CPU demo (computer branch only) without a crash.
/// </remarks>
internal static class PressSpeed
{
	/// <summary>The game's target speed: the sprint maximum (256 units a metre and a second, 25 m/s...: 6400 units).</summary>
	public const int GameSpeed = 0x1900;

	/// <summary>The hook: mov eax,imm32 ; jmp rel8, 7 bytes.</summary>
	public const int HookLength = 7;

	/// <summary>The target speed of a human player for a setting in %.</summary>
	public static int Speed(int percent) => GameSpeed * percent / 100;

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the hook that reaches it.</summary>
	public static void Plan(PressSpeedSites sites, int percent, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (percent is < PatchOptions.MinPressSpeed or > PatchOptions.MaxPressSpeed) throw new ArgumentOutOfRangeException(nameof(percent), percent, null);
		int at = cave(Code(0, sites, percent).Length);
		plan.Add((at, Code(at, sites, percent)));
		plan.Add((sites.Hook, CodeBuilder.JumpPatch(sites.Hook, at, HookLength)));
	}

	internal static byte[] Code(int at, PressSpeedSites sites, int percent) => new CodeBuilder(at)
		.Bytes(0x80, 0x7E, 0x24, 0x00)                              // cmp byte [esi+0x24],0   (0 = a human player, else the computer)
		.Jump(0x75, "computer")                                     // jne .computer
		.Bytes([0xB8], Speed(percent))                              // mov eax,speed   (the human's target)
		.Jump(0xEB, "go")                                           // jmp .go
		.Mark("computer")
		.Bytes([0xB8], GameSpeed)                                   // mov eax,0x1900   (replayed)
		.Mark("go")
		.JumpTo(sites.Continue)                                     // jmp back   (where the replayed jmp went)
		.Build();
}
