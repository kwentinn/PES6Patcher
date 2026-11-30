namespace PES6Patcher.Core.Patching;

/// <summary>
/// Manual shots: a human's shot goes where the left stick points, in proportion. The shot function's direction comes from the
/// aim function: the angle to a point in the goal's width (the game's own aimed point) plus a random error. At the aim function's
/// last step (<see cref="ManualShotSites.Hook"/>: ebp = the angle, edi = the error's amplitude), for a player on a pad whose stick
/// is pushed, the angle becomes the goal axis plus the stick's angle relative to that axis times a gain, and the error is dropped
/// (edi = 1). The stick released, the game's own aim and error are kept. Written from the prototype validated in game on 2026-11-30
/// (research/patches.json: aim-manual-gain); the literal version (gain 100 %) sent 23 of 25 shots wide of a goal that is only 9 to 11
/// degrees wide at 25 m, and a gain of 35 % gave 39 of 55 between the posts.
/// </summary>
internal static class ManualShots
{
	/// <summary>The goal line's x, 0x3480 (the pitch is 105 m long): the angle to the middle of the goal he attacks is the axis the stick is measured from.</summary>
	private const float GoalLine = 13440f;

	public static void Plan(PeImage image, ManualShotSites sites, PatchOptions options, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (options.ManualShots is < PatchOptions.MinManualShots or > PatchOptions.MaxManualShots)
			throw new ArgumentOutOfRangeException(nameof(options), options.ManualShots, null);
		int size = Build(0, sites, options.ManualShots).Length;
		int at = cave(size);
		plan.Add((at, Build(at, sites, options.ManualShots)));
		plan.Add((sites.Hook, CodeBuilder.JumpPatch(sites.Hook, at, 6)));
	}

	/// <summary>The cave: at the hook, esi = the shooter, ebp = the aimed angle, edi = the error's amplitude; ends with the 6 replaced bytes and a jump back.</summary>
	internal static byte[] Build(int cave, ManualShotSites sites, int gain)
	{
		var code = new CodeBuilder(cave)
			.Bytes(0x80, 0x7E, 0x47, 0x08)                          // cmp byte [esi+0x47],8   ; the shooter's pad number
			.JumpNear(0x83, "skip")                                 // jae skip                ; not a human on a pad
			.Bytes(0x50, 0x51, 0x52, 0x53)                          // push eax ; push ecx ; push edx ; push ebx
			.Bytes(0x0F, 0xB6, 0x46, 0x47)                          // movzx eax,byte [esi+0x47]
			.Bytes([0x8B, 0x0C, 0x85], sites.StickTable)            // mov ecx,[eax*4+stick table]  ; angle word, amplitude byte
			.Bytes(0x89, 0xCA, 0xC1, 0xEA, 0x10)                    // mov edx,ecx ; shr edx,16
			.Bytes(0x80, 0xFA, 0x04)                                // cmp dl,4
			.JumpNear(0x82, "noAim")                                // jb noAim                ; the stick is released: the game's aim
			.Bytes(0x0F, 0xB7, 0xD9)                                // movzx ebx,cx            ; the stick's angle
			.Bytes(0x8B, 0x86, 0xE0, 0x00, 0x00, 0x00)              // mov eax,[esi+0xE0]      ; the shooter's x
			.Bytes(0x85, 0xC0)                                      // test eax,eax
			.JumpNear(0x88, "negX")                                 // js negX                 ; he attacks the goal at -x
			.Bytes(0x6A, 0x00)                                      // push 0                  ; z
			.Bytes([0x68], BitConverter.SingleToInt32Bits(GoalLine)) // push the goal line's x
			.JumpTo("haveX")
			.Mark("negX")
			.Bytes(0x6A, 0x00)                                      // push 0
			.Bytes([0x68], BitConverter.SingleToInt32Bits(-GoalLine))   // push -the goal line's x
			.Mark("haveX")
			.Bytes(0x56)                                            // push esi
			.CallTo(sites.AnglePoint)                               // call angle_to_point(player, x, z) : the goal axis
			.Bytes(0x83, 0xC4, 0x0C)                                // add esp,12
			.Bytes(0x0F, 0xB7, 0xC8)                                // movzx ecx,ax            ; the axis
			.Bytes(0x29, 0xCB)                                      // sub ebx,ecx
			.Bytes(0x0F, 0xBF, 0xDB)                                // movsx ebx,bx            ; the stick relative to the axis
			.Bytes([0x69, 0xDB], gain)                              // imul ebx,ebx,gain
			.Bytes([0xBF], 100)                                     // mov edi,100
			.Bytes(0x89, 0xD8, 0x99, 0xF7, 0xFF)                    // mov eax,ebx ; cdq ; idiv edi   ; x gain / 100
			.Bytes(0x01, 0xC8)                                      // add eax,ecx             ; the axis + that
			.Bytes(0x0F, 0xB7, 0xE8)                                // movzx ebp,ax            ; the aimed angle
			.Bytes([0xBF], 1)                                       // mov edi,1               ; no error
			.Mark("noAim")
			.Bytes(0x5B, 0x5A, 0x59, 0x58)                          // pop ebx ; pop edx ; pop ecx ; pop eax
			.Mark("skip")
			.Bytes(0x33, 0xC9, 0x66, 0x8B, 0x4E, 0x28)              // the 6 replaced bytes: xor ecx,ecx ; mov cx,[esi+0x28]
			.JumpTo(sites.Continuation);
		return code.Build();
	}
}
