namespace PES6Patcher.Core.Patching;

/// <summary>
/// Gentler headers (#138): a header at goal rises at most <see cref="PatchOptions.HeaderRise"/> cm above the contact, so it no longer
/// loops up and flies metres over the bar.
/// </summary>
/// <remarks>
/// The game's headers leave with any height: in its CPU matches half of the headers at goal go flat or down, but a quarter loop up by more
/// than 1 m (up to 3.9 m), and every header that crossed the goal line more than 1 m above the bar had risen 2.1 to 3.9 m.
/// At the end of the kick function (kick_ball, 0x478020 in the reference build), the call of the trajectory prediction
/// (<see cref="HeaderRiseSites.Call"/>) goes to a cave instead. The cave runs the prediction, which fills the ball's trajectory table
/// (x at ball +0x47C + 4i, y at +0x7FC + 4i, floats, frames 1 to the landing one; y grows downward). For a header (player state +0x16 of
/// 30, 33 or 34) whose ball goes toward the goal the player's team attacks (byte +0x14: +1 = the positive x side) and that is taken within
/// 30 m of that goal line, the rise is the contact height (ball +0x14) minus the highest point of the table (first 100 frames). Above
/// the limit, the vertical speed (ball +0x30) is scaled by sqrt(limit / rise) (the rise goes with its square) and the prediction runs again,
/// so the landing point the game reads after it is the final one. <see cref="PatchOptions.HeaderRiseTeams"/> keeps it to the humans
/// (pad index +0x47 below 8) or to the computer.
/// Validated in game on 2026-12-19 (research/patches.json: header-rise): on a test build over every forward kick, 13 rises of 1.9 to 9.8 m
/// came down to 1.05-1.27 m with a limit of 256 (1 m), hence 224 units for 1 m (the table is frame by frame); in a pad test (training,
/// corners), 3 headers in 29 were capped (1.26-1.83 m to 0.89-0.93 m) and the user found the headers good.
/// </remarks>
internal static class HeaderRise
{
	/// <summary>Player states (+0x16) of the headers at goal (30, 33, 34; the header passes are 36 and 38).</summary>
	public const byte StateA = 30, StateB = 33, StateC = 34;

	/// <summary>Game units of rise per cm of the setting: 2.24 (224 for 1 m, measured: 256 a metre in the field, less what the frame steps add).</summary>
	public const int UnitsPerMetre = 224;

	/// <summary>Within this distance of the goal line (30 m, 256 units a metre; the goal line is at 13440), a header is at goal.</summary>
	public const int Zone = 13440 - 30 * 256;

	/// <summary>Frames of the trajectory table read for the highest point.</summary>
	public const int Frames = 100;

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the call that reaches it.</summary>
	public static void Plan(HeaderRiseSites sites, int rise, int teams, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (rise is < PatchOptions.MinHeaderRise or > PatchOptions.MaxHeaderRise) throw new ArgumentOutOfRangeException(nameof(rise), rise, null);
		if (teams is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(teams), teams, null);
		int at = cave(Code(0, sites, rise, teams).Length);
		plan.Add((at, Code(at, sites, rise, teams)));
		plan.Add((sites.Call, CodeBuilder.CallPatch(sites.Call, at, 5)));
	}

	/// <summary>The cave; locals at [esp] (scratch), [esp+4] (dx, then the rise), [esp+8] (the landing frame), [esp+0xC] (x0, then the limit).</summary>
	internal static byte[] Code(int at, HeaderRiseSites sites, int rise, int teams)
	{
		int limit = rise * UnitsPerMetre / 100;
		var code = new CodeBuilder(at)
			.Bytes(0x60)                                                // pushad
			.Bytes(0x83, 0xEC, 0x10)                                    // sub esp,0x10   (locals)
			.Bytes(0x6A, 0x01, 0x6A, 0x00)                              // push 1 ; push 0
			.CallTo(sites.Predict)                                      // call ball_trajectory_predict   (the game's call)
			.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
			.Bytes(0x89, 0x44, 0x24, 0x08)                              // mov [esp+8],eax   (landing frame)
			.Bytes(0x8B, 0x74, 0x24, 0x4C)                              // mov esi,[esp+0x4C]   (kick_ball's player: locals, pushad, 2 returns, 2 args, 3 saved)
			.Bytes(0x0F, 0xB6, 0x46, 0x16)                              // movzx eax,byte [esi+0x16]   (his state)
			.Bytes(0x3C, StateA).Jump(0x74, "header")                   // cmp al,30 ; je .header
			.Bytes(0x3C, StateB).Jump(0x74, "header")                   // cmp al,33 ; je .header
			.Bytes(0x3C, StateC).JumpNear(0x85, "done")                 // cmp al,34 ; jne .done
			.Mark("header");
		if (teams != 0)
			code.Bytes(0x80, 0x7E, 0x47, 0x08)                          // cmp byte [esi+0x47],8   (pad index: 8 = the computer)
				.JumpNear(teams == 1 ? (byte)0x83 : (byte)0x82, "done"); // jae .done (humans only) / jb .done (computer only)
		code.Bytes([0x8B, 0x1D], sites.Ball)                            // mov ebx,[ball]
			.Bytes(0xD9, 0x43, 0x10)                                    // fld dword [ebx+0x10]   (x at the contact)
			.Bytes(0xDB, 0x5C, 0x24, 0x0C)                              // fistp dword [esp+0xC]
			.Bytes(0xD9, 0x83, 0x80, 0x04, 0x00, 0x00)                  // fld dword [ebx+0x480]   (x at frame 1)
			.Bytes(0xD8, 0x63, 0x10)                                    // fsub dword [ebx+0x10]
			.Bytes(0xDB, 0x5C, 0x24, 0x04)                              // fistp dword [esp+4]   (dx)
			.Bytes(0x0F, 0xBE, 0x46, 0x14)                              // movsx eax,byte [esi+0x14]   (the side his team attacks: +1 / -1)
			.Bytes(0x8B, 0x4C, 0x24, 0x04)                              // mov ecx,[esp+4]
			.Bytes(0x31, 0xC1)                                          // xor ecx,eax
			.JumpNear(0x88, "done")                                     // js .done   (the ball goes the other way)
			.Bytes(0x8B, 0x4C, 0x24, 0x0C)                              // mov ecx,[esp+0xC]
			.Bytes(0x85, 0xC0, 0x79, 0x02, 0xF7, 0xD9)                  // test eax,eax ; jns +2 ; neg ecx   (x towards that goal)
			.Bytes([0x81, 0xF9], Zone)                                  // cmp ecx,Zone
			.JumpNear(0x8C, "done")                                     // jl .done   (more than 30 m from the goal line)
			.Bytes([0xBA], int.MaxValue)                                // mov edx,0x7FFFFFFF   (highest point: the lowest y)
			.Bytes(0xBF, 0x01, 0x00, 0x00, 0x00)                        // mov edi,1
			.Mark("frame")
			.Bytes(0x3B, 0x7C, 0x24, 0x08)                              // cmp edi,[esp+8]
			.Jump(0x7F, "top")                                          // jg .top
			.Bytes(0x83, 0xFF, Frames)                                  // cmp edi,100
			.Jump(0x7F, "top")                                          // jg .top
			.Bytes(0xD9, 0x84, 0xBB, 0xFC, 0x07, 0x00, 0x00)            // fld dword [ebx+edi*4+0x7FC]   (y at frame i)
			.Bytes(0xDB, 0x1C, 0x24)                                    // fistp dword [esp]
			.Bytes(0x8B, 0x04, 0x24)                                    // mov eax,[esp]
			.Bytes(0x39, 0xD0)                                          // cmp eax,edx
			.Jump(0x7D, "next")                                         // jge .next
			.Bytes(0x89, 0xC2)                                          // mov edx,eax
			.Mark("next")
			.Bytes(0x47)                                                // inc edi
			.Jump(0xEB, "frame")                                        // jmp .frame
			.Mark("top")
			.Bytes(0xD9, 0x43, 0x14)                                    // fld dword [ebx+0x14]   (y at the contact)
			.Bytes(0xDB, 0x1C, 0x24)                                    // fistp dword [esp]
			.Bytes(0x8B, 0x04, 0x24)                                    // mov eax,[esp]
			.Bytes(0x29, 0xD0)                                          // sub eax,edx   (the rise)
			.Bytes([0x3D], limit)                                       // cmp eax,limit
			.Jump(0x7E, "done")                                         // jle .done
			.Bytes(0x89, 0x44, 0x24, 0x04)                              // mov [esp+4],eax
			.Bytes([0xC7, 0x44, 0x24, 0x0C], limit)                     // mov dword [esp+0xC],limit
			.Bytes(0xDB, 0x44, 0x24, 0x0C)                              // fild dword [esp+0xC]
			.Bytes(0xDB, 0x44, 0x24, 0x04)                              // fild dword [esp+4]
			.Bytes(0xDE, 0xF9)                                          // fdivp st(1),st   (limit / rise)
			.Bytes(0xD9, 0xFA)                                          // fsqrt
			.Bytes(0xD8, 0x4B, 0x30)                                    // fmul dword [ebx+0x30]   (the vertical speed)
			.Bytes(0xD9, 0x5B, 0x30)                                    // fstp dword [ebx+0x30]
			.Bytes(0x6A, 0x01, 0x6A, 0x00)                              // push 1 ; push 0
			.CallTo(sites.Predict)                                      // call ball_trajectory_predict   (again: the landing point is read after it)
			.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
			.Mark("done")
			.Bytes(0x83, 0xC4, 0x10)                                    // add esp,0x10
			.Bytes(0x61)                                                // popad
			.Bytes(0xC3);                                               // ret
		return code.Build();
	}
}
