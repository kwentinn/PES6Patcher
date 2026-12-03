namespace PES6Patcher.Core.Patching;

/// <summary>
/// Curved ground passes, issue #91: R2 held with the pass button (cross or triangle) bends the pass, with the side the game picked; the
/// human's ground passes without R2 go straight.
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
/// (L1 + triangle), which keep the game's curve. With R2 the game's curl and side stay.</item>
/// </list>
/// <para>Validated in game on 2026-12-03 (research/patches.json: ground-pass-curve), with the guide <c>pes6r hud -GuideGroundCurve</c>.</para>
/// </remarks>
internal static class GroundPassCurve
{
	/// <summary>The rolling curve's divisor (the game's flight code uses 0x7000): the radius is a quarter of it.</summary>
	private const int Divisor = 0x1C00;

	/// <summary>Largest curl that still bends a rolling ball.</summary>
	private const ushort MaxCurl = 0x200;

	internal static void Plan(PeImage image, GroundPassCurveSites sites, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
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
		Place(sites.Kick, 5, at => Kick(at, sites, kick));
		var clear = Read(sites.Clear, 6);
		Place(sites.Clear, 6, at => Clear(at, sites, clear));
		Place(sites.Curl, 7, at => Curl(at, sites));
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

	/// <summary>After the pass kick: the flag = the passer (esi) holds R2. Only eax is used (ecx is the ball, read next).</summary>
	private static byte[] Kick(int at, GroundPassCurveSites sites, byte[] replaced) => new CodeBuilder(at)
		.Bytes(replaced)                                            // original: mov [last pass],eax
		.Bytes(0xF6, 0x86, 0xB1, 0x00, 0x00, 0x00, 0x02)            // test byte [esi+0B1h],2   ; +0xB0 bit 0x200 = R2
		.Bytes(0x0F, 0x95, 0xC0)                                    // setnz al
		.Bytes([0xA2], sites.Flag)                                  // mov [flag],al
		.JumpTo(sites.Kick + 5)                                     // jmp back
		.Build();

	/// <summary>Inside the kick function: the flag is cleared at every kick (the flags are those of an earlier compare: a mov does not touch them).</summary>
	private static byte[] Clear(int at, GroundPassCurveSites sites, byte[] replaced) => new CodeBuilder(at)
		.Bytes([0xC6, 0x05], sites.Flag).Bytes(0x00)                // mov byte [flag],0
		.Bytes(replaced)                                            // original: mov ecx,[ball pointer]
		.JumpTo(sites.Clear + 6)                                    // jmp back
		.Build();

	/// <summary>Where the pass code writes the curl (ax) into the ball (ecx), the passer being esi: no curl for a human's pass without R2 (kinds 3 and 7 excepted).</summary>
	private static byte[] Curl(int at, GroundPassCurveSites sites) => new CodeBuilder(at)
		.Bytes(0x80, 0x7E, 0x47, 0x08)                              // cmp byte [esi+47h],8   ; the pad's index: 8 or more is the computer
		.Jump(0x73, "keep")                                         // jae keep
		.Bytes(0xF6, 0x86, 0xB1, 0x00, 0x00, 0x00, 0x02)            // test byte [esi+0B1h],2 ; R2
		.Jump(0x75, "keep")                                         // jnz keep
		.Bytes(0x8A, 0x56, 0x4C)                                    // mov dl,[esi+4Ch]       ; the pass kind
		.Bytes(0x80, 0xFA, 0x03).Jump(0x74, "keep")                 // cmp dl,3 ; je keep     ; L1 + triangle
		.Bytes(0x80, 0xFA, 0x07).Jump(0x74, "keep")                 // cmp dl,7 ; je keep
		.Bytes(0x31, 0xC0)                                          // xor eax,eax            ; no curl
		.Mark("keep")
		.Bytes(0x66, 0x89, 0x41, 0x6A)                              // original: mov [ecx+6Ah],ax
		.Bytes(0x8A, 0x46, 0x4C)                                    // original: mov al,[esi+4Ch]
		.JumpTo(sites.Curl + 7)                                     // jmp back
		.Build();
}
