namespace PES6Patcher.Core.Patching;

/// <summary>
/// Lower header passes: the height the game gives a header pass is scaled to a share of it, so the ball no longer goes up in a bell.
/// </summary>
/// <remarks>
/// A header pass (player state 36 or 38) calls the kick function (kick_ball, 0x478020 in the reference build) from one place only
/// (<see cref="HeaderPassSites.Call"/>, 0x62A1D5): the arguments are the player, the direction, the speed, the height and a flag. In a training
/// session of 13 header passes the height argument went from -12 to 45 and the ball rose 1.5 to 4.5 m; the three bells of 4.4 to 4.6 m all had a
/// height of 39 or more. The call goes to a cave that multiplies the height (the 4th argument) by <see cref="PatchOptions.HeaderPass"/> / 100,
/// then jumps to the kick function: the return address on the stack is the call's, so the kick function returns where the game went on. The
/// speed is left alone, and so is every other kick. It applies to every player (humans and computer).
/// Validated in game on 2026-12-21 (research/patches.json: header-pass-lower, and header-pass-patcher for this cave): with 50 %, the 8 passes whose
/// landing was read rose 1.7 to 2.7 m over 7 to 13 m, and the user found them "very good as they are".
/// </remarks>
internal static class HeaderPass
{
	/// <summary>The hook: the 5 bytes of the call.</summary>
	public const int HookLength = 5;

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the call that reaches it.</summary>
	public static void Plan(HeaderPassSites sites, int percent, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (percent is < PatchOptions.MinHeaderPass or > PatchOptions.MaxHeaderPass) throw new ArgumentOutOfRangeException(nameof(percent), percent, null);
		int at = cave(Code(0, sites, percent).Length);
		plan.Add((at, Code(at, sites, percent)));
		plan.Add((sites.Call, CodeBuilder.CallPatch(sites.Call, at, HookLength)));
	}

	/// <summary>The cave, entered by the call: [esp] = the return address, then the player, the direction, the speed, the height (+0x10) and the flag.</summary>
	internal static byte[] Code(int at, HeaderPassSites sites, int percent) => new CodeBuilder(at)
		.Bytes(0x51)                                                // push ecx
		.Bytes(0x52)                                                // push edx
		.Bytes(0x8B, 0x44, 0x24, 0x18)                              // mov eax,[esp+0x18]   (the height: 0x10 + the two pushes)
		.Bytes([0x69, 0xC0], percent)                               // imul eax,eax,percent
		.Bytes(0x99)                                                // cdq
		.Bytes([0xB9], 100)                                         // mov ecx,100
		.Bytes(0xF7, 0xF9)                                          // idiv ecx   (eax = height x percent / 100, toward 0)
		.Bytes(0x89, 0x44, 0x24, 0x18)                              // mov [esp+0x18],eax
		.Bytes(0x5A)                                                // pop edx
		.Bytes(0x59)                                                // pop ecx
		.JumpTo(sites.Kick)                                         // jmp kick_ball   (it returns to the call's return address)
		.Build();
}
