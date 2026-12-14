namespace PES6Patcher.Core.Patching;

/// <summary>
/// Lenient handball (#107), with <see cref="Handball"/>: no handball when the ball was touched or kicked less than <see cref="Frames"/> frames
/// before the arm touch, a deflection or a ball from point-blank range that the player could not get out of the way of.
/// </summary>
/// <remarks>
/// The game counts the frames since the last touch or kick of the ball (frames_since_ball_event, a float: 0 at each touch, -5 to -1 while a kick
/// leaves the foot, +1 a frame), but its touch code resets it just before it calls the handball check. A hook on the per-frame update, before
/// the +1, copies it into a state of .rdata; the handball check's hook goes to a cave that reads that copy first: under <see cref="Frames"/>
/// (signed compare, so the negative values of a kick count as just kicked) it returns 0, otherwise it goes on to the <see cref="Handball"/> cave.
/// Validated in game on 2026-12-14 (research/patches.json: handball-lenient) in computer-vs-computer matches at x2: with the Handball option
/// alone, 10 of 20 arm touches whistled in 4 matches, 7 of them less than 15 frames after the last touch; with the prototype, 4 of 17 in 2
/// matches, all at 15 frames or more (balls from 30 to 35 m), every touch under 15 frames spared.
/// </remarks>
internal static class HandballLenient
{
	/// <summary>Frames since the last touch or kick under which an arm touch is not whistled (about half a second of play).</summary>
	public const int Frames = 15;

	/// <summary>The state: the counter as it was before the current frame's +1 (a float).</summary>
	public const int StateSize = 4;

	/// <summary>The per-frame hook: fld [counter], 6 bytes overwritten.</summary>
	public const int FrameLength = 6;

	/// <summary>Adds to <paramref name="plan"/> the per-frame copy and the check's cave, chained in front of the <see cref="Handball"/> cave
	/// already planned at the check's entry.</summary>
	public static void Plan(HandballSites handball, HandballLenientSites sites, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		int copy = cave(Copy(0, sites).Length);
		plan.Add((copy, Copy(copy, sites)));
		plan.Add((sites.Frame, CodeBuilder.JumpPatch(sites.Frame, copy, FrameLength)));

		var hook = plan.FindLast(entry => entry.Va == handball.Check);
		int next = handball.Check + 5 + BitConverter.ToInt32(hook.Bytes, 1);   // the Handball cave
		int at = cave(Check(0, sites, next).Length);
		plan.Add((at, Check(at, sites, next)));
		plan.Add((handball.Check, CodeBuilder.JumpPatch(handball.Check, at, Handball.HookLength)));
	}

	internal static byte[] Copy(int at, HandballLenientSites sites) => new CodeBuilder(at)
		.Bytes([0xFF, 0x35], sites.Counter)                         // push dword [counter]
		.Bytes([0x8F, 0x05], sites.State)                           // pop dword [state]
		.Bytes([0xD9, 0x05], sites.Counter)                         // fld dword [counter]   (the overwritten instruction)
		.JumpTo(sites.Frame + FrameLength)                          // jmp back
		.Build();

	internal static byte[] Check(int at, HandballLenientSites sites, int next) => new CodeBuilder(at)
		.Bytes([0x81, 0x3D], sites.State).Bytes(BitConverter.GetBytes((float)Frames))   // cmp dword [state],15.0   (float bits, signed)
		.Jump(0x7C, "none")                                         // jl .none   (a deflection or a point-blank ball; negative while a kick leaves the foot)
		.JumpTo(next)                                               // jmp the Handball cave
		.Mark("none")
		.Bytes(0x33, 0xC0)                                          // xor eax,eax   (no handball)
		.Bytes(0xC3)                                                // ret
		.Build();
}
