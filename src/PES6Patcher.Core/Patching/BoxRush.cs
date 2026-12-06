namespace PES6Patcher.Core.Patching;

/// <summary>
/// Box rush on wing attacks: the forwards and the attacking or wide midfielders go to the posts when their team has the ball on a wing of the final third.
/// </summary>
/// <remarks>
/// Every forward routine of the game holds a player's place behind the opponents' offside line (the last defender), never behind the ball:
/// mode 8 (back to his formation place) 1 to 4 m behind it, mode 0x20 4 m behind it, mode 0x1C 8 m behind it and never past 32 m, so on a wing
/// attack the forwards wait outside the box (in CPU matches 1.3 to 2.3 team-mates in the box when the ball comes in from a wing, against 3.3 to
/// 3.5 in real matches). The function setting a player's place (player, x, z; 0x4C9DC0 in the reference build) jumps to a cave first: for a player
/// of role 24 and up (forwards, attacking and wide midfielders) placing himself (state 7), not on a run behind the line (mode 0x0F), in play, whose
/// team has the ball with a strategy of 2 (normal) or more, when the ball is in the final third (more than 4480 into the half he attacks) and wide of the box (|z| over 5161), his place
/// becomes his post: x = the further of the offside line and the ball (the passer gives the line when he is past the defenders), 256 short of it,
/// at most 12032 (the 6-yard line) for a player on the ball's side, who takes the near post, or 11264 for the others, who take the far post;
/// z = 1000 on that side. Then the call goes on to what the function's start went to (the original start, or the Spread option's cave).
/// Validated on 2026-12-05 (research/patches.json: box-rush-am): a match played by the user (1.94 team-mates in the box when the ball came in from
/// his wing, about 1.0 without; "3 players in the box for a cross") and a CPU A/B (1.94 -> 2.36), with more counters conceded to watch.
/// The strategy test (research/patches.json: box-rush-level, 2026-12-06), asked by the user so that a defensive team keeps its forwards back:
/// with the lowest level forced to 5 no player went to a post in 150 s of a CPU match, at 0 64 did.
/// </remarks>
internal static class BoxRush
{
	/// <summary>The lowest role that rushes: the forwards and the attacking and wide midfielders (the code's forward bound).</summary>
	public const byte Role = 0x18;

	/// <summary>The lowest team strategy (0 defensive to 4 offensive, 2 normal) at which the players rush: none for a defensive team.</summary>
	public const byte MinLevel = 2;

	/// <summary>The ball must be this far into the half the player attacks (the final third, 17.5 m from halfway at 256 units a metre).</summary>
	public const int FinalThird = 4480;

	/// <summary>Half the width of the box (20.16 m): the ball must be wider than this.</summary>
	public const int BoxHalfWidth = 5161;

	/// <summary>How far short of the line the place stays.</summary>
	public const int Margin = 256;

	/// <summary>The deepest place at the near post (the 6-yard line) and at the far post (8.5 m out).</summary>
	public const int NearPost = 12032, FarPost = 11264;

	/// <summary>How far across from the middle a post place is.</summary>
	public const int PostZ = 1000;

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the hook that reaches it.</summary>
	internal static void Plan(BoxRushSites sites, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		// what the function's start goes to: its own start (replayed in the cave), or the cave of the Spread option
		var hooked = plan.FindLast(entry => entry.Va == sites.Entry);
		int? previous = hooked.Bytes == null ? null : sites.Entry + 5 + BitConverter.ToInt32(hooked.Bytes, 1);

		byte[] Build(int at)
		{
			var code = new CodeBuilder(at);
			code.Bytes(0x60);                                                               // pushad   (the player is now at [esp+0x24], x at +0x28, z at +0x2C)
			code.Bytes(0x8B, 0x74, 0x24, 0x24);                                             // mov esi, [esp+0x24]   (the player)
			code.Bytes(0x80, 0x7E, 0x16, 0x07);                                             // cmp byte [esi+0x16], 7   (placing himself)
			code.JumpNear(0x85, "done");                                                    // jne .done
			code.Bytes(0x80, 0x7E, 0x10, Role);                                             // cmp byte [esi+0x10], role
			code.JumpNear(0x82, "done");                                                    // jb .done
			code.Bytes(0x80, 0xBE, 0xDD, 0x01, 0x00, 0x00, 0x0F);                           // cmp byte [esi+0x1DD], 0x0F   (on a run behind the line)
			code.JumpNear(0x84, "done");                                                    // je .done
			code.Bytes([0x80, 0x3D], sites.RestartState).Bytes(0x00);                       // cmp byte [restart], 0
			code.JumpNear(0x85, "done");                                                    // jne .done   (a stop)
			code.Bytes(0x0F, 0xB6, 0x46, 0x12);                                             // movzx eax, byte [esi+0x12]   (his team)
			code.Bytes([0x80, 0xB8], sites.OtherSideHasBall).Bytes(0x00);                   // cmp byte [eax+other side has the ball], 0
			code.JumpNear(0x85, "done");                                                    // jne .done
			code.Bytes([0x80, 0xB8], sites.AttackLevel).Bytes(MinLevel);                    // cmp byte [eax+team strategy], lowest level
			code.JumpNear(0x82, "done");                                                    // jb .done   (a defensive strategy)
			code.Bytes([0x8B, 0x0D], sites.Ball);                                           // mov ecx, [ball]
			code.Bytes(0x85, 0xC9);                                                         // test ecx, ecx
			code.JumpNear(0x84, "done");                                                    // je .done
			code.Bytes(0x83, 0xEC, 0x10);                                                   // sub esp, 16   (four ints: ball x, ball z, line, scratch)
			code.Bytes(0xD9, 0x41, 0x10);                                                   // fld dword [ecx+0x10]   (ball x)
			code.Bytes(0xDE, 0x4E, 0x14);                                                   // fimul word [esi+0x14]   (his attacking direction, +1 or -1)
			code.Bytes(0xDB, 0x1C, 0x24);                                                   // fistp dword [esp]
			code.Bytes(0xD9, 0x41, 0x18);                                                   // fld dword [ecx+0x18]   (ball z)
			code.Bytes(0xDB, 0x5C, 0x24, 0x04);                                             // fistp dword [esp+4]
			code.Bytes(0x0F, 0xB6, 0x46, 0x13);                                             // movzx eax, byte [esi+0x13]   (his camp)
			code.Bytes(0x35, 0x01, 0x00, 0x00, 0x00);                                       // xor eax, 1   (the other camp)
			code.Bytes([0xD9, 0x04, 0x85], sites.OffsideLine);                              // fld dword [eax*4+offside line]
			code.Bytes(0xDE, 0x4E, 0x14);                                                   // fimul word [esi+0x14]
			code.Bytes(0xDB, 0x5C, 0x24, 0x08);                                             // fistp dword [esp+8]
			code.Bytes(0x8B, 0x04, 0x24);                                                   // mov eax, [esp]
			code.Bytes([0x3D], FinalThird);                                                 // cmp eax, final third
			code.Jump(0x7E, "pop");                                                         // jle .pop
			code.Bytes(0x8B, 0x54, 0x24, 0x04);                                             // mov edx, [esp+4]
			code.Bytes(0x85, 0xD2);                                                         // test edx, edx
			code.Jump(0x79, "abs");                                                         // jns .abs
			code.Bytes(0xF7, 0xDA);                                                         // neg edx
			code.Mark("abs");
			code.Bytes([0x81, 0xFA], BoxHalfWidth);                                         // cmp edx, half the box width
			code.Jump(0x7E, "pop");                                                         // jle .pop   (the ball is not wide)
			code.Bytes(0x8B, 0x5C, 0x24, 0x08);                                             // mov ebx, [esp+8]   (the line)
			code.Bytes(0x39, 0xC3);                                                         // cmp ebx, eax
			code.Jump(0x7D, "line");                                                        // jge .line
			code.Bytes(0x89, 0xC3);                                                         // mov ebx, eax   (the ball is past the line: it is the line)
			code.Mark("line");
			code.Bytes([0x81, 0xEB], Margin);                                               // sub ebx, margin
			code.Bytes(0xD9, 0x86, 0xE8, 0x00, 0x00, 0x00);                                 // fld dword [esi+0xE8]   (his z)
			code.Bytes(0xDB, 0x5C, 0x24, 0x0C);                                             // fistp dword [esp+0xC]
			code.Bytes(0x8B, 0x54, 0x24, 0x04);                                             // mov edx, [esp+4]   (ball z)
			code.Bytes([0xBF], PostZ);                                                      // mov edi, post z
			code.Bytes(0x85, 0xD2);                                                         // test edx, edx
			code.Jump(0x79, "side");                                                        // jns .side
			code.Bytes(0xF7, 0xDF);                                                         // neg edi   (edi = post z on the ball's side)
			code.Mark("side");
			code.Bytes([0xB9], NearPost);                                                   // mov ecx, near post
			code.Bytes(0x8B, 0x44, 0x24, 0x0C);                                             // mov eax, [esp+0xC]
			code.Bytes(0x31, 0xD0);                                                         // xor eax, edx
			code.Jump(0x79, "near");                                                        // jns .near   (he is on the ball's side)
			code.Bytes(0xF7, 0xDF);                                                         // neg edi
			code.Bytes([0xB9], FarPost);                                                    // mov ecx, far post
			code.Mark("near");
			code.Bytes(0x39, 0xCB);                                                         // cmp ebx, ecx
			code.Jump(0x7E, "deep");                                                        // jle .deep
			code.Bytes(0x89, 0xCB);                                                         // mov ebx, ecx
			code.Mark("deep");
			code.Bytes(0x89, 0x5C, 0x24, 0x0C);                                             // mov [esp+0xC], ebx
			code.Bytes(0xDB, 0x44, 0x24, 0x0C);                                             // fild dword [esp+0xC]
			code.Bytes(0xDE, 0x4E, 0x14);                                                   // fimul word [esi+0x14]
			code.Bytes(0xD9, 0x5C, 0x24, 0x38);                                             // fstp dword [esp+0x38]   (x)
			code.Bytes(0x89, 0x7C, 0x24, 0x0C);                                             // mov [esp+0xC], edi
			code.Bytes(0xDB, 0x44, 0x24, 0x0C);                                             // fild dword [esp+0xC]
			code.Bytes(0xD9, 0x5C, 0x24, 0x3C);                                             // fstp dword [esp+0x3C]   (z)
			code.Mark("pop");
			code.Bytes(0x83, 0xC4, 0x10);                                                   // add esp, 16
			code.Mark("done");
			code.Bytes(0x61);                                                               // popad
			if (previous is int next)
				code.JumpTo(next);                                                          // jmp what the start went to
			else
			{
				code.Bytes(0x56);                                                           // push esi   (the start, replayed)
				code.Bytes(0x8B, 0x74, 0x24, 0x08);                                         // mov esi, [esp+8]
				code.JumpTo(sites.Entry + 5);                                               // jmp back
			}
			return code.Build();
		}

		int at = cave(Build(0).Length);
		plan.Add((at, Build(at)));
		plan.Add((sites.Entry, CodeBuilder.JumpPatch(sites.Entry, at, 5)));
	}
}
