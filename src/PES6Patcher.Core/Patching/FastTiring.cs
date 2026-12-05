namespace PES6Patcher.Core.Patching;

/// <summary>
/// Fast players tire faster: every energy loss of a player whose top speed is over 75 grows by a share per point over 75.
/// </summary>
/// <remarks>
/// The energy drain (0x4B92A0, 109 callers: the sprint meter, the actions...) is the only code that lowers a player's energy (stats +0x70);
/// below half of the maximum, the game lowers his top speed and acceleration. A loss is already scaled there by (100 + x) / 100, x from 0 to 10
/// (from a global value). Here the 6 bytes of that scaling jump to a cave that adds (top speed - 75) * percent, so the factor becomes
/// (100 + x + (top speed - 75) * percent) / 100: at 4 %, x1.96 at 99, x1.76 at 94, x1.16 at 79, unchanged at 75 and below.
/// Measured over whole CPU demo matches against the same match without it, 2026-12-04 (research/patches.json: energy-drain, energy-drain-k4):
/// at 2 %, the fast players lost 10 to 13 more points of energy but only crossed half in the last 40 s; at 4 %, 12 to 19 more points from
/// 85 to 94 in top speed, and the fast players with little stamina crossed half from 4 min 15 s and lost 4 to 5 points of top speed.
/// </remarks>
internal static class FastTiring
{
	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the hook that reaches it.</summary>
	internal static void Plan(FastTiringSites sites, PatchOptions options, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (options.FastTiringPercent is < PatchOptions.MinFastTiring or > PatchOptions.MaxFastTiring)
			throw new ArgumentOutOfRangeException(nameof(options), options.FastTiringPercent, null);

		byte[] Build(int at)
		{
			var code = new CodeBuilder(at);
			code.Bytes(0x0F, 0xB6, 0x46, 0x12);                                             // movzx eax, byte [esi+0x12]   (team)
			code.Bytes(0xC1, 0xE0, 0x05);                                                   // shl eax, 5
			code.Bytes(0x0F, 0xB6, 0x56, 0x11);                                             // movzx edx, byte [esi+0x11]   (slot)
			code.Bytes(0x03, 0xC2);                                                         // add eax, edx
			code.Bytes(0x69, 0xC0, 0x48, 0x03, 0x00, 0x00);                                 // imul eax, eax, 0x348   (stats record)
			code.Bytes([0x0F, 0xB6, 0x80], sites.TopSpeed);                                 // movzx eax, byte [eax+top speed]
			code.Bytes(0x83, 0xE0, 0x7F);                                                   // and eax, 0x7F
			code.Bytes(0x83, 0xE8, 0x4B);                                                   // sub eax, 75
			code.Jump(0x7F, "scale");                                                       // jg .scale
			code.Bytes(0x33, 0xC0);                                                         // xor eax, eax   (75 and below: unchanged)
			code.Mark("scale");
			code.Bytes(0x6B, 0xC0, (byte)options.FastTiringPercent);                        // imul eax, eax, percent
			code.Bytes(0x8D, 0x4C, 0x07, 0x64);                                             // lea ecx, [edi+eax+0x64]   (the game's factor, plus the share)
			code.Bytes(0x0F, 0xAF, 0xCB);                                                   // imul ecx, ebx   (the loss, as the game does)
			code.JumpTo(sites.Back);                                                        // jmp back
			return code.Build();
		}

		int at = cave(Build(0).Length);
		plan.Add((at, Build(at)));
		plan.Add((sites.Scale, CodeBuilder.JumpPatch(sites.Scale, at, 6)));
	}
}
