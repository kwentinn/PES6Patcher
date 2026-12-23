namespace PES6Patcher.Core.Patching;

/// <summary>
/// Pass direction lock: the stick still aims a ground pass for a short while after the pass button is released, then is no longer read, so
/// that moving it early to prepare the next first touch does not change where the pass goes (#143).
/// </summary>
/// <remarks>
/// The ground pass states (+0x16 = 5 or 6) read the stick in two places: <c>choose_pass_receiver</c> (0x4CE600 in the reference build), which
/// calls the stick direction (<see cref="PassAimLockSites.StickCall"/>) and keeps it at +0x228, and <c>refresh_pass_receiver</c> (0x4D0E70),
/// which drops the receiver when the stick moves away (<see cref="PassAimLockSites.Refresh"/>). With the ball at the foot, both are settled on
/// the frame of the press. Three hooks, for a player driven by a pad (+0x47 below 8) only:
/// <list type="bullet">
/// <item>the state handler, every frame: notes per pad when a pass button was last held (the clock is the system's interrupt time, 100 ns units,
/// at 0x7FFE0008 in every process); during the delay after the release, once the kick animation runs, the receiver is picked again if the stick
/// turned more than 11 degrees from the kept aim;</item>
/// <item>after the delay, the refresh keeps the receiver, and the stick call returns the kept aim.</item>
/// </list>
/// The delay ends anyway when the ball is struck (about 150 ms after the press with the ball at the foot).
/// Validated in game on 2026-12-22 (research/patches.json: pass-aim-lock), with 150 ms.
/// </remarks>
internal static class PassAimLock
{
	/// <summary>One time stamp per pad.</summary>
	public const int StateSize = 8 * 4;

	private const int Clock = 0x7FFE0008;   // KUSER_SHARED_DATA.InterruptTime, low part
	private const int HandlerHookLength = 8;

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the three hooks.</summary>
	public static void Plan(PassAimLockSites sites, int milliseconds, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (milliseconds is < PatchOptions.MinPassAimDelay or > PatchOptions.MaxPassAimDelay)
			throw new ArgumentOutOfRangeException(nameof(milliseconds), milliseconds, null);
		int at = cave(Code(0, sites, milliseconds).Bytes.Length);
		var code = Code(at, sites, milliseconds);
		plan.Add((at, code.Bytes));
		plan.Add((sites.Refresh, CodeBuilder.JumpPatch(sites.Refresh, code.Refresh, 5)));
		plan.Add((sites.StickCall, CodeBuilder.CallPatch(sites.StickCall, code.Stick, 5)));
		plan.Add((sites.Handler, CodeBuilder.JumpPatch(sites.Handler, code.Frame, HandlerHookLength)));
	}

	/// <summary>The cave and the three places the hooks go to.</summary>
	internal static (byte[] Bytes, int Refresh, int Stick, int Frame) Code(int at, PassAimLockSites sites, int milliseconds)
	{
		int delay = milliseconds * 10_000;
		var b = new CodeBuilder(at)
			// ZF = 1 when the aim of the player in EDX is locked; clobbers EAX
			.Mark("locked")
			.Bytes(0x80, 0x7A, 0x47, 0x08).Jump(0x73, "open")                                   // cmp byte[edx+0x47],8 ; jae (no pad)
			.Bytes(0x8A, 0x42, 0x16, 0x2C, 0x05, 0x3C, 0x01).Jump(0x77, "open")                 // state 5 or 6
			.Bytes(0xF6, 0x82, 0xB1, 0x00, 0x00, 0x00, 0x50).Jump(0x75, "open")                 // test byte[edx+0xB1],0x50 (held: X or triangle)
			.Bytes(0x0F, 0xB6, 0x42, 0x47)                                                      // movzx eax,byte[edx+0x47]
			.Bytes([0x8B, 0x04, 0x85], sites.State)                                             // mov eax,[eax*4+state]
			.Bytes([0xF7, 0xD8, 0x03, 0x05], Clock)                                             // neg eax ; add eax,[clock]
			.Bytes([0x3D], delay).Jump(0x72, "open")                                            // cmp eax,delay ; jb
			.Bytes(0x31, 0xC0, 0xC3)                                                            // xor eax,eax ; ret
			.Mark("open")
			.Bytes(0x83, 0xC8, 0x01, 0xC3)                                                      // or eax,1 ; ret

			// the refresh of the receiver: mov eax,[stick directions held] replaced
			.Mark("refresh")
			.Bytes(0x52, 0x89, 0xF2).CallTo("locked").Bytes(0x5A).Jump(0x75, "refreshGame")     // push edx ; mov edx,esi ; pop edx
			.Bytes(0x31, 0xC0).JumpTo(sites.Refresh + 5)                                        // locked: as if the stick were at rest
			.Mark("refreshGame")
			.Bytes([0xA1], sites.InputBits).JumpTo(sites.Refresh + 5)

			// the stick direction read by the choice of the receiver (the player is in EDI)
			.Mark("stick")
			.Bytes(0x52, 0x89, 0xFA).CallTo("locked").Bytes(0x5A).Jump(0x75, "stickGame")
			.Bytes(0x8B, 0x87, 0x28, 0x02, 0x00, 0x00, 0xC3)                                    // mov eax,[edi+0x228] ; ret
			.Mark("stickGame")
			.JumpTo(sites.StickDirection)

			// every frame of the state: the first 8 bytes of the handler, then the work, with the player in ESI
			.Mark("frame")
			.Bytes(0x51, 0x53, 0x55, 0x56, 0x8B, 0x74, 0x24, 0x14)                              // push ecx,ebx,ebp,esi ; mov esi,[esp+0x14]
			.Bytes(0x60, 0x9C)                                                                  // pushad ; pushfd
			.Bytes(0x80, 0x7E, 0x47, 0x08).JumpNear(0x83, "end")
			.Bytes(0x0F, 0xB6, 0x46, 0x47)                                                      // movzx eax,byte[esi+0x47]
			.Bytes(0xF6, 0x86, 0xB1, 0x00, 0x00, 0x00, 0x50).Jump(0x74, "released")
			.Bytes([0x8B, 0x0D], Clock)                                                         // mov ecx,[clock]
			.Bytes([0x89, 0x0C, 0x85], sites.State).JumpTo("end")                               // mov [eax*4+state],ecx
			.Mark("released")
			.Bytes([0x8B, 0x04, 0x85], sites.State)
			.Bytes([0xF7, 0xD8, 0x03, 0x05], Clock)
			.Bytes([0x3D], delay).JumpNear(0x83, "end")
			.Bytes(0x80, 0x7E, 0x18, 0x10).JumpNear(0x82, "end")                                // only once the kick animation runs
			.Bytes(0x80, 0xBE, 0x01, 0x01, 0x00, 0x00, 0x00).Jump(0x75, "aimed")                // the stick is pushed
			.Bytes(0xF6, 0x86, 0xB0, 0x00, 0x00, 0x00, 0xF0).JumpNear(0x84, "end")              // or a D-pad or keyboard direction, else at rest
			.Mark("aimed")
			.Bytes(0x8A, 0x46, 0x48, 0xFE, 0xC8, 0x3C, 0x15).JumpNear(0x87, "end")              // a receiver 1-22 (0xFF after the kick)
			.Bytes(0x56).CallTo(sites.StickDirection).Bytes(0x83, 0xC4, 0x04)                   // push esi ; call ; add esp,4
			.Bytes(0x66, 0x2B, 0x86, 0x28, 0x02, 0x00, 0x00, 0x66, 0x05, 0x00, 0x08, 0x66, 0x3D, 0x00, 0x10)
			.Jump(0x76, "end")                                                                  // within 11 degrees of the kept aim
			.Bytes(0xC6, 0x46, 0x48, 0xFF, 0x56).CallTo(sites.RefreshFunction).Bytes(0x83, 0xC4, 0x04)
			.Mark("end")
			.Bytes(0x9D, 0x61)                                                                  // popfd ; popad
			.JumpTo(sites.Handler + HandlerHookLength);
		var bytes = b.Build();
		return (bytes, b.AddressOfLabel("refresh"), b.AddressOfLabel("stick"), b.AddressOfLabel("frame"));
	}
}
