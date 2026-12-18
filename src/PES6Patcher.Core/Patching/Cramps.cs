namespace PES6Patcher.Core.Patching;

/// <summary>
/// Cramps (#134), with the breath: a tired player who empties his sprint gauge while running may get a cramp. For a few seconds he is slowed
/// (gauge and energy at 0, out of breath, the game's jog instead of a run, speed capped), with time to pass the ball, then he falls and stays
/// on the ground as an injured player; he plays on slowed until the end of the match. Computer players are affected too.
/// </summary>
/// <remarks>
/// Hooks: the clamp of an emptied gauge (the trigger: a gauge that was above 0, the ball in play, the energy under the threshold, the player
/// running with or without the ball (states 2, 7, 19, 25), no injury pending, then the chance draw); the read of the gauge, every frame for
/// every player while the ball is in play (counts the warning down, makes the player fall at its end, keeps the cramped player slowed, and
/// clears him when his energy is back above half of its max: the game refills it at the start of a match, while it stays at 0 during one,
/// from the trigger on);
/// the start of an animation (a run asked for a cramped player becomes the jog 1030, not restarted while it plays: the speed comes from the
/// animation, so the feet follow the body). The animation hook goes on to the off-ball pace's when there is one.
/// Validated in game on 2026-12-18 (research/patches.json on research/cramp: cramp5, with the substitution switched off) by the user's pad
/// tests: the fall, the warning (3 s asked), the jog without sliding (speed / speed of the same animation 1.01, 6 % of the time sliding more
/// than 20 %, against 54 % without the jog), the reset between matches.
/// </remarks>
internal static class Cramps
{
	/// <summary>The state in .rdata: the cramped table (team * 32 + slot, 64 bytes: 0 none, 1 cramped, n >= 2 warning with n - 2 frames left),
	/// the constants, two counters.</summary>
	public const int StateSize = 0x60;

	public const int Energy = 0x40, Chance = 0x44, Warning = 0x48, Count = 0x4C, Emptied = 0x50;

	/// <summary>Frames a second of the game's logic: 90 frames lasted 1.6 s in a pad match (2026-12-18).</summary>
	public const int FramesPerSecond = 56;

	/// <summary>The speed cap of a cramped player ([player+0x1C]): his running speed is halved (95th percentile about 1600 a second against
	/// about 2950 for his team mates, measured in demos on 2026-12-17).</summary>
	public const int SpeedCap = 3000;

	/// <summary>The player states in which a cramp may start: with the ball (2), off the ball (7), and two running states (19, 25).</summary>
	static readonly byte[] RunningStates = [2, 7, 19, 25];

	/// <summary>Adds the caves, the constants and the three hooks to <paramref name="plan"/>, after the breath and the off-ball pace.</summary>
	public static void Plan(CrampsSites sites, int chance, int energy, int warning, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (chance is < PatchOptions.MinCrampChance or > PatchOptions.MaxCrampChance) throw new ArgumentOutOfRangeException(nameof(chance), chance, null);
		if (energy is < PatchOptions.MinCrampEnergy or > PatchOptions.MaxCrampEnergy) throw new ArgumentOutOfRangeException(nameof(energy), energy, null);
		if (warning is < PatchOptions.MinCrampWarning or > PatchOptions.MaxCrampWarning) throw new ArgumentOutOfRangeException(nameof(warning), warning, null);
		var animStart = sites.Breath.Pace.AnimStart;
		var hook = plan.FindLast(entry => entry.Va == animStart);
		int animationNext = hook.Bytes == null ? 0 : animStart + 5 + BitConverter.ToInt32(hook.Bytes, 1);

		int at = cave(Code(0, sites, animationNext).Build().Length);
		var code = Code(at, sites, animationNext);
		plan.Add((at, code.Build()));
		plan.Add((sites.State + Energy, [.. BitConverter.GetBytes(energy), .. BitConverter.GetBytes(chance), .. BitConverter.GetBytes(warning * FramesPerSecond)]));
		plan.Add((sites.Emptied, CodeBuilder.JumpPatch(sites.Emptied, code.AddressOfLabel("emptied"), 6)));
		plan.Add((sites.PerFrame, CodeBuilder.JumpPatch(sites.PerFrame, code.AddressOfLabel("frame"), 6)));
		plan.Add((animStart, CodeBuilder.JumpPatch(animStart, code.AddressOfLabel("animation"), 5)));
	}

	/// <summary>The fall routine, then the three hooks. An animation next of 0 replays the overwritten instruction.</summary>
	internal static CodeBuilder Code(int at, CrampsSites sites, int animationNext)
	{
		int s = sites.State, stats = sites.Breath.Stats, pending = sites.Pending;
		int restart = sites.Breath.Pace.RestartState, outOfBreath = sites.Breath.State;
		var code = new CodeBuilder(at)
			// fall(edi = player): the fall, the injury cells (he stays on the ground), cramped for good
			.Mark("fall")
			.Bytes(0x60)                                                // pushad
			.Bytes(0x8B, 0x4F, 0x04)                                    // mov ecx,[edi+4]
			.Bytes(0x0F, 0xB6, 0x49, 0x2D)                              // movzx ecx,byte [ecx+0x2D]  (side)
			.Bytes(0x51, 0x6A, 0x00, 0x57)                              // push ecx ; push 0 ; push edi
			.CallTo(sites.StartFall)                                    // call start_fall
			.Bytes(0x83, 0xC4, 0x0C)                                    // add esp,0xC
			.Bytes([0xC6, 0x05], pending).Bytes(0x01)                   // mov byte [pending],1
			.Bytes(0x8A, 0x07).Bytes([0xA2], pending + 1)               // mov al,[edi] ; mov [pending+1],al        (id)
			.Bytes(0x8A, 0x47, 0x12).Bytes([0xA2], pending + 2)         // mov al,[edi+0x12] ; mov [pending+2],al   (team)
			.Bytes(0x8A, 0x47, 0x11).Bytes([0xA2], pending + 3)         // mov al,[edi+0x11] ; mov [pending+3],al   (slot)
			.Bytes(0x0F, 0xB6, 0x4F, 0x12)                              // movzx ecx,byte [edi+0x12]
			.Bytes(0xC1, 0xE1, 0x05)                                    // shl ecx,5
			.Bytes(0x0F, 0xB6, 0x47, 0x11)                              // movzx eax,byte [edi+0x11]
			.Bytes(0x01, 0xC1)                                          // add ecx,eax                (team * 32 + slot)
			.Bytes([0xC6, 0x81], s).Bytes(0x01)                         // mov byte [ecx+table],1
			.Bytes(0x61, 0xC3)                                          // popad ; ret

			// the clamp of an emptied gauge (EDX = gauge, EDI = new value, EAX = delta, ESI = player + 0x12)
			.Mark("emptied")
			.Bytes(0xC7, 0x02, 0x00, 0x00, 0x00, 0x00)                  // mov dword [edx],0         (the overwritten instruction)
			.Bytes(0x60)                                                // pushad
			.Bytes(0x89, 0xF9)                                          // mov ecx,edi
			.Bytes(0x29, 0xC1)                                          // sub ecx,eax               (the gauge before)
			.Bytes(0x85, 0xC9)                                          // test ecx,ecx
			.JumpNear(0x8E, "done")                                     // jle .done                 (it was empty already)
			.Bytes([0x80, 0x3D], restart).Bytes(0x00)                   // cmp byte [restart],0
			.JumpNear(0x85, "done")                                     // jne .done                 (ball not in play)
			.Bytes([0xFF, 0x05], s + Emptied)                           // inc dword [emptied]
			.Bytes(0x8B, 0x8A, 0x38, 0xFF, 0xFF, 0xFF)                  // mov ecx,[edx-0xC8]        (max energy)
			.Bytes(0x85, 0xC9)                                          // test ecx,ecx
			.JumpNear(0x8E, "done")                                     // jle .done
			.Bytes(0x8B, 0x42, 0xF8)                                    // mov eax,[edx-8]           (energy)
			.Bytes(0x6B, 0xC0, 0x64)                                    // imul eax,eax,100
			.Bytes(0x99)                                                // cdq
			.Bytes(0xF7, 0xF9)                                          // idiv ecx                  (energy %)
			.Bytes([0x3B, 0x05], s + Energy)                            // cmp eax,[threshold]
			.JumpNear(0x8D, "done")                                     // jge .done
			.Bytes(0x8D, 0x7E, 0xEE)                                    // lea edi,[esi-0x12]        (the player)
			.Bytes(0x8A, 0x47, 0x16);                                   // mov al,[edi+0x16]         (his state)
		foreach (var state in RunningStates)
			code.Bytes(0x3C, state)                                     // cmp al,state
				.Jump(0x74, "running");                                 // je .running
		code.JumpTo("done")                                             // jmp .done
			.Mark("running")
			.Bytes([0x80, 0x3D], pending).Bytes(0x00)                   // cmp byte [pending],0
			.JumpNear(0x85, "done")                                     // jne .done                 (an injury is pending)
			.Bytes(0x6A, 0x64)                                          // push 100
			.CallTo(sites.Random)                                       // call random_below
			.Bytes(0x83, 0xC4, 0x04)                                    // add esp,4
			.Bytes([0x3B, 0x05], s + Chance)                            // cmp eax,[chance]
			.JumpNear(0x8D, "done")                                     // jge .done
			.Bytes(0x0F, 0xB6, 0x4F, 0x12)                              // movzx ecx,byte [edi+0x12]
			.Bytes(0xC1, 0xE1, 0x05)                                    // shl ecx,5
			.Bytes(0x0F, 0xB6, 0x47, 0x11)                              // movzx eax,byte [edi+0x11]
			.Bytes(0x01, 0xC1)                                          // add ecx,eax                (team * 32 + slot)
			.Bytes([0x80, 0xB9], s).Bytes(0x00)                         // cmp byte [ecx+table],0
			.JumpNear(0x85, "done")                                     // jne .done                 (cramped already)
			.Bytes([0xFF, 0x05], s + Count)                             // inc dword [count]
			.Bytes(0x69, 0xC1, 0x48, 0x03, 0x00, 0x00)                  // imul eax,ecx,0x348
			.Bytes([0xC7, 0x80], stats + 0x70).Bytes(0, 0, 0, 0)        // mov dword [eax+energy],0  (so the next frame does not take him for a new match)
			.Bytes([0xA1], s + Warning)                                 // mov eax,[warning]         (frames)
			.Bytes(0x85, 0xC0)                                          // test eax,eax
			.Jump(0x74, "now")                                          // je .now
			.Bytes(0x83, 0xC0, 0x02)                                    // add eax,2
			.Bytes([0x88, 0x81], s)                                     // mov [ecx+table],al        (the warning)
			.Jump(0xEB, "done")                                         // jmp .done
			.Mark("now")
			.CallTo("fall")                                             // call fall
			.Mark("done")
			.Bytes(0x61)                                                // popad
			.JumpTo(sites.Emptied + 6)                                  // jmp back

			// the read of the gauge, every frame for every player while the ball is in play (ESI = player + 0x12, EDX = stats offset)
			.Mark("frame")
			.Bytes(0x51, 0x53)                                          // push ecx ; push ebx
			.Bytes(0x0F, 0xB6, 0x0E)                                    // movzx ecx,byte [esi]      (team)
			.Bytes(0xC1, 0xE1, 0x05)                                    // shl ecx,5
			.Bytes(0x0F, 0xB6, 0x5E, 0xFF)                              // movzx ebx,byte [esi-1]    (slot)
			.Bytes(0x01, 0xD9)                                          // add ecx,ebx
			.Bytes([0x0F, 0xB6, 0x99], s)                               // movzx ebx,byte [ecx+table]
			.Bytes(0x85, 0xDB)                                          // test ebx,ebx
			.JumpNear(0x84, "frame.out")                                // je .out                   (not cramped)
			.Bytes([0x8B, 0x9A], stats + 0x70)                          // mov ebx,[edx+energy]
			.Bytes(0xD1, 0xE3)                                          // shl ebx,1
			.Bytes([0x3B, 0x9A], stats - 0x50)                          // cmp ebx,[edx+max energy]
			.Jump(0x7E, "frame.cramped")                                // jle .cramped
			.Bytes([0xC6, 0x81], s).Bytes(0x00)                         // mov byte [ecx+table],0   (energy back above half: a new match)
			.JumpTo("frame.out")                                        // jmp .out
			.Mark("frame.cramped")
			.Bytes([0x0F, 0xB6, 0x99], s)                               // movzx ebx,byte [ecx+table]
			.Bytes(0x83, 0xFB, 0x02)                                    // cmp ebx,2
			.Jump(0x72, "frame.slowed")                                 // jb .slowed                (1: cramped)
			.Jump(0x74, "frame.fall")                                   // je .fall                  (2: the warning is over)
			.Bytes([0xFE, 0x89], s)                                     // dec byte [ecx+table]      (one frame of warning less)
			.Jump(0xEB, "frame.slowed")                                 // jmp .slowed
			.Mark("frame.fall")
			.Bytes([0x80, 0x3D], pending).Bytes(0x00)                   // cmp byte [pending],0
			.Jump(0x75, "frame.slowed")                                 // jne .slowed               (wait for the injury cells)
			.Bytes(0x57)                                                // push edi
			.Bytes(0x8D, 0x7E, 0xEE)                                    // lea edi,[esi-0x12]
			.CallTo("fall")                                             // call fall
			.Bytes(0x5F)                                                // pop edi
			.Mark("frame.slowed")
			.Bytes([0xC7, 0x82], stats + 0x78).Bytes(0, 0, 0, 0)        // mov dword [edx+gauge],0
			.Bytes([0xC7, 0x82], stats + 0x70).Bytes(0, 0, 0, 0)        // mov dword [edx+energy],0
			.Bytes([0xC6, 0x81], outOfBreath).Bytes(0x01)               // mov byte [ecx+out of breath],1
			.Bytes([0x81, 0x7E, 0x0A], SpeedCap)                        // cmp dword [esi+0xA],cap   (speed, player + 0x1C)
			.Jump(0x7E, "frame.out")                                    // jle .out
			.Bytes([0xC7, 0x46, 0x0A], SpeedCap)                        // mov dword [esi+0xA],cap
			.Mark("frame.out")
			.Bytes(0x5B, 0x59)                                          // pop ebx ; pop ecx
			.Bytes([0x8B, 0xBA], stats + 0x78)                          // mov edi,[edx+gauge]       (the overwritten instruction)
			.JumpTo(sites.PerFrame + 6)                                 // jmp back

			// the start of an animation (animation struct, id, start frame)
			.Mark("animation")
			.Bytes(0x50, 0x51, 0x52, 0x56)                              // push eax ; push ecx ; push edx ; push esi
			.Bytes(0x0F, 0xB7, 0x44, 0x24, 0x18);                       // movzx eax,word [esp+0x18] (the id asked)
		foreach (var run in CodeCaves.OffBallPaceRuns)
			code.Bytes(0x66, 0x3D, (byte)run, (byte)(run >> 8))         // cmp ax,run
				.Jump(0x74, "animation.run");                           // je .run
		code.JumpTo("animation.out")                                    // jmp .out
			.Mark("animation.run")
			.Bytes(0x8B, 0x54, 0x24, 0x14)                              // mov edx,[esp+0x14]        (the animation struct)
			.Bytes([0xBE], sites.Breath.Pace.Players + 0x240)           // mov esi,player 1
			.Bytes([0xB9], 22)                                          // mov ecx,22
			.Mark("animation.find")
			.Bytes(0x39, 0x56, 0x04)                                    // cmp [esi+4],edx           (his animation?)
			.Jump(0x74, "animation.player")                             // je .player
			.Bytes([0x81, 0xC6], 0x240)                                 // add esi,0x240
			.Bytes(0x49)                                                // dec ecx
			.Jump(0x75, "animation.find")                               // jnz .find
			.JumpTo("animation.out")                                    // jmp .out
			.Mark("animation.player")
			.Bytes(0x0F, 0xB6, 0x4E, 0x12)                              // movzx ecx,byte [esi+0x12]
			.Bytes(0xC1, 0xE1, 0x05)                                    // shl ecx,5
			.Bytes(0x0F, 0xB6, 0x76, 0x11)                              // movzx esi,byte [esi+0x11]
			.Bytes(0x01, 0xF1)                                          // add ecx,esi                (team * 32 + slot)
			.Bytes([0x80, 0xB9], s).Bytes(0x00)                         // cmp byte [ecx+table],0
			.Jump(0x74, "animation.out")                                // je .out                   (not cramped)
			.Bytes(0x66, 0xB8, CodeCaves.OffBallPaceJog & 0xFF, CodeCaves.OffBallPaceJog >> 8) // mov ax,1030 (the jog)
			.Bytes(0x66, 0x89, 0x44, 0x24, 0x18)                        // mov [esp+0x18],ax         (the id asked)
			.Bytes(0x66, 0x39, 0x42, 0x30)                              // cmp [edx+0x30],ax         (playing it already?)
			.Jump(0x75, "animation.out")                                // jne .out
			.Bytes(0x5E, 0x5A, 0x59, 0x58, 0xC3)                        // pop esi ; pop edx ; pop ecx ; pop eax ; ret (not restarted)
			.Mark("animation.out")
			.Bytes(0x5E, 0x5A, 0x59, 0x58);                             // pop esi ; pop edx ; pop ecx ; pop eax
		if (animationNext != 0) code.JumpTo(animationNext);            // jmp the off-ball pace's hook
		else code.Bytes(0x66, 0x8B, 0x44, 0x24, 0x08)                   // mov ax,[esp+8]           (the overwritten instruction)
			.JumpTo(sites.Breath.Pace.AnimStart + 5);                   // jmp back
		return code;
	}
}
