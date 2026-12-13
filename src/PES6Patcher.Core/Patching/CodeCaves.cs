namespace PES6Patcher.Core.Patching;

/// <summary>A hook (<see cref="NameKey"/> = resource key of its name): original bytes at <see cref="Entry"/> replaced by a jump to code placed in a cave.</summary>
internal sealed record Hook(string NameKey, int Entry, byte[] EntryBytes, int Cave, byte[] CaveBytes);

/// <summary>
/// Code added to PES6.exe. Every address comes from <see cref="ExeLocator"/>, so the same code works
/// in builds where the game code lives elsewhere. See research/NOTES.md for how each fix was found.
/// </summary>
internal static class CodeCaves
{
	public const int ClipSize = 60, CursorSize = 19, FreeDirectionSize = 156, ForwardRunsSize = 25;

	/// <summary>Kick relay cave: dribble direction part, close dribbling part, replayed bytes and jump back.</summary>
	public const int RelayDirectionSize = 79, RelayCloseDribbleSize = 217, RelayStrengthKeySize = 13, RelayTailSize = 11, RelayStickScanSize = 48;

	/// <summary>Key that switches close dribbling on and off in game.</summary>
	public const byte CloseDribbleSwitchKey = 0x70;   // VK_F1

	public static int KickRelaySize(bool direction, bool closeDribble, bool strengthKey = false, bool stickScan = true, bool aiDribble = false) =>
		(aiDribble ? RelayAiTouchlineSize + RelayAiDribbleSize : 0) + (direction ? RelayDirectionSize : 0) + (closeDribble ? RelayCloseDribbleSize + (strengthKey ? RelayStrengthKeySize : 0) + (stickScan ? RelayStickScanSize : 0) : 0) + RelayTailSize;

	/// <summary>Size of the AI dribbling block at the head of the relay cave (see <see cref="KickRelay"/>).</summary>
	public const int RelayAiDribbleSize = 295;

	/// <summary>
	/// AI dribbling: how far (16-bit angle) a replacement direction may lie from the game's rounded one (22.5 degrees, half the
	/// rounding step) and the most the fallback moves it towards the player's target point (2.8 degrees: that point is not where
	/// the dribble goes, 11.25 degrees until 1.43 pulled the ball aside). Validated in game.
	/// </summary>
	public const int AiDribbleReach = 0x1000, AiDribbleNudge = 0x200;

	/// <summary>Size of the AI dribbling's touchline block, first in the relay cave (see <see cref="KickRelay"/>).</summary>
	public const int RelayAiTouchlineSize = 137;

	/// <summary>
	/// AI dribbling at the touchline: the touchline's z (34 m at 256 units a metre; the game caps a z at 0x2200), the band from it where the
	/// computer's touches are kept in (4 m) and how much the parallel direction is bent inwards (2.8 degrees). Validated in game.
	/// </summary>
	public const int Touchline = 0x2200, AiTouchlineBand = 0x400, AiTouchlineBend = 0x200;

	/// <summary>Close dribbling: touch speed x 14/16 while running, x 13/16 while sprinting (tuned in game).</summary>
	public const byte RunTouchSixteenths = 14, SprintTouchSixteenths = 13;

	/// <summary>
	/// The close dribbling reduction follows the player's dribble accuracy: none up to <see cref="MinAccuracy"/>
	/// (the game's own touches), full from <see cref="MaxAccuracy"/>, in proportion between.
	/// </summary>
	public const byte MinAccuracy = 65, MaxAccuracy = 95;

	/// <summary>
	/// Close dribbling leaves alone a touch that turns this much or more from the carrier's run +0x28 (0x2000 = 45 degrees): the
	/// shortened touches of a tight turn brought the ball back under his feet (#58). Validated at the pad on 2026-12-06
	/// (research/patches.json: close-dribble-turns): "le joueur ne marche plus sur le ballon".
	/// </summary>
	public const int CloseDribbleTurn = 0x2000;

	/// <summary>Acceleration gap: the shift count of "sar edx,2" (/10 with the multiply before it) becomes 1 (/5).</summary>
	public const byte AccelerationGapShift = 1;

	/// <summary>
	/// Quicker strides with the ball: the frames to wait since the last touch before the next dribbling stride (which reads the
	/// stick) go from 17 - stat / 10 to 23 - stat / 5: the "sar edx,2" becomes 1 and the 17 becomes 23. Same for every player
	/// (the stat is the one the game reads there). Tried live as <c>agility-window</c>: the ball carrier touches the ball and
	/// changes direction more often.
	/// </summary>
	public const byte StrideWindowShift = 1, StrideWindowBase = 23;

	/// <summary>F10 changes the close dribbling strength by 25 %.</summary>
	public const byte CloseDribbleStrengthKey = 0x79;   // VK_F10
	public const int CloseDribbleStrengthStep = 25;

	public static TestKey CloseDribbleStrengthTestKey(int percent, int texts, int stride) =>
		new(CloseDribbleStrengthKey, CloseDribbleStrengthState, percent, PatchOptions.MinCloseDribbleStrength, PatchOptions.MaxCloseDribbleStrength,
			texts, stride, CloseDribbleStrengthStep);

	/// <summary>
	/// clip(x0, y0, x1, y1) converts the 2D clip rectangle to pixels with x * screenWidth / 512.
	/// The cave rescales x0 and x1 by 512 / (2 * half), then replays the 10 replaced bytes
	/// (push ecx/ebx/ebp/esi/edi ; call screenWidth).
	/// </summary>
	public static Hook Clip(int half, int cave, int entry, int screenWidthGetter)
	{
		var code = new CodeBuilder(cave)
			.Bytes(0x50, 0x52, 0x51)                            // push eax ; push edx ; push ecx
			.Bytes(0x8B, 0x44, 0x24, 0x10)                      // mov eax,[esp+0x10]   ; x0
			.Bytes(0x69, 0xC0, 0x00, 0x02, 0x00, 0x00)          // imul eax,eax,512
			.Bytes(0x99)                                        // cdq
			.Bytes([0xB9], 2 * half)                            // mov ecx,2*half
			.Bytes(0xF7, 0xF9)                                  // idiv ecx
			.Bytes(0x89, 0x44, 0x24, 0x10)                      // mov [esp+0x10],eax
			.Bytes(0x8B, 0x44, 0x24, 0x18)                      // mov eax,[esp+0x18]   ; x1
			.Bytes(0x69, 0xC0, 0x00, 0x02, 0x00, 0x00)          // imul eax,eax,512
			.Bytes(0x99)                                        // cdq
			.Bytes(0xF7, 0xF9)                                  // idiv ecx
			.Bytes(0x89, 0x44, 0x24, 0x18)                      // mov [esp+0x18],eax
			.Bytes(0x59, 0x5A, 0x58)                            // pop ecx ; pop edx ; pop eax
			.Bytes(0x51, 0x53, 0x55, 0x56, 0x57)                // original: push ecx/ebx/ebp/esi/edi
			.CallTo(screenWidthGetter)                          // original: call screenWidth
			.Build();
		code = [.. code, .. CodeBuilder.JumpPatch(cave + code.Length, entry + 10, 5)];
		return new Hook("Hook.Clip", entry, CodeBuilder.JumpPatch(entry, cave, 10), cave, code);
	}

	/// <summary>
	/// The 3D -> 2D layer projection gets an x scale of viewportWidth (512) / aspect from
	/// "fild [esp+0x4C] ; fmul [esp+0x40]". The cave replays them, then multiplies by
	/// (2 * half) / 512, stored at <paramref name="scaleAddress"/>.
	/// </summary>
	public static Hook Cursor(int cave, int entry, int scaleAddress)
	{
		var code = new CodeBuilder(cave)
			.Bytes(0xDB, 0x44, 0x24, 0x4C, 0xD8, 0x4C, 0x24, 0x40)   // original: fild [esp+0x4C] ; fmul [esp+0x40]
			.Bytes([0xD8, 0x0D], scaleAddress)                       // fmul dword [scale]
			.Build();
		code = [.. code, .. CodeBuilder.JumpPatch(cave + code.Length, entry + 8, 5)];
		return new Hook("Hook.Cursor", entry, CodeBuilder.JumpPatch(entry, cave, 8), cave, code);
	}

	/// <summary>
	/// Forwards as runners: the runner picker leaves at once for roles 24 and over, so a forward never made the run beyond the
	/// last line (mode 0x0F, one runner a side). The jump on those roles goes to a cave that takes a candidate of role 24 to 64
	/// as the runner (the code that stores his id in the side's slot). The jump was conditional (role above 23): the cave tests that
	/// itself and gives roles 1 to 23 back to the code after the jump, so the defenders keep the game's rules for the run.
	/// </summary>
	public static Hook ForwardRuns(int cave, ForwardRunsSites sites)
	{
		var code = new CodeBuilder(cave)
			.Bytes(0x83, 0xF8, 0x16)        // cmp eax,0x16      ; role - 1 (the goalkeeper's 0 wraps to a huge value: not below)
			.Jump(0x76, "resume")           // jbe resume        ; roles 1 to 23 keep the game's own rules (attack level, stats, draws)
			.Bytes(0x83, 0xF8, 0x40)        // cmp eax,0x40
			.Jump(0x73, "skip")             // jae skip
			.JumpTo(sites.Accept)           // jmp accept        ; the forward runs
			.Mark("skip")
			.JumpTo(sites.Skip)             // jmp the old target
			.Mark("resume")
			.JumpTo(sites.Resume)           // jmp the code after the replaced ja
			.Build();
		return new Hook("Hook.ForwardRuns", sites.Test, CodeBuilder.JumpPatch(sites.Test, cave, 6), cave, code);
	}

	/// <summary>The ball push's state (<see cref="BallPushSites.State"/>): byte +0 R1 was down, dword +4 frame, +8 frame of the last R1 tap, +0xC taps, +0x10 armed (1 = R1 x3, 2 = right stick), +0x14 frame armed, byte +0x18 stick was down, dword +0x1C stick angle.</summary>
	private const int PushR1Down = 0, PushFrame = 4, PushLastTap = 8, PushTaps = 0xC, PushArmed = 0x10, PushArmedFrame = 0x14, PushStickDown = 0x18, PushStickAngle = 0x1C;

	/// <summary>Frames (60 a second): three R1 taps within 36 of each other arm the push, which lasts 90; the right stick counts as pushed from 7 of 8.</summary>
	private const byte PushTapWindow = 36, PushArmedFrames = 90, PushStickAmplitude = 7;

	/// <summary>Right stick push: the touch goes at most 20 degrees (0x0E39 of 0x10000) from the direction the player runs.</summary>
	private const int PushMaxTurn = 0x0E39;

	/// <summary>
	/// Ball push, pad half: at the entry of the pad reader (it replays the 7 bytes it replaces), for pad 0 only, once a frame, it counts the
	/// taps of R1 (button word 0x0800, 0 = pressed) and watches the right stick (the game's own table: amplitude 7 or more): three taps
	/// within <see cref="PushTapWindow"/> frames arm the push (1), the stick pushed to the edge arms it too (2, with the stick's angle);
	/// the push is dropped after <see cref="PushArmedFrames"/> frames. <see cref="BallPushTouch"/> uses it.
	/// </summary>
	public static Hook BallPushPad(int cave, BallPushSites sites)
	{
		int s = sites.State;
		var code = new CodeBuilder(cave)
			.Bytes(0x51, 0x53, 0x55, 0x8B, 0x6C, 0x24, 0x10)       // push ecx ; push ebx ; push ebp ; mov ebp,[esp+0x10]   ; the replaced bytes
			.Bytes(0x50, 0x52)                                      // push eax ; push edx
			.Bytes(0x85, 0xED).JumpNear(0x85, "done")               // test ebp,ebp ; jnz done   ; pad 0 only
			.Bytes([0xFF, 0x05], s + PushFrame)                     // inc [frame]
			.Bytes([0x0F, 0xB7, 0x05], sites.PadBase)               // movzx eax,word [buttons]
			.Bytes(0x25, 0x00, 0x08, 0x00, 0x00)                    // and eax,0x800
			.Bytes(0x0F, 0x94, 0xC2)                                // sete dl           ; 1 = R1 pressed
			.Bytes([0x0F, 0xB6, 0x05], s + PushR1Down)              // movzx eax,byte [R1 was down]
			.Bytes([0x88, 0x15], s + PushR1Down)                    // mov [R1 was down],dl
			.Bytes(0x84, 0xC0).Jump(0x75, "tapsDone")               // test al,al ; jnz tapsDone   ; held, not a new tap
			.Bytes(0x84, 0xD2).Jump(0x74, "tapsDone")               // test dl,dl ; jz tapsDone
			.Bytes([0xA1], s + PushFrame)                           // mov eax,[frame]
			.Bytes([0x8B, 0x15], s + PushLastTap)                   // mov edx,[last tap]
			.Bytes([0xA3], s + PushLastTap)                         // mov [last tap],eax
			.Bytes(0x2B, 0xC2)                                      // sub eax,edx
			.Bytes(0x83, 0xF8, PushTapWindow).Jump(0x76, "keep")    // cmp eax,36 ; jbe keep
			.Bytes([0xC7, 0x05], s + PushTaps).Bytes(0, 0, 0, 0)    // mov [taps],0      ; too late: start again
			.Mark("keep")
			.Bytes([0xFF, 0x05], s + PushTaps)                      // inc [taps]
			.Bytes([0x83, 0x3D], s + PushTaps).Bytes(3)             // cmp [taps],3
			.Jump(0x72, "tapsDone")                                 // jb tapsDone
			.Bytes([0xC7, 0x05], s + PushTaps).Bytes(0, 0, 0, 0)    // mov [taps],0
			.Bytes([0xC7, 0x05], s + PushArmed).Bytes(1, 0, 0, 0)   // mov [armed],1
			.Bytes([0xA1], s + PushFrame)                           // mov eax,[frame]
			.Bytes([0xA3], s + PushArmedFrame)                      // mov [armed frame],eax
			.Mark("tapsDone")
			.Bytes([0x0F, 0xB6, 0x05], sites.RightStick + 2)        // movzx eax,byte [right stick amplitude]
			.Bytes(0x83, 0xF8, PushStickAmplitude)                  // cmp eax,7
			.Bytes(0x0F, 0x93, 0xC2)                                // setae dl          ; 1 = pushed to the edge
			.Bytes([0x0F, 0xB6, 0x05], s + PushStickDown)           // movzx eax,byte [stick was down]
			.Bytes([0x88, 0x15], s + PushStickDown)                 // mov [stick was down],dl
			.Bytes(0x84, 0xC0).Jump(0x75, "stickDone")              // test al,al ; jnz stickDone
			.Bytes(0x84, 0xD2).Jump(0x74, "stickDone")              // test dl,dl ; jz stickDone
			.Bytes([0x0F, 0xB7, 0x05], sites.RightStick)            // movzx eax,word [right stick angle]
			.Bytes([0xA3], s + PushStickAngle)                      // mov [stick angle],eax
			.Bytes([0xC7, 0x05], s + PushArmed).Bytes(2, 0, 0, 0)   // mov [armed],2
			.Bytes([0xA1], s + PushFrame)                           // mov eax,[frame]
			.Bytes([0xA3], s + PushArmedFrame)                      // mov [armed frame],eax
			.Mark("stickDone")
			.Bytes([0x83, 0x3D], s + PushArmed).Bytes(0)            // cmp [armed],0
			.Jump(0x74, "done")                                     // je done
			.Bytes([0xA1], s + PushFrame)                           // mov eax,[frame]
			.Bytes([0x2B, 0x05], s + PushArmedFrame)                // sub eax,[armed frame]
			.Bytes(0x83, 0xF8, PushArmedFrames).Jump(0x76, "done") // cmp eax,90 ; jbe done
			.Bytes([0xC7, 0x05], s + PushArmed).Bytes(0, 0, 0, 0)   // mov [armed],0     ; too old
			.Mark("done")
			.Bytes(0x5A, 0x58)                                      // pop edx ; pop eax
			.JumpTo(sites.PadEntry + 7)                             // back after the replaced bytes
			.Build();
		return new Hook("Hook.BallPush", sites.PadEntry, CodeBuilder.JumpPatch(sites.PadEntry, cave, 7), cave, code);
	}

	/// <summary>
	/// Ball push, touch half: the dribble relay's call of the kick function (touch: player, direction, speed, height, flag) goes through
	/// this cave. When the push is armed and the touch is a human team's (the score learnt at the kick function's entry), the speed is
	/// raised by a quarter (R1 x3) or a half (right stick, only while the player runs: state 2, or 25 after R1); with the stick, the
	/// direction becomes the stick's, at most 20 degrees from the direction the player runs (his left stick if pushed, else his
	/// orientation +0x26), and the player himself is left alone. One touch only. The kick function is then jumped to, so it returns to the relay.
	/// </summary>
	public static Hook BallPushTouch(int cave, BallPushSites sites, ShotSites humans)
	{
		int s = sites.State;
		var code = new CodeBuilder(cave)
			.Bytes([0x83, 0x3D], s + PushArmed).Bytes(0)            // cmp [armed],0
			.JumpNear(0x84, "go")                                   // je go
			.Bytes(0x8B, 0x44, 0x24, 0x04)                          // mov eax,[esp+4]   ; player
			.Bytes(0x0F, 0xB6, 0x48, 0x12, 0x83, 0xE1, 0x01)        // movzx ecx,byte [eax+0x12] ; and ecx,1 ; team
			.Bytes([0x80, 0xB9, .. BitConverter.GetBytes(humans.HumanScores), HumanScore])   // cmp byte [ecx+scores],HumanScore
			.JumpNear(0x82, "go")                                   // jb go             ; not a human team
			.Bytes(0xB1, 0x02)                                      // mov cl,2          ; speed + speed / 4
			.Bytes([0x83, 0x3D], s + PushArmed).Bytes(2)            // cmp [armed],2
			.Jump(0x75, "speed")                                    // jne speed
			.Bytes(0x0F, 0xB6, 0x50, 0x16)                          // movzx edx,byte [eax+0x16]   ; state
			.Bytes(0x83, 0xFA, 0x02).Jump(0x74, "running")          // cmp edx,2 ; je running      ; run or sprint
			.Bytes(0x83, 0xFA, 0x19).JumpNear(0x85, "go")           // cmp edx,25 ; jne go         ; the touch after R1
			.Mark("running")
			.Bytes(0x0F, 0xB7, 0x48, 0x26)                          // movzx ecx,word [eax+0x26]   ; orientation
			.Bytes([0x80, 0x3D], sites.LeftStick + 2).Bytes(0)      // cmp byte [left stick amplitude],0
			.Jump(0x74, "haveRef")                                  // je haveRef
			.Bytes([0x0F, 0xB7, 0x0D], sites.LeftStick)             // movzx ecx,word [left stick angle]
			.Mark("haveRef")
			.Bytes([0x8B, 0x15], s + PushStickAngle)                // mov edx,[stick angle]
			.Bytes(0x2B, 0xD1)                                      // sub edx,ecx
			.Bytes(0x0F, 0xBF, 0xD2)                                // movsx edx,dx      ; the turn from the running direction
			.Bytes([0x81, 0xFA], PushMaxTurn).Jump(0x7E, "low")     // cmp edx,max ; jle low
			.Bytes([0xBA], PushMaxTurn)                             // mov edx,max
			.Mark("low")
			.Bytes([0x81, 0xFA], -PushMaxTurn).Jump(0x7D, "high")   // cmp edx,-max ; jge high
			.Bytes([0xBA], -PushMaxTurn)                            // mov edx,-max
			.Mark("high")
			.Bytes(0x03, 0xD1)                                      // add edx,ecx
			.Bytes(0x0F, 0xB7, 0xD2)                                // movzx edx,dx
			.Bytes(0x89, 0x54, 0x24, 0x08)                          // mov [esp+8],edx   ; the touch's direction
			.Bytes(0xB1, 0x01)                                      // mov cl,1          ; speed + speed / 2
			.Mark("speed")
			.Bytes(0x8B, 0x44, 0x24, 0x0C)                          // mov eax,[esp+0xC] ; speed
			.Bytes(0x8B, 0xD0, 0xD3, 0xFA, 0x03, 0xC2)              // mov edx,eax ; sar edx,cl ; add eax,edx
			.Bytes(0x89, 0x44, 0x24, 0x0C)                          // mov [esp+0xC],eax
			.Bytes([0xC7, 0x05], s + PushArmed).Bytes(0, 0, 0, 0)   // mov [armed],0     ; one touch
			.Mark("go")
			.JumpTo(sites.KickEntry)                                // the kick function returns to the relay
			.Build();
		return new Hook("Hook.BallPush", sites.RelayCall, CodeBuilder.CallPatch(sites.RelayCall, cave, 5), cave, code);
	}

	/// <summary>
	/// The direction function turns the 8-way direction bits into a heading (its body is virtualised
	/// by the exe protection). The cave calls its original body (copied as is), then - only when the
	/// bits are the current human input and match a pad's analog stick - adds the offset between that
	/// stick's precise angle (stickTable + pad * 4) and the centre of its 45-degree sector.
	/// </summary>
	public static Hook FreeDirection(int cave, DirectionSites sites)
	{
		var code = new CodeBuilder(cave)
			.Bytes(0x8B, 0x44, 0x24, 0x04)                      // mov eax,[esp+4]       ; bits argument
			.Bytes(0x50)                                        // push eax
			.CallTo("stub")                                     // call original body
			.Bytes(0x83, 0xC4, 0x04)                            // add esp,4
			.Bytes(0x53, 0x51, 0x52, 0x56, 0x57)                // push ebx/ecx/edx/esi/edi
			.Bytes(0x8B, 0xD8)                                  // mov ebx,eax           ; original heading
			.Bytes(0x0F, 0xB6, 0x4C, 0x24, 0x18)                // movzx ecx,byte [esp+0x18]
			.Bytes([0x81, 0xE1], 0xF0)                          // and ecx,0xF0
			.Jump(0x74, "done")                                 // jz done
			.Bytes([0x0F, 0xB6, 0x15], sites.DirectionBits)     // movzx edx,byte [human input bits]
			.Bytes([0x81, 0xE2], 0xF0)                          // and edx,0xF0
			.Bytes(0x3B, 0xCA)                                  // cmp ecx,edx
			.Jump(0x75, "done")                                 // jne done
			.Bytes(0x33, 0xF6)                                  // xor esi,esi           ; pad index
			.Mark("loop")
			.Bytes([.. new byte[] { 0x80, 0x3C, 0xB5 }, .. BitConverter.GetBytes(sites.StickTable + 2), 0x00])   // cmp byte [esi*4+magnitude],0
			.Jump(0x74, "next")                                 // je next
			.Bytes([0x0F, 0xB6, 0x14, 0xB5], sites.StickTable + 3)   // movzx edx,byte [esi*4+bits]
			.Bytes(0x51, 0x52)                                  // push ecx ; push edx
			.CallTo(sites.RotateBits)                           // call rotate (attacking side)
			.Bytes(0x83, 0xC4, 0x04, 0x59)                      // add esp,4 ; pop ecx
			.Bytes(0x0F, 0xB6, 0xC0)                            // movzx eax,al
			.Bytes([0x25], 0xF0)                                // and eax,0xF0
			.Bytes(0x3B, 0xC1)                                  // cmp eax,ecx
			.Jump(0x74, "found")                                // je found
			.Mark("next")
			.Bytes(0x46, 0x83, 0xFE, 0x08)                      // inc esi ; cmp esi,8
			.Jump(0x7C, "loop")                                 // jl loop
			.Jump(0xEB, "done")                                 // jmp done
			.Mark("found")
			.Bytes([0x0F, 0xB7, 0x04, 0xB5], sites.StickTable)  // movzx eax,word [esi*4+angle]
			.Bytes(0x8B, 0xD0)                                  // mov edx,eax
			.Bytes([0x81, 0xC2], 0x1000)                        // add edx,0x1000
			.Bytes([0x81, 0xE2], 0xE000)                        // and edx,0xE000
			.Bytes(0x2B, 0xC2)                                  // sub eax,edx           ; offset in sector
			.Bytes(0x90, 0x90)                                  // (room for "neg eax" if conventions differ)
			.Bytes(0x03, 0xD8)                                  // add ebx,eax
			.Mark("done")
			.Bytes(0x8B, 0xC3)                                  // mov eax,ebx
			.Bytes(0x5F, 0x5E, 0x5A, 0x59, 0x5B)                // pop edi/esi/edx/ecx/ebx
			.Bytes(0xC3)                                        // ret
			.Mark("stub")
			.Bytes(sites.OriginalBody)                          // original body, ends with jmp [virtualised body]
			.Build();
		return new Hook("Hook.FreeDirection", sites.Entry, CodeBuilder.JumpPatch(sites.Entry, cave, 7), cave, code);
	}

	/// <summary>
	/// relay(player, direction, speed, height) kicks the ball. While dribbling, the player runs after the
	/// ball and can only change direction at the next touch. The cave, depending on the options:
	/// <list type="bullet">
	/// <item>AI dribbling, at the touchline (first; a fix of the AI dribbling, #100): near a touchline, the computer's carrier dribbles
	/// over it (5 to 8 times per 10 minutes, measured computer vs computer). For a player in state 2, 0x13 or 0x19 whom no pad controls and who stands within
	/// <see cref="AiTouchlineBand"/> of a touchline (|z| of +0xE8), a touch that leaves outwards or exactly along the line becomes
	/// parallel to it, bent <see cref="AiTouchlineBend"/> inwards, on the side (0 or 0x8000) nearest to it. Angles follow
	/// atan2(-dz, dx): towards +z is 0x8000 to 0xFFFF. Exactly parallel touches are bent too because they are multiples of 45
	/// degrees, which the 8 directions block after this one turns to the carrier's run, often a few degrees outwards; the bent
	/// direction is not such a multiple, so that block leaves it. Validated in game on 2026-12-07 (research/patches.json:
	/// ai-touchline2): dribbles over the touchline 17 -> 3 in 4 matches computer vs computer, ball losses unchanged.</item>
	/// <item>AI dribbling, the 8 directions: the computer's dribble touches leave exactly on a multiple of 45 degrees (62 % of its touches,
	/// all of its two main running touches: measured on 2026-12-02), so its players dribble in 8 directions. For a player in state
	/// +0x16 = 2, 0x13 or 0x19 (running, slow dribble, sprint) whom no pad controls (<see cref="DribbleSites.PadPlayers"/>) and whose
	/// direction is such a multiple, the direction moves half way to his run +0x28, or else becomes the first of the angle to his
	/// target point +0x6C/+0x70 and his aim +0x2C, each taken when it is not itself a multiple and lies within <see cref="AiDribbleReach"/>;
	/// when none does, it is moved towards the target point by at most <see cref="AiDribbleNudge"/>. Validated in game on 2026-12-02
	/// (research/patches.json: ai-touch360b): the carrier's run on the 45 degree grid went from 44 to 10 % (slow dribble) and 80 to 3 %
	/// (sprint), with no change in how long the computer keeps the ball. Until 1.43 the run was taken whole (the winner of 18 touches
	/// in 34): the ball kept the carrier's line, his run followed it, and he never turned (forum, 2026-12-08). Half way, the turn
	/// comes over a few touches (research/patches.json: ai-dribble-half, 2026-12-08, 2 x 8 matches computer vs computer, arms swapped):
	/// ball within 5 degrees of his aim 38 -> 65 % of the time, as without the block (67 %), ball losses unchanged (80.8 and 81.4 per 10 minutes).</item>
	/// <item>direction (with the free direction): the most frequent dribble touch takes the stick angle
	/// rounded to 22.5 degrees (by virtualised code). For the pad whose rounded angle is that direction
	/// (or its opposite: attacking side), the cave adds back what the rounding removed. The AI's touches
	/// match no pad, so they are left alone.</item>
	/// <item>close dribbling: for the dribble touches, scales the speed argument down (shorter touches), by
	/// <paramref name="strength"/> % of the reduction (or the F10 value read at <paramref name="strengthState"/>, when not 0). A touch that turns <see cref="CloseDribbleTurn"/> or more from the player's run is left as the game's.</item>
	/// </list>
	/// Then it replays the 6 replaced bytes (mov ecx,[esp+0xC] ; mov eax,ecx). Passes and shots are left alone.
	/// </summary>
	public static Hook KickRelay(int cave, DribbleSites sites, DirectionSites? direction, bool closeDribble, int switchSetUp = 0,
		int strength = 100, int strengthState = 0, bool aiDribble = false)
	{
		int state = sites.SwitchState;
		byte[] StateByte(byte op, int offset, byte value) =>   // op byte [state+offset],value
			[0x80, op, .. BitConverter.GetBytes(state + offset), value];
		byte[] MovDx(int angle) => [0x66, 0xBA, (byte)angle, (byte)(angle >> 8)];   // mov dx,angle
		var code = new CodeBuilder(cave);
		if (aiDribble)   // first the touchline block, then the 8 directions one
			code.Bytes(0x8B, 0x44, 0x24, 0x04)                      // mov eax,[esp+4]      ; player
				.Bytes(0x8A, 0x48, 0x16)                            // mov cl,[eax+0x16]    ; state
				.Bytes(0x80, 0xF9, 0x02).Jump(0x74, "tlState")      // cmp cl,2 ; je        ; running
				.Bytes(0x80, 0xF9, 0x13).Jump(0x74, "tlState")      // cmp cl,0x13 ; je     ; slow dribble
				.Bytes(0x80, 0xF9, 0x19).Jump(0x75, "tlDone")       // cmp cl,0x19 ; jne    ; sprint
				.Mark("tlState")
				.Bytes(0x8A, 0x10)                                  // mov dl,[eax]         ; player id
				.Bytes([0xB9], sites.PadPlayers)                    // mov ecx,pad players
				.Mark("tlPad")
				.Bytes(0x3A, 0x11).Jump(0x74, "tlDone")             // cmp dl,[ecx] ; je tlDone   ; a pad controls him
				.Bytes(0x83, 0xC1, 0x28)                            // add ecx,0x28
				.Bytes([0x81, 0xF9], sites.PadPlayersEnd)           // cmp ecx,end
				.Jump(0x7C, "tlPad")                                // jl tlPad
				.Bytes(0x51)                                        // push ecx
				.Bytes([0xD9, 0x80], 0xE8)                          // fld dword [eax+0xE8] ; his z
				.Bytes(0xDB, 0x1C, 0x24)                            // fistp dword [esp]
				.Bytes(0x59)                                        // pop ecx              ; z, rounded
				.Bytes(0x0F, 0xBF, 0x54, 0x24, 0x08)                // movsx edx,word [esp+8]   ; the touch's direction
				.Bytes([0x81, 0xF9], Touchline - AiTouchlineBand).Jump(0x7F, "tlPlus")    // cmp ecx,band ; jg tlPlus
				.Bytes([0x81, 0xF9], AiTouchlineBand - Touchline).Jump(0x7C, "tlMinus")   // cmp ecx,-band ; jl tlMinus
				.Jump(0xEB, "tlDone")                               // jmp tlDone
				.Mark("tlPlus")                                     // line at +z: outwards is 0x8000..0xFFFF
				.Bytes(0x85, 0xD2).Jump(0x7F, "tlDone")             // test edx,edx ; jg tlDone   ; inwards
				.Bytes([0x81, 0xFA], -0x4000).Jump(0x7C, "tlPlusBack")    // cmp edx,-0x4000 ; jl   ; nearer 0x8000
				.Bytes(MovDx(AiTouchlineBend)).Jump(0xEB, "tlWrite")      // mov dx,bend ; jmp tlWrite
				.Mark("tlPlusBack")
				.Bytes(MovDx(0x8000 - AiTouchlineBend)).Jump(0xEB, "tlWrite")   // mov dx,0x8000-bend
				.Mark("tlMinus")                                    // line at -z: outwards is 1..0x7FFF
				.Bytes([0x81, 0xFA], -0x8000).Jump(0x74, "tlMinusBack")   // cmp edx,-0x8000 ; je  ; parallel, backwards
				.Bytes(0x85, 0xD2).Jump(0x7C, "tlDone")             // test edx,edx ; jl tlDone   ; inwards
				.Bytes([0x81, 0xFA], 0x4000).Jump(0x7F, "tlMinusBack")    // cmp edx,0x4000 ; jg   ; nearer 0x8000
				.Bytes(MovDx(-AiTouchlineBend)).Jump(0xEB, "tlWrite")     // mov dx,-bend
				.Mark("tlMinusBack")
				.Bytes(MovDx(0x8000 + AiTouchlineBend))             // mov dx,0x8000+bend
				.Mark("tlWrite")
				.Bytes(0x66, 0x89, 0x54, 0x24, 0x08)                // mov [esp+8],dx
				.Mark("tlDone");
		if (aiDribble)
		{
			code.Bytes(0x8B, 0x44, 0x24, 0x04)                      // mov eax,[esp+4]      ; player
				.Bytes(0x8A, 0x48, 0x16)                            // mov cl,[eax+0x16]    ; state
				.Bytes(0x80, 0xF9, 0x02).Jump(0x74, "aiState")      // cmp cl,2 ; je        ; running
				.Bytes(0x80, 0xF9, 0x13).Jump(0x74, "aiState")      // cmp cl,0x13 ; je     ; slow dribble
				.Bytes(0x80, 0xF9, 0x19).JumpNear(0x85, "aiDone")   // cmp cl,0x19 ; jne    ; sprint
				.Mark("aiState")
				.Bytes(0x66, 0xF7, 0x44, 0x24, 0x08, 0xFF, 0x1F)    // test word [esp+8],0x1FFF ; a multiple of 45 degrees?
				.JumpNear(0x85, "aiDone")                           // jnz aiDone
				.Bytes(0x8A, 0x10)                                  // mov dl,[eax]         ; player id
				.Bytes([0xB9], sites.PadPlayers)                    // mov ecx,pad players
				.Mark("aiPad")
				.Bytes(0x3A, 0x11).JumpNear(0x84, "aiDone")         // cmp dl,[ecx] ; je aiDone   ; a pad controls him
				.Bytes(0x83, 0xC1, 0x28)                            // add ecx,0x28
				.Bytes([0x81, 0xF9], sites.PadPlayersEnd)           // cmp ecx,end
				.Jump(0x7C, "aiPad")                                // jl aiPad
				.Bytes(0x56, 0x8B, 0xF0)                            // push esi ; mov esi,eax   ; [esp+0xC] = direction now
				.Bytes(0x0F, 0xB7, 0x46, 0x28)                      // movzx eax,word [esi+0x28] ; 1. half way to his run
				.Bytes([0xA9], 0x1FFF).Jump(0x74, "aiTarget")       // test eax,0x1FFF ; jz aiTarget
				.Bytes(0x0F, 0xB7, 0x4C, 0x24, 0x0C)                // movzx ecx,word [esp+0xC]  ; the game's direction
				.Bytes(0x8B, 0xD0, 0x2B, 0xD1, 0x0F, 0xBF, 0xD2)    // mov edx,eax ; sub edx,ecx ; movsx edx,dx   ; the gap
				.Bytes(0x8B, 0xC2, 0x85, 0xC0, 0x7D, 0x02, 0xF7, 0xD8)   // mov eax,edx ; test eax,eax ; jge +2 ; neg eax
				.Bytes([0x3D], AiDribbleReach).Jump(0x7F, "aiTarget")   // cmp eax,reach ; jg aiTarget
				.Bytes(0xD1, 0xFA)                                  // sar edx,1
				.Bytes(0x66, 0x01, 0x54, 0x24, 0x0C)                // add [esp+0xC],dx
				.JumpTo("aiPop");                                   // jmp aiPop
			code.Mark("aiTarget");
			AngleToTarget();                                        // 2. the angle to his target point
			AiCandidate("aiAim");
			code.Mark("aiAim")
				.Bytes(0x0F, 0xB7, 0x46, 0x2C);                     // movzx eax,word [esi+0x2C] ; 3. his aim
			AiCandidate("aiNudge");
			code.Mark("aiNudge");
			AngleToTarget();                                        // none: towards the target point, by at most the nudge
			code.Bytes(0x0F, 0xB7, 0xC0)                            // movzx eax,ax
				.Bytes(0x0F, 0xB7, 0x4C, 0x24, 0x0C)                // movzx ecx,word [esp+0xC]
				.Bytes(0x8B, 0xD0, 0x2B, 0xD1, 0x0F, 0xBF, 0xD2)    // mov edx,eax ; sub edx,ecx ; movsx edx,dx
				.Bytes([0x81, 0xFA], AiDribbleNudge).Jump(0x7E, "aiLow")    // cmp edx,nudge ; jle aiLow
				.Bytes([0xBA], AiDribbleNudge)                      // mov edx,nudge
				.Mark("aiLow")
				.Bytes([0x81, 0xFA], -AiDribbleNudge).Jump(0x7D, "aiAdd")   // cmp edx,-nudge ; jge aiAdd
				.Bytes([0xBA], -AiDribbleNudge)                     // mov edx,-nudge
				.Mark("aiAdd")
				.Bytes(0x85, 0xD2).Jump(0x74, "aiPop")              // test edx,edx ; jz aiPop
				.Bytes(0x66, 0x01, 0x54, 0x24, 0x0C)                // add [esp+0xC],dx
				.Mark("aiPop")
				.Bytes(0x5E)                                        // pop esi
				.Mark("aiDone");
		}
		if (direction != null)
		{
			int table = direction.StickTable;
			code.Bytes(0x8B, 0x04, 0x24)                            // mov eax,[esp]        ; return address
				.Bytes([0x3D], sites.SnappedTouch)                  // cmp eax,snapped touch
				.Jump(0x75, "directionDone")                        // jne directionDone
				.Bytes(0x51, 0x52, 0x56)                            // push ecx/edx/esi
				.Bytes(0x33, 0xF6)                                  // xor esi,esi          ; pad index
				.Mark("pad")
				.Bytes([.. new byte[] { 0x80, 0x3C, 0xB5 }, .. BitConverter.GetBytes(table + 2), 0x00])   // cmp byte [esi*4+magnitude],0
				.Jump(0x74, "nextPad")                              // je nextPad
				.Bytes([0x0F, 0xB7, 0x0C, 0xB5], table)             // movzx ecx,word [esi*4+angle]
				.Bytes(0x8B, 0xD1)                                  // mov edx,ecx
				.Bytes([0x81, 0xC2], 0x800)                         // add edx,0x800
				.Bytes([0x81, 0xE2], 0xF000)                        // and edx,0xF000       ; rounded to 22.5 deg
				.Bytes(0x8B, 0x44, 0x24, 0x14)                      // mov eax,[esp+0x14]   ; direction argument
				.Bytes(0x2B, 0xC2)                                  // sub eax,edx
				.Bytes(0x66, 0xA9, 0xFF, 0x7F)                      // test ax,0x7FFF       ; same or opposite?
				.Jump(0x75, "nextPad")                              // jne nextPad
				.Bytes(0x2B, 0xCA)                                  // sub ecx,edx          ; removed by the rounding
				.Bytes(0x0F, 0xBF, 0xC9)                            // movsx ecx,cx
				.Bytes(0x01, 0x4C, 0x24, 0x14)                      // add [esp+0x14],ecx
				.Jump(0xEB, "restore")                              // jmp restore
				.Mark("nextPad")
				.Bytes(0x46, 0x83, 0xFE, 0x08)                      // inc esi ; cmp esi,8
				.Jump(0x7C, "pad")                                  // jl pad
				.Mark("restore")
				.Bytes(0x5E, 0x5A, 0x59)                            // pop esi/edx/ecx
				.Mark("directionDone");
		}
		if (closeDribble)
		{
			// first touch: set up the Kitserver message (F1 then read on every frame); without it,
			// F1 pressed since the last touch switches here (eax, ecx, edx are free at the relay's entry)
			code.Bytes(StateByte(0x3D, 1, 0))                      // cmp byte [set up],0
				.Jump(0x75, "setUp")                                // jne setUp
				.CallTo(switchSetUp)                                // call switch set-up
				.Mark("setUp")
				.Bytes(StateByte(0x3D, 2, 0))                      // cmp byte [message hook],0
				.Jump(0x75, "switched")                             // jne switched          ; read on every frame
				.Bytes(0x6A, CloseDribbleSwitchKey)                 // push VK_F1
				.Bytes([0xFF, 0x15], sites.KeyStateImport)          // call [GetAsyncKeyState]
				.Bytes(0xA8, 0x01)                                  // test al,1             ; pressed since last call
				.Jump(0x74, "switched")                             // je switched
				.Bytes(StateByte(0x35, 0, 1))                      // xor byte [off],1
				.Mark("switched")
				.Bytes(StateByte(0x3D, 0, 0))                      // cmp byte [off],0
				.Jump(0x75, "original");                            // jne original          ; switched off
			if (sites.StickTable != 0 && sites.PadBase != 0)
				// no stick or d-pad pushed on any pad (a released stick: the dribble winds down by itself, and the game ends it with a final touch
				// only when the ball and the player are in line): the touches are left as the game's, shortened ones kept the player drifting.
				// The d-pad is not in the stick table: it is read from the pad's button word (0 = pressed, +0 of 0x58 bytes a pad; masks
				// 0x10 to 0x80; a pad that is not plugged in reads 0)
				code.Bytes(0x33, 0xC9)                              // xor ecx,ecx          ; pad index
					.Mark("stickScan")
					.Bytes([0x80, 0x3C, 0x8D], sites.StickTable + 2).Bytes(0)   // cmp byte [ecx*4+magnitude],0
					.Jump(0x75, "stickHeld")                        // jne stickHeld
					.Bytes(0x6B, 0xD1, 0x58)                        // imul edx,ecx,0x58
					.Bytes([0x8B, 0x82], sites.PadBase)             // mov eax,[edx+pad]    ; buttons, 0 = pressed
					.Bytes(0x85, 0xC0)                              // test eax,eax
					.Jump(0x74, "nextButtons")                          // jz nextButtons           ; not plugged in
					.Bytes([0x25], 0xF0)                            // and eax,0xF0         ; the d-pad
					.Bytes([0x3D], 0xF0)                            // cmp eax,0xF0
					.Jump(0x75, "stickHeld")                        // jne stickHeld        ; a direction is pressed
					.Mark("nextButtons")
					.Bytes(0x41, 0x83, 0xF9, 0x08)                  // inc ecx ; cmp ecx,8
					.Jump(0x7C, "stickScan")                        // jl stickScan
					.JumpTo("original")                             // jmp original          ; nobody pushes a stick
					.Mark("stickHeld");
			code.Bytes(0x8B, 0x04, 0x24);                           // mov eax,[esp]        ; return address
			foreach (int touch in sites.RunTouches)
				code.Bytes([0x3D], touch).Jump(0x74, "run");        // cmp eax,touch ; je run
			foreach (int touch in sites.SprintTouches)
				code.Bytes([0x3D], touch).Jump(0x74, "sprint");     // cmp eax,touch ; je sprint
																	// the scaling lives after the original bytes, within short jump range of everything
			Original(code)
				// speed -= speed * (16 - sixteenths) / 16 * (accuracy - min) / (max - min) * strength / 100, accuracy capped at max
				.Mark("run")
				.Bytes(0x6A, 16 - RunTouchSixteenths, 0x59)         // push ; pop ecx      ; full reduction
				.Jump(0xEB, "scale")                                // jmp scale
				.Mark("sprint")
				.Bytes(0x6A, 16 - SprintTouchSixteenths, 0x59)      // push ; pop ecx
				.Mark("scale")
				.Bytes(0x8B, 0x44, 0x24, 0x04)                      // mov eax,[esp+4]      ; player
				.Bytes(0x0F, 0xB7, 0x50, 0x28)                      // movzx edx,word [eax+0x28]  ; his run
				.Bytes(0x0F, 0xB7, 0x44, 0x24, 0x08)                // movzx eax,word [esp+8]     ; the touch's direction
				.Bytes(0x2B, 0xC2, 0x0F, 0xBF, 0xC0)                // sub eax,edx ; movsx eax,ax
				.Bytes(0x99, 0x33, 0xC2, 0x2B, 0xC2)                // cdq ; xor eax,edx ; sub eax,edx   ; the turn
				.Bytes([0x3D], CloseDribbleTurn)                    // cmp eax,turn
				.Jump(0x73, "original")                              // jae original         ; a sharp turn: game's touch
				.Bytes(0x8B, 0x44, 0x24, 0x04)                      // mov eax,[esp+4]      ; player
				.Bytes(0x0F, 0xB6, 0x50, 0x12)                      // movzx edx,byte [eax+0x12]
				.Bytes(0x0F, 0xB6, 0x40, 0x11)                      // movzx eax,byte [eax+0x11]
				.Bytes(0xC1, 0xE2, 0x05, 0x03, 0xC2)                // shl edx,5 ; add eax,edx
				.Bytes([0x69, 0xC0], 0x348)                         // imul eax,eax,0x348
				.Bytes([0x8B, 0x80], sites.DribbleAccuracy)         // mov eax,[eax+dribble accuracy]
				.Bytes(0x83, 0xE0, 0x7F)                            // and eax,0x7F
				.Bytes(0x83, 0xE8, MinAccuracy)                     // sub eax,min
				.Jump(0x7E, "original")                             // jle original         ; weak dribbler: game's touch
				.Bytes(0x83, 0xF8, MaxAccuracy - MinAccuracy)       // cmp eax,max-min
				.Jump(0x7E, "capped")                               // jle capped
				.Bytes([0xB8], MaxAccuracy - MinAccuracy)           // mov eax,max-min
				.Mark("capped")
				.Bytes(0x0F, 0xAF, 0xC1);                           // imul eax,ecx
			if (strengthState != 0)
				code.Bytes([0x0F, 0xB7, 0x0D], strengthState)       // movzx ecx,word [strength]
					.Bytes(0x85, 0xC9)                              // test ecx,ecx
					.Jump(0x75, "strengthSet")                      // jne strengthSet
					.Bytes([0xB9], strength)                        // mov ecx,strength     ; from the patcher
					.Mark("strengthSet")
					.Bytes(0x0F, 0xAF, 0xC1);                       // imul eax,ecx
			else
				code.Bytes([0x69, 0xC0], strength);                 // imul eax,eax,strength
			code.Bytes(0xF7, 0x6C, 0x24, 0x0C)                      // imul dword [esp+0xC] ; edx:eax = share * speed
				.Bytes([0xB9], 16 * (MaxAccuracy - MinAccuracy) * 100)   // mov ecx,16*(max-min)*100
				.Bytes(0xF7, 0xF9)                                  // idiv ecx
				.Bytes(0x29, 0x44, 0x24, 0x0C)                      // sub [esp+0xC],eax
				.JumpTo("original");                                // jmp original         ; near: out of short reach since the turn check
		}
		else Original(code);
		return new Hook("Hook.Dribble", sites.Relay, CodeBuilder.JumpPatch(sites.Relay, cave, 6), cave, code.Build());

		// a candidate direction in ax replaces the touch's when it is not itself a multiple of 45 degrees and lies within the reach
		void AiCandidate(string next) => code
			.Bytes(0x0F, 0xB7, 0xC0)                                // movzx eax,ax
			.Bytes([0xA9], 0x1FFF).Jump(0x74, next)                 // test eax,0x1FFF ; jz next
			.Bytes(0x0F, 0xB7, 0x4C, 0x24, 0x0C)                    // movzx ecx,word [esp+0xC]  ; the game's direction
			.Bytes(0x8B, 0xD0, 0x2B, 0xD1, 0x0F, 0xBF, 0xD2)        // mov edx,eax ; sub edx,ecx ; movsx edx,dx
			.Bytes(0x85, 0xD2, 0x7D, 0x02, 0xF7, 0xDA)              // test edx,edx ; jge +2 ; neg edx
			.Bytes([0x81, 0xFA], AiDribbleReach).Jump(0x7F, next)   // cmp edx,reach ; jg next
			.Bytes(0x66, 0x89, 0x44, 0x24, 0x0C)                    // mov [esp+0xC],ax
			.JumpTo("aiPop");                                       // jmp aiPop

		void AngleToTarget() => code
			.Bytes(0xFF, 0x76, 0x70, 0xFF, 0x76, 0x6C, 0x56)        // push [esi+0x70] ; push [esi+0x6C] ; push esi
			.CallTo(sites.AnglePoint)                               // call angle_to_point(player, x, z)
			.Bytes(0x83, 0xC4, 0x0C);                               // add esp,0xC

		CodeBuilder Original(CodeBuilder c) => c
			.Mark("original")
			.Bytes(0x8B, 0x4C, 0x24, 0x0C, 0x8B, 0xC1)              // original: mov ecx,[esp+0xC] ; mov eax,ecx
			.JumpTo(sites.Relay + 6);                               // jmp back
	}

	/// <summary>Stick table direction bit for up (with up-left and up-right).</summary>
	private const byte StickUp = 0x10;

	/// <summary>Test keys (debug): F2 changes the free kick weight, F3 the shot power, F4 the shot aim error, by 10 % (wrapping from the maximum to the minimum).</summary>
	public const byte FreeKickWeightKey = 0x71, ShotPowerKey = 0x72, ShotAccuracyKey = 0x73, SpreadKey = 0x74, SpeedGapKey = 0x75, SprintTurnKey = 0x76, TackleKey = 0x77, PassLeadKey = 0x78;   // VK_F2 to VK_F9
	public const int TestKeyStep = 10;

	/// <summary>Test key of the headers share: F11.</summary>
	public const byte HeadersKey = 0x7A;

	/// <summary>
	/// Shared state of the free kick fix, the shot power and the test keys (<see cref="FreeKickSites.State"/>, zero
	/// padding of .rdata made writable): +0 free kick shot under way, +1 ball from a free kick, +2 test keys set up,
	/// +4 free kick weight percent (word, 0 = the patcher's), +8 tick until which a test key value shows,
	/// +12 KDrawText, +16 shot power percent (word, 0 = the patcher's), +18 test key shown, +20 shot aim error
	/// percent (word, 0 = the patcher's), +22 team spread percent (word, 0xFFFF = none, 0 = the patcher's), +24 speed gap percent (word, 0 = the patcher's),
	/// +26 sprint turn maximum in degrees (word, 0 = the patcher's), +28 challenge reach percent (word, 0 = the patcher's), +30 pass lead percent (word, 0 = the patcher's).
	/// The close dribbling switch state follows (<see cref="DribbleSites.SwitchState"/> = +32): +44 close dribbling strength percent (word, 0 = the patcher's).
	/// +6 headers percent (word, 0 = the patcher's).
	/// </summary>
	private const int FreeKickWeightState = 4, UntilState = 8, DrawTextState = 12, ShotPowerState = 16, ShownState = 18, SetUpState = 2,
		ShotAccuracyState = 20, SpreadState = 22, SpeedGapState = 24, SprintTurnState = 26, TackleState = 28, CloseDribbleStrengthState = 44,
		HeadersState = 6;

	/// <summary>
	/// Super shot: the shot's animation is chosen while L1 is held, which gives a lob's. L1 is read by the shot decision
	/// (<see cref="LobDecisionSites.Decision"/>, called from <see cref="LobDecisionSites.Calls"/>) and by two protected stubs called at
	/// the start of every shot case. Each becomes a cdecl wrapper: for a player (the first argument) holding L1 and a right shoulder
	/// (<see cref="SuperShotButtons"/>), L1 is cleared in his buttons for the length of the call and put back (the player is kept in ebx,
	/// which the callee keeps: the argument's own stack slot is overwritten by the decision); any other player goes straight to the
	/// function. Validated in game on 2026-11-30 (research/patches.json: super-shot-no-lob-wrapper, super-shot-no-lob-recheck): none of 26
	/// L1 + R1 shots was a lob (17 of 38 were without), and the plain shot's best animation (type 0x10) came up 15 times instead of 5.
	/// </summary>
	public static (byte[] Cave, (int Va, byte[] Bytes)[] Entries) LobDecisionWrappers(int cave, LobDecisionSites sites)
	{
		var code = new CodeBuilder(cave);
		// the call site's wrapper: one argument, the player
		code.Mark("decision")
			.Bytes(0x8B, 0x44, 0x24, 0x04)                          // mov eax,[esp+4]      ; player
			.Bytes(0x8B, 0x88, 0xB0, 0x00, 0x00, 0x00)              // mov ecx,[eax+0xB0]   ; buttons held
			.Bytes([0x81, 0xE1], SuperShotButtons)                  // and ecx,L1|R1
			.Bytes([0x81, 0xF9], SuperShotButtons)                  // cmp ecx,L1|R1
			.Jump(0x75, "decisionPlain")                            // jne decisionPlain
			.Bytes(0x53, 0x89, 0xC3)                                // push ebx ; mov ebx,eax
			.Bytes([0x81, 0xA3, 0xB0, 0x00, 0x00, 0x00], ~0x400)    // and dword [ebx+0xB0],~L1
			.Bytes(0x53)                                            // push ebx             ; the argument again
			.CallTo(sites.Decision)                                 // call the decision
			.Bytes(0x83, 0xC4, 0x04)                                // add esp,4
			.Bytes([0x81, 0x8B, 0xB0, 0x00, 0x00, 0x00], 0x400)     // or dword [ebx+0xB0],L1
			.Bytes(0x5B, 0xC3)                                      // pop ebx ; ret
			.Mark("decisionPlain")
			.JumpTo(sites.Decision);                                // jmp the decision
		// the stubs' wrappers: (player, 1), through the pointer the stub jumps by
		void Stub(string name, int pointer) =>
			code.Mark(name)
				.Bytes(0x8B, 0x44, 0x24, 0x04)                      // mov eax,[esp+4]      ; player
				.Bytes(0x8B, 0x88, 0xB0, 0x00, 0x00, 0x00)          // mov ecx,[eax+0xB0]
				.Bytes([0x81, 0xE1], SuperShotButtons)              // and ecx,L1|R1
				.Bytes([0x81, 0xF9], SuperShotButtons)              // cmp ecx,L1|R1
				.Jump(0x75, name + "Plain")                         // jne plain
				.Bytes(0x53, 0x89, 0xC3)                            // push ebx ; mov ebx,eax
				.Bytes([0x81, 0xA3, 0xB0, 0x00, 0x00, 0x00], ~0x400)   // and dword [ebx+0xB0],~L1
				.Bytes(0xFF, 0x74, 0x24, 0x0C)                      // push dword [esp+0xC] ; the second argument
				.Bytes(0x53)                                        // push ebx             ; the player
				.Bytes([0xFF, 0x15], pointer)                       // call dword [pointer]
				.Bytes(0x83, 0xC4, 0x08)                            // add esp,8
				.Bytes([0x81, 0x8B, 0xB0, 0x00, 0x00, 0x00], 0x400) // or dword [ebx+0xB0],L1
				.Bytes(0x5B, 0xC3)                                  // pop ebx ; ret
				.Mark(name + "Plain")
				.Bytes([0xFF, 0x25], pointer);                      // jmp dword [pointer]
		Stub("first", sites.FirstPointer);
		Stub("second", sites.SecondPointer);

		var bytes = code.Build();
		var entries = new List<(int, byte[])>();
		// each call of the decision: the rel32 of the call now goes to the wrapper
		entries.AddRange(sites.Calls.Select(call => (call + 1, BitConverter.GetBytes(code.AddressOfLabel("decision") - (call + 5)))));
		entries.Add((sites.RecheckFirst, CodeBuilder.JumpPatch(sites.RecheckFirst, code.AddressOfLabel("first"), 6)));
		entries.Add((sites.RecheckSecond, CodeBuilder.JumpPatch(sites.RecheckSecond, code.AddressOfLabel("second"), 6)));
		return (bytes, [.. entries]);
	}

	/// <summary>Headers percent read at run time (F11), in the test keys state.</summary>

	/// <summary>Test key of the super shot: F12 (VK_F12).</summary>
	public const byte SuperShotKey = 0x7B;

	/// <summary>F12 changes the super shot height by 2.</summary>
	public const int SuperShotStep = 2;

	/// <summary>Super shot height (word, 0 = the patcher's), in the unused end of the close dribbling state (+46).</summary>
	private const int SuperShotState = 46;

	public static int SuperShotStateAddress(FreeKickSites testKeys) => testKeys.State + SuperShotState;

	/// <summary>A star's super shot is in the air (set at its kick, cleared at the next one): a free byte of the state (+6, beside the free kick weight word).</summary>
	private const int SuperHeavyState = 6;

	public static int SuperShotHeavyAddress(FreeKickSites testKeys) => testKeys.State + SuperHeavyState;

	public static TestKey SuperShotTestKey(int height, int texts, int stride) =>
		new(SuperShotKey, SuperShotState, height, PatchOptions.MinSuperShot, PatchOptions.MaxSuperShot, texts, stride, SuperShotStep);

	/// <summary>
	/// Super shot of the human teams: its <see cref="Speed"/> and <see cref="Height"/>, both in the kick function's
	/// units; <see cref="StateAddress"/> is the F12 word of the height (0 = no test key). <see cref="Weight"/>: extra
	/// ball weight while it flies, in % of the game's, for a shooter whose shot technique stat reaches
	/// <see cref="Star"/> (0 = no extra weight); <see cref="HeavyState"/> is the byte saying such a shot is in the air.
	/// </summary>
	public sealed record SuperShotFix(int Speed, int Height, int StateAddress, int Weight = 0, int Star = 0, int HeavyState = 0);

	/// <summary>
	/// Buttons held in the player (+0xB0) at the kick: L1 (0x400, the lob button) and a right shoulder (0x01000800).
	/// Measured in game with a ring of the last shots: L1 alone gives 0x400, R1 alone 0x01488800, R2 alone 0x01000800,
	/// and L1 + R1 gives 0x01000C00 — holding L1 drops R1's own bits (0x488000), so only the shared part is left.
	/// </summary>
	public const int SuperShotButtons = 0x01000C00;

	/// <summary>Where, in each player record, the shot gauge slowdown keeps the gauge it let through last frame (+0xC0 to +0xDF were always 0 in the measured records).</summary>
	public const int ShotGaugeShadow = 0xD0;

	/// <summary>
	/// Slows the shot gauge's fill: the game adds 8 a frame to <c>[player+0x4D]</c> while the shot button is held (found by watching
	/// it; the instruction that does it was never found). At each player's state dispatch (esi = the player), what the gauge rose by
	/// since the copy kept in the record is cut to <paramref name="percent"/> %, and the copy follows: a gauge that falls (a kick) or
	/// stays is only copied. The caller saves ecx and edx.
	/// </summary>
	internal static void ShotGaugeCore(CodeBuilder code, int percent) =>
		code.Bytes(0x0F, 0xB6, 0x4E, 0x4D)                          // movzx ecx,byte [esi+gauge]
			.Bytes([0x0F, 0xB6, 0x96], ShotGaugeShadow)             // movzx edx,byte [esi+copy]
			.Bytes(0x39, 0xD1)                                      // cmp ecx,edx
			.Jump(0x76, "shotGaugeCopy")                            // jbe shotGaugeCopy
			.Bytes(0x29, 0xD1)                                      // sub ecx,edx             ; the rise
			.Bytes([0x69, 0xC9], (percent * 128 + 50) / 100)        // imul ecx,ecx,percent x 128 / 100
			.Bytes(0x83, 0xC1, 0x40)                                // add ecx,64
			.Bytes(0xC1, 0xE9, 0x07)                                // shr ecx,7               ; rise x percent / 100, rounded
			.Bytes(0x01, 0xD1)                                      // add ecx,edx
			.Bytes(0x88, 0x4E, 0x4D)                                // mov [esi+gauge],cl
			.Mark("shotGaugeCopy")
			.Bytes([0x88, 0x8E], ShotGaugeShadow);                  // mov [esi+copy],cl

	/// <summary>The dispatch's first instruction (<c>movzx eax,[esi+0x16]</c>, 9 bytes with the jump) runs the gauge slowdown first.</summary>
	public static Hook ShotGaugeSlowdown(int cave, ShotGaugeSites sites, int percent)
	{
		var code = new CodeBuilder(cave).Bytes(0x51, 0x52);         // push ecx ; push edx
		ShotGaugeCore(code, percent);
		code.Bytes(0x5A, 0x59)                                      // pop edx ; pop ecx
			.Bytes(0x0F, 0xB6, 0x46, 0x16)                          // movzx eax,byte [esi+0x16]
			.JumpTo(sites.Continuation);                            // the game's state dispatch
		return new Hook("Hook.ShotGauge", sites.Dispatch, CodeBuilder.JumpPatch(sites.Dispatch, cave, 9), cave, code.Build());
	}

	/// <summary>
	/// Super shot (prototype): at the kick function's entry, a shot of a human team whose shooter holds L1 and R1 leaves
	/// at <see cref="SuperShotFix.Speed"/> and <see cref="SuperShotFix.Height"/> (the F12 value when set). A shot is the
	/// player state 4 (standing) or 5 (running: R1 is the sprint button, so most super shots are taken in state 5) with
	/// the kick's 5th argument at 0 — measured in game, a pass from the same states passes 1 there and used to be sent
	/// at the shot's speed.
	/// </summary>
	private static void EmitSuperShot(CodeBuilder code, ShotSites humans, SuperShotFix fix)
	{
		// with the test key, a byte at state+3 collects what was seen at the shots, for a diagnosis: 1 a shot, 8 L1 held,
		// 16 R1 held, 2 both, 4 both and a human team
		byte[] Flag(byte bit) => [0x80, 0x0D, .. BitConverter.GetBytes(fix.StateAddress - SuperShotState + 3), bit];   // or byte [flags],bit
		bool diagnosis = fix.StateAddress != 0;
		code.Bytes(0x60)                                            // pushad                ; the arguments are at esp+0x24...
			.Bytes(0x8B, 0x74, 0x24, 0x24);                         // mov esi,[esp+0x24]    ; player
		if (fix.HeavyState != 0)
			code.Bytes([0xC6, 0x05, .. BitConverter.GetBytes(fix.HeavyState), 0x00]);   // mov byte [heavy],0 ; any kick ends the last one
																						// the shot function is the only caller that makes a shot: a pass reaches this entry from elsewhere (the
																						// physics mod's own call, among others), whatever the player state, and used to be sent at the shot's speed
																						// the block is too long for a short jump to its end: every test that gives up goes through a near jump
		void GiveUp(byte keepGoing, string label) => code.Jump(keepGoing, label).JumpTo("superDone").Mark(label);
		code.Bytes([0x81, 0x7C, 0x24, 0x20], humans.KickCall + 5);  // cmp dword [esp+0x20],shot kick call
		GiveUp(0x74, "superCalled");                                // je superCalled ; jmp superDone
		if (diagnosis) code.Bytes(Flag(1));
		code.Bytes(0x8B, 0x86, 0xB0, 0x00, 0x00, 0x00);             // mov eax,[esi+0xB0]    ; buttons held
		if (diagnosis)
			code.Bytes([0xA9], 0x400).Jump(0x74, "noL1").Bytes(Flag(8)).Mark("noL1")        // test eax,L1
				.Bytes([0xA9], 0x01000800).Jump(0x74, "noR1").Bytes(Flag(16)).Mark("noR1"); // test eax,R1
		code.Bytes([0x25], SuperShotButtons)                        // and eax,L1|R1
			.Bytes([0x3D], SuperShotButtons);                       // cmp eax,L1|R1
		GiveUp(0x74, "superHeld");                                  // je superHeld ; jmp superDone
		if (diagnosis) code.Bytes(Flag(2));
		code.Bytes(0x0F, 0xB6, 0x4E, 0x12, 0x83, 0xE1, 0x01)        // movzx ecx,byte [esi+0x12] ; and ecx,1 ; team
			.Bytes([0x80, 0xB9, .. BitConverter.GetBytes(humans.HumanScores), HumanScore]);  // cmp byte [ecx+scores],HumanScore
		GiveUp(0x73, "superHuman");                                 // jae superHuman ; jmp superDone ; not a human team
		if (diagnosis) code.Bytes(Flag(4));
		// edi = the shooter's stats, read by the speed (shot power) and by the star's weight (shot technique)
		code.Bytes(0x0F, 0xB6, 0x7E, 0x12, 0xC1, 0xE7, 0x05)        // movzx edi,byte [esi+0x12] ; shl edi,5
			.Bytes(0x0F, 0xB6, 0x56, 0x11, 0x03, 0xFA)              // movzx edx,byte [esi+0x11] ; add edi,edx
			.Bytes([0x69, 0xFF], 0x348);                            // imul edi,edi,0x348
		// a good shooter's shot keeps extra weight while it flies: it rises, then dips under the bar. The share of the weight
		// (byte [heavy], 0 to 128 = all of it) grows linearly with the shot technique stat, from none at star - StarRamp to all at star
		if (fix.HeavyState != 0 && fix.Weight > 0)
			code.Bytes([0x0F, 0xB6, 0x87], humans.FavouredFoot + ShotTechniqueStat)   // movzx eax,byte [edi+shot technique]
				.Bytes(0x83, 0xE0, 0x7F)                            // and eax,0x7F
				.Bytes(0x83, 0xE8, (byte)(fix.Star - StarRamp))     // sub eax,star - ramp
				.Jump(0x7E, "superPlain")                           // jle superPlain        ; no weight
				.Bytes(0x6B, 0xC0, 17)                              // imul eax,eax,17      ; x 8.5 once halved: 15 points make 128
				.Bytes(0xD1, 0xE8)                                  // shr eax,1
				.Bytes(0x3D, 128, 0, 0, 0)                          // cmp eax,128
				.Jump(0x76, "superShare")                           // jbe superShare
				.Bytes([0xB8], 128)                                 // mov eax,128
				.Mark("superShare")
				.Bytes([0xA2], fix.HeavyState)                      // mov [heavy],al
				.Mark("superPlain");
		if (fix.StateAddress != 0)
			code.Bytes([0x0F, 0xB7, 0x0D], fix.StateAddress)        // movzx ecx,word [height]
				.Bytes(0x85, 0xC9)                                  // test ecx,ecx
				.Jump(0x75, "superHeight")                          // jne superHeight
				.Bytes([0xB9], fix.Height)                          // mov ecx,height        ; from the patcher
				.Mark("superHeight");
		else
			code.Bytes([0xB9], fix.Height);                         // mov ecx,height
																	// the speed and height arguments both take the chosen values (the lob itself is dropped elsewhere, see LobSuppression)
		// the ball also leaves higher with that share (up to x 1.5, at most the option's maximum): the more it rises, the better it dips
		if (fix.HeavyState != 0 && fix.Weight > 0)
			code.Bytes([0x0F, 0xB6, 0x05], fix.HeavyState)          // movzx eax,byte [heavy]
				.Bytes(0x0F, 0xAF, 0xC1, 0xC1, 0xE8, 0x08)          // imul eax,ecx ; shr eax,8   ; height x share / 256
				.Bytes(0x03, 0xC8)                                  // add ecx,eax
				.Bytes(0x83, 0xF9, (byte)PatchOptions.MaxSuperShot) // cmp ecx,max
				.Jump(0x76, "superLow")                             // jbe superLow
				.Bytes([0xB9], PatchOptions.MaxSuperShot)           // mov ecx,max
				.Mark("superLow");
		// the speed follows the shot power stat: speed x (power + 50) / 149, power capped at 99 (full speed at 99, 67 % at 50)
		code.Bytes([0x0F, 0xB6, 0x87], humans.FavouredFoot + ShotPowerStat)   // movzx eax,byte [edi+shot power]
			.Bytes(0x83, 0xE0, 0x7F)                                // and eax,0x7F
			.Bytes(0x83, 0xF8, 99)                                  // cmp eax,99
			.Jump(0x76, "superPower")                               // jbe superPower
			.Bytes([0xB8], 99)                                      // mov eax,99
			.Mark("superPower")
			.Bytes(0x83, 0xC0, 50)                                  // add eax,50
			.Bytes([0x69, 0xC0], fix.Speed)                         // imul eax,eax,speed
			.Bytes([0xBB], 149)                                     // mov ebx,149
			.Bytes(0x33, 0xD2, 0xF7, 0xF3);                         // xor edx,edx ; div ebx
		EmitSuperShotGauge(code, fix);
		code.Bytes(0x89, 0x44, 0x24, 0x2C)                          // mov [esp+0x2C],eax    ; speed
			.Bytes(0x89, 0x4C, 0x24, 0x30)                          // mov [esp+0x30],ecx    ; height
			.Mark("superDone")
			.Bytes(0x61);                                           // popad
	}

	/// <summary>The shooter's shot gauge, 0 to 0x80 (the game adds 8 per frame while the shot button is held, so it is full in about
	/// 0.25 s, and keeps the value after the release); the kick function still sees it. Measured in game with and without L1 + R1.</summary>
	public const int ShotGaugeField = 0x4D;

	/// <summary>The height of a barely charged super shot: a flat drive, never a lob.</summary>
	private const int SuperLowHeight = 9;

	/// <summary>The gauge value from which the super shot has all its speed: half the bar.</summary>
	private const int SuperGaugeFullSpeed = 64;

	/// <summary>
	/// Speed, height and star weight follow the shot gauge (esi = the shooter, eax = the speed and ecx = the height chosen so far;
	/// edx, ebx and edi are free). With g the gauge capped at 128: speed x (0.85 at 0 up to 1 at half the bar, then 1: a half
	/// charge is enough, and the power is nearly the same whatever the press); height from <see cref="SuperLowHeight"/> at 0 up to
	/// 1.31 times the chosen height at 128 (never above the option's maximum), in a straight line: the longer the press, the
	/// higher the ball goes, which suits shots from afar; the star's weight share x (g / 128)^2, so a soft shot is not weighed
	/// down. Whatever the gauge, the speed stays at least 1.125 times the speed the game gave the same shot without L1 + R1.
	/// </summary>
	private static void EmitSuperShotGauge(CodeBuilder code, SuperShotFix fix)
	{
		code.Bytes(0x0F, 0xB6, 0x56, ShotGaugeField)                // movzx edx,byte [esi+gauge]
			.Bytes([0x81, 0xFA], 128)                               // cmp edx,128
			.Jump(0x76, "gaugeCapped")                              // jbe gaugeCapped
			.Bytes([0xBA], 128)                                     // mov edx,128
			.Mark("gaugeCapped")
			.Bytes(0x89, 0xD3)                                      // mov ebx,edx
			.Bytes(0x83, 0xFB, SuperGaugeFullSpeed)                 // cmp ebx,full speed
			.Jump(0x76, "gaugeHalf")                                // jbe gaugeHalf
			.Bytes(0xBB, SuperGaugeFullSpeed, 0, 0, 0)              // mov ebx,full speed    ; the speed stops rising at half the bar
			.Mark("gaugeHalf")
			.Bytes(0x6B, 0xDB, 38)                                  // imul ebx,ebx,38
			.Bytes(0xC1, 0xEB, 0x06)                                // shr ebx,6             ; x 38 / 64: 0 to 38
			.Bytes([0x81, 0xC3], 218)                               // add ebx,218           ; 218 + 38 = 256 at half the bar
			.Bytes(0x0F, 0xAF, 0xC3)                                // imul eax,ebx
			.Bytes(0xC1, 0xE8, 0x08)                                // shr eax,8             ; speed x factor / 256
			// a super shot is always stronger than the shot the game had worked out (still the argument on the stack): at least 1.125 times it
			.Bytes(0x8B, 0x5C, 0x24, 0x2C)                          // mov ebx,[esp+0x2C]
			.Bytes(0x89, 0xDF, 0xC1, 0xEF, 0x03, 0x01, 0xFB)        // mov edi,ebx ; shr edi,3 ; add ebx,edi
			.Bytes(0x39, 0xD8)                                      // cmp eax,ebx
			.Jump(0x73, "gaugeStronger")                            // jae gaugeStronger
			.Bytes(0x89, 0xD8)                                      // mov eax,ebx
			.Mark("gaugeStronger");
		if (fix.HeavyState != 0 && fix.Weight > 0)
			code.Bytes([0x0F, 0xB6, 0x1D], fix.HeavyState)          // movzx ebx,byte [heavy]
				.Bytes(0x0F, 0xAF, 0xDA, 0xC1, 0xEB, 0x07)          // imul ebx,edx ; shr ebx,7
				.Bytes(0x0F, 0xAF, 0xDA, 0xC1, 0xEB, 0x07)          // imul ebx,edx ; shr ebx,7   ; x (g / 128)^2
				.Bytes([0x88, 0x1D], fix.HeavyState);               // mov [heavy],bl
		// the height: SuperLowHeight + (top - SuperLowHeight) x g / 128, with top = 1.31 x the chosen height (168 / 128), at most the option's maximum
		code.Bytes([0x69, 0xC9], 168)                               // imul ecx,ecx,168
			.Bytes(0xC1, 0xE9, 0x07)                                // shr ecx,7             ; x 1.31
			.Bytes(0x83, 0xF9, (byte)PatchOptions.MaxSuperShot)     // cmp ecx,max
			.Jump(0x76, "gaugeTop")                                 // jbe gaugeTop
			.Bytes([0xB9], PatchOptions.MaxSuperShot)               // mov ecx,max
			.Mark("gaugeTop")
			.Bytes(0x83, 0xF9, SuperLowHeight)                      // cmp ecx,low
			.Jump(0x76, "gaugeLow")                                 // jbe gaugeLow
			.Bytes(0x83, 0xE9, SuperLowHeight)                      // sub ecx,low
			.Bytes(0x0F, 0xAF, 0xCA)                                // imul ecx,edx
			.Bytes(0xC1, 0xE9, 0x07)                                // shr ecx,7             ; x g / 128
			.Bytes(0x83, 0xC1, SuperLowHeight)                      // add ecx,low
			.Mark("gaugeLow");
	}

	/// <summary>Super shot under way: the shooter's address, in a free dword of the human scores block (+0..+3 are the scores and the shot direction).</summary>
	public static int LobFlagAddress(ShotSites humans) => humans.HumanScores + 4;

	/// <summary>
	/// Super shot: the shot must not be a lob, or it keeps the lob's animation and its soft contact (tried in game:
	/// forcing the speed and the height alone still gave a chip). In one cave:
	/// <list type="bullet">
	/// <item><see cref="LobSites.ButtonRebuild"/> ("and ecx,400h", where the buttons are still whole) becomes a jump
	/// here: the flag takes the address of a player holding L1 and a right shoulder (<see cref="SuperShotButtons"/>),
	/// and is cleared only when that same player releases L1. A single shared byte was tried first and let lobs back
	/// in: R1's bits flicker from one frame to the next, and any other player holding L1 cleared it.</item>
	/// <item>each <see cref="LobSites.ButtonReads"/> ("mov eax,[esi+0xB0]" before a test of L1) becomes a call here:
	/// the buttons come back without L1 while the flag is set, so every lob decision — kind, animation, power — takes
	/// the plain shot path. The game's own lob (L1 alone) is untouched.</item>
	/// </list>
	/// </summary>
	public static (byte[] Cave, (int Va, byte[] Bytes)[] Entries) LobSuppression(int cave, LobSites sites, int flag)
	{
		var code = new CodeBuilder(cave)
			.Mark("rebuild")
			.Bytes(0x51)                                            // push ecx
			.Bytes([0x81, 0xE1], SuperShotButtons)                  // and ecx,L1|R1
			.Bytes([0x81, 0xF9], SuperShotButtons)                  // cmp ecx,L1|R1
			.Bytes(0x59)                                            // pop ecx              ; the flags are kept
			.Jump(0x75, "notSuper")                                 // jne notSuper
			.Bytes([0x89, 0x35, .. BitConverter.GetBytes(flag)])    // mov [flag],esi       ; this player's super shot
			.Jump(0xEB, "leave")                                    // jmp leave
			.Mark("notSuper")
			.Bytes([0x3B, 0x35, .. BitConverter.GetBytes(flag)])    // cmp esi,[flag]
			.Jump(0x75, "leave")                                    // jne leave            ; another player: leave it
			.Bytes([0xF7, 0xC1], 0x400)                             // test ecx,L1
			.Jump(0x75, "leave")                                    // jne leave            ; still holding L1: keep it
			.Bytes([0x83, 0x25, .. BitConverter.GetBytes(flag), 0x00])   // and dword [flag],0 ; L1 released
			.Mark("leave")
			.Bytes([0x81, 0xE1], 0x400)                             // original: and ecx,400h
			.JumpTo(sites.ButtonRebuild + 6)                        // jmp back
			.Mark("read")
			.Bytes(0x8B, 0x86, 0xB0, 0x00, 0x00, 0x00)              // original: mov eax,[esi+0xB0]
			.Bytes([0x3B, 0x35, .. BitConverter.GetBytes(flag)])    // cmp esi,[flag]
			.Jump(0x75, "readDone")                                 // jne readDone
			.Bytes([0x25], ~0x400)                                  // and eax,~L1          ; no lob while it lasts
			.Mark("readDone")
			.Bytes(0xC3);                                           // ret                  ; the flags are the caller's test

		var bytes = code.Build();
		var entries = new List<(int, byte[])> { (sites.ButtonRebuild, CodeBuilder.JumpPatch(sites.ButtonRebuild, code.AddressOfLabel("rebuild"), 6)) };
		entries.AddRange(sites.ButtonReads.Select(read => (read, CodeBuilder.CallPatch(read, code.AddressOfLabel("read"), 6))));
		return (bytes, [.. entries]);
	}

	/// <summary>Headers percent read at run time (F11), in the test keys state.</summary>
	public static int HeadersStateAddress(FreeKickSites testKeys) => testKeys.State + HeadersState;

	/// <summary>Loose ball reach percent read at run time (F8), in the test keys state.</summary>
	public static int TackleStateAddress(FreeKickSites testKeys) => testKeys.State + TackleState;

	public static TestKey HeadersTestKey(int percent, int texts, int stride) =>
		new(HeadersKey, HeadersState, percent, PatchOptions.MinHeaders, PatchOptions.MaxHeaders, texts, stride);

	/// <summary>Headers of the human teams: <see cref="Percent"/> % of the game's height; <see cref="StateAddress"/> is the F11 word (0 = no test key).</summary>
	public sealed record HeaderFix(int Percent, int StateAddress);

	/// <summary>Player states (+0x16) of the headers (kick probe). State 48 is not one: it is the corner kick, which follows the corner wait (47).</summary>
	private const byte HeaderStateA = 30, HeaderStateB = 34;

	/// <summary>
	/// Headers of a human team (see <see cref="EmitHumanTeams"/>): at the kick function's entry (player, direction, speed,
	/// height, flag), the height is scaled to a percent (the speed is kept). The AI's headers keep the game's.
	/// </summary>
	private static void EmitHeaders(CodeBuilder code, ShotSites humans, HeaderFix headers)
	{
		code.Bytes(0x60)                                            // pushad                ; the arguments are at esp+0x24...
			.Bytes(0x8B, 0x74, 0x24, 0x24)                          // mov esi,[esp+0x24]    ; player
			.Bytes(0x0F, 0xB6, 0x46, 0x16)                          // movzx eax,byte [esi+0x16] ; state
			.Bytes(0x3C, HeaderStateA).Jump(0x74, "headerState")    // cmp al,30 ; je headerState
			.Bytes(0x3C, HeaderStateB).Jump(0x75, "headerDone")     // cmp al,34 ; jne headerDone
			.Mark("headerState")
			.Bytes(0x0F, 0xB6, 0x4E, 0x12, 0x83, 0xE1, 0x01)        // movzx ecx,byte [esi+0x12] ; and ecx,1 ; team
			.Bytes([0x80, 0xB9, .. BitConverter.GetBytes(humans.HumanScores), HumanScore])   // cmp byte [ecx+scores],HumanScore
			.Jump(0x72, "headerDone");                              // jb headerDone         ; not a human team
		if (headers.StateAddress != 0)
			code.Bytes([0x0F, 0xB7, 0x0D], headers.StateAddress)    // movzx ecx,word [percent]
				.Bytes(0x85, 0xC9)                                  // test ecx,ecx
				.Jump(0x75, "headerPercent")                        // jne headerPercent
				.Bytes([0xB9], headers.Percent)                     // mov ecx,percent       ; from the patcher
				.Mark("headerPercent");
		else
			code.Bytes([0xB9], headers.Percent);                    // mov ecx,percent
																	// only the height: the speed is left alone, so the headers keep their power
		code.Bytes(0x6A, 0x64, 0x5B)                                // push 100 ; pop ebx
			.Bytes(0x8B, 0x44, 0x24, 0x30)                          // mov eax,[esp+0x30]    ; height
			.Bytes(0x0F, 0xAF, 0xC1, 0x99, 0xF7, 0xFB)              // imul eax,ecx ; cdq ; idiv ebx
			.Bytes(0x89, 0x44, 0x24, 0x30)                          // mov [esp+0x30],eax
			.Mark("headerDone")
			.Bytes(0x61);                                           // popad
	}

	/// <summary>Close dribbling strength percent read at run time (F10), in the close dribbling switch state.</summary>
	public static int CloseDribbleStrengthAddress(FreeKickSites testKeys) => testKeys.State + CloseDribbleStrengthState;

	/// <summary>
	/// Easier free kicks: a free kick shot dips sooner after the wall. In one cave:
	/// <list type="bullet">
	/// <item>the set piece's "call shot" becomes a jump here: the call is made with "free kick shot under way" set
	/// when a pad's left stick is pushed up at that moment (the game reads the stick for the shot's spin there too,
	/// and leaves it alone during the flight);</item>
	/// <item>the ball kick function's entry records whether this kick is that shot (so any later touch clears it),
	/// and calls <paramref name="testKeysSetUp"/> (see <see cref="TestKeys"/>) until it is done;</item>
	/// <item>the ball flight's "fadd [weight]" also adds percent * <paramref name="weightUnit"/> (1 % of the game's
	/// weight) while the ball comes from a free kick. The trajectory predictions (keeper, AI) use the same code, so
	/// they see the same dip. The percent is the one set by F2, else <paramref name="percent"/>.</item>
	/// </list>
	/// The game's weight stays where it is (PityCharly's physics mod rewrites it while the game runs).
	/// </summary>
	public static (byte[] Cave, (int Va, byte[] Bytes)[] Entries, int ShotReturn) FreeKick(int cave, FreeKickSites sites, float weightUnit, int percent,
		int testKeysSetUp = 0, ShotSites? humans = null, HeaderFix? headers = null, SuperShotFix? superShot = null)
	{
		int state = sites.State, pending = state, heavy = state + 1, current = state + FreeKickWeightState;
		byte[] Addr(int a) => BitConverter.GetBytes(a);

		var code = new CodeBuilder(cave)
			.Mark("shot")
			.Bytes(0x60)                                            // pushad                ; shot arguments stay below
			.Bytes(0x33, 0xF6)                                      // xor esi,esi           ; pad index
			.Mark("pad")
			.Bytes([0x80, 0x3C, 0xB5, .. Addr(sites.StickTable + 2), 0x00])   // cmp byte [esi*4+magnitude],0
			.Jump(0x74, "nextPad")                                  // je nextPad
			.Bytes([0xF6, 0x04, 0xB5, .. Addr(sites.StickTable + 3), StickUp])   // test byte [esi*4+bits],up
			.Jump(0x75, "stickUp")                                  // jne stickUp
			.Mark("nextPad")
			.Bytes(0x46, 0x83, 0xFE, 0x08)                          // inc esi ; cmp esi,8
			.Jump(0x7C, "pad")                                      // jl pad
			.Jump(0xEB, "padsDone")                                 // jmp padsDone          ; no stick up: the game's own shot
			.Mark("stickUp")
			.Bytes([0xC6, 0x05, .. Addr(pending), 0x01])           // mov byte [pending],1
			.Mark("padsDone")
			.Bytes(0x61)                                            // popad
			.CallTo(sites.Shot)                                     // call shot
			.Mark("shotReturn")
			.Bytes([0xC6, 0x05, .. Addr(pending), 0x00])           // mov byte [pending],0
			.JumpTo(sites.ShotCall + 5)                             // jmp back
			.Mark("kick");
		if (testKeysSetUp != 0) TestKeysSetUpCall(code, sites, testKeysSetUp);
		if (humans != null) EmitHumanTeams(code, humans);
		if (humans != null && headers != null) EmitHeaders(code, humans, headers);
		if (humans != null && superShot != null) EmitSuperShot(code, humans, superShot);
		code.Bytes([0x80, 0x3D, .. Addr(pending), 0x00])           // cmp byte [pending],0
			.Bytes([0x0F, 0x95, 0x05], heavy)                       // setne byte [heavy]
			.Bytes(KickEntryBytes)                                  // original: push ebx/ebp/esi ; mov esi,[esp+0x10]
			.JumpTo(sites.KickEntry + 7)                            // jmp back
			.Mark("weight")
			.Bytes([0xD8, 0x05], sites.Weight)                      // original: fadd dword [weight]
			.Bytes([0x80, 0x3D, .. Addr(heavy), 0x00])             // cmp byte [heavy],0
			.Jump(0x74, "weightDone")                               // je weightDone
			.Bytes(0x50)                                            // push eax
			.Bytes([0x0F, 0xB7, 0x05], current)                     // movzx eax,word [percent]
			.Bytes(0x85, 0xC0)                                      // test eax,eax
			.Jump(0x75, "percentSet")                               // jne percentSet
			.Bytes([0xB8], percent)                                 // mov eax,percent       ; from the patcher
			.Mark("percentSet")
			.Bytes(0x50)                                            // push eax
			.Bytes(0xDB, 0x04, 0x24)                                // fild dword [esp]
			.AddressOf([0xD8, 0x0D], "unit")                        // fmul dword [unit]
			.Bytes(0xDE, 0xC1)                                      // faddp st(1),st
			.Bytes(0x58, 0x58)                                      // pop eax ; pop eax
			.Mark("weightDone");
		if (superShot is { Weight: > 0, HeavyState: not 0 }) SuperShotWeightBlock(code, superShot);
		code.JumpTo(sites.WeightAdd + 6)                            // jmp back
			.Mark("unit")
			.Bytes(BitConverter.GetBytes(weightUnit));

		var bytes = code.Build();
		var entries = new (int, byte[])[]
		{
			(sites.ShotCall, CodeBuilder.JumpPatch(sites.ShotCall, code.AddressOfLabel("shot"), 5)),
			(sites.KickEntry, CodeBuilder.JumpPatch(sites.KickEntry, code.AddressOfLabel("kick"), 7)),
			(sites.WeightAdd, CodeBuilder.JumpPatch(sites.WeightAdd, code.AddressOfLabel("weight"), 6)),
		};
		return (bytes, entries, code.AddressOfLabel("shotReturn"));
	}

	/// <summary>
	/// While a star's super shot flies, the ball flight adds <see cref="SuperShotFix.Weight"/> % of the game's weight
	/// on top of the gravity it already adds, so the shot rises and then dips under the bar. Emitted inside the ball
	/// flight hook, which needs a "unit" label holding 1 % of the game's weight.
	/// </summary>
	private static void SuperShotWeightBlock(CodeBuilder code, SuperShotFix superShot) =>
		code.Bytes([0x80, 0x3D, .. BitConverter.GetBytes(superShot.HeavyState), 0x00])   // cmp byte [heavy],0
			.Jump(0x74, "superWeightDone")                          // je superWeightDone
			.Bytes(0x50)                                            // push eax
			.Bytes([0x0F, 0xB6, 0x05], superShot.HeavyState)        // movzx eax,byte [heavy]   ; share, 128 = all of it
			.Bytes([0x69, 0xC0], superShot.Weight)                  // imul eax,eax,percent
			.Bytes(0xC1, 0xE8, 0x07)                                // shr eax,7
			.Bytes(0x50)                                            // push eax
			.Bytes(0xDB, 0x04, 0x24)                                // fild dword [esp]
			.AddressOf([0xD8, 0x0D], "unit")                        // fmul dword [unit]
			.Bytes(0xDE, 0xC1)                                      // faddp st(1),st
			.Bytes(0x58, 0x58)                                      // pop eax ; pop eax
			.Mark("superWeightDone");

	/// <summary>
	/// The same extra weight, when the free kick fix is off: the ball flight's "fadd [weight]" moves to a cave of
	/// its own, which replays it and adds the super shot's share while a star's shot is in the air.
	/// </summary>
	public static Hook SuperShotWeight(int cave, FreeKickSites sites, float weightUnit, SuperShotFix superShot)
	{
		var code = new CodeBuilder(cave)
			.Bytes([0xD8, 0x05], sites.Weight);                     // original: fadd dword [weight]
		SuperShotWeightBlock(code, superShot);
		var bytes = code.JumpTo(sites.WeightAdd + 6)                // jmp back
			.Mark("unit")
			.Bytes(BitConverter.GetBytes(weightUnit))
			.Build();
		return new Hook("Hook.SuperShot", sites.WeightAdd, CodeBuilder.JumpPatch(sites.WeightAdd, cave, 6), cave, bytes);
	}

	/// <summary>The ball kick function's first 7 bytes: push ebx/ebp/esi ; mov esi,[esp+0x10].</summary>
	private static readonly byte[] KickEntryBytes = [0x53, 0x55, 0x56, 0x8B, 0x74, 0x24, 0x10];

	/// <summary>cmp byte [set up],0 ; jne ; pushad ; call set-up ; popad (the kick function's registers are kept).</summary>
	private static void TestKeysSetUpCall(CodeBuilder code, FreeKickSites sites, int setUp) =>
		code.Bytes([0x80, 0x3D, .. BitConverter.GetBytes(sites.State + SetUpState), 0x00])   // cmp byte [set up],0
			.Jump(0x75, "testKeysReady")                            // jne testKeysReady
			.Bytes(0x60)                                            // pushad
			.CallTo(setUp)                                          // call set-up
			.Bytes(0x61)                                            // popad
			.Mark("testKeysReady");

	/// <summary>
	/// Without the free kick fix, the test keys set-up and the human teams are done from a hook of their own at
	/// the kick function's entry.
	/// </summary>
	public static Hook KickEntryExtras(int cave, int kickEntry, FreeKickSites? testKeys, int setUp, ShotSites? humans, HeaderFix? headers = null, SuperShotFix? superShot = null)
	{
		var code = new CodeBuilder(cave);
		if (testKeys != null && setUp != 0) TestKeysSetUpCall(code, testKeys, setUp);
		if (humans != null) EmitHumanTeams(code, humans);
		if (humans != null && headers != null) EmitHeaders(code, humans, headers);
		if (humans != null && superShot != null) EmitSuperShot(code, humans, superShot);
		var bytes = code.Bytes(KickEntryBytes)                      // original: push ebx/ebp/esi ; mov esi,[esp+0x10]
			.JumpTo(kickEntry + 7)                                  // jmp back
			.Build();
		return new Hook("Hook.ShotPower", kickEntry, CodeBuilder.JumpPatch(kickEntry, cave, 7), cave, bytes);
	}

	/// <summary>A team is controlled by a human once its score reaches this (out of <see cref="MaxHumanScore"/>).</summary>
	public const byte HumanScore = 32, MaxHumanScore = 64;

	/// <summary>
	/// Score gained when a team's active player follows a pad's stick (a miss costs 2). At 3, a human team is known
	/// after about a dozen kicks (at 1, the first shots of a match were not corrected: measured, a shot left at twice
	/// the usual height in the first minute); an AI team, matching a stick about one time in four, still loses ground.
	/// </summary>
	public const byte HumanGain = 3;

	/// <summary>
	/// Human teams, learnt at every kick: for each pad whose stick is pushed, each team's active player gets <see cref="HumanGain"/> when
	/// its input direction is the stick's (or the opposite one: attacking side), -2 otherwise (an AI defender often runs
	/// along or against the human's stick while chasing the ball). A human-controlled team follows its stick nearly always.
	/// The score is the active player's team's (+0x12, as the shots read it), not its slot's: the slots follow the ends.
	/// </summary>
	private static void EmitHumanTeams(CodeBuilder code, ShotSites sites)
	{
		byte[] Addr(int a) => BitConverter.GetBytes(a);
		code.Bytes(0x60)                                            // pushad
			.Bytes(0x33, 0xF6)                                      // xor esi,esi           ; pad
			.Mark("humanPad")
			.Bytes([0x80, 0x3C, 0xB5, .. Addr(sites.StickTable + 2), 0x00])   // cmp byte [esi*4+magnitude],0
			.Jump(0x74, "humanNextPad")                             // je humanNextPad
			.Bytes([0x0F, 0xB6, 0x1C, 0xB5], sites.StickTable + 3)  // movzx ebx,byte [esi*4+bits]
			.Bytes(0x81, 0xE3, 0xF0, 0x00, 0x00, 0x00)              // and ebx,0xF0
			.Bytes(0x8B, 0xD3, 0x8B, 0xCB)                          // mov edx,ebx ; mov ecx,ebx
			.Bytes(0xC1, 0xE2, 0x02, 0xC1, 0xE9, 0x02, 0x0B, 0xD1)  // shl edx,2 ; shr ecx,2 ; or edx,ecx
			.Bytes(0x81, 0xE2, 0xF0, 0x00, 0x00, 0x00)              // and edx,0xF0          ; opposite direction
			.Bytes(0x33, 0xFF)                                      // xor edi,edi           ; team
			.Mark("humanTeam")
			.Bytes([0x0F, 0xB6, 0x04, 0x7D], sites.ActivePlayers)   // movzx eax,byte [edi*2+active]
			.Bytes(0x83, 0xF8, 0x20)                                // cmp eax,32
			.Jump(0x73, "humanNextTeam")                            // jae humanNextTeam     ; none
			.Bytes([0x69, 0xC0], 0x240)                             // imul eax,eax,0x240
																	// the score is the active player's team's (+0x12), as the shots read it: the slots of the active players
																	// follow the sides of the pitch, which the teams swap at half-time
			.Bytes([0x0F, 0xB6, 0xA8], sites.Players + 0x12)        // movzx ebp,byte [eax+players+0x12]
			.Bytes(0x83, 0xE5, 0x01)                                // and ebp,1
			.Bytes([0x0F, 0xB6, 0x88], sites.Players + 0xB0)        // movzx ecx,byte [eax+players+0xB0]
			.Bytes(0x80, 0xE1, 0xF0)                                // and cl,0xF0
			.Bytes(0x3B, 0xCB)                                      // cmp ecx,ebx
			.Jump(0x74, "humanMatch")                               // je humanMatch
			.Bytes(0x3B, 0xCA)                                      // cmp ecx,edx
			.Jump(0x74, "humanMatch")                               // je humanMatch
			.Bytes([0x80, 0xAD, .. Addr(sites.HumanScores), 0x02])  // sub byte [ebp+scores],2 ; a miss costs 2
			.Jump(0x73, "humanNextTeam")                            // jae humanNextTeam
			.Bytes([0xC6, 0x85, .. Addr(sites.HumanScores), 0x00])  // mov byte [ebp+scores],0 ; not below 0
			.Jump(0xEB, "humanNextTeam")                            // jmp humanNextTeam
			.Mark("humanMatch")
			.Bytes([0x80, 0xBD, .. Addr(sites.HumanScores), MaxHumanScore])   // cmp byte [ebp+scores],max
			.Jump(0x73, "humanNextTeam")                            // jae humanNextTeam
			.Bytes([0x80, 0x85, .. Addr(sites.HumanScores), HumanGain])   // add byte [ebp+scores],gain
			.Mark("humanNextTeam")
			.Bytes(0x47, 0x83, 0xFF, 0x02)                          // inc edi ; cmp edi,2
			.Jump(0x7C, "humanTeam")                                // jl humanTeam
			.Mark("humanNextPad")
			.Bytes(0x46, 0x83, 0xFE, 0x08)                          // inc esi ; cmp esi,8
			.Jump(0x7D, "humanDone")                                // jge humanDone
			.JumpTo("humanPad")                                     // jmp humanPad          ; too far for a short jump
			.Mark("humanDone")
			.Bytes(0x61);                                           // popad
	}

	/// <summary>
	/// A test key: <see cref="Key"/> adds <see cref="TestKeyStep"/> to the percent at state + <see cref="State"/>
	/// (starting from <see cref="Default"/>, back to <see cref="Min"/> after <see cref="Max"/>), whose text is
	/// at <see cref="Texts"/> + percent / step * <see cref="Stride"/> (see <see cref="TestKeyTexts"/>).
	/// </summary>
	public sealed record TestKey(byte Key, int State, int Default, int Min, int Max, int Texts, int Stride, int Step = TestKeyStep);

	public static TestKey FreeKickWeightTestKey(int percent, int texts, int stride) =>
		new(FreeKickWeightKey, FreeKickWeightState, percent, PatchOptions.MinFreeKickWeight, PatchOptions.MaxFreeKickWeight, texts, stride);

	public static TestKey SpreadTestKey(int percent, int texts, int stride) =>
		new(SpreadKey, SpreadState, percent, PatchOptions.MinSpread, PatchOptions.MaxSpread, texts, stride);

	/// <summary>
	/// Team spread: the function setting where a player places himself (player, x, z) gets, for the
	/// players placing themselves (state 7) other than the keepers, a target moved away from the centre of their
	/// team's targets across the pitch (width only) by <paramref name="percent"/> % (or the F5 value). The 5 replaced bytes are replayed.
	/// </summary>
	public static Hook Spread(int cave, SpreadSites sites, int percent, FreeKickSites? testKeys = null)
	{
		// the early exits jump back to a copy of the tail at the top (a short jump cannot reach the end)
		var code = new CodeBuilder(cave)
			.Jump(0xEB, "start")                                    // jmp start
			.Mark("done")
			.Bytes(0x61)                                            // popad
			.Bytes(0x56, 0x8B, 0x74, 0x24, 0x08)                    // original: push esi ; mov esi,[esp+8]
			.JumpTo(sites.Entry + 5)                                // jmp back
			.Mark("start")
			.Bytes(0x60)                                            // pushad
			.Bytes(0x8B, 0x74, 0x24, 0x24)                          // mov esi,[esp+0x24]   ; player
			.Bytes(0x80, 0x7E, 0x11, 0x00)                          // cmp byte [esi+0x11],0 ; keeper
			.Jump(0x74, "done")                                     // je done
			.Bytes(0x80, 0x7E, 0x16, 0x07)                          // cmp byte [esi+0x16],7 ; placing himself
			.Jump(0x75, "done")                                     // jne done
			.Bytes(0x0F, 0xB6, 0x5E, 0x12);                         // movzx ebx,byte [esi+0x12] ; team
		if (testKeys != null)
			code.Bytes([0x0F, 0xB7, 0x05], testKeys.State + SpreadState)      // movzx eax,word [percent]
				.Bytes(0x85, 0xC0)                                  // test eax,eax
				.Jump(0x75, "percentSet")                           // jne percentSet
				.Bytes([0xB8], percent)                             // mov eax,percent
				.Mark("percentSet");
		else
			code.Bytes([0xB8], percent);                            // mov eax,percent
		var bytes = code
			.Bytes([0x3D], 0xFFFF)                                  // cmp eax,0xFFFF       ; set to 0 by F5
			.Jump(0x74, "done")                                     // je done
			.Bytes(0x50)                                            // push eax
			.Bytes(0xD9, 0xEE, 0xD9, 0xEE)                          // fldz ; fldz          ; sum x, sum z
			.Bytes(0x33, 0xC9)                                      // xor ecx,ecx          ; count
			.Bytes([0xBF], sites.Players + 0x240)                   // mov edi,players+1
			.Bytes(0x6A, 22, 0x5A)                                  // push 22 ; pop edx
			.Mark("player")
			.Bytes(0x38, 0x5F, 0x12)                                // cmp [edi+0x12],bl    ; same team
			.Jump(0x75, "next")                                     // jne next
			.Bytes(0x80, 0x7F, 0x11, 0x00)                          // cmp byte [edi+0x11],0 ; not the keeper
			.Jump(0x74, "next")                                     // je next
			.Bytes(0xD9, 0x47, 0x6C, 0xDE, 0xC2)                    // fld [edi+0x6C] ; faddp st(2)
			.Bytes(0xD9, 0x47, 0x70, 0xDE, 0xC1)                    // fld [edi+0x70] ; faddp st(1)
			.Bytes(0x41)                                            // inc ecx
			.Mark("next")
			.Bytes([0x81, 0xC7], 0x240)                             // add edi,0x240
			.Bytes(0x4A)                                            // dec edx
			.Jump(0x75, "player")                                   // jnz player
			.Bytes(0x85, 0xC9)                                      // test ecx,ecx
			.Jump(0x74, "empty")                                    // je empty
			.Bytes(0x51, 0xDB, 0x04, 0x24, 0x59)                    // push ecx ; fild [esp] ; pop ecx
			.Bytes(0xDC, 0xFA, 0xDE, 0xF9)                          // fdiv st(2),st ; fdivp st(1),st  ; st0 = centre z, st1 = centre x
			.Bytes(0xDB, 0x04, 0x24)                                // fild dword [esp]     ; percent
			.AddressOf([0xD8, 0x0D], "hundredth")                   // fmul dword [0.01]
			.Bytes(0xD9, 0xE8, 0xDE, 0xC1)                          // fld1 ; faddp         ; st0 = 1 + percent / 100
																	// the length (x) is kept: lines stay at their height, only the width spreads
			.Bytes(0xD9, 0x44, 0x24, 0x30)                          // fld dword [esp+0x30] ; z
			.Bytes(0xD8, 0xE2, 0xD8, 0xC9, 0xD8, 0xC2)              // fsub st,st(2) ; fmul st,st(1) ; fadd st,st(2)
			.Bytes(0xD9, 0x5C, 0x24, 0x30)                          // fstp dword [esp+0x30]
			.Bytes(0xDD, 0xD8)                                      // fstp st(0)           ; factor
			.Mark("empty")
			.Bytes(0xDD, 0xD8, 0xDD, 0xD8)                          // fstp st(0) x 2       ; centre or sums
			.Bytes(0x58)                                            // pop eax
			.Bytes(0x61)                                            // popad
			.Bytes(0x56, 0x8B, 0x74, 0x24, 0x08)                    // original: push esi ; mov esi,[esp+8]
			.JumpTo(sites.Entry + 5)                                // jmp back
			.Mark("hundredth")
			.Bytes(BitConverter.GetBytes(0.01f))
			.Build();
		return new Hook("Hook.Spread", sites.Entry, CodeBuilder.JumpPatch(sites.Entry, cave, 5), cave, bytes);
	}

	/// <summary>Top speed: the stat (above 40, in %) for which the maximum running speed is left as it is (75 / 100).</summary>
	public const int SpeedPivot = (75 - 40) * 100 / 60;

	/// <summary>
	/// Top speed gap: the maximum running speed computed from the top speed stat (7542 + 12 * stat% - 16 * player[0x5C])
	/// gets 12 * stat% scaled by <paramref name="percent"/> %, around <see cref="SpeedPivot"/> (a player at 75 keeps his
	/// speed): fast players get faster, slow ones slower. The 7 replaced bytes (lea ; movzx) are rebuilt.
	/// </summary>
	public static Hook Speed(int cave, SpeedSites sites, int percent, FreeKickSites? testKeys = null)
	{
		int offset = 0x1D76 + 12 * SpeedPivot * (100 - percent) / 100;
		var code = new CodeBuilder(cave);
		if (testKeys != null)
			// with F6: 7542 + 12 * pivot + 12 * (stat% - pivot) * percent / 100, the percent read at run time
			code.Bytes([0x2D], SpeedPivot)                          // sub eax,pivot
				.Bytes([0x0F, 0xB7, 0x0D], testKeys.State + SpeedGapState)   // movzx ecx,word [percent]
				.Bytes(0x85, 0xC9)                                  // test ecx,ecx
				.Jump(0x75, "percentSet")                           // jne percentSet
				.Bytes([0xB9], percent)                             // mov ecx,percent      ; from the patcher
				.Mark("percentSet")
				.Bytes(0x0F, 0xAF, 0xC1, 0x6B, 0xC0, 0x0C)          // imul eax,ecx ; imul eax,eax,12
				.Bytes(0x99)                                        // cdq
				.AddressOf([0xF7, 0x3D], "hundred")                 // idiv dword [100]
				.Bytes([0x05], 0x1D76 + 12 * SpeedPivot);           // add eax,7542+12*pivot
		else
			code.Bytes([0x69, 0xC0], 12 * percent)                  // imul eax,eax,12*percent   ; stat% * 12 * percent
				.Bytes(0x99)                                        // cdq
				.AddressOf([0xF7, 0x3D], "hundred")                 // idiv dword [100]
				.Bytes([0x05], offset);                             // add eax,offset
		var bytes = code
			.Bytes(0x0F, 0xB6, 0x56, 0x4A, 0xC1, 0xE2, 0x04)        // movzx edx,byte [esi+0x4A] ; shl edx,4
			.Bytes(0x2B, 0xC2, 0x8B, 0xD0)                          // sub eax,edx ; mov edx,eax
			.JumpTo(sites.Store)                                    // jmp back to mov [esi+0x46],edx
			.Mark("hundred")
			.Bytes(BitConverter.GetBytes(100))
			.Build();
		return new Hook("Hook.Speed", sites.Entry, CodeBuilder.JumpPatch(sites.Entry, cave, 7), cave, bytes);
	}

	public static TestKey SpeedGapTestKey(int percent, int texts, int stride) =>
		new(SpeedGapKey, SpeedGapState, percent, PatchOptions.MinSpeedGap, PatchOptions.MaxSpeedGap, texts, stride, SpeedGapStep);

	/// <summary>F6 changes the speed gap by 25 % (texts for 0 to 400 % in steps of 10 would not fit a cave).</summary>
	public const int SpeedGapStep = 25;

	/// <summary>The game's sprint turn limit: 0x1000 = 22.5 degrees (an angle is 0x10000 for a full turn).</summary>
	public const int SprintTurnBase = 0x1000;

	/// <summary>
	/// From this turn in 1/256 of a full turn (45 degrees; the game's is 0x50, 112), the sprint stride hands over to
	/// the normal dribble stride, which plays the turning animation instead of a sharp sprint touch.
	/// </summary>
	public const byte SprintTurnAnimationAngle = 0x20;

	/// <summary>F7 changes the sprint turn maximum by 15 degrees.</summary>
	public const int SprintTurnStep = 15;

	public static int Angle(int degrees) => degrees * 0x10000 / 360;

	/// <summary>
	/// Sprint turns: at a sprint stride, the ball's direction turns towards the stick by at most 22.5 degrees. The
	/// limit (push 0x1000) becomes the carrier's: the game's up to <see cref="MinAccuracy"/> in dribble accuracy,
	/// <paramref name="degrees"/> (or the F7 value) from <see cref="MaxAccuracy"/>, in proportion between.
	/// </summary>
	public static Hook SprintTurnLimit(int cave, SprintTurnSites sites, int dribbleAccuracy, int degrees, FreeKickSites? testKeys = null)
	{
		var code = new CodeBuilder(cave)
			.Bytes(0x50, 0x51)                                      // push eax ; push ecx
			.Bytes(0x0F, 0xB6, 0x56, 0x12)                          // movzx edx,byte [esi+0x12] ; team
			.Bytes(0x0F, 0xB6, 0x46, 0x11)                          // movzx eax,byte [esi+0x11] ; slot
			.Bytes(0xC1, 0xE2, 0x05, 0x03, 0xC2)                    // shl edx,5 ; add eax,edx
			.Bytes([0x69, 0xC0], 0x348)                             // imul eax,eax,0x348
			.Bytes([0x8B, 0x80], dribbleAccuracy)                   // mov eax,[eax+dribble accuracy]
			.Bytes(0x83, 0xE0, 0x7F)                                // and eax,0x7F
			.Bytes(0x83, 0xE8, MinAccuracy)                         // sub eax,min
			.Jump(0x7F, "above")                                    // jg above
			.Bytes(0x33, 0xC0)                                      // xor eax,eax          ; weak dribbler: the game's limit
			.Mark("above")
			.Bytes(0x83, 0xF8, MaxAccuracy - MinAccuracy)           // cmp eax,max-min
			.Jump(0x7E, "capped")                                   // jle capped
			.Bytes([0xB8], MaxAccuracy - MinAccuracy)               // mov eax,max-min
			.Mark("capped")
			.Bytes(0x8B, 0xC8);                                     // mov ecx,eax          ; share of the extra turn
		if (testKeys != null)
			code.Bytes([0x0F, 0xB7, 0x05], testKeys.State + SprintTurnState)   // movzx eax,word [degrees]
				.Bytes(0x85, 0xC0)                                  // test eax,eax
				.Jump(0x75, "degreesSet")                           // jne degreesSet
				.Bytes([0xB8], degrees)                             // mov eax,degrees      ; from the patcher
				.Mark("degreesSet")
				.Bytes(0xC1, 0xE0, 0x10, 0x99)                      // shl eax,16 ; cdq
				.Bytes(0x51, 0xB9, 0x68, 0x01, 0x00, 0x00)          // push ecx ; mov ecx,360
				.Bytes(0xF7, 0xF9, 0x59);                           // idiv ecx ; pop ecx   ; angle
		else
			code.Bytes([0xB8], Angle(degrees));                     // mov eax,angle
		var bytes = code
			.Bytes([0x2D], SprintTurnBase)                          // sub eax,0x1000
			.Bytes(0x0F, 0xAF, 0xC1, 0x99)                          // imul eax,ecx ; cdq
			.Bytes(0x6A, MaxAccuracy - MinAccuracy, 0x59)           // push max-min ; pop ecx
			.Bytes(0xF7, 0xF9)                                      // idiv ecx
			.Bytes([0x05], SprintTurnBase)                          // add eax,0x1000
			.Bytes(0x8B, 0xD0, 0x59, 0x58)                          // mov edx,eax ; pop ecx ; pop eax
			.Bytes(0x52)                                            // push edx             ; instead of push 0x1000
			.JumpTo(sites.Limit + 5)                                // jmp back
			.Build();
		return new Hook("Hook.SprintTurn", sites.Limit, CodeBuilder.JumpPatch(sites.Limit, cave, 5), cave, bytes);
	}

	/// <summary>
	/// Sprint touch (<paramref name="site"/>, <paramref name="replaced"/> = the bytes the jump replaces, replayed): a
	/// touch turning the ball more than 22.5 degrees from its current direction also turns the player's run (+0x28)
	/// and facing (+0x26, +0x42) to the touch direction, so he leaves with the ball at the touch instead of finishing
	/// the stride on the old line.
	/// </summary>
	public static Hook SprintTouch(int cave, int site, byte[] replaced, int ball)
	{
		var bytes = new CodeBuilder(cave)
			.Bytes(0x51, 0x52)                                      // push ecx ; push edx
			.Bytes([0x8B, 0x0D], ball)                              // mov ecx,[ball]
			.Bytes(0x0F, 0xB7, 0x49, 0x58)                          // movzx ecx,word [ecx+0x58] ; ball direction
			.Bytes(0x0F, 0xB7, 0x57, 0x30)                          // movzx edx,word [edi+0x30] ; touch direction
			.Bytes(0x2B, 0xD1, 0x0F, 0xBF, 0xD2)                    // sub edx,ecx ; movsx edx,dx
			.Bytes(0x85, 0xD2)                                      // test edx,edx
			.Jump(0x79, "positive")                                 // jns positive
			.Bytes(0xF7, 0xDA)                                      // neg edx
			.Mark("positive")
			.Bytes([0x81, 0xFA], SprintTurnBase)                    // cmp edx,0x1000
			.Jump(0x7E, "done")                                     // jle done             ; the game's turn
			.Bytes(0x66, 0x8B, 0x4F, 0x30)                          // mov cx,[edi+0x30]
			.Bytes(0x66, 0x89, 0x4F, 0x28)                          // mov [edi+0x28],cx    ; run
			.Bytes(0x66, 0x89, 0x4F, 0x26)                          // mov [edi+0x26],cx    ; facing
			.Bytes(0x66, 0x89, 0x4F, 0x42)                          // mov [edi+0x42],cx
			.Mark("done")
			.Bytes(0x5A, 0x59)                                      // pop edx ; pop ecx
			.Bytes(replaced)                                        // the replaced bytes
			.JumpTo(site + replaced.Length)                         // jmp back
			.Build();
		return new Hook("Hook.SprintTurn", site, CodeBuilder.JumpPatch(site, cave, replaced.Length), cave, bytes);
	}

	/// <summary>The first sprint touch's replaced bytes: push eax ; xor eax,eax ; mov ax,[edi+0x30].</summary>
	public static readonly byte[] SprintTouchBytes = [0x50, 0x33, 0xC0, 0x66, 0x8B, 0x47, 0x30];

	/// <summary>The other foot's: xor ecx,ecx ; mov cx,[edi+0x30] ; add esp,0xC.</summary>
	public static readonly byte[] SprintOtherTouchBytes = [0x33, 0xC9, 0x66, 0x8B, 0x4F, 0x30, 0x83, 0xC4, 0x0C];

	/// <summary>
	/// Lofted pass aim: the gauge g (0 to 0x80) gives the distance wanted 0x800 + g * g * 7 / 8 instead of
	/// 0x800 + g / 8 * 0x380 (the same 0x4000 at a full gauge, about 5600 instead of 9200 at half): movzx eax,al ;
	/// imul eax,eax ; imul eax,eax,7 ; shr eax,3, the 12 bytes of the game's conversion.
	/// </summary>
	public static readonly byte[] LoftedGaugeSquare = [0x0F, 0xB6, 0xC0, 0x0F, 0xAF, 0xC0, 0x6B, 0xC0, 0x07, 0xC1, 0xE8, 0x03];

	/// <summary>Lofted pass aim: a receiver must be within this angle of the stick (1/256 of a turn: 22.5 degrees; the game's is 45).</summary>
	public const byte LoftedAngle = 0x10;

	/// <summary>
	/// Pass lead: the two reads of the lead (passer +0xA8) that place the pass point ahead of the receiver jump here and
	/// get it scaled to <paramref name="percent"/> % (or the F9 value), so a through pass no longer runs far ahead of the
	/// receiver (and out on the wings). The lead itself is not changed (the game keeps building it). One cave, two entries.
	/// </summary>
	public static (byte[] Cave, (int Va, byte[] Bytes)[] Entries) PassLead(int cave, PassLeadSites sites, int percent, FreeKickSites? testKeys = null)
	{
		var code = new CodeBuilder(cave);
		void Scaled(string name)
		{
			// eax = lead * percent / 100 (ecx and edx are free at the first read; the second keeps eax and edx)
			code.Mark(name)
				.Bytes(0x8B, 0x87, 0xA8, 0x00, 0x00, 0x00);         // mov eax,[edi+0xA8]   ; lead
			if (testKeys != null)
				code.Bytes([0x0F, 0xB7, 0x0D], testKeys.State + PassLeadState)   // movzx ecx,word [percent]
					.Bytes(0x85, 0xC9)                              // test ecx,ecx
					.Jump(0x75, name + "Set")                       // jne set
					.Bytes(0x6A, (byte)percent, 0x59)               // push percent ; pop ecx ; from the patcher
					.Mark(name + "Set")
					.Bytes(0x0F, 0xAF, 0xC1);                       // imul eax,ecx
			else
				code.Bytes(0x6B, 0xC0, (byte)percent);              // imul eax,eax,percent
			code.Bytes(0x99, 0x6A, 0x64, 0x59, 0xF7, 0xF9);         // cdq ; push 100 ; pop ecx ; idiv ecx
		}
		Scaled("first");
		code.JumpTo(sites.First + 6);                               // jmp back             ; eax = scaled lead
		code.Bytes(0x50, 0x52);                                     // second: push eax ; push edx   ; the cosine stays
		Scaled("second");
		code.Bytes(0x8B, 0xC8, 0x5A, 0x58)                          // mov ecx,eax ; pop edx ; pop eax
			.JumpTo(sites.Second + 6);                              // jmp back             ; ecx = scaled lead
		var bytes = code.Build();
		int second = code.AddressOfLabel("second") - 2;             // the push eax ; push edx before it
		return (bytes, [(sites.First, CodeBuilder.JumpPatch(sites.First, cave, 6)), (sites.Second, CodeBuilder.JumpPatch(sites.Second, second, 6))]);
	}

	internal const int PassLeadState = 30;

	public static TestKey PassLeadTestKey(int percent, int texts, int stride) =>
		new(PassLeadKey, PassLeadState, percent, PatchOptions.MinPassLead, PatchOptions.MaxPassLead, texts, stride);

	/// <summary>Loose ball reach: the game's reach (distance to the expected ball point) and attempt parameter at 100 %.</summary>
	public const int TackleBaseRange = 0xA0, TackleBaseParameter = 0x50;

	/// <summary>F8 changes the loose ball reach by 20 % (100 % = the game's).</summary>
	public const int TackleStep = 20;

	/// <summary>The reach and the attempt parameter for <paramref name="percent"/> % (the parameter is pushed as a signed byte).</summary>
	public static (int Range, byte Parameter) TackleValues(int percent) =>
		(TackleBaseRange * percent / 100, (byte)Math.Min(0x7F, TackleBaseParameter * percent / 100));

	/// <summary>
	/// Loose ball reach (player state 27, going for a loose ball; not pressing, which has its own test): the reach test and the
	/// attempt parameter (cmp edi,0xA0 ; jge fail ; push 0x50 ; push edi ; push esi ; call, esi = the player) jump here to scale both by <paramref name="percent"/>, or by the F8 percent read at
	/// <paramref name="stateAddress"/> once pressed (0: no test key). With <paramref name="humans"/>, only a player of a human
	/// team (see <see cref="EmitHumanTeams"/>) gets it: the AI keeps the game's reach, so it no longer wins more balls
	/// (measured in a CPU match at 180 %: 8.6 balls won per minute instead of 3.5).
	/// With <paramref name="aiPercent"/> over 100, the AI gets that share instead (fixed: the test key does not change it).
	/// </summary>
	public static Hook Tackle(int cave, TackleSites sites, int percent, int stateAddress, ShotSites? humans, int aiPercent = 100)
	{
		var code = new CodeBuilder(cave);
		if (humans != null)
			code.Bytes(0x0F, 0xB6, 0x4E, 0x12, 0x83, 0xE1, 0x01)    // movzx ecx,byte [esi+0x12] ; and ecx,1 ; team
				.Bytes([0x80, 0xB9, .. BitConverter.GetBytes(humans.HumanScores), HumanScore])   // cmp byte [ecx+scores],HumanScore
				.Jump(0x73, "human")                                // jae human
				.Bytes(aiPercent == 100 ? [0x6A, 0x64, 0x58] : [0xB8, .. BitConverter.GetBytes(aiPercent)])   // push 100 ; pop eax (the AI: the game's reach), or mov eax,aiPercent
				.Jump(0xEB, "percentSet")                           // jmp percentSet
				.Mark("human");
		if (stateAddress != 0)
			code.Bytes([0x0F, 0xB7, 0x05], stateAddress)            // movzx eax,word [percent]
				.Bytes(0x85, 0xC0)                                  // test eax,eax
				.Jump(0x75, "percentSet");                          // jne percentSet
		var bytes = code
			.Bytes([0xB8], percent)                                 // mov eax,percent      ; from the patcher
			.Mark("percentSet")
			.Bytes(0x8B, 0xC8)                                      // mov ecx,eax
			.Bytes([0x69, 0xC1], TackleBaseRange)                   // imul eax,ecx,0xA0
			.Bytes(0x99)                                            // cdq
			.AddressOf([0xF7, 0x3D], "hundred")                     // idiv dword [100]     ; reach
			.Bytes(0x3B, 0xF8)                                      // cmp edi,eax
			.Jump(0x7C, "inReach")                                  // jl inReach
			.JumpTo(sites.Fail)                                     // jmp fail             ; too far
			.Mark("inReach")
			.Bytes(0x6B, 0xC1, TackleBaseParameter)                 // imul eax,ecx,0x50
			.Bytes(0x99)                                            // cdq
			.AddressOf([0xF7, 0x3D], "hundred")                     // idiv dword [100]
			.Bytes(0x83, 0xF8, 0x7F)                                // cmp eax,0x7F
			.Jump(0x7E, "capped")                                   // jle capped
			.Bytes(0x6A, 0x7F, 0x58)                                // push 0x7F ; pop eax
			.Mark("capped")
			.Bytes(0x50)                                            // push eax             ; instead of push 0x50
			.JumpTo(sites.Range + 10)                               // jmp back to push edi
			.Mark("hundred")
			.Bytes(BitConverter.GetBytes(100))
			.Build();
		return new Hook("Hook.Tackle", sites.Range, CodeBuilder.JumpPatch(sites.Range, cave, 10), cave, bytes);
	}

	public static TestKey TackleTestKey(int percent, int texts, int stride) =>
		new(TackleKey, TackleState, percent, PatchOptions.MinTackle, PatchOptions.MaxTackle, texts, stride, TackleStep);

	public static TestKey SprintTurnTestKey(int degrees, int texts, int stride) =>
		new(SprintTurnKey, SprintTurnState, degrees, PatchOptions.MinSprintTurn, PatchOptions.MaxSprintTurn, texts, stride, SprintTurnStep);

	public static TestKey ShotPowerTestKey(int percent, int texts, int stride) =>
		new(ShotPowerKey, ShotPowerState, percent, PatchOptions.MinShotPower, PatchOptions.MaxShotPower, texts, stride);

	public static TestKey ShotAccuracyTestKey(int percent, int texts, int stride) =>
		new(ShotAccuracyKey, ShotAccuracyState, percent, Math.Max(TestKeyStep, PatchOptions.MinShotAccuracy), PatchOptions.MaxShotAccuracy, texts, stride);   // 0 is the "not set" value

	/// <summary>
	/// Test keys, through Kitserver's kload.dll as the close dribbling switch: the cave starts with the set-up (called
	/// from the kick function's entry until done), which registers a Present hook. On every frame, each key pressed
	/// changes its percent; the last one changed shows for a moment, in yellow under the close dribbling message.
	/// </summary>
	public static byte[] TestKeys(int cave, FreeKickSites sites, IReadOnlyList<TestKey> keys)
	{
		int state = sites.State, until = state + UntilState, drawText = state + DrawTextState, shown = state + ShownState;
		byte[] Addr(int a) => BitConverter.GetBytes(a);
		static byte[] Ascii(string s) => [.. System.Text.Encoding.ASCII.GetBytes(s), 0];

		var code = new CodeBuilder(cave)
			// set-up (cdecl, no argument)
			.Bytes([0xC6, 0x05, .. Addr(state + SetUpState), 0x01])    // mov byte [set up],1
			.Bytes(0x53)                                            // push ebx
			.AddressOf([0x68], "kload")                             // push "kload.dll"
			.Bytes([0xFF, 0x15], sites.ModuleHandleImport)          // call [GetModuleHandleA]
			.Bytes(0x85, 0xC0)                                      // test eax,eax
			.Jump(0x74, "setUpDone")                                // je setUpDone          ; no Kitserver
			.Bytes(0x8B, 0xD8)                                      // mov ebx,eax
			.AddressOf([0x68], "drawTextName")                      // push "KDrawText"
			.Bytes(0x53)                                            // push ebx
			.Bytes([0xFF, 0x15], sites.ProcAddressImport)           // call [GetProcAddress]
			.Bytes(0x85, 0xC0)                                      // test eax,eax
			.Jump(0x74, "setUpDone")                                // je setUpDone
			.Bytes([0xA3], drawText)                                // mov [KDrawText],eax
			.AddressOf([0x68], "hookFunction")                      // push "HookFunction"
			.Bytes(0x53)                                            // push ebx
			.Bytes([0xFF, 0x15], sites.ProcAddressImport)           // call [GetProcAddress]
			.Bytes(0x85, 0xC0)                                      // test eax,eax
			.Jump(0x74, "setUpDone")                                // je setUpDone
			.AddressOf([0x68], "present")                           // push present
			.Bytes(0x6A, 0x03)                                      // push 3                ; hk_D3D_Present
			.Bytes(0xFF, 0xD0)                                      // call eax              ; HookFunction
			.Bytes(0x83, 0xC4, 0x08)                                // add esp,8
			.Mark("setUpDone")
			.Bytes(0x5B, 0xC3)                                      // pop ebx ; ret
																	// Present hook (stdcall, 5 arguments), on every frame
			.Mark("present");
		for (int k = 0; k < keys.Count; k++)
		{
			var key = keys[k];
			code.Bytes(0x6A, key.Key)                               // push key
				.Bytes([0xFF, 0x15], sites.KeyStateImport)          // call [GetAsyncKeyState]
				.Bytes(0xA8, 0x01)                                  // test al,1             ; pressed since last call
				.Jump(0x74, $"next{k}")                             // je next
				.Bytes([0x0F, 0xB7, 0x05], state + key.State)       // movzx eax,word [percent]
				.Bytes(0x85, 0xC0)                                  // test eax,eax
				.Jump(0x75, $"step{k}")                             // jne step
				.Bytes([0xB8], key.Default)                         // mov eax,default
				.Mark($"step{k}")
				.Bytes(0x83, 0xC0, (byte)key.Step)                  // add eax,step
				.Bytes([0x3D], key.Max)                             // cmp eax,max
				.Jump(0x7E, $"stored{k}")                           // jle stored
				.Bytes([0xB8], key.Min)                             // mov eax,min
				.Mark($"stored{k}")
				.Bytes([0x66, 0xA3], state + key.State)             // mov [percent],ax
				.Bytes([0xC6, 0x05, .. Addr(shown), (byte)k])      // mov byte [shown],k
				.Bytes([0xFF, 0x15], sites.TickCountImport)         // call [GetTickCount]
				.Bytes([0x05], SwitchMessageMs)                     // add eax,SwitchMessageMs
				.Bytes([0xA3], until)                               // mov [until],eax
				.Mark($"next{k}");
		}
		code.Bytes([0xFF, 0x15], sites.TickCountImport)             // call [GetTickCount]
			.Bytes([0x3B, 0x05], until)                             // cmp eax,[until]
			.Jump(0x72, "showKey")                                  // jb showKey
			.Bytes(0xC2, 0x14, 0x00)                                // ret 0x14             ; nothing to show
			.Mark("showKey")
			.Bytes([0x0F, 0xB6, 0x0D], shown);                      // movzx ecx,byte [shown]
		for (int k = 0; k < keys.Count; k++)
		{
			var key = keys[k];
			code.Bytes(0x83, 0xF9, (byte)k)                         // cmp ecx,k
				.Jump(0x75, $"notShown{k}")                         // jne notShown
				.Bytes([0x0F, 0xB7, 0x05], state + key.State)       // movzx eax,word [percent]
				.Bytes(0x6A, (byte)key.Step, 0x59)                  // push step ; pop ecx
				.Bytes(0x33, 0xD2, 0xF7, 0xF1)                      // xor edx,edx ; div ecx  ; percent / step
				.Bytes([0x69, 0xC0], key.Stride)                    // imul eax,eax,stride
				.Bytes([0x05], key.Texts)                           // add eax,texts         ; texts[0] = 0 %
				.JumpTo("draw")                                     // jmp draw              ; near: more keys than a short jump spans
				.Mark($"notShown{k}");
		}
		return code.Jump(0xEB, "presentDone")                       // jmp presentDone
			.Mark("draw")
			.Bytes(0x6A, 0x01)                                      // push 1                ; absolute (640 x 480)
			.Bytes(0x50)                                            // push eax              ; text
			.Bytes(0x6A, 0x0C)                                      // push 12               ; font size
			.Bytes([0x68], unchecked((int)0xFFFFE040))              // push yellow
			.Bytes([0x68], BitConverter.ToInt32(BitConverter.GetBytes(64f)))   // push y
			.Bytes([0x68], BitConverter.ToInt32(BitConverter.GetBytes(10f)))   // push x
			.Bytes([0xFF, 0x15], drawText)                          // call [KDrawText]
			.Bytes(0x83, 0xC4, 0x18)                                // add esp,24
			.Mark("presentDone")
			.Bytes(0xC2, 0x14, 0x00)                                // ret 0x14
			.Mark("kload").Bytes(Ascii("kload.dll"))
			.Mark("drawTextName").Bytes(Ascii("KDrawText"))
			.Mark("hookFunction").Bytes(Ascii("HookFunction"))
			.Build();
	}

	/// <summary>Test key texts: one per percent step from 0 %, each padded to the same length (stride).</summary>
	public static (byte[] Bytes, int Stride) TestKeyTexts(IReadOnlyList<string> texts)
	{
		int stride = texts.Max(s => s.Length) + 1;
		return ([.. texts.SelectMany(s => System.Text.Encoding.ASCII.GetBytes(s).Concat(new byte[stride - s.Length]))], stride);
	}

	/// <summary>
	/// Shot power below which the game's powers are left alone: the lowest base of its shot kinds (0xC0).
	/// </summary>
	public const int ShotPowerPivot = 0xC0;

	/// <summary>
	/// Shot power: every shot's power above <see cref="ShotPowerPivot"/> is scaled to a percent, at the shot
	/// function's entry (the power argument), so a short press sends the ball less high. The percent is the one set
	/// by F3 (with <paramref name="testKeys"/>: the state of <see cref="TestKeys"/>), else <paramref name="percent"/>.
	/// Shots from the set piece's call (<see cref="ShotSites.SetPieceReturn"/>, or <paramref name="freeKickReturn"/>
	/// through the free kick cave) keep their power. The replaced 9 bytes are replayed.
	/// </summary>
	/// <summary>
	/// Bytes after the human team scores (<see cref="ShotSites.HumanScores"/>, 2 bytes): the direction asked (word) and
	/// whether the current shot comes from a set piece (byte), both written by <see cref="ShotPower"/>.
	/// </summary>
	public const int AskedOffset = 2, SetPieceOffset = 4;

	public static Hook ShotPower(int cave, ShotSites sites, int percent, int freeKickReturn = 0, FreeKickSites? testKeys = null)
	{
		var code = new CodeBuilder(cave)
			.Bytes(0x8B, 0x44, 0x24, 0x0C)                          // mov eax,[esp+0xC]    ; direction asked
			.Bytes([0x66, 0xA3], sites.HumanScores + AskedOffset)   // mov [asked],ax       ; for ShotAccuracy
			.Bytes([0xC6, 0x05, .. BitConverter.GetBytes(sites.HumanScores + SetPieceOffset), 0x01])   // mov byte [set piece],1
			.Bytes(0x8B, 0x04, 0x24)                                // mov eax,[esp]        ; return address
			.Bytes([0x3D], sites.SetPieceReturn)                    // cmp eax,set piece
			.Jump(0x74, "original");                                // je original
		if (freeKickReturn != 0)
			code.Bytes([0x3D], freeKickReturn)                      // cmp eax,set piece through the free kick cave
				.Jump(0x74, "original");                            // je original
		code.Bytes([0xC6, 0x05, .. BitConverter.GetBytes(sites.HumanScores + SetPieceOffset), 0x00]);   // mov byte [set piece],0
																										// shooter of a team not controlled by a human (see EmitHumanTeams): the game's power
		code.Bytes(0x8B, 0x54, 0x24, 0x04)                          // mov edx,[esp+4]      ; player
			.Bytes(0x0F, 0xB6, 0x4A, 0x12, 0x83, 0xE1, 0x01)        // movzx ecx,byte [edx+0x12] ; and ecx,1 ; team
			.Bytes([0x80, 0xB9, .. BitConverter.GetBytes(sites.HumanScores), HumanScore])   // cmp byte [ecx+scores],HumanScore
			.Jump(0x72, "original");                                // jb original
		code.Bytes(0x8B, 0x44, 0x24, 0x08)                          // mov eax,[esp+8]      ; power
			.Bytes([0x2D], ShotPowerPivot)                          // sub eax,pivot
			.Jump(0x7E, "original");                                // jle original
		if (testKeys != null)
			code.Bytes([0x0F, 0xB7, 0x0D], testKeys.State + ShotPowerState)   // movzx ecx,word [percent]
				.Bytes(0x85, 0xC9)                                  // test ecx,ecx
				.Jump(0x75, "percentSet")                           // jne percentSet
				.Bytes([0xB9], percent)                             // mov ecx,percent       ; from the patcher
				.Mark("percentSet")
				.Bytes(0x0F, 0xAF, 0xC1);                           // imul eax,ecx
		else
			code.Bytes(0x6B, 0xC0, (byte)percent);                  // imul eax,eax,percent
		var bytes = code
			.Bytes(0x99, 0x6A, 0x64, 0x59, 0xF7, 0xF9)              // cdq ; push 100 ; pop ecx ; idiv ecx
			.Bytes([0x05], ShotPowerPivot)                          // add eax,pivot
			.Bytes(0x89, 0x44, 0x24, 0x08)                          // mov [esp+8],eax
			.Mark("original")
			.Bytes(0x83, 0xEC, 0x14)                                // original: sub esp,0x14
			.Bytes([0xD9, 0x05], sites.Float)                       // original: fld dword [...]
			.JumpTo(sites.Entry + 9)                                // jmp back
			.Build();
		return new Hook("Hook.ShotPower", sites.Entry, CodeBuilder.JumpPatch(sites.Entry, cave, 9), cave, bytes);
	}

	/// <summary>
	/// Carrier turn, first site (<c>push 100h</c> before the turn of the facing, 5 bytes at <c>sites.First - 1</c>): pushes the step
	/// for the ball carrier and the game's own 0x100 for every other player. ECX and the flags are free there (the call follows).
	/// </summary>
	public static Hook CarrierTurnPush(int cave, CarrierTurnSites sites, int step)
	{
		int entry = sites.First - 1;
		var code = new CodeBuilder(cave)
			.Bytes(0x8A, 0x0E)                                  // mov cl,[esi]            ; this player's id
			.Bytes([0x3A, 0x0D], sites.Carrier)                 // cmp cl,[carrier id]
			.Jump(0x75, "other")                                // jne other
			.Bytes([0x68], step)                                // push step               ; the carrier: the option's step
			.JumpTo(entry + 5)                                  // back after the replaced push
			.Mark("other")
			.Bytes([0x68], GameCarrierTurnStep)                 // push 0x100              ; the others: the game's step
			.JumpTo(entry + 5)
			.Build();
		return new Hook("Hook.CarrierTurn", entry, CodeBuilder.JumpPatch(entry, cave, 5), cave, code);
	}

	/// <summary>
	/// Carrier turn, second site (<c>add ecx,100h</c>, 6 bytes at <c>sites.Second - 2</c>, the step of another with-ball path): adds the
	/// step for the ball carrier and 0x100 for the others. EDX and the flags are free there (EDX is loaded again, a test follows).
	/// </summary>
	public static Hook CarrierTurnAdd(int cave, CarrierTurnSites sites, int step)
	{
		int entry = sites.Second - 2;
		var code = new CodeBuilder(cave)
			.Bytes(0x8A, 0x16)                                  // mov dl,[esi]            ; this player's id
			.Bytes([0x3A, 0x15], sites.Carrier)                 // cmp dl,[carrier id]
			.Jump(0x75, "other")                                // jne other
			.Bytes([0x81, 0xC1], step)                          // add ecx,step            ; the carrier: the option's step
			.JumpTo(entry + 6)                                  // back after the replaced add
			.Mark("other")
			.Bytes([0x81, 0xC1], GameCarrierTurnStep)           // add ecx,0x100           ; the others: the game's step
			.JumpTo(entry + 6)
			.Build();
		return new Hook("Hook.CarrierTurn", entry, CodeBuilder.JumpPatch(entry, cave, 6), cave, code);
	}

	/// <summary>
	/// Box cut: replaces the game's dice for a light foul (score under 20) in the fouler's own box. The game drew rand(0..98) against the
	/// referee's box byte and, when the byte was below the draw or the score below 9, took 10 off; the cave takes off a fixed cut
	/// clamp(((110 - byte) * 9 + 40) / 80, 0, 9) instead (byte 30 gives 9, 110 gives 0), so the referee decides, not the dice.
	/// Hook on the dice (29 bytes from the <c>push 63h</c>), back on the game's <c>mov [esp+0x40],edi</c>. Validated in game on 2026-12-03
	/// (research/patches.json: box-cut): Mario, a score of 15 in the box added 6 to the foul total.
	/// </summary>
	public static Hook BoxCut(int cave, BoxCutSites sites)
	{
		int entry = sites.Entry;
		var code = new CodeBuilder(cave)
			.Bytes(0x83, 0xC4, 0x04)                            // add esp,4               ; the argument pushed for the record call
			.Bytes(0x8B, 0xF0)                                  // mov esi,eax             ; the referee record + 0x3E (the game kept it in esi)
			.Bytes(0x0F, 0xB6, 0x56, 0x12)                      // movzx edx,byte [esi+0x12] ; the box byte (record + 0x50)
			.Bytes([0xB9], 110)                                 // mov ecx,110
			.Bytes(0x2B, 0xCA)                                  // sub ecx,edx
			.Bytes(0x8D, 0x0C, 0xC9)                            // lea ecx,[ecx+ecx*8]     ; * 9
			.Bytes(0x83, 0xC1, 0x28)                            // add ecx,40
			.Jump(0x79, "positive")                             // jns positive
			.Bytes(0x33, 0xC9)                                  // xor ecx,ecx             ; a box byte above 110: no cut
			.Mark("positive")
			.Bytes(0x8B, 0xC1)                                  // mov eax,ecx
			.Bytes(0x33, 0xD2)                                  // xor edx,edx
			.Bytes([0xB9], 80)                                  // mov ecx,80
			.Bytes(0xF7, 0xF1)                                  // div ecx                 ; the cut
			.Bytes(0x83, 0xF8, 0x09)                            // cmp eax,9
			.Jump(0x7E, "capped")                               // jle capped
			.Bytes([0xB8], 9)                                   // mov eax,9
			.Mark("capped")
			.Bytes(0x2B, 0xF8)                                  // sub edi,eax             ; the score loses the cut
			.JumpTo(entry + ExeLocator.BoxDiceLength)           // jmp: the game's mov [esp+0x40],edi
			.Build();
		return new Hook("Hook.RefereeBoxCut", entry, CodeBuilder.JumpPatch(entry, cave, ExeLocator.BoxDiceLength), cave, code);
	}

	/// <summary>
	/// Penalty yellow: a foul of type 0 that stands and whose point (the fouled player's position) is in the fouler's own box is given at
	/// once (no advantage check) and gets at least a yellow: the result is raised to 3 and the fouler's foul total to the yellow limit
	/// (to the second yellow limit when he is already booked, which sends him off). Hook on the end of the card decision
	/// (<c>cmp byte [mode],5</c>, 7 bytes, run again at the end of the cave). Validated in game on 2026-12-03 (research/patches.json:
	/// penalty-yellow): fouls in the box gave a yellow and a total of 50 (Mario); the second yellow was not shown.
	/// </summary>
	public static Hook PenaltyYellow(int cave, PenaltyYellowSites sites)
	{
		int entry = sites.Entry;
		var code = new CodeBuilder(cave)
			.Bytes([0x80, 0x3D], sites.Mode).Bytes(0x05)        // cmp byte [mode],5       ; game mode 5: no cards
			.Jump(0x74, "done")                                 // je done
			.Bytes([0x80, 0x3D], sites.Type).Bytes(0x00)        // cmp byte [foul type],0  ; type 0 only
			.Jump(0x75, "done")                                 // jne done
			.Bytes(0x51)                                        // push ecx                ; CL: the fouler is already booked
			.Bytes([0xFF, 0x35], sites.FoulZ)                   // push dword [z]          ; the foul point
			.Bytes([0xFF, 0x35], sites.FoulX)                   // push dword [x]
			.CallTo(sites.BoxTest)                              // call box test           ; which box the point is in
			.Bytes(0x83, 0xC4, 0x08)                            // add esp,8
			.Bytes(0x8B, 0x54, 0x24, 0x38)                      // mov edx,[esp+0x38]      ; the fouler (arg 1), ecx being pushed
			.Bytes(0x0F, 0xBF, 0x52, 0x14)                      // movsx edx,word [edx+0x14] ; his side
			.Bytes(0xF7, 0xDA)                                  // neg edx
			.Bytes(0x3B, 0xC2)                                  // cmp eax,edx             ; in his own box?
			.Bytes(0x59)                                        // pop ecx                 ; flags are kept
			.Jump(0x75, "done")                                 // jne done
			.Bytes([0xC6, 0x05], sites.Advantage).Bytes(0x00)   // mov byte [advantage],0  ; no advantage check
			.Bytes([0xC6, 0x05], sites.Given).Bytes(0x01)       // mov byte [given],1      ; the foul is given at once
			.Bytes(0x83, 0xFB, 0x03)                            // cmp ebx,3
			.Jump(0x7D, "done")                                 // jge done                ; already a yellow or a red
			.Bytes([0xBB], 3)                                   // mov ebx,3               ; at least a yellow
			.Bytes(0x84, 0xC9)                                  // test cl,cl
			.Jump(0x75, "booked")                               // jnz booked
			.Bytes(0x0F, 0xBF, 0x44, 0x24, 0x26)                // movsx eax,word [esp+0x26] ; the yellow limit of the foul total
			.Jump(0xEB, "limit")                                // jmp limit
			.Mark("booked")
			.Bytes(0x0F, 0xBF, 0x44, 0x24, 0x28)                // movsx eax,word [esp+0x28] ; the second yellow limit
			.Mark("limit")
			.Bytes(0x66, 0x3B, 0xF0)                            // cmp si,ax
			.Jump(0x7D, "done")                                 // jge done
			.Bytes(0x8B, 0xF0)                                  // mov esi,eax             ; the total reaches the limit
			.Mark("done")
			.Bytes([0x80, 0x3D], sites.Mode).Bytes(0x05)        // cmp byte [mode],5       ; the replaced instruction (its jz follows)
			.JumpTo(entry + 7)                                  // jmp back
			.Build();
		return new Hook("Hook.PenaltyYellow", entry, CodeBuilder.JumpPatch(entry, cave, 7), cave, code);
	}

	/// <summary>The game's carrier turn step per frame (0x100, 1.4 degrees), still used by the players without the ball.</summary>
	public const int GameCarrierTurnStep = 0x100;

	/// <summary>The carrier's turn step per frame for an angle in degrees, in 1/65536 of a turn (the game's: 0x100, 1.4 degrees).</summary>
	public static int CarrierTurnStep(int degrees) => (int)Math.Round(degrees * 65536 / 360.0);

	/// <summary>The game's fixed drop of the defensive line, in pitch units (about 11 m).</summary>
	public const int DefenceLineGameDrop = 0xA00;

	/// <summary>What is left of that drop once <paramref name="percent"/> % of it is taken off: 100 % -> 0, 50 % -> 0x500.</summary>
	public static int DefenceLineDrop(int percent) => (int)Math.Round(DefenceLineGameDrop * (100 - percent) / 100.0);

	/// <summary>Off-ball pace: what a player placing himself may always run at, in speed units (about 1100 per m/s, so 1.4 m/s).</summary>
	public const int OffBallPaceBase = 0x600;

	/// <summary>The share of the distance to his place that is added to <see cref="OffBallPaceBase"/>, in 1/256 (100 % -> 256).</summary>
	public static int OffBallPaceScale(int percent) => percent * 256 / 100;

	/// <summary>The player modes left alone: the full-backs' overlaps (9 and 0x0A) and the run beyond the last line (0x0F).</summary>
	private const byte PaceRunModeFirst = 9;

	/// <summary>The first forward role (+0x10): the forwards are not capped while their side has the ball deep in the other half.</summary>
	private const byte PaceFreeRoleFirst = 0x18;

	/// <summary>How far into the half a side attacks the ball must be for its forwards to run freely, in pitch units (the goal line is at about 12000: some 30 m from it).</summary>
	private const int PaceFreeBallDepth = 0x1400;

	/// <summary>
	/// Leaves ECX = the cap on the speed of the player at [<paramref name="player"/>] (a ModRM r/m: 6 = esi, 0 = eax), or jumps to
	/// <paramref name="skip"/> when the game is not in open play (restart state not 0), he is not placing himself (state 7) or is on one of the runs: ECX = 0x600 + (|dx| + |dz|) x
	/// scale / 256, dx and dz being the distance to the target (+0x6C, +0x70) from the position (+0xE0, +0xE8). Uses ECX, the x87
	/// stack and 4 bytes below ESP.
	/// </summary>
	private static CodeBuilder OffBallPaceCap(CodeBuilder code, OffBallPaceSites sites, byte player, int percent, string skip) => code
		// a defender (role 1-7) whose side defends is left alone while the ball is in the half he defends: capped, the centre-backs
		// jogged back at a winger running at them, their place moving away with the retreating line (issue #118)
		.Bytes(0x8A, (byte)(0x48 | player), 0x10)                           // mov cl,[player+0x10] ; the role
		.Bytes(0xFE, 0xC9)                                                  // dec cl
		.Bytes(0x80, 0xF9, 0x06)                                            // cmp cl,6
		.Jump(0x77, "forward")                                              // ja forward           ; not a defender (1-7)
		.Bytes(0x0F, 0xB6, (byte)(0x48 | player), 0x12)                    // movzx ecx,byte [player+0x12] ; the team
		.Bytes([0x80, 0xB9], sites.OtherSideHasBall).Bytes(0x00)           // cmp byte [ecx+other side has the ball],0
		.Jump(0x74, "forward")                                              // je forward           ; his side has the ball
		.Bytes([0x8B, 0x0D], sites.Ball)                                    // mov ecx,[ball]
		.Bytes(0x85, 0xC9)                                                  // test ecx,ecx
		.Jump(0x74, "forward")                                              // jz forward
		.Bytes(0xD9, 0x41, 0x10)                                            // fld dword [ecx+0x10] ; the ball's x
		.Bytes(0xDE, (byte)(0x48 | player), 0x14)                           // fimul word [player+0x14] ; x the way he attacks (1 or -1)
		.Bytes(0x83, 0xEC, 0x04, 0xDB, 0x1C, 0x24, 0x59)                    // sub esp,4 ; fistp dword [esp] ; pop ecx
		.Bytes(0x85, 0xC9)                                                  // test ecx,ecx
		.JumpNear(0x8C, skip)                                               // jl skip              ; the ball is in his half
		.Mark("forward")
		// a forward whose side has the ball deep in the half he attacks is left alone: capped, he jogged behind his place, which
		// moves away with the retreating last line, and nobody was in the box for a cross from a wing (issue #64)
		.Bytes(0x80, (byte)(0x78 | player), 0x10, PaceFreeRoleFirst)       // cmp byte [player+0x10],0x18 ; the role
		.Jump(0x72, "capped")                                               // jb capped
		.Bytes(0x0F, 0xB6, (byte)(0x48 | player), 0x12)                    // movzx ecx,byte [player+0x12] ; the team
		.Bytes([0x80, 0xB9], sites.OtherSideHasBall).Bytes(0x00)           // cmp byte [ecx+other side has the ball],0
		.Jump(0x75, "capped")                                               // jne capped
		.Bytes([0x8B, 0x0D], sites.Ball)                                    // mov ecx,[ball]
		.Bytes(0x85, 0xC9)                                                  // test ecx,ecx
		.Jump(0x74, "capped")                                               // jz capped
		.Bytes(0xD9, 0x41, 0x10)                                            // fld dword [ecx+0x10] ; the ball's x
		.Bytes(0xDE, (byte)(0x48 | player), 0x14)                           // fimul word [player+0x14] ; x the way he attacks (1 or -1)
		.Bytes(0x83, 0xEC, 0x04, 0xDB, 0x1C, 0x24, 0x59)                    // sub esp,4 ; fistp dword [esp] ; pop ecx
		.Bytes([0x81, 0xF9], PaceFreeBallDepth)                             // cmp ecx,0x1400
		.JumpNear(0x8F, skip)                                               // jg skip
		.Mark("capped")
		// open play only: a corner, a free kick, a throw-in, a goal, half-time (restart state not 0) are left to the game (a free
		// kick taker was reported missing the ball with the cap on all the time)
		.Bytes([0x80, 0x3D], sites.RestartState).Bytes(0x00)               // cmp byte [restart],0
		.Jump(0x75, skip)                                                   // jne skip
		.Bytes(0x80, (byte)(0x78 | player), 0x16, 0x07)                    // cmp byte [player+0x16],7 ; placing himself
		.Jump(0x75, skip)                                                   // jne skip
		.Bytes(0x8A, (byte)(0x88 | player), 0xDD, 0x01, 0x00, 0x00)         // mov cl,[player+0x1DD] ; the mode
		.Bytes(0x80, 0xE9, PaceRunModeFirst)                                // sub cl,9
		.Bytes(0x80, 0xF9, 0x01)                                            // cmp cl,1             ; modes 9 and 0x0A
		.Jump(0x76, skip)                                                   // jbe skip
		.Bytes(0x80, 0xF9, 0x0F - PaceRunModeFirst)                         // cmp cl,6             ; mode 0x0F
		.Jump(0x74, skip)                                                   // je skip
		.Bytes(0xD9, (byte)(0x40 | player), 0x6C)                           // fld [player+0x6C]    ; target x
		.Bytes(0xD8, (byte)(0xA0 | player), 0xE0, 0x00, 0x00, 0x00)         // fsub [player+0xE0]   ; - position x
		.Bytes(0xD9, 0xE1)                                                  // fabs
		.Bytes(0xD9, (byte)(0x40 | player), 0x70)                           // fld [player+0x70]
		.Bytes(0xD8, (byte)(0xA0 | player), 0xE8, 0x00, 0x00, 0x00)         // fsub [player+0xE8]
		.Bytes(0xD9, 0xE1, 0xDE, 0xC1)                                      // fabs ; faddp
		.Bytes(0x83, 0xEC, 0x04, 0xDB, 0x1C, 0x24, 0x59)                    // sub esp,4 ; fistp dword [esp] ; pop ecx
		.Bytes([0x69, 0xC9], OffBallPaceScale(percent))                     // imul ecx,ecx,scale
		.Bytes(0xC1, 0xE9, 0x08)                                            // shr ecx,8
		.Bytes([0x81, 0xC1], OffBallPaceBase);                              // add ecx,0x600

	/// <summary>
	/// Off-ball pace, the animation's speed: a player placing himself (state 7) other than on a run gets the speed his running
	/// animation asks for (EDI) capped at 0x600 + <paramref name="percent"/> % of his distance to his place. The 5 replaced bytes are replayed.
	/// </summary>
	public static Hook OffBallPaceAnimation(int cave, OffBallPaceSites sites, int percent)
	{
		var bytes = OffBallPaceCap(new CodeBuilder(cave), sites, 6, percent, "done")
			.Bytes(0x3B, 0xF9)                                              // cmp edi,ecx
			.Jump(0x7E, "done")                                             // jle done
			.Bytes(0x8B, 0xF9)                                              // mov edi,ecx
			.Mark("done")
			.Bytes(0x8B, 0x4E, 0x04, 0x33, 0xD2)                            // original: mov ecx,[esi+4] ; xor edx,edx
			.JumpTo(sites.Animation + 5)
			.Build();
		return new Hook("Hook.OffBallPace", sites.Animation, CodeBuilder.JumpPatch(sites.Animation, cave, 5), cave, bytes);
	}

	/// <summary>
	/// Off-ball pace, the speed stepped towards: at the entry of the function moving the running speed towards a speed (player,
	/// speed aimed at, step), the speed aimed at is capped the same way for a player of the array placing himself. The 6 replaced
	/// bytes (jmp [pointer]) are replayed, and the 6th byte of the entry becomes a nop.
	/// </summary>
	public static Hook OffBallPaceMover(int cave, OffBallPaceSites sites, int percent)
	{
		const int player = 0, arguments = 0x0C, aimed = 0x10;                // esp + 0xC = the player once eax and ecx are saved
		var code = new CodeBuilder(cave)
			.Bytes(0x50, 0x51)                                              // push eax ; push ecx
			.Bytes(0x8B, 0x44, 0x24, arguments)                             // mov eax,[esp+0xC]    ; the player
			.Bytes([0x3D], sites.Players)                                   // cmp eax,players
			.JumpNear(0x82, "done")                                         // jb done
			.Bytes([0x3D], sites.Players + 23 * 0x240)                      // cmp eax,players + 23 * 0x240
			.JumpNear(0x83, "done");                                        // jae done
		var bytes = OffBallPaceCap(code, sites, player, percent, "done")
			.Bytes(0x3B, 0x4C, 0x24, aimed)                                 // cmp ecx,[esp+0x10]   ; the speed aimed at
			.Jump(0x7D, "done")                                             // jge done
			.Bytes(0x89, 0x4C, 0x24, aimed)                                 // mov [esp+0x10],ecx
			.Mark("done")
			.Bytes(0x59, 0x58)                                              // pop ecx ; pop eax
			.Bytes([0xFF, 0x25], sites.MoverPointer)                        // original: jmp [pointer]
			.Build();
		return new Hook("Hook.OffBallPace", sites.Mover, CodeBuilder.JumpPatch(sites.Mover, cave, 6), cave, bytes);
	}

	/// <summary>The running animations a capped player gets a jog or a walk for: the starts 182, 191, 696, 704 and 692, and the runs 196, 194, 43, 197, 195 and 45.</summary>
	public static readonly ushort[] OffBallPaceRuns = [182, 191, 696, 704, 692, 196, 194, 43, 197, 195, 45];

	/// <summary>The game's jog after a goal (a loop of 48 frames, about 3 m/s) and its walk at the end of a match (a loop, about 1.5 m/s).</summary>
	public const ushort OffBallPaceJog = 1030, OffBallPaceWalk = 1166;

	/// <summary>Caps under which a capped player jogs (3.3 m/s) or walks (1.75 m/s) instead of running, in speed units (about 1100 per m/s).</summary>
	public const int OffBallPaceJogBelow = 0xE00, OffBallPaceWalkBelow = 0x780;

	/// <summary>
	/// Off-ball pace, the animation: at the entry of the function starting an animation (animation struct, id, start frame), a
	/// running animation (<see cref="OffBallPaceRuns"/>) asked for a player of the array whom the cap holds becomes the game's
	/// jog (cap under <see cref="OffBallPaceJogBelow"/>) or walk (under <see cref="OffBallPaceWalkBelow"/>): the game takes the
	/// speed from the animation, so the feet follow the body instead of running on the spot. When the player already plays that
	/// jog or walk, the call returns at once (restarted at every request, it stood still at its first frame). The cap is the
	/// pace's, so the higher the percent, the fewer players jog or walk. The 5 replaced bytes (mov ax,[esp+8]) are replayed.
	/// Validated in game on 2026-12-10 (research/patches.json on research/sliding: trotcap75).
	/// </summary>
	public static Hook OffBallPaceTrot(int cave, OffBallPaceSites sites, int percent)
	{
		const int animation = 0x14, id = 0x18;                              // esp + 0x14 / 0x18 once eax, ecx, edx and esi are saved
		var code = new CodeBuilder(cave)
			.Bytes(0x50, 0x51, 0x52, 0x56)                                  // push eax ; push ecx ; push edx ; push esi
			.Bytes(0x0F, 0xB7, 0x44, 0x24, id);                             // movzx eax,word [esp+0x18] ; the id asked
		foreach (var run in OffBallPaceRuns)
			code.Bytes([0x66, 0x3D, (byte)run, (byte)(run >> 8)])            // cmp ax,run
				.Jump(0x74, "run");                                         // je run
		code.JumpTo("out")                                                  // jmp out
			.Mark("run")
			.Bytes(0x8B, 0x54, 0x24, animation)                             // mov edx,[esp+0x14]   ; the animation struct
			.Bytes([0xBE], sites.Players + 0x240)                           // mov esi,player 1
			.Bytes([0xB9], 22)                                              // mov ecx,22
			.Mark("find")
			.Bytes(0x39, 0x56, 0x04)                                        // cmp [esi+4],edx      ; his animation?
			.Jump(0x74, "player")                                           // je player
			.Bytes([0x81, 0xC6], 0x240)                                     // add esi,0x240
			.Bytes(0x49)                                                    // dec ecx
			.Jump(0x75, "find")                                             // jnz find
			.JumpTo("out")                                                  // jmp out
			.Mark("player");
		var bytes = OffBallPaceCap(code, sites, 6, percent, "out")
			.Bytes([0x81, 0xF9], OffBallPaceWalkBelow)                      // cmp ecx,0x780
			.Jump(0x73, "jog")                                              // jae jog
			.Bytes([0x66, 0xB8, OffBallPaceWalk & 0xFF, OffBallPaceWalk >> 8]) // mov ax,1166
			.Jump(0xEB, "asked")                                            // jmp asked
			.Mark("jog")
			.Bytes([0x81, 0xF9], OffBallPaceJogBelow)                       // cmp ecx,0xE00
			.Jump(0x73, "out")                                              // jae out
			.Bytes([0x66, 0xB8, OffBallPaceJog & 0xFF, OffBallPaceJog >> 8])  // mov ax,1030
			.Mark("asked")
			.Bytes(0x66, 0x89, 0x44, 0x24, id)                              // mov [esp+0x18],ax    ; the id asked
			.Bytes(0x66, 0x39, 0x42, 0x30)                                  // cmp [edx+0x30],ax    ; already playing it?
			.Jump(0x75, "out")                                              // jne out
			.Bytes(0x5E, 0x5A, 0x59, 0x58, 0xC3)                            // pop esi ; pop edx ; pop ecx ; pop eax ; ret
			.Mark("out")
			.Bytes(0x5E, 0x5A, 0x59, 0x58)                                  // pop esi ; pop edx ; pop ecx ; pop eax
			.Bytes(0x66, 0x8B, 0x44, 0x24, 0x08)                            // original: mov ax,[esp+8]
			.JumpTo(sites.AnimStart + 5)
			.Build();
		return new Hook("Hook.OffBallPace", sites.AnimStart, CodeBuilder.JumpPatch(sites.AnimStart, cave, 5), cave, bytes);
	}

	/// <summary>The pad reader's limit for a dead zone in % of the axis (127 from the centre): 18 % -> 23, the game's 29 % -> 37.</summary>
	public static byte StickDeadZoneLimit(int percent) => (byte)Math.Round(percent * 127 / 100.0);

	/// <summary>Set piece aim: stick magnitudes (0-8) under this one leave the aim alone.</summary>
	public const int SetPieceAimFloor = 3;

	/// <summary>Length of the set piece aim code replaced by the hook (see <see cref="StickDeadZoneSites.Aims"/>).</summary>
	public const int SetPieceAimLength = 22;

	/// <summary>Length of the goal kick aim code replaced by the hook (see <see cref="StickDeadZoneSites.GoalKickAims"/>).</summary>
	public const int GoalKickAimLength = 25;

	/// <summary>
	/// Corner, free kick and goal kick aims: instead of a fixed step per frame (0x40, 0x80 for goal kicks) as soon as the
	/// stick leans right or left, the aim ignores a push under <see cref="SetPieceAimFloor"/> (of 8) and then turns by the
	/// magnitude squared (doubled for goal kicks), up to the game's step at full push. Validated in game.
	/// </summary>
	public static Hook SetPieceAim(int cave, int site, bool goalKick = false)
	{
		int length = goalKick ? GoalKickAimLength : SetPieceAimLength;
		var bytes = StickStep(new CodeBuilder(cave)
				.Bytes(0x0F, 0xB6, 0x8E, 0x01, 0x01, 0x00, 0x00))   // movzx ecx,byte [esi+0x101] ; stick magnitude 0-8
			.Bytes(goalKick ? [0xD1, 0xE1] : [])                    // shl ecx,1               ; goal kicks: up to 0x80
			.Bytes(0x84, 0xC0)                                      // test al,al              ; right bit
			.Jump(0x79, "left")                                     // jns left
			.Bytes(0x01, 0x8E, 0xA0, 0x00, 0x00, 0x00)              // add [esi+0xA0],ecx
			.Mark("left")
			.Bytes(0xA8, 0x20)                                      // test al,0x20            ; left bit
			.Jump(0x74, "done")                                     // jz done
			.Bytes(0x29, 0x8E, 0xA0, 0x00, 0x00, 0x00)              // sub [esi+0xA0],ecx
			.Mark("done")
			.JumpTo(site + length)                                  // jmp back (ecx is free: a call follows)
			.Build();
		return new Hook("Hook.StickDeadZone", site, CodeBuilder.JumpPatch(site, cave, length), cave, bytes);
	}

	/// <summary>
	/// ecx = stick magnitude (0-8) → ecx = step (0-64): 0 under <see cref="SetPieceAimFloor"/>, then the magnitude squared.
	/// A magnitude of 0 with a direction bit set comes from the D-pad or the keyboard (the stick table only holds the
	/// analog stick, and its centre zone clears the bits too): full step, as in the game.
	/// </summary>
	private static CodeBuilder StickStep(CodeBuilder code) => code
		.Bytes(0x85, 0xC9)                                          // test ecx,ecx
		.Jump(0x75, "analog")                                       // jnz analog
		.Bytes(0xB1, 0x08)                                          // mov cl,8                ; D-pad: full step
		.Mark("analog")
		.Bytes(0x83, 0xF9, SetPieceAimFloor)                        // cmp ecx,floor
		.Jump(0x73, "push")                                         // jae push
		.Bytes(0x31, 0xC9)                                          // xor ecx,ecx
		.Mark("push")
		.Bytes(0x0F, 0xAF, 0xC9);                                   // imul ecx,ecx            ; 9 .. 64 = 0x40

	/// <summary>Length of the ball placement code replaced by the hook: test bl,bl ; mov edi,-0x40.</summary>
	public const int BallPlacementLength = 7;

	/// <summary>
	/// Training free kick ball placement: the ball moves by 0x40 per frame for each stick direction bit, whatever the push.
	/// The hook sets edi (the game's -0x40) to minus the step of the most pushed stick of the 8 pads
	/// (see <see cref="StickStep"/>); the two "+0x40" moves become "-edi" (<see cref="BallPlacementPlus"/>). Validated in game.
	/// </summary>
	public static Hook BallPlacement(int cave, int site, int stickTable)
	{
		var bytes = StickStep(new CodeBuilder(cave)
			.Bytes(0x31, 0xC9)                                      // xor ecx,ecx
			.Bytes([0xBA], stickTable + 2)                          // mov edx,magnitudes
			.Mark("pad")
			.Bytes(0x0F, 0xB6, 0x02)                                // movzx eax,byte [edx]
			.Bytes(0x39, 0xC8)                                      // cmp eax,ecx
			.Jump(0x76, "next")                                     // jbe next
			.Bytes(0x89, 0xC1)                                      // mov ecx,eax
			.Mark("next")
			.Bytes(0x83, 0xC2, 0x04)                                // add edx,4
			.Bytes([0x81, 0xFA], stickTable + 2 + 8 * 4)            // cmp edx,end             ; 8 pads
			.Jump(0x72, "pad"))                                     // jb pad
			.Bytes(0x89, 0xCF, 0xF7, 0xDF)                          // mov edi,ecx ; neg edi
			.Bytes(0x84, 0xDB)                                      // test bl,bl              ; replaced
			.JumpTo(site + BallPlacementLength)                     // jmp back (eax, ecx, edx are reloaded after)
			.Build();
		return new Hook("Hook.StickDeadZone", site, CodeBuilder.JumpPatch(site, cave, BallPlacementLength), cave, bytes);
	}

	/// <summary>"add word [position],0x40" (8 bytes) → "sub word [position],di ; nop": the same step as the minus moves.</summary>
	public static byte[] BallPlacementPlus(int position) => [0x66, 0x29, 0x3D, .. BitConverter.GetBytes(position), 0x90];

	/// <summary>
	/// Shot height above which the excess is scaled by <see cref="ShotAccuracy"/>. Plain shots leave at 13 to 35 (measured), so
	/// those keep their height; what is above is a miss drawn by the game (a shot under pressure leaves at 63). The pivot was 20
	/// until 1.36: it flattened every shot above it, the power and height players noticed the option took away.
	/// </summary>
	public const int ShotHeightPivot = 37;

	/// <summary>
	/// A lob is a shot whose shooter holds this button (L1) when the ball leaves (player+0xB0): its height is lowered to
	/// <see cref="LobHeight"/> % instead of being taken for an error (tested in game: a lob leaves at a height of 45 to
	/// 68, a shot at 13 to 35). With the speed cut alone (70 %, height 95 %) the lob went very high and short; at full
	/// speed and 75 % of the height it is flatter and carries (validated in game on 2026-11-30, research/patches.json: lob-flatter).
	/// </summary>
	public const int LobButton = 0x400;
	public const byte LobHeight = 75;

	/// <summary>
	/// Shot accuracy stat (7 bits, byte at this offset of a player's stats), the "Précis." / shot accuracy shown in game.
	/// Up to 75 the accuracy share is kept; above, it shrinks by 4 % a point (50 % at 88, 20 % at 95), never below
	/// <see cref="AccuracyFloor"/> %: a top striker under pressure no longer sends the ball into the stands. The game
	/// draws its misses, those under pressure included (0x545C20, 0x5B9CB1), against the shot technique at +0x12, which
	/// the patcher read by mistake until 1.26 (checked against the stats shown in game on 2026-11-15).
	/// </summary>
	public const int ShotAccuracyStat = 0x10;
	public const byte AccuracyFloor = 20;

	/// <summary>Shot power (+0x11, to check against the player screen) and shot technique (+0x12) stats, read by the super shot.</summary>
	public const int ShotPowerStat = 0x11, ShotTechniqueStat = 0x12;

	/// <summary>Points of shot technique below the star's, from which the ball's extra weight starts to grow (none at 75 for a star of 90).</summary>
	public const int StarRamp = 15;

	/// <summary>
	/// Shot accuracy: the shot function's "call kick" goes through here. For a team controlled by a human (see
	/// <see cref="EmitHumanTeams"/>), the gap between the direction asked (saved by <see cref="ShotPower"/>) and the
	/// direction after the game's random penalties is scaled to <paramref name="percent"/>, and so is the height
	/// above <see cref="ShotHeightPivot"/>. A shot from the weak foot (the game gives it a larger gap, always to the
	/// same side) keeps percent² / 100 instead: 25 % at 50 %. A lob (see <see cref="LobButton"/>) keeps its height
	/// and gets <paramref name="lobPower"/> % of its speed. Then the kick function is called as before. With the
	/// test key, F4's percent is used once set. Set pieces (flagged by <see cref="ShotPower"/>) keep the game's shot:
	/// with their height scaled down, free kicks could no longer clear the wall.
	/// </summary>
	public static Hook ShotAccuracy(int cave, ShotSites sites, int percent, FreeKickSites? testKeys = null, int lobPower = 100)
	{
		var code = new CodeBuilder(cave)
			.Bytes(0x8B, 0x54, 0x24, 0x04)                          // mov edx,[esp+4]      ; player
			.Bytes(0x0F, 0xB6, 0x4A, 0x12, 0x83, 0xE1, 0x01)        // movzx ecx,byte [edx+0x12] ; and ecx,1 ; team
			.Bytes([0x80, 0xB9, .. BitConverter.GetBytes(sites.HumanScores), HumanScore])   // cmp byte [ecx+scores],HumanScore
			.Jump(0x72, "game")                                     // jb game              ; AI: the game's shot
			.Bytes([0x80, 0x3D, .. BitConverter.GetBytes(sites.HumanScores + SetPieceOffset), 0x00])   // cmp byte [set piece],0
			.Jump(0x74, "human")                                    // je human
			.Mark("game")                                           // set pieces too: their height clears the wall
			.JumpTo(sites.KickEntry)                                // jmp kick function
			.Mark("human");
		// the percent stays on the stack: the arguments move 4 bytes up
		if (testKeys != null)
			code.Bytes([0x0F, 0xB7, 0x0D], testKeys.State + ShotAccuracyState)   // movzx ecx,word [percent]
				.Bytes(0x85, 0xC9)                                  // test ecx,ecx
				.Jump(0x75, "percentSet")                           // jne percentSet
				.Bytes(0x6A, (byte)percent, 0x59)                   // push percent ; pop ecx ; from the patcher
				.Mark("percentSet")
				.Bytes(0x51);                                       // push ecx
		else
			code.Bytes(0x6A, (byte)percent);                        // push percent
		var bytes = code
			// weak foot (the animation's foot is not the favoured one): percent = percent * percent / 100
			.Bytes(0x8B, 0x54, 0x24, 0x08)                          // mov edx,[esp+8]      ; player
			.Bytes(0x8B, 0x4A, 0x04, 0x0F, 0xB6, 0x49, 0x2D)        // mov ecx,[edx+4] ; movzx ecx,byte [ecx+0x2D] ; foot
			.Bytes(0x0F, 0xB6, 0x42, 0x12, 0xC1, 0xE0, 0x05)        // movzx eax,byte [edx+0x12] ; shl eax,5
			.Bytes(0x0F, 0xB6, 0x52, 0x11, 0x03, 0xC2)              // movzx edx,byte [edx+0x11] ; add eax,edx
			.Bytes([0x69, 0xC0], 0x348)                             // imul eax,eax,0x348
			.Bytes([0x8B, 0x80], sites.FavouredFoot)                // mov eax,[eax+favoured foot]
			.Bytes(0x83, 0xE0, 0x01, 0x3B, 0xC1)                    // and eax,1 ; cmp eax,ecx
			.Jump(0x74, "favouredFoot")                             // je favouredFoot
			.Bytes(0x8B, 0x04, 0x24, 0x0F, 0xAF, 0xC0)              // mov eax,[esp] ; imul eax,eax
			.Bytes(0x6A, 0x64, 0x59, 0x99, 0xF7, 0xF9)              // push 100 ; pop ecx ; cdq ; idiv ecx
			.Bytes(0x89, 0x04, 0x24)                                // mov [esp],eax
			.Mark("favouredFoot")
			// the shooter's shot accuracy (the stat the game draws its misses against, pressure included): up to
			// AccuracyFull the share is kept; above, it shrinks by 4 % a point, down to AccuracyFloor %
			.Bytes(0x8B, 0x54, 0x24, 0x08)                          // mov edx,[esp+8]      ; player
			.Bytes(0x0F, 0xB6, 0x42, 0x12, 0xC1, 0xE0, 0x05)        // movzx eax,byte [edx+0x12] ; shl eax,5
			.Bytes(0x0F, 0xB6, 0x52, 0x11, 0x03, 0xC2)              // movzx edx,byte [edx+0x11] ; add eax,edx
			.Bytes([0x69, 0xC0], 0x348)                             // imul eax,eax,0x348
			.Bytes([0x0F, 0xB6, 0x80], sites.FavouredFoot + ShotAccuracyStat)   // movzx eax,byte [eax+shot accuracy]
			.Bytes(0x83, 0xE0, 0x7F, 0xF7, 0xD8, 0x83, 0xC0, 0x64)  // and eax,0x7F ; neg eax ; add eax,100
			.Bytes(0xC1, 0xE0, 0x02)                                // shl eax,2            ; 4 * (100 - accuracy)
			.Bytes(0x83, 0xF8, 0x64)                                // cmp eax,100
			.Jump(0x7E, "belowFull")                                // jle belowFull
			.Bytes(0x6A, 0x64, 0x58)                                // push 100 ; pop eax
			.Mark("belowFull")
			.Bytes(0x83, 0xF8, AccuracyFloor)                       // cmp eax,floor
			.Jump(0x7D, "aboveFloor")                               // jge aboveFloor
			.Bytes(0x6A, AccuracyFloor, 0x58)                       // push floor ; pop eax
			.Mark("aboveFloor")
			.Bytes(0x0F, 0xAF, 0x04, 0x24)                          // imul eax,[esp]       ; percent
			.Bytes(0x6A, 0x64, 0x59, 0x99, 0xF7, 0xF9)              // push 100 ; pop ecx ; cdq ; idiv ecx
			.Bytes(0x89, 0x04, 0x24)                                // mov [esp],eax
																	// direction: asked + (direction - asked) * percent / 100, on 16 bits
			.Bytes([0x0F, 0xB7, 0x0D], sites.HumanScores + AskedOffset)   // movzx ecx,word [asked]
			.Bytes(0x8B, 0x44, 0x24, 0x0C)                          // mov eax,[esp+0xC]    ; direction
			.Bytes(0x2B, 0xC1, 0x98)                                // sub eax,ecx ; cwde   ; signed 16-bit gap
			.Bytes(0x0F, 0xAF, 0x04, 0x24)                          // imul eax,[esp]       ; percent
			.Bytes(0x99, 0x6A, 0x64, 0xF7, 0x3C, 0x24, 0x5A)        // cdq ; push 100 ; idiv dword [esp] ; pop edx
			.Bytes(0x03, 0xC1, 0x0F, 0xB7, 0xC0)                    // add eax,ecx ; movzx eax,ax
			.Bytes(0x89, 0x44, 0x24, 0x0C)                          // mov [esp+0xC],eax
																	// a super shot (see LobFlagAddress: the flag holds the shooter): its speed and height are wanted, not
																	// errors, and L1 is still held on it (the lob test below would take it for a lob)
			.Bytes(0x8B, 0x44, 0x24, 0x08)                          // mov eax,[esp+8]      ; player
			.Bytes([0x3B, 0x05], LobFlagAddress(sites))             // cmp eax,[super shot flag]
			.Jump(0x74, "done")                                     // je done
																	// a lob (L1 held when the ball leaves): its height is wanted, not an error; it keeps LobHeight % of it,
																	// and its speed is scaled to lobPower %
			.Bytes(0x8B, 0x44, 0x24, 0x08)                          // mov eax,[esp+8]      ; player
			.Bytes([0xF7, 0x80, 0xB0, 0x00, 0x00, 0x00], LobButton) // test dword [eax+0xB0],lob button
			.Jump(0x74, "notLob")                                   // jz notLob
			.Bytes(0x8B, 0x44, 0x24, 0x10, 0x6B, 0xC0, (byte)lobPower)   // mov eax,[esp+0x10] ; imul eax,eax,lobPower ; speed
			.Bytes(0x99, 0x6A, 0x64, 0x59, 0xF7, 0xF9)              // cdq ; push 100 ; pop ecx ; idiv ecx
			.Bytes(0x89, 0x44, 0x24, 0x10)                          // mov [esp+0x10],eax
			.Bytes(0x8B, 0x44, 0x24, 0x14, 0x6B, 0xC0, LobHeight)   // mov eax,[esp+0x14] ; imul eax,eax,LobHeight ; height
			.Bytes(0x99, 0xF7, 0xF9)                                // cdq ; idiv ecx
			.Bytes(0x89, 0x44, 0x24, 0x14)                          // mov [esp+0x14],eax
			.Jump(0xEB, "done")                                     // jmp done
			.Mark("notLob")
			// height above the pivot: scaled the same way
			.Bytes(0x8B, 0x44, 0x24, 0x14)                          // mov eax,[esp+0x14]   ; height
			.Bytes([0x2D], ShotHeightPivot)                         // sub eax,pivot
			.Jump(0x7E, "done")                                     // jle done
			.Bytes(0x0F, 0xAF, 0x04, 0x24)                          // imul eax,[esp]       ; percent
			.Bytes(0x99, 0x6A, 0x64, 0xF7, 0x3C, 0x24, 0x5A)        // cdq ; push 100 ; idiv dword [esp] ; pop edx
			.Bytes([0x05], ShotHeightPivot)                         // add eax,pivot
			.Bytes(0x89, 0x44, 0x24, 0x14)                          // mov [esp+0x14],eax
			.Mark("done")
			.Bytes(0x59)                                            // pop ecx              ; percent
			.Mark("kick")
			.JumpTo(sites.KickEntry)                                // jmp kick function    ; returns to the shot function
			.Build();
		return new Hook("Hook.ShotPower", sites.KickCall, CodeBuilder.JumpPatch(sites.KickCall, cave, 5) is var j ? [0xE8, .. j[1..]] : [], cave, bytes);
	}

	/// <summary>
	/// Free kick power: a set piece shot (the flag written by <see cref="ShotPower"/>) has its speed multiplied by
	/// max(100, shot power stat + this) / 100: 120 % at 98, as for Roberto Carlos (a free kick measured at 31 000 leaves
	/// at 36 400 to 41 900), the game's at 78 and below. The kick call goes through here, then to <paramref name="target"/>
	/// (the accuracy cave when there is one, else the kick function). Set in game on 2026-12-01 (research/patches.json:
	/// free-kick-power).
	/// </summary>
	public const byte FreeKickPowerBonus = 22;

	public static Hook FreeKickPower(int cave, ShotSites sites, int target)
	{
		var bytes = new CodeBuilder(cave)
			.Bytes([0x80, 0x3D, .. BitConverter.GetBytes(sites.HumanScores + SetPieceOffset), 0x00])   // cmp byte [set piece],0
			.Jump(0x74, "kick")                                     // je kick              ; not a set piece: the game's
			.Bytes(0x8B, 0x54, 0x24, 0x04)                          // mov edx,[esp+4]      ; player
			.Bytes(0x0F, 0xB6, 0x42, 0x12, 0xC1, 0xE0, 0x05)        // movzx eax,byte [edx+0x12] ; shl eax,5
			.Bytes(0x0F, 0xB6, 0x52, 0x11, 0x03, 0xC2)              // movzx edx,byte [edx+0x11] ; add eax,edx
			.Bytes([0x69, 0xC0], 0x348)                             // imul eax,eax,0x348
			.Bytes([0x0F, 0xB6, 0x80], sites.FavouredFoot + ShotPowerStat)   // movzx eax,byte [eax+shot power]
			.Bytes(0x83, 0xE0, 0x7F)                                // and eax,0x7F
			.Bytes(0x83, 0xC0, FreeKickPowerBonus)                  // add eax,bonus
			.Bytes(0x83, 0xF8, 0x64)                                // cmp eax,100
			.Jump(0x7D, "scale")                                    // jge scale
			.Bytes(0x6A, 0x64, 0x58)                                // push 100 ; pop eax
			.Mark("scale")
			.Bytes(0x0F, 0xAF, 0x44, 0x24, 0x0C)                    // imul eax,[esp+0xC]   ; speed
			.Bytes(0x99, 0x6A, 0x64, 0x59, 0xF7, 0xF9)              // cdq ; push 100 ; pop ecx ; idiv ecx
			.Bytes(0x89, 0x44, 0x24, 0x0C)                          // mov [esp+0xC],eax
			.Mark("kick")
			.JumpTo(target)                                         // jmp the kick (returns to the shot function)
			.Build();
		return new Hook("Hook.FreeKickPower", sites.KickCall, CodeBuilder.JumpPatch(sites.KickCall, cave, 5) is var j ? [0xE8, .. j[1..]] : [], cave, bytes);
	}

	/// <summary>Close dribbling message: shown this long after a switch (and at the first touch of a match).</summary>
	public const int SwitchMessageMs = 2000, FirstMessageMs = 2500;

	/// <summary>
	/// Close dribbling switch set-up without the message (#65): only marks the set-up as done and registers no Present hook,
	/// so the kick relay keeps reading F1 itself (as without kload.dll) and nothing is drawn.
	/// </summary>
	public static byte[] SwitchSetUpSilent(DribbleSites sites) =>
		[0xC6, 0x05, .. BitConverter.GetBytes(sites.SwitchState + 1), 0x01,   // mov byte [set up],1
		 0xC3];                                                              // ret

	/// <summary>
	/// Close dribbling switch message, through Kitserver's kload.dll (HookFunction, KDrawText).
	/// The cave starts with the set-up, called once from the kick relay: it registers a Present hook
	/// (called on every frame) that reads F1, switches close dribbling, and draws <paramref name="on"/>
	/// in green or <paramref name="off"/> in red for a moment. Without kload.dll, nothing is registered
	/// and the relay keeps reading F1 itself. Texts are ASCII (Kitserver's font).
	/// </summary>
	public static byte[] SwitchMessage(int cave, DribbleSites sites, string on, string off)
	{
		int state = sites.SwitchState;
		byte[] Ascii(string s) => [.. System.Text.Encoding.ASCII.GetBytes(s), 0];
		byte[] Float(float f) => BitConverter.GetBytes(f);

		return new CodeBuilder(cave)
			// set-up (cdecl, no argument; eax, ecx, edx free)
			.Bytes([0xC6, 0x05, .. BitConverter.GetBytes(state + 1), 0x01])   // mov byte [set up],1
			.Bytes(0x53)                                            // push ebx
			.AddressOf([0x68], "kload")                             // push "kload.dll"
			.Bytes([0xFF, 0x15], sites.ModuleHandleImport)          // call [GetModuleHandleA]
			.Bytes(0x85, 0xC0)                                      // test eax,eax
			.Jump(0x74, "setUpDone")                                // je setUpDone          ; no Kitserver
			.Bytes(0x8B, 0xD8)                                      // mov ebx,eax
			.AddressOf([0x68], "drawText")                          // push "KDrawText"
			.Bytes(0x53)                                            // push ebx
			.Bytes([0xFF, 0x15], sites.ProcAddressImport)           // call [GetProcAddress]
			.Bytes(0x85, 0xC0)                                      // test eax,eax
			.Jump(0x74, "setUpDone")                                // je setUpDone
			.Bytes([0xA3], state + 4)                               // mov [KDrawText],eax
			.AddressOf([0x68], "hookFunction")                      // push "HookFunction"
			.Bytes(0x53)                                            // push ebx
			.Bytes([0xFF, 0x15], sites.ProcAddressImport)           // call [GetProcAddress]
			.Bytes(0x85, 0xC0)                                      // test eax,eax
			.Jump(0x74, "setUpDone")                                // je setUpDone
			.AddressOf([0x68], "present")                           // push present
			.Bytes(0x6A, 0x03)                                      // push 3                ; hk_D3D_Present
			.Bytes(0xFF, 0xD0)                                      // call eax              ; HookFunction
			.Bytes(0x83, 0xC4, 0x08)                                // add esp,8
			.Bytes([0xC6, 0x05, .. BitConverter.GetBytes(state + 2), 0x01])   // mov byte [message hook],1
			.Bytes([0xFF, 0x15], sites.TickCountImport)             // call [GetTickCount]
			.Bytes([0x05], FirstMessageMs)                          // add eax,FirstMessageMs ; show the state at kick-off
			.Bytes([0xA3], state + 8)                               // mov [until],eax
			.Mark("setUpDone")
			.Bytes(0x5B, 0xC3)                                      // pop ebx ; ret
																	// Present hook (stdcall, 5 arguments), on every frame
			.Mark("present")
			.Bytes(0x6A, CloseDribbleSwitchKey)                     // push VK_F1
			.Bytes([0xFF, 0x15], sites.KeyStateImport)              // call [GetAsyncKeyState]
			.Bytes(0xA8, 0x01)                                      // test al,1
			.Jump(0x74, "show")                                     // je show
			.Bytes([0x80, 0x35, .. BitConverter.GetBytes(state), 0x01])       // xor byte [off],1
			.Bytes([0xFF, 0x15], sites.TickCountImport)             // call [GetTickCount]
			.Bytes([0x05], SwitchMessageMs)                         // add eax,SwitchMessageMs
			.Bytes([0xA3], state + 8)                               // mov [until],eax
			.Mark("show")
			.Bytes([0xFF, 0x15], sites.TickCountImport)             // call [GetTickCount]
			.Bytes([0x3B, 0x05], state + 8)                         // cmp eax,[until]
			.Jump(0x73, "presentDone")                              // jae presentDone
			.Bytes(0x6A, 0x01)                                      // push 1                ; absolute (640 x 480)
			.Bytes([0x80, 0x3D, .. BitConverter.GetBytes(state), 0x00])       // cmp byte [off],0
			.Jump(0x75, "offText")                                  // jne offText
			.AddressOf([0x68], "on")                                // push on               ; text
			.Bytes([0xB8], unchecked((int)0xFF40FF40))              // mov eax,green
			.Jump(0xEB, "draw")                                     // jmp draw
			.Mark("offText")
			.AddressOf([0x68], "off")                               // push off              ; text
			.Bytes([0xB8], unchecked((int)0xFFFF4040))              // mov eax,red
			.Mark("draw")
			.Bytes(0x6A, 0x0C)                                      // push 12               ; font size
			.Bytes(0x50)                                            // push eax              ; color
			.Bytes([0x68], BitConverter.ToInt32(Float(48f)))        // push y
			.Bytes([0x68], BitConverter.ToInt32(Float(10f)))        // push x
			.Bytes([0xFF, 0x15], state + 4)                         // call [KDrawText]
			.Bytes(0x83, 0xC4, 0x18)                                // add esp,24
			.Mark("presentDone")
			.Bytes(0xC2, 0x14, 0x00)                                // ret 0x14
			.Mark("kload").Bytes(Ascii("kload.dll"))
			.Mark("drawText").Bytes(Ascii("KDrawText"))
			.Mark("hookFunction").Bytes(Ascii("HookFunction"))
			.Mark("on").Bytes(Ascii(on))
			.Mark("off").Bytes(Ascii(off))
			.Build();
	}
}
