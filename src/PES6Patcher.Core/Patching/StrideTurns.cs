namespace PES6Patcher.Core.Patching;

/// <summary>
/// Sharper turns with the ball: the carrier's dribbling stride turns 70 to 112 degrees the quick way.
/// </summary>
/// <remarks>
/// The stride function (0x4DCBB0 in the reference build) sends a turn of 70 degrees (0x32 of 256) and more between the carrier's facing and
/// the stick to a stricter fallback path, which makes no new stride while the facing is more than 0x27 off and then plays a turn anim:
/// those turns were the slow ones at the pad. The threshold goes to 112 degrees (0x50). Alone, that froze the carrier (his anim held at
/// frame 0: a new stride every frame), so the frame-10 gate that keeps a new stride from starting before frame 10 of the anim, which the
/// game applies to anims 0x3D, 0x3E and 0x41 and turns up to 0x30 only, now covers anims 0x3D-0x44 (index bytes 2 -> 0; 0x45 and 0x46
/// keep "no new stride") and, through a cave at the gate's start, turns of 0x32 to 0x4F as well. Under 0x32 the game's own rule is kept.
/// Validated at the pad on 2026-12-06 (research/patches.json: stride-turn-band3, #74): preferred blind ("plus vif, plus de joueur fige"),
/// then played with the close dribbling at 100 % (the default lowered for it: at 110 % the player trod on the ball in short turns).
/// </remarks>
internal static class StrideTurns
{
	/// <summary>The fallback path's threshold: turns from 112 degrees (0x50 of 256) take it, instead of 70 (0x32).</summary>
	public const byte Threshold = 0x50;

	/// <summary>The game's threshold, and the turn up to which its own gate keeps a new stride back (0x30, 67.5 degrees).</summary>
	public const byte GameThreshold = 0x32, GameGateTurn = 0x30;

	/// <summary>The index bytes of anims 0x3D-0x46: every anim to 0x44 through the gate (0), 0x45 and 0x46 still no new stride (1).</summary>
	public static readonly byte[] Indexes = [0, 0, 0, 0, 0, 0, 0, 0, 1, 1];

	public static void Plan(StrideTurnSites sites, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		int size = Code(0, sites).Length;
		int at = cave(size);
		plan.Add((at, Code(at, sites)));
		plan.Add((sites.Gate, CodeBuilder.JumpPatch(sites.Gate, at, 5)));
		plan.Add((sites.IndexTable, Indexes));
		plan.Add((sites.Threshold, [Threshold]));
	}

	private static byte[] Code(int at, StrideTurnSites sites) => new CodeBuilder(at)
		.Bytes(0xD9, 0x42, 0x38)                                // fld dword [edx+0x38]     ; the anim's frame (the replaced bytes)
		.Bytes([0xD8, 0x1D], sites.Ten)                         // fcomp dword [10.0]
		.Bytes(0xDF, 0xE0, 0xF6, 0xC4, 0x41)                    // fnstsw ax ; test ah,0x41
		.JumpNear(0x84, sites.Continue)                         // jz continue              ; past frame 10: as the game
		.Bytes(0x66, 0x83, 0x7C, 0x24, 0x28, GameThreshold)     // cmp word [esp+0x28],0x32 ; the turn
		.Jump(0x73, "wide")                                     // jae wide
		.Bytes(0x0F, 0xB7, 0x42, 0x30)                          // movzx eax,word [edx+0x30] ; the anim
		.Bytes(0x83, 0xF8, 0x3D).Jump(0x74, "game")             // cmp eax,0x3D ; je game
		.Bytes(0x83, 0xF8, 0x3E).Jump(0x74, "game")             // cmp eax,0x3E ; je game
		.Bytes(0x83, 0xF8, 0x41).JumpNear(0x85, sites.Continue) // cmp eax,0x41 ; jne continue ; the game's gate is for these three only
		.Mark("game")
		.Bytes(0x66, 0x83, 0x7C, 0x24, 0x28, GameGateTurn)      // cmp word [esp+0x28],0x30
		.JumpNear(0x86, sites.Exit)                             // jbe exit                 ; no new stride
		.JumpTo(sites.Continue)                                 // jmp continue
		.Mark("wide")
		.Bytes(0x66, 0x83, 0x7C, 0x24, 0x28, Threshold)         // cmp word [esp+0x28],0x50 ; 70 to 112 degrees
		.JumpNear(0x82, sites.Exit)                             // jb exit                  ; no new stride before frame 10
		.JumpTo(sites.Continue)                                 // jmp continue
		.Build();
}
