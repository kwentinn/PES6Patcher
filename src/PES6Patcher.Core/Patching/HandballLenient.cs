namespace PES6Patcher.Core.Patching;

/// <summary>
/// Lenient handball (#107), with <see cref="Handball"/>: no handball when the ball was touched or kicked less than a set game time before the
/// arm touch (500 ms by default), a deflection or a ball from point-blank range that the player could not get out of the way of.
/// </summary>
/// <remarks>
/// The game counts the frames since the last touch or kick of the ball (frames_since_ball_event, a float: 0 at each touch, -5 to -1 while a kick
/// leaves the foot, +1 a frame), but its touch code resets it just before it calls the handball check. A frame is about 1/57 s whatever the game
/// speed, and the game moves on by its frame step each frame (1.0 at normal speed, 2.0 at x2). A hook on the per-frame update, before the +1,
/// stores the counter times the frame step (game time, in frames of normal speed, 60 a second) into a state of .rdata; the handball check's hook
/// goes to a cave that reads that state first: under the set time (signed compare, so the negative values of a kick count as just kicked) it
/// returns 0, otherwise it goes on to the <see cref="Handball"/> cave.
/// Validated in game on 2026-12-14 at x2 (research/patches.json: handball-lenient, raw counter under 15 frames, the same as 500 ms here) in
/// computer-vs-computer matches: with the Handball option alone, 10 of 20 arm touches whistled in 4 matches, 7 of them that soon after the last
/// touch; with the prototype, 4 of 17 in 2 matches, all later (balls from 30 to 35 m), every touch sooner spared.
/// </remarks>
internal static class HandballLenient
{
	/// <summary>The state: the counter as it was before the current frame's +1, times the frame step (a float).</summary>
	public const int StateSize = 4;

	/// <summary>The per-frame hook: fld [counter], 6 bytes overwritten.</summary>
	public const int FrameLength = 6;

	/// <summary>Frames of normal speed in a second of game time (the frame step is 1.0 at normal speed).</summary>
	public const float FramesPerSecond = 60f;

	/// <summary>Adds to <paramref name="plan"/> the per-frame copy and the check's cave, chained in front of the <see cref="Handball"/> cave
	/// already planned at the check's entry.</summary>
	public static void Plan(HandballSites handball, HandballLenientSites sites, int ms, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (ms < PatchOptions.MinHandballLenientMs || ms > PatchOptions.MaxHandballLenientMs)
			throw new ArgumentOutOfRangeException(nameof(ms), ms, null);
		int copy = cave(Copy(0, sites).Length);
		plan.Add((copy, Copy(copy, sites)));
		plan.Add((sites.Frame, CodeBuilder.JumpPatch(sites.Frame, copy, FrameLength)));

		var hook = plan.FindLast(entry => entry.Va == handball.Check);
		int next = handball.Check + 5 + BitConverter.ToInt32(hook.Bytes, 1);   // the Handball cave
		int at = cave(Check(0, sites, ms, next).Length);
		plan.Add((at, Check(at, sites, ms, next)));
		plan.Add((handball.Check, CodeBuilder.JumpPatch(handball.Check, at, Handball.HookLength)));
	}

	internal static byte[] Copy(int at, HandballLenientSites sites) => new CodeBuilder(at)
		.Bytes(0x50)                                                // push eax
		.Bytes([0xA1], sites.Step)                                  // mov eax,[step slot]   (the frame step's address)
		.Bytes([0xD9, 0x05], sites.Counter)                         // fld dword [counter]
		.Bytes(0xD8, 0x08)                                          // fmul dword [eax]   (game time, in frames of normal speed)
		.Bytes([0xD9, 0x1D], sites.State)                           // fstp dword [state]
		.Bytes(0x58)                                                // pop eax
		.Bytes([0xD9, 0x05], sites.Counter)                         // fld dword [counter]   (the overwritten instruction)
		.JumpTo(sites.Frame + FrameLength)                          // jmp back
		.Build();

	internal static byte[] Check(int at, HandballLenientSites sites, int ms, int next) => new CodeBuilder(at)
		.Bytes([0x81, 0x3D], sites.State).Bytes(BitConverter.GetBytes(ms * FramesPerSecond / 1000f))   // cmp dword [state],frames   (float bits, signed)
		.Jump(0x7C, "none")                                         // jl .none   (a deflection or a point-blank ball; negative while a kick leaves the foot)
		.JumpTo(next)                                               // jmp the Handball cave
		.Mark("none")
		.Bytes(0x33, 0xC0)                                          // xor eax,eax   (no handball)
		.Bytes(0xC3)                                                // ret
		.Build();
}
