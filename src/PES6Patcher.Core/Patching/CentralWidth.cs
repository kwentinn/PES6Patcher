namespace PES6Patcher.Core.Patching;

/// <summary>
/// Wider central players: the centre backs and the central midfielders and forwards place themselves a little further from the pitch's axis.
/// </summary>
/// <remarks>
/// The game's players crowd the middle of the pitch: measured in CPU matches against the Metrica sample games (real players, 5 Hz), the
/// ten outfield players ranked by width are 1 to 2.5 m too close to the axis from the third widest on, and the central box (|x| &lt; 17.5 m,
/// |z| &lt; 11.3 m) holds 35 % more players than in real matches. Both routines that build a base target (when the team defends and when
/// it attacks) call the same role adjustment just before they read the target; here that call goes through a cave that makes it, then
/// multiplies the target's z (the pitch width, 0 on the axis) by a factor. It covers the roles up to 7 (defenders), 10 to 21 (midfielders)
/// and 0x21 and over (forwards), not the fullbacks (8, 9) nor the wide midfielders (22 to 28), who already stand wide.
/// 120 % changed nothing (the marking recomputes the target), 150 % made the ranks a little too wide with the ball, 135 % a little narrow
/// without it; 140 % was judged by the user in a match, 2026-11-28 (research/patches.json: central-wider-x14).
/// </remarks>
internal static class CentralWidth
{
	/// <summary>Player offset of the role.</summary>
	private const byte Role = 0x10;

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the two hooks that reach it.</summary>
	internal static void Plan(CentralWidthSites sites, PatchOptions options, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (options.CentralWidth is < PatchOptions.MinCentralWidth or > PatchOptions.MaxCentralWidth)
			throw new ArgumentOutOfRangeException(nameof(options), options.CentralWidth, null);
		var factor = BitConverter.GetBytes(options.CentralWidth / 100f);

		byte[] Build(int at)
		{
			var code = new CodeBuilder(at);
			code.Bytes(0xFF, 0x74, 0x24, 0x04);                                             // push [esp+4]   (the player, again)
			code.CallTo(sites.Adjust);                                                      // the role adjustment
			code.Bytes(0x83, 0xC4, 0x04);                                                   // add esp, 4
			code.Bytes(0x8B, 0x44, 0x24, 0x04);                                             // mov eax, [esp+4]   (the caller's own copy of the player)
			code.Bytes(0x0F, 0xB6, 0x48, Role);                                             // movzx ecx, byte [eax+0x10]   (role)
			code.Bytes(0x83, 0xF9, 0x07);                                                   // cmp ecx, 7
			code.Jump(0x76, "scale");                                                       // jbe .scale
			code.Bytes(0x8D, 0x51, 0xF6);                                                   // lea edx, [ecx-10]
			code.Bytes(0x83, 0xFA, 0x0B);                                                   // cmp edx, 11
			code.Jump(0x76, "scale");                                                       // jbe .scale   (roles 10 to 21)
			code.Bytes(0x83, 0xF9, 0x21);                                                   // cmp ecx, 0x21
			code.Jump(0x72, "done");                                                        // jb .done
			code.Mark("scale");
			code.Bytes([0xD9, 0x05], sites.TargetZ);                                        // fld [target z]
			code.AddressOf([0xD8, 0x0D], "factor");                                         // fmul [factor]
			code.Bytes([0xD9, 0x1D], sites.TargetZ);                                        // fstp [target z]
			code.Mark("done");
			code.Bytes(0xC3);                                                               // ret
			code.Mark("factor");
			code.Bytes(factor);                                                             // the factor, as a float
			return code.Build();
		}

		int at = cave(Build(0).Length);
		plan.Add((at, Build(at)));
		plan.Add((sites.Defending, CodeBuilder.CallPatch(sites.Defending, at, 5)));
		plan.Add((sites.Attacking, CodeBuilder.CallPatch(sites.Attacking, at, 5)));
	}
}
