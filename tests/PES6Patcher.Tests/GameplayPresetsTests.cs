using PES6Patcher.Core;
using PES6Patcher.Core.Patching;

namespace PES6Patcher.Tests;

public class GameplayPresetsTests
{
    private static readonly InstallSettings Start = new(2560, 1440, false, false, 1.1, CloseDribble: false, PhysicsMod: true, ShotPowerDebug: true);

    [Fact]
    public void Pro_is_every_option_at_the_patcher_defaults()
    {
        var pro = GameplayPresets.Apply(Start, GameplayPreset.Pro);
        Assert.True(pro.FreeDirection && pro.CloseDribble && pro.FreeKick && pro.LoftedAim);
        Assert.Equal(PatchOptions.DefaultStickDeadZone, pro.StickDeadZone);
        Assert.Equal(PatchOptions.DefaultCloseDribbleStrength, pro.CloseDribbleStrength);
        Assert.Equal(PatchOptions.DefaultShotAccuracy, pro.ShotAccuracy);
        Assert.Equal(PatchOptions.DefaultPassLead, pro.PassLead);
        Assert.Equal((PatchOptions.DefaultHeaderRise, 0), (pro.HeaderRise, pro.HeaderRiseTeams));
        Assert.Equal(PatchOptions.DefaultTackle, pro.Tackle);
        Assert.Equal(PatchOptions.DefaultDefenceLine, pro.DefenceLine);
        Assert.Equal(PatchOptions.DefaultOffBallPace, pro.OffBallPace);
        Assert.Equal((PatchOptions.DefaultSuperShot, PatchOptions.DefaultSuperShotSpeed), (pro.SuperShot, pro.SuperShotSpeed));
    }

    [Fact]
    public void The_off_ball_pace_lets_the_AI_sprint_no_less_the_less_help_the_preset_gives()
    {
        var (normal, pro, hardcore) = (Apply(GameplayPreset.Normal), Apply(GameplayPreset.Pro), Apply(GameplayPreset.Hardcore));
        Assert.True(normal.OffBallPace <= pro.OffBallPace && pro.OffBallPace < hardcore.OffBallPace);
        Assert.All(new[] { normal, pro, hardcore }, s => Assert.InRange(s.OffBallPace, PatchOptions.MinOffBallPace, PatchOptions.MaxOffBallPace));
        static InstallSettings Apply(GameplayPreset preset) => GameplayPresets.Apply(Start, preset);
    }

    [Fact]
    public void The_super_shot_is_flatter_and_faster_the_more_help_the_preset_gives()
    {
        var (normal, pro, hardcore) = (Apply(GameplayPreset.Normal), Apply(GameplayPreset.Pro), Apply(GameplayPreset.Hardcore));
        Assert.True(normal.SuperShot < pro.SuperShot && pro.SuperShot < hardcore.SuperShot);
        Assert.True(normal.SuperShotSpeed > pro.SuperShotSpeed && pro.SuperShotSpeed > hardcore.SuperShotSpeed);
        Assert.True(normal.SuperShotWeight < pro.SuperShotWeight && pro.SuperShotWeight < hardcore.SuperShotWeight);
        Assert.True(normal.SuperShotStar < pro.SuperShotStar && pro.SuperShotStar < hardcore.SuperShotStar);
        static InstallSettings Apply(GameplayPreset preset) => GameplayPresets.Apply(Start, preset);
    }

    [Fact]
    public void The_breath_and_its_cramps_are_in_Pro_and_Hardcore_only()
    {
        var (normal, pro, hardcore) = (GameplayPresets.Apply(Start with { Breath = true, Cramps = true }, GameplayPreset.Normal),
            GameplayPresets.Apply(Start, GameplayPreset.Pro), GameplayPresets.Apply(Start, GameplayPreset.Hardcore));
        Assert.False(normal.Breath || normal.Cramps);
        Assert.All(new[] { pro, hardcore }, s => Assert.True(s.Breath && s.Cramps));
        Assert.Equal((PatchOptions.DefaultBreathDrain, PatchOptions.DefaultBreathResume, PatchOptions.DefaultCrampChance, PatchOptions.DefaultCrampEnergy, PatchOptions.DefaultCrampWarning),
            (pro.BreathDrain, pro.BreathResume, pro.CrampChance, pro.CrampEnergy, pro.CrampWarning));
    }

    [Fact]
    public void A_preset_keeps_the_display_the_speed_the_physics_mod_and_the_test_keys()
    {
        var hardcore = GameplayPresets.Apply(Start, GameplayPreset.Hardcore);
        Assert.Equal((2560, 1440, 1.1, true, true), (hardcore.Width, hardcore.Height, hardcore.Speed, hardcore.PhysicsMod, hardcore.ShotPowerDebug));
    }

    [Fact]
    public void Each_preset_is_detected_and_a_changed_value_is_custom()
    {
        foreach (var preset in GameplayPresets.All)
            Assert.Equal(preset, GameplayPresets.Detect(GameplayPresets.Apply(Start, preset)));
        Assert.Null(GameplayPresets.Detect(Start));
        Assert.Null(GameplayPresets.Detect(GameplayPresets.Apply(Start, GameplayPreset.Pro) with { ShotPower = 70 }));
    }

    [Fact]
    public void Presets_stay_within_the_options_limits_and_are_buildable()
    {
        foreach (var preset in GameplayPresets.All)
        {
            var s = GameplayPresets.Apply(Start, preset);
            Assert.InRange(s.CloseDribbleStrength, PatchOptions.MinCloseDribbleStrength, PatchOptions.MaxCloseDribbleStrength);
            Assert.InRange(s.SprintTurn, PatchOptions.MinSprintTurn, PatchOptions.MaxSprintTurn);
            Assert.InRange(s.CarrierTurn, PatchOptions.MinCarrierTurn, PatchOptions.MaxCarrierTurn);
            Assert.InRange(s.FreeKickWeight, PatchOptions.MinFreeKickWeight, PatchOptions.MaxFreeKickWeight);
            Assert.InRange(s.ShotPower, PatchOptions.MinShotPower, PatchOptions.MaxShotPower - 1);
            Assert.InRange(s.ShotAccuracy, PatchOptions.MinShotAccuracy, PatchOptions.MaxShotAccuracy - 1);
            Assert.InRange(s.PassLead, PatchOptions.MinPassLead, PatchOptions.MaxPassLead - 1);
            Assert.InRange(s.HeaderRise, PatchOptions.MinHeaderRise, PatchOptions.MaxHeaderRise);
            Assert.InRange(s.SuperShot, PatchOptions.MinSuperShot, PatchOptions.MaxSuperShot);
            Assert.InRange(s.SuperShotSpeed, PatchOptions.MinSuperShotSpeed, PatchOptions.MaxSuperShotSpeed);
            Assert.InRange(s.SuperShotWeight, PatchOptions.MinSuperShotWeight, PatchOptions.MaxSuperShotWeight);
            Assert.InRange(s.SuperShotStar, PatchOptions.MinSuperShotStar, PatchOptions.MaxSuperShotStar);
        }
    }
}
