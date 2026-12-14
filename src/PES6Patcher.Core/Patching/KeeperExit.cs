namespace PES6Patcher.Core.Patching;

/// <summary>
/// Keeper: comes out later. The keeper's decision to go for the ball is taken when his estimated time to reach it (in frames) is above
/// the frames since the last touch of the ball; the four constants added to that estimate (6, 0x12, 0x14, 0x14, by ball phase) each drop
/// by <see cref="PatchOptions.KeeperExit"/> frames, so he decides later, both on shots and on one-on-ones.
/// </summary>
/// <remarks>
/// The estimate is built in 0x553C90 (called by the keeper's states 130 and 163): the reach time of the game's protected routine, plus one
/// constant by ball phase, plus the ball height term. Four immediate bytes, no cave, nothing else changes.
/// Measured over 8 whole CPU demo matches against the same matches without it (2026-12-14, research/patches.json: keeper-later-exit, 12
/// frames): on-target shots (ball above 14 m/s towards the goal within its posts) became goals 8 times out of 25 instead of 5 out of 43,
/// while the keeper's mean position did not change.
/// </remarks>
internal static class KeeperExit
{
	/// <summary>Adds to <paramref name="plan"/> the four lowered constants.</summary>
	internal static void Plan(KeeperExitSites sites, PatchOptions options, List<(int Va, byte[] Bytes)> plan)
	{
		if (options.KeeperExit is < PatchOptions.MinKeeperExit or > PatchOptions.MaxKeeperExit)
			throw new ArgumentOutOfRangeException(nameof(options), options.KeeperExit, null);

		byte[] game = [0x14, 0x14, 0x12, 0x06];
		for (int i = 0; i < 4; i++)
			plan.Add((sites.Immediates[i], [(byte)(game[i] - options.KeeperExit)]));
	}
}
