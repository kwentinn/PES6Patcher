namespace PES6Patcher.Core.Patching;

/// <summary>
/// Counter-attack long ball: a computer team with the Counter attack strategy on plays long balls out of its own half.
/// </summary>
/// <remarks>
/// The computer plays through virtual buttons: its pressed buttons (player +0xB4) go through the same function as a pad's
/// (<see cref="CounterLongBallSites.Entry"/>, 0x4D9B20 in the reference build), which turns them into the requested action
/// (cross 0x4000 a ground pass, circle 0x2000 a lofted pass). Its start jumps to a cave first: for a computer player (+0x47, his
/// pad, 8 or more) who is the ball carrier and presses the cross, when his team has the Counter attack strategy (id 8) on in one
/// of its 4 slots and the ball is in his own half (the sign of the ball's x differs from his attacking direction +0x14), one time
/// in two (the game's random_below(2)) the cross becomes the circle: a lofted pass instead of a ground pass. The receiver and the
/// kick stay the game's; human players are not touched. Counter attack already holds the forwards against the opponents'
/// offside line, so they are the long balls' targets.
/// Validated in game on 2026-12-11 (research/patches.json: counter-longball): 4 computer-vs-computer matches A/B France - England,
/// England (Counter attack on) from 2.6 to 13.4 lofted passes per minute on the ball, passes over 25 m from 7 % to 19 %, France
/// (without it) unchanged; and a match played by the user against England (12 long balls in 9 minutes), kept as it is.
/// </remarks>
internal static class CounterLongBall
{
	/// <summary>The Counter attack strategy's id.</summary>
	public const byte Strategy = 8;

	/// <summary>The cross (ground pass) and circle (lofted pass) bits of the pressed buttons.</summary>
	public const int Cross = 0x4000, Circle = 0x2000;

	/// <summary>One cross in this many becomes a long ball (random_below(n) is 0).</summary>
	public const byte OneIn = 2;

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
		.Jump(0x72, "done")                                         // jb .done   (a human)
		.Bytes([0xA0], sites.Carrier)                               // mov al,[carrier]
		.Bytes(0x38, 0x06)                                          // cmp [esi],al
		.Jump(0x75, "done")                                         // jne .done   (not the carrier)
		.Bytes([0xF7, 0x86, 0xB4, 0x00, 0x00, 0x00], Cross)         // test dword [esi+0xB4],cross
		.Jump(0x74, "done")                                         // jz .done
		.Bytes(0x0F, 0xB6, 0x46, 0x12)                              // movzx eax,byte [esi+0x12]   (his team)
		.Bytes([0x8B, 0x04, 0x85], sites.ActiveStrategies)          // mov eax,[eax*4+active strategies]   (the 4 slots)
		.Bytes(0x3C, Strategy)                                      // cmp al,8
		.Jump(0x74, "counter")                                      // je .counter
		.Bytes(0x80, 0xFC, Strategy)                                // cmp ah,8
		.Jump(0x74, "counter")                                      // je .counter
		.Bytes(0xC1, 0xE8, 0x10)                                    // shr eax,16
		.Bytes(0x3C, Strategy)                                      // cmp al,8
		.Jump(0x74, "counter")                                      // je .counter
		.Bytes(0x80, 0xFC, Strategy)                                // cmp ah,8
		.Jump(0x75, "done")                                         // jne .done   (no Counter attack)
		.Mark("counter")
		.Bytes([0xA1], sites.Ball)                                  // mov eax,[ball]
		.Bytes(0x8B, 0x40, 0x10)                                    // mov eax,[eax+0x10]   (ball x, a float: its sign bit)
		.Bytes(0x0F, 0xBF, 0x4E, 0x14)                              // movsx ecx,word [esi+0x14]   (his attacking direction, +1 or -1)
		.Bytes(0x31, 0xC8)                                          // xor eax,ecx
		.Jump(0x79, "done")                                         // jns .done   (the ball in the half he attacks)
		.Bytes(0x6A, OneIn)                                         // push 2
		.CallTo(sites.Random)                                       // call random_below
		.Bytes(0x83, 0xC4, 0x04)                                    // add esp,4
		.Bytes(0x85, 0xC0)                                          // test eax,eax
		.Jump(0x75, "done")                                         // jnz .done   (the other time in two)
		.Bytes([0x81, 0xA6, 0xB4, 0x00, 0x00, 0x00], ~Cross)        // and dword [esi+0xB4],~cross
		.Bytes([0x81, 0x8E, 0xB4, 0x00, 0x00, 0x00], Circle)        // or dword [esi+0xB4],circle
		.Mark("done")
		.Bytes(0x61)                                                // popad
		.Bytes(0x8B, 0xAE, 0xB0, 0x00, 0x00, 0x00)                  // mov ebp,[esi+0xB0]   (replayed)
		.JumpTo(sites.Entry + HookOffset + HookLength)              // jmp back
		.Build();
}
