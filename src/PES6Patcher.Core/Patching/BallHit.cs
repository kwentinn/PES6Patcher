namespace PES6Patcher.Core.Patching;

/// <summary>
/// Ball in the face or in the groin: a player hit by a powerful ball falls; hit in the groin, he stays on the ground.
/// </summary>
/// <remarks>
/// When a fast, high ball meets a player, the game's touch function (ball_touch_player, 0x476A70 in the reference build) plays its own
/// "hit by the ball" reaction (state 16, animation 264 or 265) if the ball is above 160, its speed +0xFC is at least 0x4C00 + random(0x600)
/// and its height +0x10BC is low enough; the reaction then picks its animation by the player's speed (cmp [esi+0x1C],0xC00,
/// <see cref="BallHitSites.Hook"/>). That compare jumps to a cave. With the ball's previous-frame speed +0xFC of at least
/// <see cref="FallSpeed"/>:
/// - ball touched by the head or the neck (the face, <see cref="TouchBone"/>): the player falls as after a tackle (start_fall(player, 0, side), state 20), his
///   match stats word +0x80 (the knocks taken, which the game's own contact code feeds) gets FC / 1024 - 5, the contact record names him
///   with that force, and above 15 the game's injury roll (injury_roll, 0x47E6C0) decides, as the protected contact code does; when it
///   returns non-zero the game's follow-up (0x47E320, EAX = player) is called. He gets up after about 1.3 s, unless the game made the
///   injury a lasting one.
/// - ball touched by the pelvis or a hip (the groin): the same, with a contact force of 0, so the injury
///   roll keeps the injury at severity 1 at most, and the injury-pending cells (pending, id, team, slot) are set when the game did not:
///   at the end of the fall the game keeps him on the ground, injured (state 70, about 8 s, its own injured animations), while play goes
///   on (no stoppage: the game never stops play for an injury).
/// - ball touched by the chest or a shoulder (the torso): with a chance of torso %, the player falls (the same start_fall) with no knocks
///   and no injury roll, and gets up after about 1.3 s, as every hard ball on the body did before the fix of #114. On the chest, with
///   the breath option (#131), the ball also takes his breath: his sprint gauge goes to 0 and his out-of-breath flag is set, whether he
///   falls or not, so he cannot sprint until the gauge is back at the breath's resume level.
/// Otherwise the game's reaction is left as it is. The injuries themselves need the game's injuries setting.
/// Validated in game on 2026-12-11 (research/patches.json: ball-hit) with the sandbox of pes6r (balls fired at a player): 6 falls in 6
/// balls at the face (28000), 5 players on the ground for about 8.2 s in 6 balls at the groin, nothing at 15000.
/// </remarks>
internal static class BallHit
{
	/// <summary>The ball's previous-frame speed (+0xFC) from which a hit is a fall (the game's own reaction starts from 0x4C00 to 0x5200).</summary>
	public const int FallSpeed = 22000;

	/// <summary>The ball's byte naming the skeleton bone of its last contact with a body (written by the game's contact test before the
	/// reaction runs, copied to the touch bone byte that <see cref="Handball"/> reads).</summary>
	public const int TouchBone = 0x1484;

	/// <summary>Bones of the face (head, neck), of the groin (pelvis, right hip, left hip) and of the torso (chest, the two shoulders), from the
	/// game's 24 contact points (0xB8BEF4); any other bone (arms, legs) keeps the game's reaction (#114).</summary>
	public const byte HeadBone = 0x10, NeckBone = 0x0B, RightHipBone = 0x02, LeftHipBone = 0x03, ChestBone = 0x06, ShoulderBone = 0x09,
		OtherShoulderBone = 0x0A;

	/// <summary>Knocks taken = speed / 1024 - this; above <see cref="RollKnocks"/> the injury is rolled (the protected contact code's threshold).</summary>
	public const int KnockOffset = 5, RollKnocks = 15;

	/// <summary>The hook: cmp dword [esi+0x1C],0xC00, 7 bytes, replayed on the way back.</summary>
	public const int HookLength = 7;

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the hook that reaches it.
	/// <paramref name="torso"/> is the chance, in %, that a hard ball on the chest or a shoulder makes the player fall; <paramref name="breath"/>,
	/// when the breath option is on, lets a hard ball on the chest take his breath.</summary>
	public static void Plan(BallHitSites sites, int torso, BreathSites? breath, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (torso is < PatchOptions.MinBallHitTorso or > PatchOptions.MaxBallHitTorso) throw new ArgumentOutOfRangeException(nameof(torso), torso, null);
		int at = cave(Code(0, sites, torso, breath).Length);
		plan.Add((at, Code(at, sites, torso, breath)));
		plan.Add((sites.Hook, CodeBuilder.JumpPatch(sites.Hook, at, HookLength)));
	}

	internal static byte[] Code(int at, BallHitSites sites, int torso, BreathSites? breath)
	{
		var code = new CodeBuilder(at)
			.Bytes([0x8B, 0x0D], sites.Ball)                            // mov ecx,[ball]
			.Bytes(0x8B, 0x81, 0xFC, 0x00, 0x00, 0x00)                  // mov eax,[ecx+0xFC]   (its previous-frame speed)
			.Bytes([0x3D], FallSpeed)                                   // cmp eax,22000
			.JumpNear(0x8C, "game")                                     // jl .game
			.Bytes([0x0F, 0xB6, 0x91], TouchBone)                       // movzx edx,byte [ecx+0x1484]   (the bone that touched it)
			.Bytes(0x80, 0xFA, HeadBone)                                // cmp dl,0x10
			.Jump(0x74, "face")                                         // je .face
			.Bytes(0x80, 0xFA, NeckBone)                                // cmp dl,0xB
			.Jump(0x74, "face")                                         // je .face
			.Bytes(0x80, 0xFA, ChestBone)                               // cmp dl,6
			.JumpNear(0x84, "torso")                                    // je .torso
			.Bytes(0x80, 0xFA, ShoulderBone)                            // cmp dl,9
			.JumpNear(0x84, "torso")                                    // je .torso
			.Bytes(0x80, 0xFA, OtherShoulderBone)                       // cmp dl,0xA
			.JumpNear(0x84, "torso")                                    // je .torso
			.Bytes(0x84, 0xD2)                                          // test dl,dl   (the pelvis)
			.Jump(0x74, "groin")                                        // je .groin
			.Bytes(0x80, 0xFA, RightHipBone)                            // cmp dl,2
			.Jump(0x74, "groin")                                        // je .groin
			.Bytes(0x80, 0xFA, LeftHipBone)                             // cmp dl,3
			.JumpNear(0x85, "game")                                     // jne .game   (an arm, a leg...)
			.Mark("groin")
			.Bytes(0x6A, 0x01)                                          // push 1   (the groin)
			.Jump(0xEB, "fall")                                         // jmp .fall
			.Mark("face")
			.Bytes(0x6A, 0x00)                                          // push 0   (the face)
			.Mark("fall")
			.Bytes(0x50)                                                // push eax   (the speed)
			.Bytes(0x8B, 0x4E, 0x04)                                    // mov ecx,[esi+4]   (his animation)
			.Bytes(0x0F, 0xB6, 0x49, 0x2D)                              // movzx ecx,byte [ecx+0x2D]   (its side)
			.Bytes(0x51)                                                // push ecx
			.Bytes(0x6A, 0x00)                                          // push 0   (the tackle fall)
			.Bytes(0x56)                                                // push esi
			.CallTo(sites.StartFall)                                    // call start_fall
			.Bytes(0x83, 0xC4, 0x0C)                                    // add esp,12
			.Bytes(0x58)                                                // pop eax
			.Bytes(0xC1, 0xF8, 0x0A)                                    // sar eax,10
			.Bytes(0x83, 0xE8, KnockOffset)                             // sub eax,5   (the knocks)
			.Bytes(0x0F, 0xB6, 0x4E, 0x12)                              // movzx ecx,byte [esi+0x12]   (his team)
			.Bytes(0xC1, 0xE1, 0x05)                                    // shl ecx,5
			.Bytes(0x0F, 0xB6, 0x56, 0x11)                              // movzx edx,byte [esi+0x11]   (his slot)
			.Bytes(0x01, 0xD1)                                          // add ecx,edx
			.Bytes(0x69, 0xC9, 0x48, 0x03, 0x00, 0x00)                  // imul ecx,ecx,0x348   (his match stats)
			.Bytes([0x66, 0x01, 0x81], sites.Knocks)                    // add [ecx+knocks],ax
			.Bytes(0x8A, 0x16)                                          // mov dl,[esi]   (his id)
			.Bytes([0x88, 0x15], sites.ContactId + 1)                   // mov [contact id 1],dl
			.Bytes([0xC6, 0x05], sites.ContactId).Bytes(0x00)           // mov byte [contact id 0],0
			.Bytes(0x59)                                                // pop ecx   (groin or face)
			.Bytes(0x85, 0xC9)                                          // test ecx,ecx
			.Jump(0x75, "light")                                        // jnz .light
			.Bytes([0x66, 0xA3], sites.ContactForce + 2)                // mov [contact force 1],ax
			.Jump(0xEB, "roll")                                         // jmp .roll
			.Mark("light")
			.Bytes([0x66, 0xC7, 0x05], sites.ContactForce + 2).Bytes(0x00, 0x00) // mov word [contact force 1],0   (severity 1 at most)
			.Mark("roll")
			.Bytes(0x51)                                                // push ecx
			.Bytes(0x83, 0xF8, RollKnocks)                              // cmp eax,15
			.Jump(0x7E, "rolled")                                       // jle .rolled
			.Bytes(0x56)                                                // push esi
			.CallTo(sites.InjuryRoll)                                   // call injury_roll
			.Bytes(0x83, 0xC4, 0x04)                                    // add esp,4
			.Bytes(0x85, 0xC0)                                          // test eax,eax
			.Jump(0x74, "rolled")                                       // jz .rolled
			.Bytes(0x89, 0xF0)                                          // mov eax,esi
			.CallTo(sites.InjuryNext)                                   // call the injury's follow-up
			.Mark("rolled")
			.Bytes(0x59)                                                // pop ecx
			.Bytes(0x85, 0xC9)                                          // test ecx,ecx
			.Jump(0x74, "done")                                         // jz .done   (the face: the game decides)
			.Bytes([0x80, 0x3D], sites.Pending).Bytes(0x00)             // cmp byte [pending],0
			.Jump(0x75, "done")                                         // jne .done
			.Bytes([0xC6, 0x05], sites.Pending).Bytes(0x01)             // mov byte [pending],1
			.Bytes(0x8A, 0x06)                                          // mov al,[esi]
			.Bytes([0xA2], sites.Pending + 1)                           // mov [pending id],al
			.Bytes(0x8A, 0x46, 0x12)                                    // mov al,[esi+0x12]
			.Bytes([0xA2], sites.Pending + 2)                           // mov [pending team],al
			.Bytes(0x8A, 0x46, 0x11)                                    // mov al,[esi+0x11]
			.Bytes([0xA2], sites.Pending + 3)                           // mov [pending slot],al
			.Mark("done")
			.JumpTo(sites.After)                                        // jmp after the reaction
			.Mark("torso");
		if (breath != null)
			code.Bytes(0x80, 0xFA, ChestBone)                           // cmp dl,6
				.Jump(0x75, "chance")                                   // jne .chance   (a shoulder: the breath stays)
				.Bytes(0x0F, 0xB6, 0x4E, 0x12)                          // movzx ecx,byte [esi+0x12]   (his team)
				.Bytes(0xC1, 0xE1, 0x05)                                // shl ecx,5
				.Bytes(0x0F, 0xB6, 0x56, 0x11)                          // movzx edx,byte [esi+0x11]   (his slot)
				.Bytes(0x01, 0xD1)                                      // add ecx,edx
				.Bytes([0xC6, 0x81], breath.State).Bytes(0x01)          // mov byte [ecx+flags],1   (out of breath)
				.Bytes(0x69, 0xC9, 0x48, 0x03, 0x00, 0x00)              // imul ecx,ecx,0x348   (his match stats)
				.Bytes([0xC7, 0x81], breath.Stats + 0x78).Bytes(0x00, 0x00, 0x00, 0x00)   // mov dword [ecx+gauge],0
				.Mark("chance");
		return code
			.Bytes(0x6A, 0x64)                                          // push 100
			.CallTo(sites.Random)                                       // call random_below
			.Bytes(0x83, 0xC4, 0x04)                                    // add esp,4
			.Bytes([0x3D], torso)                                       // cmp eax,torso
			.JumpNear(0x8D, "game")                                     // jge .game   (no fall: the game's reaction)
			.Bytes(0x8B, 0x4E, 0x04)                                    // mov ecx,[esi+4]   (his animation)
			.Bytes(0x0F, 0xB6, 0x49, 0x2D)                              // movzx ecx,byte [ecx+0x2D]   (its side)
			.Bytes(0x51)                                                // push ecx
			.Bytes(0x6A, 0x00)                                          // push 0   (the tackle fall)
			.Bytes(0x56)                                                // push esi
			.CallTo(sites.StartFall)                                    // call start_fall
			.Bytes(0x83, 0xC4, 0x0C)                                    // add esp,12
			.JumpTo(sites.After)                                        // jmp after the reaction
			.Mark("game")
			.Bytes(0x81, 0x7E, 0x1C, 0x00, 0x0C, 0x00, 0x00)            // cmp dword [esi+0x1C],0xC00   (replayed)
			.JumpTo(sites.Hook + HookLength)                            // jmp back
			.Build();
	}
}
