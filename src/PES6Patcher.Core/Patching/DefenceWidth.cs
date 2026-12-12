namespace PES6Patcher.Core.Patching;

/// <summary>
/// Tighter defence: the fullbacks stand closer to the pitch's axis when their team defends, and so do the central defenders who mark.
/// </summary>
/// <remarks>
/// Measured in CPU matches, the four deepest outfield players of a team span 36 to 37.5 m of the pitch's width, against 30.7 m in the real
/// Metrica sample games, and the player in a hole is the cause of the user's complaint. The centre backs stand 8 to 12 m from the axis while
/// defending; the fullbacks 17 to 25 m: the line's width is mostly the two fullbacks apart. Two small caves multiply the target's z (the base
/// target 0x3BCDCC0, 0 on the axis): one on the call of the role adjustment in the defending base target (roles 8 and 9, chained after the cave
/// of <see cref="CentralWidth"/> when it is there), one on the call that copies the marked opponent's z into the target in the marking mode
/// (roles up to 7, the central defenders: a fullback marking a winger would stand 7 m inside him, #117). 85 % for the fullbacks and 70 % for the marking resulted together in -3.4 m (37.0 to 33.6 m) and no more sliding in CPU
/// matches, and "much better" for the user in a match, 2026-11-29 (research/patches.json: defence-narrow).
/// </remarks>
internal static class DefenceWidth
{
	/// <summary>Player offset of the role.</summary>
	private const byte Role = 0x10;

	/// <summary>Adds to <paramref name="plan"/> the caves (placed by <paramref name="cave"/>, which takes a size) and the hooks that reach them.</summary>
	internal static void Plan(CentralWidthSites width, DefenceWidthSites sites, PatchOptions options, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (options.FullbackWidth < PatchOptions.MinFullbackWidth)
			throw new ArgumentOutOfRangeException(nameof(options), options.FullbackWidth, null);
		if (options.MarkingWidth < PatchOptions.MinMarkingWidth)
			throw new ArgumentOutOfRangeException(nameof(options), options.MarkingWidth, null);

		if (options.FullbackWidth < 100)
		{
			// what the defending base target's call goes to: the role adjustment, or the cave of the wider central players
			var hooked = plan.FindLast(entry => entry.Va == width.Defending);
			int previous = hooked.Bytes == null ? width.Adjust : width.Defending + 5 + BitConverter.ToInt32(hooked.Bytes, 1);
			var factor = BitConverter.GetBytes(options.FullbackWidth / 100f);

			byte[] Build(int at)
			{
				var code = new CodeBuilder(at);
				code.Bytes(0xFF, 0x74, 0x24, 0x04);                                             // push [esp+4]   (the player, again)
				code.CallTo(previous);                                                          // what the call went to
				code.Bytes(0x83, 0xC4, 0x04);                                                   // add esp, 4
				code.Bytes(0x8B, 0x44, 0x24, 0x04);                                             // mov eax, [esp+4]   (the caller's own copy of the player)
				code.Bytes(0x0F, 0xB6, 0x48, Role);                                             // movzx ecx, byte [eax+0x10]   (role)
				code.Bytes(0x83, 0xE9, 0x08);                                                   // sub ecx, 8
				code.Bytes(0x83, 0xF9, 0x01);                                                   // cmp ecx, 1
				code.Jump(0x77, "done");                                                        // ja .done   (not role 8 or 9)
				code.Bytes([0xD9, 0x05], width.TargetZ);                                        // fld [target z]
				code.AddressOf([0xD8, 0x0D], "factor");                                         // fmul [factor]
				code.Bytes([0xD9, 0x1D], width.TargetZ);                                        // fstp [target z]
				code.Mark("done");
				code.Bytes(0xC3);                                                               // ret
				code.Bytes(0xCC);                                                               // (padding)
				code.Mark("factor");
				code.Bytes(factor);                                                             // the factor, as a float
				return code.Build();
			}

			int at = cave(Build(0).Length);
			plan.Add((at, Build(at)));
			plan.Add((width.Defending, CodeBuilder.CallPatch(width.Defending, at, 5)));
		}

		if (options.MarkingWidth < 100)
		{
			var factor = BitConverter.GetBytes(options.MarkingWidth / 100f);

			byte[] Build(int at)
			{
				var code = new CodeBuilder(at);
				code.Bytes(0xFF, 0x74, 0x24, 0x08);                                             // push [esp+8]   (the marked opponent)
				code.Bytes(0xFF, 0x74, 0x24, 0x08);                                             // push [esp+8]   (the player)
				code.CallTo(sites.MarkingTarget);                                               // the call that copies the opponent's z
				code.Bytes(0x83, 0xC4, 0x08);                                                   // add esp, 8
				code.Bytes(0x8B, 0x44, 0x24, 0x04);                                             // mov eax, [esp+4]   (the caller's player)
				code.Bytes(0x0F, 0xB6, 0x48, Role);                                             // movzx ecx, byte [eax+0x10]   (role)
				code.Bytes(0x83, 0xF9, 0x07);                                                   // cmp ecx, 7
				code.Jump(0x77, "done");                                                        // ja .done   (not a central defender: the fullbacks, 8 and 9, go out to their winger)
				code.Bytes([0xD9, 0x05], width.TargetZ);                                        // fld [target z]
				code.AddressOf([0xD8, 0x0D], "factor");                                         // fmul [factor]
				code.Bytes([0xD9, 0x1D], width.TargetZ);                                        // fstp [target z]
				code.Mark("done");
				code.Bytes(0xC3);                                                               // ret
				code.Bytes(0xCC, 0xCC, 0xCC, 0xCC);                                             // (padding)
				code.Mark("factor");
				code.Bytes(factor);                                                             // the factor, as a float
				return code.Build();
			}

			int at = cave(Build(0).Length);
			plan.Add((at, Build(at)));
			plan.Add((sites.MarkingCall, CodeBuilder.CallPatch(sites.MarkingCall, at, 5)));
		}
	}
}
