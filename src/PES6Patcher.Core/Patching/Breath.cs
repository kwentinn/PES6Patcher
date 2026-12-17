namespace PES6Patcher.Core.Patching;

/// <summary>
/// Breath (#131): a player who empties his sprint gauge is out of breath and cannot sprint until it is back to a resume level; the gauge
/// drains and refills with the player's energy and stamina, refills slowly during a dead ball, and a bar of its own shows it under each
/// energy bar of the HUD. Computer players are affected too.
/// </summary>
/// <remarks>
/// Hooks: the sprint gauge update's delta (a negative delta x drain/100 x (200 - energy %)/100 x (135 - stamina)/50, a positive one
/// x (65 + energy %/2)/100 x (stamina + 15)/100; while out of breath, the delta is at least 50 x (stamina + 15)/100; a gauge at 0 sets the
/// player's out-of-breath flag, the resume level clears it); the end of the player input dispatch (R1 held and pressed are cleared while out
/// of breath, unless L1 is held: the L1 + R1 moves, the super shot among them, stay); the running animation's target speed and the speed
/// mover's target (capped at 7000 while out of breath); the HUD update (during a dead ball, when the game does not run the sprint gauge,
/// every player gains 35 x (stamina + 15)/100 a frame; then the bars: a sprite of our own per name panel, made in the energy bar's sprite
/// list with its texture, takes each frame its visibility, alpha and position, the energy bar's rect 3 px lower with a width of gauge / max
/// x the full bar width and a height of 2, a white texel of the HUD texture tinted light blue, or red while out of breath; it shows the
/// pad-controlled player of that side); the HUD sprite free (freeing an energy bar frees our bar of that side).
/// The dispatch, the animation and the mover are hooked by other options too: the breath's code runs first, then goes to theirs.
/// Validated in game on 2026-12-17 at x1 (research/patches.json: breath, research/asm/breath.asm) by the user's feel tests: drain,
/// recovery, stamina, super shot, bar place and colours, slow recovery during a dead ball (120 a frame felt like a reset, 35 kept).
/// </remarks>
internal static class Breath
{
	/// <summary>The state in .rdata: out-of-breath flags (team * 32 + slot, 64 bytes), the constants, the sprites.</summary>
	public const int StateSize = 0x98;

	public const int Drain = 0x48, Resume = 0x4C, Cap = 0x50, Floor = 0x54, Ours = 0x60, Lists = 0x68, Bars = 0x70, Strip = 0x78, Dy = 0x88,
		Colour = 0x8C, OutColour = 0x90, Gain = 0x94;

	/// <summary>The gauge's max measured in every match (the byte read at the gauge update x 1000): the resume level is a share of it.</summary>
	public const int MeterMax = 60000;

	/// <summary>Constants tuned in game on 2026-12-17: the speed cap while out of breath, the least gain a frame while out of breath, the gain a frame
	/// during a dead ball.</summary>
	public const int SpeedCap = 7000, RecoveryFloor = 50, DeadBallGain = 35;

	/// <summary>The energy bar sprites of the HUD sprite table, for the left and the right name panel.</summary>
	public const byte LeftBar = 0x2C, RightBar = 0x3B;

	internal sealed record Planned(int Dispatch, int DispatchTail);

	/// <summary>Adds the two caves, the data and the six hooks to <paramref name="plan"/>; the dispatch, the animation and the mover go on to the hooks
	/// already planned there (shot gauge, off-ball pace). Returns the dispatch entry and its tail, for <see cref="ChainDispatch"/>.</summary>
	public static Planned Plan(BreathSites sites, int drain, int resume, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (drain is < PatchOptions.MinBreathDrain or > PatchOptions.MaxBreathDrain) throw new ArgumentOutOfRangeException(nameof(drain), drain, null);
		if (resume is < PatchOptions.MinBreathResume or > PatchOptions.MaxBreathResume) throw new ArgumentOutOfRangeException(nameof(resume), resume, null);
		int Next(int site)
		{
			var hook = plan.FindLast(entry => entry.Va == site);
			return hook.Bytes == null ? 0 : site + 5 + BitConverter.ToInt32(hook.Bytes, 1);
		}
		int dispatchNext = Next(sites.Dispatch.Dispatch), animationNext = Next(sites.Pace.Animation), moverNext = Next(sites.Pace.Mover);

		int gaugeAt = cave(Gauge(0, sites, dispatchNext, animationNext, moverNext).Build().Length);
		var gauge = Gauge(gaugeAt, sites, dispatchNext, animationNext, moverNext);
		plan.Add((gaugeAt, gauge.Build()));
		int hudAt = cave(Hud(0, sites).Build().Length);
		var hud = Hud(hudAt, sites);
		plan.Add((hudAt, hud.Build()));

		plan.Add((sites.State + Drain, [.. BitConverter.GetBytes(drain), .. BitConverter.GetBytes(resume * MeterMax / 100),
			.. BitConverter.GetBytes(SpeedCap), .. BitConverter.GetBytes(RecoveryFloor)]));
		plan.Add((sites.State + Strip, Data()));

		plan.Add((sites.Meter, CodeBuilder.JumpPatch(sites.Meter, gaugeAt, 7)));
		plan.Add((sites.Dispatch.Dispatch, CodeBuilder.JumpPatch(sites.Dispatch.Dispatch, gauge.AddressOfLabel("dispatch"), 9)));
		plan.Add((sites.Pace.Animation, CodeBuilder.JumpPatch(sites.Pace.Animation, gauge.AddressOfLabel("animation"), 5)));
		plan.Add((sites.Pace.Mover, CodeBuilder.JumpPatch(sites.Pace.Mover, gauge.AddressOfLabel("mover"), 6)));
		plan.Add((sites.HudCall, CodeBuilder.CallPatch(sites.HudCall, hudAt, 5)));
		plan.Add((sites.FreeEntry, CodeBuilder.JumpPatch(sites.FreeEntry, hud.AddressOfLabel("free"), 5)));
		return new Planned(gauge.AddressOfLabel("dispatch"), gauge.AddressOfLabel("dispatch.tail"));
	}

	/// <summary>The pass gauges write their dispatch hook after the plan: the dispatch goes to the breath again, whose tail goes on to theirs.</summary>
	public static void ChainDispatch(PeImage image, BreathSites sites, Planned planned)
	{
		int passGauges = image.Rel32Target(sites.Dispatch.Dispatch);
		image.Write(planned.DispatchTail, CodeBuilder.JumpPatch(planned.DispatchTail, passGauges, 9));
		image.Write(sites.Dispatch.Dispatch, CodeBuilder.JumpPatch(sites.Dispatch.Dispatch, planned.Dispatch, 9));
	}

	/// <summary>The bar's texture strip (u 0x20, v 0x58, 1 x 1: a white texel), 8 unused bytes, dy 3.0, the colours (bytes R G B, the alpha is the
	/// energy bar's), the dead-ball gain.</summary>
	internal static byte[] Data() =>
	[
		0x20, 0x00, 0x58, 0x00, 0x01, 0x00, 0x01, 0x00, 0, 0, 0, 0, 0, 0, 0, 0,
		.. BitConverter.GetBytes(3f), .. BitConverter.GetBytes(0x00FFC000), .. BitConverter.GetBytes(0x003030FF), .. BitConverter.GetBytes(DeadBallGain),
	];

	/// <summary>The gauge, dispatch, animation and mover hooks. A next of 0 replays the overwritten instructions.</summary>
	internal static CodeBuilder Gauge(int at, BreathSites sites, int dispatchNext, int animationNext, int moverNext)
	{
		int s = sites.State;
		byte[] Flags(byte[] prefix) => [.. prefix, .. BitConverter.GetBytes(s)];
		var code = new CodeBuilder(at)
			// the sprint gauge's delta (ESI = player + 0x12, EAX = delta)
			.Bytes(0x0F, 0xB6, 0x0E)                                    // movzx ecx,byte [esi]      (team; the overwritten instructions)
			.Bytes(0x0F, 0xB6, 0x56, 0xFF)                              // movzx edx,byte [esi-1]    (slot)
			.Bytes(0x51, 0x52, 0x53, 0x57)                              // push ecx ; push edx ; push ebx ; push edi
			.Bytes(0xC1, 0xE1, 0x05)                                    // shl ecx,5
			.Bytes(0x01, 0xD1)                                          // add ecx,edx
			.Bytes(0x89, 0xCB)                                          // mov ebx,ecx               (team * 32 + slot)
			.Bytes(0x69, 0xF9, 0x48, 0x03, 0x00, 0x00)                  // imul edi,ecx,0x348
			.Bytes([0x81, 0xC7], sites.Stats)                           // add edi,stats             (the player's stats)
			.Bytes(0x50)                                                // push eax
			.Bytes(0x8B, 0x47, 0x70)                                    // mov eax,[edi+0x70]        (energy)
			.Bytes(0xB9, 0x64, 0x00, 0x00, 0x00)                        // mov ecx,100
			.Bytes(0xF7, 0xE9)                                          // imul ecx
			.Bytes(0x8B, 0x4F, 0xB0)                                    // mov ecx,[edi-0x50]        (max energy)
			.Bytes(0x85, 0xC9)                                          // test ecx,ecx
			.JumpNear(0x8E, "nomax")                                    // jle .nomax
			.Bytes(0xF7, 0xF9)                                          // idiv ecx                  (energy %)
			.JumpTo("havee")                                            // jmp .havee
			.Mark("nomax")
			.Bytes(0xB8, 0x64, 0x00, 0x00, 0x00)                        // mov eax,100
			.Mark("havee")
			.Bytes(0x89, 0xC1)                                          // mov ecx,eax
			.Bytes(0x58)                                                // pop eax                   (delta)
			.Bytes(0x85, 0xC0)                                          // test eax,eax
			.JumpNear(0x8D, "pos")                                      // jge .pos
			.Bytes(0xBA, 0xC8, 0x00, 0x00, 0x00)                        // mov edx,200
			.Bytes(0x29, 0xCA)                                          // sub edx,ecx
			.Bytes(0x0F, 0xAF, 0xC2)                                    // imul eax,edx
			.Bytes([0x0F, 0xAF, 0x05], s + Drain)                       // imul eax,[drain]
			.Bytes(0x99)                                                // cdq
			.Bytes(0xB9, 0x10, 0x27, 0x00, 0x00)                        // mov ecx,10000
			.Bytes(0xF7, 0xF9)                                          // idiv ecx                  (x drain/100 x (200 - energy %)/100)
			.Bytes(0x8B, 0x4F, 0x04)                                    // mov ecx,[edi+4]
			.Bytes(0xC1, 0xE9, 0x08)                                    // shr ecx,8
			.Bytes(0x83, 0xE1, 0x7F)                                    // and ecx,0x7F              (stamina)
			.Bytes(0xBA, 0x87, 0x00, 0x00, 0x00)                        // mov edx,135
			.Bytes(0x29, 0xCA)                                          // sub edx,ecx
			.Bytes(0x0F, 0xAF, 0xC2)                                    // imul eax,edx
			.Bytes(0x99)                                                // cdq
			.Bytes(0xB9, 0x32, 0x00, 0x00, 0x00)                        // mov ecx,50
			.Bytes(0xF7, 0xF9)                                          // idiv ecx                  (x (135 - stamina)/50)
			.JumpTo("floor")                                            // jmp .floor
			.Mark("pos")
			.Bytes(0xD1, 0xE9)                                          // shr ecx,1
			.Bytes(0x83, 0xC1, 0x41)                                    // add ecx,65
			.Bytes(0x0F, 0xAF, 0xC1)                                    // imul eax,ecx
			.Bytes(0x99)                                                // cdq
			.Bytes(0xB9, 0x64, 0x00, 0x00, 0x00)                        // mov ecx,100
			.Bytes(0xF7, 0xF9)                                          // idiv ecx                  (x (65 + energy %/2)/100)
			.Bytes(0x8B, 0x4F, 0x04)                                    // mov ecx,[edi+4]
			.Bytes(0xC1, 0xE9, 0x08)                                    // shr ecx,8
			.Bytes(0x83, 0xE1, 0x7F)                                    // and ecx,0x7F              (stamina)
			.Bytes(0x83, 0xC1, 0x0F)                                    // add ecx,15
			.Bytes(0x0F, 0xAF, 0xC1)                                    // imul eax,ecx
			.Bytes(0x99)                                                // cdq
			.Bytes(0xB9, 0x64, 0x00, 0x00, 0x00)                        // mov ecx,100
			.Bytes(0xF7, 0xF9)                                          // idiv ecx                  (x (stamina + 15)/100)
			.Mark("floor")
			.Bytes(Flags([0x80, 0xBB])).Bytes(0x00)                     // cmp byte [ebx+flags],0
			.JumpNear(0x84, "flags")                                    // jz .flags
			.Bytes(0x50)                                                // push eax
			.Bytes(0x8B, 0x47, 0x04)                                    // mov eax,[edi+4]
			.Bytes(0xC1, 0xE8, 0x08)                                    // shr eax,8
			.Bytes(0x83, 0xE0, 0x7F)                                    // and eax,0x7F
			.Bytes(0x83, 0xC0, 0x0F)                                    // add eax,15
			.Bytes([0x0F, 0xAF, 0x05], s + Floor)                       // imul eax,[floor]
			.Bytes(0x99)                                                // cdq
			.Bytes(0xB9, 0x64, 0x00, 0x00, 0x00)                        // mov ecx,100
			.Bytes(0xF7, 0xF9)                                          // idiv ecx                  (the least gain while out of breath)
			.Bytes(0x89, 0xC2)                                          // mov edx,eax
			.Bytes(0x58)                                                // pop eax
			.Bytes(0x39, 0xD0)                                          // cmp eax,edx
			.JumpNear(0x8D, "flags")                                    // jge .flags
			.Bytes(0x89, 0xD0)                                          // mov eax,edx
			.Mark("flags")
			.Bytes(0x8B, 0x57, 0x78)                                    // mov edx,[edi+0x78]        (gauge)
			.Bytes(0x01, 0xC2)                                          // add edx,eax
			.Bytes(0x83, 0xFA, 0x00)                                    // cmp edx,0
			.JumpNear(0x8F, "notempty")                                 // jg .notempty
			.Bytes(Flags([0xC6, 0x83])).Bytes(0x01)                     // mov byte [ebx+flags],1    (out of breath)
			.Mark("notempty")
			.Bytes(Flags([0x80, 0xBB])).Bytes(0x00)                     // cmp byte [ebx+flags],0
			.JumpNear(0x84, "done")                                     // jz .done
			.Bytes([0x3B, 0x15], s + Resume)                            // cmp edx,[resume]
			.JumpNear(0x8C, "done")                                     // jl .done
			.Bytes(Flags([0xC6, 0x83])).Bytes(0x00)                     // mov byte [ebx+flags],0    (breath back)
			.Mark("done")
			.Bytes(0x5F, 0x5B, 0x5A, 0x59)                              // pop edi ; pop ebx ; pop edx ; pop ecx
			.JumpTo(sites.Meter + 7)                                    // jmp back

			// the end of the player input dispatch (ESI = player): no R1 while out of breath, unless L1 is held
			.Mark("dispatch")
			.Bytes(0x51)                                                // push ecx
			.Bytes(0x0F, 0xB6, 0x46, 0x12)                              // movzx eax,byte [esi+0x12]
			.Bytes(0x0F, 0xB6, 0x4E, 0x11)                              // movzx ecx,byte [esi+0x11]
			.Bytes(0xC1, 0xE0, 0x05)                                    // shl eax,5
			.Bytes(0x01, 0xC8)                                          // add eax,ecx
			.Bytes(Flags([0x80, 0xB8])).Bytes(0x00)                     // cmp byte [eax+flags],0
			.JumpNear(0x84, "dispatch.done")                            // jz .done
			.Bytes(0xF7, 0x86, 0xB0, 0x00, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00)   // test dword [esi+0xB0],0x400   (L1 held)
			.JumpNear(0x85, "dispatch.done")                            // jnz .done
			.Bytes(0x81, 0xA6, 0xB0, 0x00, 0x00, 0x00, 0xFF, 0xF7, 0xFF, 0xFF)   // and dword [esi+0xB0],~0x800  (R1 held)
			.Bytes(0x81, 0xA6, 0xB4, 0x00, 0x00, 0x00, 0xFF, 0xF7, 0xFF, 0xFF)   // and dword [esi+0xB4],~0x800  (R1 pressed)
			.Mark("dispatch.done")
			.Bytes(0x59)                                                // pop ecx
			.Mark("dispatch.tail");
		if (dispatchNext != 0) code.JumpTo(dispatchNext);               // jmp the shot gauge's cave
		else code.Bytes(0x0F, 0xB6, 0x46, 0x16).JumpTo(sites.Dispatch.Continuation);   // movzx eax,byte [esi+0x16] ; jmp the state dispatch

		// the running animation's target speed (ESI = player, EDI = speed): capped while out of breath
		code.Mark("animation")
			.Bytes(0x50, 0x51)                                          // push eax ; push ecx
			.Bytes(0x0F, 0xB6, 0x46, 0x12)                              // movzx eax,byte [esi+0x12]
			.Bytes(0x0F, 0xB6, 0x4E, 0x11)                              // movzx ecx,byte [esi+0x11]
			.Bytes(0xC1, 0xE0, 0x05)                                    // shl eax,5
			.Bytes(0x01, 0xC8)                                          // add eax,ecx
			.Bytes(Flags([0x80, 0xB8])).Bytes(0x00)                     // cmp byte [eax+flags],0
			.JumpNear(0x84, "animation.done")                           // jz .done
			.Bytes([0x3B, 0x3D], s + Cap)                               // cmp edi,[cap]
			.JumpNear(0x8E, "animation.done")                           // jle .done
			.Bytes([0x8B, 0x3D], s + Cap)                               // mov edi,[cap]
			.Mark("animation.done")
			.Bytes(0x59, 0x58);                                         // pop ecx ; pop eax
		if (animationNext != 0) code.JumpTo(animationNext);             // jmp the off-ball pace's cave
		else code.Bytes(0x8B, 0x4E, 0x04, 0x33, 0xD2).JumpTo(sites.Pace.Animation + 5);   // mov ecx,[esi+4] ; xor edx,edx ; jmp back

		// the speed mover's entry ([esp+4] player, [esp+8] target speed): capped while out of breath
		code.Mark("mover")
			.Bytes(0x50, 0x51)                                          // push eax ; push ecx
			.Bytes(0x8B, 0x4C, 0x24, 0x0C)                              // mov ecx,[esp+0xC]         (player)
			.Bytes(0x0F, 0xB6, 0x41, 0x12)                              // movzx eax,byte [ecx+0x12]
			.Bytes(0x0F, 0xB6, 0x49, 0x11)                              // movzx ecx,byte [ecx+0x11]
			.Bytes(0xC1, 0xE0, 0x05)                                    // shl eax,5
			.Bytes(0x01, 0xC8)                                          // add eax,ecx
			.Bytes(Flags([0x80, 0xB8])).Bytes(0x00)                     // cmp byte [eax+flags],0
			.JumpNear(0x84, "mover.done")                               // jz .done
			.Bytes([0x8B, 0x05], s + Cap)                               // mov eax,[cap]
			.Bytes(0x39, 0x44, 0x24, 0x10)                              // cmp [esp+0x10],eax        (target speed)
			.JumpNear(0x8E, "mover.done")                               // jle .done
			.Bytes(0x89, 0x44, 0x24, 0x10)                              // mov [esp+0x10],eax
			.Mark("mover.done")
			.Bytes(0x59, 0x58);                                         // pop ecx ; pop eax
		if (moverNext != 0) code.JumpTo(moverNext);                     // jmp the off-ball pace's cave
		else code.Bytes([0xFF, 0x25], sites.Pace.MoverPointer);         // jmp [mover]               (the overwritten instruction)
		return code;
	}

	/// <summary>The HUD update's hook (the dead-ball recovery and the bars) and the HUD sprite free's.</summary>
	internal static CodeBuilder Hud(int at, BreathSites sites)
	{
		int s = sites.State, players = sites.Pace.Players + 0x240;
		byte[] At(byte[] prefix, int offset) => [.. prefix, .. BitConverter.GetBytes(s + offset)];
		return new CodeBuilder(at)
			.Bytes(0x60)                                                // pushad
			.Bytes(0x83, 0xEC, 0x40)                                    // sub esp,0x40
			// a dead ball: the game does not run the sprint gauge, every player gains slowly up to the max
			.Bytes([0x80, 0x3D], sites.Pace.RestartState).Bytes(0x00)   // cmp byte [restart state],0
			.JumpNear(0x84, "rdone")                                    // jz .rdone
			.Bytes([0xBE], players)                                     // mov esi,player 1
			.Bytes(0xBF, 0x16, 0x00, 0x00, 0x00)                        // mov edi,22
			.Mark("rloop")
			.Bytes(0x0F, 0xB6, 0x5E, 0x12)                              // movzx ebx,byte [esi+0x12]
			.Bytes(0xC1, 0xE3, 0x05)                                    // shl ebx,5
			.Bytes(0x0F, 0xB6, 0x46, 0x11)                              // movzx eax,byte [esi+0x11]
			.Bytes(0x01, 0xC3)                                          // add ebx,eax
			.Bytes(0x69, 0xEB, 0x48, 0x03, 0x00, 0x00)                  // imul ebp,ebx,0x348
			.Bytes([0x81, 0xC5], sites.Stats)                           // add ebp,stats
			.Bytes(0x8B, 0x45, 0x04)                                    // mov eax,[ebp+4]
			.Bytes(0xC1, 0xE8, 0x08)                                    // shr eax,8
			.Bytes(0x83, 0xE0, 0x7F)                                    // and eax,0x7F              (stamina)
			.Bytes(0x83, 0xC0, 0x0F)                                    // add eax,15
			.Bytes(At([0x0F, 0xAF, 0x05], Gain))                        // imul eax,[gain]
			.Bytes(0x99)                                                // cdq
			.Bytes(0xB9, 0x64, 0x00, 0x00, 0x00)                        // mov ecx,100
			.Bytes(0xF7, 0xF9)                                          // idiv ecx
			.Bytes(0x03, 0x45, 0x78)                                    // add eax,[ebp+0x78]        (gauge)
			.Bytes([0x0F, 0xB6, 0x0D], sites.MaxByte)                   // movzx ecx,byte [max]
			.Bytes(0x69, 0xC9, 0xE8, 0x03, 0x00, 0x00)                  // imul ecx,ecx,1000
			.Bytes(0x39, 0xC8)                                          // cmp eax,ecx
			.JumpNear(0x8E, "rcap")                                     // jle .rcap
			.Bytes(0x89, 0xC8)                                          // mov eax,ecx
			.Mark("rcap")
			.Bytes(0x89, 0x45, 0x78)                                    // mov [ebp+0x78],eax
			.Bytes(At([0x3B, 0x05], Resume))                            // cmp eax,[resume]
			.JumpNear(0x8C, "rnext")                                    // jl .rnext
			.Bytes(At([0xC6, 0x83], 0)).Bytes(0x00)                     // mov byte [ebx+flags],0
			.Mark("rnext")
			.Bytes(0x81, 0xC6, 0x40, 0x02, 0x00, 0x00)                  // add esi,0x240
			.Bytes(0x4F)                                                // dec edi
			.JumpNear(0x85, "rloop")                                    // jnz .rloop
			.Mark("rdone")
			// the bars, side EDI 0 and 1
			.Bytes(0x31, 0xFF)                                          // xor edi,edi
			.Mark("sloop")
			.Bytes(0xB8, LeftBar, 0x00, 0x00, 0x00)                     // mov eax,0x2C
			.Bytes(0x85, 0xFF)                                          // test edi,edi
			.JumpNear(0x84, "sid")                                      // jz .sid
			.Bytes(0xB8, RightBar, 0x00, 0x00, 0x00)                    // mov eax,0x3B
			.Mark("sid")
			.Bytes([0x8B, 0x1C, 0x85], sites.Table)                     // mov ebx,[eax*4+table]     (the energy bar)
			.Bytes(0x85, 0xDB)                                          // test ebx,ebx
			.JumpNear(0x84, "snext")                                    // jz .snext
			.Bytes(At([0x8B, 0x2C, 0xBD], Ours))                        // mov ebp,[edi*4+ours]
			.Bytes(0x85, 0xED)                                          // test ebp,ebp
			.JumpNear(0x84, "make")                                     // jz .make
			.Bytes(At([0x3B, 0x1C, 0xBD], Bars))                        // cmp ebx,[edi*4+bars]      (made for this energy bar?)
			.JumpNear(0x84, "have")                                     // jz .have
			.Bytes(0x8B, 0x03)                                          // mov eax,[ebx]             (its list)
			.Bytes(At([0x3B, 0x04, 0xBD], Lists))                       // cmp eax,[edi*4+lists]
			.JumpNear(0x85, "make")                                     // jnz .make
			.Bytes(0x55, 0x50)                                          // push ebp ; push eax
			.CallTo(sites.Free)                                         // call free                 (ours, made for an energy bar gone)
			.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
			.Mark("make")
			.Bytes(At([0xC7, 0x04, 0xBD], Ours)).Bytes(0, 0, 0, 0)      // mov dword [edi*4+ours],0
			.Bytes(At([0x89, 0x1C, 0xBD], Bars))                        // mov [edi*4+bars],ebx
			.Bytes(0xFF, 0x33)                                          // push dword [ebx]
			.CallTo(sites.CreateIn)                                     // call create in list
			.Bytes(0x83, 0xC4, 0x04)                                    // add esp,4
			.Bytes(0x85, 0xC0)                                          // test eax,eax
			.JumpNear(0x84, "snext")                                    // jz .snext
			.Bytes(0x89, 0xC5)                                          // mov ebp,eax
			.Bytes(At([0x89, 0x2C, 0xBD], Ours))                        // mov [edi*4+ours],ebp
			.Bytes(0x8B, 0x03)                                          // mov eax,[ebx]
			.Bytes(At([0x89, 0x04, 0xBD], Lists))                       // mov [edi*4+lists],eax
			.Bytes(0xFF, 0xB3, 0xD0, 0x00, 0x00, 0x00)                  // push dword [ebx+0xD0]     (the energy bar's texture)
			.Bytes(0x55)                                                // push ebp
			.CallTo(sites.SetTexture)                                   // call set texture
			.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
			.Mark("have")
			// the pad-controlled player of the side's team
			.Bytes([0x0F, 0xB6, 0x15], sites.Half)                      // movzx edx,byte [half]
			.Bytes(0x31, 0xFA)                                          // xor edx,edi               (team)
			.Bytes([0xBE], players)                                     // mov esi,player 1
			.Bytes(0xB9, 0x16, 0x00, 0x00, 0x00)                        // mov ecx,22
			.Mark("ploop")
			.Bytes(0x80, 0x7E, 0x47, 0x08)                              // cmp byte [esi+0x47],8     (pad)
			.JumpNear(0x83, "pn")                                       // jae .pn
			.Bytes(0x0F, 0xB6, 0x46, 0x12)                              // movzx eax,byte [esi+0x12]
			.Bytes(0x39, 0xD0)                                          // cmp eax,edx
			.JumpNear(0x84, "found")                                    // jz .found
			.Mark("pn")
			.Bytes(0x81, 0xC6, 0x40, 0x02, 0x00, 0x00)                  // add esi,0x240
			.Bytes(0x49)                                                // dec ecx
			.JumpNear(0x85, "ploop")                                    // jnz .ploop
			.Bytes(0xC6, 0x85, 0x18, 0x01, 0x00, 0x00, 0x00)            // mov byte [ebp+0x118],0    (hidden)
			.JumpTo("snext")                                            // jmp .snext
			.Mark("found")
			.Bytes(0xC1, 0xE2, 0x05)                                    // shl edx,5
			.Bytes(0x0F, 0xB6, 0x46, 0x11)                              // movzx eax,byte [esi+0x11]
			.Bytes(0x01, 0xC2)                                          // add edx,eax
			.Bytes(0x89, 0xD6)                                          // mov esi,edx               (team * 32 + slot)
			.Bytes(0x8A, 0x83, 0x18, 0x01, 0x00, 0x00)                  // mov al,[ebx+0x118]
			.Bytes(0x88, 0x85, 0x18, 0x01, 0x00, 0x00)                  // mov [ebp+0x118],al        (visible as the energy bar)
			.Bytes(At([0x8B, 0x0D], Colour))                            // mov ecx,[colour]
			.Bytes(At([0x80, 0xBE], 0)).Bytes(0x00)                     // cmp byte [esi+flags],0
			.JumpNear(0x84, "col")                                      // jz .col
			.Bytes(At([0x8B, 0x0D], OutColour))                         // mov ecx,[out colour]
			.Mark("col")
			.Bytes(0x8B, 0x83, 0x9C, 0x00, 0x00, 0x00)                  // mov eax,[ebx+0x9C]
			.Bytes(0x25, 0x00, 0x00, 0x00, 0xFF)                        // and eax,0xFF000000        (the energy bar's alpha)
			.Bytes(0x09, 0xC8)                                          // or eax,ecx
			.Bytes(0x89, 0x44, 0x24, 0x38)                              // mov [esp+0x38],eax
			.Bytes(0x8D, 0x44, 0x24, 0x38)                              // lea eax,[esp+0x38]
			.Bytes(0x50, 0x55)                                          // push eax ; push ebp
			.CallTo(sites.SetColour)                                    // call set colour
			.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
			.Bytes(At([0x68], Strip))                                   // push strip
			.Bytes(0x55)                                                // push ebp
			.CallTo(sites.SetStrip)                                     // call set strip
			.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
			.Bytes(0x8D, 0x44, 0x24, 0x20, 0x50, 0x53)                  // lea eax,[esp+0x20] ; push eax ; push ebx
			.CallTo(sites.GetPosition)                                  // call get position         (the energy bar's)
			.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
			.Bytes(0x8D, 0x44, 0x24, 0x20, 0x50, 0x55)                  // lea eax,[esp+0x20] ; push eax ; push ebp
			.CallTo(sites.SetPosition)                                  // call set position
			.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
			.Bytes(0x6A, 0x02, 0x6A, 0x00)                              // push 2 ; push 0
			.Bytes(0x8D, 0x44, 0x24, 0x08, 0x50)                        // lea eax,[esp+8] ; push eax   (the rect, at esp)
			.Bytes(0x89, 0xF8)                                          // mov eax,edi
			.Bytes(0x6B, 0xC0, 0x54)                                    // imul eax,eax,0x54
			.Bytes([0xFF, 0xB0], sites.Panels)                          // push dword [eax+panels]
			.CallTo(sites.RectOf)                                       // call rect of              (x, y, full width, ...)
			.Bytes(0x83, 0xC4, 0x10)                                    // add esp,0x10
			.Bytes(0xD9, 0x44, 0x24, 0x04)                              // fld dword [esp+4]
			.Bytes(At([0xD8, 0x05], Dy))                                // fadd dword [dy]
			.Bytes(0xD9, 0x5C, 0x24, 0x04)                              // fstp dword [esp+4]        (under the energy bar)
			.Bytes(0x69, 0xCE, 0x48, 0x03, 0x00, 0x00)                  // imul ecx,esi,0x348
			.Bytes([0xDB, 0x81], sites.Stats + 0x78)                    // fild dword [ecx+gauges]
			.Bytes([0x0F, 0xB6, 0x05], sites.MaxByte)                   // movzx eax,byte [max]
			.Bytes(0x69, 0xC0, 0xE8, 0x03, 0x00, 0x00)                  // imul eax,eax,1000
			.Bytes(0x89, 0x44, 0x24, 0x30)                              // mov [esp+0x30],eax
			.Bytes(0xDA, 0x74, 0x24, 0x30)                              // fidiv dword [esp+0x30]
			.Bytes([0xD8, 0x0D], sites.BarWidth)                        // fmul dword [bar width]
			.Bytes(0xD9, 0x5C, 0x24, 0x08)                              // fstp dword [esp+8]        (width)
			.Bytes(0xC7, 0x44, 0x24, 0x0C, 0x00, 0x00, 0x00, 0x40)      // mov dword [esp+0xC],2.0   (height)
			.Bytes(0x8D, 0x04, 0x24, 0x50, 0x55)                        // lea eax,[esp] ; push eax ; push ebp
			.CallTo(sites.SetRect)                                      // call set rect
			.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
			.Mark("snext")
			.Bytes(0x47)                                                // inc edi
			.Bytes(0x83, 0xFF, 0x02)                                    // cmp edi,2
			.JumpNear(0x8C, "sloop")                                    // jl .sloop
			.Bytes(0x83, 0xC4, 0x40)                                    // add esp,0x40
			.Bytes(0x61)                                                // popad
			.JumpTo(sites.HudNext)                                      // jmp the call's target

			// the HUD sprite free (id): an energy bar takes our bar of that side with it
			.Mark("free")
			.Bytes(0x8B, 0x44, 0x24, 0x04)                              // mov eax,[esp+4]
			.Bytes(0x31, 0xC9)                                          // xor ecx,ecx
			.Bytes(0x83, 0xF8, LeftBar)                                 // cmp eax,0x2C
			.JumpNear(0x84, "fside")                                    // jz .fside
			.Bytes(0xB9, 0x01, 0x00, 0x00, 0x00)                        // mov ecx,1
			.Bytes(0x83, 0xF8, RightBar)                                // cmp eax,0x3B
			.JumpNear(0x85, "forig")                                    // jnz .forig
			.Mark("fside")
			.Bytes(At([0x8B, 0x04, 0x8D], Ours))                        // mov eax,[ecx*4+ours]
			.Bytes(0x85, 0xC0)                                          // test eax,eax
			.JumpNear(0x84, "forig")                                    // jz .forig
			.Bytes(At([0xC7, 0x04, 0x8D], Ours)).Bytes(0, 0, 0, 0)      // mov dword [ecx*4+ours],0
			.Bytes(0x50)                                                // push eax
			.Bytes(At([0xFF, 0x34, 0x8D], Lists))                       // push dword [ecx*4+lists]
			.CallTo(sites.Free)                                         // call free
			.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
			.Mark("forig")
			.Bytes(0x56)                                                // push esi                  (the overwritten instructions)
			.Bytes(0x8B, 0x74, 0x24, 0x08)                              // mov esi,[esp+8]
			.JumpTo(sites.FreeEntry + 5);                               // jmp back
	}
}
