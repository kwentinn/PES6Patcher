namespace PES6Patcher.Core.Patching;

/// <summary>
/// Stronger curl on the shots only (issue #13): a curled ball (a brushed free kick, a wrapped shot) loses its curve at each frame of ground contact, and a
/// kick starts with one to four such frames.
/// </summary>
/// <remarks>
/// <para>The flight code adds 0x40 to the ball's curl at each frame of ground contact (a bigger curl is a wider arc), and it is the same code for the shots and
/// the passes. This lowers that step, but only for a ball that comes from the shot function (research/patches.json: shot-curve-only). Three hooks, chained
/// on whatever the other options already put there:</para>
/// <list type="number">
/// <item>the shot function's kick call goes first to a cave that sets a flag to 2 and jumps on to the call's target;</item>
/// <item>inside the kick function, a cave divides the flag by 2 (2 becomes 1 for the shot's own kick, 1 becomes 0 at the next kick, flags and eax saved);</item>
/// <item>the ground contact of the flight code adds the lowered step when the flag is set, the game's 0x40 otherwise.</item>
/// </list>
/// <para>At 19 % (a step of 12) the curve of a brushed free kick is about 2.5 times stronger than the game's; validated in game on 2026-12-03 (shots curve
/// more, the passes do not change).</para>
/// </remarks>
internal static class ShotCurve
{
	/// <summary>The game's step, added to the curl at each frame of ground contact.</summary>
	private const int GameStep = 0x40;

	/// <summary>The bytes of the flight code replaced: up to and including the add of the step. The mov ebx,[esi] after them is the target of another jump, so it stays.</summary>
	private const int StepLength = 14;

	internal static void Plan(PeImage image, ShotCurveSites sites, int percent, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (percent is < PatchOptions.MinStrongerCurve or > PatchOptions.MaxStrongerCurve) throw new ArgumentOutOfRangeException(nameof(percent), percent, null);
		image.MakeWritable(image.SectionOf(sites.Flag)!);
		int step = Math.Max(1, GameStep * percent / 100);

		// what the other options already put on the two hooked places: a hook at the kick call (a call), a jump inside the kick function
		var call = plan.FindLast(entry => entry.Va == sites.Call);
		int callTarget = call.Bytes == null ? image.Rel32Target(sites.Call) : sites.Call + 5 + BitConverter.ToInt32(call.Bytes, 1);
		var clear = plan.FindLast(entry => entry.Va == sites.Clear);
		int clearTarget = clear.Bytes == null ? 0 : sites.Clear + 5 + BitConverter.ToInt32(clear.Bytes, 1);
		var replaced = image.Bytes[image.Offset(sites.Clear)..(image.Offset(sites.Clear) + 6)];

		int at = cave(Flag(0, sites, callTarget).Length);
		plan.Add((at, Flag(at, sites, callTarget)));
		plan.Add((sites.Call, [0xE8, .. CodeBuilder.JumpPatch(sites.Call, at, 5)[1..]]));

		at = cave(Shift(0, sites, clearTarget, replaced).Length);
		plan.Add((at, Shift(at, sites, clearTarget, replaced)));
		plan.Add((sites.Clear, CodeBuilder.JumpPatch(sites.Clear, at, 6)));

		at = cave(Contact(0, sites, step).Length);
		plan.Add((at, Contact(at, sites, step)));
		plan.Add((sites.Step, CodeBuilder.JumpPatch(sites.Step, at, StepLength)));
	}

	/// <summary>The kick call's new target: the flag is 2 (a shot is about to be kicked), then the call's old target (it returns to the shot function).</summary>
	private static byte[] Flag(int at, ShotCurveSites sites, int target) => new CodeBuilder(at)
		.Bytes([0xC6, 0x05], sites.Flag).Bytes(0x02)                // mov byte [flag],2
		.JumpTo(target)                                             // jmp the kick (or the cave of another option)
		.Build();

	/// <summary>Inside the kick function: the flag is divided by 2. The flags and eax are saved: the code that follows reads the flags of an earlier compare.</summary>
	private static byte[] Shift(int at, ShotCurveSites sites, int hooked, byte[] replaced)
	{
		var code = new CodeBuilder(at)
			.Bytes(0x9C)                                            // pushfd
			.Bytes(0x50)                                            // push eax
			.Bytes([0xA0], sites.Flag)                              // mov al,[flag]
			.Bytes(0xD0, 0xE8)                                      // shr al,1             ; 2 (the shot) -> 1, 1 -> 0, 0 -> 0
			.Bytes([0xA2], sites.Flag)                              // mov [flag],al
			.Bytes(0x58)                                            // pop eax
			.Bytes(0x9D);                                           // popfd
		return (hooked != 0 ? code.JumpTo(hooked) : code.Bytes(replaced).JumpTo(sites.Clear + 6)).Build();   // the other option's cave, or the game's mov ecx,[ball pointer]
	}

	/// <summary>
	/// The ground contact of the flight code: the game's own change of the curl (the flags are those of an earlier compare of the side byte), then the curl
	/// grows by the lowered step for a shot, by the game's 0x40 for the rest.
	/// </summary>
	private static byte[] Contact(int at, ShotCurveSites sites, int step) => new CodeBuilder(at)
		.Jump(0x74, "subtract")                                     // original: jz subtract
		.Bytes(0x66, 0x01, 0x01)                                    // original: add [ecx],ax
		.Jump(0xEB, "step")                                         // original: jmp step
		.Mark("subtract")
		.Bytes(0x66, 0x29, 0x01)                                    // original: sub [ecx],ax
		.Mark("step")
		.Bytes([0x80, 0x3D], sites.Flag).Bytes(0x00)                // cmp byte [flag],0
		.Jump(0x74, "game")                                         // je game              ; not a shot
		.Bytes(0x66, 0x81, 0x03, (byte)step, (byte)(step >> 8))     // add word [ebx],step
		.Jump(0xEB, "done")                                         // jmp done
		.Mark("game")
		.Bytes(0x66, 0x83, 0x03, GameStep)                          // add word [ebx],0x40  ; the game's
		.Mark("done")
		.JumpTo(sites.Step + StepLength)                            // jmp back, to the mov ebx,[esi]
		.Build();
}
