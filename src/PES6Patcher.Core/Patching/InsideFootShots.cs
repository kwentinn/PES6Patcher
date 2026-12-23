namespace PES6Patcher.Core.Patching;

/// <summary>
/// Low shots with the inside of the foot (#148). The low-shot chooser plays animation 443 (short distance) or 688 with the outside of the foot.
/// When the shot code asks it, the game's own reach check is run first with 216, then 213 (inside of the foot), each with its own ball step and
/// speed ratio, and the first one accepted is played. When neither is, 443 is refused (the chooser goes on to other start frames and kicks) and
/// 688 is checked as in the game.
/// </summary>
internal static class InsideFootShots
{
	private const int Outside = 443, OtherOutside = 688;
	private static readonly int[] Inside = [216, 213];   // 221 looked wrong in game

	public static byte[] Cave(int at, InsideFootSites sites)
	{
		// stack at entry: [esp] the check's return, [esp+4..0x24] its 9 arguments, [esp+0x50] start frame, [esp+0x60] speed,
		// [esp+0x6C] speed ratio, [esp+0x74] ball step, [esp+0x78] the chooser's return. ebp = animation, ebx = ball step.
		var code = new CodeBuilder(at);
		code.Bytes([0x81, 0xFD], Outside).JumpNear(0x84, "outside")             // cmp ebp,443 ; je
			.Bytes([0x81, 0xFD], OtherOutside).JumpNear(0x85, "game")           // cmp ebp,688 ; jne
			.Mark("outside")
			.Bytes(0x8B, 0x44, 0x24, 0x78);                                     // mov eax,[esp+0x78]
		foreach (int ret in sites.Returns) code.Bytes([0x3D], ret).JumpNear(0x84, "shot");   // cmp eax,ret ; je
		code.JumpTo("game").Mark("shot");
		for (int i = 0; i < Inside.Length; i++)
		{
			int anim = Inside[i];
			code.Bytes(0xFF, 0x74, 0x24, 0x60)                                  // push speed
				.Bytes(0xFF, 0x74, 0x24, 0x54)                                  // push start frame
				.Bytes([0x68], anim).CallTo(sites.Step).Bytes(0x83, 0xC4, 0x0C) // ball step of the animation
				.Bytes(0x50)                                                    // push step
				.Bytes([0x68], 0x3F800000)                                      // push 1.0
				.Bytes(0xFF, 0x74, 0x24, 0x58)                                  // push start frame
				.Bytes([0x68], anim).CallTo(sites.Step).Bytes(0x83, 0xC4, 0x0C) // the same at speed 1
				.Bytes(0x50)                                                    // push it
				.Bytes(0xDB, 0x04, 0x24, 0xDA, 0x74, 0x24, 0x04, 0xD9, 0x1C, 0x24);   // fild [esp] ; fidiv [esp+4] ; fstp [esp]: speed ratio
			for (int n = 0; n < 9; n++) code.Bytes(0xFF, 0x74, 0x24, 0x2C);     // copy the check's arguments
			code.Bytes([0xC7, 0x44, 0x24, 0x04], anim)                          // mov [esp+4],anim
				.Bytes(0x8B, 0x44, 0x24, 0x28, 0x89, 0x44, 0x24, 0x10)          // ball step argument
				.Bytes(0x8B, 0x44, 0x24, 0x24, 0x89, 0x44, 0x24, 0x1C)          // speed ratio argument
				.CallTo(sites.CheckTarget).Bytes(0x83, 0xC4, 0x24)
				.Bytes(0x59, 0x5A)                                              // pop ecx (ratio) ; pop edx (step)
				.Bytes(0x85, 0xC0).JumpNear(0x84, "next" + i)                   // refused
				.Bytes([0xBD], anim)                                            // mov ebp,anim
				.Bytes(0x8B, 0xDA, 0x89, 0x54, 0x24, 0x74, 0x89, 0x4C, 0x24, 0x6C)   // ebx and the chooser's step and ratio
				.Bytes(0xC3)                                                    // ret (eax = accepted)
				.Mark("next" + i);
		}
		code.Bytes([0x81, 0xFD], Outside).JumpNear(0x85, "game")                // cmp ebp,443 ; jne
			.Bytes(0x31, 0xC0, 0xC3)                                            // xor eax,eax ; ret: 443 refused
			.Mark("game").JumpTo(sites.CheckTarget);
		return code.Build();
	}
}
