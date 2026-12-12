namespace PES6Patcher.Core.Patching;

/// <summary>
/// Handball: a touch of the ball with an elbow or a wrist is a foul anywhere on the pitch, a penalty in the player's own box (#107).
/// </summary>
/// <remarks>
/// After each touch of the ball the game records the skeleton bone that touched it (touch bone byte, 0xE/0xF elbows, 0x11/0x12 wrists) and
/// calls its handball check (handball_check, 0x52FCC0 in the reference build). The game's own rule only whistles an arm touch that sends the
/// ball into the goal from the last third, which never happens in a match. The check's entry jumps to a cave that replaces it:
/// - in running play only (restart state 0: a throw-in, a goal kick or a free kick is taken by hand or set up, never a handball);
/// - never for a player falling or injured on the ground (state 20 or 70, see <see cref="FallState"/>);
/// - an elbow or wrist touch by an outfield player is a handball anywhere, the ball carrier included;
/// - the keeper (slot +0x11 = 0) only outside his own box (the game's in_penalty_box with his camp +0x13 xor 1);
/// - the game's handball foul (handball_foul, 0x52E8C0, EAX = player) is called: type 1, placed where the player stands, fixed score 2 (no
///   direct card). Its random bias and its box cut, which turned that score into 0 and dropped the foul (and so the penalty), are jumped over,
///   so a defender's handball in his own box is a penalty.
/// Validated in game on 2026-12-11 (research/patches.json: handball-rules) in computer-vs-computer matches with the sandbox of pes6r (balls
/// fired at players at arm height): natural arm touches whistled with a free kick; no handball for the keeper in his box; 3 penalties out of
/// 5 handballs by defenders in their own box (the 2 others at or outside its line: free kicks); none at throw-ins.
/// </remarks>
internal static class Handball
{
	/// <summary>The hook at the check's entry: sub esp,8 ; jmp (the protection), 5 bytes overwritten; the check never runs after it.</summary>
	public const int HookLength = 5;

	/// <summary>The jump over the foul's random bias and box cut: test eax,eax ; jz ; mov dl,[edi+0x12], 5 bytes overwritten.</summary>
	public const int SkipLength = 5;

	/// <summary>Player states (+0x16) in which an arm touch is not whistled: falling (20) and injured on the ground (70). A penalty given
	/// against a player in them, as when <see cref="BallHit"/> knocks over the player the ball hit on the arm, crashed the game in its event
	/// track code (0x8D1EF0 in the reference build) a few seconds into the penalty (#113, 2 crashes in 2 on 2026-12-12).</summary>
	public const byte FallState = 20, InjuredState = 70;

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size), the hook that reaches it and the
	/// jump in the foul function.</summary>
	public static void Plan(HandballSites sites, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		int at = cave(Code(0, sites).Length);
		plan.Add((at, Code(at, sites)));
		plan.Add((sites.Check, CodeBuilder.JumpPatch(sites.Check, at, HookLength)));
		plan.Add((sites.Bias, CodeBuilder.JumpPatch(sites.Bias, sites.Scored, SkipLength)));
	}

	internal static byte[] Code(int at, HandballSites sites) => new CodeBuilder(at)
		.Bytes(0x56)                                                // push esi
		.Bytes(0x8B, 0x74, 0x24, 0x08)                              // mov esi,[esp+8]   (the player)
		.Bytes([0x80, 0x3D], sites.Restart).Bytes(0x00)             // cmp byte [restart state],0
		.JumpNear(0x85, "none")                                     // jne .none   (not in running play)
		.Bytes(0x8A, 0x46, 0x16)                                    // mov al,[esi+0x16]   (his state)
		.Bytes(0x3C, FallState).JumpNear(0x84, "none")              // cmp al,20 ; je .none   (falling: the ball knocked him over)
		.Bytes(0x3C, InjuredState).JumpNear(0x84, "none")           // cmp al,70 ; je .none   (injured on the ground)
		.Bytes([0x0F, 0xB6, 0x05], sites.Bone)                    // movzx eax,byte [touch bone]
		.Bytes(0x3C, 0x0E).JumpNear(0x84, "arm")                    // cmp al,0xE ; je .arm   (right elbow)
		.Bytes(0x3C, 0x0F).JumpNear(0x84, "arm")                    // cmp al,0xF ; je .arm   (left elbow)
		.Bytes(0x3C, 0x11).JumpNear(0x84, "arm")                    // cmp al,0x11 ; je .arm   (right wrist)
		.Bytes(0x3C, 0x12).JumpNear(0x84, "arm")                    // cmp al,0x12 ; je .arm   (left wrist)
		.JumpTo("none")                                             // jmp .none
		.Mark("arm")
		.Bytes(0x80, 0x7E, 0x11, 0x00)                              // cmp byte [esi+0x11],0   (the keeper's slot)
		.JumpNear(0x85, "foul")                                     // jne .foul   (an outfield player)
		.Bytes(0x0F, 0xB6, 0x46, 0x13)                              // movzx eax,byte [esi+0x13]   (his camp)
		.Bytes(0x83, 0xF0, 0x01)                                    // xor eax,1   (his own box)
		.Bytes(0x50)                                                // push eax
		.Bytes(0x56)                                                // push esi
		.CallTo(sites.InBox)                                        // call in_penalty_box
		.Bytes(0x83, 0xC4, 0x08)                                    // add esp,8
		.Bytes(0x85, 0xC0)                                          // test eax,eax
		.JumpNear(0x85, "none")                                     // jnz .none   (the keeper in his box)
		.Mark("foul")
		.Bytes(0x8B, 0xC6)                                          // mov eax,esi
		.CallTo(sites.Foul)                                         // call handball_foul
		.Bytes(0xB8, 0x01, 0x00, 0x00, 0x00)                        // mov eax,1
		.Bytes(0x5E)                                                // pop esi
		.Bytes(0xC3)                                                // ret
		.Mark("none")
		.Bytes(0x33, 0xC0)                                          // xor eax,eax
		.Bytes(0x5E)                                                // pop esi
		.Bytes(0xC3)                                                // ret
		.Build();
}
