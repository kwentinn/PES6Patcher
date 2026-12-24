namespace PES6Patcher.Core.Patching;

/// <summary>
/// Corners: more of the defending team in the box (the tallest first), and the keeper of a team that is behind goes up late in the match.
/// </summary>
/// <remarks>
/// On a corner (restart state 3) the game teleports its defenders (roles 1, 7, 8, 9, 12) into the box 2.5 s in, and 5 to 7 outfield players end up there
/// (measured 2026-12-11, research/logs/2026-12-11-corner-109). The start of the state-7 routine (a player placing himself, run every frame) goes to a cave. The team defending the corner is the one whose half
/// holds the ball (the game's defending bytes are often still those of the last phase when a corner starts, which sent the wrong keeper up):
/// <list type="bullet">
/// <item>Defence: for a player of the defending team who is not the keeper and is outside the box (his x towards his attack above -9216 or |z| from 5161), the cave counts
/// his team-mates in the box and the taller ones outside it (the height is the byte at +0x24 of his squad record: cm = 148 + byte / 4); when that is below
/// the number of players wanted (7 by default, one more for a team that leads in the last minutes) he is put in the box, his place and his target (+0xE0/+0xE8 and +0x6C/+0x70)
/// at 11000 from the goal he defends and 1200 across, on the side he is on. The tallest go first and the number sent is what the game left out.</item>
/// <item>Keeper: when his team is behind and it is late, the keeper of the team attacking the corner is made a forward (role 40) and held 11900 from the
/// centre in front of the opponents' goal, in the middle (his place and target written every frame, the game teleports the corner's players 2 s in). His team is
/// the byte at +0x12: the two player blocks change teams at half-time and the score does not. The game gives players 1 and 12 the keeper's input by their id
/// (0x471770), whose AI asks for the keeper action 0x41 on a header (a header pass): the two id tests go to a cave that lets only role 0 through, so up
/// front he is played as a forward and heads at goal. He is a keeper again (role 0) on a goal or at half-time, when play stops after his team touched the
/// ball last, or in play when the other team carries or touched the ball last.</item>
/// </list>
/// Late is the last 5 minutes of the second half, or of the second half of extra time, added time included: the game counts the frames left in the period down
/// (0 in added time). The frame counter 0x3A87258 used up to 1.56.0 runs over the whole match, so the whole second half passed as late.
/// Validated in game on 2026-12-11 (research/patches.json: corner-2): 8 forced corners 6.75 players in the box against 4.25 without; the keeper at 10250 only when behind late;
/// 8 players for the team that leads late. The score by team and the countdown were validated on 2026-12-24 (research/patches.json: keeper-late), and the
/// keeper made a forward on 2026-12-24 (research/logs/2026-12-24-keeper-late, natural6.py and gkinput.py): he headed at goal and was a keeper again each time.
/// </remarks>
internal static class CornerBox
{
	/// <summary>The edge of the box (36 m from the goal line: 1 m short of its 16.5 m depth plus margin) and half its width, in units (256 a metre).</summary>
	public const int BoxEdge = -9216, BoxHalfWidth = 5161;

	/// <summary>Where a player sent into the box stands: 11000 from the goal he defends, 1200 across.</summary>
	public const int PlaceX = 11000, PlaceZ = 1200;

	/// <summary>Where the keeper waits for the corner: 11900 from the centre (6 m from the opponents' goal line), in the middle.</summary>
	public const int KeeperX = 11900;

	/// <summary>The role the keeper has while he is up (a centre-forward), and the keeper's.</summary>
	public const byte Forward = 40, KeeperRole = 0;

	/// <summary>The last minutes: this many seconds of the match clock left in the period (from the 85th minute, or the 115th in extra time).</summary>
	public const int LateSeconds = 300;

	private const int Esi = 6, Ebp = 5;

	/// <summary>Adds to <paramref name="plan"/> the cave and the hook on the state-7 start (allocated after the box rush's every-frame hook, which it chains).</summary>
	internal static void Plan(CornerBoxSites sites, PatchOptions options, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		if (options.CornerBoxPlayers is < PatchOptions.MinCornerBoxPlayers or > PatchOptions.MaxCornerBoxPlayers)
			throw new ArgumentOutOfRangeException(nameof(options), options.CornerBoxPlayers, null);
		bool defence = options.CornerBox, keeper = options.CornerKeeper;

		// what the routine's start goes to: its own start (replayed in the cave), or the cave of the box rush's every-frame hook
		var hooked = plan.FindLast(entry => entry.Va == sites.FrameEntry);
		int? previous = hooked.Bytes == null ? null : sites.FrameEntry + 5 + BitConverter.ToInt32(hooked.Bytes, 1);

		byte[] Build(int at)
		{
			var code = new CodeBuilder(at);
			int players = sites.Players + 0x240;                                            // the first player (id 1)
			code.Bytes(0x60);                                                               // pushad
			code.Bytes(0x8B, 0x74, 0x24, 0x24);                                             // mov esi, [esp+0x24]   (the player)
			if (keeper)
				for (int team = 0; team < 2; team++)
					Restore(code, sites, players + 0x240 * 11 * team, team);
			code.Bytes([0x80, 0x3D], sites.RestartState).Bytes(0x03);                       // cmp byte [restart], 3   (a corner)
			code.JumpNear(0x85, "done0");                                                   // jne .done0
			code.Bytes([0x8B, 0x0D], sites.Ball);                                           // mov ecx, [ball]
			code.Bytes(0x85, 0xC9);                                                         // test ecx, ecx
			code.JumpNear(0x84, "done0");                                                   // je .done0
			code.Bytes(0x83, 0xEC, 0x10);                                                   // sub esp, 16   ([esp] and [esp+4] scratch, [esp+8] his height, [esp+0xC] his rank)
			if (keeper)
				for (int team = 0; team < 2; team++)
				{
					string next = "nk" + team;
					int keeperAt = players + 0x240 * 11 * team;                             // his block: his team changes at half-time
					code.Bytes([0x0F, 0xBF, 0x05], keeperAt + 0x14);                        // movsx eax, word [his attacking direction]
					code.Bytes(0x33, 0x41, 0x10);                                           // xor eax, [ecx+0x10]   (ball x: negative when their signs differ)
					code.JumpNear(0x88, next);                                              // js .next   (the ball is in his half: his team defends)
					code.Bytes([0x0F, 0xB6, 0x15], keeperAt + 0x12);                        // movzx edx, byte [keeper's team]
					code.Bytes([0x0F, 0xBF, 0x04, 0x55], sites.Score);                      // movsx eax, word [edx*2 + goals]   (his goals)
					code.Bytes(0x83, 0xF2, 0x01);                                           // xor edx, 1
					code.Bytes([0x66, 0x3B, 0x04, 0x55], sites.Score);                      // cmp ax, word [edx*2 + goals]
					code.JumpNear(0x8D, next);                                              // jge .next   (not behind)
					code.CallTo("late");
					code.JumpNear(0x82, next);                                              // jb .next   (not the last minutes)
					code.Bytes([0x80, 0x3D], keeperAt + 0x10).Bytes(KeeperRole);            // cmp byte [keeper's role], 0
					code.Jump(0x75, "fw" + team);                                           // jne .fw
					code.Bytes([0xC6, 0x05], keeperAt + 0x10).Bytes(Forward);               // mov byte [keeper's role], 40   (up: a forward)
					code.Mark("fw" + team);
					code.Bytes([0x80, 0x3D], keeperAt + 0x10).Bytes(Forward);               // cmp byte [keeper's role], 40
					code.JumpNear(0x85, next);                                              // jne .next
					code.Bytes([0x0F, 0xBF, 0x05], keeperAt + 0x14);                        // movsx eax, word [his attacking direction]
					code.Bytes([0x69, 0xC0], KeeperX);                                      // imul eax, eax, keeper x
					code.Bytes(0x50, 0xDB, 0x04, 0x24);                                     // push eax ; fild dword [esp]
					code.Bytes([0xD9, 0x15], keeperAt + 0xE0);                              // fst dword [keeper x]
					code.Bytes([0xD9, 0x1D], keeperAt + 0x6C).Bytes(0x58);                  // fstp dword [keeper target x] ; pop eax
					code.Bytes([0xC7, 0x05], keeperAt + 0xE8).Bytes(BitConverter.GetBytes(0));   // mov dword [keeper z], 0
					code.Bytes([0xC7, 0x05], keeperAt + 0x70).Bytes(BitConverter.GetBytes(0));   // mov dword [keeper target z], 0
					code.Mark(next);
				}
			if (defence)
			{
				code.Bytes(0x80, 0x7E, 0x16, 0x07);                                         // cmp byte [esi+0x16], 7   (placing himself)
				code.JumpNear(0x85, "doneD");                                               // jne .doneD
				code.Bytes(0x0F, 0xB6, 0x5E, 0x12);                                         // movzx ebx, byte [esi+0x12]   (his team)
				code.Bytes(0x0F, 0xBF, 0x46, 0x14);                                         // movsx eax, word [esi+0x14]   (his attacking direction)
				code.Bytes(0x33, 0x41, 0x10);                                               // xor eax, [ecx+0x10]   (ball x)
				code.JumpNear(0x89, "doneD");                                               // jns .doneD   (the ball is in the other half: his team attacks)
				code.Bytes(0x80, 0x7E, 0x10, 0x00);                                         // cmp byte [esi+0x10], 0   (the keeper)
				code.JumpNear(0x84, "doneD");                                               // je .doneD
				InBox(code, Esi, "pnb");
				InBox(code, Esi, "hold", 0x6C, 0x70);                                       // in the box: is his target (the game rewrites it) in the box too?
				code.JumpTo("doneD");                                                       // yes: nothing to do
				code.Mark("hold");
				code.Bytes(0x8B, 0x86, 0xE0, 0x00, 0x00, 0x00);                             // mov eax, [esi+0xE0]   (no: he would walk out and be sent back every second: his place is his target)
				code.Bytes(0x89, 0x46, 0x6C);                                               // mov [esi+0x6C], eax
				code.Bytes(0x8B, 0x86, 0xE8, 0x00, 0x00, 0x00);                             // mov eax, [esi+0xE8]
				code.Bytes(0x89, 0x46, 0x70);                                               // mov [esi+0x70], eax
				code.JumpTo("doneD");
				code.Mark("pnb");
				Height(code, Esi, sites.Stats);
				code.Bytes(0x89, 0x44, 0x24, 0x08);                                         // mov [esp+8], eax   (his height)
				code.Bytes(0x31, 0xC9);                                                     // xor ecx, ecx   (team-mates in the box)
				code.Bytes([0xC7, 0x44, 0x24, 0x0C], 0);                                    // mov dword [esp+0xC], 0   (taller ones outside)
				code.Bytes(0x31, 0xFF);                                                     // xor edi, edi
				code.Mark("loop");
				code.Bytes(0x89, 0xF8);                                                     // mov eax, edi
				code.Bytes([0x69, 0xC0], 0x240);                                            // imul eax, eax, 0x240
				code.Bytes([0x8D, 0xA8], players);                                          // lea ebp, [eax + first player]
				code.Bytes(0x39, 0xF5);                                                     // cmp ebp, esi
				code.JumpNear(0x84, "next");                                                // je .next   (himself)
				code.Bytes(0x38, 0x5D, 0x12);                                               // cmp [ebp+0x12], bl
				code.JumpNear(0x85, "next");                                                // jne .next   (the other team)
				code.Bytes(0x80, 0x7D, 0x10, 0x00);                                         // cmp byte [ebp+0x10], 0
				code.JumpNear(0x84, "next");                                                // je .next   (the keeper)
				InBox(code, Ebp, "qnb");
				code.Bytes(0x41);                                                           // inc ecx
				code.JumpTo("next");
				code.Mark("qnb");
				Height(code, Ebp, sites.Stats);
				code.Bytes(0x3B, 0x44, 0x24, 0x08);                                         // cmp eax, [esp+8]
				code.JumpNear(0x82, "next");                                                // jb .next   (shorter)
				code.JumpNear(0x87, "taller");                                              // ja .taller
				code.Bytes(0x39, 0xF5);                                                     // cmp ebp, esi   (the same height: the lower address counts as taller)
				code.JumpNear(0x83, "next");                                                // jae .next
				code.Mark("taller");
				code.Bytes(0xFF, 0x44, 0x24, 0x0C);                                         // inc dword [esp+0xC]
				code.Mark("next");
				code.Bytes(0x47);                                                           // inc edi
				code.Bytes(0x83, 0xFF, 0x16);                                               // cmp edi, 22
				code.JumpNear(0x8C, "loop");                                                // jl .loop
				code.Bytes([0xB8], options.CornerBoxPlayers);                               // mov eax, players wanted
				code.CallTo("late");                                                        // (keeps eax)
				code.JumpNear(0x82, "noLead");                                              // jb .noLead
				code.Bytes([0x0F, 0xBF, 0x14, 0x5D], sites.Score);                          // movsx edx, word [ebx*2 + goals]   (his goals)
				code.Bytes(0x89, 0xDF);                                                     // mov edi, ebx
				code.Bytes(0x83, 0xF7, 0x01);                                               // xor edi, 1
				code.Bytes([0x0F, 0xBF, 0x3C, 0x7D], sites.Score);                          // movsx edi, word [edi*2 + goals]   (the other goals)
				code.Bytes(0x39, 0xFA);                                                     // cmp edx, edi
				code.JumpNear(0x8E, "noLead");                                              // jle .noLead   (not leading)
				code.Bytes(0x40);                                                           // inc eax   (a team that leads late keeps one more back)
				code.Mark("noLead");
				code.Bytes(0x03, 0x4C, 0x24, 0x0C);                                         // add ecx, [esp+0xC]
				code.Bytes(0x39, 0xC1);                                                     // cmp ecx, eax
				code.JumpNear(0x8D, "doneD");                                               // jge .doneD   (enough in the box)
				code.Bytes(0x0F, 0xBF, 0x46, 0x14);                                         // movsx eax, word [esi+0x14]   (his attacking direction)
				code.Bytes([0x69, 0xC0], -PlaceX);                                          // imul eax, eax, -place x
				code.Bytes(0x50, 0xDB, 0x04, 0x24);                                         // push eax ; fild dword [esp]
				code.Bytes(0xD9, 0x96, 0xE0, 0x00, 0x00, 0x00);                             // fst dword [esi+0xE0]   (his position)
				code.Bytes(0xD9, 0x5E, 0x6C, 0x58);                                         // fstp dword [esi+0x6C] ; pop eax   (and his target)
				code.Bytes(0x8B, 0x96, 0xE8, 0x00, 0x00, 0x00);                             // mov edx, [esi+0xE8]   (his z, as float bits: the sign says his side)
				code.Bytes([0xB8], PlaceZ);                                                 // mov eax, place z
				code.Bytes(0x85, 0xD2);                                                     // test edx, edx
				code.Jump(0x79, "side");                                                    // jns .side
				code.Bytes(0xF7, 0xD8);                                                     // neg eax
				code.Mark("side");
				code.Bytes(0x50, 0xDB, 0x04, 0x24);                                         // push eax ; fild dword [esp]
				code.Bytes(0xD9, 0x96, 0xE8, 0x00, 0x00, 0x00);                             // fst dword [esi+0xE8]
				code.Bytes(0xD9, 0x5E, 0x70, 0x58);                                         // fstp dword [esi+0x70] ; pop eax
				code.Mark("doneD");
			}
			code.Bytes(0x83, 0xC4, 0x10);                                                   // add esp, 16
			code.Mark("done0");
			code.Bytes(0x61);                                                               // popad
			if (previous is int next2)
				code.JumpTo(next2);                                                         // jmp the box rush's cave (it replays the start)
			else
			{
				code.Bytes(0x83, 0xEC, 0x0C, 0x53, 0x55);                                   // the start, replayed: sub esp, 12 ; push ebx ; push ebp
				code.JumpTo(sites.FrameEntry + 5);                                          // jmp back
			}
			Late(code, sites);
			return code.Build();
		}

		int at = cave(Build(0).Length);
		plan.Add((at, Build(at)));
		plan.Add((sites.FrameEntry, CodeBuilder.JumpPatch(sites.FrameEntry, at, 5)));
		if (keeper)
		{
			int input = cave(KeeperInput(0, sites).Length);
			plan.Add((input, KeeperInput(input, sites)));
			plan.Add((sites.KeeperTest, CodeBuilder.JumpPatch(sites.KeeperTest, input, KeeperTestLength)));
		}
	}

	/// <summary>The length of the two id tests replaced (cmp dl,1 ; je ; cmp dl,0Ch ; je).</summary>
	public const int KeeperTestLength = 18;

	/// <summary>The cave of the input kind's keeper tests: players 1 and 12 get the keeper's input only with the keeper's role (player in esi, his id in dl).</summary>
	internal static byte[] KeeperInput(int at, CornerBoxSites sites)
	{
		var code = new CodeBuilder(at);
		int back = sites.KeeperTest + KeeperTestLength;
		code.Bytes(0x80, 0x7E, 0x10, KeeperRole);                                           // cmp byte [esi+0x10], 0   (the keeper's role)
		code.JumpNear(0x85, back);                                                          // jne back   (up as a forward: the input of the others)
		code.Bytes(0x80, 0xFA, 0x01);                                                       // cmp dl, 1
		code.JumpNear(0x84, sites.KeeperInput);                                             // je keeper input
		code.Bytes(0x80, 0xFA, 0x0C);                                                       // cmp dl, 12
		code.JumpNear(0x84, sites.KeeperInput);                                             // je keeper input
		code.JumpTo(back);                                                                  // jmp back
		return code.Build();
	}

	/// <summary>Gives the keeper whose block is at <paramref name="keeperAt"/> his role back when he is up (role 40) and the action is over: on a goal or at half-time
	/// (restart 7), when play stops (other than a corner) after his team touched the ball last, or in play when the other team carries or touched it last.</summary>
	private static void Restore(CodeBuilder code, CornerBoxSites sites, int keeperAt, int team)
	{
		string next = "rn" + team, back = "rb" + team, last = "rl" + team, stop = "rs" + team;
		code.Bytes([0x80, 0x3D], keeperAt + 0x10).Bytes(Forward);                           // cmp byte [keeper's role], 40
		code.JumpNear(0x85, next);                                                          // jne .next   (not up)
		code.Bytes([0x0F, 0xB6, 0x05], sites.RestartState);                                 // movzx eax, byte [restart]
		code.Bytes(0x3C, 0x03);                                                             // cmp al, 3
		code.JumpNear(0x84, next);                                                          // je .next   (a corner: he stays up)
		code.Bytes(0x3C, 0x07);                                                             // cmp al, 7
		code.JumpNear(0x84, back);                                                          // je .back   (a goal, half-time)
		code.Bytes(0x84, 0xC0);                                                             // test al, al
		code.JumpNear(0x85, stop);                                                          // jne .stop
		SameTeam(code, sites, sites.Carrier, keeperAt, last);                               // in play: the carrier
		code.JumpNear(0x85, back);                                                          // jne .back   (the other team has the ball)
		code.Mark(last);
		SameTeam(code, sites, sites.LastKicker, keeperAt, next);                            // the last to touch it
		code.JumpNear(0x85, back);                                                          // jne .back   (the other team touched it last)
		code.JumpTo(next);
		code.Mark(stop);
		SameTeam(code, sites, sites.LastKicker, keeperAt, next);                            // play stopped: the last to touch it
		code.JumpNear(0x85, next);                                                          // jne .next   (the other team: his team's ball, he stays)
		code.Mark(back);
		code.Bytes([0xC6, 0x05], keeperAt + 0x10).Bytes(KeeperRole);                        // mov byte [keeper's role], 0
		code.Mark(next);
	}

	/// <summary>Compares the team of the player whose id is the byte at <paramref name="id"/> with the keeper's (equal: zero flag set); jumps to
	/// <paramref name="nobody"/> when the id is not a player (0 or 0xFF). Uses eax and edx.</summary>
	private static void SameTeam(CodeBuilder code, CornerBoxSites sites, int id, int keeperAt, string nobody)
	{
		code.Bytes([0x0F, 0xB6, 0x05], id);                                                 // movzx eax, byte [id]
		code.Bytes(0x48);                                                                   // dec eax
		code.Bytes(0x83, 0xF8, 0x15);                                                       // cmp eax, 21
		code.JumpNear(0x87, nobody);                                                        // ja .nobody   (0: nobody, 0xFF: nobody)
		code.Bytes([0x69, 0xC0], 0x240);                                                    // imul eax, eax, 0x240
		code.Bytes([0x8A, 0x90], sites.Players + 0x240 + 0x12);                             // mov dl, [eax + player 1's team]
		code.Bytes([0x3A, 0x15], keeperAt + 0x12);                                          // cmp dl, [keeper's team]
	}

	/// <summary>The subroutine .late: carry clear in the last <see cref="LateSeconds"/> of the match clock of the second half (start minute 45) or of the
	/// second half of extra time (105), set otherwise. Keeps eax; the x87 stack is left as found.</summary>
	private static void Late(CodeBuilder code, CornerBoxSites sites)
	{
		code.Mark("late");
		code.Bytes(0x50);                                                                   // push eax
		code.Bytes([0x80, 0x3D], sites.StartMinute).Bytes(45);                              // cmp byte [start minute of the period], 45
		code.Jump(0x74, "clock");                                                           // je .clock
		code.Bytes([0x80, 0x3D], sites.StartMinute).Bytes(105);                             // cmp byte [start minute], 105
		code.Jump(0x75, "early");                                                           // jne .early
		code.Mark("clock");
		code.Bytes([0xDB, 0x05], sites.FramesLeft);                                         // fild dword [frames left in the period]
		code.Bytes([0xD8, 0x0D], sites.ClockRate);                                          // fmul dword [seconds of the clock per second played]
		code.Bytes([0x0F, 0xB6, 0x05], sites.FrameRate);                                    // movzx eax, byte [frames a second]
		code.Bytes([0x69, 0xC0], LateSeconds);                                              // imul eax, eax, 300
		code.Bytes(0x50, 0xDB, 0x04, 0x24, 0x58);                                           // push eax ; fild dword [esp] ; pop eax
		code.Bytes(0xDE, 0xD9, 0xDF, 0xE0, 0xF6, 0xC4, 0x01);                               // fcompp ; fnstsw ax ; test ah, 1   (set: the limit is below what is left)
		code.Jump(0x75, "early");                                                           // jnz .early
		code.Bytes(0x58, 0xF8, 0xC3);                                                       // pop eax ; clc ; ret
		code.Mark("early");
		code.Bytes(0x58, 0xF9, 0xC3);                                                       // pop eax ; stc ; ret
	}

	/// <summary>Jumps to <paramref name="notInBox"/> when the point (x at <paramref name="xAt"/>, z at <paramref name="zAt"/>) of the player in <paramref name="reg"/> (esi or ebp) is not in the box he defends (x towards his attack below -9216, |z| below 5161); falls through when he is.</summary>
	private static void InBox(CodeBuilder code, int reg, string notInBox, int xAt = 0xE0, int zAt = 0xE8)
	{
		code.Bytes(0xD9, (byte)(0x80 | reg)).Bytes(BitConverter.GetBytes(xAt));             // fld dword [reg+xAt]   (x: his place +0xE0, or his target +0x6C)
		code.Bytes(0xDE, (byte)(0x48 | reg), 0x14);                                         // fimul word [reg+0x14]   (his attacking direction: own half negative)
		code.Bytes(0xDB, 0x1C, 0x24);                                                       // fistp dword [esp]
		code.Bytes([0x81, 0x3C, 0x24], BoxEdge);                                            // cmp dword [esp], box edge
		code.JumpNear(0x8D, notInBox);                                                      // jge .notInBox
		code.Bytes(0xD9, (byte)(0x80 | reg)).Bytes(BitConverter.GetBytes(zAt));             // fld dword [reg+zAt]   (z)
		code.Bytes(0xDB, 0x5C, 0x24, 0x04);                                                 // fistp dword [esp+4]
		code.Bytes(0x8B, 0x44, 0x24, 0x04);                                                 // mov eax, [esp+4]
		code.Bytes(0x99, 0x31, 0xD0, 0x29, 0xD0);                                           // cdq ; xor eax, edx ; sub eax, edx   (|z|)
		code.Bytes([0x3D], BoxHalfWidth);                                                   // cmp eax, half the box width
		code.JumpNear(0x83, notInBox);                                                      // jae .notInBox   (also a z that is not a number)
	}

	/// <summary>Leaves in eax the height byte (cm = 148 + byte / 4) of the squad record of the player in <paramref name="reg"/>: stats + (team x 32 + slot) x 0x348 + 0x24.</summary>
	private static void Height(CodeBuilder code, int reg, int stats)
	{
		code.Bytes(0x0F, 0xB6, (byte)(0x40 | reg), 0x12);                                   // movzx eax, byte [reg+0x12]   (team)
		code.Bytes(0xC1, 0xE0, 0x05);                                                       // shl eax, 5
		code.Bytes(0x0F, 0xB6, (byte)(0x40 | (2 << 3) | reg), 0x11);                        // movzx edx, byte [reg+0x11]   (slot)
		code.Bytes(0x01, 0xD0);                                                             // add eax, edx
		code.Bytes([0x69, 0xC0], 0x348);                                                    // imul eax, eax, 0x348
		code.Bytes([0x0F, 0xB6, 0x80], stats + 0x24);                                       // movzx eax, byte [eax + stats + 0x24]
	}
}
