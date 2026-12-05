namespace PES6Patcher.Core.Patching;

/// <summary>
/// Curved ground passes, issue #91: R2 held with the pass button (cross or triangle) bends the pass, with the side the game picked; the
/// human's ground passes without R2 go straight. Two modes on top: without R2 (every human pass curves, as if R2 were held) and the
/// computer's passes (they curve the same way, from the passer's Curve stat and the pass length).
/// </summary>
/// <remarks>
/// <para>The game writes a curl (the ball's +0x6A, 88 to 127) and a side (+0x6C) on every ground pass. The flight code turns the ball's
/// direction with them every frame (a flying ball), but the rolling code (state 2) never does: a pass that stays on the ground goes
/// straight. And the passes that lift off by a hair (vertical speed 1 to 16, most of a human's) are flying balls, so they bend whether
/// R2 is held or not. Four hooks:</para>
/// <list type="number">
/// <item>the rolling ball's code does the flying ball's curve step (radius divided by 4: the pass slows down on the ground, the game's
/// radius bent it about 1 degree in 0.4 s) while the flag below is set and the curl is 1 to 0x200 (it grows by 1 a frame: the curve fades);</item>
/// <item>after the pass kick, the flag becomes "the passer holds R2" (+0xB0 bit 0x200);</item>
/// <item>inside the kick function, the flag is cleared (every kick: a shot rolling after a pass does not bend);</item>
/// <item>where the pass code writes the curl, a human passer (+0x47 below 8) without R2 gets a curl of 0 (no curve), except for the pass kinds 3 and 7
/// (L1 + triangle), which keep the game's curve. With R2 the game's side stays, and the curl is scaled by the passer's Curve stat:
/// (268 - 2 x stat) / 128 (stat 99: x 0.55, a tight curve; 70: x 1; 50: x 1.3; 30: x 1.6).</item>
/// </list>
/// <para>And the curve follows the length of the pass: after the kick, the curl of a human R2 pass is rescaled by the ball's speed (+0x50): none at 3500 or
/// less, growing between 3500 and 7000 (curl x 3500 / (speed - 3500)), the stat-scaled curl from 7000. A short pass does not curve, a long one does.</para>
/// <para>Validated in game on 2026-12-03 (research/patches.json: ground-pass-curve, ground-pass-curve-stat, ground-pass-curve-distance), with the guide
/// <c>pes6r hud -GuideGroundCurve</c>. The two modes were validated together on 2026-12-05 (research/patches.json: ground-pass-curve-auto): the human's passes
/// without R2 turned 2 to 6 degrees between 100 and 500 ms, the very short ones stayed straight, and in a CPU match the rolling-curve flag was set on the
/// computer's passes (11 times in 40 s, never without the mode).</para>
/// </remarks>
internal static class GroundPassCurve
{
	/// <summary>The rolling curve's divisor (the game's flight code uses 0x7000): the radius is a quarter of it.</summary>
	private const int Divisor = 0x1C00;

	/// <summary>The ball's speed below which a human R2 pass does not curve, and the width of the ramp up to the curl as written (full curve from 7000).</summary>
	private const int NoCurveSpeed = 3500, RampWidth = 3500;

	/// <summary>Largest curl that still bends a rolling ball.</summary>
	private const ushort MaxCurl = 0x200;

	/// <param name="humanAuto">Every human pass curves, R2 held or not.</param>
	/// <param name="computer">The computer's passes curve too (it never holds R2), scaled like a human's.</param>
	internal static void Plan(PeImage image, GroundPassCurveSites sites, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave, bool humanAuto = false, bool computer = false)
	{
		image.MakeWritable(image.SectionOf(sites.Flag)!);
		byte[] Read(int va, int length) => image.Bytes[image.Offset(va)..(image.Offset(va) + length)];

		void Place(int entry, int length, Func<int, byte[]> build)
		{
			int at = cave(build(0).Length);
			plan.Add((at, build(at)));
			plan.Add((entry, CodeBuilder.JumpPatch(entry, at, length)));
		}

		Place(sites.Rolling, 7, at => Rolling(at, sites));
		var kick = Read(sites.Kick, 5);
		Place(sites.Kick, 5, at => Kick(at, sites, kick, humanAuto, computer));
		var clear = Read(sites.Clear, 6);
		Place(sites.Clear, 6, at => Clear(at, sites, clear));
		Place(sites.Curl, 7, at => Curl(at, sites, humanAuto, computer));
	}

	/// <summary>The flying ball's curve step for a rolling ball: esi = speed, edi = direction, [esp+4Ch] = curl, [esp+50h] = side, [esp+58h] = the frame's time.</summary>
	private static byte[] Rolling(int at, GroundPassCurveSites sites) => new CodeBuilder(at)
		.Bytes([0x80, 0x3D], sites.Flag).Bytes(0x00)                // cmp byte [flag],0
		.Jump(0x74, "skip")                                         // je skip            ; not an R2 pass
		.Bytes(0x8B, 0x4C, 0x24, 0x4C)                              // mov ecx,[esp+4Ch]  ; the curl's address
		.Bytes(0x66, 0x8B, 0x01)                                    // mov ax,[ecx]
		.Bytes(0x66, 0x85, 0xC0)                                    // test ax,ax
		.Jump(0x74, "skip")                                         // jz skip
		.Bytes(0x66, 0x3D, (byte)(MaxCurl & 0xFF), (byte)(MaxCurl >> 8)) // cmp ax,0x200
		.Jump(0x77, "skip")                                         // ja skip
		.Bytes(0xDB, 0x06)                                          // fild dword [esi]   ; the speed
		.Bytes(0x8B, 0x54, 0x24, 0x50)                              // mov edx,[esp+50h]  ; the side's address
		.Bytes(0x80, 0x3A, 0x00)                                    // cmp byte [edx],0
		.Bytes(0xD8, 0x4C, 0x24, 0x58)                              // fmul dword [esp+58h]
		.Bytes([0xD8, 0x0D], sites.TwoThousand)                     // fmul dword [2048.0]
		.Jump(0x74, "negative")                                     // jz negative        ; side 0: the direction goes down
		.Bytes(0x0F, 0xB7, 0xC0)                                    // movzx eax,ax
		.Bytes([0x69, 0xC0], Divisor)                               // imul eax,eax,0x1C00
		.Bytes(0x89, 0x44, 0x24, 0x14)                              // mov [esp+14h],eax
		.Bytes(0xDA, 0x74, 0x24, 0x14)                              // fidiv dword [esp+14h]
		.Jump(0xEB, "convert")                                      // jmp convert
		.Mark("negative")
		.Bytes(0x0F, 0xB7, 0xC8)                                    // movzx ecx,ax
		.Bytes([0x69, 0xC9], -Divisor)                              // imul ecx,ecx,-0x1C00
		.Bytes(0x89, 0x4C, 0x24, 0x14)                              // mov [esp+14h],ecx
		.Bytes(0xDA, 0x74, 0x24, 0x14)                              // fidiv dword [esp+14h]
		.Mark("convert")
		.CallTo(sites.Call)                                         // call float-to-int
		.Bytes(0x66, 0x01, 0x07)                                    // add [edi],ax       ; turn the direction
		.Mark("skip")
		.Bytes(0x8B, 0x16)                                          // original: mov edx,[esi]
		.Bytes(0x33, 0xC0)                                          // original: xor eax,eax
		.Bytes(0x66, 0x8B, 0x07)                                    // original: mov ax,[edi]
		.JumpTo(sites.Rolling + 7)                                  // jmp back
		.Build();

	/// <summary>
	/// After the pass kick (ecx = the ball, esi = the passer): the flag = the pass curves (the passer holds R2, or a mode makes his passes curve), and the curl of
	/// a curving human pass (and the computer's, with <paramref name="computer"/>) follows the ball's speed.
	/// </summary>
	private static byte[] Kick(int at, GroundPassCurveSites sites, byte[] replaced, bool humanAuto, bool computer)
	{
		var code = new CodeBuilder(at).Bytes(replaced);             // original: mov [last pass],eax
		if (!humanAuto && !computer)
			code.Bytes(0xF6, 0x86, 0xB1, 0x00, 0x00, 0x00, 0x02)    // test byte [esi+0B1h],2   ; +0xB0 bit 0x200 = R2
				.Bytes(0x0F, 0x95, 0xC0);                           // setnz al
		else
		{
			if (humanAuto && computer)
				code.Bytes(0xB0, 0x01);                             // mov al,1                 ; every pass curves
			else
				code.Bytes(0xF6, 0x86, 0xB1, 0x00, 0x00, 0x00, 0x02) // test byte [esi+0B1h],2  ; R2
					.Jump(0x75, "curves")                           // jnz curves
					.Bytes(0x80, 0x7E, 0x47, 0x08)                  // cmp byte [esi+47h],8     ; the pad's index: 8 or more is the computer
					.Bytes(0x0F, humanAuto ? (byte)0x92 : (byte)0x93, 0xC0) // setb al (a human) / setae al (the computer)
					.Jump(0xEB, "flag")                             // jmp flag
					.Mark("curves")
					.Bytes(0xB0, 0x01)                              // mov al,1
					.Mark("flag");
			code.Bytes(0x84, 0xC0);                                 // test al,al
		}
		code.Bytes([0xA2], sites.Flag)                              // mov [flag],al
			.Jump(0x74, "done");                                    // jz done                  ; a straight pass: nothing to scale
		if (!computer)
			code.Bytes(0x80, 0x7E, 0x47, 0x08)                      // cmp byte [esi+47h],8     ; the pad's index
				.Jump(0x73, "done");                                // jae done                 ; the computer: the game's curl
		return code
		.Bytes(0x50, 0x52, 0x53)                                    // push eax ; push edx ; push ebx
		.Bytes(0x0F, 0xB7, 0x41, 0x6A)                              // movzx eax,word [ecx+6Ah] ; the curl
		.Bytes(0x85, 0xC0)                                          // test eax,eax
		.Jump(0x74, "pop")                                          // jz pop
		.Bytes(0x8B, 0x59, 0x50)                                    // mov ebx,[ecx+50h]        ; the ball's speed
		.Bytes([0x81, 0xEB], NoCurveSpeed)                          // sub ebx,3500
		.Jump(0x7E, "straight")                                     // jle straight             ; a short pass does not curve
		.Bytes([0x81, 0xFB], RampWidth)                             // cmp ebx,3500
		.Jump(0x7D, "pop")                                          // jge pop                  ; a long pass: the curl as it is
		.Bytes([0x69, 0xC0], RampWidth)                             // imul eax,eax,3500
		.Bytes(0x33, 0xD2)                                          // xor edx,edx
		.Bytes(0xF7, 0xF3)                                          // div ebx                  ; curl x 3500 / (speed - 3500)
		.Bytes([0x3D], 0xFFFF)                                      // cmp eax,0xFFFF
		.Jump(0x76, "write")                                        // jbe write
		.Bytes([0xB8], 0xFFFF)                                      // mov eax,0xFFFF
		.Mark("write")
		.Bytes(0x66, 0x89, 0x41, 0x6A)                              // mov [ecx+6Ah],ax
		.Jump(0xEB, "pop")                                          // jmp pop
		.Mark("straight")
		.Bytes(0x66, 0xC7, 0x41, 0x6A, 0x00, 0x00)                  // mov word [ecx+6Ah],0
		.Mark("pop")
		.Bytes(0x5B, 0x5A, 0x58)                                    // pop ebx ; pop edx ; pop eax
		.Mark("done")
		.JumpTo(sites.Kick + 5)                                     // jmp back
		.Build();
	}

	/// <summary>Inside the kick function: the flag is cleared at every kick (the flags are those of an earlier compare: a mov does not touch them).</summary>
	private static byte[] Clear(int at, GroundPassCurveSites sites, byte[] replaced) => new CodeBuilder(at)
		.Bytes([0xC6, 0x05], sites.Flag).Bytes(0x00)                // mov byte [flag],0
		.Bytes(replaced)                                            // original: mov ecx,[ball pointer]
		.JumpTo(sites.Clear + 6)                                    // jmp back
		.Build();

	/// <summary>
	/// Where the pass code writes the curl (ax) into the ball (ecx), the passer being esi: no curl for a human's pass without R2 (kinds 3 and 7 excepted), and
	/// for a human's R2 pass the curl scaled by the passer's Curve stat: (268 - 2 x stat) / 128. With <paramref name="humanAuto"/> every human pass is scaled,
	/// with <paramref name="computer"/> the computer's passes too (otherwise they keep the game's curl).
	/// </summary>
	private static byte[] Curl(int at, GroundPassCurveSites sites, bool humanAuto, bool computer)
	{
		var code = new CodeBuilder(at)
			.Bytes(0x80, 0x7E, 0x47, 0x08)                          // cmp byte [esi+47h],8   ; the pad's index: 8 or more is the computer
			.Jump(0x73, computer ? "stat" : "keep");                // jae stat / keep
		if (humanAuto)
			code.Jump(0xEB, "stat");                                // jmp stat               ; every human pass
		else
			code.Bytes(0xF6, 0x86, 0xB1, 0x00, 0x00, 0x00, 0x02)    // test byte [esi+0B1h],2 ; R2
				.Jump(0x75, "stat")                                 // jnz stat
				.Bytes(0x8A, 0x56, 0x4C)                            // mov dl,[esi+4Ch]       ; the pass kind
				.Bytes(0x80, 0xFA, 0x03).Jump(0x74, "keep")         // cmp dl,3 ; je keep     ; L1 + triangle
				.Bytes(0x80, 0xFA, 0x07).Jump(0x74, "keep")         // cmp dl,7 ; je keep
				.Bytes(0x31, 0xC0)                                  // xor eax,eax            ; no curl
				.Jump(0xEB, "keep");                                // jmp keep
		return code
		.Mark("stat")
		.Bytes(0x51)                                                // push ecx               ; the ball
		.Bytes(0x0F, 0xB6, 0x56, 0x12)                              // movzx edx,byte [esi+12h] ; team
		.Bytes(0x0F, 0xB6, 0x4E, 0x11)                              // movzx ecx,byte [esi+11h] ; slot
		.Bytes(0xC1, 0xE2, 0x05)                                    // shl edx,5
		.Bytes(0x01, 0xCA)                                          // add edx,ecx
		.Bytes([0x69, 0xD2], 0x348)                                 // imul edx,edx,0x348
		.Bytes([0x0F, 0xB6, 0x92], sites.Curve)                     // movzx edx,byte [edx+Curve stat]
		.Bytes(0x83, 0xE2, 0x7F)                                    // and edx,0x7F
		.Bytes(0x59)                                                // pop ecx
		.Bytes(0x01, 0xD2)                                          // add edx,edx
		.Bytes(0xF7, 0xDA)                                          // neg edx
		.Bytes([0x81, 0xC2], 268)                                   // add edx,268            ; 268 - 2 x stat
		.Bytes(0x0F, 0xB7, 0xC0)                                    // movzx eax,ax
		.Bytes(0x0F, 0xAF, 0xC2)                                    // imul eax,edx
		.Bytes(0xC1, 0xE8, 0x07)                                    // shr eax,7              ; / 128
		.Mark("keep")
		.Bytes(0x66, 0x89, 0x41, 0x6A)                              // original: mov [ecx+6Ah],ax
		.Bytes(0x8A, 0x46, 0x4C)                                    // original: mov al,[esi+4Ch]
		.JumpTo(sites.Curl + 7)                                     // jmp back
		.Build();
	}
}
