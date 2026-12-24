namespace PES6Patcher.Core.Patching;

/// <summary>Where the display fix applies in a given PES6.exe build.</summary>
internal sealed record DisplaySites(
	int WidthGetter, int[] Width3DCalls,
	int ClipEntry, int ScreenWidthGetter,
	int CursorEntry,
	int HalfConstant, int InverseConstant, int[] HalfReaders, int[] InverseReaders,
	int ViewRects, int ConstantsArea);

/// <summary>Where the free-direction fix applies.</summary>
internal sealed record DirectionSites(int Entry, byte[] OriginalBody, int RotateBits, int DirectionBits, int StickTable, int TurnThreshold);

/// <summary>
/// Where the dribble fixes apply: the ball kick relay and the return addresses of its calls that make
/// the dribble touches (running and sprinting states). <see cref="SnappedTouch"/>, the most frequent
/// one, gets its direction rounded to 22.5 degrees.
/// </summary>
internal sealed record DribbleSites(int Relay, int[] RunTouches, int[] SprintTouches, int SnappedTouch)
{
	/// <summary>Import slots for the in-game close dribbling switch (F1) and its Kitserver message.</summary>
	public int KeyStateImport { get; init; }
	public int ModuleHandleImport { get; init; }
	public int ProcAddressImport { get; init; }
	public int TickCountImport { get; init; }

	/// <summary>
	/// Last 16 bytes of .rdata (zero padding, made writable): +0 switched off, +1 set up, +2 message
	/// hook installed, +4 KDrawText, +8 tick until which the message shows.
	/// </summary>
	public int SwitchState { get; init; }

	/// <summary>The game's left stick table (angle word, amplitude byte at +2, 4 bytes a pad): close dribbling leaves the touches alone while no stick is pushed (0 = not found: always shortened).</summary>
	public int StickTable { get; init; }

	/// <summary>
	/// Dribble accuracy of the players in the match: low 7 bits of the dword at this address +
	/// (player[0x12] * 32 + player[0x11]) * 0x348. Found from the game's dribble touch direction noise, which reads the
	/// technique 14 bytes further: until 1.26 the patcher read that technique by mistake (checked against the stats shown
	/// in game on 2026-11-15, after kanzi123 noticed close dribbling followed the technique).
	/// </summary>
	public int DribbleAccuracy { get; init; }

	/// <summary>The pads' raw structures (0x58 bytes a pad; the button word at +0, 0 = pressed): the d-pad is not in the stick table, so close dribbling reads it there (0 = not found).</summary>
	public int PadBase { get; init; }

	/// <summary>
	/// The player each pad controls: 8 slots of 0x28 bytes from <see cref="PadPlayers"/> to <see cref="PadPlayersEnd"/>, the player's id
	/// byte at +0 (0xFF when the pad controls nobody). A player found in no slot is the computer's (0 = not found: no AI dribbling fix).
	/// </summary>
	public int PadPlayers { get; init; }
	public int PadPlayersEnd { get; init; }

	/// <summary>The game's angle from a player to a point: cdecl (player, float x, float z), returns a 16-bit angle (0 = not found).</summary>
	public int AnglePoint { get; init; }
}

/// <summary>
/// Where the free kick fix applies: the set piece's "call shot" (<see cref="ShotCall"/>, to <see cref="Shot"/>),
/// the ball kick function's entry, and the "fadd [weight]" of the ball flight (also used by the trajectory
/// predictions). <see cref="State"/>: the 32 bytes of .rdata before the close dribbling ones (zero padding, made
/// writable), see <see cref="CodeCaves.FreeKick"/>.
/// </summary>
internal sealed record FreeKickSites(int ShotCall, int Shot, int KickEntry, int WeightAdd, int Weight, int State)
{
	/// <summary>Import slots for the free kick weight test key (F2) and its Kitserver message.</summary>
	public int KeyStateImport { get; init; }
	public int ModuleHandleImport { get; init; }
	public int ProcAddressImport { get; init; }
	public int TickCountImport { get; init; }

	/// <summary>Analog stick table (as in <see cref="DirectionSites.StickTable"/>): the shot gets the extra weight when a stick is pushed up.</summary>
	public int StickTable { get; init; }

	/// <summary>As <see cref="ShotSites.HeldButtons"/>: up on the D-pad or keyboard counts like the stick.</summary>
	public int HeldButtons { get; init; }
}

/// <summary>
/// Shot function (player, power, ..., kind), called by every shot state: its first 9 bytes (sub esp,0x14 ;
/// fld dword [<see cref="Float"/>]) can move to a cave. <see cref="SetPieceReturn"/>: return address of the set
/// piece's call (free kicks keep their own power).
/// </summary>
internal sealed record ShotSites(int Entry, int Float, int SetPieceReturn)
{
	/// <summary>Active (cursor) player id of each team: byte at team * 2 (0xFF = none).</summary>
	public int ActivePlayers { get; init; }

	/// <summary>Players of the match (0x240 bytes each; +0x12 team, +0xB0 input bits).</summary>
	public int Players { get; init; }

	/// <summary>Analog stick table (as in <see cref="DirectionSites.StickTable"/>).</summary>
	public int StickTable { get; init; }

	/// <summary>Each pad's held buttons (dword at this address + pad * 24, 1 = held): the D-pad or keyboard directions are bits 0xF0.</summary>
	public int HeldButtons { get; init; }

	/// <summary>The ball kick function's entry, where the human teams are learnt.</summary>
	public int KickEntry { get; init; }

	/// <summary>
	/// Per team, how well its active player follows a pad's stick (bytes at +0 and +1), and the direction asked
	/// for the shot under way (word at +2) (.rdata zero padding, made writable).
	/// </summary>
	public int HumanScores { get; init; }

	/// <summary>The shot function's "call kick" (player, direction, speed, height, 0), after its random penalties.</summary>
	public int KickCall { get; init; }

	/// <summary>Favoured foot of the players in the match: bit 0 of the dword at this address + (player[0x12] * 32 + player[0x11]) * 0x348.</summary>
	public int FavouredFoot { get; init; }
}

/// <summary>Team spread: the function setting where a player places himself (player, x, z), and the player array.</summary>
internal sealed record SpreadSites(int Entry, int Players);

/// <summary>
/// Top speed: where each player's maximum running speed (player+0x58) is computed from the top speed stat, in an
/// executable section of the protection: <see cref="Entry"/> = lea edx,[eax+eax*2] (eax = stat above 40, in %),
/// <see cref="Store"/> = mov [esi+0x46],edx (esi = player+0x12).
/// </summary>
internal sealed record SpeedSites(int Entry, int Store);

/// <summary>
/// Sprint turns: <see cref="Limit"/> = push 0x1000, the most the ball's direction may turn towards the stick at a
/// sprint stride (22.5 degrees); <see cref="Touch"/> = push eax (speed) ; xor eax,eax ; mov ax,[edi+0x30] (direction)
/// before the first sprint touch's relay call; <see cref="OtherTouch"/> = xor ecx,ecx ; mov cx,[edi+0x30] ; add esp,0xC
/// before the other foot's; <see cref="Ball"/> = pointer to the ball (direction at +0x58); <see cref="Animation"/> = the
/// byte of cmp ax,0x50 in the sprint stride: a turn of 0x50/256 (112 degrees) or more is handed to the normal dribble
/// stride, which plays the turning animation.
/// </summary>
internal sealed record SprintTurnSites(int Limit, int Touch, int OtherTouch, int Ball, int Animation);

/// <summary>
/// Loose ball reach: in the loose ball state (27), <see cref="Range"/> = cmp edi,0xA0 ; jge <see cref="Fail"/> ; push 0x50, before the
/// take-ball attempt (player, distance, 0x50). The attempt itself only goes on within speed / 128 + 2 * 0x50 of the ball.
/// </summary>
internal sealed record TackleSites(int Range, int Fail);

/// <summary>
/// Lofted pass aim, in the receiver choice 0x569020: <see cref="Gauge"/> = movzx eax,al ; shr eax,3 ; imul eax,eax,0x380
/// (12 bytes: the pass gauge +0x4D turned into the distance wanted, before add eax,0x800); <see cref="Angle"/> = the byte of
/// cmp word [esp+0x1C],0x20 (a receiver within 45 degrees of the stick).
/// </summary>
internal sealed record LoftedAimSites(int Gauge, int Angle);

/// <summary>The runner picker's role test: the jump on a role above 23 (<paramref name="Test"/>, 6 bytes), where it goes (<paramref name="Skip"/>) and the code that takes the candidate as the runner (<paramref name="Accept"/>).</summary>
internal sealed record ForwardRunsSites(int Test, int Skip, int Accept, int Resume);

/// <summary>
/// Ball push (R1 three times, right stick): <see cref="PadEntry"/> = the entry of the function that reads a pad every frame (7 bytes
/// replayed by the cave), <see cref="PadBase"/> = the pad's raw structure (the button word, 0 = pressed, at +0), <see cref="RightStick"/> and
/// <see cref="LeftStick"/> = the game's own stick tables (angle word at +0, amplitude 0 to 8 at +2), <see cref="RelayCall"/> = the call of the
/// kick function in the dribble relay (5 bytes) and <see cref="KickEntry"/> its target, <see cref="State"/> = 32 bytes of .rdata (zero padding).
/// </summary>
internal sealed record BallPushSites(int PadEntry, int PadBase, int RightStick, int LeftStick, int RelayCall, int KickEntry, int State);

/// <summary>
/// Cross gauge: the cross (player state 9) is started by <see cref="StartCross"/> (0x588010), called from <see cref="Call1"/> and
/// <see cref="Call2"/> (the two places of the state 9 handler's wait phases) and <see cref="Call3"/> (a planner); each is a 5-byte
/// call. <see cref="Phase"/> = the wait counter's increment in the second phase (5 bytes), <see cref="Power"/> = the load of the fatigue
/// word that follows the power computation (6 bytes, <see cref="Fatigue"/> its address: eax is the power asked), <see cref="Cap"/> =
/// the add of the fatigue to the stat's cap (8 bytes: add eax,edx ; push eax ; push ebx ; mov [esp+0x28],eax) and
/// <see cref="TickCount"/> = the import slot of GetTickCount, <see cref="State"/> = the state (<see cref="CrossGauge.StateSize"/> bytes of .rdata, zero padding).
/// The aim: <see cref="Aim"/> = in the cross start, right after the game chose the receiver (7 bytes: mov ecx,[esp+0x28] ; mov [esi+0x48],al),
/// <see cref="AngleBetween"/> = angle from a point to another (x1, z1, x2, z2: floats), <see cref="StickAngle"/> = (player) the stick's angle
/// in the pitch frame, <see cref="OnPitch"/> = (player) 0 when he cannot be chosen, <see cref="Lead"/> = the byte the game multiplies a
/// receiver's speed by to aim ahead of him. <see cref="PlannerWait"/> = the load of the planner's wait counter (6 bytes: mov dl,[esi+0x220]),
/// which the planner counts up to 8 before its first call when the cross is asked on the run.
/// </summary>
internal sealed record CrossGaugeSites(int Call1, int Call2, int Call3, int StartCross, int Phase, int Power, int Fatigue, int Cap, int TickCount, int State,
	int Aim, int AngleBetween, int StickAngle, int OnPitch, int Lead, int PlannerWait);

/// <summary>
/// Passes by the stats and the lofted through ball (#67), all in the game's pass code. <see cref="DirectionMain"/> and <see cref="DirectionVariant"/>
/// = the two calls of the signed draw (<see cref="Random"/>) that adds the direction error of a ground pass (main path, and the variant of pass
/// kinds 1, 3, 4 and 7: the through balls, L1 + triangle among them); <see cref="Point"/> = the 14 bytes after the through ball's aimed point is
/// written (mov al,[edi+0x4C] ; add esp,0x10 ; cmp al,3 ; mov [edi+0xA0],edx); <see cref="Speed"/> = push ecx ; call <see cref="SpeedCall"/>, once
/// the pass's final speed (edi) and height (ebp) are set; <see cref="Spin"/> = the 9 bytes where the pass kinds meet again after the kick
/// (push 3 ; mov byte [..],0); <see cref="Ball"/> = the ball pointer; <see cref="Stats"/> = the players' stats records (0x348 bytes each).
/// </summary>
internal sealed record PassStatsSites(int DirectionMain, int DirectionVariant, int Random, int Point, int Speed, int SpeedCall, int Spin, int Ball, int Stats);

/// <summary>
/// Wider central players: the two routines that build a player's base target when his team defends (<see cref="Defending"/>) and attacks
/// (<see cref="Attacking"/>) each call the role adjustment (<see cref="Adjust"/>, one argument: the player) right before they read the target;
/// <see cref="TargetZ"/> = the base target's z (a float, next to its x).
/// </summary>
internal sealed record CentralWidthSites(int Defending, int Attacking, int Adjust, int TargetZ);

/// <summary>Where the marking mode copies the marked opponent's z into the target, and what that call goes to.</summary>
/// <param name="MarkingCall">The call, in the marking mode's routine.</param>
/// <param name="MarkingTarget">What it calls (a protected jump).</param>
internal sealed record DefenceWidthSites(int MarkingCall, int MarkingTarget);

/// <summary>
/// Pass lead: where the pass point (passer +0x9C / +0xA0) is placed ahead of the receiver, the lead (passer +0xA8) is
/// read twice: <see cref="First"/> = mov eax,[edi+0xA8] (6 bytes, for the cosine), <see cref="Second"/> = mov ecx,[edi+0xA8]
/// (6 bytes, for the sine).
/// </summary>
internal sealed record PassGaugeSites(int Dispatch, int DispatchContinuation, int Kick, int LeadFirst, int LeadSecond,
	int Hud, int HudFlags, int HudRender, int HudDraw, int HudSide, int Restart, int Blocked, int Carrier, int Held);

internal sealed record ShotGaugeSites(int Dispatch, int Continuation);

internal sealed record PassLeadSites(int First, int Second);

/// <summary>
/// Where the game decides a shot is a lob (L1 held). <see cref="ButtonReads"/>: every "mov eax,[esi+0xB0]" whose
/// buttons are then tested for L1 ("test ah,4"), set pieces excepted. <see cref="ButtonRebuild"/>: the "and ecx,400h"
/// of the per-frame rebuild of a player's buttons ([+0xB0] = held &amp; L1 | pressed), where the raw buttons are still
/// whole (R1 is dropped by then) — the only place the super shot can be told apart.
/// </summary>
internal sealed record LobSites(int[] ButtonReads, int ButtonRebuild);

/// <summary>
/// Where the shot's animation is chosen while L1 is held. <see cref="Decision"/>: the shot decision (player; its first instructions jump
/// into the protection), called from <see cref="Calls"/> (the run state's shot action, the one-two check and two waits of the shot state, which choose
/// again while the shot is charged). <see cref="RecheckFirst"/> and <see cref="RecheckSecond"/>: two protected stubs ("jmp [pointer]",
/// <see cref="FirstPointer"/> and <see cref="SecondPointer"/>) called with (player, 1) at the start of every shot case; L1 is read behind them.
/// </summary>
internal sealed record LobDecisionSites(int Decision, int[] Calls, int RecheckFirst, int FirstPointer, int RecheckSecond, int SecondPointer);

/// <summary>
/// The shot's direction (<see cref="Hook"/>, the last step of the aim function: ebp = the aimed angle, edi = the error's amplitude;
/// <see cref="Continuation"/> follows the 6 replaced bytes), <see cref="AnglePoint"/> the game's angle from a player to a point
/// (player, x, z) and <see cref="StickTable"/> the analog stick table (angle word, amplitude byte, 4 bytes per pad).
/// </summary>
internal sealed record ManualShotSites(int Hook, int Continuation, int AnglePoint, int StickTable);

/// <summary>
/// Analog stick dead zone, in the pad reader: each of the 4 axis bytes (0-255, centre 128) is zeroed when its distance from the
/// centre is at most 0x25; <see cref="Limits"/> = the imm8 of those 4 "cmp eax,25h". A stick held within about 16 degrees of
/// an axis therefore reads as exactly on it.
/// <see cref="Aims"/>: the corner and free kick waits turn the aim [player+0xA0] by 0x40 per frame as soon as the stick's
/// right (0x80) or left (0x20) bit is set, whatever the push (the 22 bytes from "test al,al").
/// <see cref="GoalKickAims"/>: the same for the two phases of the goal kick wait, by 0x80 per frame (25 bytes).
/// <see cref="Placement"/>: training free kick ball placement, "test bl,bl ; mov edi,-0x40" before the 4 moves of the ball
/// position by 0x40 per frame per direction bit; the two "add word [position],0x40" at <see cref="PlusX"/> and
/// <see cref="PlusZ"/>. <see cref="StickTable"/>: the analog stick table (angle, magnitude, bits, 4 bytes per pad).
/// </summary>
internal sealed record StickDeadZoneSites(int[] Limits, int[] Aims, int[] GoalKickAims, int Placement, int StickTable)
{
	public int PlusX => Placement + 0x26;
	public int PlusZ => Placement + 0x60;
}

/// <summary>
/// Carrier turn rate: running with the ball, the facing and run direction (+0x26, +0x28) turn towards their target by at
/// most a fixed step per frame (0x100 = 1.4 degrees), while a sharp touch sends the ball at once. <see cref="First"/> = the
/// imm32 of push 100h before that turn (then +0x26, +0x28 and +0x42 are written); <see cref="Second"/> = the imm32 of
/// add ecx,100h in another with-ball path (its step is halved in some animations). The turn code is also run by the players
/// without the ball (measured 2026-12-02: the pad's player turned 2 to 5 times faster without it), so both instructions are
/// replaced by jumps into caves that compare the player with <see cref="Carrier"/>, the byte of the ball carrier's id.
/// </summary>
internal sealed record CarrierTurnSites(int First, int Second, int Carrier);

/// <summary>
/// The curved ground pass (issue #91). <see cref="Rolling"/> = the instruction after the rolling ball's speed update (7 bytes: mov edx,[esi] ; xor eax,eax ;
/// mov ax,[edi]) where the direction is read, <see cref="Call"/> = the float-to-int function the flight code ends its curve with, <see cref="TwoThousand"/> =
/// the float 2048.0 it multiplies by, <see cref="Kick"/> = the 5 bytes after the pass kick (mov [last pass],eax), <see cref="Clear"/> = the 6 bytes inside the
/// kick function (mov ecx,[ball pointer]), <see cref="Curl"/> = the 7 bytes where the pass code writes the curl (mov [ecx+6Ah],ax ; mov al,[esi+4Ch]),
/// <see cref="Flag"/> = a byte of .rdata zero padding (made writable), <see cref="Curve"/> = the Curve stat of the first player (the stats are 0x348 apart,
/// the player's index is team * 32 + slot).
/// </summary>
internal sealed record GroundPassCurveSites(int Rolling, int Call, int TwoThousand, int Kick, int Clear, int Curl, int Flag, int Curve);

/// <summary>
/// The curve of the shots (see <see cref="ShotCurve"/>). <see cref="Call"/> = the kick call of the shot function, <see cref="Clear"/> = the 6 bytes inside the
/// kick function (mov ecx,[ball pointer]), <see cref="Step"/> = the 14 bytes of the flight code's ground contact (jz ; add [ecx],ax ; jmp ; sub [ecx],ax ; add word [ebx],0x40),
/// <see cref="Flag"/> = a byte of .rdata zero padding (made writable).
/// </summary>
internal sealed record ShotCurveSites(int Call, int Clear, int Step, int Flag);

/// <summary>
/// The delay before the ball carrier's next dribbling stride (the one that reads the stick), in <c>back_to_dribble_stride</c>
/// (0x4E38B0 in the reference build): <c>Shift</c> is the shift count of the sar that divides the stat by 10, <c>Base</c> the
/// 17 of "17 - stat / 10" (frames since the last touch).
/// </summary>
internal sealed record StrideWindowSites(int Shift, int Base);

/// <summary>The referee table: <see cref="Table"/> = the record of the referee with id 0 (<see cref="RefereeLadder.RecordSize"/> bytes each, the id word at +0).</summary>
internal sealed record RefereeSites(int Table);

/// <summary>The dice of the box rule of the foul function: <see cref="Entry"/> = its first instruction (<c>push 63h</c>, <see cref="ExeLocator.BoxDiceLength"/> bytes up to the cut).</summary>
internal sealed record BoxCutSites(int Entry);

/// <summary>
/// Where the penalty yellow hooks and what it reads: <see cref="Entry"/> the card decision (<c>cmp byte [mode],5</c>), the game's <see cref="Mode"/> byte,
/// the foul <see cref="Type"/>, the <see cref="Advantage"/> and <see cref="Given"/> flags, the foul point <see cref="FoulX"/> / <see cref="FoulZ"/> and
/// <see cref="BoxTest"/> (the game's function telling which box a point is in).
/// </summary>
/// <summary>The substitution limit of a competition match: <see cref="Limit"/> = the immediate of <c>mov byte [limit],3</c> (the last of the three writes of the competition set-up).</summary>
internal sealed record SubstitutionSites(int Limit);

/// <summary>The energy drain's scaling of a loss (<c>lea ecx,[edi+0x64] ; imul ecx,ebx</c>, ESI the player, EDI 0 to 10, EBX the loss).</summary>
/// <param name="Scale">The 6 bytes <c>lea ecx,[edi+0x64] ; imul ecx,ebx</c>.</param>
/// <param name="Back">The instruction after them.</param>
/// <param name="TopSpeed">The first player's top speed in the stats records (7 bits; record (team * 32 + slot) * 0x348).</param>
internal sealed record FastTiringSites(int Scale, int Back, int TopSpeed)
{
	/// <summary>Offsets of the energy and of the top speed in a stats record.</summary>
	public const int EnergyOffset = 0x70, TopSpeedOffset = 0x06;
}

/// <summary>The ground pass code's direction call before its kick (<c>push ebp(height) ; push edi(speed) ; push ebx ; push esi ; call direction</c>, then the kick's pushes).</summary>
/// <param name="Call">The 5 bytes of <c>call direction</c>.</param>
/// <param name="Direction">The direction function it calls.</param>
/// <param name="Back">The instruction after it, the first push of the kick (the physics mod of Kitserver hooks it in memory).</param>
internal sealed record GroundPassLiftSites(int Call, int Direction, int Back);

/// <summary>The box rush on wing attacks: where a player's place is set, and the match data the cave reads.</summary>
/// <param name="Entry">The function setting where a player places himself (player, x, z) (see <see cref="SpreadSites"/>).</param>
/// <param name="RestartState">The restart state byte (0 in play; see <see cref="OffBallPaceSites"/>).</param>
/// <param name="OtherSideHasBall">The byte per team that is 0 while that team has the ball (see <see cref="OffBallPaceSites"/>).</param>
/// <param name="Ball">The pointer to the ball (x +0x10, height +0x14, growing downwards, z +0x18).</param>
/// <param name="OffsideLine">The offside line of each camp, a float per camp (the last defender), indexed by the player's camp (+0x13).</param>
/// <param name="AttackLevel">The team strategy, a byte per team (0 defensive to 4 offensive, 2 normal), indexed by the player's team (+0x12).</param>
/// <param name="FrameEntry">The start of the state-7 routine (a player placing himself, called every frame), whose first five bytes are sub esp,12 ; push ebx ; push ebp.</param>
internal sealed record BoxRushSites(int Entry, int RestartState, int OtherSideHasBall, int Ball, int OffsideLine, int AttackLevel, int FrameEntry);

/// <summary>The corner box: where the every-frame routine of a player placing himself starts, and the match data the cave reads.</summary>
/// <param name="FrameEntry">The start of the state-7 routine (see <see cref="BoxRushSites"/>).</param>
/// <param name="RestartState">The restart state byte (3 during a corner, see <see cref="OffBallPaceSites"/>).</param>
/// <param name="Ball">The pointer to the ball (see <see cref="BoxRushSites"/>): its side says which team defends the corner.</param>
/// <param name="Players">The player array (0x240 bytes each, id 1 at +0x240; see <see cref="SpreadSites"/>).</param>
/// <param name="Stats">The squads' stats records (0x348 bytes each, by team x 32 + slot; the height is the byte at +0x24).</param>
/// <param name="Score">The goals, an int16 per team (the first team, then the second).</param>
/// <param name="FramesLeft">The frames left in the period (int32, counted down, 0 in added time).</param>
/// <param name="ClockRate">The float giving the seconds of the match clock per second played (18 / (match length setting + 1)).</param>
/// <param name="FrameRate">The frames a second, a byte (60).</param>
/// <param name="StartMinute">The minute the period starts at, a byte (0, 45, 90, 105).</param>
/// <param name="Carrier">The byte of the ball carrier's id (0: nobody; see <see cref="CarrierTurnSites"/>).</param>
/// <param name="LastKicker">The byte of the id of the player who touched the ball last (0xFF: nobody).</param>
/// <param name="KeeperTest">In the function giving a player's input kind (0x471770 in the reference build), the two tests that send players 1 and 12 to
/// the keeper's input whatever their role: cmp dl,1 ; je keeper ; cmp dl,0Ch ; je keeper (18 bytes).</param>
/// <param name="KeeperInput">Where those tests jump (kind 0: the keeper's input).</param>
internal sealed record CornerBoxSites(int FrameEntry, int RestartState, int Ball, int Players, int Stats, int Score, int FramesLeft, int ClockRate, int FrameRate, int StartMinute,
	int Carrier, int LastKicker, int KeeperTest, int KeeperInput);

/// <summary>The stride turns: the frame-10 gate of the carrier's dribbling stride and the turn threshold of its fallback path.</summary>
/// <param name="Gate">The gate start (fld dword [edx+0x38] ; fcomp [10.0], 5 bytes replaced): the anim's frame against 10.</param>
/// <param name="Ten">The float 10.0 the gate compares the frame with.</param>
/// <param name="IndexTable">The jump-table index bytes of anims 0x3D-0x46 (0 = the gate, 1 = no new stride, 2 = go on).</param>
/// <param name="Continue">Where the gate goes on to the stride's usual checks.</param>
/// <param name="Exit">Where the stride function returns 0 (no new stride).</param>
/// <param name="Threshold">The immediate of cmp word [esp+0x28],0x32 that sends turns of 70 degrees and more to the fallback path.</param>
internal sealed record StrideTurnSites(int Gate, int Ten, int IndexTable, int Continue, int Exit, int Threshold);

/// <summary>The Body Balance checks: the stat-to-chance function and its 106 + 3 calls that pass the balance.</summary>
/// <param name="Function">The stat-to-chance function, cdecl (stat, floor): (stat - floor) x 100 / (100 - floor), 0 at the floor or below.</param>
/// <param name="Balance">The balance in the stats records (+0x04 of record 0).</param>
/// <param name="Calls">The call rel32 instructions (E8) that pass the balance, in the code section.</param>
/// <param name="Pushes">The imm32 of push function ; ret in the protected section (the function's address is replaced).</param>
/// <param name="Jumps">The jmp function instructions (E9) of the protected section.</param>
internal sealed record BodyBalanceSites(int Function, int Balance, int[] Calls, int[] Pushes, int[] Jumps);

/// <summary>Counter-attack long ball: the computer's virtual buttons on their way to an action, and what the cave reads.</summary>
/// <param name="Entry">The function that turns a player's pressed (+0xB4) and held (+0xB0) buttons into the requested action +0x1A (buttons_to_action,
/// 0x4D9B20 in the reference build), cdecl (player, ...), used for the computer's players too: push ecx ; push ebp ; push esi ; mov esi,[esp+0x10] ;
/// mov ebp,[esi+0xB0]. The hook takes the two moves (10 bytes at <c>Entry + 3</c>).</param>
/// <param name="Carrier">The byte of the ball carrier's id (read by the same function: mov al,[carrier] ; cmp [esi],al).</param>
/// <param name="Ball">The pointer to the ball (read by the same function: movsx eax,word [esi+0x14] ; mov ecx,[ball]); its x is at +0x10.</param>
/// <param name="ActiveStrategies">The 4 bytes per team of the active strategies (the id of each slot turned on, 0 otherwise; 8 is Counter attack),
/// read by the computer's strategy choice.</param>
/// <param name="Players">The player array (0x240 bytes each; see <see cref="SpreadSites"/>), where the cave reads the receiver's position.</param>
/// <summary>The keeper's "go for the ball" test: the immediate byte of each of the four constants added to the estimated reach time (<c>add eax,6</c>, <c>lea eax,[ecx+eax+0x12]</c>, <c>add eax,0x14</c>, <c>lea eax,[ecx+eax+0x14]</c>).</summary>
/// <param name="Immediates">The virtual addresses of the four bytes, each holding the game's constant (0x14, 0x14, 0x12, 6).</param>
internal sealed record KeeperExitSites(int[] Immediates);

/// <summary>Header passes: the call of the kick function from the header pass code (the one place a player in state 36 or 38 kicks).</summary>
/// <param name="Call">The <c>call kick_ball</c> (0x62A1D5 in the reference build), 5 bytes, after <c>push 0 ; push ebx ; push edi ; push ebp ; push esi</c>: the arguments are the player, the direction, the speed, the height and a flag.</param>
/// <param name="Kick">kick_ball (0x478020).</param>
internal sealed record HeaderPassSites(int Call, int Kick);

/// <summary>Headers: the call of the trajectory prediction at the end of the kick function (#138).</summary>
/// <param name="Call">The <c>call ball_trajectory_predict</c> of kick_ball (0x4781B1 in the reference build), 5 bytes, after <c>push 1 ; push ebx(0)</c>.</param>
/// <param name="Predict">ball_trajectory_predict(target height, mode) (0x4777A0): with mode 1 it fills the ball's trajectory table, frame by frame,
/// and returns the frame where the ball reaches the ground.</param>
/// <param name="Ball">The ball pointer (0xBCCE94).</param>
internal sealed record HeaderRiseSites(int Call, int Predict, int Ball);

internal sealed record CounterLongBallSites(int Entry, int Carrier, int Ball, int ActiveStrategies, int Players);

/// <summary>Ball in the face or in the groin: the game's "hit by the ball" reaction, and what the cave calls and writes.</summary>
/// <param name="Hook">The reaction's speed test in ball_touch_player (0x476869 in the reference build): cmp dword [esi+0x1C],0xC00 ; jle, 7 bytes.</param>
/// <param name="Ball">The pointer to the ball (read just before the hook: mov edx,[ball] ; mov ecx,[edx+0xFC]); height +0x14, previous-frame speed +0xFC.</param>
/// <param name="After">Where the touch function goes on after the reaction (0x476990), the target of the jz after the animation tests that follow the reaction.</param>
/// <param name="StartFall">start_fall(player, kind, side) (0x4ED310), cdecl: state 20, the tackle fall for kind 0.</param>
/// <param name="InjuryRoll">injury_roll(player) (0x47E6C0), cdecl, called by the protected contact code; non-zero when an injury came out.</param>
/// <param name="InjuryNext">The follow-up of an injury (0x47E320), EAX = player, called by the same code when the roll returned non-zero.</param>
/// <param name="Pending">The injury-pending byte (0x3BDC7F0), then its player id, team and slot (read first by injury_roll).</param>
/// <param name="ContactId">The two player ids of the last contact (0x3BDC7C1), read by injury_roll to pick its force word.</param>
/// <param name="ContactForce">The two force words of the last contact (0x3BDC7D0): 0 keeps injury_roll's severity at 1 at most.</param>
/// <param name="Knocks">The knocks-taken word of the match stats, at +0x80 of a player's 0x348-byte record (0x3BCF628 for team 0 slot 0).</param>
/// <param name="Random">random_below(n) (0x483EF0), cdecl, the draw of the reaction's speed threshold just before the hook; the torso's fall chance.</param>
internal sealed record BallHitSites(int Hook, int Ball, int After, int StartFall, int InjuryRoll, int InjuryNext, int Pending, int ContactId, int ContactForce, int Knocks,
	int Random);

/// <summary>Handball (#107): the game's handball check, the bytes and functions the cave reads and calls, and the jump in the handball foul.</summary>
/// <param name="Check">handball_check(player) (0x52FCC0 in the reference build), cdecl, called after each touch of the ball: sub esp,8 ; jmp (the protection).</param>
/// <param name="Bone">The touch bone byte (0x3BE0E57): the skeleton bone that last touched the ball (0xE/0xF elbows, 0x11/0x12 wrists), read by the check.</param>
/// <param name="Restart">The restart state byte (0x3BE0AA4, 0 in play; see <see cref="OffBallPaceSites"/>).</param>
/// <param name="InBox">in_penalty_box(player, camp) (0x48C610), cdecl: |z| within the box and x beyond its line on that camp's side; called twice by the check.</param>
/// <param name="Foul">handball_foul (0x52E8C0), EAX = player: the game's type 1 foul, placed where the player stands, score 2.</param>
/// <param name="Bias">In handball_foul, the test of a random draw that starts the score's bias then the box cut (0x52E97B): test eax,eax ; jz ; mov dl,[edi+0x12].</param>
/// <param name="Scored">Where handball_foul goes on with the score (0x52EA2A), the target of the jge that skips the box cut for a score of 20 or more.</param>
internal sealed record HandballSites(int Check, int Bone, int Restart, int InBox, int Foul, int Bias, int Scored);

/// <summary>Lenient handball (#107): the per-frame update of the frames since the last ball event, and where the cave keeps a copy of it.</summary>
/// <param name="Frame">In the per-frame update (0x4CDCBC in the reference build): fld [counter], 6 bytes, before the counter's +1.</param>
/// <param name="Counter">frames_since_ball_event (0x3BE1258), a float: 0 at each touch or kick (-5 to -1 while a kick leaves the foot), +1 a
/// frame. The touch code resets it just before it calls the handball check, so the check reads the copy instead.</param>
/// <param name="Step">The slot holding the pointer to the game's frame step (0xBD7A50 -> 0x3BE1740 in the reference build), a float: game time per
/// frame, 1.0 at normal speed, 2.0 at x2. Read by the game's frame-step helper (0x4E9200).</param>
/// <param name="State">4 bytes of .rdata zero padding (see <see cref="HandballLenient.StateSize"/>), below the stick skills' state (End - 0x140):
/// the counter as it was before this frame's +1, times the frame step (game time, in frames of normal speed).</param>
internal sealed record HandballLenientSites(int Frame, int Counter, int Step, int State);

/// <summary>Pass direction lock: the two reads of the stick by a ground pass, the ground pass state handler, and the state (#143).</summary>
/// <param name="Refresh">In refresh_pass_receiver (0x4D0E9B in the reference build): mov eax,[stick directions held], 5 bytes.</param>
/// <param name="RefreshFunction">refresh_pass_receiver itself (0x4D0E70), which picks the receiver again.</param>
/// <param name="InputBits">The stick directions held (0x3BE09FC), operand of the instruction above.</param>
/// <param name="StickCall">In choose_pass_receiver (0x4CE797): the call of the stick direction.</param>
/// <param name="StickDirection">The stick direction function (0x4B3050), the target of that call.</param>
/// <param name="Handler">The handler of the ground pass states (0x5A68F0): push ecx,ebx,ebp,esi ; mov esi,[esp+0x14], 8 bytes.</param>
/// <param name="State"><see cref="PassAimLock.StateSize"/> bytes of .rdata zero padding (End - 0x2C0), below the cramps' (End - 0x280).</param>
internal sealed record PassAimLockSites(int Refresh, int RefreshFunction, int InputBits, int StickCall, int StickDirection, int Handler, int State);

/// <summary>Controller vibration on the woodwork (#129): the per-frame update the cave hooks, the ball's slot, the KERNEL32 imports and the state.</summary>
/// <param name="Frame">In the per-frame update (0x4CDCBC in the reference build): fld [counter], 6 bytes, the same site as <see cref="HandballLenientSites"/>.</param>
/// <param name="Counter">frames_since_ball_event (0x3BE1258): the operand of the hooked fld, replayed by the cave.</param>
/// <param name="Ball">The slot holding the pointer to the ball (0xBCCE94 in the reference build): position floats at +0x10, speed at +0x50, direction at +0x58.</param>
/// <param name="State">0x18 bytes of .rdata zero padding (see <see cref="Vibration.StateSize"/>), below the lenient handball's state (End - 0x144).</param>
/// <param name="TickCount">The import slot of KERNEL32 GetTickCount.</param>
/// <param name="LoadLibrary">The import slot of KERNEL32 LoadLibraryA (loads xinput1_4.dll).</param>
/// <param name="ProcAddress">The import slot of KERNEL32 GetProcAddress (finds XInputSetState).</param>
internal sealed record VibrationSites(int Frame, int Counter, int Ball, int State, int TickCount, int LoadLibrary, int ProcAddress);

/// <summary>Pressing strategy: the extra chasers' distance test, and the active strategies the cave reads.</summary>
/// <param name="Threshold">The distance test of pick_extra_chasers (0x4CA715 in the reference build): cmp ebp,0x40000 ; jnc, 8 bytes, with EDI the player
/// and EBP his squared distance to the ball (+0x110). A player closer than this can be one of the side's two extra chasers, who may enter the
/// pressing state 0x43.</param>
/// <param name="Skip">The target of that jnc: the loop's next player (0x4CA784).</param>
/// <param name="ActiveStrategies">The 4 bytes per team of the active strategies (see <see cref="CounterLongBallSites"/>; 7 is Pressing).</param>
internal sealed record PressingStrategySites(int Threshold, int Skip, int ActiveStrategies);

/// <summary>Pressing speed: the target speed of the pressing state when the player holds the pressing button alone.</summary>
/// <param name="Hook">The target speed of pressing_state (0x523F70 in the reference build): mov eax,0x1900 ; jmp, 7 bytes, with ESI the player.
/// The state sets 0x1900 (the sprint maximum) whatever the stick says when R1 is not held.</param>
/// <param name="Continue">The target of that jmp (0x523FBF): the code that blends the current speed towards EAX.</param>
internal sealed record PressSpeedSites(int Hook, int Continue);

/// <summary>Step-overs and roulettes on the right stick: the ball push's sites, the ball carrier's id byte, the player array, the human team scores and a state.</summary>
/// <param name="Push">The ball push (its pad cave goes on to the gesture cave; its state is read and set).</param>
/// <param name="Carrier">The byte of the ball carrier's id (see <see cref="CarrierTurnSites"/>).</param>
/// <param name="Players">The player array (0x240 bytes each; see <see cref="SpreadSites"/>).</param>
/// <param name="HumanScores">The score per team the shot hook learns (32 and up: a human team; see <see cref="ShotSites"/>).</param>
/// <param name="State">0x38 bytes of .rdata zero padding (see <see cref="StickSkills.StateSize"/>), below the display's flags (End - 0x108).</param>
internal sealed record StickSkillsSites(BallPushSites Push, int Carrier, int Players, int HumanScores, int State);

internal sealed record PenaltyYellowSites(int Entry, int Mode, int Type, int Advantage, int Given, int FoulX, int FoulZ, int BoxTest);

/// <summary>
/// Defensive line: the function computing each side's line from the ball's x (stored as a word per side, read by the
/// positioning routines) starts from half the ball's distance to the centre and drops it by a fixed 0xA00 (2560), on top of
/// the team's own settings. <see cref="OwnHalf"/> = the imm32 of mov edx,-0xA00 (ball in the side's own half);
/// <see cref="OtherHalf"/> = the imm32 of sub eax,0xA00 (ball in the other half).
/// </summary>
internal sealed record DefenceLineSites(int OwnHalf, int OtherHalf);

/// <summary><see cref="Check"/> = the low-shot chooser's call of the reach check, <see cref="CheckTarget"/> the function it calls,
/// <see cref="Step"/> the ball step of an animation (animation, start frame, speed), <see cref="Returns"/> the chooser's return addresses
/// when the shot code calls it.</summary>
internal sealed record InsideFootSites(int Check, int CheckTarget, int Step, IReadOnlyList<int> Returns);

/// <summary>
/// Off-ball pace: the two places where the speed of a player placing himself is decided. <see cref="Animation"/> =
/// mov ecx,[esi+4] ; xor edx,edx, where the speed the running animation asks for is in edi (esi = the player); <see cref="Mover"/> =
/// the 6 bytes jmp [<see cref="MoverPointer"/>] that open the function moving the running speed towards a speed
/// (player, speed aimed at, step; its body is in the protection, called by about 80 action routines, the run actions among
/// them); <see cref="Players"/> = the player array (see <see cref="SpreadSites"/>); <see cref="RestartState"/> = the byte of the
/// restart state (0 in play; a corner, a free kick, a throw-in, a goal, half-time: not 0), read by the positioning dispatcher;
/// <see cref="AnimStart"/> = the entry of the function that starts an animation (animation struct, id, start frame), whose
/// first instruction is mov ax,[esp+8] (5 bytes): the running animations of a capped player become a jog or a walk there.
/// </summary>
internal sealed record OffBallPaceSites(int Animation, int Mover, int MoverPointer, int Players, int RestartState, int OtherSideHasBall, int Ball, int AnimStart);

/// <summary>
/// Breath (#131): the sites of the sprint gauge, of the hooks it chains to, and of the HUD sprites drawn under each energy bar.
/// <see cref="Meter"/> = movzx ecx,byte [esi] ; movzx edx,byte [esi-1] (7 bytes) where the sprint gauge update adds its delta (EAX) to the gauge
/// of the player (ESI = player + 0x12); <see cref="Stats"/> = the first player's stats record (the gauge is at +0x78, the energy at +0x70, the
/// stamina in bits 8-14 of +0x04, records (team * 32 + slot) * 0x348 apart); <see cref="MaxByte"/> = the byte whose value x 1000 is the gauge's max;
/// <see cref="Dispatch"/> = the end of the player input dispatch (the shot gauge's and the pass gauges' hook); <see cref="Pace"/> = the off-ball
/// pace's sites (the running animation's target speed, the speed mover, the players, the restart state); <see cref="HudCall"/> = a call of
/// <see cref="HudNext"/> in the HUD update (5 bytes, runs each frame with the HUD), <see cref="Half"/> = the byte telling which team is on the left;
/// <see cref="Table"/> = the HUD sprite table (energy bars: ids 0x2C and 0x3B), <see cref="Panels"/> = the name panels (0x54 apart),
/// <see cref="BarWidth"/> = the float width of a full energy bar, <see cref="RectOf"/> = the function giving a panel's bar rect, the sprite
/// functions (<see cref="CreateIn"/> a list, <see cref="Free"/>, <see cref="SetTexture"/>, <see cref="SetColour"/>, <see cref="SetStrip"/>,
/// <see cref="GetPosition"/>, <see cref="SetPosition"/>, <see cref="SetRect"/>); <see cref="FreeEntry"/> = the HUD sprite free (id), whose first
/// 5 bytes are push esi ; mov esi,[esp+8]; <see cref="State"/> = <see cref="Breath.StateSize"/> bytes of .rdata zero padding (End - 0x200),
/// below the lenient handball's state (End - 0x144) and the vibration's (End - 0x158).
/// </summary>
internal sealed record BreathSites(int Meter, int Stats, int MaxByte, ShotGaugeSites Dispatch, OffBallPaceSites Pace, int HudCall, int HudNext, int Half,
	int Table, int Panels, int BarWidth, int RectOf, int CreateIn, int Free, int FreeEntry, int SetTexture, int SetColour, int SetStrip, int GetPosition,
	int SetPosition, int SetRect, int State);

/// <summary>Cramps (#134): the two hooks in the sprint gauge update, what the caves call and write, and their state.</summary>
/// <param name="Emptied">In the sprint gauge update, the clamp of an emptied gauge (0x4CD713 in the reference build): mov dword [edx],0, 6 bytes;
/// EDX = the gauge, EDI = the new value, EAX = the delta, ESI = player + 0x12.</param>
/// <param name="PerFrame">16 bytes before it, the read of the gauge (0x4CD703): mov edi,[edx+gauges], 6 bytes, run every frame for every player
/// while the ball is in play; EDX = (team * 32 + slot) x 0x348, ESI = player + 0x12.</param>
/// <param name="Breath">The breath's sites: the stats, the out-of-breath flags (its state), the players, the restart state and anim_start.</param>
/// <param name="StartFall">start_fall(player, kind, side) (0x4ED310, see <see cref="BallHitSites"/>).</param>
/// <param name="Pending">The injury-pending byte (0x3BDC7F0), then its player id, team and slot: a fall with it set leaves the player on the ground.</param>
/// <param name="Random">random_below(n) (0x483EF0), cdecl, the draw ball_touch_player calls before its "hit by the ball" reaction.</param>
/// <param name="State"><see cref="Cramps.StateSize"/> bytes of .rdata zero padding (End - 0x280), below the breath's (End - 0x200).</param>
internal sealed record CrampsSites(int Emptied, int PerFrame, BreathSites Breath, int StartFall, int Pending, int Random, int State);

/// <summary>Acceleration stat (<see cref="Stat"/>) and the shift count of each "sar edx,2" dividing its part of an acceleration time by 10.</summary>
internal sealed record AccelerationSites(int Stat, int[] Shifts);

/// <summary>Conditional jumps (je, 2 bytes) that, made inactive, skip the opening movie and the logos.</summary>
internal sealed record IntroSites(int[] Jumps);

/// <summary>
/// Finds the patch locations by signature, so that builds with the same code at other addresses
/// (1.00 / 1.10, no-DVD, repacks) can be patched. Every derived address is cross-checked.
/// </summary>
internal sealed class ExeLocator
{
	private readonly PeImage _image;
	private readonly PeSection _code;
	private readonly List<string> _problems = [];

	private ExeLocator(PeImage image)
	{
		_image = image;
		_code = image.Code;
	}

	/// <summary>Signatures of the 2D layer instructions that read the 256.0 constant (operand at +2).</summary>
	private static readonly string[] HalfReaderSignatures =
	[
		"D8 25 ?? ?? ?? ?? D9 ?? ?? ?? ?? DD D8 E8 ?? ?? ?? ?? 83 C4 20 C3",
		"D8 25 ?? ?? ?? ?? D9 ?? ?? ?? ?? DD D8 E8 ?? ?? ?? ?? 83 C4 0C C6 05",
		"D8 25 ?? ?? ?? ?? D9 ?? ?? ?? ?? E8 ?? ?? ?? ?? 83 C4 0C C6",
		"D8 25 ?? ?? ?? ?? D9 44 24 08 D8 D9 DF ?? ?? ?? ?? 75 14 D9",
		"D9 05 ?? ?? ?? ?? D8 25 ?? ?? ?? ?? D9 44 24 08 D8 D9 DF E0 F6 C4 41 7A",
		"D8 25 ?? ?? ?? ?? D9 44 24 10 D8 D9 DF ?? ?? ?? ?? 75 14 D9",
		"D9 05 ?? ?? ?? ?? D8 25 ?? ?? ?? ?? D9 44 24 10 D8 D9 DF E0 F6 C4 41 7A",
		"D8 15 ?? ?? ?? ?? DF E0 F6 C4 05 7B 08 DD D8 D9 05 ?? ?? ?? ?? E8 ?? ?? ?? ?? DA 4C",
		"D8 15 ?? ?? ?? ?? DF E0 F6 C4 05 7B 08 DD D8 D9 05 ?? ?? ?? ?? E8 ?? ?? ?? ?? ?? ?? ?? ?? ?? FF",
		"D8 05 ?? ?? ?? ?? D9 1D ?? ?? ?? ?? 8B 0E",
		"D8 25 ?? ?? ?? ?? D9 59 6C 8B 06",
	];

	private const string PatchedTurnThreshold = "66 83 FE 0C 72 ?? 8B 57 04 66 83 7A 30 3E";

	/// <summary>
	/// Ball kick relay (player, direction, speed, height): mov ecx,[esp+0xC] ; mov eax,ecx ; cdq ; ...
	/// Patched, its first 6 bytes become "jmp cave ; nop".
	/// </summary>
	private const string KickRelay = "8B 4C 24 0C 8B C1 99 83 E2 03 03 C2 8B 15 ?? ?? ?? ?? C1 F8 02 85 C9 89 42 74";
	private const string PatchedKickRelay = "E9 ?? ?? ?? ?? 90 99 83 E2 03 03 C2 8B 15 ?? ?? ?? ?? C1 F8 02 85 C9 89 42 74";

	/// <summary>
	/// Dribble touches while running: "call relay" (E8 at the given index) in the running states measured
	/// in game. The same code exists in other states (e.g. 0x5B11DE, 0x5B53EB, 0x5B5885 in the reference
	/// build); the signatures are long enough to keep only the measured ones.
	/// </summary>
	private static readonly (string Pattern, int Call)[] RunTouchSignatures =
	[
		("8B 0D ?? ?? ?? ?? 83 C4 0C 50 51 55 57 E8 ?? ?? ?? ?? 83 C4 0C 50 55 57 E8 ?? ?? ?? ?? 8A 17 57 88 15", 24),
		("00 50 51 33 C9 66 8B 4F 2C 51 57 E8 ?? ?? ?? ?? 33 D2 66 8B 57 2C 83 C4 0C 50 52 57 E8 ?? ?? ?? ?? 8A 07 57 A2", 28),
		("8B 4C 24 28 41 51 57 50 56 E8 ?? ?? ?? ?? 8A 16 56 88 15", 9),     // SnappedTouchIndex
        ("03 EE BE 10 00 00 00 56 55 53 57 E8 ?? ?? ?? ?? 8A 17 57 88 15", 11),
		("57 89 48 14 E8 ?? ?? ?? ?? 50 8B C5 E8 ?? ?? ?? ?? 8B 15 ?? ?? ?? ?? 50 52 56 57 E8 ?? ?? ?? ?? 8A 07 57 A2", 27),
	];

	/// <summary>The run touch whose direction is the stick angle rounded to 22.5 degrees.</summary>
	private const int SnappedTouchIndex = 2;

	/// <summary>Dribble touches while sprinting (the direction comes from [edi+0x30]).</summary>
	private static readonly (string Pattern, int Call)[] SprintTouchSignatures =
	[
		("83 C4 0C 50 33 C0 66 8B 47 30 50 57 E8 ?? ?? ?? ?? 8A 0F 57 88 0D", 12),
		("33 C9 66 8B 4F 30 83 C4 0C 50 51 57 E8 ?? ?? ?? ?? 8A 17 57 88 15", 12),
	];

	/// <summary>
	/// Dribble touch direction noise: index = player[0x12] * 32 + player[0x11] ; mov eax,[index * 0x348 +
	/// dribble accuracy] (address at +23) ; and eax,0x7F ; push 40 ; push eax ; call.
	/// </summary>
	/// <summary>Offsets in a player's stats record (0x348 bytes, 7 bits per stat): dribble accuracy and technique.</summary>
	private const int DribbleAccuracyStat = 0xA, TechniqueStat = 0x18;

	/// <summary>The game's dribble touch direction noise: it reads the technique (address at +23).</summary>
	private const string DribbleAccuracyReader = "0F B6 4F 12 0F B6 57 11 C1 E1 05 03 CA 69 C9 48 03 00 00 8B F0 8B 81 ?? ?? ?? ?? 83 E0 7F 6A 28 50 E8";

	/// <summary>
	/// Set piece (direct free kick) shot: push esi ; call ; xor edx,edx ; mov dx,[...] ; push 0 ; push edi ;
	/// push edx ; push esi ; call shot (at +20). Shots in open play call the same function from elsewhere.
	/// </summary>
	private const string FreeKickShot = "56 E8 ?? ?? ?? ?? 33 D2 66 8B 15 ?? ?? ?? ?? 6A 00 57 52 56 E8 ?? ?? ?? ?? 0F B6";
	private const int FreeKickShotCall = 20;

	/// <summary>Analog stick table reader: mov ebp,<table + 2> ; mov ebx,<pad copy> ; movzx esi,byte [ebx-2] ; test esi,esi.</summary>
	private const string StickTableReader = "BD ?? ?? ?? ?? BB ?? ?? ?? ?? 0F B6 73 FE 85 F6";

	/// <summary>Shot function entry: sub esp,0x14 ; fld dword [...]. Patched: jmp cave ; 4 x nop.</summary>
	private static readonly byte[] ShotEntry = [0x83, 0xEC, 0x14, 0xD9, 0x05];
	private const string PatchedShotEntry = "E9 ?? ?? ?? ?? 90 90 90 90 A1 ?? ?? ?? ?? 53 56 8B 74 24 20";

	/// <summary>Ball kick function (player, direction, speed, height, flag): push ebx/ebp/esi ; mov esi,[esp+0x10] ; ...</summary>
	private const string KickEntry = "53 55 56 8B 74 24 10 8A 06 33 DB 3A C3 74";
	private const string PatchedKickEntry = "E9 ?? ?? ?? ?? 90 90 8A 06 33 DB 3A C3 74";

	/// <summary>Ball flight: fdiv ; fimul ; fmul ; fadd [weight] (at +16) ; fmul [esp+0x58] ; fadd [eax] ; fstp [eax].</summary>
	private const string BallWeight = "D8 35 ?? ?? ?? ?? DA 4C 24 14 D8 0D ?? ?? ?? ?? D8 05 ?? ?? ?? ?? D8 4C 24 58 D8 00 D9 18";
	private const int BallWeightAdd = 16;

	/// <summary>
	/// Opening movie: "push edi ; xor edi,edi ; call skipRequested ; test ax,ax ; je play" - the movie
	/// function already returns early when skipping is requested (je at +11).
	/// </summary>
	private const string MovieSkip = "57 33 FF E8 ?? ?? ?? ?? 66 85 C0 74 18 6A 01 E8 ?? ?? ?? ?? 57 E8 ?? ?? ?? ?? 83 C4 08 5F 81 C4";
	private const string PatchedMovieSkip = "57 33 FF E8 ?? ?? ?? ?? 66 85 C0 90 90 6A 01 E8 ?? ?? ?? ?? 57 E8 ?? ?? ?? ?? 83 C4 08 5F 81 C4";
	private const int MovieSkipJump = 11;

	/// <summary>
	/// Logos: a logo flagged as skippable ends at once, with a fast fade, when a button is pressed
	/// (je at +21: flag ; je at +36: button). Both inactive = the game's own skip path for every logo.
	/// </summary>
	private const string LogoSkip = "8B 46 08 8D 7E 08 C1 E0 04 F6 80 ?? ?? ?? ?? 01 BB 04 00 00 00 74 1E 6A 00 E8 ?? ?? ?? ?? 83 C4 04 F6 C4 40 74 0F 8B 07";
	private static readonly int[] LogoSkipJumps = [21, 36];

	public static (DisplaySites? Display, DirectionSites? Direction, DribbleSites? Dribble, IntroSites? Intro, FreeKickSites? FreeKick, ShotSites? Shot, bool AlreadyPatched, List<string> Problems) Locate(byte[] exe)
	{
		var locator = new ExeLocator(new PeImage(exe));
		var (display, patched) = locator.FindDisplay();
		// a patch without the display fix leaves the 2D width alone but lowers the turn threshold
		// (0x20 -> 0x0C), hooks the kick relay, the kick function or the shot function, or skips the opening movie
		patched |= locator.Hits(PatchedTurnThreshold).Count == 1 || locator.Hits(PatchedKickRelay).Count == 1
			|| locator.Hits(PatchedKickEntry).Count == 1 || locator.Hits(PatchedShotEntry).Count == 1 || locator.Hits(PatchedMovieSkip).Count == 1;
		int displayProblems = locator._problems.Count;
		var direction = locator.FindDirection();
		if (locator._problems.Count > displayProblems) direction = null;
		int otherProblems = locator._problems.Count;
		var dribble = locator.FindDribble();
		if (locator._problems.Count > otherProblems) dribble = null;
		otherProblems = locator._problems.Count;
		var intro = locator.FindIntro();
		if (locator._problems.Count > otherProblems) intro = null;
		otherProblems = locator._problems.Count;
		var freeKick = locator.FindFreeKick();
		if (locator._problems.Count > otherProblems) freeKick = null;
		otherProblems = locator._problems.Count;
		var shot = locator.FindShot();
		if (locator._problems.Count > otherProblems) shot = null;
		return (displayProblems == 0 ? display : null, direction, dribble, intro, freeKick, shot, patched, locator._problems);
	}

	private FreeKickSites? FindFreeKick()
	{
		int shot = Unique(FreeKickShot, "Hook.FreeKick");
		int kick = Unique(KickEntry, "Hook.FreeKick");
		int weight = Unique(BallWeight, "Hook.FreeKick");
		var rdata = _image.Named(".rdata");
		int state = rdata != null && _image.Matches(rdata.End - 0x30, new byte[0x30]) ? rdata.End - 0x30 : 0;
		int keyState = _image.ImportSlot("USER32.dll", "GetAsyncKeyState");
		int moduleHandle = _image.ImportSlot("KERNEL32.dll", "GetModuleHandleA");
		int procAddress = _image.ImportSlot("KERNEL32.dll", "GetProcAddress");
		int tickCount = _image.ImportSlot("KERNEL32.dll", "GetTickCount");
		bool imports = keyState != 0 && moduleHandle != 0 && procAddress != 0 && tickCount != 0;
		if (state == 0 || !imports) Problem("Hook.FreeKick", 0);
		int stick = Unique(StickTableReader, "Hook.FreeKick");
		int buttons = HeldButtonsOf("Hook.FreeKick");
		if (shot == 0 || kick == 0 || weight == 0 || state == 0 || !imports || stick == 0 || buttons == 0) return null;

		// the ball weight constant is a positive float (188.0 in the reference build)
		int weightConstant = _image.ReadInt32(weight + BallWeightAdd + 2);
		if (!(_image.ReadFloat(weightConstant) is > 0f and < 10000f)) { Problem("Hook.FreeKick", weight); return null; }
		int call = shot + FreeKickShotCall;
		return new FreeKickSites(call, _image.Rel32Target(call), kick, weight + BallWeightAdd, weightConstant, state)
		{
			KeyStateImport = keyState,
			ModuleHandleImport = moduleHandle,
			ProcAddressImport = procAddress,
			TickCountImport = tickCount,
			StickTable = _image.ReadInt32(stick + 1) - 2,
			HeldButtons = buttons,
		};
	}

	/// <summary>The pads' held buttons, from <see cref="PadButtonsReader"/>: 0 when it is not found as expected.</summary>
	private int HeldButtonsOf(string whatKey)
	{
		int at = Unique(PadButtonsReader, whatKey);
		return at != 0 && _image.ReadInt32(at + 5) == _image.ReadInt32(at + 11) + 8 ? _image.ReadInt32(at + 5) : 0;
	}

	private ShotSites? FindShot()
	{
		int setPiece = Unique(FreeKickShot, "Hook.ShotPower");
		if (setPiece == 0) return null;
		int call = setPiece + FreeKickShotCall, entry = _image.Rel32Target(call);
		if (!_image.Matches(entry, ShotEntry)) { Problem("Hook.ShotPower", entry); return null; }
		int active = Unique(ActivePlayerReader, "Hook.ShotPower");
		int stick = Unique(StickTableReader, "Hook.ShotPower");
		int kick = Unique(KickEntry, "Hook.ShotPower");
		var rdata = _image.Named(".rdata");
		int scores = rdata != null && _image.Matches(rdata.End - 0x40, new byte[0x10]) ? rdata.End - 0x40 : 0;
		int kickCall = Unique(ShotKickCall, "Hook.ShotPower");
		int foot = Unique(FootReader, "Hook.ShotPower");
		int buttons = HeldButtonsOf("Hook.ShotPower");
		if (kickCall != 0 && _image.Rel32Target(kickCall + 10) != kick) kickCall = 0;
		if (active == 0 || stick == 0 || kick == 0 || scores == 0 || kickCall == 0 || foot == 0 || buttons == 0) { Problem("Hook.ShotPower", 0); return null; }
		return new ShotSites(entry, _image.ReadInt32(entry + 5), call + 5)
		{
			ActivePlayers = _image.ReadInt32(active + 6),
			Players = _image.ReadInt32(active + 41),
			StickTable = _image.ReadInt32(stick + 1) - 2,
			HeldButtons = buttons,
			KickEntry = kick,
			HumanScores = scores,
			KickCall = kickCall + 10,
			FavouredFoot = _image.ReadInt32(foot + 29),
		};
	}

	/// <summary>
	/// The copy of a pad's buttons into its player: shl ecx,3 ; mov ebp,[ecx+held] (+5) ; mov ecx,[ecx+pressed] (+11), with
	/// ecx = pad * 3 before the shift. Held is 8 bytes after pressed.
	/// </summary>
	private const string PadButtonsReader = "C1 E1 03 8B A9 ?? ?? ?? ?? 8B 89 ?? ?? ?? ??";

	/// <summary>
	/// The game's own foot check: foot of the animation ([[player+4]+0x2D]) against the favoured foot (stat, bit 0,
	/// address at +29): movzx eax,[esi+0x11] ; mov ecx,[esi+4] ; movzx edx,[ecx+0x2D] ; ... ; and eax,1 ; cmp edx,eax.
	/// </summary>
	private const string FootReader = "0F B6 46 11 8B 4E 04 0F B6 51 2D 57 0F B6 7E 12 C1 E7 05 03 F8 69 FF 48 03 00 00 8B 87 ?? ?? ?? ?? 83 E0 01 3B D0";

	/// <summary>The shot's kick: push 0 ; push edi ; push ebx ; push ebp ; push esi ; mov [esp+0x4C],eax ; call kick (+10).</summary>
	private const string ShotKickCall = "6A 00 57 53 55 56 89 44 24 4C E8 ?? ?? ?? ?? 56 E8";

	/// <summary>
	/// The other team's active player: xor ecx,1 ; mov al,[ecx*2 + active players] (+6) ; ... ; add edx,players (+41).
	/// </summary>
	private const string ActivePlayerReader = "83 F1 01 8A 04 4D ?? ?? ?? ?? 3C FF 74 0E 0F B6 C0 99 8B 0D ?? ?? ?? ?? F7 F9 EB 05 BA 01 00 00 00 8D 14 D2 C1 E2 06 81 C2 ?? ?? ?? ??";

	/// <summary>Player target setter (player, x, z): push esi ; mov esi,[esp+8] ; cmp byte [esi+0x16],7 ; jne ; jmp [...].</summary>
	private const string TargetSetter = "56 8B 74 24 08 80 7E 16 07 0F 85 ?? ?? ?? ?? FF 25";

	/// <summary>
	/// Maximum running speed: lea edx,[eax+eax*2] ; movzx eax,[esi+0x4A] ; shl edx,2 ; shl eax,4 ; sub edx,eax ;
	/// add edx,0x1D76 ; mov [esi+0x46],edx (at +23). 7542 + 12 * (stat - 40) * 100 / 60 - 16 * player[0x5C].
	/// </summary>
	private const string MaxSpeed = "8D 14 40 0F B6 46 4A C1 E2 02 C1 E0 04 2B D0 81 C2 76 1D 00 00 89 56 46";

	/// <summary>Lob decision: mov eax,[esi+0xB0] ; test ah,4 (L1). Seven sites; the eighth pushes edi first.</summary>
	private const string LobButtons = "8B 86 B0 00 00 00 F6 C4 04";
	private const string LobButtonsPushEdi = "8B 86 B0 00 00 00 57 33 FF F6 C4 04";
	private const int LobButtonReadCount = 8;

	/// <summary>
	/// Buttons rebuilt every frame: mov ecx,[esi+0xB0] ; mov eax,[esi+0xB4] ; and ecx,400h (at +12) ; or ecx,eax ;
	/// mov [esi+0xB0],ecx. Only L1 survives there, so the super shot's L1 + R1 is read just before the "and".
	/// </summary>
	private const string ButtonRebuild = "8B 8E B0 00 00 00 8B 86 B4 00 00 00 81 E1 00 04 00 00 0B C8";
	private const int ButtonRebuildAnd = 12;

	public static LobSites? LocateLob(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> All(string pattern) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(pattern).FindAll(image, s))];
		var reads = All(LobButtons);
		reads.AddRange(All(LobButtonsPushEdi));
		var rebuild = All(ButtonRebuild);
		return reads.Count == LobButtonReadCount && rebuild.Count == 1 ? new LobSites([.. reads], rebuild[0] + ButtonRebuildAnd) : null;
	}

	/// <summary>The shot decision: sub esp,0x34 ; push esi ; mov esi,[esp+0x3C] ; jmp [protected].</summary>
	private const string LobDecisionEntry = "83 EC 34 56 8B 74 24 3C FF 25 ?? ?? ?? ??";

	/// <summary>
	/// Rechecks at the start of a shot case: push 1 ; push edi ; call first ; add esp,8 ; test eax,eax ; jne ... then the same for a second
	/// function and, after a third, the one whose target is the second stub (the calls are at +3, +22 and +41).
	/// </summary>
	private const string LobRechecks = "6A 01 57 E8 ?? ?? ?? ?? 83 C4 08 85 C0 0F 85 ?? ?? ?? ?? 6A 01 57 E8 ?? ?? ?? ?? 83 C4 08 85 C0 0F 85 ?? ?? ?? ?? 6A 01 57 E8 ?? ?? ?? ?? 83 C4 08 85 C0 0F 85";

	public static LobDecisionSites? LocateLobDecision(byte[] exe)
	{
		var image = new PeImage(exe);
		// the game's own code only: the sections added by the protection hold bytes that look like anything
		List<int> All(string pattern) => new Signature(pattern).FindAll(image, image.Code);
		var entries = All(LobDecisionEntry);
		if (entries.Count != 1) return null;
		var calls = All("E8 ?? ?? ?? ??").Where(at => image.Rel32Target(at) == entries[0]).ToArray();
		var checks = All(LobRechecks);
		if (calls.Length != 4 || checks.Count == 0) return null;   // 0x4E3B94, 0x549B9A (in the one-two / pass check), 0x5BC10D and 0x5BC213
		int first = image.Rel32Target(checks[0] + 3), second = image.Rel32Target(checks[0] + 41);
		if (checks.Any(at => image.Rel32Target(at + 3) != first || image.Rel32Target(at + 41) != second) || first == second) return null;
		// both are "jmp dword [pointer]" stubs
		if (!image.Matches(first, [0xFF, 0x25]) || !image.Matches(second, [0xFF, 0x25])) return null;
		return new LobDecisionSites(entries[0], calls, first, image.ReadInt32(first + 2), second, image.ReadInt32(second + 2));
	}

	/// <summary>The last step of the shot's direction: xor ecx,ecx ; mov cx,[esi+0x28] ; push ecx ; push ebp ; call angle_difference ; add esp,8 ; mov ebx,eax ; cmp bx,0x58.</summary>
	private const string ManualShotHook = "33 C9 66 8B 4E 28 51 55 E8 ?? ?? ?? ?? 83 C4 08 8B D8 66 83 FB 58";

	/// <summary>
	/// The angle from a player to the ball's predicted places, in the shot decision: push 0xA ; mov [esp+0x38],ebp ; call ; mov ecx,[ball] ;
	/// mov edx,[ecx+eax*4+0xB7C] ; mov eax,[ecx+eax*4+0x47C] ; push edx ; push eax ; push esi ; call angle_to_point (at +34).
	/// </summary>
	private const string AnglePointCall = "6A 0A 89 6C 24 38 E8 ?? ?? ?? ?? 8B 0D ?? ?? ?? ?? 8B 94 81 7C 0B 00 00 8B 84 81 7C 04 00 00 52 50 56 E8 ?? ?? ?? ??";

	public static ManualShotSites? LocateManualShot(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> All(string pattern) => new Signature(pattern).FindAll(image, image.Code);
		var hook = All(ManualShotHook);
		var angle = All(AnglePointCall);
		var stick = All(StickTableReader);
		if (hook.Count != 1 || angle.Count != 1 || stick.Count != 1) return null;
		int anglePoint = image.Rel32Target(angle[0] + 34);
		return new ManualShotSites(hook[0], hook[0] + 6, anglePoint, image.ReadInt32(stick[0] + 1) - 2);
	}

	public static SpeedSites? LocateSpeed(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(MaxSpeed).FindAll(image, s)).ToList();
		return hits.Count == 1 ? new SpeedSites(hits[0], hits[0] + 21) : null;
	}

	/// <summary>
	/// Sprint stride: mov edx,[esi+0x58] ; xor ecx,ecx ; mov cx,[esi+0x26] ; add cx,0x800 ; ... ; push 0x1000 (at +26) ;
	/// then the facing rounded to 22.5 degrees is turned towards the stick by at most that.
	/// </summary>
	private const string SprintTurnLimit = "8B 56 58 33 C9 66 8B 4E 26 66 81 C1 00 08 8D 04 40 8D 84 98 ?? ?? ?? ?? 03 C2 68 00 10 00 00 89 44 24 44";

	/// <summary>
	/// Sprint touch: mov eax,[ball] (+1) ; ... ; push eax (speed, at +58) ; xor eax,eax ; mov ax,[edi+0x30] ; push eax ; push edi ; call relay.
	/// </summary>
	private const string SprintTouch = "A1 ?? ?? ?? ?? 8B 88 FC 07 00 00 57 89 48 14 E8 ?? ?? ?? ?? 83 C0 04 50 8B C6 E8 ?? ?? ?? ?? " +
		"8B 0D ?? ?? ?? ?? 33 D2 66 8B 57 2C 83 C4 08 50 51 52 57 E8 ?? ?? ?? ?? 83 C4 0C 50 33 C0 66 8B 47 30 50 57 E8";

	/// <summary>
	/// The other foot's sprint touch: xor ecx,ecx ; mov cx,[edi+0x30] (direction) ; add esp,0xC ; push eax (speed) ;
	/// push ecx ; push edi ; call relay.
	/// </summary>
	private const string SprintOtherTouch = "33 C9 66 8B 4F 30 83 C4 0C 50 51 57 E8 ?? ?? ?? ?? 8A 17 57 88 15";

	/// <summary>
	/// Sprint stride: cmp ax,8 ; jae ; pop edi ; xor eax,eax ; pop esi ; add esp,0x28 ; ret ; cmp ax,0x50 (byte at +16) ;
	/// jb: from 0x50/256 of a turn, the normal dribble stride takes over (turning animation).
	/// </summary>
	private const string SprintTurnAnimation = "66 3D 08 00 73 08 5F 33 C0 5E 83 C4 28 C3 66 3D 50 00 72";

	/// <summary>
	/// Loose ball state (27, not pressing): mov [esp+0x20],edi ; call (direction) ; add esp,0x10 ; cmp edi,0xA0 (at +12) ; jge fail ; push 0x50 ;
	/// push edi ; push esi ; call take-ball attempt.
	/// </summary>
	private const string TackleRange = "89 7C 24 20 E8 ?? ?? ?? ?? 83 C4 10 81 FF A0 00 00 00 7D ?? 6A 50 57 56 E8";

	/// <summary>
	/// Pass gauge to distance: mov al,[edi+0x4D] ; cmp al,0x80 ; jb ; mov eax,0x3800 ; jmp ; movzx eax,al (at +14) ; shr eax,3 ;
	/// imul eax,eax,0x380 ; add eax,0x800.
	/// </summary>
	private const string LoftedGauge = "8A 47 4D 3C 80 72 07 B8 00 38 00 00 EB 0C 0F B6 C0 C1 E8 03 69 C0 80 03 00 00 05 00 08 00 00";

	/// <summary>Receiver angle: cmp ax,0x38 ; jae ; cmp word [esp+0x1C],0x20 (the byte at +11) ; jae.</summary>
	private const string LoftedAngle = "66 3D 38 00 73 ?? 66 83 7C 24 1C 20 73";

	/// <summary>
	/// Pass point: mov eax,[edi+0xA8] ; push eax ; push ebx ; call cos ; mov ecx,[edi+0xA8] (at +13) ; mov ebp,[esp+0x20] ;
	/// push ecx ; add eax,ebp ; push ebx ; mov [edi+0x9C],eax ; call sin.
	/// </summary>
	private const string PassLead = "8B 87 A8 00 00 00 50 53 E8 ?? ?? ?? ?? 8B 8F A8 00 00 00 8B 6C 24 20 51 03 C5 53 89 87 9C 00 00 00 E8";

	public static PassLeadSites? LocatePassLead(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(PassLead).FindAll(image, s)).ToList();
		return hits.Count == 1 ? new PassLeadSites(hits[0], hits[0] + 13) : null;
	}

	// Each ?? matches one byte. Use it for branch displacements and data addresses that can move between builds.
	private const string PassGaugeDispatchSignature = "0F B6 46 16 E9 ?? ?? ?? ?? 0F 87 ?? ?? ?? ?? 0F B6 80 ?? ?? ?? ?? FF 24 85";
	private const string PassGaugeKickSignature = "53 55 56 8B 74 24 10 8A 06 33 DB 3A C3 74 ?? 39 5C 24 20 74 ?? 53 E8";
	private const string PassGaugeHudSetterSignature = "8B 4C 24 08 B8 80 00 00 00 3B C8 7E 04 89 44 24 08 A1 ?? ?? ?? ?? DB 44 24 08 83 C8 06 A3 ?? ?? ?? ??";
	private const string PassGaugeHudPaintSignature = "8B 4C 24 10 51 8B D5 E8 ?? ?? ?? ?? D9 44 24 14 D8 1D ?? ?? ?? ??";
	private const string PassGaugeHudSideSignature = "0F B6 15 ?? ?? ?? ?? 8B 4C 24 0C 51 33 D0 52 E8 ?? ?? ?? ?? 83 C4 08";
	private const string PassGaugePadInputSignature = "8B 90 ?? ?? ?? ?? 8B 80 ?? ?? ?? ?? 57 72 04 33 FF EB 0B 0F B6 F9 66 8B 3C BD";
	private const string PassGaugeInputBlockedSignature = "A0 ?? ?? ?? ?? 84 C0 75 ?? A0 ?? ?? ?? ?? 84 C0 74 ?? 89 2D ?? ?? ?? ?? 8B 8E B0 00 00 00";
	private const string PassGaugeRestartSignature = "0F B6 05 ?? ?? ?? ?? 83 F8 06 77 ?? 8A 0D ?? ?? ?? ?? FF 24 85 ?? ?? ?? ?? 84 C9";
	private const string PassGaugeCarrierSignature = "8A 06 3A 05 ?? ?? ?? ?? 0F 85 ?? ?? ?? ?? 85 AE B0 00 00 00 0F 84";
	private const string PassGaugeDispatchContinuationSignature = "3B 05 ?? ?? ?? ?? E9 ?? ?? ?? ??";
	private const string PassGaugeHudDrawSignature = "83 EC 10 8B 0D ?? ?? ?? ?? D9 44 24 14 33 C0 85 D2";

	/// <summary>The start of the player state dispatch: where the shot gauge's fill is slowed (the same place the pass gauges hook).</summary>
	public static ShotGaugeSites? LocateShotGauge(byte[] exe)
	{
		var image = new PeImage(exe);
		var signature = new Signature(PassGaugeDispatchSignature);
		var hits = image.Sections.Where(section => section.IsCode)
			.SelectMany(section => signature.FindAll(image, section)).Take(2).ToArray();
		if (hits.Length != 1) return null;
		int dispatch = hits[0], continuation = image.Rel32Target(dispatch + 4);
		if (!new Signature(PassGaugeDispatchContinuationSignature).IsAt(image, continuation) ||
			image.Rel32Target(continuation + 6) != dispatch + 9)
			return null;
		return new ShotGaugeSites(dispatch, continuation);
	}

	public static PassGaugeSites? LocatePassGauges(byte[] exe)
	{
		var image = new PeImage(exe);
		int Find(string pattern)
		{
			var signature = new Signature(pattern);
			var hits = image.Sections.Where(section => section.IsCode)
				.SelectMany(section => signature.FindAll(image, section)).Take(2).ToArray();
			return hits.Length == 1 ? hits[0] : 0;
		}

		// Player state dispatch after input is copied; the jump replays its state comparison.
		int dispatch = Find(PassGaugeDispatchSignature);
		int kick = Find(PassGaugeKickSignature);
		int hud = Find(PassGaugeHudSetterSignature);
		// Find the final fill draw call, after the widget has applied its visibility rules.
		int hudPaint = Find(PassGaugeHudPaintSignature);
		int hudSide = Find(PassGaugeHudSideSignature);
		int input = Find(PassGaugePadInputSignature);
		int blocked = Find(PassGaugeInputBlockedSignature);
		int restart = Find(PassGaugeRestartSignature);
		int carrier = Find(PassGaugeCarrierSignature);
		if (dispatch == 0 || kick == 0 || hud == 0 || hudPaint == 0 || hudSide == 0 || input == 0 || blocked == 0 || restart == 0 || carrier == 0 ||
			LocatePassLead(exe) is not { } lead)
			return null;

		int continuation = image.Rel32Target(dispatch + 4);
		if (!new Signature(PassGaugeDispatchContinuationSignature).IsAt(image, continuation) ||
			image.Rel32Target(continuation + 6) != dispatch + 9)
			return null;

		int blockedAddress = image.ReadInt32(blocked + 1);
		int heldAddress = image.ReadInt32(input + 2);
		if (image.ReadInt32(blocked + 10) != blockedAddress + 1 ||
			image.ReadInt32(input + 8) != heldAddress - 8)
			return null;

		// The extracted operands must point into mapped non-code memory.
		int hudFlags = image.ReadInt32(hud + 18);
		int hudRender = hudPaint + 7;
		int hudDraw = image.Rel32Target(hudRender);
		if (!new Signature(PassGaugeHudDrawSignature).IsAt(image, hudDraw))
			return null;
		int hudSideAddress = image.ReadInt32(hudSide + 3);

		int restartAddress = image.ReadInt32(restart + 3);
		int carrierAddress = image.ReadInt32(carrier + 4);
		bool IsData(int address, int length) => image.Sections.Any(section =>
			!section.IsCode && address >= section.Va &&
			(long)address + length <= (long)section.Va + section.VirtualSize);
		if (!IsData(hudSideAddress, 1) || !IsData(hudFlags, 4) || image.ReadInt32(hud + 30) != hudFlags || !IsData(restartAddress, 1) || !IsData(carrierAddress, 1) ||
			!IsData(blockedAddress, 2) || !IsData(heldAddress, 7 * 24 + 4))
			return null;

		return new(dispatch, continuation, kick, lead.First, lead.Second, hud, hudFlags, hudRender, hudDraw, hudSideAddress,
			restartAddress, blockedAddress, carrierAddress, heldAddress);
	}
	/// <summary>
	/// xor edx,edx ; mov dx,[esi+0x26] ; push 100h ; push edx ; push ebx ; call turn ; mov [esi+0x26],ax ; mov [esi+0x28],ax ;
	/// mov [esi+0x42],ax ; mov al,[esi] ; mov cl,[carrier id] ; add esp,0x28 ; cmp al,cl (the game itself tells the carrier here).
	/// </summary>
	private const string CarrierTurnFirst = "33 D2 66 8B 56 26 68 00 01 00 00 52 53 E8 ?? ?? ?? ?? 66 89 46 26 66 89 46 28 66 89 46 42 8A 06 8A 0D ?? ?? ?? ?? 83 C4 28 3A C1";

	/// <summary>xor ecx,ecx ; cmp word [eax+0x30],0x16 ; mov al,[esi+0x63] ; setne cl ; dec ecx ; and ecx,0x80 ; add ecx,100h.</summary>
	private const string CarrierTurnSecond = "33 C9 66 83 78 30 16 8A 46 63 0F 95 C1 49 81 E1 80 00 00 00 81 C1 00 01 00 00";

	/// <summary>fiadd [ebp] ; call float-to-int ; mov [ebp],eax ; mov edx,[esi] ; xor eax,eax ; mov ax,[edi] ; push edx ; push eax ; call ; mov [esp+20h],eax ; fild [esp+20h]: the rolling ball (state 2) of the flight code, before its direction is read (0x4762BF in the reference build).</summary>
	private const string GroundPassCurveRolling = "DA 45 00 E8 ?? ?? ?? ?? 89 45 00 8B 16 33 C0 66 8B 07 52 50 E8 ?? ?? ?? ?? 89 44 24 20 DB 44 24 20";

	/// <summary>fild [esi] ; mov edx,[esp+50h] ; cmp byte [edx],0 ; fmul [esp+58h] ; fmul [2048.0] ; jz: the curve of the flying ball (0x47594D in the reference build).</summary>
	private const string GroundPassCurveFlying = "DB 06 8B 54 24 50 80 3A 00 D8 4C 24 58 D8 0D ?? ?? ?? ?? 74";

	/// <summary>mov [last pass],eax ; mov byte [ecx+62h],4 ; movzx ecx,[esi+4Ch] ; mov eax,ecx ; add esp,2Ch ; sub eax,3 ; jz near: after the kick of the ground pass code (0x5A6399).</summary>
	private const string GroundPassCurveKick = "A3 ?? ?? ?? ?? C6 41 62 04 0F B6 4E 4C 8B C1 83 C4 2C 83 E8 03 0F 84";

	/// <summary>mov [ecx+67h],bl ; mov ecx,[ball pointer] ; mov [..],bl ; jnz: inside the kick function, where it clears the ball's counters (0x47814D).</summary>
	private const string GroundPassCurveClear = "88 59 67 8B 0D ?? ?? ?? ?? 88 1D ?? ?? ?? ?? 75";

	/// <summary>mov [ecx+6Ah],ax ; mov al,[esi+4Ch] ; add esp,4 ; cmp al,3 ; jz ; cmp al,7 ; jz: the ground pass code writes the ball's curl (0x5A632C).</summary>
	private const string GroundPassCurveCurl = "66 89 41 6A 8A 46 4C 83 C4 04 3C 03 74 ?? 3C 07 74";

	public static GroundPassCurveSites? LocateGroundPassCurve(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string pattern) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(pattern).FindAll(image, s))];
		var rolling = Find(GroundPassCurveRolling);
		var flying = Find(GroundPassCurveFlying);
		var kick = Find(GroundPassCurveKick);
		var clear = Find(GroundPassCurveClear);
		var curl = Find(GroundPassCurveCurl);
		var foot = Find(FootReader);
		var rdata = image.Named(".rdata");
		if (rolling.Count != 1 || flying.Count != 1 || kick.Count != 1 || clear.Count != 1 || curl.Count != 1 || foot.Count != 1 || rdata == null) return null;
		int call = image.Rel32Target(rolling[0] + 3), two = image.ReadInt32(flying[0] + 15);
		int flag = rdata.End - 0x108;   // below the cross gauge (0xA8 and 0x44 bytes) and the display's constants (0x100)
		bool isData = image.Sections.Any(s => !s.IsCode && two >= s.Va && (long)two + 4 <= (long)s.Va + s.VirtualSize);
		int curve = image.ReadInt32(foot[0] + 29) + 0x14;   // the favoured foot reader gives the start of a player's stats, the Curve stat is at +0x14
		return isData && image.Matches(flag, new byte[8]) ? new GroundPassCurveSites(rolling[0] + 11, call, two, kick[0], clear[0] + 3, curl[0], flag, curve) : null;
	}

	/// <summary>The sites of <see cref="ShotCurve"/>, the shot function's kick call being <paramref name="call"/> (<see cref="ShotSites.KickCall"/>); the flag is the byte after the pass curve's, in the same padding.</summary>
	public static ShotCurveSites? LocateShotCurve(byte[] exe, int call)
	{
		var image = new PeImage(exe);
		var clear = new Signature(GroundPassCurveClear).FindAll(image, image.Code).ToList();
		var rdata = image.Named(".rdata");
		if (LocateCurve(exe) is not { } step || clear.Count != 1 || rdata == null) return null;
		int flag = rdata.End - 0x107;
		return image.Matches(flag - 1, new byte[8]) ? new ShotCurveSites(call, clear[0] + 3, step, flag) : null;
	}

	public static CarrierTurnSites? LocateCarrierTurn(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string pattern) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(pattern).FindAll(image, s))];
		var first = Find(CarrierTurnFirst);
		var second = Find(CarrierTurnSecond);
		if (first.Count != 1 || second.Count != 1) return null;
		int carrier = image.ReadInt32(first[0] + 34);
		bool isData = image.Sections.Any(s => !s.IsCode && carrier >= s.Va && (long)carrier + 1 <= (long)s.Va + s.VirtualSize);
		return isData ? new CarrierTurnSites(first[0] + 7, second[0] + 22, carrier) : null;
	}

	/// <summary>
	/// mov ecx,[edx+stat] ; shr ecx,8 ; and ecx,7Fh ; mov eax,66666667h ; imul ecx ; sar edx,2 ; mov ecx,edx ; shr ecx,1Fh ; add ecx,edx ;
	/// mov edx,11h ; sub edx,ecx ; push edx ; call: the frames to wait, 17 - stat / 10 (unique; 0x4E3990 in the reference build).
	/// </summary>
	private const string StrideWindowCode = "8B 8A ?? ?? ?? ?? C1 E9 08 83 E1 7F B8 67 66 66 66 F7 E9 C1 FA 02 8B CA C1 E9 1F 03 CA BA 11 00 00 00 2B D1 52 E8";

	/// <summary>
	/// Ball flight, ground contact: jz ; add word [ecx],ax ; jmp ; sub word [ecx],ax ; add word [ebx],0x40 ; mov ebx,[esi] ; mov eax,ebx:
	/// the curl's change (the ball's curl turns the other way for the other side) and the step added to it at each frame of contact. The first 14 bytes
	/// (up to the add) are what <see cref="ShotCurve"/> replaces: the mov ebx,[esi] after them is also the target of a jump from earlier in the function.
	/// </summary>
	private const string CurveStepCode = "74 05 66 01 01 EB 03 66 29 01 66 83 03 40 8B 1E 8B C3";

	/// <summary>The address of the curl change (see <see cref="ShotCurve"/>), or null when not found exactly once.</summary>
	public static int? LocateCurve(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(CurveStepCode).FindAll(image, s)).ToList();
		return hits.Count == 1 ? hits[0] : null;
	}

	/// <summary>
	/// The first 0x3E bytes of the first referee's record (id 0, Mario): in the data, not code (0xBEB5C8 in the reference build; the
	/// whole 0x68-byte record is unique, its foul values from +0x3E are what the option writes).
	/// </summary>
	private const string RefereeFirstRecord = "00 00 3A 00 0D 00 00 00 0D 00 00 00 00 00 00 00 00 00 00 00 C1 00 00 02 10 00 08 5B 08 24 50 09 07 07 02 02 63 01 00 00 10 02 03 00 08 01 03 04 03 03 05 03 02 03 04 04 03 03 03 01 05 00";

	/// <summary>
	/// The referee table, from its first record (see <see cref="RefereeFirstRecord"/>); null when it is not found exactly once or when
	/// a menu referee's record (<see cref="RefereeLadder.Ids"/>) does not carry its id.
	/// </summary>
	public static RefereeSites? LocateReferees(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => !s.IsCode).SelectMany(s => new Signature(RefereeFirstRecord).FindAll(image, s)).ToList();
		if (hits.Count != 1) return null;
		int table = hits[0];
		foreach (int id in RefereeLadder.Ids)
		{
			int record = table + id * RefereeLadder.RecordSize;
			if (image.SectionOf(record) is not { IsCode: false } section || record + RefereeLadder.RecordSize > section.End || (image.ReadInt32(record) & 0xFFFF) != id) return null;
		}
		return new RefereeSites(table);
	}

	/// <summary>
	/// push ebp ; call (the referee record of the match) ; push 63h ; mov esi,eax ; call (rand) ; movzx edx,[esi+0x12] (the box byte) ;
	/// add esp,8 ; cmp edx,eax ; jl ; cmp di,9 ; jge ; sub edi,0Ah ; mov [esp+0x40],edi: the game's dice for a light foul in the fouler's own
	/// box (unique; the push 63h is 0x52BDE4 in the reference build).
	/// </summary>
	private const string BoxDice = "55 E8 ?? ?? ?? ?? 6A 63 8B F0 E8 ?? ?? ?? ?? 0F B6 56 12 83 C4 08 3B D0 7C 06 66 83 FF 09 7D 07 83 EF 0A 89 7C 24 40";

	/// <summary>Bytes of the dice code the box cut replaces, from the push 63h up to the sub edi,0Ah included.</summary>
	public const int BoxDiceLength = 29;

	/// <summary>The dice of the box rule (see <see cref="BoxDice"/>): <c>Entry</c> is its push 63h, the code goes on at <c>Entry + <see cref="BoxDiceLength"/></c>.</summary>
	public static BoxCutSites? LocateBoxCut(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(BoxDice).FindAll(image, s)).ToList();
		return hits.Count == 1 ? new BoxCutSites(hits[0] + 6) : null;
	}

	/// <summary>
	/// The end of the foul function's card decision: cmp byte [game mode],5 ; jz ; test ebx,ebx ; jle ; cmp ebx,5 ; jl ; mov ebx,1 ;
	/// mov [result],bl ; movzx eax,[ebp+0x12] ; movzx ecx,[ebp+0x11] ; shl eax,5 ; add eax,ecx (the second foul path has the same first part; 0x52C14C in the reference build).
	/// </summary>
	private const string PenaltyCard = "80 3D ?? ?? ?? ?? 05 74 09 85 DB 7E 05 83 FB 05 7C 05 BB 01 00 00 00 88 1D ?? ?? ?? ?? 0F B6 45 12 0F B6 4D 11 C1 E0 05 03 C1";

	/// <summary>
	/// The foul function writes the foul point and the flags (mov edx,[esp+0x2c] ; mov [x],eax ; ... ; mov [fouler],bl ; ... ; mov [z],edx ;
	/// mov [fouled],bl ; jz ; cmp eax,ebp ; jnz ; mov byte [advantage],1 ; jmp ; cmp eax,ebp ; jnz ; mov byte [advantage],0 ;
	/// mov byte [given],1): unique; 0x52BE43 in the reference build.
	/// </summary>
	private const string PenaltyFlags = "8B 54 24 2C A3 ?? ?? ?? ?? 8B 44 24 48 88 1D ?? ?? ?? ?? 8B 5C 24 10 3B C5 8B 44 24 3C 89 0D ?? ?? ?? ?? 89 15 ?? ?? ?? ?? 88 1D ?? ?? ?? ?? 74 0D 3B C5 75 1D C6 05 ?? ?? ?? ?? 01 EB 26 3B C5 75 10 C6 05 ?? ?? ?? ?? 00 C6 05 ?? ?? ?? ?? 01 EB 19";

	/// <summary>mov al,[esp+0x3c] (the foul type) ; mov [type],al ; mov byte [..],0 ; xor ecx,ecx ; mov eax,... (unique; 0x52BEF8 in the reference build).</summary>
	private const string PenaltyType = "8A 44 24 3C A2 ?? ?? ?? ?? C6 05 ?? ?? ?? ?? 00 33 C9 B8 ?? ?? ?? ??";

	/// <summary>
	/// The game's own box test of the light fouls: mov edx,[esp+0x2c] ; mov eax,[esp+0x24] ; push edx ; push eax ; call (which box the point is in) ;
	/// movsx ecx,word [esi+0x14] ; neg ecx ; add esp,8 ; cmp eax,ecx ; jnz ; push ebp ; call ; push 63h (the second foul path has the same box test without the push 63h; the call is 0x52BDCC in the reference build).
	/// </summary>
	private const string PenaltyBoxTest = "8B 54 24 2C 8B 44 24 24 52 50 E8 ?? ?? ?? ?? 0F BF 4E 14 F7 D9 83 C4 08 3B C1 75 32 55 E8 ?? ?? ?? ?? 6A 63";

	/// <summary>
	/// The card decision and the data the penalty yellow reads: the game's mode byte, the foul type, the advantage and "given" flags, the foul
	/// point and the box test. Null when a signature is not found exactly once, when a pointer is not in a data section or when the two
	/// writes of the advantage flag are not the same address.
	/// </summary>
	public static PenaltyYellowSites? LocatePenaltyYellow(byte[] exe)
	{
		var image = new PeImage(exe);
		int? Find(string pattern)
		{
			var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(pattern).FindAll(image, s)).ToList();
			return hits.Count == 1 ? hits[0] : null;
		}
		bool IsData(int address) => image.Sections.Any(s => !s.IsCode && address >= s.Va && (long)address + 4 <= (long)s.Va + s.VirtualSize);

		if (Find(PenaltyCard) is not { } card || Find(PenaltyFlags) is not { } flags || Find(PenaltyType) is not { } type || Find(PenaltyBoxTest) is not { } box) return null;
		int mode = image.ReadInt32(card + 2), x = image.ReadInt32(flags + 5), z = image.ReadInt32(flags + 37);
		int advantage = image.ReadInt32(flags + 55), given = image.ReadInt32(flags + 75), typeAddress = image.ReadInt32(type + 5);
		if (image.ReadInt32(flags + 68) != advantage) return null;
		if (!IsData(mode) || !IsData(x) || !IsData(z) || !IsData(advantage) || !IsData(given) || !IsData(typeAddress)) return null;
		return new PenaltyYellowSites(card, mode, typeAddress, advantage, given, x, z, box + 15 + image.ReadInt32(box + 11));
	}

	/// <summary>
	/// The competition match set-up's substitution limit: cmp al,2Eh ; mov byte [limit],6 ; jz +7 ; mov byte [limit],3 (0x6B789D in the reference build;
	/// an exhibition match takes its limit from the match settings menu instead).
	/// </summary>
	private const string SubstitutionLimit = "3C 2E C6 05 ?? ?? ?? ?? 06 74 07 C6 05 ?? ?? ?? ?? 03";

	/// <summary>The write of 3 substitutions in a competition match. Null when the signature is not found exactly once, when the two writes are not the same byte or when it is not in a data section.</summary>
	public static SubstitutionSites? LocateSubstitutions(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(SubstitutionLimit).FindAll(image, s)).ToList();
		if (hits.Count != 1) return null;
		int limit = image.ReadInt32(hits[0] + 4);
		if (image.ReadInt32(hits[0] + 13) != limit || !image.Sections.Any(s => !s.IsCode && limit >= s.Va && (long)limit + 1 <= (long)s.Va + s.VirtualSize)) return null;
		return new SubstitutionSites(hits[0] + 17);
	}

	/// <summary>
	/// The scaling of an energy loss in the energy drain (0x4B9305 in the reference build): jns +4 ; xor edi,edi ; jmp +10 ; cmp edi,10 ; jle +5 ;
	/// mov edi,10 ; lea ecx,[edi+0x64] ; imul ecx,ebx ; mov eax,0x51EB851F ; imul ecx ; sar edx,5 ; mov ecx,edx ; shr ecx,31 ; add ecx,edx ;
	/// mov [esp+0x14],ecx ; pop edi ; fild [esp+0x10] ; mov edx,[factor] ; fmul [edx] ; call round ; movzx ecx,[esi+0x12] ; movzx edx,[esi+0x11] ;
	/// shl ecx,5 ; add ecx,edx ; imul ecx,ecx,0x348 ; mov edx,[ecx+energy].
	/// </summary>
	private const string FastTiringCode = "79 04 33 FF EB 0A 83 FF 0A 7E 05 BF 0A 00 00 00 8D 4F 64 0F AF CB B8 1F 85 EB 51 F7 E9 C1 FA 05 8B CA C1 E9 1F 03 CA 89 4C 24 14 5F DB 44 24 10 8B 15 ?? ?? ?? ?? D8 0A E8 ?? ?? ?? ?? 0F B6 4E 12 0F B6 56 11 C1 E1 05 03 CA 69 C9 48 03 00 00 8B 91 ?? ?? ?? ??";

	/// <summary>The scaling of an energy loss and the player stats. Null when the signature is not found exactly once or when the stats are not in a data section.</summary>
	public static FastTiringSites? LocateFastTiring(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(FastTiringCode).FindAll(image, s)).ToList();
		if (hits.Count != 1) return null;
		int topSpeed = image.ReadInt32(hits[0] + 82) - FastTiringSites.EnergyOffset + FastTiringSites.TopSpeedOffset;
		if (!image.Sections.Any(s => !s.IsCode && topSpeed >= s.Va && (long)topSpeed + 1 <= (long)s.Va + s.VirtualSize)) return null;
		return new FastTiringSites(hits[0] + 16, hits[0] + 22, topSpeed);
	}

	/// <summary>mov eax,[esp+14h] ; mov edx,eax ; imul edx,eax ; push edx ; push ebp ; push edi ; push ebx ; push esi ; call direction ; push 0 ; push ebp ; push edi ; push eax ; push esi ; call kick: the ground pass code before its kick (0x5A6368 in the reference build, the call at 0x5A6376).</summary>
	private const string GroundPassLiftCode = "8B 44 24 14 8B D0 0F AF D0 52 55 57 53 56 E8 ?? ?? ?? ?? 6A 00 55 57 50 56 E8";

	/// <summary>The ground pass code's direction call before its kick. Null when the signature is not found exactly once or when the call does not lead into code.</summary>
	public static GroundPassLiftSites? LocateGroundPassLift(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(GroundPassLiftCode).FindAll(image, s)).ToList();
		if (hits.Count != 1) return null;
		int direction = image.Rel32Target(hits[0] + 14);
		if (!image.Sections.Any(s => s.IsCode && direction >= s.Va && direction < s.Va + s.VirtualSize)) return null;
		return new GroundPassLiftSites(hits[0] + 14, direction, hits[0] + 19);
	}

	/// <summary>movzx edx,byte [esi+0x13] ; fld [base target direction] ; fmul [1024] ; xor edx,1 ; push esi ; fsubr dword [edx*4+offside line] (the mode 0x20 routine, 0x617C3A in the reference build).</summary>
	private const string BoxRushOffsideLine = "0F B6 56 13 D9 05 ?? ?? ?? ?? D8 0D ?? ?? ?? ?? 83 F2 01 56 D8 2C 95 ?? ?? ?? ??";

	/// <summary>movzx eax,byte [ebp+0x12] ; movzx edx,byte [eax+attack level] ; movzx ecx,byte [ebp+0x13] ; mov eax,4 ; sub eax,edx (the defensive line's height by the team strategy, 0x5E1F4F in the reference build).</summary>
	private const string BoxRushAttackLevel = "0F B6 45 12 0F B6 90 ?? ?? ?? ?? 0F B6 4D 13 B8 04 00 00 00 2B C2";

	/// <summary>The start of the state-7 routine (0x54F8A0 in the reference build): sub esp,12 ; push ebx ; push ebp ; push esi ; mov esi,[esp+0x1C] ; push edi ; push esi ; xor edi,edi ; mov byte [esi+0x66],2 ; call ; add esp,4 ; test al,al ; jne +11 ; push 1 ; push esi ; call ; add esp,8 ; fld dword [esi+0x70].</summary>
	private const string BoxRushFrameEntry = "83 EC 0C 53 55 56 8B 74 24 1C 57 56 33 FF C6 46 66 02 E8 ?? ?? ?? ?? 83 C4 04 84 C0 75 0B 6A 01 56 E8 ?? ?? ?? ?? 83 C4 08 D9 46 70";

	/// <summary>push ecx ; push goals ; push [second object] ; push [third object]: the call that registers the match objects, whose first pushed address is the score (0x3A873A0 in the reference build).</summary>
	private const string CornerBoxScore = "8B 4C 24 1C 51 68 ?? ?? ?? ?? 68 ??";

	/// <summary>The minute of the match clock (0x481CC0 in the reference build), from mov eax,[frames left] ; test eax,eax ; je ; mov ecx,[frames of the period] ;
	/// sub ecx,eax ... fmul dword [clock rate] ; call ftol ; movzx ecx,byte [frame rate] ; imul ecx,3Ch ; xor edx,edx ; div ecx ; add al,[start minute].</summary>
	private const string CornerBoxClock = "A1 ?? ?? ?? ?? 85 C0 74 39 8B 0D ?? ?? ?? ?? 2B C8 85 C9 89 0C 24 DB 04 24 7D 06 D8 05 ?? ?? ?? ?? D8 0D ?? ?? ?? ?? E8 ?? ?? ?? ?? 0F B6 0D ?? ?? ?? ?? 6B C9 3C 33 D2 F7 F1 02 05 ?? ?? ?? ??";

	/// <summary>mov dl,[esi] ; push ebx ; xor bl,bl ; cmp dl,1 ; je keeper ; cmp dl,0Ch ; je keeper: the start of the function giving a player's input kind
	/// (0x471770 in the reference build), whose two tests send players 1 and 12 to the keeper's input by their id.</summary>
	private const string CornerBoxKeeperTest = "8A 16 53 32 DB 80 FA 01 0F 84 ?? ?? ?? ?? 80 FA 0C 0F 84 ?? ?? ?? ??";

	/// <summary>mov eax,[esp+8] ; mov al,[eax+last kicker] ; cmp al,0FFh ; jne +3 ; xor eax,eax (0x463E56 in the reference build).</summary>
	private const string CornerBoxLastKicker = "8B 44 24 08 8A 80 ?? ?? ?? ?? 3C FF 75 03 33 C0";

	/// <summary>The sites of the corner box. Null when one of them is not found exactly once, when the score, a value of the clock or a player byte is not in a
	/// data section, or when the two keeper tests do not jump to the same place.</summary>
	public static CornerBoxSites? LocateCornerBox(byte[] exe)
	{
		var rush = LocateBoxRush(exe);
		var spread = LocateSpread(exe);
		var stats = LocatePassStats(exe);
		var carrier = LocateCarrierTurn(exe);
		if (rush == null || spread == null || stats == null || carrier == null) return null;
		var image = new PeImage(exe);
		var scores = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(CornerBoxScore).FindAll(image, s)).ToList();
		if (scores.Count != 1) return null;
		int score = image.ReadInt32(scores[0] + 6);
		var clocks = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(CornerBoxClock).FindAll(image, s)).ToList();
		if (clocks.Count != 1) return null;
		int left = image.ReadInt32(clocks[0] + 1), rate = image.ReadInt32(clocks[0] + 35), frames = image.ReadInt32(clocks[0] + 47), start = image.ReadInt32(clocks[0] + 60);
		bool InData(int va, int size) => image.Sections.Any(s => !s.IsCode && va >= s.Va && (long)va + size <= (long)s.Va + s.VirtualSize);
		var tests = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(CornerBoxKeeperTest).FindAll(image, s)).ToList();
		var kickers = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(CornerBoxLastKicker).FindAll(image, s)).ToList();
		if (tests.Count != 1 || kickers.Count != 1) return null;
		int test = tests[0] + 5, keeperInput = image.Rel32Target(test + 4), last = image.ReadInt32(kickers[0] + 6);
		if (image.Rel32Target(test + 13) != keeperInput) return null;   // (je rel32: 6 bytes, read as a 5-byte jump one byte in)
		if (!InData(score, 4) || !InData(left, 4) || !InData(rate, 4) || !InData(frames, 1) || !InData(start, 1) || !InData(last, 1)) return null;
		return new CornerBoxSites(rush.FrameEntry, rush.RestartState, rush.Ball, spread.Players, stats.Stats, score, left, rate, frames, start,
			carrier.Carrier, last, test, keeperInput);
	}

	/// <summary>The end of the counter-run gate (0x6213E4 in the reference build), from cmp byte [player+0x1D4],3 to the marker's distance: the
	/// draw (cmp eax,edx ; jg), the offside line test (fcomp [2048] ; test ah,5 ; jp) and the ball's distance (cmp [player+0x110],0x1000000).</summary>
	private const string CounterRunsGate = "80 BE D4 01 00 00 03 0F 85 86 00 00 00 8A 86 D9 01 00 00 84 C0 74 7C 6A 64 E8 ?? ?? ?? ?? 0F B6 D3 83 C4 04 3B C2 7F 6B A1 ?? ?? ?? ?? D9 05 ?? ?? ?? ?? D8 48 10 D9 05 ?? ?? ?? ?? D8 8E E0 00 00 00 DE D9 DF E0 F6 C4 05 7B 48 0F B6 4E 13 D9 86 E0 00 00 00 83 F1 01 D8 24 8D ?? ?? ?? ?? D9 E1 D8 1D ?? ?? ?? ?? DF E0 F6 C4 05 7A 25 81 BE 10 01 00 00 00 00 00 01 73 19";

	/// <summary>The start of <see cref="CounterRunsGate"/>. Null when it is not found exactly once.</summary>
	public static int? LocateCounterRuns(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(CounterRunsGate).FindAll(image, s)).ToList();
		return hits.Count == 1 ? hits[0] : null;
	}

	/// <summary>The low-shot chooser's call of the reach check (0x46F644 in the reference build), from the loads of the player's speed and the
	/// start frame: the two calls of the ball step (contact time of an animation), then the check's nine arguments. The cave relies on this
	/// frame (start frame, speed, speed ratio, ball step).</summary>
	private const string InsideFootCheck = "8B 44 24 20 8B 4C 24 10 50 51 55 E8 ?? ?? ?? ?? 8B 54 24 1C 68 00 00 80 3F 52 8B D8 55 89 5C 24 4C E8 ?? ?? ?? ?? 89 44 24 44 DB 44 24 44 8B 4C 24 64 8B 54 24 28 6A 00 DA 74 24 50 D9 5C 24 48 8B 44 24 48 50 8B 44 24 44 51 56 53 52 50 55 57 E8 ?? ?? ?? ?? 83 C4 3C 85 C0 0F 85";

	/// <summary>The four calls of the chooser by the shot code (0x545F25, 0x548961, 0x548E50, 0x5495E3 in the reference build; its other callers
	/// are passes and crosses): the pattern and the call's offset in it.</summary>
	private static readonly (string Pattern, int Call)[] InsideFootShotCalls =
	[
		("51 52 55 50 53 56 E8 ?? ?? ?? ?? 83", 6),
		("24 10 52 55 50 57 53 56 E8 ?? ?? ?? ?? 83 C4 ?? ?? ?? ?? 0F 85 5C F4 FF", 8),
		("24 10 52 55 50 57 53 56 E8 ?? ?? ?? ?? 83 C4 ?? ?? ?? ?? 0F 84 11 FB FF", 8),
		("24 2C 52 55 50 57 53 56 E8 ?? ?? ?? ?? 83 C4 ??", 8),
	];

	/// <summary>Null when a site is not found exactly once, when the two step calls differ, when the four shot calls do not call the same
	/// function or when the check is not inside it.</summary>
	public static InsideFootSites? LocateInsideFootShots(byte[] exe)
	{
		var locator = new ExeLocator(new PeImage(exe));
		var image = locator._image;
		int Target(int call) => call + 5 + image.ReadInt32(call + 1);
		var hits = locator.Hits(InsideFootCheck);
		if (hits.Count != 1) return null;
		var returns = new List<int>();
		var choosers = new HashSet<int>();
		foreach (var (pattern, offset) in InsideFootShotCalls)
		{
			var found = locator.Hits(pattern);
			if (found.Count != 1) return null;
			choosers.Add(Target(found[0] + offset));
			returns.Add(found[0] + offset + 5);
		}
		int check = hits[0] + 80, step = Target(hits[0] + 11);
		return step == Target(hits[0] + 33) && choosers.Count == 1 && choosers.First() < check && check < choosers.First() + 0x800
			? new InsideFootSites(check, Target(check), step, returns)
			: null;
	}

	/// <summary>The sites of the box rush. Null when one of them is not found exactly once, or when the offside line or the strategy is not in a data section.</summary>
	public static BoxRushSites? LocateBoxRush(byte[] exe)
	{
		var pace = LocateOffBallPace(exe);
		if (pace == null) return null;
		var spread = LocateSpread(exe);
		if (spread == null) return null;
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(BoxRushOffsideLine).FindAll(image, s)).ToList();
		if (hits.Count != 1) return null;
		int line = image.ReadInt32(hits[0] + 23);
		if (!image.Sections.Any(s => !s.IsCode && line >= s.Va && (long)line + 8 <= (long)s.Va + s.VirtualSize)) return null;
		var levels = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(BoxRushAttackLevel).FindAll(image, s)).ToList();
		if (levels.Count != 1) return null;
		int level = image.ReadInt32(levels[0] + 7);
		if (!image.Sections.Any(s => !s.IsCode && level >= s.Va && (long)level + 2 <= (long)s.Va + s.VirtualSize)) return null;
		var frames = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(BoxRushFrameEntry).FindAll(image, s)).ToList();
		if (frames.Count != 1) return null;
		return new BoxRushSites(spread.Entry, pace.RestartState, pace.OtherSideHasBall, pace.Ball, line, level, frames[0]);
	}

	/// <summary>The stride's anim dispatch and its frame-10 gate (0x4DD1FC in the reference build): mov edx,[esi+4] ; movzx eax,word [edx+0x30] ; add eax,-0x3D ;
	/// cmp eax,9 ; ja ; movzx eax,byte [eax+index table] ; jmp [eax*4+jump table] ; fld dword [edx+0x38] ; fcomp [10.0] ; fnstsw ax ; test ah,0x41 ;
	/// jz +12 ; cmp word [esp+0x28],0x30 ; jbe exit.</summary>
	private const string StrideTurnGate = "8B 56 04 0F B7 42 30 83 C0 C3 83 F8 09 77 ?? 0F B6 80 ?? ?? ?? ?? FF 24 85 ?? ?? ?? ?? D9 42 38 D8 1D ?? ?? ?? ?? DF E0 F6 C4 41 74 0C 66 83 7C 24 28 30 0F 86";

	/// <summary>cmp word [esp+0x28],0x32 ; jae (the fallback path of the turns of 70 degrees and more, 0x4DFD85 in the reference build).</summary>
	private const string StrideTurnThreshold = "66 83 7C 24 28 32 0F 83";

	/// <summary>The index bytes of anims 0x3D-0x46 in the game: 0x3D, 0x3E and 0x41 through the gate, 0x45 and 0x46 no new stride, the others go on.</summary>
	internal static readonly byte[] StrideTurnIndexes = [0, 0, 2, 2, 0, 2, 2, 2, 1, 1];

	/// <summary>The sites of the stride turns. Null when a site is not found exactly once, or when the jump table, its index bytes or the jumps disagree with them.</summary>
	public static StrideTurnSites? LocateStrideTurns(byte[] exe)
	{
		var image = new PeImage(exe);
		var gates = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(StrideTurnGate).FindAll(image, s)).ToList();
		var thresholds = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(StrideTurnThreshold).FindAll(image, s)).ToList();
		if (gates.Count != 1 || thresholds.Count != 1) return null;
		int gate = gates[0] + 0x1D, indexes = image.ReadInt32(gates[0] + 0x12), table = image.ReadInt32(gates[0] + 0x19), ten = image.ReadInt32(gate + 5);
		int next = gate + 0x1C, exit = gate + 0x1C + image.ReadInt32(gate + 0x18);
		if (!image.Sections.Any(s => s.IsCode && indexes >= s.Va && (long)indexes + 10 <= (long)s.Va + s.VirtualSize)
			|| !image.Sections.Any(s => s.IsCode && table >= s.Va && (long)table + 12 <= (long)s.Va + s.VirtualSize)
			|| !image.Sections.Any(s => !s.IsCode && ten >= s.Va && (long)ten + 4 <= (long)s.Va + s.VirtualSize)) return null;
		if (!image.Matches(indexes, StrideTurnIndexes) || image.ReadInt32(table) != gate || image.ReadInt32(table + 4) != exit || image.ReadInt32(table + 8) != next) return null;
		return new StrideTurnSites(gate, ten, indexes, next, exit, thresholds[0] + 5);
	}

	/// <summary>The stat-to-chance function's body (0x483E10 in the reference build): mov eax,[esp+4] ; mov ecx,[esp+8] ; cmp eax,ecx ; ja +3 ;
	/// xor eax,eax ; ret ; sub eax,ecx ; imul eax,eax,100 ; push esi ; mov esi,100 ; sub esi,ecx ; xor edx,edx ; div esi ; pop esi ; ret.</summary>
	internal static readonly byte[] StatChanceBody = Convert.FromHexString("8B4424048B4C24083BC1770333C0C32BC16BC06456BE640000002BF133D2F7F65EC3");

	/// <summary>The balance calls of the code section and of the protected section, in the reference build.</summary>
	public const int BodyBalanceCalls = 106, BodyBalanceProtectedCalls = 3;

	/// <summary>
	/// The Body Balance calls. The function is the one the dribble noise calls (see <see cref="DribbleAccuracyReader"/>, its body checked), the
	/// balance +0x04 of the stats records it reads. A balance call: mov r,[r'+balance] (disp32) ; up to 6 bytes without a shift ; and r,0x7F ;
	/// push r within 3 bytes ; then the first E8 within 22 bytes of the read is a call to the function (in the code section), or a push
	/// function ; ret or a jmp function within 30 bytes (in the protected sections). Null unless exactly 106 and 3 are found.
	/// </summary>
	public static BodyBalanceSites? LocateBodyBalance(byte[] exe)
	{
		var image = new PeImage(exe);
		var readers = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(DribbleAccuracyReader).FindAll(image, s)).Take(2).ToList();
		if (readers.Count != 1) return null;
		int function = image.Rel32Target(readers[0] + 33);
		if (image.SectionOf(function) is not { IsCode: true } || !image.Matches(function, StatChanceBody)) return null;
		int balance = image.ReadInt32(readers[0] + 23) - TechniqueStat + 4;
		var target = BitConverter.GetBytes(balance);
		var bytes = image.Bytes;
		List<int> calls = [], pushes = [], jumps = [];
		foreach (var section in image.Sections.Where(s => s.IsCode))
		{
			bool main = section == image.Code;
			int start = section.RawOffset, end = section.RawOffset + Math.Min(section.RawSize, section.VirtualSize) - 40;
			int Va(int offset) => section.Va + offset - section.RawOffset;
			for (int read = start + 2; read < end; read++)
			{
				if (!bytes.AsSpan(read, 4).SequenceEqual(target) || bytes[read - 2] != 0x8B || bytes[read - 1] is < 0x80 or > 0xBF) continue;
				int reg = (bytes[read - 1] >> 3) & 7, after = read + 4, and = -1, push = -1;
				for (int i = after; i <= after + 6 && and < 0; i++)
					if (bytes[i] == 0x83 && bytes[i + 1] == 0xE0 + reg && bytes[i + 2] == 0x7F) and = i;
				if (and < 0 || bytes.AsSpan(after, and - after).Contains((byte)0xC1)) continue;
				for (int i = and + 3; i < and + 6 && push < 0; i++)
					if (bytes[i] == 0x50 + reg) push = i;
				if (push < 0) continue;
				if (main)
				{
					int call = Array.IndexOf(bytes, (byte)0xE8, push + 1, after + 22 - push - 1);
					if (call >= 0 && image.Rel32Target(Va(call)) == function) calls.Add(Va(call));
					continue;
				}
				for (int i = push + 1; i < after + 30; i++)
				{
					if (bytes[i] == 0x68 && BitConverter.ToInt32(bytes, i + 1) == function && bytes[i + 5] == 0xC3) { pushes.Add(Va(i + 1)); break; }
					if (bytes[i] == 0xE9 && image.Rel32Target(Va(i)) == function) { jumps.Add(Va(i)); break; }
				}
			}
		}
		if (calls.Count != BodyBalanceCalls || pushes.Count + jumps.Count != BodyBalanceProtectedCalls) return null;
		return new BodyBalanceSites(function, balance, [.. calls], [.. pushes], [.. jumps]);
	}

	/// <summary>buttons_to_action's start (0x4D9B20 in the reference build): push ecx ; push ebp ; push esi ; mov esi,[esp+0x10] ; mov ebp,[esi+0xB0] ;
	/// test ebp,0x100 ; jnz +0x10 ; mov al,[esi+0x10] ; test al,al ; jnz +0x0F ; cmp byte [restart],5.</summary>
	private const string CounterLongBallEntry = "51 55 56 8B 74 24 10 8B AE B0 00 00 00 F7 C5 00 01 00 00 75 10 8A 46 10 84 C0 75 0F 80 3D ?? ?? ?? ?? 05";

	/// <summary>The carrier test of buttons_to_action, at <c>Entry + 0x4C1</c>: mov al,[carrier] ; cmp [esi],al.</summary>
	private const string CounterLongBallCarrier = "A0 ?? ?? ?? ?? 38 06";

	/// <summary>The ball read of buttons_to_action, at <c>Entry + 0xFF</c>: movsx eax,word [esi+0x14] ; mov ecx,[ball].</summary>
	private const string CounterLongBallBall = "0F BF 46 14 8B 0D ?? ?? ?? ??";

	/// <summary>The same function's loop over the active strategies (0x4809C0 in the reference build): mov bl,[edi+0x12] ; movzx esi,bl ;
	/// mov al,[eax+esi*4+active strategies] ; test al,al ; jbe ; cmp al,6 ; jbe ; cmp al,8 ; jnz.</summary>
	private const string CounterLongBallActive = "8A 5F 12 0F B6 F3 8A 84 B0 ?? ?? ?? ?? 84 C0 0F 86 ?? ?? ?? ?? 3C 06 76 ?? 3C 08 0F 85";

	/// <summary>The sites of the counter-attack long ball. Null when a signature is not found exactly once, when the carrier test or the ball read
	/// is not where it is in buttons_to_action, when the player array is not found, or when an address read is not in a data section.</summary>
	/// <summary>The keeper's decision to go for the ball (0x553C90 in the reference build). Null when the signature is not found exactly once.</summary>
	public static KeeperExitSites? LocateKeeperExit(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(KeeperExitCode).FindAll(image, s)).ToList();
		if (hits.Count != 1) return null;
		return new KeeperExitSites([hits[0] + 0x27, hits[0] + 0x31, hits[0] + 0x53, hits[0] + 0x5D]);
	}

	/// <summary>
	/// The ball-phase switch of the keeper's decision: <c>dec eax ; jz ; sub eax,7 ; jz</c>, then in each branch <c>call reach_time</c>
	/// and the constant added to it (0x14 with the ball height term, 0x14 alone, 0x12 with it, 6). The four constants sit at +0x27, +0x31, +0x53, +0x5D.
	/// </summary>
	private const string KeeperExitCode = "48 74 31 83 E8 07 74 22 E8 ?? ?? ?? ?? 8B 15 ?? ?? ?? ?? 8B C8 8B 42 50 99 81 E2 FF ?? ?? ?? ?? C2 C1 F8 ?? ?? ?? ?? 14 EB 34 E8 ?? ?? ?? ?? 83 C0 14 EB 2A E8 ?? ?? ?? ?? 8B 15 ?? ?? ?? ?? 8B C8 8B 42 50 99 81 E2 FF ?? ?? ?? ?? C2 C1 F8 ?? ?? ?? ?? 12 EB 08 E8 ?? ?? ?? ?? 83 C0 06 50 E8";

	/// <summary>The trajectory prediction call of the kick function. Null when the signature is not found exactly once, when the call does not
	/// land in code, or when the ball pointer is not in a data section.</summary>
	public static HeaderRiseSites? LocateHeaderRise(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(HeaderRiseCall).FindAll(image, s)).ToList();
		if (hits.Count != 1) return null;
		int call = hits[0] + 7, predict = image.Rel32Target(call), ball = image.ReadInt32(hits[0] + 0xE);
		if (image.SectionOf(predict) is not { IsCode: true }) return null;
		if (!image.Sections.Any(s => !s.IsCode && ball >= s.Va && (long)ball + 4 <= (long)s.Va + s.VirtualSize)) return null;
		return new HeaderRiseSites(call, predict, ball);
	}

	/// <summary>
	/// The end of kick_ball for a ball in flight: <c>push 1 ; push ebx ; mov byte [ecx+0x62],1 ; call ball_trajectory_predict ;
	/// mov esi,[ball] ; fld [esi+0x1454]</c> (the landing point read from the flight block).
	/// </summary>
	private const string HeaderRiseCall = "6A 01 53 C6 41 62 01 E8 ?? ?? ?? ?? 8B 35 ?? ?? ?? ?? D9 86 54 14 00 00";

	public static CounterLongBallSites? LocateCounterLongBall(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string signature) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(signature).FindAll(image, s))];
		bool InData(int va, int size) => image.Sections.Any(s => !s.IsCode && va >= s.Va && (long)va + size <= (long)s.Va + s.VirtualSize);
		var entries = Find(CounterLongBallEntry);
		var actives = Find(CounterLongBallActive);
		var players = LocateSpread(exe)?.Players;
		if (entries.Count != 1 || actives.Count != 1 || players == null) return null;
		int entry = entries[0];
		if (!new Signature(CounterLongBallCarrier).IsAt(image, entry + 0x4C1) || !new Signature(CounterLongBallBall).IsAt(image, entry + 0xFF)) return null;
		int carrier = image.ReadInt32(entry + 0x4C2), ball = image.ReadInt32(entry + 0x105);
		int active = image.ReadInt32(actives[0] + 9);
		if (!InData(carrier, 1) || !InData(ball, 4) || !InData(active, 8)) return null;
		return new CounterLongBallSites(entry, carrier, ball, active, players.Value);
	}

	/// <summary>The "hit by the ball" reaction of ball_touch_player (0x476847 in the reference build): push 0x600 ; call random_below ; mov edx,[ball] ;
	/// mov ecx,[edx+0xFC] ; add eax,0x4C00 ; add esp,4 ; cmp ecx,eax ; jl ; cmp dword [esi+0x1C],0xC00 ; jle.</summary>
	private const string BallHitReaction = "68 00 06 00 00 E8 ?? ?? ?? ?? 8B 15 ?? ?? ?? ?? 8B 8A FC 00 00 00 05 00 4C 00 00 83 C4 04 3B C8 7C ?? 81 7E 1C 00 0C 00 00 7E";

	/// <summary>The animation tests after the reaction, at <c>Hook + 0x70</c>: cmp eax,0x10E ; jz after ; cmp eax,0x239 ; jz after.</summary>
	private const string BallHitAfter = "3D 0E 01 00 00 0F 84 ?? ?? ?? ?? 3D 39 02 00 00 0F 84";

	/// <summary>start_fall's start (0x4ED310): push ebx ; push ebp ; push esi ; mov esi,[esp+0x10] ; push edi ; xor edi,edi ; push esi ; xor ebx,ebx ;
	/// mov byte [esi+0x16],0x14 ; mov [esi+0x18],di ; call.</summary>
	private const string BallHitStartFall = "53 55 56 8B 74 24 10 57 33 FF 56 33 DB C6 46 16 14 66 89 7E 18 E8";

	/// <summary>injury_roll's start (0x47E6C0): sub esp,0x20 ; mov al,[pending] ; push ebp ; mov ebp,[esp+0x28] ; push esi ; push edi ; xor edi,edi ;
	/// xor esi,esi ; test al,al.</summary>
	private const string BallHitInjuryRoll = "83 EC 20 A0 ?? ?? ?? ?? 55 8B 6C 24 28 56 57 33 FF 33 F6 84 C0";

	/// <summary>The injury's follow-up (0x47E320): push ebx ; push ebp ; push esi ; push edi ; mov edi,eax ; movzx esi,byte [edi+0x12] ;
	/// movzx eax,byte [edi+0x11] ; shl esi,5 ; add esi,eax ; imul esi,esi,0x348 ; push 1 ; add esi,stats + 0x90.</summary>
	private const string BallHitInjuryNext = "53 55 56 57 8B F8 0F B6 77 12 0F B6 47 11 C1 E6 05 03 F0 69 F6 48 03 00 00 6A 01 81 C6";

	/// <summary>The sites of the ball in the face or in the groin. Null when a signature is not found exactly once, when the two jumps after the
	/// reaction disagree, when injury_roll's reads of the pending byte and of the contact record are not where they are in the reference build,
	/// or when an address read is not in a data section.</summary>
	public static BallHitSites? LocateBallHit(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string signature) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(signature).FindAll(image, s))];
		bool InData(int va, int size) => image.Sections.Any(s => !s.IsCode && va >= s.Va && (long)va + size <= (long)s.Va + s.VirtualSize);
		var reactions = Find(BallHitReaction);
		var falls = Find(BallHitStartFall);
		var rolls = Find(BallHitInjuryRoll);
		var nexts = Find(BallHitInjuryNext);
		if (reactions.Count != 1 || falls.Count != 1 || rolls.Count != 1 || nexts.Count != 1) return null;
		int hook = reactions[0] + 0x22, roll = rolls[0];
		if (!new Signature(BallHitAfter).IsAt(image, hook + 0x70)) return null;
		int after = image.Rel32Target(hook + 0x76);
		if (after != image.Rel32Target(hook + 0x81)) return null;
		int pending = image.ReadInt32(roll + 4);
		// injury_roll clears the pending byte (mov byte [pending],0), compares the contact ids (cmp [id 0],al ; cmp [id 1],al) and tests the force word
		// of the contact (cmp word [edx*2+force],0)
		if (!new Signature("C6 05 ?? ?? ?? ?? 00").IsAt(image, roll + 0x27) || image.ReadInt32(roll + 0x29) != pending
			|| !new Signature("38 05").IsAt(image, roll + 0xBA) || !new Signature("38 05").IsAt(image, roll + 0xC8)
			|| !new Signature("66 83 3C 55 ?? ?? ?? ?? 00").IsAt(image, roll + 0x315)) return null;
		int contactId = image.ReadInt32(roll + 0xBC), contactForce = image.ReadInt32(roll + 0x319);
		if (image.ReadInt32(roll + 0xCA) != contactId + 1) return null;
		int ball = image.ReadInt32(reactions[0] + 0xC), knocks = image.ReadInt32(nexts[0] + 0x1D) - 0x10;
		if (!InData(ball, 4) || !InData(pending, 4) || !InData(contactId, 2) || !InData(contactForce, 4) || !InData(knocks, 0x348 * 64)) return null;
		return new BallHitSites(hook, ball, after, falls[0], roll, nexts[0], pending, contactId, contactForce, knocks, image.Rel32Target(reactions[0] + 5));
	}

	/// <summary>The handball check's entry (0x52FCC0 in the reference build): sub esp,8 ; jmp (the protection) ; then, where the protection comes back,
	/// call ; cdq ; sub eax,edx ; sar eax,1 ; mov [esp+8],eax ; mov al,[byte] ; add esp,4 ; test al,al.</summary>
	private const string HandballCheck = "83 EC 08 E9 ?? ?? ?? ?? E8 ?? ?? ?? ?? 99 2B C2 D1 F8 89 44 24 08 A0 ?? ?? ?? ?? 83 C4 04 84 C0";

	/// <summary>The check's read of the touch bone, at <c>Check + 0x115</c>: movzx eax,byte [bone] ; add eax,-0xE ; cmp eax,4 ; ja.</summary>
	private const string HandballBone = "0F B6 05 ?? ?? ?? ?? 83 C0 F2 83 F8 04 77";

	/// <summary>The check's two calls of in_penalty_box, at <c>Check + 0x50</c> and <c>Check + 0x7C</c>: push esi ; call.</summary>
	private const string HandballInBox = "56 E8";

	/// <summary>The check's call of the handball foul, at <c>Check + 0x16A</c>: mov eax,esi ; call.</summary>
	private const string HandballFoulCall = "8B C6 E8";

	/// <summary>handball_foul's start: sub esp,0x24 ; push ebp ; push esi ; push edi ; mov edi,eax ; movzx eax,byte [edi+0x13].</summary>
	private const string HandballFoul = "83 EC 24 55 56 57 8B F8 0F B6 47 13";

	/// <summary>In handball_foul, at <c>Foul + 0xBB</c>: test eax,eax ; jz ; mov dl,[edi+0x12] (the random draw that starts the bias).</summary>
	private const string HandballBias = "85 C0 74 ?? 8A 57 12";

	/// <summary>In handball_foul, at <c>Foul + 0x110</c>: cmp cx,0x14 ; jge (a score of 20 or more skips the box cut).</summary>
	private const string HandballHigh = "66 83 F9 14 7D";

	/// <summary>Where that jge lands: cmp byte [mode],5.</summary>
	private const string HandballScored = "80 3D ?? ?? ?? ?? 05";

	/// <summary>The per-frame update of frames_since_ball_event: fld [counter] ; pop edi ; fcomp [500.0] ; pop esi ; pop ebp ; pop ebx ;
	/// fnstsw ax ; test ah,0x41 ; jp ; fld [counter] ; fadd [1.0] ; fstp [counter].</summary>
	private const string HandballLenientFrame = "D9 05 ?? ?? ?? ?? 5F D8 1D ?? ?? ?? ?? 5E 5D 5B DF E0 F6 C4 41 7A ?? D9 05 ?? ?? ?? ?? D8 05 ?? ?? ?? ?? D9 1D";

	/// <summary>The game's frame-step helper (0x4E9200 in the reference build): mov eax,[slot] ; cmp dword [eax],1.0 ; jz ; fild [esp+4] ;
	/// fmul [eax] ; jmp.</summary>
	private const string HandballLenientStep = "A1 ?? ?? ?? ?? 81 38 00 00 80 3F 74 ?? DB 44 24 04 D8 08 E9";

	/// <summary>The sites of the lenient handball. Null when the per-frame update is not found exactly once, when its three uses of the counter
	/// disagree, when the frame-step helper is not found exactly once, when the counter or the step's slot is not in a data section, or when the
	/// state's padding is not zero.</summary>
	public static HandballLenientSites? LocateHandballLenient(byte[] exe)
	{
		var image = new PeImage(exe);
		var rdata = image.Named(".rdata");
		var frames = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(HandballLenientFrame).FindAll(image, s)).ToList();
		var steps = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(HandballLenientStep).FindAll(image, s)).ToList();
		if (frames.Count != 1 || steps.Count != 1 || rdata == null) return null;
		int step = image.ReadInt32(steps[0] + 1);
		int frame = frames[0], counter = image.ReadInt32(frame + 2);
		if (image.ReadInt32(frame + 0x19) != counter || image.ReadInt32(frame + 0x25) != counter) return null;
		bool InData(int va) => image.Sections.Any(s => !s.IsCode && va >= s.Va && (long)va + 4 <= (long)s.Va + s.VirtualSize);
		if (!InData(counter) || !InData(step)) return null;
		int state = rdata.End - 0x144;   // below the stick skills' state (End - 0x140)
		if (!image.Matches(state, new byte[HandballLenient.StateSize])) return null;
		return new HandballLenientSites(frame, counter, step, state);
	}

	private const string PassAimRefresh = "A1 ?? ?? ?? ?? 85 C0 74 7A 8A 46 24";                // mov eax,[inputs] ; test ; jz ; mov al,[esi+0x24]
	private const string PassAimStickCall = "5D 83 C4 24 C3 57 E8 ?? ?? ?? ?? 8A";                // ... push edi ; call stick_direction
	private const string PassAimHandler = "CC CC CC CC CC CC CC CC 51 53 55 56 8B 74 24 ?? ?? ?? ?? 56";   // the handler's prologue
	private const int PassAimRefreshOffset = 0x2B;                                                 // the refresh site, from its function's start

	/// <summary>The sites of the pass direction lock. Null when one is not found exactly once or a derived address is not where expected.</summary>
	public static PassAimLockSites? LocatePassAimLock(byte[] exe)
	{
		var image = new PeImage(exe);
		var rdata = image.Named(".rdata");
		List<int> Find(string signature) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(signature).FindAll(image, s))];
		var refreshes = Find(PassAimRefresh);
		var calls = Find(PassAimStickCall);
		var handlers = Find(PassAimHandler);
		if (refreshes.Count != 1 || calls.Count != 1 || handlers.Count != 1 || rdata == null) return null;
		int refresh = refreshes[0], call = calls[0] + 6, handler = handlers[0] + 8;
		int function = refresh - PassAimRefreshOffset, inputs = image.ReadInt32(refresh + 1), stick = image.Rel32Target(call);
		if (!image.Matches(function, [0x83, 0xEC, 0x3C])) return null;                              // sub esp,0x3C
		if (!image.Matches(handler + 5, [0x74, 0x24, 0x14])) return null;                           // mov esi,[esp+0x14]
		if (image.SectionOf(stick) is not { IsCode: true }) return null;
		if (!image.Sections.Any(s => !s.IsCode && inputs >= s.Va && (long)inputs + 4 <= (long)s.Va + s.VirtualSize)) return null;
		int state = rdata.End - 0x2C0;   // below the cramps (End - 0x280)
		if (!image.Matches(state, new byte[PassAimLock.StateSize])) return null;
		return new PassAimLockSites(refresh, function, inputs, call, stick, handler, state);
	}

	/// <summary>The sites of the controller vibration. Null when the per-frame update or the ball's reaction is not found exactly once, when the
	/// three uses of the counter disagree, when the counter or the ball's slot is not in a data section, when one of the three KERNEL32 imports
	/// is missing, or when the state's padding is not zero.</summary>
	public static VibrationSites? LocateVibration(byte[] exe)
	{
		var image = new PeImage(exe);
		var rdata = image.Named(".rdata");
		List<int> Find(string signature) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(signature).FindAll(image, s))];
		var frames = Find(HandballLenientFrame);
		var reactions = Find(BallHitReaction);
		if (frames.Count != 1 || reactions.Count != 1 || rdata == null) return null;
		int frame = frames[0], counter = image.ReadInt32(frame + 2), ball = image.ReadInt32(reactions[0] + 0xC);
		if (image.ReadInt32(frame + 0x19) != counter || image.ReadInt32(frame + 0x25) != counter) return null;
		bool InData(int va) => image.Sections.Any(s => !s.IsCode && va >= s.Va && (long)va + 4 <= (long)s.Va + s.VirtualSize);
		if (!InData(counter) || !InData(ball)) return null;
		int tick = image.ImportSlot("KERNEL32.dll", "GetTickCount");
		int load = image.ImportSlot("KERNEL32.dll", "LoadLibraryA");
		int proc = image.ImportSlot("KERNEL32.dll", "GetProcAddress");
		if (tick == 0 || load == 0 || proc == 0) return null;
		int state = rdata.End - 0x144 - Vibration.StateSize;   // below the lenient handball's state (End - 0x144)
		if (!image.Matches(state, new byte[Vibration.StateSize])) return null;
		return new VibrationSites(frame, counter, ball, state, tick, load, proc);
	}

	/// <summary>The sites of the handball. Null when the check, its reads and calls, the foul function or the restart state are not where they are
	/// in the reference build, when the two calls of in_penalty_box disagree, or when a byte read is not in a data section.</summary>
	public static HandballSites? LocateHandball(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string signature) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(signature).FindAll(image, s))];
		bool InData(int va, int size) => image.Sections.Any(s => !s.IsCode && va >= s.Va && (long)va + size <= (long)s.Va + s.VirtualSize);
		var checks = Find(HandballCheck);
		var restarts = Find(PassGaugeRestartSignature);
		if (checks.Count != 1 || restarts.Count != 1) return null;
		int check = checks[0];
		if (!new Signature(HandballBone).IsAt(image, check + 0x115) || !new Signature(HandballInBox).IsAt(image, check + 0x50)
			|| !new Signature(HandballInBox).IsAt(image, check + 0x7C) || !new Signature(HandballFoulCall).IsAt(image, check + 0x16A)) return null;
		int inBox = image.Rel32Target(check + 0x51);
		if (inBox != image.Rel32Target(check + 0x7D)) return null;
		int foul = image.Rel32Target(check + 0x16C);
		if (!new Signature(HandballFoul).IsAt(image, foul) || !new Signature(HandballBias).IsAt(image, foul + 0xBB)
			|| !new Signature(HandballHigh).IsAt(image, foul + 0x110)) return null;
		int scored = foul + 0x116 + (sbyte)image.Read(foul + 0x115, 1)[0];
		if (!new Signature(HandballScored).IsAt(image, scored)) return null;
		int bone = image.ReadInt32(check + 0x118), restart = image.ReadInt32(restarts[0] + 3);
		if (!InData(bone, 1) || !InData(restart, 1)) return null;
		return new HandballSites(check, bone, restart, inBox, foul, foul + 0xBB, scored);
	}

	/// <summary>The distance test of pick_extra_chasers (0x4CA707 in the reference build): cmp dl,[eax+second chosen] ; jz ; mov ebp,[edi+0x110] ;
	/// cmp ebp,0x40000 ; jnc.</summary>
	private const string PressingStrategyThreshold = "3A 90 ?? ?? ?? ?? 74 ?? 8B AF 10 01 00 00 81 FD 00 00 04 00 73";

	/// <summary>The sites of the pressing strategy. Null when a signature is not found exactly once or when the active strategies are not in a data section.</summary>
	public static PressingStrategySites? LocatePressingStrategy(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string signature) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(signature).FindAll(image, s))];
		bool InData(int va, int size) => image.Sections.Any(s => !s.IsCode && va >= s.Va && (long)va + size <= (long)s.Va + s.VirtualSize);
		var thresholds = Find(PressingStrategyThreshold);
		var actives = Find(CounterLongBallActive);
		if (thresholds.Count != 1 || actives.Count != 1) return null;
		int threshold = thresholds[0] + 14;
		int skip = threshold + 8 + (sbyte)image.Bytes[image.Offset(threshold + 7)];
		int active = image.ReadInt32(actives[0] + 9);
		if (!InData(active, 8)) return null;
		return new PressingStrategySites(threshold, skip, active);
	}

	/// <summary>The target speed of the pressing state (0x523F70 in the reference build): test of the held buttons (+0x50) ; jnz ; mov eax,0x1900 ; jmp ;
	/// then mov ecx,[the ball's global].</summary>
	private const string PressSpeedTarget = "84 C0 75 0E 8A 46 50 84 C0 75 07 B8 00 19 00 00 EB ?? 8B 0D ?? ?? ?? ??";

	/// <summary>The call of the kick function made for a header pass (0x62A1D5 in the reference build): <c>push ebp ; push esi ; mov [edx+0x6A],ax ; call kick_ball ; mov eax,[esp+0x3C]</c>.</summary>
	private const string HeaderPassCall = "55 56 66 89 42 6A E8 ?? ?? ?? ?? 8B";

	/// <summary>The call of a header pass. Null when the signature is not found exactly once or when the call does not land in code.</summary>
	public static HeaderPassSites? LocateHeaderPass(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(HeaderPassCall).FindAll(image, s)).ToList();
		if (hits.Count != 1) return null;
		int call = hits[0] + 6, kick = image.Rel32Target(call);
		return image.SectionOf(kick) is { IsCode: true } ? new HeaderPassSites(call, kick) : null;
	}

	/// <summary>The site of the pressing speed. Null when the signature is not found exactly once or when the jump does not go forward.</summary>
	public static PressSpeedSites? LocatePressSpeed(byte[] exe)
	{
		var image = new PeImage(exe);
		var found = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(PressSpeedTarget).FindAll(image, s)).ToList();
		if (found.Count != 1) return null;
		int hook = found[0] + 11;
		int jump = (sbyte)image.Bytes[image.Offset(hook + 6)];
		return jump > 0 ? new PressSpeedSites(hook, hook + 7 + jump) : null;
	}

	/// <summary>The sites of the step-overs and roulettes on the right stick. Null when the ball push, the carrier byte, the player array or the
	/// human team scores are not found, or when the state's padding is not zero.</summary>
	public static StickSkillsSites? LocateStickSkills(byte[] exe)
	{
		var push = LocateBallPush(exe);
		var carrier = LocateCarrierTurn(exe);
		var spread = LocateSpread(exe);
		var shot = Locate(exe).Shot;
		var image = new PeImage(exe);
		var rdata = image.Named(".rdata");
		if (push == null || carrier == null || spread == null || shot == null || rdata == null) return null;
		int state = rdata.End - 0x140;   // below the display's flags (End - 0x108 and - 0x107)
		if (!image.Matches(state, new byte[StickSkills.StateSize])) return null;
		return new StickSkillsSites(push, carrier.Carrier, spread.Players, shot.HumanScores, state);
	}

	public static StrideWindowSites? LocateStrideWindow(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(StrideWindowCode).FindAll(image, s)).ToList();
		return hits.Count == 1 ? new StrideWindowSites(hits[0] + 21, hits[0] + 30) : null;
	}

	/// <summary>mov ecx,[esi+4] ; xor edx,edx ; mov dx,[ecx+0x30] ; mov dword [esp+0x18],0x400 (unique; 0x4D34F5 in the reference build).</summary>
	private const string OffBallPaceAnimation = "8B 4E 04 33 D2 66 8B 51 30 C7 44 24 18 00 04 00 00";

	/// <summary>jmp [pointer] ; the remains of the original function (imul ecx,[esp+0xC] ; mov eax,0x88888889 ; imul ecx ; push ebx ; mov ebx,[esp+0xC]).</summary>
	private const string OffBallPaceMover = "FF 25 ?? ?? ?? ?? 62 0F AF 4C 24 0C B8 89 88 88 88 F7 E9 53 8B 5C 24 0C";

	/// <summary>movzx eax,byte [restart state] ; sub eax,2 ; jz ... ; sub eax,5 ; jz ... (start of the positioning dispatcher's switch on it).</summary>
	private const string OffBallPaceRestart = "0F B6 05 ?? ?? ?? ?? 83 E8 02 74 ?? 83 E8 05 74 ??";

	/// <summary>movzx eax,byte [esi+0x12] ; cmp byte [eax+other side has the ball],1 ; push edi ; jnz ... ; movzx ecx,byte [esi+0x13] ; mov dl,[esi] (start of the mode 8 routine, 0x619C85).</summary>
	private const string OffBallPacePossession = "0F B6 46 12 80 B8 ?? ?? ?? ?? 01 57 75 ?? 0F B6 4E 13 8A 16";

	/// <summary>mov eax,[ball] ; fld [direction] ; fmul dword [eax+0x10] ; fld [direction] ; fmul dword [esi+0xE0] ; fcompp ; fnstsw ax ; test ah,0x41 ; jz ... ; mov byte [esi+0x1DE],2 (end of the forward run routine, 0x61A644).</summary>
	private const string OffBallPaceBall = "A1 ?? ?? ?? ?? D9 05 ?? ?? ?? ?? D8 48 10 D9 05 ?? ?? ?? ?? D8 8E E0 00 00 00 DE D9 DF E0 F6 C4 41 74 ?? C6 86 DE 01 00 00 02";

	/// <summary>mov ax,[esp+8] ; push esi ; mov esi,[esp+8] ; cmp [esi+0x30],ax ; push edi ; jz +4 ; mov byte [esi+0x50],1 ; mov ecx,[frame step] ; mov edx,[ecx] (the start of anim_start, 0x65D7D0).</summary>
	private const string OffBallPaceAnimStart = "66 8B 44 24 08 56 8B 74 24 08 66 39 46 30 57 74 04 C6 46 50 01 8B 0D ?? ?? ?? ?? 8B 11";

	public static OffBallPaceSites? LocateOffBallPace(byte[] exe)
	{
		var locator = new ExeLocator(new PeImage(exe));
		var animation = locator.Hits(OffBallPaceAnimation);
		var mover = locator.Hits(OffBallPaceMover);
		var restart = locator.Hits(OffBallPaceRestart);
		var possession = locator.Hits(OffBallPacePossession);
		var ball = locator.Hits(OffBallPaceBall);
		var animStart = locator.Hits(OffBallPaceAnimStart);
		var spread = LocateSpread(exe);
		return animation.Count == 1 && mover.Count == 1 && restart.Count == 1 && possession.Count == 1 && ball.Count == 1 && animStart.Count == 1 && spread != null
			? new OffBallPaceSites(animation[0], mover[0], locator._image.ReadInt32(mover[0] + 2), spread.Players, locator._image.ReadInt32(restart[0] + 3),
				locator._image.ReadInt32(possession[0] + 6), locator._image.ReadInt32(ball[0] + 1), animStart[0])
			: null;
	}

	/// <summary>movzx ecx,byte [esi] ; movzx edx,byte [esi-1] ; shl ecx,5 ; add ecx,edx ; imul ecx,ecx,0x348 ; mov ebx,[ecx+gauges] ;
	/// lea ecx,[ecx+gauges] ; add ebx,eax ; mov [ecx],ebx ; movzx ecx,byte [max] ; imul ecx,ecx,1000 (the sprint gauge update, 0x4CD6A4).</summary>
	private const string BreathMeter = "0F B6 0E 0F B6 56 FF C1 E1 05 03 CA 69 C9 48 03 00 00 8B 99 ?? ?? ?? ?? 8D 89 ?? ?? ?? ?? 03 D8 89 19 0F B6 0D ?? ?? ?? ?? 69 C9 E8 03 00 00";

	/// <summary>call ... ; test eax,eax ; jz ... ; call ... ; mov esi,eax ; call ... ; fstp [esp+0xC] ; call ... ; test esi,esi ; jz ... ;
	/// movzx edx,byte [half] (the HUD update, 0x782C35).</summary>
	private const string BreathHud = "E8 ?? ?? ?? ?? 85 C0 74 3C E8 ?? ?? ?? ?? 8B F0 E8 ?? ?? ?? ?? D9 5C 24 0C E8 ?? ?? ?? ?? 85 F6 74 19 0F B6 15 ?? ?? ?? ??";

	/// <summary>fld [bar width] ; fmul st,st1 ; call ... ; fcomp [low] ; ... ; mov dword [esp+0xC],0x2C ; mov dword [esp+0x10],0x3B ;
	/// mov eax,[esp+ecx*4+0xC] ; mov esi,[eax*4+table] (the energy bar update, 0x78D5DF).</summary>
	private const string BreathEnergy = "D9 05 ?? ?? ?? ?? D8 C9 E8 ?? ?? ?? ?? D8 1D ?? ?? ?? ?? 8B D0 DF E0 F6 C4 41 7A 04 B3 01 EB 02 32 DB 8B 0D ?? ?? ?? ?? 8B C1 6B C0 54 3B 90 ?? ?? ?? ?? 74 3E 80 B8 ?? ?? ?? ?? 01 75 35 80 B8 ?? ?? ?? ?? 01 75 2C 89 90 ?? ?? ?? ?? 88 98 ?? ?? ?? ?? C7 44 24 0C 2C 00 00 00 C7 44 24 10 3B 00 00 00 8B 44 8C 0C 8B 34 85 ?? ?? ?? ??";

	/// <summary>The energy bar draw (0x78C4A0): picks the bar's texture strip, call set strip (+0x42), mov edx,[ecx+panels] (+0x52),
	/// call rect of (panel, out, 0, 2) (+0x60), call set rect (+0x85) with the width and a height of 2.0.</summary>
	private const string BreathDraw = "A1 ?? ?? ?? ?? 6B C0 54 8A 88 ?? ?? ?? ?? 83 EC 18 80 F9 01 75 15 8B 0D ?? ?? ?? ?? 8B 15 ?? ?? ?? ?? 89 0C 24 89 54 24 04 EB 12 A1 ?? ?? ?? ?? 8B 0D ?? ?? ?? ?? 89 04 24 89 4C 24 04 8D 14 24 52 56 E8 ?? ?? ?? ?? 8B 0D ?? ?? ?? ?? 6B C9 54 8B 91 ?? ?? ?? ?? 6A 02 6A 00 8D 44 24 18 50 52 E8 ?? ?? ?? ?? A1 ?? ?? ?? ?? 6B C0 54 8D 4C 24 20 51 DB 80 ?? ?? ?? ?? 56 C7 44 24 34 00 00 00 40 D9 5C 24 30 E8 ?? ?? ?? ?? 83 C4 38 C3";

	/// <summary>push esi ; mov esi,[esp+8] ; cmp esi,0x7F ; jae ... ; mov eax,[esi*4+table] ; mov ecx,[list] ; push eax ; push ecx ; call free ;
	/// add esp,8 ; mov dword [esi*4+table],0 ; pop esi ; ret (the HUD sprite free, 0x7797B0; a twin right after it, 0x7797E0, frees the same
	/// table's sprites from another list: the first is the one validated in game).</summary>
	private const string BreathFree = "56 8B 74 24 08 83 FE 7F 73 22 8B 04 B5 ?? ?? ?? ?? 8B 0D ?? ?? ?? ?? 50 51 E8 ?? ?? ?? ?? 83 C4 08 C7 04 B5 ?? ?? ?? ?? 00 00 00 00 5E C3";

	/// <summary>The HUD sprite creation (0x779520): call create in list (+0x14), call set position (+0x50), call set rect (+0x7B), call set texture (+0x86).</summary>
	private const string BreathCreate = "83 EC 20 83 FF 7F 72 06 33 C0 83 C4 20 C3 8B 44 24 34 56 50 E8 ?? ?? ?? ?? 8B F0 6A 01 56 89 34 BD ?? ?? ?? ?? E8 ?? ?? ?? ?? 8B 4C 24 34 8B 54 24 38 8D 44 24 10 50 56 89 4C 24 18 89 54 24 1C C7 44 24 20 00 00 00 00 C7 44 24 24 00 00 00 00 E8 ?? ?? ?? ?? 8B 4C 24 44 8B 54 24 48 8D 44 24 28 50 56 C7 44 24 30 00 00 00 00 C7 44 24 34 00 00 00 00 89 4C 24 38 89 54 24 3C E8 ?? ?? ?? ?? 8B 4C 24 58 51 56 E8 ?? ?? ?? ?? 83 C4 24 8B C6 5E 83 C4 20 C3";

	/// <summary>The end of the coloured HUD sprite creation (0x779774): the four colour bytes put together, then call set colour (+0x26).</summary>
	private const string BreathColour = "8A 4C 24 60 8A 44 24 5C 8A 54 24 64 88 4C 24 49 8D 4C 24 48 88 44 24 48 8A 44 24 68 51 56 88 54 24 52 88 44 24 53 E8 ?? ?? ?? ?? 83 C4 24 5E 5F 83 C4 20 C3";

	/// <summary>sub esp,0x10 ; push esi ; mov esi,[esp+0x18] ; cmp esi,0x7F ; jae ... ; mov ecx,[esi*4+table] ; lea eax,[esp+4] ; push eax ; push ecx ;
	/// call get position (+0x1A) (a HUD sprite move, 0x77A4F0).</summary>
	private const string BreathPosition = "83 EC 10 56 8B 74 24 18 83 FE 7F 73 37 8B 0C B5 ?? ?? ?? ?? 8D 44 24 04 50 51 E8 ?? ?? ?? ??";

	/// <summary>The breath's sites. Null when a site is not found exactly once, when two reads of the same address disagree (the gauges, the sprite table,
	/// the set rect function), or when the state is not zero padding.</summary>
	public static BreathSites? LocateBreath(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string pattern) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(pattern).FindAll(image, s))];
		var meter = Find(BreathMeter);
		var hud = Find(BreathHud);
		var energy = Find(BreathEnergy);
		var draw = Find(BreathDraw);
		var free = Find(BreathFree);
		var create = Find(BreathCreate);
		var colour = Find(BreathColour);
		var position = Find(BreathPosition);
		var dispatch = LocateShotGauge(exe);
		var pace = LocateOffBallPace(exe);
		var rdata = image.Named(".rdata");
		if (meter.Count != 1 || hud.Count != 1 || energy.Count != 1 || draw.Count != 1 || create.Count != 1 || colour.Count != 1 || position.Count != 1
			|| dispatch == null || pace == null || rdata == null)
			return null;
		int gauges = image.ReadInt32(meter[0] + 20);
		int table = image.ReadInt32(energy[0] + BreathEnergy.Split(' ').Length - 4);
		var frees = free.Where(at => image.ReadInt32(at + 13) == table).ToList();
		int setRect = image.Rel32Target(draw[0] + 0x85);
		if (image.ReadInt32(meter[0] + 26) != gauges || frees.Count == 0 || image.Rel32Target(create[0] + 0x7B) != setRect) return null;
		int state = rdata.End - 0x200;   // below the lenient handball (End - 0x144) and the vibration (End - 0x158, branch feat/vibration-woodwork)
		if (!image.Matches(state, new byte[Breath.StateSize])) return null;
		return new BreathSites(meter[0], gauges - 0x78, image.ReadInt32(meter[0] + 37), dispatch, pace, hud[0], image.Rel32Target(hud[0]), image.ReadInt32(hud[0] + 37),
			table, image.ReadInt32(draw[0] + 0x52), image.ReadInt32(energy[0] + 2), image.Rel32Target(draw[0] + 0x60), image.Rel32Target(create[0] + 0x14),
			image.Rel32Target(frees.Min() + 25), frees.Min(), image.Rel32Target(create[0] + 0x86), image.Rel32Target(colour[0] + 0x26), image.Rel32Target(draw[0] + 0x42),
			image.Rel32Target(position[0] + 0x1A), image.Rel32Target(create[0] + 0x50), setRect, state);
	}

	/// <summary>In the sprint gauge update (0x4CD6F1 in the reference build): movzx edx,byte [esi] ; movzx edi,byte [esi-1] ; shl edx,5 ; add edx,edi ;
	/// imul edx,edx,0x348 ; mov edi,[edx+gauges] ; test edi,edi ; lea edx,[edx+gauges] ; jge +6 ; mov dword [edx],0 ; test eax,eax.</summary>
	private const string CrampsGauge = "0F B6 16 0F B6 7E FF C1 E2 05 03 D7 69 D2 48 03 00 00 8B BA ?? ?? ?? ?? 85 FF 8D 92 ?? ?? ?? ?? 7D 06 C7 02 00 00 00 00 85 C0";

	/// <summary>The sites of the cramps. Null without the breath's or the ball hit's sites, when the gauge block is not found exactly once, when its
	/// two gauge addresses are not the breath's, or when the state is not zero.</summary>
	public static CrampsSites? LocateCramps(byte[] exe)
	{
		var image = new PeImage(exe);
		var breath = LocateBreath(exe);
		var ballHit = LocateBallHit(exe);
		var rdata = image.Named(".rdata");
		if (breath == null || ballHit == null || rdata == null) return null;
		var gauge = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(CrampsGauge).FindAll(image, s)).ToList();
		if (gauge.Count != 1) return null;
		int gauges = breath.Stats + 0x78;
		if (image.ReadInt32(gauge[0] + 0x14) != gauges || image.ReadInt32(gauge[0] + 0x1C) != gauges) return null;
		int state = rdata.End - 0x280;   // below the breath (End - 0x200)
		if (!image.Matches(state, new byte[Cramps.StateSize])) return null;
		return new CrampsSites(gauge[0] + 0x22, gauge[0] + 0x12, breath, ballHit.StartFall, ballHit.Pending, image.Rel32Target(ballHit.Hook - 0x22 + 5), state);
	}

	/// <summary>cdq ; sub eax,edx ; sar eax,1 ; mov edx,-0xA00 ; sub edx,eax.</summary>
	private const string DefenceLineOwnHalf = "99 2B C2 D1 F8 BA 00 F6 FF FF 2B D0";

	/// <summary>cdq ; sub eax,edx ; sar eax,1 ; sub eax,0xA00 ; mov [esp+0x18],eax.</summary>
	private const string DefenceLineOtherHalf = "99 2B C2 D1 F8 2D 00 0A 00 00 89 44 24 18";

	public static DefenceLineSites? LocateDefenceLine(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string pattern) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(pattern).FindAll(image, s))];
		var own = Find(DefenceLineOwnHalf);
		var other = Find(DefenceLineOtherHalf);
		return own.Count == 1 && other.Count == 1 ? new DefenceLineSites(own[0] + 6, other[0] + 6) : null;
	}

	/// <summary>
	/// Sprinting with the ball, the acceleration time passed to the speed ramp: xor eax,eax ; mov al,[ecx+acceleration] ;
	/// and eax,7Fh ; push eax ; call map ; mov ecx,eax ; mov eax,66666667h ; imul ecx ; sar edx,2 (/10) ; ... ; add edx,30h.
	/// </summary>
	private const string AccelerationAnchor =
		"33 C0 8A 81 ?? ?? ?? ?? 83 E0 7F 50 E8 ?? ?? ?? ?? 8B C8 B8 67 66 66 66 F7 E9 C1 FA 02 8B CA C1 E9 1F 03 CA 0F B6 56 5E 2B D1 83 C2 30";

	/// <summary>
	/// The acceleration stat's weight: every read of the stat (address taken from <see cref="AccelerationAnchor"/>) in the
	/// code section followed by the /10 (imul 66666667h ; ... ; sar edx,2): the shift counts of those sar.
	/// </summary>
	private static readonly byte[] Divide = [0x67, 0x66, 0x66, 0x66, 0xF7, 0xE9], Shift = [0xC1, 0xFA, 0x02];   // end of mov eax,66666667h ; imul ecx — sar edx,2

	public static AccelerationSites? LocateAcceleration(byte[] exe)
	{
		var image = new PeImage(exe);
		var code = image.Code;
		var anchors = new Signature(AccelerationAnchor).FindAll(image, code);
		if (anchors.Count != 1) return null;
		int stat = image.ReadInt32(anchors[0] + 4);
		byte[] data = image.Bytes, address = BitConverter.GetBytes(stat);
		var shifts = new List<int>();
		int start = code.RawOffset, end = code.RawOffset + code.MappedSize - 64;
		for (int p = start; p < end; p++)
		{
			if (!data.AsSpan(p, 4).SequenceEqual(address)) continue;
			int divide = data.AsSpan(p + 4, 36).IndexOf(Divide);
			if (divide < 0) continue;
			int at = p + 4 + divide + 6;
			int sar = data.AsSpan(at, 10).IndexOf(Shift);
			if (sar >= 0) shifts.Add(at + sar + 2 - code.RawOffset + code.Va);
		}
		return shifts.Count > 0 ? new AccelerationSites(stat, [.. shifts]) : null;
	}

	/// <summary>One axis of the pad reader: neg eax (distance from 128) ; cmp eax,25h ; jle +12 ; movzx reg,dl ; sub reg,80h.</summary>
	private const string StickAxis = "F7 D8 83 F8 25 7E 0C 66 0F B6 ?? 81 ?? 80 00 00 00";

	/// <summary>Set piece aim: test al,al ; jns +7 ; add dword [esi+0xA0],0x40 ; test al,0x20 ; jz +7 ; add dword [esi+0xA0],-0x40.</summary>
	private const string SetPieceAim = "84 C0 79 07 83 86 A0 00 00 00 40 A8 20 74 07 83 86 A0 00 00 00 C0";

	/// <summary>Goal kick aim: test al,al ; jns +10 ; add dword [esi+0xA0],0x80 ; test al,0x20 ; jz +7 ; add dword [esi+0xA0],-0x80.</summary>
	private const string GoalKickAim = "84 C0 79 0A 81 86 A0 00 00 00 80 00 00 00 A8 20 74 07 83 86 A0 00 00 00 80";

	/// <summary>
	/// Training free kick ball placement: test bl,bl ; mov edi,-0x40 ; then for bits 0x80, 0x20, 0x10, 0x40 of bl:
	/// add word [x],di / add word [x],0x40 / add word [z],di / add word [z],0x40, each followed by a call.
	/// </summary>
	private const string BallPlacement = "84 DB BF C0 FF FF FF 79 18 66 01 3D ?? ?? ?? ?? 8B CB 81 E1 F0 00 00 00 51 E8 ?? ?? ?? ?? 83 C4 04 "
		+ "F6 C3 20 74 19 66 83 05 ?? ?? ?? ?? 40 8B D3 81 E2 F0 00 00 00 52 E8 ?? ?? ?? ?? 83 C4 04 "
		+ "F6 C3 10 74 17 66 01 3D ?? ?? ?? ?? 8B C3 25 F0 00 00 00 50 E8 ?? ?? ?? ?? 83 C4 04 "
		+ "F6 C3 40 74 17 66 83 05 ?? ?? ?? ?? 40";

	public static StickDeadZoneSites? LocateStickDeadZone(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(StickAxis).FindAll(image, s)).Order().ToList();
		// the 4 axes follow one another in the same function
		var aims = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(SetPieceAim).FindAll(image, s)).Order().ToList();
		var goalKicks = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(GoalKickAim).FindAll(image, s)).Order().ToList();
		var placements = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(BallPlacement).FindAll(image, s)).ToList();
		var sticks = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(StickTableReader).FindAll(image, s)).ToList();
		return hits.Count == 4 && hits[3] - hits[0] < 0x100 && aims.Count == 2 && goalKicks.Count == 2 && placements.Count == 1 && sticks.Count == 1
			? new StickDeadZoneSites([.. hits.Select(h => h + 4)], [.. aims], [.. goalKicks], placements[0], image.ReadInt32(sticks[0] + 1) - 2) : null;
	}

	/// <summary>mov cl,[esi+0x10] ; movzx eax,cl ; dec eax ; cmp eax,0x16 ; ja skip ; movzx edx,[eax+roleTable] ; jmp [edx*4+cases]: the runner picker (one runner a side, mode 0x0F) leaves at once for roles 24 and over (the forwards).</summary>
	private const string ForwardRunsTest = "8A 4E 10 0F B6 C1 48 83 F8 16 0F 87 ?? ?? ?? ?? 0F B6 90 ?? ?? ?? ?? FF 24 95 ?? ?? ?? ??";

	/// <summary>movzx edx,[esi+0x13] ; mov al,[esi] ; pop edi ; mov [edx+runnerSlots],al ; pop ebp ; pop ebx ; pop esi ; add esp,0xC ; ret: the candidate becomes its side's runner.</summary>
	private const string ForwardRunsAccept = "0F B6 56 13 8A 06 5F 88 82 ?? ?? ?? ?? 5D 5B 5E 83 C4 0C C3";

	public static ForwardRunsSites? LocateForwardRuns(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string pattern) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(pattern).FindAll(image, s))];
		var test = Find(ForwardRunsTest);
		var accept = Find(ForwardRunsAccept);
		if (test.Count != 1 || accept.Count != 1) return null;
		int ja = test[0] + 10;
		return new ForwardRunsSites(ja, ja + 6 + image.ReadInt32(ja + 2), accept[0], ja + 6);
	}

	/// <summary>push ecx ; push ebx ; push ebp ; mov ebp,[esp+0x10] ; imul ebp,ebp,0x58 ; mov eax,[ebp+pad+0x1C] ; mov ecx,[ebp+pad+0x30] ; push esi ; lea esi,[ebp+pad+0x14] ; mov [esi+0xC]...: the pad reader (pad number in, 0x58 bytes a pad).</summary>
	private const string BallPushPadReader = "51 53 55 8B 6C 24 10 6B ED 58 8B 85 ?? ?? ?? ?? 8B 8D ?? ?? ?? ?? 56 8D B5 ?? ?? ?? ?? 89 46 10";

	/// <summary>The dribble relay up to the call of the kick function: speed / 4 stored in the ball, speed made positive, arguments pushed, call.</summary>
	private const string BallPushRelay = "8B 4C 24 0C 8B C1 99 83 E2 03 03 C2 8B 15 ?? ?? ?? ?? C1 F8 02 85 C9 89 42 74 A1 ?? ?? ?? ?? 66 C7 40 6A 00 00 7F 02 F7 D9 8B 54 24 10 8B 44 24 08 6A 01 52 51 8B 4C 24 10 50 51 E8 ?? ?? ?? ?? 83 C4 14 C3";

	/// <summary>The stick tables' writer: the first loop (left stick) starts with mov ebp,table+2 ; mov ebx,pad bytes+0x13 ; movzx esi,[ebx-2].</summary>
	private const string BallPushLeftStick = "83 EC 0C 53 55 56 57 BD ?? ?? ?? ?? BB ?? ?? ?? ?? 0F B6 73 FE";

	/// <summary>The same writer's second loop (right stick): mov ebp,table+2 ; mov ebx,pad bytes+0x14 ; movzx esi,[ebx+1].</summary>
	private const string BallPushRightStick = "BD ?? ?? ?? ?? BB ?? ?? ?? ?? 0F B6 73 01 85 F6";

	public static BallPushSites? LocateBallPush(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string pattern) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(pattern).FindAll(image, s))];
		var pad = Find(BallPushPadReader);
		var relay = Find(BallPushRelay);
		var left = Find(BallPushLeftStick);
		var right = Find(BallPushRightStick);
		var rdata = image.Named(".rdata");
		if (pad.Count != 1 || relay.Count != 1 || left.Count != 1 || right.Count != 1 || rdata == null) return null;
		int padBase = image.ReadInt32(pad[0] + 12) - 0x1C;
		if (image.ReadInt32(pad[0] + 18) != padBase + 0x30) return null;   // the second field read is where it should be
		int call = relay[0] + 0x3B;
		int state = rdata.End - 0x60;
		if (!image.Matches(state, new byte[0x20])) return null;
		return new BallPushSites(pad[0], padBase, image.ReadInt32(right[0] + 1) - 2, image.ReadInt32(left[0] + 8) - 2, call, image.Rel32Target(call), state);
	}

	/// <summary>mov al,[flag] ; test al,al ; jnz exit ; push esi ; call start_cross ; add esp,4 ; jmp exit: the first call, at the end of the wait phase.</summary>
	private const string CrossGaugeCallFirst = "A0 ?? ?? ?? ?? 84 C0 0F 85 ?? ?? ?? ?? 56 E8 ?? ?? ?? ?? 83 C4 04 E9";

	/// <summary>jb exit ; push esi ; call start_cross ; add esp,4 ; jmp exit ; push esi ; call ...: the second call, once the wait counter ran out.</summary>
	private const string CrossGaugeCallSecond = "0F 82 ?? ?? ?? ?? 56 E8 ?? ?? ?? ?? 83 C4 04 E9 ?? ?? ?? ?? 56 E8";

	/// <summary>push esi ; call start_cross ; mov al,[esi+0x16] ; add esp,4 ; cmp al,9 ; je ...: the planner's call.</summary>
	private const string CrossGaugeCallPlanner = "56 E8 ?? ?? ?? ?? 8A 46 16 83 C4 04 3C 09 0F 84";

	/// <summary>mov dl,[esi+0x4E] ; inc dl ; mov [esi+0x4E],dl ; mov cl,[limit] ; mov al,dl ; cmp al,cl: the wait counter of the second phase.</summary>
	private const string CrossGaugePhase = "8A 56 4E FE C2 88 56 4E 8A 0D ?? ?? ?? ?? 8A C2 3A C1";

	/// <summary>mov edi,[fatigue] ; mov ebx,eax ; add esp,0x18 ; cmp ebx,0x3000 ; jge: the power of the cross, as the game asks it.</summary>
	private const string CrossGaugePower = "8B 3D ?? ?? ?? ?? 8B D8 83 C4 18 81 FB 00 30 00 00 7D 05";

	/// <summary>mov edx,edi ; neg edx ; shl edx,5 ; add eax,edx ; push eax ; push ebx ; mov [esp+0x28],eax ; call min: the stat's cap.</summary>
	private const string CrossGaugeCap = "8B D7 F7 DA C1 E2 05 03 C2 50 53 89 44 24 28 E8";

	/// <summary>The function giving the stick's angle in the pitch frame (player): the facing +0x26 when the player is not a human's, else the pad's entry of the stick table.</summary>
	private const string CrossGaugeStickAngle = "56 8B 74 24 08 8A 46 24 84 C0 57 0F 85 ?? ?? ?? ?? 8B 3D ?? ?? ?? ?? 85 FF 74 ?? 8A 16 33 C9 B8 ?? ?? ?? ?? 3A 10 74 12 83 C0 28 41 3D ?? ?? ?? ?? 7C F1 66 8B 46 26 5F 5E C3 8D 04 89 0F B6 04 C5 ?? ?? ?? ?? 3C 08 72 04 33 C9 EB 0C 0F B6 C8 66 0F B6 0C 8D ?? ?? ?? ?? F6 C1 F0 75 0C 57 E8";

	/// <summary>The function telling whether a player can be chosen (player): a first test, then the state +0x16 must not be 0xFF.</summary>
	private const string CrossGaugeOnPitch = "56 8B 74 24 08 56 E8 ?? ?? ?? ?? 83 C4 04 85 C0 74 0D 80 7E 16 FF 74 07 E9 ?? ?? ?? ?? 5E C3 33 C0 5E C3";

	/// <summary>movzx edx,byte [lead] ; mov [esp+0x1C],edx ; sub esp,8 ; fild dword [esp+0x24] ; fld st0 ; fmul [esi+0xF8] ; fadd [esi+0xE8]: the lofted pass aiming ahead of a team-mate.</summary>
	private const string CrossGaugeLead = "0F B6 15 ?? ?? ?? ?? 89 54 24 1C 83 EC 08 DB 44 24 24 D9 C0 D8 8E F8 00 00 00 D8 86 E8 00 00 00";

	/// <summary>mov dl,[esi+0x220] ; mov cl,[esi+0x24] ; mov [esi+0xA4],eax ; movzx eax,di ; add esp,8 ; inc dl ; cmp cl,bl: the planner's wait counter before its call of the cross start.</summary>
	private const string CrossGaugePlannerWait = "8A 96 20 02 00 00 8A 4E 24 89 86 A4 00 00 00 0F B7 C7 83 C4 08 FE C2 3A CB";

	public static CrossGaugeSites? LocateCrossGauge(byte[] exe)
	{
		var image = new PeImage(exe);
		int Find(string pattern)
		{
			var signature = new Signature(pattern);
			var hits = image.Sections.Where(section => section.IsCode).SelectMany(section => signature.FindAll(image, section)).Take(2).ToArray();
			return hits.Length == 1 ? hits[0] : 0;
		}

		int first = Find(CrossGaugeCallFirst), second = Find(CrossGaugeCallSecond), planner = Find(CrossGaugeCallPlanner);
		int phase = Find(CrossGaugePhase), power = Find(CrossGaugePower), cap = Find(CrossGaugeCap);
		int tick = image.ImportSlot("KERNEL32.dll", "GetTickCount");
		if (first == 0 || second == 0 || planner == 0 || phase == 0 || power == 0 || cap == 0 || tick == 0) return null;
		int call1 = first + 14, call2 = second + 7, call3 = planner + 1;
		int target = image.Rel32Target(call1);
		if (image.Rel32Target(call2) != target || image.Rel32Target(call3) != target) return null;
		int fatigue = image.ReadInt32(power + 2);
		bool IsData(int address, int length) => image.Sections.Any(section => !section.IsCode && address >= section.Va && (long)address + length <= (long)section.Va + section.VirtualSize);
		if (!IsData(fatigue, 4)) return null;
		var rdata = image.Named(".rdata");
		int state = rdata == null ? 0 : rdata.End - 0xA8;   // below the ball push (0x60), the shot scores (0x40) and the Kitserver state (0x30)
		if (rdata == null || !image.Matches(state, new byte[CrossGauge.StateSize])) return null;

		// the aim: the cross start calls the receiver choice, stores it and reads the aimed point; further on it asks the angle from the ball to that point
		int aim = target + 0x1B, angleCall = target + 0x64;
		if (image.Bytes[image.Offset(target + 0x16)] != 0xE8 || !image.Matches(aim, [0x8B, 0x4C, 0x24, 0x28, 0x88, 0x46, 0x48, 0x8B, 0x86, 0x9C, 0x00, 0x00, 0x00])
			|| !image.Matches(angleCall - 2, [0x51, 0x52, 0xE8])) return null;
		int stick = Find(CrossGaugeStickAngle), onPitch = Find(CrossGaugeOnPitch);
		var leads = image.Sections.Where(section => section.IsCode).SelectMany(section => new Signature(CrossGaugeLead).FindAll(image, section))
			.Select(at => image.ReadInt32(at + 3)).Distinct().ToArray();
		if (stick == 0 || onPitch == 0 || leads.Length != 1 || !IsData(leads[0], 1)) return null;
		int plannerWait = Find(CrossGaugePlannerWait);
		if (plannerWait == 0 || plannerWait > call3 || call3 - plannerWait > 0x100) return null;   // the counter is read shortly before the planner's call
		return new CrossGaugeSites(call1, call2, call3, target, phase, power, fatigue, cap + 7, tick, state, aim, image.Rel32Target(angleCall), stick, onPitch, leads[0], plannerWait);
	}

	/// <summary>Ground pass, main path: sub edi,eax ; movzx edx,bp ; push edx (the error's range) ; call (at +6) the signed draw ; mov ecx,[esp+0x48] ; add ecx,eax.</summary>
	private const string PassDirectionMain = "2B F8 0F B7 D5 52 E8 ?? ?? ?? ?? 8B 4C 24 48 03 C8 51 56 E8";

	/// <summary>Ground pass, variant of the through balls: movzx ecx,ax ; push ecx (the range) ; call (at +4) the signed draw ; mov ecx,[esp+0x48] ; add ecx,eax.</summary>
	private const string PassDirectionVariant = "0F B7 C8 51 E8 ?? ?? ?? ?? 8B 4C 24 48 03 C8 51 56 E8";

	/// <summary>Through ball's aimed point, after its z is computed: mov al,[edi+0x4C] ; add esp,0x10 ; cmp al,3 ; mov [edi+0xA0],edx ; je ; cmp al,7 ; jne.</summary>
	private const string PassPoint = "8A 47 4C 83 C4 10 3C 03 89 97 A0 00 00 00 74 ?? 3C 07 0F 85";

	/// <summary>Ground pass, final height: mov ebp,edx ; fstp [esp+4] ; shr ebp,31 ; fild [..] ; add ebp,edx ; fstp [esp] ; push ecx (at +20) ; call.</summary>
	private const string PassSpeed = "8B EA D9 5C 24 04 C1 ED 1F DB 05 ?? ?? ?? ?? 03 EA D9 1C 24 51 E8";

	/// <summary>After the kick: call ; push 3 (at +5) ; mov byte [..],0 ; call ; mov edx,[esp+0x1C] ; mov byte [esi+0x66],3 ; mov eax,[ball pointer] (address at +28).</summary>
	private const string PassSpin = "E8 ?? ?? ?? ?? 6A 03 C6 05 ?? ?? ?? ?? 00 E8 ?? ?? ?? ?? 8B 54 24 1C C6 46 66 03 A1";

	public static PassStatsSites? LocatePassStats(byte[] exe)
	{
		var image = new PeImage(exe);
		int Find(string pattern)
		{
			var signature = new Signature(pattern);
			var hits = image.Sections.Where(section => section.IsCode).SelectMany(section => signature.FindAll(image, section)).Take(2).ToArray();
			return hits.Length == 1 ? hits[0] : 0;
		}

		int main = Find(PassDirectionMain), variant = Find(PassDirectionVariant), point = Find(PassPoint), speed = Find(PassSpeed), spin = Find(PassSpin);
		int reader = Find(DribbleAccuracyReader);
		if (main == 0 || variant == 0 || point == 0 || speed == 0 || spin == 0 || reader == 0) return null;
		int random = image.Rel32Target(main + 6);
		if (image.Rel32Target(variant + 4) != random) return null;
		int ball = image.ReadInt32(spin + 28);
		// the game's dribble noise reads the technique, +0x18 of the stats record (see DribbleAccuracyReader)
		int stats = image.ReadInt32(reader + 23) - TechniqueStat;
		bool IsData(int address) => image.Sections.Any(section => !section.IsCode && address >= section.Va && (long)address + 4 <= (long)section.Va + section.VirtualSize);
		if (!IsData(ball)) return null;
		return new PassStatsSites(main + 6, variant + 4, random, point, speed + 20, image.Rel32Target(speed + 21), spin + 5, ball, stats);
	}

	/// <summary>Base target of a defending player: push esi ; call (at +12) the role adjustment ; fld [target x] (address at +19) ; fabs.</summary>
	private const string CentralWidthDefending = "EB 06 56 ?? ?? ?? ?? ?? ?? ?? ?? 56 E8 ?? ?? ?? ?? D9 05 ?? ?? ?? ?? D9 E1";

	/// <summary>Base target of an attacking player: push esi ; call (at +12) the same role adjustment ; movzx edx,byte [esi+0x13] ; xor eax,eax ; mov al,[esi].</summary>
	private const string CentralWidthAttacking = "EB 06 56 ?? ?? ?? ?? ?? ?? ?? ?? 56 E8 ?? ?? ?? ?? 0F B6 56 13 33 C0 8A 06";

	public static CentralWidthSites? LocateCentralWidth(byte[] exe)
	{
		var image = new PeImage(exe);
		int Find(string pattern)
		{
			var signature = new Signature(pattern);
			var hits = image.Sections.Where(section => section.IsCode).SelectMany(section => signature.FindAll(image, section)).Take(2).ToArray();
			return hits.Length == 1 ? hits[0] : 0;
		}

		int defending = Find(CentralWidthDefending), attacking = Find(CentralWidthAttacking);
		if (defending == 0 || attacking == 0) return null;
		int adjust = image.Rel32Target(defending + 12);
		if (image.Rel32Target(attacking + 12) != adjust) return null;
		// the base target's x is read right after; its z is the next float
		int z = image.ReadInt32(defending + 19) + 4;
		if (!image.Sections.Any(section => !section.IsCode && z >= section.Va && (long)z + 4 <= (long)section.Va + section.VirtualSize)) return null;
		return new CentralWidthSites(defending + 12, attacking + 12, adjust, z);
	}

	/// <summary>The marking mode's call that copies the marked opponent's z: xor edx,edx ; mov dl,[edi+0x1e8] ; push edx ; push edi ; call (at +10) ; add esp,0x10 ; call.</summary>
	private const string DefenceWidthMarking = "33 D2 8A 97 E8 01 00 00 52 57 E8 ?? ?? ?? ?? 83 C4 10 E8";

	public static DefenceWidthSites? LocateDefenceWidth(byte[] exe)
	{
		var image = new PeImage(exe);
		var signature = new Signature(DefenceWidthMarking);
		var hits = image.Sections.Where(section => section.IsCode).SelectMany(section => signature.FindAll(image, section)).Take(2).ToArray();
		return hits.Length == 1 ? new DefenceWidthSites(hits[0] + 10, image.Rel32Target(hits[0] + 10)) : null;
	}

	public static LoftedAimSites? LocateLoftedAim(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string pattern) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(pattern).FindAll(image, s))];
		var gauge = Find(LoftedGauge);
		var angle = Find(LoftedAngle);
		return gauge.Count == 1 && angle.Count == 1 ? new LoftedAimSites(gauge[0] + 14, angle[0] + 11) : null;
	}

	public static TackleSites? LocateTackle(byte[] exe)
	{
		var image = new PeImage(exe);
		var hits = image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(TackleRange).FindAll(image, s)).ToList();
		if (hits.Count != 1) return null;
		int range = hits[0] + 12;
		return new TackleSites(range, range + 8 + (sbyte)image.Bytes[image.Offset(range + 7)]);
	}

	public static SprintTurnSites? LocateSprintTurn(byte[] exe)
	{
		var image = new PeImage(exe);
		List<int> Find(string pattern) => [.. image.Sections.Where(s => s.IsCode).SelectMany(s => new Signature(pattern).FindAll(image, s))];
		var limit = Find(SprintTurnLimit);
		var touch = Find(SprintTouch);
		var other = Find(SprintOtherTouch);
		var animation = Find(SprintTurnAnimation);
		return limit.Count == 1 && touch.Count == 1 && other.Count == 1 && animation.Count == 1
			? new SprintTurnSites(limit[0] + 26, touch[0] + 58, other[0], image.ReadInt32(touch[0] + 1), animation[0] + 16)
			: null;
	}

	/// <summary>Player array: imul reg,reg,0x240 ; add reg,players (the most frequent base).</summary>
	public static SpreadSites? LocateSpread(byte[] exe)
	{
		var locator = new ExeLocator(new PeImage(exe));
		int entry = locator.Unique(TargetSetter, "Hook.Spread");
		var bases = new Dictionary<int, int>();
		foreach (int hit in locator.Hits("69 ?? 40 02 00 00"))
		{
			// add eax,imm32 or add reg,imm32 within the next 3 bytes
			var next = locator._image.Read(hit + 6, 9);
			for (int k = 0; k < 3; k++)
			{
				int va = next[k] == 0x05 ? BitConverter.ToInt32(next, k + 1)
					: next[k] == 0x81 && (next[k + 1] & 0xF8) == 0xC0 ? BitConverter.ToInt32(next, k + 2) : 0;
				if (va > locator._image.ImageBase && va < locator._image.ImageBase + 0x10000000) { bases[va] = bases.GetValueOrDefault(va) + 1; break; }
			}
		}
		int players = bases.Count > 0 ? bases.MaxBy(kv => kv.Value).Key : 0;
		return entry != 0 && players != 0 ? new SpreadSites(entry, players) : null;
	}

	private IntroSites? FindIntro()
	{
		int movie = Unique(MovieSkip, "Hook.Intro");
		int logos = Unique(LogoSkip, "Hook.Intro");
		return movie == 0 || logos == 0 ? null : new IntroSites([movie + MovieSkipJump, .. LogoSkipJumps.Select(j => logos + j)]);
	}

	private (DisplaySites?, bool) FindDisplay()
	{
		// 2D layer width / height getters: mov eax,512 ; ret  ...  mov eax,448 ; ret
		int widthGetter = Unique("B8 ?? ?? 00 00 C3 CC CC CC CC CC CC CC CC CC CC B8 C0 01 00 00 C3", "Check.Width2D");
		if (widthGetter == 0) return (null, false);
		int width = _image.ReadInt32(widthGetter + 1);
		bool patched = width != 512;
		if (patched) return (null, true);

		// "call widthGetter ; push eax ; call <3D projection setter> ; add esp,8": exactly two of them.
		// The setter stores (width, height) for the 3D projection and raises a "changed" flag. Other
		// calls (e.g. the 2D clip region) must keep the new width.
		var setter = new Signature("8B 44 24 04 8B 4C 24 08 C6 05 ?? ?? ?? ?? 01 A3 ?? ?? ?? ?? 89 0D ?? ?? ?? ?? C3");
		var calls = Hits("E8 ?? ?? ?? ?? 50 E8 ?? ?? ?? ?? 83 C4 08")
			.Where(m => _image.Rel32Target(m) == widthGetter && setter.IsAt(_image, _image.Rel32Target(m + 6))).ToList();
		if (calls.Count != 2) Problem("Check.Width3D", calls.Count > 0 ? calls[0] : widthGetter);

		// clip rectangle -> pixels (x * screenWidth / 512)
		int clip = Unique("51 53 55 56 57 E8 ?? ?? ?? ?? 8B E8 E8 ?? ?? ?? ?? 8B C8 8B C5 0F AF 44 24 18 99 81 E2 FF 01 00 00", "Hook.Clip");
		int screenWidth = clip == 0 ? 0 : _image.Rel32Target(clip + 5);

		// 3D -> 2D layer projection: fild [esp+4C] ; fmul [esp+40] ; fstp [esp] ; push ebx ; push <matrix> ; call
		int cursor = Unique("DB 44 24 4C D8 4C 24 40 D9 1C 24 53 68 ?? ?? ?? ?? E8", "Hook.Cursor");

		// 2D layer x -> pixels: (x + 256) * screenWidth * (1/512). Its twin for y calls the height getter.
		int half = 0, inverse = 0;
		var halfReaders = new List<int>();
		var inverseReaders = new List<int>();
		var conversions = Hits("51 E8 ?? ?? ?? ?? 89 04 24 8B 44 24 08 DB 04 24 25 FF FF 00 00 89 44 24 08 DB 44 24 08 83 EC 08 " +
							   "D8 0D ?? ?? ?? ?? D8 25 ?? ?? ?? ?? D8 05 ?? ?? ?? ?? DE C9 D8 0D ?? ?? ?? ??")
			.Where(m => screenWidth != 0 && _image.Rel32Target(m + 1) == screenWidth).ToList();
		if (conversions.Count == 1)
		{
			int x = conversions[0];
			half = _image.ReadInt32(x + 0x2E);
			inverse = _image.ReadInt32(x + 0x36);
			if (_image.ReadFloat(half) != 256f || _image.ReadFloat(inverse) != 1f / 512) Problem("Check.Constants", x);
			halfReaders.Add(x + 0x2C);
			inverseReaders.Add(x + 0x34);
		}
		else Problem("Check.Operand", screenWidth);

		if (half != 0)
		{
			foreach (var pattern in HalfReaderSignatures)
			{
				var hits = Hits(pattern).Where(m => _image.ReadInt32(m + 2) == half).ToList();
				if (hits.Count == 1) halfReaders.Add(hits[0]);
				else Problem("Check.Operand", hits.Count > 0 ? hits[0] : 0);
			}
		}

		// initial 2D view rectangles (x, y, w, h) x 2, in .data
		byte[] rects = [.. Rect(), .. Rect()];
		int viewRects = FindData(rects, "Check.ViewRect");

		// private constants: last 0x100 bytes of .rdata, which must be zero padding
		int constants = 0;
		var rdata = _image.Named(".rdata");
		if (rdata != null && _image.Matches(rdata.End - 0x100, new byte[0x100])) constants = rdata.End - 0x100;
		else Problem("Check.Constants", rdata?.End ?? 0);

		if (_problems.Count > 0) return (null, false);
		return (new DisplaySites(widthGetter, [.. calls], clip, screenWidth, cursor, half, inverse,
			[.. halfReaders], [.. inverseReaders], viewRects, constants), false);
	}

	private DirectionSites? FindDirection()
	{
		// 8-way direction bits -> heading: sub esp,0x10 ; ... ; jmp [virtualised body]
		int entry = Unique("83 EC 10 8B 4C 24 14 33 C0 66 89 04 24 FF 25 ?? ?? ?? ??", "Hook.FreeDirection");
		// direction bits rotated for the attacking side
		int rotate = Unique("0F B7 0D ?? ?? ?? ?? 8A 44 24 04 24 F0 85 C9 74", "Hook.FreeDirection");

		// current human input bits: "call rotate ; add esp,4 ; mov [bits],eax", always the same global
		int bits = 0;
		if (rotate != 0)
		{
			var stores = Hits("E8 ?? ?? ?? ?? 83 C4 04 A3 ?? ?? ?? ??")
				.Where(m => _image.Rel32Target(m) == rotate).Select(m => _image.ReadInt32(m + 9)).Distinct().ToList();
			if (stores.Count == 1) bits = stores[0];
			else Problem("Hook.FreeDirection", rotate);
		}

		// analog stick table (angle, magnitude, bits per pad): mov ebp,<table+2> ; mov ebx,<pad copy>
		int stick = Unique(StickTableReader, "Hook.FreeDirection");
		int table = stick == 0 ? 0 : _image.ReadInt32(stick + 1) - 2;

		// running state: cmp si,0x20 (45 degrees) before starting a turn
		int threshold = Unique("66 83 FE 20 72 ?? 8B 57 04 66 83 7A 30 3E", "Check.TurnThreshold");

		if (entry == 0 || rotate == 0 || bits == 0 || table == 0 || threshold == 0) return null;
		return new DirectionSites(entry, _image.Read(entry, 19), rotate, bits, table, threshold);
	}

	private DribbleSites? FindDribble()
	{
		int relay = Unique(KickRelay, "Hook.Dribble");
		if (relay == 0) return null;

		// return address of the single "call relay" each signature describes
		int[] Touches((string Pattern, int Call)[] signatures)
		{
			var found = new List<int>();
			foreach (var (pattern, call) in signatures)
			{
				var calls = Hits(pattern).Select(m => m + call).Where(c => _image.Rel32Target(c) == relay).ToList();
				if (calls.Count == 1) found.Add(calls[0] + 5);
				else Problem("Hook.Dribble", calls.Count > 0 ? calls[0] : 0);
			}
			return [.. found];
		}

		var run = Touches(RunTouchSignatures);
		var sprint = Touches(SprintTouchSignatures);

		int keyState = _image.ImportSlot("USER32.dll", "GetAsyncKeyState");
		int moduleHandle = _image.ImportSlot("KERNEL32.dll", "GetModuleHandleA");
		int procAddress = _image.ImportSlot("KERNEL32.dll", "GetProcAddress");
		int tickCount = _image.ImportSlot("KERNEL32.dll", "GetTickCount");
		bool imports = keyState != 0 && moduleHandle != 0 && procAddress != 0 && tickCount != 0;
		if (!imports) Problem("Hook.Dribble", 0);
		var rdata = _image.Named(".rdata");
		int state = rdata != null && _image.Matches(rdata.End - 0x10, new byte[0x10]) ? rdata.End - 0x10 : 0;
		if (state == 0) Problem("Hook.Dribble", rdata?.End ?? 0);
		int reader = Unique(DribbleAccuracyReader, "Hook.Dribble");
		// the game reads the technique there (+0x18 of the stats); dribble accuracy is +0xA of the same record
		int accuracy = reader != 0 ? _image.ReadInt32(reader + 23) - (TechniqueStat - DribbleAccuracyStat) : 0;

		return run.Length == RunTouchSignatures.Length && sprint.Length == SprintTouchSignatures.Length && imports && state != 0 && accuracy != 0
			? new DribbleSites(relay, run, sprint, run[SnappedTouchIndex])
			{
				KeyStateImport = keyState,
				ModuleHandleImport = moduleHandle,
				ProcAddressImport = procAddress,
				TickCountImport = tickCount,
				SwitchState = state,
				StickTable = StickTableOf(),
				PadBase = PadBaseOf(),
				DribbleAccuracy = accuracy,
				PadPlayers = PadPlayersOf().Start,
				PadPlayersEnd = PadPlayersOf().End,
				AnglePoint = Hits(AnglePointCall) is [var angle] ? _image.Rel32Target(angle + 34) : 0,
			}
			: null;
	}

	/// <summary>
	/// The pads' controlled players, in the player's precise stick angle function: mov dl,[esi] ; xor ecx,ecx ; mov eax,table (+5) ;
	/// cmp dl,[eax] ; je ; add eax,0x28 ; inc ecx ; cmp eax,end (+0x12) ; jl. Found twice (the same code in two functions).
	/// </summary>
	private const string PadPlayersReader = "8A 16 33 C9 B8 ?? ?? ?? ?? 3A 10 74 ?? 83 C0 28 41 3D ?? ?? ?? ?? 7C";

	/// <summary>The pads' controlled players table and its end, when every hit of <see cref="PadPlayersReader"/> gives the same 8 slots; (0, 0) otherwise.</summary>
	private (int Start, int End) PadPlayersOf()
	{
		var tables = Hits(PadPlayersReader).Select(at => (Start: _image.ReadInt32(at + 5), End: _image.ReadInt32(at + 0x12))).Distinct().ToList();
		return tables is [var t] && t.End - t.Start == 8 * 0x28 ? t : (0, 0);
	}

	private static byte[] Rect() =>
		[.. BitConverter.GetBytes(-256f), .. BitConverter.GetBytes(-224f), .. BitConverter.GetBytes(512f), .. BitConverter.GetBytes(448f)];

	private List<int> Hits(string pattern) => new Signature(pattern).FindAll(_image, _code);

	/// <summary>The left stick table, from the stick tables' writer (see <see cref="BallPushLeftStick"/>): 0 when it is not found exactly once.</summary>
	private int StickTableOf() => Hits(BallPushLeftStick) is [var at] ? _image.ReadInt32(at + 8) - 2 : 0;

	/// <summary>The pad structures' base, from the pad reader (see <see cref="BallPushPadReader"/>): 0 when it is not found exactly once.</summary>
	private int PadBaseOf() => Hits(BallPushPadReader) is [var at] && _image.ReadInt32(at + 18) == _image.ReadInt32(at + 12) + 0x14 ? _image.ReadInt32(at + 12) - 0x1C : 0;

	private int Unique(string pattern, string whatKey)
	{
		var hits = Hits(pattern);
		if (hits.Count == 1) return hits[0];
		Problem(whatKey, hits.Count > 0 ? hits[0] : 0);
		return 0;
	}

	private int FindData(byte[] bytes, string whatKey)
	{
		var data = _image.Named(".data");
		if (data != null)
		{
			var hits = new Signature(string.Join(' ', bytes.Select(b => b.ToString("X2")))).FindAll(_image, data);
			if (hits.Count == 1) return hits[0];
		}
		Problem(whatKey, 0);
		return 0;
	}

	private void Problem(string whatKey, int va) => _problems.Add(Loc.T("Check.Location", Loc.T(whatKey), va));
}
