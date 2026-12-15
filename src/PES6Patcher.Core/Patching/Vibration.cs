namespace PES6Patcher.Core.Patching;

/// <summary>
/// Controller vibration (#129): the pad shakes when the ball hits a post or the crossbar. The game has no vibration code at all (it imports
/// DirectInput but no force-feedback GUID and no XInput), so the cave loads xinput1_4.dll (xinput1_3.dll as a fallback) itself and calls
/// XInputSetState on the four slots: an Xbox pad, or a PS4 pad through DS4Windows or Steam Input; nothing happens without one.
/// </summary>
/// <remarks>
/// A hook on the per-frame update (the same site as <see cref="HandballLenient"/>, chained when that option is on) compares the ball's speed
/// (+0x50) and direction (+0x58) with the previous frame's, kept in a state of .rdata. A woodwork hit is, in one frame, a speed that falls by more
/// than 20 % or a direction that turns by at least 0x1000 (22.5 degrees), from a speed above 6000, with the ball where the goal's frame is:
/// |x| from 13380 to 13480 (the game puts the ball back in front of the post at about 13400-13420), and either at a post (|z| from 870 to 1010
/// with a height under 6.6 m) or under the crossbar (|z| under 1010, height from -700 to -560, the bar being at -625). The ball's floats are
/// compared as integers (the cave leaves the x87 stack alone): a magnitude is the bits without the sign, a signed height is the bits turned into
/// an ordered integer. The pad shakes for 250 ms (motors 65535 and 45000), then 0.5 s of silence.
/// Validated in game on 2026-12-15 (research/patches.json: woodwork-rumble, scripts of research/scripts/vibration): 4 matches of 6, the pad
/// shaken by every one of the 9 woodwork hits, no false alert since the lower bound of |x| was raised to 13380 (a keeper's save at 13331 had
/// passed) and the speed floor to 6000 (a slow ball rolling along a post). The cave is a port of that script: its per-frame view was checked
/// in game when the option was ported (see the vault note "Vibration de la manette").
/// </remarks>
internal static class Vibration
{
	/// <summary>The state: previous speed, previous direction, silence until (ms tick), stop at (ms tick), XInputSetState (0 until found).</summary>
	public const int StateSize = 0x14;

	/// <summary>The per-frame hook: fld [counter], 6 bytes, replayed on the way back (or chained).</summary>
	public const int FrameLength = 6;

	/// <summary>Speed above which a hit counts, in the game's speed unit.</summary>
	public const int MinSpeed = 6000;

	/// <summary>Duration of the vibration, and of the silence after a hit, in milliseconds.</summary>
	public const int RumbleMs = 250, SilenceMs = 500;

	/// <summary>The XINPUT_VIBRATION as one dword: left motor 65535 (low word), right motor 45000 (high word).</summary>
	public const int Strength = unchecked((int)0xAFC8FFFF);

	/// <summary>Float bits as a signed integer that sorts like the float (a negative float has its low 31 bits inverted).</summary>
	internal static int Ordered(float value)
	{
		int bits = BitConverter.SingleToInt32Bits(value);
		return bits < 0 ? bits ^ 0x7FFFFFFF : bits;
	}

	private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the hook that reaches it.</summary>
	public static void Plan(VibrationSites sites, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		var hook = plan.FindLast(entry => entry.Va == sites.Frame);
		int next = hook.Bytes == null ? 0 : sites.Frame + 5 + BitConverter.ToInt32(hook.Bytes, 1);   // the lenient handball's copy, when it is there
		int at = cave(Code(0, sites, next).Length);
		plan.Add((at, Code(at, sites, next)));
		plan.Add((sites.Frame, CodeBuilder.JumpPatch(sites.Frame, at, FrameLength)));
	}

	internal static byte[] Code(int at, VibrationSites sites, int next)
	{
		int speed = sites.State, direction = sites.State + 4, silence = sites.State + 8, stop = sites.State + 0xC, function = sites.State + 0x10;
		static byte[] Ascii(string s) => [.. System.Text.Encoding.ASCII.GetBytes(s), 0];
		var code = new CodeBuilder(at)
			.Bytes(0x9C)                                            // pushfd
			.Bytes(0x60)                                            // pushad
			.Bytes([0x8B, 0x35], sites.Ball)                        // mov esi,[ball]
			.Bytes(0x85, 0xF6)                                      // test esi,esi
			.JumpNear(0x84, "done")                                 // jz .done
			// the pad's turn to stop
			.Bytes([0xA1], stop)                                    // mov eax,[stop at]
			.Bytes(0x85, 0xC0)                                      // test eax,eax
			.Jump(0x74, "watch")                                    // jz .watch
			.Bytes([0xFF, 0x15], sites.TickCount)                   // call [GetTickCount]
			.Bytes([0x2B, 0x05], stop)                              // sub eax,[stop at]
			.Jump(0x78, "watch")                                    // js .watch   (not yet)
			.Bytes([0xC7, 0x05], stop).Bytes(BitConverter.GetBytes(0))   // mov dword [stop at],0
			.Bytes(0x33, 0xC0)                                      // xor eax,eax   (no vibration)
			.CallTo("send")
			.Mark("watch")
			.Bytes(0x8B, 0x46, 0x50)                                // mov eax,[esi+0x50]   (the ball's speed)
			.Bytes(0x0F, 0xB7, 0x56, 0x58)                          // movzx edx,word [esi+0x58]   (its direction)
			.Bytes([0x8B, 0x1D], speed)                             // mov ebx,[previous speed]
			.Bytes([0x8B, 0x3D], direction)                         // mov edi,[previous direction]
			.Bytes([0xA3], speed)                                   // mov [previous speed],eax
			.Bytes([0x89, 0x15], direction)                         // mov [previous direction],edx
			.Bytes([0x81, 0xFB], MinSpeed)                          // cmp ebx,6000
			.JumpNear(0x8E, "done")                                 // jle .done   (a slow ball)
			.Bytes(0x8D, 0x0C, 0x80)                                // lea ecx,[eax+eax*4]   (5 x speed)
			.Bytes(0x8D, 0x2C, 0x9D, 0x00, 0x00, 0x00, 0x00)        // lea ebp,[ebx*4]   (4 x previous speed)
			.Bytes(0x3B, 0xCD)                                      // cmp ecx,ebp
			.Jump(0x7C, "hit")                                      // jl .hit   (the speed fell by more than 20 %)
			.Bytes(0x8B, 0xCA)                                      // mov ecx,edx
			.Bytes(0x2B, 0xCF)                                      // sub ecx,edi
			.Bytes([0x81, 0xE1], 0xFFFF)                            // and ecx,0xFFFF   (the turn, one way)
			.Bytes([0x81, 0xE9], 0x1000)                            // sub ecx,0x1000
			.Bytes([0x81, 0xF9], 0xE000)                            // cmp ecx,0xE000
			.JumpNear(0x87, "done")                                 // ja .done   (a turn under 0x1000 either way)
			.Mark("hit")
			// where the frame of the goal is
			.Bytes(0x8B, 0x46, 0x10)                                // mov eax,[esi+0x10]   (x)
			.Bytes([0x25], 0x7FFFFFFF)                              // and eax,0x7FFFFFFF   (|x|)
			.Bytes([0x3D], Bits(13380f))                            // cmp eax,13380.0
			.JumpNear(0x82, "done")                                 // jb .done
			.Bytes([0x3D], Bits(13480f))                            // cmp eax,13480.0
			.JumpNear(0x87, "done")                                 // ja .done
			.Bytes(0x8B, 0x4E, 0x18)                                // mov ecx,[esi+0x18]   (z)
			.Bytes([0x81, 0xE1], 0x7FFFFFFF)                        // and ecx,0x7FFFFFFF   (|z|)
			.Bytes(0x8B, 0x56, 0x14)                                // mov edx,[esi+0x14]   (height, negative upwards)
			.Bytes(0x8B, 0xC2)                                      // mov eax,edx
			.Bytes(0xC1, 0xF8, 0x1F)                                // sar eax,31
			.Bytes([0x25], 0x7FFFFFFF)                              // and eax,0x7FFFFFFF
			.Bytes(0x33, 0xD0)                                      // xor edx,eax   (the height as an ordered integer)
			.Bytes([0x81, 0xF9], Bits(870f))                        // cmp ecx,870.0
			.Jump(0x72, "bar")                                      // jb .bar
			.Bytes([0x81, 0xF9], Bits(1010f))                       // cmp ecx,1010.0
			.Jump(0x77, "bar")                                      // ja .bar
			.Bytes([0x81, 0xFA], Ordered(-660f))                    // cmp edx,-660.0   (a post is under 6.6 m)
			.Jump(0x7F, "fire")                                     // jg .fire
			.Mark("bar")
			.Bytes([0x81, 0xF9], Bits(1010f))                       // cmp ecx,1010.0
			.JumpNear(0x83, "done")                                 // jae .done
			.Bytes([0x81, 0xFA], Ordered(-700f))                    // cmp edx,-700.0
			.JumpNear(0x8C, "done")                                 // jl .done
			.Bytes([0x81, 0xFA], Ordered(-560f))                    // cmp edx,-560.0
			.JumpNear(0x8F, "done")                                 // jg .done
			.Mark("fire")
			.Bytes([0xFF, 0x15], sites.TickCount)                   // call [GetTickCount]
			.Bytes([0x8B, 0x0D], silence)                           // mov ecx,[silence until]
			.Bytes(0x85, 0xC9)                                      // test ecx,ecx
			.Jump(0x74, "go")                                       // jz .go
			.Bytes(0x8B, 0xD0)                                      // mov edx,eax
			.Bytes(0x2B, 0xD1)                                      // sub edx,ecx
			.JumpNear(0x88, "done")                                 // js .done   (in the silence after the last hit)
			.Mark("go")
			.Bytes(0x8D, 0x90).Bytes(BitConverter.GetBytes(SilenceMs))   // lea edx,[eax+500]
			.Bytes(0x83, 0xCA, 0x01)                                // or edx,1   (never 0, which means none)
			.Bytes([0x89, 0x15], silence)                           // mov [silence until],edx
			.Bytes(0x8D, 0x90).Bytes(BitConverter.GetBytes(RumbleMs))    // lea edx,[eax+250]
			.Bytes(0x83, 0xCA, 0x01)                                // or edx,1
			.Bytes([0x89, 0x15], stop)                              // mov [stop at],edx
			.Bytes([0x83, 0x3D], function).Bytes(0x00)              // cmp dword [XInputSetState],0
			.Jump(0x75, "have")                                     // jnz .have
			.CallTo("init")
			.Mark("have")
			.Bytes([0xB8], Strength)                                // mov eax,the vibration
			.CallTo("send")
			.Mark("done")
			.Bytes(0x61)                                            // popad
			.Bytes(0x9D);                                           // popfd
		if (next == 0)
			code.Bytes([0xD9, 0x05], sites.Counter)                 // fld dword [counter]   (the overwritten instruction)
				.JumpTo(sites.Frame + FrameLength);                 // jmp back
		else
			code.JumpTo(next);                                      // jmp the lenient handball's copy, which replays it

		// send: EAX = the vibration, set on the four pad slots (XInputSetState(slot, &vibration), stdcall); a slot without a pad is an error to ignore
		code.Mark("send")
			.Bytes(0x83, 0x3D).Bytes(BitConverter.GetBytes(function)).Bytes(0x00)   // cmp dword [XInputSetState],0
			.Jump(0x74, "sent")                                     // jz .sent   (no XInput)
			.Bytes(0x50)                                            // push eax
			.Bytes(0x8B, 0xFC)                                      // mov edi,esp
			.Bytes(0x33, 0xDB)                                      // xor ebx,ebx
			.Mark("slot")
			.Bytes(0x57)                                            // push edi   (&vibration)
			.Bytes(0x53)                                            // push ebx   (slot)
			.Bytes([0xFF, 0x15], function)                          // call [XInputSetState]
			.Bytes(0x43)                                            // inc ebx
			.Bytes(0x83, 0xFB, 0x04)                                // cmp ebx,4
			.Jump(0x72, "slot")                                     // jb .slot
			.Bytes(0x58)                                            // pop eax
			.Mark("sent")
			.Bytes(0xC3);                                           // ret

		// init: loads xinput1_4.dll, or xinput1_3.dll, and keeps the address of XInputSetState (0 stays 0 without XInput)
		code.Mark("init")
			.AddressOf([0x68], "x14")                               // push "xinput1_4.dll"
			.Bytes([0xFF, 0x15], sites.LoadLibrary)                 // call [LoadLibraryA]
			.Bytes(0x85, 0xC0)                                      // test eax,eax
			.Jump(0x75, "module")                                   // jnz .module
			.AddressOf([0x68], "x13")                               // push "xinput1_3.dll"
			.Bytes([0xFF, 0x15], sites.LoadLibrary)                 // call [LoadLibraryA]
			.Bytes(0x85, 0xC0)                                      // test eax,eax
			.Jump(0x74, "initDone")                                 // jz .initDone
			.Mark("module")
			.AddressOf([0x68], "name")                              // push "XInputSetState"
			.Bytes(0x50)                                            // push eax   (the module)
			.Bytes([0xFF, 0x15], sites.ProcAddress)                 // call [GetProcAddress]
			.Bytes([0xA3], function)                                // mov [XInputSetState],eax
			.Mark("initDone")
			.Bytes(0xC3)                                            // ret
			.Mark("x14").Bytes(Ascii("xinput1_4.dll"))
			.Mark("x13").Bytes(Ascii("xinput1_3.dll"))
			.Mark("name").Bytes(Ascii("XInputSetState"));
		return code.Build();
	}
}
