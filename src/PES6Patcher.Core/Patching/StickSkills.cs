namespace PES6Patcher.Core.Patching;

/// <summary>
/// Step-overs and roulettes on the right stick (with the ball push): from the front of the carrier, a sweep to a side is a step-over,
/// a full turn a roulette; a flick to the front alone pushes the ball when the stick is let go.
/// </summary>
/// <remarks>
/// In the game, a quarter turn of the right stick is a roulette (anim 89) and R2 twice a step-over (anim 100), so a FIFA-like
/// "front to side" step-over gave roulettes. The ball push's pad cave (at the pad reader's entry, pad 1) now goes on to this cave before
/// the reader. When the ball push arms its stick push this frame with the stick within 45 degrees of the front of a human team's carrier
/// (his left stick's angle if pushed, else his facing +0x26), a gesture starts: the push waits, and the real right stick is hidden from the
/// game (its raw axes set to 0x80) and followed here (fpatan, the turn added up each frame). Let go after less than 79 degrees: the push is
/// armed again (a push on release). 79 to 203 degrees, then the stick stops (5 frames under 2.8 degrees) or is let go: R2 (raw button
/// word bit 0x200, 0 = pressed) is pressed for frames 1-4 and 9-12, the game's own step-over. 315 degrees: an arc of 135 degrees is fed to
/// the raw stick over 8 frames in the same direction, the game's own roulette. Then the stick stays hidden until let go, and 30 frames pass
/// before the next gesture.
/// Validated at the pad on 2026-12-06 (research/patches.json: stepover-rs): step-overs 4 of 4 to each side running and 5 standing, roulettes
/// 3 of 4 running and standing, no roulette from a sweep; none in sprint (R2 x2 hardly does it there either). There the carrier had to be
/// of team 0; here of a human team (the scores the shot hook learns).
/// </remarks>
internal static class StickSkills
{
	/// <summary>The state's size, at <see cref="StickSkillsSites.State"/>: +0 phase, +1 timer, +2 stall frames, +3 arc frame, +4 start angle (word),
	/// +6 cooldown, +8 x, +0xC y, +0x10 angle, +0x14 last angle, +0x18 turn, +0x1C arc start, +0x20 arc step, +0x24 K, +0x28 127.0, +0x2C 1/K, +0x30 scratch.</summary>
	public const int StateSize = 0x38;

	private const int Phase = 0, Timer = 1, Stall = 2, ArcFrame = 3, StartAngle = 4, Cooldown = 6, X = 8, Y = 0xC, Angle = 0x10, Last = 0x14,
		Turn = 0x18, ArcStart = 0x1C, ArcStep = 0x20, K = 0x24, Radius = 0x28, InverseK = 0x2C, Scratch = 0x30;

	/// <summary>A gesture starts with the stick within 45 degrees of the front (0x2000 of 0x10000).</summary>
	public const int Front = 0x2000;

	/// <summary>Step-over: 79 to 203 degrees turned. Roulette: 315 degrees.</summary>
	public const int StepOverMin = 0x3800, StepOverMax = 0x9000, FullTurn = 0xE000;

	/// <summary>The stick stops: under 2.8 degrees a frame (0x200) for 5 frames.</summary>
	public const int StallTurn = 0x200;
	public const byte StallFrames = 5;

	/// <summary>The stick is let go: |x| + |y| of its raw axes under 0x40.</summary>
	public const byte Release = 0x40;

	/// <summary>A flick held longer than this (frames) pushes nothing; frames between two gestures.</summary>
	public const byte HoldFrames = 40, CooldownFrames = 30;

	/// <summary>The roulette's arc: 8 frames of 0xC00 (16.9 degrees).</summary>
	public const int ArcStepSize = 0xC00;
	public const byte ArcFrames = 8;

	/// <summary>R2 down for frames 1-4 and 9-12, up for 5-8.</summary>
	public const byte FirstDownEnd = 4, UpEnd = 8, SecondDownEnd = 12;

	/// <summary>The state's constants, written at +0x24: K = 65536 / 2 pi (angle units a radian), the stick's radius 127, 1 / K.</summary>
	public static byte[] Constants()
	{
		const float k = (float)(65536 / (2 * Math.PI));
		return [.. BitConverter.GetBytes(k), .. BitConverter.GetBytes(127f), .. BitConverter.GetBytes(1 / k)];
	}

	/// <summary>
	/// The gesture cave, its constants, and the jump that sends the ball push's pad cave (at <paramref name="padCave"/>, <paramref name="padCaveSize"/>
	/// bytes, ending with its jump back to the reader) to it instead.
	/// </summary>
	public static void Plan(StickSkillsSites sites, int padCave, int padCaveSize, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		int at = cave(Code(0, sites).Length);
		plan.Add((at, Code(at, sites)));
		plan.Add((sites.State + K, Constants()));
		int padJump = padCave + padCaveSize - 5;
		plan.Add((padJump, CodeBuilder.JumpPatch(padJump, at, 5)));
	}

	public static byte[] Code(int at, StickSkillsSites sites)
	{
		var push = sites.Push;
		int s = sites.State, raw = push.PadBase;
		int frame = push.State + 4, armed = push.State + 0x10, armedFrame = push.State + 0x14, pushAngle = push.State + 0x1C;   // the ball push's state
		byte[] A(int address) => BitConverter.GetBytes(address);
		byte[] NoPush() => [0xC7, 0x05, .. A(armed), 0, 0, 0, 0];                       // mov [armed],0
		byte[] Set(int offset, byte value) => [0xC6, 0x05, .. A(s + offset), value];    // mov byte [state+offset],value
		byte[] Abs() => [0x99, 0x33, 0xC2, 0x2B, 0xC2];                                 // cdq ; xor eax,edx ; sub eax,edx
		return new CodeBuilder(at)
			.Bytes(0x60)                                                                // pushad
			.Bytes(0x85, 0xED).JumpNear(0x85, "out")                                    // test ebp,ebp ; jnz out      ; pad 1 only
			.Bytes([0x0F, 0xB6, 0x0D], s + Phase)                                       // movzx ecx,byte [phase]
			.Bytes(0x80, 0xF9, 1).JumpNear(0x84, "track")                               // cmp cl,1 ; je track
			.Bytes(0x80, 0xF9, 2).JumpNear(0x84, "inject")                              // cmp cl,2 ; je inject
			.Bytes(0x80, 0xF9, 3).JumpNear(0x84, "wait")                                // cmp cl,3 ; je wait
			.Bytes(0x80, 0xF9, 4).JumpNear(0x84, "arc")                                 // cmp cl,4 ; je arc
			// idle: a gesture starts when the ball push arms its stick push this frame, the stick to the front of a human team's carrier
			.Bytes([0x80, 0x3D, .. A(s + Cooldown), 0]).Jump(0x74, "idle")             // cmp byte [cooldown],0 ; je idle
			.Bytes([0xFE, 0x0D], s + Cooldown).JumpTo("out")                            // dec byte [cooldown] ; jmp out
			.Mark("idle")
			.Bytes([0x83, 0x3D, .. A(armed), 2]).JumpNear(0x85, "out")                 // cmp [armed],2 ; jne out      ; armed by the stick
			.Bytes([0xA1], frame).Bytes([0x3B, 0x05], armedFrame).JumpNear(0x85, "out") // mov eax,[frame] ; cmp eax,[armed frame] ; jne out   ; this frame
			.Bytes([0x0F, 0xB6, 0x05], sites.Carrier)                                   // movzx eax,byte [carrier]
			.Bytes(0x83, 0xF8, 0x40).JumpNear(0x83, "out")                              // cmp eax,0x40 ; jae out
			.Bytes([0x69, 0xC0], 0x240).Bytes([0x05], sites.Players)                    // imul eax,eax,0x240 ; add eax,players
			.Bytes(0x0F, 0xB6, 0x48, 0x12, 0x83, 0xE1, 0x01)                            // movzx ecx,byte [eax+0x12] ; and ecx,1   ; team
			.Bytes([0x80, 0xB9, .. A(sites.HumanScores), CodeCaves.HumanScore])         // cmp byte [ecx+scores],HumanScore
			.JumpNear(0x82, "out")                                                      // jb out       ; not a human team
			.Bytes(0x0F, 0xB7, 0x48, 0x26)                                              // movzx ecx,word [eax+0x26]   ; facing
			.Bytes([0x80, 0x3D, .. A(push.LeftStick + 2), 0]).Jump(0x74, "front")      // cmp byte [left amplitude],0 ; je front
			.Bytes([0x0F, 0xB7, 0x0D], push.LeftStick)                                  // movzx ecx,word [left angle]  ; or where he runs
			.Mark("front")
			.Bytes([0x0F, 0xB7, 0x15], push.RightStick)                                 // movzx edx,word [right angle]
			.Bytes(0x8B, 0xC2, 0x2B, 0xC1, 0x0F, 0xBF, 0xC0)                            // mov eax,edx ; sub eax,ecx ; movsx eax,ax
			.Bytes([0x3D], Front).JumpNear(0x8F, "out")                                 // cmp eax,0x2000 ; jg out
			.Bytes([0x3D], -Front).JumpNear(0x8C, "out")                                // cmp eax,-0x2000 ; jl out
			.Bytes([0x66, 0x89, 0x15], s + StartAngle)                                  // mov [start angle],dx   ; for the push
			.CallTo("read").CallTo("angle")                                             // the raw stick, hidden ; its angle
			.Bytes([0xA1], s + Angle).Bytes([0xA3], s + Last)                           // last angle = angle
			.Bytes([0xC7, 0x05, .. A(s + Turn), 0, 0, 0, 0])                           // turn = 0
			.Bytes(Set(Phase, 1)).Bytes(Set(Timer, 0)).Bytes(Set(Stall, 0))
			.Bytes(NoPush())                                                            // the push waits
			.JumpTo("out")
			// track: step-over, roulette or push
			.Mark("track")
			.Bytes(NoPush())
			.Bytes([0xFE, 0x05], s + Timer)                                             // inc byte [timer]
			.CallTo("read")
			.Bytes(0x83, 0xF8, Release).Jump(0x73, "moving")                            // cmp eax,0x40 ; jae moving
			.Bytes([0xA1], s + Turn).Bytes(Abs())                                       // let go: |turn|
			.Bytes([0x3D], StepOverMin).JumpNear(0x83, "stepOver")                      // cmp eax,79 deg ; jae stepOver
			.Bytes(Set(Phase, 0))                                                       // a flick
			.Bytes([0x80, 0x3D, .. A(s + Timer), HoldFrames]).JumpNear(0x87, "out")    // cmp byte [timer],40 ; ja out   ; held too long
			.Bytes([0x0F, 0xB7, 0x05], s + StartAngle).Bytes([0xA3], pushAngle)       // [push angle] = start angle
			.Bytes([0xC7, 0x05, .. A(armed), 2, 0, 0, 0])                              // mov [armed],2   ; the push, on release
			.Bytes([0xA1], frame).Bytes([0xA3], armedFrame)                             // [armed frame] = frame
			.JumpTo("out")
			.Mark("moving")
			.CallTo("angle")
			.Bytes([0xA1], s + Angle).Bytes(0x8B, 0xC8)                                 // mov eax,[angle] ; mov ecx,eax
			.Bytes([0x2B, 0x05], s + Last).Bytes(0x0F, 0xBF, 0xC0)                      // sub eax,[last angle] ; movsx eax,ax   ; this frame's turn
			.Bytes([0x89, 0x0D], s + Last).Bytes([0x01, 0x05], s + Turn)                // mov [last angle],ecx ; add [turn],eax
			.Bytes(Abs())
			.Bytes([0x3D], StallTurn).Jump(0x73, "turning")                             // cmp eax,2.8 deg ; jae turning
			.Bytes([0xFE, 0x05], s + Stall).Jump(0xEB, "check")                         // inc byte [stall] ; jmp check
			.Mark("turning")
			.Bytes(Set(Stall, 0))
			.Mark("check")
			.Bytes([0xA1], s + Turn).Bytes(0x8B, 0xC8).Bytes(Abs())                     // mov eax,[turn] ; mov ecx,eax ; |turn|
			.Bytes([0x3D], FullTurn).Jump(0x73, "roulette")                             // cmp eax,315 deg ; jae roulette
			.Bytes([0x3D], StepOverMin).JumpNear(0x82, "out")                           // cmp eax,79 deg ; jb out
			.Bytes([0x3D], StepOverMax).JumpNear(0x83, "out")                           // cmp eax,203 deg ; jae out
			.Bytes([0x80, 0x3D, .. A(s + Stall), StallFrames]).JumpNear(0x82, "out")   // cmp byte [stall],5 ; jb out   ; still turning
			.Mark("stepOver")
			.Bytes(Set(Phase, 2)).Bytes(Set(Timer, 0)).JumpTo("out")
			.Mark("roulette")
			.Bytes([0xB8], ArcStepSize).Bytes(0x85, 0xC9).Jump(0x79, "positive")        // mov eax,step ; test ecx,ecx ; jns positive
			.Bytes(0xF7, 0xD8)                                                          // neg eax       ; the turn's direction
			.Mark("positive")
			.Bytes([0xA3], s + ArcStep).Bytes(0xC1, 0xE0, 0x03)                         // mov [arc step],eax ; shl eax,3
			.Bytes([0x8B, 0x15], s + Angle).Bytes(0x2B, 0xD0)                           // mov edx,[angle] ; sub edx,eax
			.Bytes([0x89, 0x15], s + ArcStart)                                          // mov [arc start],edx   ; the arc ends at the stick
			.Bytes(Set(Phase, 4)).Bytes(Set(ArcFrame, 0)).JumpTo("out")
			// inject: R2 twice, the stick hidden
			.Mark("inject")
			.Bytes(NoPush())
			.CallTo("read")
			.Bytes([0xFE, 0x05], s + Timer).Bytes([0x0F, 0xB6, 0x05], s + Timer)        // inc byte [timer] ; movzx eax,byte [timer]
			.Bytes(0x3C, SecondDownEnd + 1).Jump(0x73, "injected")                      // cmp al,13 ; jae injected
			.Bytes(0x3C, FirstDownEnd).Jump(0x76, "down")                               // cmp al,4 ; jbe down
			.Bytes(0x3C, UpEnd + 1).Jump(0x73, "down")                                  // cmp al,9 ; jae down
			.Bytes([0x66, 0x81, 0x0D, .. A(raw), 0x00, 0x02]).JumpTo("out")            // or word [buttons],0x200 ; jmp out   ; R2 up
			.Mark("down")
			.Bytes([0x66, 0x81, 0x25, .. A(raw), 0xFF, 0xFD]).JumpTo("out")            // and word [buttons],~0x200 ; jmp out ; R2 down
			.Mark("injected")
			.Bytes([0x66, 0x81, 0x0D, .. A(raw), 0x00, 0x02])                          // or word [buttons],0x200
			.Bytes(Set(Phase, 3)).JumpTo("out")
			// arc: the roulette's quarter turn fed to the raw stick
			.Mark("arc")
			.Bytes([0xFE, 0x05], s + ArcFrame).Bytes([0x0F, 0xB6, 0x05], s + ArcFrame) // inc byte [arc frame] ; movzx eax,byte [arc frame]
			.Bytes(0x83, 0xF8, ArcFrames).Jump(0x77, "arcDone")                         // cmp eax,8 ; ja arcDone
			.Bytes([0x0F, 0xAF, 0x05], s + ArcStep).Bytes([0x03, 0x05], s + ArcStart)  // imul eax,[arc step] ; add eax,[arc start]
			.Bytes([0xA3], s + Scratch)
			.Bytes([0xDB, 0x05], s + Scratch).Bytes([0xD8, 0x0D], s + InverseK)         // fild [scratch] ; fmul [1/K]   ; radians
			.Bytes(0xD9, 0xFB)                                                          // fsincos
			.Bytes([0xD8, 0x0D], s + Radius).Bytes([0xDB, 0x1D], s + Scratch)           // fmul [127] ; fistp [scratch]   ; x
			.Bytes([0xA1], s + Scratch).Bytes([0x05], 0x80).Bytes([0xA2], raw + 2)      // mov eax,[scratch] ; add eax,0x80 ; mov [raw x],al
			.Bytes([0xD8, 0x0D], s + Radius).Bytes([0xDB, 0x1D], s + Scratch)           // fmul [127] ; fistp [scratch]   ; y
			.Bytes([0xA1], s + Scratch).Bytes([0x05], 0x80).Bytes([0xA2], raw + 3)      // mov eax,[scratch] ; add eax,0x80 ; mov [raw y],al
			.JumpTo("out")
			.Mark("arcDone")
			.Bytes(Set(Phase, 3))
			// wait: the stick hidden until let go
			.Mark("wait")
			.CallTo("read")
			.Bytes(0x83, 0xF8, Release).Jump(0x73, "out")                               // cmp eax,0x40 ; jae out
			.Bytes(Set(Phase, 0)).Bytes(Set(Cooldown, CooldownFrames))
			.Mark("out")
			.Bytes(0x61)                                                                // popad
			.JumpTo(push.PadEntry + 7)                                                  // the reader, after the bytes the ball push replays
			// read: x and y of the raw right stick, which is hidden from the game (0x80); eax = |x| + |y|
			.Mark("read")
			.Bytes([0x0F, 0xB6, 0x05], raw + 2).Bytes([0x2D], 0x80).Bytes([0xA3], s + X)   // movzx eax,byte [raw x] ; sub eax,0x80 ; mov [x],eax
			.Bytes([0x0F, 0xB6, 0x05], raw + 3).Bytes([0x2D], 0x80).Bytes([0xA3], s + Y)   // movzx eax,byte [raw y] ; sub eax,0x80 ; mov [y],eax
			.Bytes([0x66, 0xC7, 0x05, .. A(raw + 2), 0x80, 0x80])                         // mov word [raw x],0x8080
			.Bytes([0xA1], s + X).Bytes(Abs()).Bytes(0x8B, 0xC8)                          // mov eax,[x] ; |x| ; mov ecx,eax
			.Bytes([0xA1], s + Y).Bytes(Abs()).Bytes(0x03, 0xC1, 0xC3)                    // mov eax,[y] ; |y| ; add eax,ecx ; ret
			// angle: atan2(y, x) * K
			.Mark("angle")
			.Bytes([0xDB, 0x05], s + Y).Bytes([0xDB, 0x05], s + X).Bytes(0xD9, 0xF3)      // fild [y] ; fild [x] ; fpatan
			.Bytes([0xD8, 0x0D], s + K).Bytes([0xDB, 0x1D], s + Angle).Bytes(0xC3)       // fmul [K] ; fistp [angle] ; ret
			.Build();
	}
}
