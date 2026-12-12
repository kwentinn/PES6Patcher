namespace PES6Patcher.Core.Patching;

/// <summary>
/// Counter-attack long ball: a computer team with the Counter attack strategy on plays its long passes out of its own half as lofted passes.
/// </summary>
/// <remarks>
/// The computer plays through virtual buttons: its pressed buttons (player +0xB4) go through the same function as a pad's
/// (<see cref="CounterLongBallSites.Entry"/>, 0x4D9B20 in the reference build), which turns them into the requested action
/// (cross 0x4000 a ground pass, circle 0x2000 a lofted pass). Its start jumps to a cave first: for a computer player (+0x47, his
/// pad, 8 or more) who is the ball carrier and presses the cross, when his team has the Counter attack strategy (id 8) on in one
/// of its 4 slots and the ball is in his own half (the sign of the ball's x differs from his attacking direction +0x14), the cave
/// looks at the receiver the game has already chosen for the ground pass (+0x48, a player id): when he is a team-mate, ahead of the
/// carrier (the x gap has the sign of the attacking direction) and more than <see cref="Metres"/> m away (positions +0xE0 / +0xE8),
/// the cross becomes the circle: a lofted pass instead of a ground pass. Short passes, sideways and back passes stay on the ground.
/// The kick stays the game's; human players are not touched. Counter attack already holds the forwards against the opponents'
/// offside line, so they are the long balls' targets.
/// First version (1.46.0): one cross in two out of the own half, whatever the receiver; it also lobbed short passes between defenders
/// and back passes to the keeper (#115).
/// Validated in game on 2026-12-12 (research/patches.json: counter-longball-far): the receiver +0x48 read at the press was the real
/// one for 36 of 41 passes that reached a team-mate (counter-longball-probe); 4 computer-vs-computer matches A/B France - England,
/// England (Counter attack on), passes from its own half: lofted 10 % (game), 55 % (first version), 33 % (this one); completed
/// lofted passes under 20 m 1 in 5, 7 in 15, 1 in 6; median length 36 m, 20 m, 31 m.
/// </remarks>
internal static class CounterLongBall
{
	/// <summary>The Counter attack strategy's id.</summary>
	public const byte Strategy = 8;

	/// <summary>The cross (ground pass) and circle (lofted pass) bits of the pressed buttons.</summary>
	public const int Cross = 0x4000, Circle = 0x2000;

	/// <summary>The receiver must be farther than this (metres, 256 units each) for the pass to become a lofted one.</summary>
	public const int Metres = 25;

	/// <summary>The players' positions x and z (floats).</summary>
	public const int PositionX = 0xE0, PositionZ = 0xE8;

	/// <summary>A player's size in the player array, and the last id on the pitch (1-11 one team, 12-22 the other).</summary>
	public const int PlayerSize = 0x240, LastId = 22, TeamSize = 11;

	/// <summary>The hook: the two moves after the three pushes (mov esi,[esp+0x10] ; mov ebp,[esi+0xB0]), 10 bytes.</summary>
	public const int HookOffset = 3, HookLength = 10;

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the hook that reaches it.</summary>
	public static void Plan(CounterLongBallSites sites, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		int at = cave(Code(0, sites).Length);
		plan.Add((at, Code(at, sites)));
		plan.Add((sites.Entry + HookOffset, CodeBuilder.JumpPatch(sites.Entry + HookOffset, at, HookLength)));
	}

	internal static byte[] Code(int at, CounterLongBallSites sites) => new CodeBuilder(at)
		.Bytes(0x8B, 0x74, 0x24, 0x10)                              // mov esi,[esp+0x10]   (the player; replayed)
		.Bytes(0x60)                                                // pushad
		.Bytes(0x80, 0x7E, 0x47, 0x08)                              // cmp byte [esi+0x47],8   (his pad)
		.JumpNear(0x82, "done")                                     // jb .done   (a human)
		.Bytes([0xA0], sites.Carrier)                               // mov al,[carrier]
		.Bytes(0x38, 0x06)                                          // cmp [esi],al
		.JumpNear(0x85, "done")                                     // jne .done   (not the carrier)
		.Bytes([0xF7, 0x86, 0xB4, 0x00, 0x00, 0x00], Cross)         // test dword [esi+0xB4],cross
		.JumpNear(0x84, "done")                                     // jz .done
		.Bytes(0x0F, 0xB6, 0x46, 0x12)                              // movzx eax,byte [esi+0x12]   (his team)
		.Bytes([0x8B, 0x04, 0x85], sites.ActiveStrategies)          // mov eax,[eax*4+active strategies]   (the 4 slots)
		.Bytes(0x3C, Strategy)                                      // cmp al,8
		.JumpNear(0x84, "counter")                                  // je .counter
		.Bytes(0x80, 0xFC, Strategy)                                // cmp ah,8
		.JumpNear(0x84, "counter")                                  // je .counter
		.Bytes(0xC1, 0xE8, 0x10)                                    // shr eax,16
		.Bytes(0x3C, Strategy)                                      // cmp al,8
		.JumpNear(0x84, "counter")                                  // je .counter
		.Bytes(0x80, 0xFC, Strategy)                                // cmp ah,8
		.JumpNear(0x85, "done")                                     // jne .done   (no Counter attack)
		.Mark("counter")
		.Bytes([0xA1], sites.Ball)                                  // mov eax,[ball]
		.Bytes(0x8B, 0x40, 0x10)                                    // mov eax,[eax+0x10]   (ball x, a float: its sign bit)
		.Bytes(0x0F, 0xBF, 0x4E, 0x14)                              // movsx ecx,word [esi+0x14]   (his attacking direction, +1 or -1)
		.Bytes(0x31, 0xC8)                                          // xor eax,ecx
		.JumpNear(0x89, "done")                                     // jns .done   (the ball in the half he attacks)
		.Bytes(0x0F, 0xB6, 0x46, 0x48)                              // movzx eax,byte [esi+0x48]   (the receiver the game chose)
		.Bytes(0x0F, 0xB6, 0x16)                                    // movzx edx,byte [esi]   (the carrier)
		.Bytes(0x48)                                                // dec eax   (ids 1-22 -> 0-21)
		.Bytes(0x83, 0xF8, LastId)                                  // cmp eax,22
		.JumpNear(0x83, "done")                                     // jae .done   (no receiver: 0, 0x80, 0xFF)
		.Bytes(0x4A)                                                // dec edx
		.Bytes(0x39, 0xD0)                                          // cmp eax,edx
		.JumpNear(0x84, "done")                                     // je .done   (himself)
		.Bytes(0x31, 0xC9)                                          // xor ecx,ecx
		.Bytes(0x83, 0xF8, TeamSize)                                // cmp eax,11
		.Bytes(0x0F, 0x93, 0xC1)                                    // setae cl   (the receiver's team)
		.Bytes(0x31, 0xDB)                                          // xor ebx,ebx
		.Bytes(0x83, 0xFA, TeamSize)                                // cmp edx,11
		.Bytes(0x0F, 0x93, 0xC3)                                    // setae bl   (the carrier's team)
		.Bytes(0x38, 0xD9)                                          // cmp cl,bl
		.JumpNear(0x85, "done")                                     // jne .done   (an opponent)
		.Bytes(0x40)                                                // inc eax   (his id again)
		.Bytes([0x69, 0xC0], PlayerSize)                            // imul eax,eax,0x240
		.Bytes([0x05], sites.Players)                               // add eax,players   (the receiver)
		.Bytes([0xD9, 0x80], PositionX)                             // fld dword [eax+0xE0]
		.Bytes([0xD8, 0xA6], PositionX)                             // fsub dword [esi+0xE0]   (dx)
		.Bytes([0xD9, 0x80], PositionZ)                             // fld dword [eax+0xE8]
		.Bytes([0xD8, 0xA6], PositionZ)                             // fsub dword [esi+0xE8]   (dz)
		.Bytes(0x83, 0xEC, 0x08)                                    // sub esp,8
		.Bytes(0xD9, 0x5C, 0x24, 0x04)                              // fstp dword [esp+4]   (dz)
		.Bytes(0xD9, 0x1C, 0x24)                                    // fstp dword [esp]   (dx)
		.Bytes(0x8B, 0x04, 0x24)                                    // mov eax,[esp]   (dx: its sign bit)
		.Bytes(0x0F, 0xBF, 0x4E, 0x14)                              // movsx ecx,word [esi+0x14]
		.Bytes(0x31, 0xC8)                                          // xor eax,ecx
		.JumpNear(0x88, "behind")                                   // js .behind   (not ahead of him)
		.Bytes(0xD9, 0x04, 0x24)                                    // fld dword [esp]
		.Bytes(0xD8, 0xC8)                                          // fmul st0,st0
		.Bytes(0xD9, 0x44, 0x24, 0x04)                              // fld dword [esp+4]
		.Bytes(0xD8, 0xC8)                                          // fmul st0,st0
		.Bytes(0xDE, 0xC1)                                          // faddp   (dx^2 + dz^2)
		.Bytes([0xC7, 0x04, 0x24], BitConverter.SingleToInt32Bits(Metres * 256f * (Metres * 256f)))   // mov dword [esp],(25 m)^2
		.Bytes(0xD8, 0x1C, 0x24)                                    // fcomp dword [esp]
		.Bytes(0xDF, 0xE0)                                          // fnstsw ax
		.Bytes(0x9E)                                                // sahf
		.Bytes(0x8D, 0x64, 0x24, 0x08)                              // lea esp,[esp+8]   (the flags kept)
		.JumpNear(0x86, "done")                                     // jbe .done   (not farther)
		.Bytes([0x81, 0xA6, 0xB4, 0x00, 0x00, 0x00], ~Cross)        // and dword [esi+0xB4],~cross
		.Bytes([0x81, 0x8E, 0xB4, 0x00, 0x00, 0x00], Circle)        // or dword [esi+0xB4],circle
		.JumpTo("done")                                             // jmp .done
		.Mark("behind")
		.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
		.Mark("done")
		.Bytes(0x61)                                                // popad
		.Bytes(0x8B, 0xAE, 0xB0, 0x00, 0x00, 0x00)                  // mov ebp,[esi+0xB0]   (replayed)
		.JumpTo(sites.Entry + HookOffset + HookLength)              // jmp back
		.Build();
}
