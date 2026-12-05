namespace PES6Patcher.Core.Patching;

/// <summary>
/// Ground passes leave the ground a little, instead of rolling like billiard balls from the kick.
/// </summary>
/// <remarks>
/// The ground pass code kicks with 0x478020(player, direction, speed EDI, height EBP, 0) (0x5A6381 in the reference build); the ball's vertical
/// speed is height x 188 (the gravity of one frame), and the game gives a ground pass a height of 0 to 4 (the ball hops about 9 units, then rolls).
/// The direction call just before the kick jumps to a cave that makes that call (with the game's height, so the direction is unchanged), then
/// raises EBP to <see cref="Height"/> when lower and multiplies EDI by <see cref="Speed"/> / 256: a ball in the air is not braked like a rolling
/// one, so a lifted pass kept more speed (0.69-0.71 of it at 0.5 s against 0.59 on the ground). EBP and EDI are not read after the kick
/// (next use: their pops). The kick's own pushes are left alone, since the physics mod of Kitserver hooks them in memory and reads EBP and EDI.
/// Every pass of this code: human and computer, ground, through and one-two passes. Validated with a pad on 2026-12-05
/// (research/patches.json: ground-pass-lift-12-soft): passes rise about 52 units (20 cm), bounce 1 to 4 times, leave at x0.89 of the game's speed.
/// </remarks>
internal static class GroundPassLift
{
	/// <summary>The lowest height of a ground pass (tried with a pad: 6 and 8 changed little, 12 was liked).</summary>
	public const byte Height = 12;

	/// <summary>The speed of a lifted pass, in 256ths of the game's.</summary>
	public const int Speed = 218;

	/// <summary>Adds to <paramref name="plan"/> the cave (placed by <paramref name="cave"/>, which takes a size) and the hook that reaches it.</summary>
	internal static void Plan(GroundPassLiftSites sites, List<(int Va, byte[] Bytes)> plan, Func<int, int> cave)
	{
		byte[] Build(int at)
		{
			var code = new CodeBuilder(at);
			code.CallTo(sites.Direction);                                                   // call direction   (with the game's height)
			code.Bytes(0x83, 0xFD, Height);                                                 // cmp ebp, height
			code.Jump(0x7D, "back");                                                        // jge .back   (already high enough: unchanged)
			code.Bytes([0xBD], Height);                                                     // mov ebp, height
			code.Bytes([0x69, 0xFF], Speed);                                                // imul edi, edi, speed
			code.Bytes(0xC1, 0xFF, 0x08);                                                   // sar edi, 8
			code.Mark("back");
			code.JumpTo(sites.Back);                                                        // jmp back   (the kick's pushes)
			return code.Build();
		}

		int at = cave(Build(0).Length);
		plan.Add((at, Build(at)));
		plan.Add((sites.Call, CodeBuilder.JumpPatch(sites.Call, at, 5)));
	}
}
