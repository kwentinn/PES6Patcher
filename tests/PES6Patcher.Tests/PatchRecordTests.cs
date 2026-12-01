using PES6Patcher.Core.Patching;
using PES6Patcher.Core;

namespace PES6Patcher.Tests;

/// <summary>The settings saved next to a patched exe, read back only while that exe is unchanged.</summary>
public class PatchRecordTests
{
    [Fact]
    public void Settings_come_back_for_the_exe_they_patched_and_not_for_another()
    {
        string folder = Directory.CreateTempSubdirectory("pes6patcher-").FullName;
        try
        {
            var game = new GameInstall(folder);
            byte[] exe = [1, 2, 3, 4];
            File.WriteAllBytes(game.Exe, exe);
            var settings = new InstallSettings(2560, 1080, false, true, 1.1, CloseDribble: true, FreeKick: true, FreeKickWeight: 70,
                ShotPower: 80, ShotAccuracy: 50, ShotAccuracyDebug: true, StickDeadZone: 8, CarrierTurn: 22, PassLead: 60, PhysicsMod: true);

            Assert.Null(PatchRecord.Load(game));                                    // nothing saved yet
            PatchRecord.Save(game, settings, exe);
            Assert.Equal(settings, PatchRecord.Load(game));
            Assert.Contains("StickDeadZone=8", File.ReadAllLines(game.PatchRecordFile));
            Assert.Contains("Speed=1.1", File.ReadAllLines(game.PatchRecordFile));

            File.WriteAllBytes(game.Exe, [1, 2, 3, 5]);                              // another exe: unknown options
            Assert.Null(PatchRecord.Load(game));

            File.WriteAllBytes(game.Exe, exe);
            File.WriteAllText(game.PatchRecordFile, "Width=abc");                    // damaged record: ignored
            Assert.Null(PatchRecord.Load(game));

            PatchRecord.Save(game, settings, exe);                                   // a bad value takes its default
            File.WriteAllText(game.PatchRecordFile, File.ReadAllText(game.PatchRecordFile).Replace("ShotPower=80", "ShotPower=x"));
            Assert.Equal(settings with { ShotPower = 100 }, PatchRecord.Load(game));
            File.WriteAllText(game.PatchRecordFile, File.ReadAllText(game.PatchRecordFile).Replace("Width=2560", "Width=abc"));
            Assert.Null(PatchRecord.Load(game));                                    // a bad required value: unknown options

            PatchRecord.Delete(game);
            Assert.False(File.Exists(game.PatchRecordFile));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

	[Fact]
	public void Shared_settings_carry_the_gameplay_options_and_leave_the_personal_ones()
	{
		string folder = Directory.CreateTempSubdirectory("pes6patcher-").FullName;
		try
		{
			string file = Path.Combine(folder, "shared.ini");
			var shared = new InstallSettings(1920, 1080, true, true, 0.8, CloseDribble: true, FreeKick: true, FreeKickWeight: 70, FreeKickDebug: true, ShotAccuracy: 40,
				StickDeadZone: 8, PassLead: 60, SkipIntro: true, PhysicsMod: true);
			PatchRecord.Export(file, shared);
			string text = File.ReadAllText(file);
			Assert.Contains("FreeKickWeight=70", text);
			Assert.DoesNotContain("Width", text);
			Assert.DoesNotContain("\nSpeed=", text);
			Assert.DoesNotContain("ExeSha256", text);
			Assert.DoesNotContain("Debug", text);                           // the test keys are not shared

			var mine = new InstallSettings(2560, 1440, false, false, 1.2, SkipIntro: false, PhysicsMod: false, Headers: 60);
			var (loaded, read, skipped) = PatchRecord.Import(file, mine);
			Assert.Equal(mine.Width, loaded.Width);                          // personal settings stay
			Assert.Equal(mine.Speed, loaded.Speed);
			Assert.Equal(mine.PhysicsMod, loaded.PhysicsMod);
			Assert.Equal(mine.SkipIntro, loaded.SkipIntro);
			Assert.False(loaded.FreeKickDebug);                                // and not loaded either
			Assert.Equal(shared with { FreeKickDebug = false, Width = 2560, Height = 1440, BorderlessWindow = false, Speed = 1.2, SkipIntro = false, PhysicsMod = false }, loaded);
			Assert.Equal(100, loaded.Headers);                               // not in the file (or at its default): the default, not my 60
			Assert.True(read > 0);
			Assert.Equal(0, skipped);

			File.WriteAllText(file, text.Replace("FreeKickWeight=70", "FreeKickWeight=x"));   // a bad value takes its default and is counted
			var (bad, _, badCount) = PatchRecord.Import(file, mine);
			Assert.Equal(PatchOptions.DefaultFreeKickWeight, bad.FreeKickWeight);
			Assert.Equal(1, badCount);

			File.WriteAllText(file, "hello");                                // not a settings file
			Assert.Throws<InvalidDataException>(() => PatchRecord.Import(file, mine));
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}
}
