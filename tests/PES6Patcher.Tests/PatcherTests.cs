using PES6Patcher.Core;
using PES6Patcher.Core.Config;
using PES6Patcher.Core.Patching;
using Xunit.Abstractions;

namespace PES6Patcher.Tests;

/// <summary>
/// Compares the patcher's output with the files validated in game. Those files come from the
/// game and are not in the repository (research/reference, git-ignored); tests that need them
/// pass without checking anything when they are absent.
/// </summary>
public class PatcherTests(ITestOutputHelper output)
{
    private static readonly string? Reference = FindReference();

    private static string? FindReference()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "research", "reference");
            if (Directory.Exists(candidate)) return candidate;
        }
        return null;
    }

    private byte[]? Load(string relative)
    {
        var path = Reference == null ? null : Path.Combine(Reference, relative);
        if (path != null && File.Exists(path)) return File.ReadAllBytes(path);
        output.WriteLine($"Fichier de référence absent, test ignoré : {relative}");
        return null;
    }

    [Theory]
    [InlineData("PES6.orig.exe")]
    [InlineData("PES6-propatch-2006-2007.orig.exe")]
    public void Pass_gauges_hook_dispatch_kick_lead_and_hud(string fixture)
    {
        var original = Load(fixture);
        if (original == null) return;
        var sites = Assert.IsType<PassGaugeSites>(ExeLocator.LocatePassGauges(original));
        var options = new PatchOptions(256, FreeDirection: false, Display: false, PassPowerGauges: true,
            ShortPassFrames: 11, ThroughPassFrames: 27, LoftedThroughFrames: 39, PassLead: 60);
        var image = new PeImage(ExePatcher.Build(original, options));
        var section = Assert.IsType<PeSection>(image.Named(".passbar"));
        Assert.True(section.IsCode);
        var payload = PassGauges.Build(section.Va, sites, options, leadState: 0);
        Assert.Equal(payload.Entries, new[] { sites.Dispatch, sites.Kick, sites.LeadFirst, sites.LeadSecond, sites.HudRender }
            .Select(image.Rel32Target).ToArray());
        Assert.Equal(11, image.ReadInt32(payload.FrameSettings));
        Assert.Equal(27, image.ReadInt32(payload.FrameSettings + 4));
        Assert.Equal(39, image.ReadInt32(payload.FrameSettings + 8));
        Assert.Equal(60, image.ReadInt32(payload.FrameSettings + 12));
        static byte[] Hex(string text) => Convert.FromHexString(text.Replace(" ", ""));
        // a full gauge sends the through pass with triangle still held: store, cmp eax,128 / jb done / test button,triangle / jnz send
        int full = payload.Bytes.AsSpan().IndexOf(Hex("89 43 08 3D 80 00 00 00 0F 82"));
        Assert.True(full > 0);
        Assert.Equal(Hex("F7 43 04 00 10 00 00 0F 85"), payload.Bytes.AsSpan(full + 14, 9).ToArray());
        // the jnz lands on the release code: mov [ebx],esi / mov dword [ebx+12],60
        int send = full + 27 + BitConverter.ToInt32(payload.Bytes, full + 23);
        Assert.Equal(Hex("89 33 C7 43 0C 3C 00 00 00"), payload.Bytes.AsSpan(send, 9).ToArray());
    }

    [Theory]
    [InlineData("PES6.orig.exe")]
    [InlineData("PES6-propatch-2006-2007.orig.exe")]
    public void Pass_gauges_chain_to_the_existing_kick_hook_with_headers_and_free_kicks(string fixture)
    {
        var original = Load(fixture);
        if (original == null) return;
        var sites = Assert.IsType<PassGaugeSites>(ExeLocator.LocatePassGauges(original));
        var options = new PatchOptions(256, FreeDirection: false, Display: false,
            FreeKick: true, Headers: 80, PassLead: 60, PassLeadDebug: true);
        var existing = new PeImage(ExePatcher.Build(original, options));
        var image = new PeImage(ExePatcher.Build(original, options with { PassPowerGauges = true }));
        var section = Assert.IsType<PeSection>(image.Named(".passbar"));
        Assert.InRange(image.Rel32Target(sites.Kick), section.Va, section.End - 5);
        int next = existing.Rel32Target(sites.Kick);
        Assert.Single(Enumerable.Range(section.Va, section.RawSize - 4), address =>
            image.Read(address, 1)[0] == 0xE9 && image.Rel32Target(address) == next);
    }


    [Fact]
    public void Human_teams_are_learnt_from_the_d_pad_too()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var shot = ExeLocator.Locate(original).Shot!;
        Assert.Equal(0x3BCEE48, shot.HeldButtons);

        var built = ExePatcher.Build(original, new PatchOptions(398, FreeDirection: false, Display: false, ShotPower: 80));
        var image = new PeImage(built);
        int cave = image.Rel32Target(shot.KickEntry);
        // lea eax,[esi+esi*2] ; movzx ebx,byte [eax*8+held] ; and ebx,0xF0 ; jnz : the D-pad is read before the stick
        byte[] dpad = [0x8D, 0x04, 0x76, 0x0F, 0xB6, 0x1C, 0xC5, .. BitConverter.GetBytes(shot.HeldButtons), 0x81, 0xE3, 0xF0, 0x00, 0x00, 0x00, 0x75];
        Assert.True(built.AsSpan(image.Offset(cave), 200).IndexOf(dpad) >= 0);
    }

    [Theory]
    [InlineData(398, "PES6_v6_16x9.exe")]
    [InlineData(796, "PES6_v6_32x9.exe")]
    public void Build_matches_the_exe_validated_in_game(int half, string validated)
    {
        var original = Load("PES6.orig.exe");
        var expected = Load(validated);
        if (original == null || expected == null) return;

        Assert.True(ExePatcher.IsSupported(original));
        var built = ExePatcher.Build(original, new PatchOptions(half, FreeDirection: true), avoidNemesis: false);

        // since 1.5, the free direction also hooks the kick relay (dribble touches): the rest is v6
        AssertSameExceptKickRelay(expected, built, CodeCaves.KickRelaySize(direction: true, closeDribble: false));
    }

    [Fact]
    public void No_cave_goes_in_the_padding_Nemesis_writes_to()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        // the most code: every fix and the test keys
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true, FreeKick: true, FreeKickDebug: true,
            ShotPower: 80, ShotPowerDebug: true, ShotAccuracy: 50, ShotAccuracyDebug: true, Spread: 20, SpreadDebug: true,
            SpeedGap: 300, SpeedGapDebug: true, SprintTurn: 90, SprintTurnDebug: true, Tackle: 180, TackleDebug: true, LobPower: 70,
            LoftedAim: true, PassLead: 60, PassLeadDebug: true, StickDeadZone: 18, CarrierTurn: 22, CloseDribbleStrength: 125,
            CloseDribbleStrengthDebug: true, AccelerationGap: true, HeaderRise: 100, PressSpeed: 80, HeaderPass: 50, PassAimDelay: 150, DefenceLine: 50, SuperShot: 32,
            SuperShotDebug: true, OffBallPace: 200, PassPowerGauges: true, ForwardRuns: true, ShotGaugeSpeed: 75, CentralWidth: 140, FullbackWidth: 85, MarkingWidth: 70, ManualShots: 35, StrideWindow: true, StrongerCurve: true, FreeKickPower: true, AiDribble: true, RefereeLadder: true, RefereeBoxCut: true, PenaltyYellow: true, GroundPassCurve: true, FiveSubstitutions: true, FastTiring: true, GroundPassLift: true, BoxRush: true, StrideTurns: true, BallPush: true, StickSkills: true, BodyBalance: true, CounterLongBall: true, BallHit: true, Handball: true, PressingStrategy: true, HandballLenient: true, Breath: true, Cramps: true, CornerBox: true, CornerKeeper: true, InsideFootShots: true);
        var image = new PeImage(original);
        var saved = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            foreach (var culture in Loc.Languages)   // the test key texts are in the UI language
            {
                System.Globalization.CultureInfo.CurrentUICulture = culture;
                foreach (var built in new[] { ExePatcher.Build(original, options with { Vibration = true }), ExePatcher.Build(original, new PatchOptions(398, FreeDirection: true)) })
                    foreach (var (start, length) in CaveAllocator.Nemesis)
                        Assert.True(original.AsSpan(image.Offset(start), length).SequenceEqual(built.AsSpan(image.Offset(start), length)),
                            $"{culture.Name}: 0x{start:X} changed");
            }
        }
        finally { System.Globalization.CultureInfo.CurrentUICulture = saved; }
    }

    /// <summary>
    /// <paramref name="built"/> equals <paramref name="expected"/> except the kick relay entry (jmp cave ; nop),
    /// its cave of <paramref name="caveSize"/> bytes and, with close dribbling, the switch message cave
    /// (in 0xCC padding) and the .rdata write permission (F1 switch). Returns the relay cave's file offset.
    /// </summary>
    private static int AssertSameExceptKickRelay(byte[] expected, byte[] built, int caveSize)
    {
        var image = new PeImage(built);
        int relay = image.Offset(KickRelay);
        Assert.Equal(0xE9, built[relay]);
        Assert.Equal(0x90, built[relay + 5]);
        int cave = image.Offset(KickRelay + 5 + BitConverter.ToInt32(built, relay + 1));
        int rdataWrite = RdataFlagsOffset(built) + 3;   // high byte of the characteristics
        var diff = Enumerable.Range(0, built.Length)
            .Where(i => built[i] != expected[i] && !(i >= relay && i < relay + 6) && !(i >= cave && i < cave + caveSize) && i != rdataWrite
                && expected[i] != 0xCC)
            .Take(10).ToList();
        Assert.True(diff.Count == 0, "Octets différents aux offsets : " + string.Join(", ", diff.Select(i => $"0x{i:X}")));
        return cave;
    }

    /// <summary>File offset of the .rdata section header's characteristics.</summary>
    private static int RdataFlagsOffset(byte[] exe)
    {
        int pe = BitConverter.ToInt32(exe, 0x3C), table = pe + 24 + BitConverter.ToUInt16(exe, pe + 20);
        for (int s = table; ; s += 40)
            if (System.Text.Encoding.ASCII.GetString(exe, s, 6) == ".rdata") return s + 36;
    }

    private const int KickRelay = 0x4781F0;
    private static readonly int[] RunTouches = [0x5AF6D3, 0x5AF0CF, 0x5ADEC6, 0x5B0D65, 0x5B07A5];
    private static readonly int[] SprintTouches = [0x5AFB40, 0x5AFE6D];

    [Fact]
    public void Build_without_free_direction_leaves_the_direction_code_untouched()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var built = ExePatcher.Build(original, new PatchOptions(398, FreeDirection: false));
        var image = new PeImage(original);
        int entry = image.Offset(0x4B27E0), threshold = image.Offset(0x5AF3CF);
        Assert.Equal(original.AsSpan(entry, 7).ToArray(), built.AsSpan(entry, 7).ToArray());
        Assert.Equal(original[threshold], built[threshold]);
    }

    [Fact]
    public void Gameplay_only_build_leaves_the_display_code_untouched_and_is_detected_as_patched()
    {
        var original = Load("PES6.orig.exe");
        var full = Load("PES6_v6_16x9.exe");
        if (original == null || full == null) return;

        var built = ExePatcher.Build(original, new PatchOptions(398, FreeDirection: true, Display: false));
        var image = new PeImage(original);
        int widthGetter = image.Offset(0x8744F0), entry = image.Offset(0x4B27E0), threshold = image.Offset(0x5AF3CF);
        Assert.Equal(original.AsSpan(widthGetter, 6).ToArray(), built.AsSpan(widthGetter, 6).ToArray());
        Assert.NotEqual(original.AsSpan(entry, 7).ToArray(), built.AsSpan(entry, 7).ToArray());
        Assert.Equal(0x0C, built[threshold]);

        var report = ExePatcher.Analyze(built);
        Assert.True(report.AlreadyPatched);
        Assert.False(ExePatcher.IsSupported(built));
        Assert.Throws<InvalidOperationException>(() => ExePatcher.Build(built, new PatchOptions(398, true)));
    }

    [Fact]
    public void Free_direction_is_available_even_when_the_display_fix_is_not()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var altered = (byte[])original.Clone();
        altered[new PeImage(original).Offset(0x40D740)] ^= 0xFF;   // clip function entry
        var report = ExePatcher.Analyze(altered);
        Assert.False(report.Display);
        Assert.True(report.FreeDirection);
        Assert.True(ExePatcher.IsSupported(altered));
        ExePatcher.Build(altered, new PatchOptions(398, FreeDirection: true, Display: false));
    }

    [Fact]
    public void Close_dribble_hooks_only_the_kick_relay_and_adds_its_cave()
    {
        var original = Load("PES6.orig.exe");
        var v6 = Load("PES6_v6_16x9.exe");
        if (original == null || v6 == null) return;

        Assert.True(ExePatcher.Analyze(original).CloseDribble);
        var built = ExePatcher.Build(original, new PatchOptions(398, FreeDirection: true, CloseDribble: true), avoidNemesis: false);

        // everything else is the v6 build; after the direction part, the cave compares the return
        // address with the 7 dribble touches
        int cave = AssertSameExceptKickRelay(v6, built, CodeCaves.KickRelaySize(direction: true, closeDribble: true));
        int[] touches = [.. RunTouches, .. SprintTouches];
        for (int k = 0; k < touches.Length; k++)
        {
            int at = cave + CodeCaves.RelayDirectionSize + CloseDribbleSwitchSize + 3 + 7 * k;
            Assert.Equal(0x3D, built[at]);
            Assert.Equal(touches[k], BitConverter.ToInt32(built, at + 1));
        }

        // the reduction reads the player's dribble accuracy (0x3BCF5B2 in the reference build; 0x3BCF5C0, read by the game there, is the technique)
        byte[] read = [0x8B, 0x80, .. BitConverter.GetBytes(0x3BCF5B2), 0x83, 0xE0, 0x7F];
        int size = CodeCaves.KickRelaySize(direction: true, closeDribble: true);
        Assert.True(built.AsSpan(cave, size).IndexOf(read) >= 0);

        // a touch turning 45 degrees or more from the player's run goes to the game's touch: the turn check validated at the pad on
        // 2026-12-06 (research/patches.json: close-dribble-turns), jae to the replayed bytes, then the scaling as before
        byte[] turn = [0x8B, 0x44, 0x24, 0x04, 0x0F, 0xB7, 0x50, 0x28, 0x0F, 0xB7, 0x44, 0x24, 0x08, 0x2B, 0xC2, 0x0F, 0xBF, 0xC0,
            0x99, 0x33, 0xC2, 0x2B, 0xC2, 0x3D, 0x00, 0x20, 0x00, 0x00, 0x73];
        int check = built.AsSpan(cave, size).IndexOf(turn);
        Assert.True(check >= 0);
        int target = cave + check + turn.Length + 1 + (sbyte)built[cave + check + turn.Length];
        Assert.Equal(new byte[] { 0x8B, 0x4C, 0x24, 0x0C, 0x8B, 0xC1, 0xE9 }, built.AsSpan(target, 7).ToArray());
        Assert.Equal(new byte[] { 0x8B, 0x44, 0x24, 0x04, 0x0F, 0xB6, 0x50, 0x12 }, built.AsSpan(cave + check + turn.Length + 1, 8).ToArray());

        var report = ExePatcher.Analyze(built);
        Assert.True(report.AlreadyPatched);
    }

    [Fact]
    public void Close_dribble_message_off_draws_nothing_and_registers_no_Kitserver_hook()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true);
        var on = ExePatcher.Build(original, options, avoidNemesis: false);
        var off = ExePatcher.Build(original, options with { CloseDribbleMessage = false }, avoidNemesis: false);

        byte[] Ascii(string s) => [.. System.Text.Encoding.ASCII.GetBytes(s), 0];
        Assert.True(on.AsSpan().IndexOf(Ascii("kload.dll")) >= 0);
        Assert.True(on.AsSpan().IndexOf(Ascii(ExePatcher.Ascii(Loc.T("Overlay.CloseDribbleOn")))) >= 0);
        Assert.True(off.AsSpan().IndexOf(Ascii("kload.dll")) < 0);
        Assert.True(off.AsSpan().IndexOf(Ascii(ExePatcher.Ascii(Loc.T("Overlay.CloseDribbleOn")))) < 0);

        // the set-up only marks itself done (mov byte [state + 1],1 ; ret), so the relay keeps reading F1 itself
        int state = ExeLocator.Locate(original).Dribble!.SwitchState;
        Assert.True(off.AsSpan().IndexOf(CodeCaves.SwitchSetUpSilent(ExeLocator.Locate(original).Dribble!)) >= 0);
        Assert.Equal((byte[])[0xC6, 0x05, .. BitConverter.GetBytes(state + 1), 0x01, 0xC3], CodeCaves.SwitchSetUpSilent(ExeLocator.Locate(original).Dribble!));
    }

    [Fact]
    public void Close_dribble_strength_scales_the_reduction_and_F10_reads_it_at_run_time()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true);
        int size = CodeCaves.KickRelaySize(direction: true, closeDribble: true);
        int cave = AssertSameExceptKickRelay(ExePatcher.Build(original, options), ExePatcher.Build(original, options with { CloseDribbleStrength = 200 }), size);

        // imul eax,eax,strength ; imul dword [esp+0xC] ; mov ecx,16*30*100
        byte[] Scale(int strength) => [0x69, 0xC0, .. BitConverter.GetBytes(strength), 0xF7, 0x6C, 0x24, 0x0C, 0xB9, .. BitConverter.GetBytes(48000)];
        var image = new PeImage(ExePatcher.Build(original, options with { CloseDribbleStrength = 200 }));
        Assert.True(image.Bytes.AsSpan(cave, size).IndexOf(Scale(200)) >= 0);
        var game = new PeImage(ExePatcher.Build(original, options));
        Assert.True(game.Bytes.AsSpan(cave, size).IndexOf(Scale(100)) >= 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { CloseDribbleStrength = 225 }));

        // F10: the cave reads the strength word in the close dribbling switch state, the test keys know the key
        var debug = new PeImage(ExePatcher.Build(original, options with { CloseDribbleStrength = 150, CloseDribbleStrengthDebug = true }));
        int debugSize = CodeCaves.KickRelaySize(direction: true, closeDribble: true, strengthKey: true);
        var (_, _, dribble, _, _, _, _, _) = ExeLocator.Locate(original);
        int state = dribble!.SwitchState + 12;
        byte[] read = [0x0F, 0xB7, 0x0D, .. BitConverter.GetBytes(state), 0x85, 0xC9, 0x75, 0x05, 0xB9, .. BitConverter.GetBytes(150)];
        Assert.True(debug.Bytes.AsSpan(cave, debugSize).IndexOf(read) >= 0);
        byte[] key = [0x6A, CodeCaves.CloseDribbleStrengthKey, 0xFF, 0x15];   // push VK_F10 ; call [GetAsyncKeyState]
        Assert.True(debug.Bytes.AsSpan().IndexOf(key) >= 0);
    }

    [Fact]
    public void Acceleration_gap_halves_the_divisor_of_the_acceleration_stat_everywhere()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).AccelerationGap);
        var sites = ExeLocator.LocateAcceleration(original)!;
        Assert.Equal(0x3BCF5AF, sites.Stat);   // found in game: the byte after the top speed
        Assert.Equal(55, sites.Shifts.Length);
        Assert.Contains(0x4C20C4 + 28, sites.Shifts);   // sprinting with the ball: sar edx,2 at 0x4C20DE

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { AccelerationGap = true });
        var image = new PeImage(with);
        var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
        Assert.Equal(sites.Shifts.Select(image.Offset).Order(), changed);
        Assert.All(sites.Shifts, s => Assert.Equal((0xC1, 0xFA, 1), (with[image.Offset(s) - 2], with[image.Offset(s) - 1], with[image.Offset(s)])));
    }

    [Fact]
    public void Five_substitutions_changes_only_the_limit_of_a_competition_match()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).FiveSubstitutions);
        Assert.Equal(0x6B78AE, ExeLocator.LocateSubstitutions(original)!.Limit);   // the immediate of mov byte [0x3BE0953],3 at 0x6B78A8

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var built = ExePatcher.Build(original, options with { FiveSubstitutions = true });
        var image = new PeImage(built);

        // validated in game on 2026-12-04 (research/patches.json: five-subs): C6 05 53 09 BE 03 03 -> ... 05, five substitutions in a competition match
        Assert.Equal([0xC6, 0x05, 0x53, 0x09, 0xBE, 0x03, 0x05], image.Read(0x6B78A8, 7));
        var changed = Enumerable.Range(0, built.Length).Where(i => built[i] != without[i]).ToList();
        Assert.Equal([image.Offset(0x6B78AE)], changed);
    }

    [Fact]
    public void Keeper_exit_lowers_the_four_reach_time_constants_of_the_keepers_decision()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).KeeperExit);
        var sites = ExeLocator.LocateKeeperExit(original)!;
        // add eax,0x14 / lea eax,[ecx+eax+0x14] / lea eax,[ecx+eax+0x12] / add eax,6 in the keeper's decision 0x553C90
        Assert.Equal([0x553CDA, 0x553CE4, 0x553D06, 0x553D10], sites.Immediates);
        Assert.Equal([0x14, 0x14, 0x12, 0x06], sites.Immediates.Select(a => (int)new PeImage(original).Read(a, 1)[0]));

        // validated in game on 2026-12-14 (research/patches.json: keeper-later-exit): 12 frames -> 8, 8, 6, -6
        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true, KeeperExit: 12);
        var image = new PeImage(ExePatcher.Build(original, options));
        Assert.Equal([0x08, 0x08, 0x06, 0xFA], sites.Immediates.Select(a => (int)image.Read(a, 1)[0]));

        // nothing else of that decision changes
        var without = ExePatcher.Build(original, options with { KeeperExit = 0 });
        var built = ExePatcher.Build(original, options);
        var changed = Enumerable.Range(0, without.Length).Where(i => without[i] != built[i]).ToList();
        Assert.Equal(sites.Immediates.Select(a => new PeImage(without).Offset(a)).Order(), changed);

        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { KeeperExit = PatchOptions.MaxKeeperExit + 1 }));
    }

    [Fact]
    public void Fast_tiring_hooks_the_scaling_of_an_energy_loss()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).FastTiring);
        var sites = ExeLocator.LocateFastTiring(original)!;
        Assert.Equal((0x4B9315, 0x4B931B, 0x3BCF5AE), (sites.Scale, sites.Back, sites.TopSpeed));   // lea ecx,[edi+0x64] ; imul ecx,ebx in the energy drain 0x4B92A0; stats 0x3BCF5A8 + 6

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true, FastTiring: true);
        var image = new PeImage(ExePatcher.Build(original, options));
        var hook = image.Read(0x4B9315, 6);
        Assert.Equal(0xE9, hook[0]);
        Assert.Equal(0x90, hook[5]);
        int cave = 0x4B931A + BitConverter.ToInt32(hook, 1);

        // validated in game on 2026-12-04 (research/patches.json: energy-drain-k4), up to the jump back
        byte[] validated = [0x0F, 0xB6, 0x46, 0x12, 0xC1, 0xE0, 0x05, 0x0F, 0xB6, 0x56, 0x11, 0x03, 0xC2, 0x69, 0xC0, 0x48, 0x03, 0x00, 0x00,
            0x0F, 0xB6, 0x80, 0xAE, 0xF5, 0xBC, 0x03, 0x83, 0xE0, 0x7F, 0x83, 0xE8, 0x4B, 0x7F, 0x02, 0x33, 0xC0, 0x6B, 0xC0, 0x04,
            0x8D, 0x4C, 0x07, 0x64, 0x0F, 0xAF, 0xCB];
        Assert.Equal(validated, image.Read(cave, validated.Length));
        Assert.Equal(0xE9, image.Read(cave + validated.Length, 1)[0]);
        Assert.Equal(0x4B931B, cave + validated.Length + 5 + image.ReadInt32(cave + validated.Length + 1));

        // the setting is the imul's immediate; out of its range it throws
        var two = new PeImage(ExePatcher.Build(original, options with { FastTiringPercent = 2 }));
        int caveTwo = 0x4B931A + two.ReadInt32(0x4B9316);
        Assert.Equal([0x6B, 0xC0, 0x02], two.Read(caveTwo + 36, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { FastTiringPercent = PatchOptions.MinFastTiring - 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { FastTiringPercent = PatchOptions.MaxFastTiring + 1 }));
    }

    [Fact]
    public void Ground_pass_lift_raises_the_height_of_the_ground_pass_kick()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).GroundPassLift);
        var sites = ExeLocator.LocateGroundPassLift(original)!;
        Assert.Equal((0x5A6376, 0x5B7BC0, 0x5A637B), (sites.Call, sites.Direction, sites.Back));   // call direction, then the kick's pushes (kick at 0x5A6381)

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true, GroundPassLift: true);
        var image = new PeImage(ExePatcher.Build(original, options));
        Assert.Equal(0xE9, image.Read(0x5A6376, 1)[0]);
        int cave = image.Rel32Target(0x5A6376);
        Assert.Equal(0x5B7BC0, image.Rel32Target(cave));

        // validated in game on 2026-12-05 (research/patches.json: ground-pass-lift-12-soft), between the call and the jump back
        byte[] validated = [0x83, 0xFD, 0x0C, 0x7D, 0x0E, 0xBD, 0x0C, 0x00, 0x00, 0x00, 0x69, 0xFF, 0xDA, 0x00, 0x00, 0x00, 0xC1, 0xFF, 0x08];
        Assert.Equal(validated, image.Read(cave + 5, validated.Length));
        Assert.Equal(0xE9, image.Read(cave + 5 + validated.Length, 1)[0]);
        Assert.Equal(0x5A637B, image.Rel32Target(cave + 5 + validated.Length));

        // with the curved ground passes, which hook the same code nearby, both hooks are in place
        var both = new PeImage(ExePatcher.Build(original, options with { GroundPassCurve = true }));
        Assert.Equal(0x5B7BC0, both.Rel32Target(both.Rel32Target(0x5A6376)));
        Assert.Equal(0xE9, both.Read(0x5A6399, 1)[0]);
        Assert.Equal(0xE9, both.Read(0x5A632C, 1)[0]);
    }

    [Fact]
    public void Corner_box_hooks_the_state_7_start_and_chains_the_box_rush()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).CornerBox);
        var sites = ExeLocator.LocateCornerBox(original)!;
        Assert.Equal((0x54F8A0, 0x3BE0AA4, 0xBCCE94, 0x3BDC980, 0x3BCF5A8, 0x3A873A0), (sites.FrameEntry, sites.RestartState, sites.Ball, sites.Players, sites.Stats, sites.Score));
        Assert.Equal((0x3BE098C, 0x3BE147C, 0x3BE12A4, 0x3BE1480), (sites.FramesLeft, sites.ClockRate, sites.FrameRate, sites.StartMinute));
        Assert.Equal((0x3BE09CC, 0x3BE0999, 0x471775, 0x471890), (sites.Carrier, sites.LastKicker, sites.KeeperTest, sites.KeeperInput));

        // alone: the start of the state-7 routine (sub esp,12 ; push ebx ; push ebp) goes to the cave, which replays it and jumps back
        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true, CornerBox: true, CornerKeeper: true);
        var image = new PeImage(ExePatcher.Build(original, options));
        Assert.Equal(0xE9, image.Read(0x54F8A0, 1)[0]);
        int cave = image.Rel32Target(0x54F8A0);
        byte[] tail = [0x61, 0x83, 0xEC, 0x0C, 0x53, 0x55, 0xE9];
        var bytes = image.Read(cave, 2048);
        int popad = bytes.AsSpan().IndexOf(tail);
        Assert.True(popad > 200 && popad < 2048);
        Assert.Equal([0x60, 0x8B, 0x74, 0x24, 0x24, 0x80, 0x3D], image.Read(cave, 7));   // pushad ; mov esi,[esp+0x24] ; cmp byte [restart],3
        Assert.Equal(0x54F8A5, image.Rel32Target(cave + popad + 6));
        var body = image.Read(cave, popad);
        Assert.Equal(-1, body.AsSpan().IndexOf(BitConverter.GetBytes(0x3A87258)));           // the frame counter of the whole match is not read
        // each keeper's score is read by his team byte, not by his block (the blocks change teams at half-time)
        foreach (int keeper in new[] { 0x3BDC980 + 0x240, 0x3BDC980 + 0x240 * 12 })
            Assert.True(body.AsSpan().IndexOf((byte[])[0x0F, 0xB6, 0x15, .. BitConverter.GetBytes(keeper + 0x12), 0x0F, 0xBF, 0x04, 0x55, .. BitConverter.GetBytes(0x3A873A0), 0x83, 0xF2, 0x01, 0x66, 0x3B, 0x04, 0x55]) > 0);
        // late: the subroutine after the jump back, validated in game on 2026-12-24 (research/patches.json: keeper-late)
        byte[] late =
        [
            0x50, 0x80, 0x3D, 0x80, 0x14, 0xBE, 0x03, 0x2D, 0x74, 0x09, 0x80, 0x3D, 0x80, 0x14, 0xBE, 0x03, 0x69, 0x75, 0x2A,
            0xDB, 0x05, 0x8C, 0x09, 0xBE, 0x03, 0xD8, 0x0D, 0x7C, 0x14, 0xBE, 0x03, 0x0F, 0xB6, 0x05, 0xA4, 0x12, 0xBE, 0x03,
            0x69, 0xC0, 0x2C, 0x01, 0x00, 0x00, 0x50, 0xDB, 0x04, 0x24, 0x58, 0xDE, 0xD9, 0xDF, 0xE0, 0xF6, 0xC4, 0x01, 0x75, 0x03,
            0x58, 0xF8, 0xC3, 0x58, 0xF9, 0xC3,
        ];
        Assert.Equal(late, image.Read(cave + popad + 11, late.Length));
        // and it is called three times: each keeper and the extra man of a leading team
        int CallsTo(int target) => Enumerable.Range(0, popad - 4).Count(i => body[i] == 0xE8 && cave + i + 5 + BitConverter.ToInt32(body, i + 1) == target);
        Assert.Equal(3, CallsTo(cave + popad + 11));
        Assert.Equal(-1, body.AsSpan().IndexOf(BitConverter.GetBytes(0x3BE09E7)));           // the defending bytes, stale when a corner starts, are not read
        Assert.True(body.AsSpan().IndexOf(new byte[] { 0x33, 0x41, 0x10, 0x0F, 0x88 }) > 0);   // the ball's side says which keeper (xor eax,[ecx+0x10] ; js)
        Assert.True(body.AsSpan().IndexOf(new byte[] { 0x33, 0x41, 0x10, 0x0F, 0x89 }) > 0);   // and which players (xor eax,[ecx+0x10] ; jns)
        Assert.True(body.AsSpan().IndexOf(new byte[] { 0x8B, 0x86, 0xE0, 0x00, 0x00, 0x00, 0x89, 0x46, 0x6C }) > 0);   // a player in the box whose target is outside gets his place as target (no walking out and being sent back)

        // the keeper up is made a forward (role 40) and held at 11900, place and target; he gets role 0 back when the action is over
        foreach (int keeper in new[] { 0x3BDC980 + 0x240, 0x3BDC980 + 0x240 * 12 })
        {
            Assert.True(body.AsSpan().IndexOf((byte[])[0xC6, 0x05, .. BitConverter.GetBytes(keeper + 0x10), 40]) > 0);
            Assert.True(body.AsSpan().IndexOf((byte[])[0xC6, 0x05, .. BitConverter.GetBytes(keeper + 0x10), 0]) > 0);
            Assert.True(body.AsSpan().IndexOf((byte[])[0xD9, 0x1D, .. BitConverter.GetBytes(keeper + 0x6C)]) > 0);
            Assert.True(body.AsSpan().IndexOf((byte[])[0x3A, 0x15, .. BitConverter.GetBytes(keeper + 0x12)]) > 0);   // the carrier's or last kicker's team against his
        }
        Assert.True(body.AsSpan().IndexOf((byte[])[0x69, 0xC0, .. BitConverter.GetBytes(11900)]) > 0);
        Assert.True(body.AsSpan().IndexOf((byte[])[0x0F, 0xB6, 0x05, .. BitConverter.GetBytes(0x3BE09CC)]) > 0);
        Assert.True(body.AsSpan().IndexOf((byte[])[0x0F, 0xB6, 0x05, .. BitConverter.GetBytes(0x3BE0999)]) > 0);

        // the input kind's two id tests (cmp dl,1 ; je ; cmp dl,0Ch ; je) go to a cave that lets only role 0 through to the keeper's input,
        // validated in game on 2026-12-24 (research/logs/2026-12-24-keeper-late/gkinput.py)
        Assert.Equal(0xE9, image.Read(0x471775, 1)[0]);
        Assert.Equal(Enumerable.Repeat((byte)0x90, 13), image.Read(0x47177A, 13));
        int input = image.Rel32Target(0x471775);
        Assert.Equal([0x80, 0x7E, 0x10, 0x00, 0x0F, 0x85], image.Read(input, 6));
        Assert.Equal(0x471787, input + 10 + BitConverter.ToInt32(image.Read(input + 6, 4)));
        Assert.Equal([0x80, 0xFA, 0x01, 0x0F, 0x84], image.Read(input + 10, 5));
        Assert.Equal(0x471890, input + 19 + BitConverter.ToInt32(image.Read(input + 15, 4)));
        Assert.Equal([0x80, 0xFA, 0x0C, 0x0F, 0x84], image.Read(input + 19, 5));
        Assert.Equal(0x471890, input + 28 + BitConverter.ToInt32(image.Read(input + 24, 4)));
        Assert.Equal((0xE9, 0x471787), (image.Read(input + 28, 1)[0], image.Rel32Target(input + 28)));

        // the number of players wanted is an immediate; the keeper part goes with its option
        var nine = ExePatcher.Build(original, options with { CornerBoxPlayers = 9 });
        var nineBody = new PeImage(nine).Read(new PeImage(nine).Rel32Target(0x54F8A0), popad);
        Assert.Equal(1, Enumerable.Range(0, body.Length).Count(i => body[i] != nineBody[i]));
        var defenceOnly = new PeImage(ExePatcher.Build(original, options with { CornerKeeper = false }));
        Assert.True(defenceOnly.Read(defenceOnly.Rel32Target(0x54F8A0), 2048).AsSpan().IndexOf(tail) < popad);
        Assert.Equal(original.AsSpan(new PeImage(original).Offset(0x471775), 18).ToArray(), defenceOnly.Read(0x471775, 18));   // the input is the keeper option's
        var keeperOnly = new PeImage(ExePatcher.Build(original, options with { CornerBox = false }));
        Assert.True(keeperOnly.Read(keeperOnly.Rel32Target(0x54F8A0), 2048).AsSpan().IndexOf(tail) < popad);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { CornerBoxPlayers = PatchOptions.MinCornerBoxPlayers - 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { CornerBoxPlayers = PatchOptions.MaxCornerBoxPlayers + 1 }));

        // with the box rush, which hooks the same start: the corner cave runs first, then goes on to the box rush's cave (which replays the start)
        var rush = new PeImage(ExePatcher.Build(original, options with { BoxRush = true }));
        var rushAlone = new PeImage(ExePatcher.Build(original, options with { CornerBox = false, CornerKeeper = false, BoxRush = true }));
        int rushCave = rushAlone.Rel32Target(0x54F8A0);
        int corner = rush.Rel32Target(0x54F8A0);
        Assert.NotEqual(rushCave, corner);
        Assert.Equal(0x61, rush.Read(corner + popad, 1)[0]);
        Assert.Equal((0xE9, rushCave), (rush.Read(corner + popad + 1, 1)[0], rush.Rel32Target(corner + popad + 1)));
    }

    [Fact]
    public void Box_rush_sends_the_forwards_and_attacking_midfielders_to_the_posts_on_wing_attacks()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).BoxRush);
        var sites = ExeLocator.LocateBoxRush(original)!;
        Assert.Equal((0x4C9DC0, 0x3BE0AA4, 0x3BE09E7, 0xBCCE94, 0x3BE0A10, 0x3BE0A6E, 0x54F8A0), (sites.Entry, sites.RestartState, sites.OtherSideHasBall, sites.Ball, sites.OffsideLine, sites.AttackLevel, sites.FrameEntry));

        // alone: the place setter's start jumps to the cave, which replays that start (push esi ; mov esi,[esp+8]) and jumps back
        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true, BoxRush: true);
        var image = new PeImage(ExePatcher.Build(original, options));
        Assert.Equal(0xE9, image.Read(0x4C9DC0, 1)[0]);
        int cave = image.Rel32Target(0x4C9DC0);

        // the body (pushad ... popad), then the start replayed: push esi ; mov esi,[esp+8] ; jmp back
        byte[] tail = [0x61, 0x56, 0x8B, 0x74, 0x24, 0x08, 0xE9];
        var bytes = image.Read(cave, 700);
        int popad = bytes.AsSpan().IndexOf(tail);
        Assert.True(popad > 200 && popad < 600);
        Assert.Equal([0x60, 0x8B, 0x74, 0x24, 0x24, 0x80, 0x7E, 0x16, 0x07], image.Read(cave, 9));   // pushad ; mov esi,[esp+0x24] ; cmp byte [esi+0x16],7
        Assert.Equal(0x4C9DC5, image.Rel32Target(cave + popad + 6));
        var body = image.Read(cave, popad + 1);
        // the defender clamp: mov dword [esp+0xC], 8960 (the edge of the box), and the guard against a z that is not a number (test edx,edx ; js) before its width test
        Assert.True(body.AsSpan().IndexOf(new byte[] { 0xC7, 0x44, 0x24, 0x0C, 0x00, 0x23, 0x00, 0x00 }) > 0);
        Assert.True(body.AsSpan().IndexOf(new byte[] { 0x85, 0xD2, 0x0F, 0x88 }) > 0);

        // every frame: the start of the state-7 routine jumps to a cave that builds a fake call frame from the player's place (+0x6C/+0x70), runs the same body,
        // writes the place back, and replays the start
        Assert.Equal(0xE9, image.Read(0x54F8A0, 1)[0]);
        int frame = image.Rel32Target(0x54F8A0);
        byte[] prologue = [0x8B, 0x44, 0x24, 0x04, 0xFF, 0x70, 0x70, 0xFF, 0x70, 0x6C, 0x50, 0x6A, 0x00];
        Assert.Equal(prologue, image.Read(frame, prologue.Length));
        Assert.Equal(body, image.Read(frame + prologue.Length, body.Length));
        byte[] epilogue = [0x8B, 0x44, 0x24, 0x04, 0x8B, 0x4C, 0x24, 0x08, 0x89, 0x48, 0x6C, 0x8B, 0x4C, 0x24, 0x0C, 0x89, 0x48, 0x70, 0x83, 0xC4, 0x10, 0x83, 0xEC, 0x0C, 0x53, 0x55, 0xE9];
        int end = frame + prologue.Length + body.Length;
        Assert.Equal(epilogue, image.Read(end, epilogue.Length));
        Assert.Equal(0x54F8A5, image.Rel32Target(end + epilogue.Length - 1));

        // with the spread, which hooks the same start: the box rush runs first, then goes on to the spread's cave
        var spread = new PeImage(ExePatcher.Build(original, options with { Spread = 20 }));
        var alone = new PeImage(ExePatcher.Build(original, options with { BoxRush = false, Spread = 20 }));
        int spreadCave = alone.Rel32Target(0x4C9DC0);
        int both = spread.Rel32Target(0x4C9DC0);
        Assert.NotEqual(spreadCave, both);
        Assert.Equal(body, spread.Read(both, body.Length));
        Assert.Equal(spreadCave, spread.Rel32Target(both + body.Length));
    }

    [Fact]
    public void Stride_turns_take_the_turns_of_70_to_112_degrees_the_quick_way_behind_a_wider_frame_10_gate()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).StrideTurns);
        var sites = ExeLocator.LocateStrideTurns(original)!;
        Assert.Equal((0x4DD219, 0xB8ADFC, 0x4E2824, 0x4DD235, 0x4DF279, 0x4DFD8A), (sites.Gate, sites.Ten, sites.IndexTable, sites.Continue, sites.Exit, sites.Threshold));

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        var without = new PeImage(ExePatcher.Build(original, options));
        Assert.Equal([0xD9, 0x42, 0x38, 0xD8, 0x1D], without.Read(0x4DD219, 5));
        Assert.Equal([0x32], without.Read(0x4DFD8A, 1));

        var image = new PeImage(ExePatcher.Build(original, options with { StrideTurns = true }));
        Assert.Equal([0x50], image.Read(0x4DFD8A, 1));
        Assert.Equal([0, 0, 0, 0, 0, 0, 0, 0, 1, 1], image.Read(0x4E2824, 10));
        Assert.Equal(0xE9, image.Read(0x4DD219, 1)[0]);
        int cave = image.Rel32Target(0x4DD219);

        // validated in game on 2026-12-06 (research/patches.json: stride-turn-band3), there at 0x4E8CC0: the same bytes, its rel32 jumps
        // (to the gate's continue 0x4DD235 and the stride's exit 0x4DF279) aimed from where the cave now is
        byte[] validated = [
            0xD9, 0x42, 0x38, 0xD8, 0x1D, 0xFC, 0xAD, 0xB8, 0x00, 0xDF, 0xE0, 0xF6, 0xC4, 0x41, 0x0F, 0x84,
            0x61, 0x45, 0xFF, 0xFF, 0x66, 0x83, 0x7C, 0x24, 0x28, 0x32, 0x73, 0x28, 0x0F, 0xB7, 0x42, 0x30,
            0x83, 0xF8, 0x3D, 0x74, 0x0E, 0x83, 0xF8, 0x3E, 0x74, 0x09, 0x83, 0xF8, 0x41, 0x0F, 0x85, 0x42,
            0x45, 0xFF, 0xFF, 0x66, 0x83, 0x7C, 0x24, 0x28, 0x30, 0x0F, 0x86, 0x7A, 0x65, 0xFF, 0xFF, 0xE9,
            0x31, 0x45, 0xFF, 0xFF, 0x66, 0x83, 0x7C, 0x24, 0x28, 0x50, 0x0F, 0x82, 0x69, 0x65, 0xFF, 0xFF,
            0xE9, 0x20, 0x45, 0xFF, 0xFF
        ];
        foreach (var (end, target) in new[] { (20, 0x4DD235), (51, 0x4DD235), (63, 0x4DF279), (68, 0x4DD235), (80, 0x4DF279), (85, 0x4DD235) })
        {
            Assert.Equal(target, 0x4E8CC0 + end + BitConverter.ToInt32(validated, end - 4));
            BitConverter.GetBytes(target - (cave + end)).CopyTo(validated, end - 4);
        }
        Assert.Equal(validated, image.Read(cave, validated.Length));
    }

    [Fact]
    public void Counter_long_ball_hooks_the_buttons_to_action_function()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).CounterLongBall);
        var sites = ExeLocator.LocateCounterLongBall(original)!;
        Assert.Equal((0x4D9B20, 0x3BE09CC, 0xBCCE94, 0x3BCDC5F, 0x3BDC980), (sites.Entry, sites.Carrier, sites.Ball, sites.ActiveStrategies, sites.Players));

        // no other option touches the hook site
        var every = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true, FreeKick: true, ShotPower: 80, ShotAccuracy: 50,
            Spread: 20, SpeedGap: 300, SprintTurn: 90, Tackle: 180, LobPower: 70, LoftedAim: true, PassLead: 60, StickDeadZone: 18, CarrierTurn: 22,
            AccelerationGap: true, HeaderRise: 100, DefenceLine: 50, SuperShot: 32, OffBallPace: 200, PassPowerGauges: true, ForwardRuns: true,
            ShotGaugeSpeed: 75, CentralWidth: 140, FullbackWidth: 85, MarkingWidth: 70, ManualShots: 35, StrideWindow: true, StrongerCurve: true,
            FreeKickPower: true, AiDribble: true, RefereeLadder: true, RefereeBoxCut: true, PenaltyYellow: true, GroundPassCurve: true,
            FiveSubstitutions: true, FastTiring: true, GroundPassLift: true, BoxRush: true, StrideTurns: true, BallPush: true, StickSkills: true,
            PassAccuracy: true, LoftedThrough: true, CrossGauge: true, BodyBalance: true);
        byte[] entry = [0x51, 0x55, 0x56, 0x8B, 0x74, 0x24, 0x10, 0x8B, 0xAE, 0xB0, 0x00, 0x00, 0x00];
        Assert.Equal(entry, new PeImage(ExePatcher.Build(original, every)).Read(0x4D9B20, 13));

        var image = new PeImage(ExePatcher.Build(original, every with { CounterLongBall = true }));
        Assert.Equal(entry[..3], image.Read(0x4D9B20, 3));
        Assert.Equal(0xE9, image.Read(0x4D9B23, 1)[0]);
        int cave = image.Rel32Target(0x4D9B23);
        Assert.Equal(Enumerable.Repeat((byte)0x90, 5), image.Read(0x4D9B28, 5));

        // validated in game on 2026-12-12 (research/patches.json: counter-longball-far, #115), there at 0x5516E00 with three debug counters
        // (inc dword [0x3D5A000..08], after the own-half test, the swap and on a receiver that is not a team-mate), taken out here
        byte[] validated = [
            0x8B, 0x74, 0x24, 0x10, 0x60, 0x80, 0x7E, 0x47, 0x08, 0x0F, 0x82, 0x10, 0x01, 0x00, 0x00, 0xA0, 0xCC, 0x09, 0xBE, 0x03,
            0x38, 0x06, 0x0F, 0x85, 0x03, 0x01, 0x00, 0x00, 0xF7, 0x86, 0xB4, 0x00, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x0F, 0x84,
            0xF3, 0x00, 0x00, 0x00, 0x0F, 0xB6, 0x46, 0x12, 0x8B, 0x04, 0x85, 0x5F, 0xDC, 0xBC, 0x03, 0x3C, 0x08, 0x0F, 0x84, 0x1D,
            0x00, 0x00, 0x00, 0x80, 0xFC, 0x08, 0x0F, 0x84, 0x14, 0x00, 0x00, 0x00, 0xC1, 0xE8, 0x10, 0x3C, 0x08, 0x0F, 0x84, 0x09,
            0x00, 0x00, 0x00, 0x80, 0xFC, 0x08, 0x0F, 0x85, 0xC3, 0x00, 0x00, 0x00, 0xA1, 0x94, 0xCE, 0xBC, 0x00, 0x8B, 0x40, 0x10,
            0x0F, 0xBF, 0x4E, 0x14, 0x31, 0xC8, 0x0F, 0x89, 0xAF, 0x00, 0x00, 0x00, 0x0F, 0xB6, 0x46, 0x48, 0x0F, 0xB6, 0x16, 0x48,
            0x83, 0xF8, 0x16, 0x0F, 0x83, 0x9E, 0x00, 0x00, 0x00, 0x4A, 0x39, 0xD0, 0x0F, 0x84, 0x95, 0x00, 0x00, 0x00, 0x31, 0xC9,
            0x83, 0xF8, 0x0B, 0x0F, 0x93, 0xC1, 0x31, 0xDB, 0x83, 0xFA, 0x0B, 0x0F, 0x93, 0xC3, 0x38, 0xD9, 0x0F, 0x85, 0x7D, 0x00,
            0x00, 0x00, 0x40, 0x69, 0xC0, 0x40, 0x02, 0x00, 0x00, 0x05, 0x80, 0xC9, 0xBD, 0x03, 0xD9, 0x80, 0xE0, 0x00, 0x00, 0x00,
            0xD8, 0xA6, 0xE0, 0x00, 0x00, 0x00, 0xD9, 0x80, 0xE8, 0x00, 0x00, 0x00, 0xD8, 0xA6, 0xE8, 0x00, 0x00, 0x00, 0x83, 0xEC,
            0x08, 0xD9, 0x5C, 0x24, 0x04, 0xD9, 0x1C, 0x24, 0x8B, 0x04, 0x24, 0x0F, 0xBF, 0x4E, 0x14, 0x31, 0xC8, 0x0F, 0x88, 0x3D,
            0x00, 0x00, 0x00, 0xD9, 0x04, 0x24, 0xD8, 0xC8, 0xD9, 0x44, 0x24, 0x04, 0xD8, 0xC8, 0xDE, 0xC1, 0xC7, 0x04, 0x24, 0x00,
            0x40, 0x1C, 0x4C, 0xD8, 0x1C, 0x24, 0xDF, 0xE0, 0x9E, 0x8D, 0x64, 0x24, 0x08, 0x0F, 0x86, 0x1C, 0x00, 0x00, 0x00, 0x81,
            0xA6, 0xB4, 0x00, 0x00, 0x00, 0xFF, 0xBF, 0xFF, 0xFF, 0x81, 0x8E, 0xB4, 0x00, 0x00, 0x00, 0x00, 0x20, 0x00, 0x00, 0xE9,
            0x03, 0x00, 0x00, 0x00, 0x83, 0xC4, 0x08, 0x61, 0x8B, 0xAE, 0xB0, 0x00, 0x00, 0x00, 0xE9, 0x00, 0x00, 0x00, 0x00,
        ];
        BitConverter.GetBytes(0x4D9B2D - (cave + validated.Length)).CopyTo(validated, validated.Length - 4);
        Assert.Equal(validated, image.Read(cave, validated.Length));
        Assert.Equal(0x4D9B2D, image.Rel32Target(cave + validated.Length - 5));
    }

    [Fact]
    public void Pressing_strategy_hooks_the_extra_chasers_distance_test()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).PressingStrategy);
        var sites = ExeLocator.LocatePressingStrategy(original)!;
        Assert.Equal((0x4CA715, 0x4CA784, 0x3BCDC5F), (sites.Threshold, sites.Skip, sites.ActiveStrategies));

        // no other option touches the hook site
        var every = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true, FreeKick: true, ShotPower: 80, ShotAccuracy: 50,
            Spread: 20, SpeedGap: 300, SprintTurn: 90, Tackle: 180, LobPower: 70, LoftedAim: true, PassLead: 60, StickDeadZone: 18, CarrierTurn: 22,
            AccelerationGap: true, HeaderRise: 100, DefenceLine: 50, SuperShot: 32, OffBallPace: 200, PassPowerGauges: true, ForwardRuns: true,
            ShotGaugeSpeed: 75, CentralWidth: 140, FullbackWidth: 85, MarkingWidth: 70, ManualShots: 35, StrideWindow: true, StrongerCurve: true,
            FreeKickPower: true, AiDribble: true, RefereeLadder: true, RefereeBoxCut: true, PenaltyYellow: true, GroundPassCurve: true,
            FiveSubstitutions: true, FastTiring: true, GroundPassLift: true, BoxRush: true, StrideTurns: true, BallPush: true, StickSkills: true,
            PassAccuracy: true, LoftedThrough: true, CrossGauge: true, BodyBalance: true, CounterLongBall: true, BallHit: true, Handball: true);
        byte[] test = [0x81, 0xFD, 0x00, 0x00, 0x04, 0x00, 0x73, 0x67];
        Assert.Equal(test, new PeImage(ExePatcher.Build(original, every)).Read(0x4CA715, 8));

        var image = new PeImage(ExePatcher.Build(original, every with { PressingStrategy = true }));
        Assert.Equal(0xE9, image.Read(0x4CA715, 1)[0]);
        int cave = image.Rel32Target(0x4CA715);
        Assert.Equal(Enumerable.Repeat((byte)0x90, 3), image.Read(0x4CA71A, 3));

        // validated in game on 2026-12-14 (research/patches.json: pressing-strategy-wide), there at 0x52C840
        byte[] validated = [
            0x50, 0x0F, 0xB6, 0x47, 0x12, 0x80, 0x3C, 0x85, 0x5F, 0xDC, 0xBC, 0x03, 0x07, 0x74, 0x27, 0x80, 0x3C, 0x85, 0x60, 0xDC,
            0xBC, 0x03, 0x07, 0x74, 0x1D, 0x80, 0x3C, 0x85, 0x61, 0xDC, 0xBC, 0x03, 0x07, 0x74, 0x13, 0x80, 0x3C, 0x85, 0x62, 0xDC,
            0xBC, 0x03, 0x07, 0x74, 0x09, 0x58, 0x81, 0xFD, 0x00, 0x00, 0x04, 0x00, 0xEB, 0x07, 0x58, 0x81, 0xFD, 0x00, 0x00, 0x40,
            0x00, 0x0F, 0x83, 0x00, 0x00, 0x00, 0x00, 0xE9, 0x00, 0x00, 0x00, 0x00,
        ];
        BitConverter.GetBytes(0x4CA784 - (cave + 67)).CopyTo(validated, 63);
        BitConverter.GetBytes(0x4CA71D - (cave + 72)).CopyTo(validated, 68);
        Assert.Equal(validated, image.Read(cave, validated.Length));
    }

    [Fact]
    public void Ball_hit_takes_the_game_s_hit_by_the_ball_reaction()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).BallHit);
        var sites = ExeLocator.LocateBallHit(original)!;
        Assert.Equal((0x476869, 0xBCCE94, 0x476990, 0x4ED310, 0x47E6C0), (sites.Hook, sites.Ball, sites.After, sites.StartFall, sites.InjuryRoll));
        Assert.Equal((0x47E320, 0x3BDC7F0, 0x3BDC7C1, 0x3BDC7D0, 0x3BCF628), (sites.InjuryNext, sites.Pending, sites.ContactId, sites.ContactForce, sites.Knocks));
        Assert.Equal(0x483EF0, sites.Random);

        // no other option touches the hook site
        var every = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true, FreeKick: true, ShotPower: 80, ShotAccuracy: 50,
            Spread: 20, SpeedGap: 300, SprintTurn: 90, Tackle: 180, LobPower: 70, LoftedAim: true, PassLead: 60, StickDeadZone: 18, CarrierTurn: 22,
            AccelerationGap: true, HeaderRise: 100, DefenceLine: 50, SuperShot: 32, OffBallPace: 200, PassPowerGauges: true, ForwardRuns: true,
            ShotGaugeSpeed: 75, CentralWidth: 140, FullbackWidth: 85, MarkingWidth: 70, ManualShots: 35, StrideWindow: true, StrongerCurve: true,
            FreeKickPower: true, AiDribble: true, RefereeLadder: true, RefereeBoxCut: true, PenaltyYellow: true, GroundPassCurve: true,
            FiveSubstitutions: true, FastTiring: true, GroundPassLift: true, BoxRush: true, StrideTurns: true, BallPush: true, StickSkills: true,
            PassAccuracy: true, LoftedThrough: true, CrossGauge: true, BodyBalance: true, CounterLongBall: true);
        byte[] hook = [0x81, 0x7E, 0x1C, 0x00, 0x0C, 0x00, 0x00];
        Assert.Equal(hook, new PeImage(ExePatcher.Build(original, every)).Read(0x476869, 7));

        var image = new PeImage(ExePatcher.Build(original, every with { BallHit = true }));
        Assert.Equal(0xE9, image.Read(0x476869, 1)[0]);
        int cave = image.Rel32Target(0x476869);
        Assert.Equal(Enumerable.Repeat((byte)0x90, 2), image.Read(0x47686E, 2));

        // the cave validated in game on 2026-12-11 (research/patches.json: ball-hit), there with ten debug counters in .data1 (the speed and the
        // groin flag kept in memory): here the speed and the groin flag are pushed, and the face or the groin is told by the touch bone of the
        // ball (+0x1484: head or neck, pelvis or hip; #114: an arm took the groin's fall), not by the ball's height; the rest is the same code.
        // The chest and the shoulders (bones 6, 9, 0xA) go to the torso's fall, drawn against the torso chance, with no knocks and no injury roll; they are
        // tested before the hips, so that only a hip reaches the groin's code (a shoulder tested last fell into it: 3 of 4 balls on bone 0xA left the
        // player injured on the ground, in game on 2026-12-19)
        byte[] expected = [
            0x8B, 0x0D, 0x94, 0xCE, 0xBC, 0x00, 0x8B, 0x81, 0xFC, 0x00, 0x00, 0x00, 0x3D, 0xF0, 0x55, 0x00, 0x00, 0x0F, 0x8C, 0x16,
            0x01, 0x00, 0x00, 0x0F, 0xB6, 0x91, 0x84, 0x14, 0x00, 0x00, 0x80, 0xFA, 0x10, 0x74, 0x36, 0x80, 0xFA, 0x0B, 0x74, 0x31,
            0x80, 0xFA, 0x06, 0x0F, 0x84, 0xCF, 0x00, 0x00, 0x00, 0x80, 0xFA, 0x09, 0x0F, 0x84, 0xC6, 0x00, 0x00, 0x00, 0x80, 0xFA,
            0x0A, 0x0F, 0x84, 0xBD, 0x00, 0x00, 0x00, 0x84, 0xD2, 0x74, 0x0E, 0x80, 0xFA, 0x02, 0x74, 0x09, 0x80, 0xFA, 0x03, 0x0F,
            0x85, 0xD8, 0x00, 0x00, 0x00, 0x6A, 0x01, 0xEB, 0x02, 0x6A, 0x00, 0x50,
            0x8B, 0x4E, 0x04, 0x0F, 0xB6, 0x49, 0x2D, 0x51, 0x6A, 0x00, 0x56, 0xE8, 0x00, 0x00, 0x00, 0x00, 0x83, 0xC4, 0x0C, 0x58,
            0xC1, 0xF8, 0x0A, 0x83, 0xE8, 0x05, 0x0F, 0xB6, 0x4E, 0x12, 0xC1, 0xE1, 0x05, 0x0F, 0xB6, 0x56, 0x11, 0x01, 0xD1, 0x69,
            0xC9, 0x48, 0x03, 0x00, 0x00, 0x66, 0x01, 0x81, 0x28, 0xF6, 0xBC, 0x03, 0x8A, 0x16, 0x88, 0x15, 0xC2, 0xC7, 0xBD, 0x03,
            0xC6, 0x05, 0xC1, 0xC7, 0xBD, 0x03, 0x00, 0x59, 0x85, 0xC9, 0x75, 0x08, 0x66, 0xA3, 0xD2, 0xC7, 0xBD, 0x03, 0xEB, 0x09,
            0x66, 0xC7, 0x05, 0xD2, 0xC7, 0xBD, 0x03, 0x00, 0x00, 0x51, 0x83, 0xF8, 0x0F, 0x7E, 0x14, 0x56, 0xE8, 0x00, 0x00, 0x00,
            0x00, 0x83, 0xC4, 0x04, 0x85, 0xC0, 0x74, 0x07, 0x89, 0xF0, 0xE8, 0x00, 0x00, 0x00, 0x00, 0x59, 0x85, 0xC9, 0x74, 0x27,
            0x80, 0x3D, 0xF0, 0xC7, 0xBD, 0x03, 0x00, 0x75, 0x1E, 0xC6, 0x05, 0xF0, 0xC7, 0xBD, 0x03, 0x01, 0x8A, 0x06, 0xA2, 0xF1,
            0xC7, 0xBD, 0x03, 0x8A, 0x46, 0x12, 0xA2, 0xF2, 0xC7, 0xBD, 0x03, 0x8A, 0x46, 0x11, 0xA2, 0xF3, 0xC7, 0xBD, 0x03, 0xE9,
            0x00, 0x00, 0x00, 0x00,
            // the torso: random_below(100) < 100 (the default chance) -> start_fall(player, 0, side), then after the reaction
            0x6A, 0x64, 0xE8, 0x00, 0x00, 0x00, 0x00, 0x83, 0xC4, 0x04, 0x3D, 0x64, 0x00, 0x00, 0x00, 0x0F, 0x8D, 0x18, 0x00, 0x00,
            0x00, 0x8B, 0x4E, 0x04, 0x0F, 0xB6, 0x49, 0x2D, 0x51, 0x6A, 0x00, 0x56, 0xE8, 0x00, 0x00, 0x00, 0x00, 0x83, 0xC4, 0x0C,
            0xE9, 0x00, 0x00, 0x00, 0x00,
            0x81, 0x7E, 0x1C, 0x00, 0x0C, 0x00, 0x00, 0xE9, 0x00, 0x00, 0x00, 0x00,
        ];
        foreach (var (at, target) in new[] { (0x67, 0x4ED310), (0xBC, 0x47E6C0), (0xCA, 0x47E320), (0xFB, 0x476990), (0x102, 0x483EF0), (0x120, 0x4ED310),
            (0x128, 0x476990), (0x134, 0x476870) })
            BitConverter.GetBytes(target - (cave + at + 5)).CopyTo(expected, at + 1);
        Assert.Equal(expected, image.Read(cave, expected.Length));
        Assert.Equal(0x476870, image.Rel32Target(cave + 0x134));

        // a chance of 0 keeps the game's reaction on the torso (as in 1.46.1 to 1.50.0); out of the bounds, refused
        image = new PeImage(ExePatcher.Build(original, every with { BallHit = true, BallHitTorso = 0 }));
        cave = image.Rel32Target(0x476869);
        Assert.Equal<byte>([0x3D, 0x00, 0x00, 0x00, 0x00, 0x0F, 0x8D], image.Read(cave + 0x10A, 7));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { BallHit = true, BallHitTorso = PatchOptions.MinBallHitTorso - 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { BallHit = true, BallHitTorso = PatchOptions.MaxBallHitTorso + 1 }));

        // with the breath, a ball on the chest (bone 6, not a shoulder) sets the player's out-of-breath flag and empties his sprint gauge
        // (stats +0x78), before the draw
        var breath = ExeLocator.LocateBreath(original)!;
        image = new PeImage(ExePatcher.Build(original, every with { BallHit = true, Breath = true }));
        cave = image.Rel32Target(0x476869);
        byte[] chest = [
            0x80, 0xFA, 0x06, 0x75, 0x24, 0x0F, 0xB6, 0x4E, 0x12, 0xC1, 0xE1, 0x05, 0x0F, 0xB6, 0x56, 0x11, 0x01, 0xD1, 0xC6, 0x81,
            .. BitConverter.GetBytes(breath.State), 0x01, 0x69, 0xC9, 0x48, 0x03, 0x00, 0x00, 0xC7, 0x81, .. BitConverter.GetBytes(0x3BCF620),
            0x00, 0x00, 0x00, 0x00, 0x6A, 0x64,
        ];
        Assert.Equal(0x3BCF620, breath.Stats + 0x78);
        Assert.Equal(chest, image.Read(cave + 0x100, chest.Length));
        Assert.Equal(0x483EF0, image.Rel32Target(cave + 0x100 + chest.Length));
    }

    [Fact]
    public void Handball_replaces_the_game_s_handball_check()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).Handball);
        var sites = ExeLocator.LocateHandball(original)!;
        Assert.Equal((0x52FCC0, 0x3BE0E57, 0x3BE0AA4, 0x48C610), (sites.Check, sites.Bone, sites.Restart, sites.InBox));
        Assert.Equal((0x52E8C0, 0x52E97B, 0x52EA2A), (sites.Foul, sites.Bias, sites.Scored));

        // no other option touches the check's entry or the foul's bias
        var every = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true, FreeKick: true, ShotPower: 80, ShotAccuracy: 50,
            Spread: 20, SpeedGap: 300, SprintTurn: 90, Tackle: 180, LobPower: 70, LoftedAim: true, PassLead: 60, StickDeadZone: 18, CarrierTurn: 22,
            AccelerationGap: true, HeaderRise: 100, DefenceLine: 50, SuperShot: 32, OffBallPace: 200, PassPowerGauges: true, ForwardRuns: true,
            ShotGaugeSpeed: 75, CentralWidth: 140, FullbackWidth: 85, MarkingWidth: 70, ManualShots: 35, StrideWindow: true, StrongerCurve: true,
            FreeKickPower: true, AiDribble: true, RefereeLadder: true, RefereeBoxCut: true, PenaltyYellow: true, GroundPassCurve: true,
            FiveSubstitutions: true, FastTiring: true, GroundPassLift: true, BoxRush: true, StrideTurns: true, BallPush: true, StickSkills: true,
            PassAccuracy: true, LoftedThrough: true, CrossGauge: true, BodyBalance: true, CounterLongBall: true, BallHit: true);
        var plain = new PeImage(ExePatcher.Build(original, every));
        Assert.Equal([0x83, 0xEC, 0x08, 0xE9, 0x4E], plain.Read(0x52FCC0, 5));
        Assert.Equal([0x85, 0xC0, 0x74, 0x57, 0x8A], plain.Read(0x52E97B, 5));

        var image = new PeImage(ExePatcher.Build(original, every with { Handball = true }));
        Assert.Equal(0xE9, image.Read(0x52FCC0, 1)[0]);
        int cave = image.Rel32Target(0x52FCC0);
        // the bias and the box cut of the foul are jumped over
        Assert.Equal([0xE9, 0xAA, 0x00, 0x00, 0x00], image.Read(0x52E97B, 5));

        // the cave validated in game on 2026-12-11 (research/patches.json: handball-rules), there with a debug counter and the fouler's id in
        // .data1 (13 bytes after the foul call); the rest is the same code, plus the state test (falling 20, injured 70) of #113
        byte[] expected = [
            0x56, 0x8B, 0x74, 0x24, 0x08, 0x80, 0x3D, 0xA4, 0x0A, 0xBE, 0x03, 0x00, 0x0F, 0x85, 0x70, 0x00, 0x00, 0x00,
            0x8A, 0x46, 0x16, 0x3C, 0x14, 0x0F, 0x84, 0x65, 0x00, 0x00, 0x00, 0x3C, 0x46, 0x0F, 0x84, 0x5D, 0x00, 0x00, 0x00, 0x0F, 0xB6,
            0x05, 0x57, 0x0E, 0xBE, 0x03, 0x3C, 0x0E, 0x0F, 0x84, 0x1D, 0x00, 0x00, 0x00, 0x3C, 0x0F, 0x0F, 0x84, 0x15, 0x00, 0x00,
            0x00, 0x3C, 0x11, 0x0F, 0x84, 0x0D, 0x00, 0x00, 0x00, 0x3C, 0x12, 0x0F, 0x84, 0x05, 0x00, 0x00, 0x00, 0xE9, 0x31, 0x00,
            0x00, 0x00, 0x80, 0x7E, 0x11, 0x00, 0x0F, 0x85, 0x19, 0x00, 0x00, 0x00, 0x0F, 0xB6, 0x46, 0x13, 0x83, 0xF0, 0x01, 0x50,
            0x56, 0xE8, 0x00, 0x00, 0x00, 0x00, 0x83, 0xC4, 0x08, 0x85, 0xC0, 0x0F, 0x85, 0x0E, 0x00, 0x00, 0x00, 0x8B, 0xC6, 0xE8,
            0x00, 0x00, 0x00, 0x00, 0xB8, 0x01, 0x00, 0x00, 0x00, 0x5E, 0xC3, 0x33, 0xC0, 0x5E, 0xC3,
        ];
        foreach (var (at, target) in new[] { (0x64, 0x48C610), (0x76, 0x52E8C0) })
            BitConverter.GetBytes(target - (cave + at + 5)).CopyTo(expected, at + 1);
        Assert.Equal(expected, image.Read(cave, expected.Length));
    }

    [Fact]
    public void Breath_hooks_the_sprint_gauge_the_dispatch_the_speeds_and_the_hud()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        static byte[] Hex(string text) => Convert.FromHexString(text.Replace(" ", ""));

        Assert.True(ExePatcher.Analyze(original).Breath);
        var sites = ExeLocator.LocateBreath(original)!;
        Assert.Equal((0x4CD6A4, 0x3BCF5A8, 0x3BE12A4, 0x474526, 0x4D34F5, 0x48FEF0, 0x3BDC980, 0x3BE0AA4),
            (sites.Meter, sites.Stats, sites.MaxByte, sites.Dispatch.Dispatch, sites.Pace.Animation, sites.Pace.Mover, sites.Pace.Players, sites.Pace.RestartState));
        Assert.Equal((0x782C35, 0x45D030, 0x3BE148C, 0x3D3759C, 0x10D2890, 0xB920B0, 0x957DC0, 0x7797B0),
            (sites.HudCall, sites.HudNext, sites.Half, sites.Table, sites.Panels, sites.BarWidth, sites.RectOf, sites.FreeEntry));
        Assert.Equal((0x94F390, 0x94F420, 0x951E00, 0x951800, 0x951960, 0x9519F0, 0x951330, 0x951430),
            (sites.CreateIn, sites.Free, sites.SetTexture, sites.SetColour, sites.SetStrip, sites.GetPosition, sites.SetPosition, sites.SetRect));
        Assert.Equal(new PeImage(original).Named(".rdata")!.End - 0x200, sites.State);

        // validated in game on 2026-12-17 at x1 (research/patches.json: breath): the same code at the prototype's places, its state at 0xBC3400
        // and its hooks going on to the caves of the installed patcher 1.48.0 (pass gauges 0x5517000, off-ball pace 0x40FBF0 and 0x410400)
        var prototype = sites with { State = 0xBC3400 };
        Assert.Equal(Hex("0F B6 0E 0F B6 56 FF 51 52 53 57 C1 E1 05 01 D1 89 CB 69 F9 48 03 00 00 81 C7 A8 F5 BC 03 50 8B 47 70 B9 64 00 00 00 F7 E9 8B 4F B0 85 C9 0F 8E 07 00 00 00 F7 F9 E9 05 00 00 00 B8 64 00 00 00 89 C1 58 85 C0 0F 8D 39 00 00 00 BA C8 00 00 00 29 CA 0F AF C2 0F AF 05 48 34 BC 00 99 B9 10 27 00 00 F7 F9 8B 4F 04 C1 E9 08 83 E1 7F BA 87 00 00 00 29 CA 0F AF C2 99 B9 32 00 00 00 F7 F9 E9 27 00 00 00 D1 E9 83 C1 41 0F AF C1 99 B9 64 00 00 00 F7 F9 8B 4F 04 C1 E9 08 83 E1 7F 83 C1 0F 0F AF C1 99 B9 64 00 00 00 F7 F9 80 BB 00 34 BC 00 00 0F 84 29 00 00 00 50 8B 47 04 C1 E8 08 83 E0 7F 83 C0 0F 0F AF 05 54 34 BC 00 99 B9 64 00 00 00 F7 F9 89 C2 58 39 D0 0F 8D 02 00 00 00 89 D0 8B 57 78 01 C2 83 FA 00 0F 8F 07 00 00 00 C6 83 00 34 BC 00 01 80 BB 00 34 BC 00 00 0F 84 13 00 00 00 3B 15 4C 34 BC 00 0F 8C 07 00 00 00 C6 83 00 34 BC 00 00 5F 5B 5A 59 E9 8C 9F 04 00 51 0F B6 46 12 0F B6 4E 11 C1 E0 05 01 C8 80 B8 00 34 BC 00 00 0F 84 24 00 00 00 F7 86 B0 00 00 00 00 04 00 00 0F 85 14 00 00 00 81 A6 B0 00 00 00 FF F7 FF FF 81 A6 B4 00 00 00 FF F7 FF FF 59 E9 9C 38 09 05 50 51 0F B6 46 12 0F B6 4E 11 C1 E0 05 01 C8 80 B8 00 34 BC 00 00 0F 84 12 00 00 00 3B 3D 50 34 BC 00 0F 8E 06 00 00 00 8B 3D 50 34 BC 00 59 58 E9 57 C4 F8 FF 50 51 8B 4C 24 0C 0F B6 41 12 0F B6 49 11 C1 E0 05 01 C8 80 B8 00 34 BC 00 00 0F 84 14 00 00 00 8B 05 50 34 BC 00 39 44 24 10 0F 8E 04 00 00 00 89 44 24 10 59 58 E9 2C CC F8 FF"),
            Breath.Gauge(0x483600, prototype, 0x5517000, 0x40FBF0, 0x410400).Build());
        Assert.Equal(Hex("60 83 EC 40 80 3D A4 0A BE 03 00 0F 84 7B 00 00 00 BE C0 CB BD 03 BF 16 00 00 00 0F B6 5E 12 C1 E3 05 0F B6 46 11 01 C3 69 EB 48 03 00 00 81 C5 A8 F5 BC 03 8B 45 04 C1 E8 08 83 E0 7F 83 C0 0F 0F AF 05 94 34 BC 00 99 B9 64 00 00 00 F7 F9 03 45 78 0F B6 0D A4 12 BE 03 69 C9 E8 03 00 00 39 C8 0F 8E 02 00 00 00 89 C8 89 45 78 3B 05 4C 34 BC 00 0F 8C 07 00 00 00 C6 83 00 34 BC 00 00 81 C6 40 02 00 00 4F 0F 85 8F FF FF FF 31 FF B8 2C 00 00 00 85 FF 0F 84 05 00 00 00 B8 3B 00 00 00 8B 1C 85 9C 75 D3 03 85 DB 0F 84 9F 01 00 00 8B 2C BD 60 34 BC 00 85 ED 0F 84 26 00 00 00 3B 1C BD 70 34 BC 00 0F 84 5E 00 00 00 8B 03 3B 04 BD 68 34 BC 00 0F 85 0A 00 00 00 55 50 E8 9F 1A 54 00 83 C4 08 C7 04 BD 60 34 BC 00 00 00 00 00 89 1C BD 70 34 BC 00 FF 33 E8 F3 19 54 00 83 C4 04 85 C0 0F 84 46 01 00 00 89 C5 89 2C BD 60 34 BC 00 8B 03 89 04 BD 68 34 BC 00 FF B3 D0 00 00 00 55 E8 3A 44 54 00 83 C4 08 0F B6 15 8C 14 BE 03 31 FA BE C0 CB BD 03 B9 16 00 00 00 80 7E 47 08 0F 83 0C 00 00 00 0F B6 46 12 39 D0 0F 84 19 00 00 00 81 C6 40 02 00 00 49 0F 85 DD FF FF FF C6 85 18 01 00 00 00 E9 E3 00 00 00 C1 E2 05 0F B6 46 11 01 C2 89 D6 8A 83 18 01 00 00 88 85 18 01 00 00 8B 0D 8C 34 BC 00 80 BE 00 34 BC 00 00 0F 84 06 00 00 00 8B 0D 90 34 BC 00 8B 83 9C 00 00 00 25 00 00 00 FF 09 C8 89 44 24 38 8D 44 24 38 50 55 E8 A9 3D 54 00 83 C4 08 68 78 34 BC 00 55 E8 FB 3E 54 00 83 C4 08 8D 44 24 20 50 53 E8 7D 3F 54 00 83 C4 08 8D 44 24 20 50 55 E8 AF 38 54 00 83 C4 08 6A 02 6A 00 8D 44 24 08 50 89 F8 6B C0 54 FF B0 90 28 0D 01 E8 23 A3 54 00 83 C4 10 D9 44 24 04 D8 05 88 34 BC 00 D9 5C 24 04 69 CE 48 03 00 00 DB 81 20 F6 BC 03 0F B6 05 A4 12 BE 03 69 C0 E8 03 00 00 89 44 24 30 DA 74 24 30 D8 0D B0 20 B9 00 D9 5C 24 08 C7 44 24 0C 00 00 00 40 8D 04 24 50 55 E8 45 39 54 00 83 C4 08 47 83 FF 02 0F 8C 36 FE FF FF 83 C4 40 61 E9 2F F5 04 00 8B 44 24 04 31 C9 83 F8 2C 0F 84 0E 00 00 00 B9 01 00 00 00 83 F8 3B 0F 85 2A 00 00 00 8B 04 8D 60 34 BC 00 85 C0 0F 84 1B 00 00 00 C7 04 8D 60 34 BC 00 00 00 00 00 50 FF 34 8D 68 34 BC 00 E8 DB 18 54 00 83 C4 08 56 8B 74 24 08 E9 63 BC 36 00"),
            Breath.Hud(0x40D8A0, prototype).Build());
        Assert.Equal(Hex("20 00 58 00 01 00 01 00 00 00 00 00 00 00 00 00 00 00 40 40 00 C0 FF 00 FF 30 30 00 23 00 00 00"), Breath.Data());

        var every = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true, FreeKick: true, ShotPower: 80, ShotAccuracy: 50,
            Spread: 20, SpeedGap: 300, SprintTurn: 90, Tackle: 180, LobPower: 70, LoftedAim: true, PassLead: 60, StickDeadZone: 18, CarrierTurn: 22,
            AccelerationGap: true, HeaderRise: 100, DefenceLine: 50, SuperShot: 32, OffBallPace: 200, PassPowerGauges: true, ForwardRuns: true,
            ShotGaugeSpeed: 75, CentralWidth: 140, FullbackWidth: 85, MarkingWidth: 70, ManualShots: 35, StrideWindow: true, StrongerCurve: true,
            FreeKickPower: true, AiDribble: true, RefereeLadder: true, RefereeBoxCut: true, PenaltyYellow: true, GroundPassCurve: true,
            FiveSubstitutions: true, FastTiring: true, GroundPassLift: true, BoxRush: true, StrideTurns: true, BallPush: true, StickSkills: true,
            PassAccuracy: true, LoftedThrough: true, CrossGauge: true, BodyBalance: true, CounterLongBall: true, BallHit: true, Handball: true,
            PressingStrategy: true, KeeperExit: 5, HandballLenient: true);
        var plain = new PeImage(ExePatcher.Build(original, every));
        var image = new PeImage(ExePatcher.Build(original, every with { Breath = true }));
        // the other caves stay where they were; the dispatch, the animation and the mover go through the breath first, then to the same caves
        foreach (int site in new[] { sites.Dispatch.Dispatch, sites.Pace.Animation, sites.Pace.Mover })
        {
            int cave = image.Rel32Target(site);
            Assert.NotEqual(plain.Rel32Target(site), cave);
            Assert.Equal(plain.Read(plain.Rel32Target(site), 0x40), image.Read(plain.Rel32Target(site), 0x40));
        }
        int tail(int entry, int length) => entry + length;   // where each hook's own code ends
        int dispatch = image.Rel32Target(sites.Dispatch.Dispatch);
        Assert.Equal(plain.Rel32Target(sites.Dispatch.Dispatch), image.Rel32Target(tail(dispatch, 0x40)));    // then the pass gauges' cave
        int animation = image.Rel32Target(sites.Pace.Animation);
        Assert.Equal(plain.Rel32Target(sites.Pace.Animation), image.Rel32Target(tail(animation, 0x30)));      // then the off-ball pace's
        int mover = image.Rel32Target(sites.Pace.Mover);
        Assert.Equal(plain.Rel32Target(sites.Pace.Mover), image.Rel32Target(tail(mover, 0x36)));              // then the off-ball pace's
        int gauge = image.Rel32Target(sites.Meter);
        // the pass gauges write their dispatch hook last: the breath's tail is the replay, overwritten with a jump to their cave
        var expected = Breath.Gauge(gauge, sites, 0, plain.Rel32Target(sites.Pace.Animation), plain.Rel32Target(sites.Pace.Mover));
        byte[] gaugeBytes = expected.Build();
        int tailAt = expected.AddressOfLabel("dispatch.tail");
        CodeBuilder.JumpPatch(tailAt, plain.Rel32Target(sites.Dispatch.Dispatch), 9).CopyTo(gaugeBytes, tailAt - gauge);
        Assert.Equal(gaugeBytes, image.Read(gauge, gaugeBytes.Length));
        Assert.Equal(0xE8, image.Read(sites.HudCall, 1)[0]);
        int hud = image.Rel32Target(sites.HudCall);
        Assert.Equal(Breath.Hud(hud, sites).Build(), image.Read(hud, 0x2B2));
        Assert.Equal(hud + 0x261, image.Rel32Target(sites.FreeEntry));
        Assert.Equal(Hex("C8 00 00 00 E0 2E 00 00 58 1B 00 00 32 00 00 00"), image.Read(sites.State + Breath.Drain, 16));
        Assert.Equal(Breath.Data(), image.Read(sites.State + Breath.Strip, 0x20));

        // alone: the overwritten instructions are replayed
        var alone = new PeImage(ExePatcher.Build(original, new PatchOptions(398, FreeDirection: false, Display: false, Breath: true, BreathDrain: 300, BreathResume: 40)));
        dispatch = alone.Rel32Target(sites.Dispatch.Dispatch);
        Assert.Equal(Hex("0F B6 46 16"), alone.Read(tail(dispatch, 0x40), 4));
        Assert.Equal(sites.Dispatch.Continuation, alone.Rel32Target(tail(dispatch, 0x44)));
        animation = alone.Rel32Target(sites.Pace.Animation);
        Assert.Equal(Hex("8B 4E 04 33 D2"), alone.Read(tail(animation, 0x30), 5));
        Assert.Equal(sites.Pace.Animation + 5, alone.Rel32Target(tail(animation, 0x35)));
        mover = alone.Rel32Target(sites.Pace.Mover);
        Assert.Equal([0xFF, 0x25, .. BitConverter.GetBytes(sites.Pace.MoverPointer)], alone.Read(tail(mover, 0x36), 6));
        Assert.Equal(Hex("2C 01 00 00 C0 5D 00 00"), alone.Read(sites.State + Breath.Drain, 8));   // 300 %, 24000

        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { Breath = true, BreathDrain = PatchOptions.MinBreathDrain - 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { Breath = true, BreathDrain = PatchOptions.MaxBreathDrain + 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { Breath = true, BreathResume = PatchOptions.MinBreathResume - 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { Breath = true, BreathResume = PatchOptions.MaxBreathResume + 1 }));
    }

    [Fact]
    public void Cramps_hook_the_sprint_gauge_and_the_start_of_an_animation()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        static byte[] Hex(string text) => Convert.FromHexString(text.Replace(" ", ""));

        Assert.True(ExePatcher.Analyze(original).Cramps);
        var sites = ExeLocator.LocateCramps(original)!;
        Assert.Equal((0x4CD713, 0x4CD703, 0x4ED310, 0x3BDC7F0, 0x483EF0, 0x65D7D0, 0x3BCF5A8),
            (sites.Emptied, sites.PerFrame, sites.StartFall, sites.Pending, sites.Random, sites.Breath.Pace.AnimStart, sites.Breath.Stats));
        Assert.Equal(new PeImage(original).Named(".rdata")!.End - 0x280, sites.State);
        Assert.True(sites.State + Cramps.StateSize <= sites.Breath.State);

        // validated in game on 2026-12-18 (research/patches.json on research/cramp: cramp5): the trigger, the warning, the fall and the jog are the
        // prototype's, without its forced substitution (the user did not want it) and with the reset read from the energy (the game refills it at the
        // start of a match) instead of the match timer, which only protected code reaches
        var every = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true, FreeKick: true, ShotPower: 80, ShotAccuracy: 50,
            Spread: 20, SpeedGap: 300, SprintTurn: 90, Tackle: 180, LobPower: 70, LoftedAim: true, PassLead: 60, StickDeadZone: 18, CarrierTurn: 22,
            AccelerationGap: true, HeaderRise: 100, DefenceLine: 50, SuperShot: 32, OffBallPace: 200, PassPowerGauges: true, ForwardRuns: true,
            ShotGaugeSpeed: 75, CentralWidth: 140, FullbackWidth: 85, MarkingWidth: 70, ManualShots: 35, StrideWindow: true, StrongerCurve: true,
            FreeKickPower: true, AiDribble: true, RefereeLadder: true, RefereeBoxCut: true, PenaltyYellow: true, GroundPassCurve: true,
            FiveSubstitutions: true, FastTiring: true, GroundPassLift: true, BoxRush: true, StrideTurns: true, BallPush: true, StickSkills: true,
            PassAccuracy: true, LoftedThrough: true, CrossGauge: true, BodyBalance: true, CounterLongBall: true, BallHit: true, Handball: true,
            PressingStrategy: true, KeeperExit: 5, HandballLenient: true, Breath: true);
        var plain = new PeImage(ExePatcher.Build(original, every));
        var image = new PeImage(ExePatcher.Build(original, every with { Cramps = true }));
        // the other caves stay where they were
        foreach (int site in new[] { sites.Breath.Meter, sites.Breath.Pace.Animation, sites.Breath.Pace.Mover, sites.Breath.HudCall })
            Assert.Equal(plain.Read(site, 5), image.Read(site, 5));
        var probe = Cramps.Code(0, sites, 0);
        probe.Build();   // the labels are placed by Build
        int offset = probe.AddressOfLabel("emptied");
        int cave = image.Rel32Target(sites.Emptied) - offset;
        // the animation hook goes on to the off-ball pace's jog
        var expected = Cramps.Code(cave, sites, plain.Rel32Target(sites.Breath.Pace.AnimStart)).Build();
        Assert.Equal(expected, image.Read(cave, expected.Length));
        Assert.Equal(Hex("E9"), image.Read(sites.Emptied, 1));
        Assert.Equal(Hex("90"), image.Read(sites.Emptied + 5, 1));
        Assert.Equal(cave + probe.AddressOfLabel("frame"), image.Rel32Target(sites.PerFrame));
        Assert.Equal(cave + probe.AddressOfLabel("animation"), image.Rel32Target(sites.Breath.Pace.AnimStart));
        Assert.Equal(Hex("19 00 00 00 08 00 00 00 A8 00 00 00"), image.Read(sites.State + Cramps.Energy, 12));   // 25 %, 8 %, 3 s = 168 frames

        // without the off-ball pace: the overwritten instruction is replayed
        var alone = new PeImage(ExePatcher.Build(original, new PatchOptions(398, FreeDirection: false, Display: false, Breath: true, Cramps: true,
            CrampChance: 100, CrampEnergy: 100, CrampWarning: 0)));
        cave = alone.Rel32Target(sites.Emptied) - offset;
        expected = Cramps.Code(cave, sites, 0).Build();
        Assert.Equal(expected, alone.Read(cave, expected.Length));
        Assert.Equal(Hex("66 8B 44 24 08"), alone.Read(cave + expected.Length - 10, 5));
        Assert.Equal(sites.Breath.Pace.AnimStart + 5, alone.Rel32Target(cave + expected.Length - 5));
        Assert.Equal(Hex("64 00 00 00 64 00 00 00 00 00 00 00"), alone.Read(sites.State + Cramps.Energy, 12));

        // without the breath: nothing
        var noBreath = ExePatcher.Build(original, every with { Breath = false, Cramps = true });
        Assert.Equal(ExePatcher.Build(original, every with { Breath = false }), noBreath);

        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { Cramps = true, CrampChance = PatchOptions.MinCrampChance - 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { Cramps = true, CrampChance = PatchOptions.MaxCrampChance + 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { Cramps = true, CrampEnergy = PatchOptions.MinCrampEnergy - 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { Cramps = true, CrampEnergy = PatchOptions.MaxCrampEnergy + 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { Cramps = true, CrampWarning = PatchOptions.MinCrampWarning - 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { Cramps = true, CrampWarning = PatchOptions.MaxCrampWarning + 1 }));
    }

    [Fact]
    public void Lenient_handball_spares_a_ball_touched_shortly_before()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).HandballLenient);
        var sites = ExeLocator.LocateHandballLenient(original)!;
        Assert.Equal((0x4CDCBC, 0x3BE1258, 0xBD7A50), (sites.Frame, sites.Counter, sites.Step));
        Assert.Equal(new PeImage(original).Named(".rdata")!.End - 0x144, sites.State);

        var every = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true, FreeKick: true, ShotPower: 80, ShotAccuracy: 50,
            Spread: 20, SpeedGap: 300, SprintTurn: 90, Tackle: 180, LobPower: 70, LoftedAim: true, PassLead: 60, StickDeadZone: 18, CarrierTurn: 22,
            AccelerationGap: true, HeaderRise: 100, DefenceLine: 50, SuperShot: 32, OffBallPace: 200, PassPowerGauges: true, ForwardRuns: true,
            ShotGaugeSpeed: 75, CentralWidth: 140, FullbackWidth: 85, MarkingWidth: 70, ManualShots: 35, StrideWindow: true, StrongerCurve: true,
            FreeKickPower: true, AiDribble: true, RefereeLadder: true, RefereeBoxCut: true, PenaltyYellow: true, GroundPassCurve: true,
            FiveSubstitutions: true, FastTiring: true, GroundPassLift: true, BoxRush: true, StrideTurns: true, BallPush: true, StickSkills: true,
            PassAccuracy: true, LoftedThrough: true, CrossGauge: true, BodyBalance: true, CounterLongBall: true, BallHit: true, Handball: true, PressingStrategy: true);
        // without the handball the sub-option does nothing
        var without = new PeImage(ExePatcher.Build(original, every with { Handball = false, HandballLenient = true }));
        Assert.Equal([0xD9, 0x05, 0x58, 0x12, 0xBE, 0x03], without.Read(0x4CDCBC, 6));
        var plain = new PeImage(ExePatcher.Build(original, every));
        int handballCave = plain.Rel32Target(0x52FCC0);

        var image = new PeImage(ExePatcher.Build(original, every with { HandballLenient = true }));
        // the Handball cave stays where it was; the check's entry now goes through the lenient cave
        int check = image.Rel32Target(0x52FCC0);
        Assert.NotEqual(handballCave, check);
        Assert.Equal(plain.Read(handballCave, 0x80), image.Read(handballCave, 0x80));
        // validated in game on 2026-12-14 at x2 (research/patches.json: handball-lenient: raw counter under 15.0, here counter x step 2.0 under
        // 30.0 = 500 ms): cmp [copy],30.0 ; jl (signed) ; else the Handball cave
        byte[] expected = [0x81, 0x3D, 0, 0, 0, 0, 0x00, 0x00, 0xF0, 0x41, 0x7C, 0x05, 0xE9, 0, 0, 0, 0, 0x33, 0xC0, 0xC3];
        BitConverter.GetBytes(sites.State).CopyTo(expected, 2);
        BitConverter.GetBytes(handballCave - (check + 17)).CopyTo(expected, 13);
        Assert.Equal(expected, image.Read(check, expected.Length));

        // the per-frame copy, before the counter's +1: counter x frame step, then the overwritten fld and the jump back
        Assert.Equal([0xE9], image.Read(0x4CDCBC, 1));
        Assert.Equal(0x90, image.Read(0x4CDCC1, 1)[0]);
        int copy = image.Rel32Target(0x4CDCBC);
        byte[] copied = [0x50, 0xA1, 0x50, 0x7A, 0xBD, 0x00, 0xD9, 0x05, 0x58, 0x12, 0xBE, 0x03, 0xD8, 0x08, 0xD9, 0x1D, 0, 0, 0, 0, 0x58,
            0xD9, 0x05, 0x58, 0x12, 0xBE, 0x03, 0xE9];
        BitConverter.GetBytes(sites.State).CopyTo(copied, 16);
        Assert.Equal(copied, image.Read(copy, copied.Length));
        Assert.Equal(0x4CDCC2, image.Rel32Target(copy + 27));

        // the setting is the threshold: 1000 ms = 60 frames of normal speed; out of range throws
        var lenient = new PeImage(ExePatcher.Build(original, every with { HandballLenient = true, HandballLenientMs = 1000 }));
        Assert.Equal(BitConverter.GetBytes(60f), lenient.Read(lenient.Rel32Target(0x52FCC0) + 6, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { HandballLenient = true, HandballLenientMs = 50 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, every with { HandballLenient = true, HandballLenientMs = 1050 }));
    }

    [Fact]
    public void Vibration_hooks_the_per_frame_update_and_shakes_the_pad_on_the_woodwork()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).Vibration);
        var sites = ExeLocator.LocateVibration(original)!;
        Assert.Equal((0x4CDCBC, 0x3BE1258, 0xBCCE94), (sites.Frame, sites.Counter, sites.Ball));
        Assert.Equal(new PeImage(original).Named(".rdata")!.End - 0x144 - Vibration.StateSize, sites.State);
        Assert.NotEqual(0, sites.TickCount);
        Assert.NotEqual(0, sites.LoadLibrary);
        Assert.NotEqual(0, sites.ProcAddress);

        // the floats of the ball are compared as integers: the ordered form sorts like the float
        Assert.True(Vibration.Ordered(-700f) < Vibration.Ordered(-660f));
        Assert.True(Vibration.Ordered(-660f) < Vibration.Ordered(-1f));
        Assert.True(Vibration.Ordered(-1f) < Vibration.Ordered(-0.5f));
        Assert.True(Vibration.Ordered(-0.5f) < Vibration.Ordered(0.5f));
        Assert.True(Vibration.Ordered(0.5f) < Vibration.Ordered(560f));

        var every = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true, FreeKick: true, ShotPower: 80, ShotAccuracy: 50,
            BallHit: true, Handball: true, PressingStrategy: true);
        // without the option the per-frame update is the game's
        var plain = new PeImage(ExePatcher.Build(original, every));
        Assert.Equal([0xD9, 0x05, 0x58, 0x12, 0xBE, 0x03], plain.Read(0x4CDCBC, 6));

        // alone: the hook goes to the cave, which replays the fld and jumps back
        var image = new PeImage(ExePatcher.Build(original, every with { Vibration = true }));
        Assert.Equal([0xE9], image.Read(0x4CDCBC, 1));
        Assert.Equal(0x90, image.Read(0x4CDCC1, 1)[0]);
        int cave = image.Rel32Target(0x4CDCBC);
        var code = image.Read(cave, 0x200);
        // pushfd ; pushad ; mov esi,[ball] ; test esi,esi ; jz
        byte[] start = [0x9C, 0x60, 0x8B, 0x35, 0, 0, 0, 0, 0x85, 0xF6, 0x0F, 0x84];
        BitConverter.GetBytes(sites.Ball).CopyTo(start, 4);
        Assert.Equal(start, code[..start.Length]);
        // the rule validated in game on 2026-12-15 (research/patches.json: woodwork-rumble, research/scripts/vibration/rumble.py): the speed above
        // 6000, a fall of more than 20 % or a turn of 0x1000, |x| from 13380 to 13480, a post from |z| 870 to 1010 under 6.6 m, the bar from
        // -700 to -560 under |z| 1010, 250 ms of the pad at 65535 / 45000 then 500 ms of silence
        int At(byte[] bytes) => code.AsSpan().IndexOf(bytes);
        Assert.True(At([0x81, 0xFB, .. BitConverter.GetBytes(6000)]) > 0);
        Assert.True(At([0x81, 0xF9, .. BitConverter.GetBytes(0xE000)]) > 0);
        Assert.True(At([0x3D, .. BitConverter.GetBytes(13380f)]) > 0);
        Assert.True(At([0x3D, .. BitConverter.GetBytes(13480f)]) > 0);
        Assert.True(At([0x81, 0xF9, .. BitConverter.GetBytes(870f)]) > 0);
        Assert.True(At([0x81, 0xF9, .. BitConverter.GetBytes(1010f)]) > 0);
        Assert.True(At([0x81, 0xFA, .. BitConverter.GetBytes(Vibration.Ordered(-660f))]) > 0);
        Assert.True(At([0x81, 0xFA, .. BitConverter.GetBytes(Vibration.Ordered(-700f))]) > 0);
        Assert.True(At([0x81, 0xFA, .. BitConverter.GetBytes(Vibration.Ordered(-560f))]) > 0);
        Assert.True(At([0x8D, 0x90, .. BitConverter.GetBytes(500)]) > 0);
        Assert.True(At([0x8D, 0x90, .. BitConverter.GetBytes(250)]) > 0);
        Assert.True(At([0xB8, 0xFF, 0xFF, 0xC8, 0xAF]) > 0);
        Assert.True(At("xinput1_4.dll"u8.ToArray()) > 0);
        Assert.True(At("XInputSetState"u8.ToArray()) > 0);
        // the end of the cave: popad ; popfd ; the overwritten fld [counter] ; jmp back
        int end = At([0x61, 0x9D, 0xD9, 0x05, .. BitConverter.GetBytes(sites.Counter), 0xE9]);
        Assert.True(end > 0);
        Assert.Equal(0x4CDCC2, cave + end + 2 + 6 + 5 + BitConverter.ToInt32(code, end + 9));

        // with the lenient handball: the hook goes to the vibration cave, which jumps to the lenient copy that replays the fld
        var lenient = new PeImage(ExePatcher.Build(original, every with { HandballLenient = true }));
        var both = new PeImage(ExePatcher.Build(original, every with { HandballLenient = true, Vibration = true }));
        int copy = lenient.Rel32Target(0x4CDCBC);
        int caveBoth = both.Rel32Target(0x4CDCBC);
        Assert.NotEqual(copy, caveBoth);
        Assert.Equal(lenient.Read(copy, 28), both.Read(copy, 28));
        var codeBoth = both.Read(caveBoth, 0x200);
        int endBoth = codeBoth.AsSpan().IndexOf<byte>([0x61, 0x9D, 0xE9]);
        Assert.True(endBoth > 0);
        Assert.Equal(copy, caveBoth + endBoth + 2 + 5 + BitConverter.ToInt32(codeBoth, endBoth + 3));
    }

    [Fact]
    public void Body_balance_calls_go_to_a_steeper_table()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).BodyBalance);
        var sites = ExeLocator.LocateBodyBalance(original)!;
        Assert.Equal((0x483E10, 0x3BCF5AC), (sites.Function, sites.Balance));
        // the 106 calls Gureen listed (#99), checked by hand on 2026-12-08, and the 3 of the protected section
        int[] calls = [
            0x47877D, 0x48EBB8, 0x48EBDE, 0x48EDC8, 0x48F0CC, 0x48F0F7, 0x48F43B, 0x48F468, 0x48F9C6, 0x48FBCC,
            0x48FBF5, 0x48FC3A, 0x48FC63, 0x48FCB7, 0x48FCE0, 0x48FD13, 0x48FD3C, 0x49232F, 0x492358, 0x49250F,
            0x492538, 0x49257B, 0x4925A1, 0x498CF5, 0x4B43C0, 0x4B441B, 0x4B74B9, 0x4B74E2, 0x4B7528, 0x4B754E,
            0x4B75B5, 0x4B75EC, 0x4B76AA, 0x4B79FB, 0x4B7A23, 0x4CF1BC, 0x4CF1E7, 0x4E4BBE, 0x4ED1FC, 0x4EE357,
            0x4EE826, 0x4EE9B2, 0x4EF27C, 0x4EF33B, 0x4EFAED, 0x4EFB17, 0x4EFC1D, 0x515DDA, 0x545CFA, 0x545D25,
            0x547055, 0x5511BB, 0x561222, 0x56124B, 0x5612B5, 0x5612F4, 0x56135E, 0x5613D1, 0x561480, 0x561695,
            0x561881, 0x5618AF, 0x5623B5, 0x565AC5, 0x565AF0, 0x565B28, 0x565B53, 0x565B86, 0x565C12, 0x565C3D,
            0x565C74, 0x565C9F, 0x565CD2, 0x567C43, 0x567DD4, 0x568279, 0x577E69, 0x5904A1, 0x5904CC, 0x595073,
            0x595099, 0x595D9F, 0x595DC9, 0x5974A4, 0x5A2D65, 0x5A2E46, 0x5A2E87, 0x5A2EBA, 0x5A3D43, 0x5A40A6,
            0x5A4B0E, 0x5A4B41, 0x5A589B, 0x5A5A08, 0x5A8355, 0x5AA434, 0x5AA4F6, 0x5AE751, 0x5B90B5, 0x5B95ED,
            0x624B31, 0x62969C, 0x62993E, 0x629A7C, 0x629CF9, 0x629E5E,
        ];
        Assert.Equal(calls, sites.Calls.Order());
        Assert.Equal([0x4492643], sites.Pushes);
        Assert.Equal([0x4492FC4, 0x4492FF5], sites.Jumps);

        // no other option touches these sites
        var every = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true, FreeKick: true, ShotPower: 80, ShotAccuracy: 50,
            Spread: 20, SpeedGap: 300, SprintTurn: 90, Tackle: 180, LobPower: 70, LoftedAim: true, PassLead: 60, StickDeadZone: 18, CarrierTurn: 22,
            AccelerationGap: true, HeaderRise: 100, DefenceLine: 50, SuperShot: 32, OffBallPace: 200, PassPowerGauges: true, ForwardRuns: true,
            ShotGaugeSpeed: 75, CentralWidth: 140, FullbackWidth: 85, MarkingWidth: 70, ManualShots: 35, StrideWindow: true, StrongerCurve: true,
            FreeKickPower: true, AiDribble: true, RefereeLadder: true, RefereeBoxCut: true, PenaltyYellow: true, GroundPassCurve: true,
            FiveSubstitutions: true, FastTiring: true, GroundPassLift: true, BoxRush: true, StrideTurns: true, BallPush: true, StickSkills: true,
            PassAccuracy: true, LoftedThrough: true, CrossGauge: true);
        var without = new PeImage(ExePatcher.Build(original, every));
        foreach (var call in calls) Assert.Equal(0x483E10, without.Rel32Target(call));
        Assert.Equal(0x483E10, without.ReadInt32(0x4492643));
        Assert.Equal(0x483E10, without.Rel32Target(0x4492FC4));
        Assert.Equal(0x483E10, without.Rel32Target(0x4492FF5));

        var image = new PeImage(ExePatcher.Build(original, every with { BodyBalance = true }));
        int cave = image.Rel32Target(calls[0]);
        foreach (var call in calls) Assert.Equal((0xE8, cave), (image.Read(call, 1)[0], image.Rel32Target(call)));
        Assert.Equal(cave, image.ReadInt32(0x4492643));
        Assert.Equal((0xE9, cave), (image.Read(0x4492FC4, 1)[0], image.Rel32Target(0x4492FC4)));
        Assert.Equal((0xE9, cave), (image.Read(0x4492FF5, 1)[0], image.Rel32Target(0x4492FF5)));

        // validated in game on 2026-12-09 (research/patches.json: body-balance-wide), there at 0x4122C0 with its table at 0x4122D0
        byte[] validated = [0x8B, 0x44, 0x24, 0x04, 0x83, 0xE0, 0x7F, 0x0F, 0xB6, 0x80, 0xD0, 0x22, 0x41, 0x00, 0xC3, 0xCC];
        BitConverter.GetBytes(cave + 16).CopyTo(validated, 10);
        Assert.Equal(validated, image.Read(cave, 16));
        var table = image.Read(cave + 16, 128);
        Assert.Equal(Enumerable.Range(0, 128).Select(b => (byte)Math.Clamp(3 * b - 175, 0, 100)), table);
        Assert.Equal((0, 5, 35, 50, 65, 80, 95, 100), (table[58], table[60], table[70], table[75], table[80], table[85], table[90], table[99]));
    }

    [Fact]
    public void Stick_skills_follow_the_ball_push_pad_cave_and_go_back_to_the_pad_reader()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).StickSkills);
        var sites = ExeLocator.LocateStickSkills(original)!;
        Assert.Equal((0x8B7D10, 0x3A5C390, 0x10165A0, 0x1016680, 0x3BE09CC, 0x3BDC980, 0xBC3EC0),
            (sites.Push.PadEntry, sites.Push.PadBase, sites.Push.RightStick, sites.Push.LeftStick, sites.Carrier, sites.Players, sites.State));
        Assert.Equal(ExeLocator.Locate(original).Shot!.HumanScores, sites.HumanScores);

        // without the ball push the option does nothing
        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        Assert.Equal(ExePatcher.Build(original, options), ExePatcher.Build(original, options with { StickSkills = true }));

        // with it: the pad cave's last jump (back to the reader) goes to the gesture cave instead, which goes back to the reader
        var push = new PeImage(ExePatcher.Build(original, options with { BallPush = true }));
        var image = new PeImage(ExePatcher.Build(original, options with { BallPush = true, StickSkills = true }));
        int padCave = image.Rel32Target(0x8B7D10);
        Assert.Equal(push.Rel32Target(0x8B7D10), padCave);
        int padSize = CodeCaves.BallPushPad(padCave, ExeLocator.LocateBallPush(original)!).CaveBytes.Length;
        Assert.Equal(push.Read(padCave, padSize - 5), image.Read(padCave, padSize - 5));
        Assert.Equal(0x8B7D17, push.Rel32Target(padCave + padSize - 5));
        int cave = image.Rel32Target(padCave + padSize - 5);
        byte[] code = StickSkills.Code(cave, sites);
        Assert.Equal(code, image.Read(cave, code.Length));
        Assert.Equal(0x60, code[0]);                                       // pushad
        int back = Enumerable.Range(0, code.Length - 5).Single(i => code[i] == 0x61 && code[i + 1] == 0xE9);
        Assert.Equal(0x8B7D17, image.Rel32Target(cave + back + 1));        // popad ; jmp the reader after the replayed bytes
        Assert.Equal(StickSkills.Constants(), image.Read(0xBC3EC0 + 0x24, 12));
        Assert.Equal(new byte[0x24], image.Read(0xBC3EC0, 0x24));
        Assert.Equal(65536 / (2 * Math.PI), BitConverter.ToSingle(StickSkills.Constants(), 0), 2);
    }

    [Fact]
    public void Referee_ladder_rewrites_the_foul_values_and_card_lines_of_the_ten_menu_referees()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).RefereeLadder);
        Assert.Equal(0xBEB5C8, ExeLocator.LocateReferees(original)!.Table);   // the record of Mario, id 0

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var ladder = ExePatcher.Build(original, options with { RefereeLadder = true });
        var image = new PeImage(ladder);

        // only the foul values (+0x3E..+0x44, +0x46) and the card bytes (+0x4C..+0x4F) of the ten records change
        var allowed = new HashSet<int>();
        foreach (int id in RefereeLadder.Ids)
        {
            int record = 0xBEB5C8 + id * RefereeLadder.RecordSize;
            foreach (int at in Enumerable.Range(0x3E, 7).Append(0x46).Concat(Enumerable.Range(0x4C, 4))) allowed.Add(image.Offset(record + at));
        }
        var changed = Enumerable.Range(0, ladder.Length).Where(i => ladder[i] != without[i]).ToList();
        Assert.NotEmpty(changed);
        Assert.All(changed, i => Assert.Contains(i, allowed));

        // Mario and Kazuki, as validated in game on 2026-12-03 (research/patches.json: referee-ladder)
        Assert.Equal([30, 30, 30, 30, 30, 30, 30], image.Read(0xBEB5C8 + 0x3E, 7).Select(b => (int)b));
        Assert.Equal([0x20, 0x20, 0x20, 0x1D], image.Read(0xBEB5C8 + 0x4C, 4).Select(b => (int)b));
        Assert.Equal(99, image.Read(0xBED578 + 0x46, 1)[0]);
        Assert.Equal([0x6F, 0x6F, 0x6F, 0x6C], image.Read(0xBED578 + 0x4C, 4).Select(b => (int)b));
        Assert.Equal(0x63, image.Read(0xBED578 + 0x45, 1)[0]);   // the byte at +0x45 is not touched
    }

    [Fact]
    public void Referee_box_cut_replaces_the_dice_of_a_light_foul_in_the_box_with_a_cut_set_by_the_referee()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;
        static byte[] Hex(string text) => Convert.FromHexString(text.Replace(" ", ""));

        Assert.True(ExePatcher.Analyze(original).RefereeBoxCut);
        Assert.Equal(0x52BDE4, ExeLocator.LocateBoxCut(original)!.Entry);   // the push 63h of the dice

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        var built = ExePatcher.Build(original, options with { RefereeBoxCut = true });
        var image = new PeImage(built);

        // the dice (29 bytes) become jmp cave + nops
        var entry = image.Read(0x52BDE4, 29);
        Assert.Equal(0xE9, entry[0]);
        Assert.All(entry.Skip(5), b => Assert.Equal(0x90, b));
        int cave = 0x52BDE4 + 5 + BitConverter.ToInt32(entry, 1);

        // the cave is the one validated in game on 2026-12-03 (research/patches.json: box-cut), up to the jump back to the game's mov [esp+0x40],edi
        var validated = Hex("83 C4 04 8B F0 0F B6 56 12 B9 6E 00 00 00 2B CA 8D 0C C9 83 C1 28 79 02 33 C9 8B C1 33 D2 B9 50 00 00 00 F7 F1 83 F8 09 7E 05 B8 09 00 00 00 2B F8");
        Assert.Equal(validated, image.Read(cave, validated.Length));
        Assert.Equal(0xE9, image.Read(cave + validated.Length, 1)[0]);
        Assert.Equal(0x52BE01, cave + validated.Length + 5 + BitConverter.ToInt32(image.Read(cave + validated.Length + 1, 4)));

        // the box byte of the ten referees (30 for Mario, 110 for Kazuki), nothing else of the table
        byte[] box = [30, 39, 48, 57, 66, 74, 83, 92, 101, 110];
        for (int i = 0; i < RefereeLadder.Ids.Length; i++)
            Assert.Equal(box[i], image.Read(0xBEB5C8 + RefereeLadder.Ids[i] * RefereeLadder.RecordSize + 0x50, 1)[0]);
        var without = ExePatcher.Build(original, options);
        var allowed = RefereeLadder.Ids.Select(id => image.Offset(0xBEB5C8 + id * RefereeLadder.RecordSize + 0x50)).ToHashSet();
        var changedTable = Enumerable.Range(image.Offset(0xBEB5C8), 0x68 * 81).Where(i => built[i] != without[i]).ToList();
        Assert.All(changedTable, i => Assert.Contains(i, allowed));
    }

    [Fact]
    public void Penalty_yellow_gives_a_foul_in_the_box_a_yellow_and_the_game_check_and_data_are_found()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;
        static byte[] Hex(string text) => Convert.FromHexString(text.Replace(" ", ""));

        Assert.True(ExePatcher.Analyze(original).PenaltyYellow);
        var sites = ExeLocator.LocatePenaltyYellow(original)!;
        Assert.Equal((0x52C14C, 0x3BE12C9, 0x3BCDC10, 0x3BCDC00, 0x3BCDC08, 0x3BE09D8, 0x3BE09E0, 0x508FE0),
            (sites.Entry, sites.Mode, sites.Type, sites.Advantage, sites.Given, sites.FoulX, sites.FoulZ, sites.BoxTest));

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        var built = ExePatcher.Build(original, options with { PenaltyYellow = true });
        var image = new PeImage(built);

        // the cmp byte [mode],5 (7 bytes) becomes jmp cave + 2 nops
        var entry = image.Read(0x52C14C, 7);
        Assert.Equal(0xE9, entry[0]);
        Assert.Equal([0x90, 0x90], entry.Skip(5));
        int cave = 0x52C14C + 5 + BitConverter.ToInt32(entry, 1);

        // the cave is the one validated in game on 2026-12-03 (research/patches.json: penalty-yellow); its call (the box test) and its jump back are relative
        var validated = Hex("80 3D C9 12 BE 03 05 74 5C 80 3D 10 DC BC 03 00 75 53 51 FF 35 E0 09 BE 03 FF 35 D8 09 BE 03 E8 7C CC FD FF 83 C4 08 8B 54 24 38 0F BF 52 14 F7 DA 3B C2 59 75 2F C6 05 00 DC BC 03 00 C6 05 08 DC BC 03 01 83 FB 03 7D 1C BB 03 00 00 00 84 C9 75 07 0F BF 44 24 26 EB 05 0F BF 44 24 28 66 3B F0 7D 02 8B F0 80 3D C9 12 BE 03 05 E9 A2 FD FF FF");
        var cell = image.Read(cave, validated.Length);
        Assert.Equal(validated[..32], cell[..32]);
        Assert.Equal(0xE8, cell[31]);
        Assert.Equal(0x508FE0, cave + 31 + 5 + BitConverter.ToInt32(cell, 32));
        Assert.Equal(validated[36..^4], cell[36..^4]);
        Assert.Equal(0x52C14C + 7, cave + validated.Length + BitConverter.ToInt32(cell, validated.Length - 4));

        // only the hook and the cave change
        var without = ExePatcher.Build(original, options);
        var changed = Enumerable.Range(0, built.Length).Where(i => built[i] != without[i]).ToList();
        Assert.All(changed, i => Assert.True((i >= image.Offset(0x52C14C) && i < image.Offset(0x52C14C) + 7) || (i >= image.Offset(cave) && i < image.Offset(cave) + validated.Length)));
    }

    [Fact]
    public void Stronger_curl_lowers_the_curl_step_of_the_shots_only_and_free_kick_power_scales_the_set_piece_speed()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var report = ExePatcher.Analyze(original);
        Assert.True(report.StrongerCurve);
        Assert.True(report.FreeKickPower);
        var found = ExeLocator.LocateShotCurve(original, 0x5BBC9A)!;
        Assert.Equal(0x47814D, found.Clear);
        Assert.Equal(0x475D76, found.Step);   // "jz ; add [ecx],ax ; jmp ; sub [ecx],ax ; add word [ebx],0x40" at the ball flight's ground contact
        var plain = new PeImage(original);
        Assert.Equal(plain.Named(".rdata")!.End - 0x107, found.Flag);   // the byte after the pass curve's
        Assert.Equal([0x74, 0x05, 0x66, 0x01, 0x01, 0xEB, 0x03, 0x66, 0x29, 0x01, 0x66, 0x83, 0x03, 0x40, 0x8B, 0x1E], plain.Read(0x475D76, 16));

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        var curve = ExePatcher.Build(original, options with { StrongerCurve = true });
        var curveImage = new PeImage(curve);
        byte[] flag = BitConverter.GetBytes(found.Flag);

        // research/patches.json: shot-curve-only, validated in game on 2026-12-03 (here at other addresses): the shot's kick call sets the flag to 2 and goes on
        Assert.Equal(0xE8, curve[curveImage.Offset(0x5BBC9A)]);
        int flagCave = curveImage.Rel32Target(0x5BBC9A);
        Assert.Equal([0xC6, 0x05, .. flag, 0x02, 0xE9], curveImage.Read(flagCave, 8));
        Assert.Equal(plain.Rel32Target(0x5BBC9A), curveImage.Rel32Target(flagCave + 7));   // the call's old target: the kick function, on this build

        // the kick function halves the flag (2 -> 1 for the shot's own kick, 1 -> 0 at the next one), then does what the game did
        int halve = curveImage.Rel32Target(0x47814D);
        Assert.Equal([0x9C, 0x50, 0xA0, .. flag, 0xD0, 0xE8, 0xA2, .. flag, 0x58, 0x9D, 0x8B, 0x0D, 0x94, 0xCE, 0xBC, 0x00, 0xE9], curveImage.Read(halve, 23));
        Assert.Equal(0x478153, curveImage.Rel32Target(halve + 22));

        // the ground contact adds 0x0C (19 % of 0x40) to a shot's curl, 0x40 to the others'
        // the replaced 14 bytes end before the mov ebx,[esi], which a jump from earlier in the function (0x475D12) targets: it must stay as it is
        int contact = curveImage.Rel32Target(0x475D76);
        Assert.Equal(Enumerable.Repeat((byte)0x90, 9).ToArray(), curveImage.Read(0x475D7B, 9));
        Assert.Equal([0x8B, 0x1E], curveImage.Read(0x475D84, 2));
        byte[] expectedContact = [0x74, 0x05, 0x66, 0x01, 0x01, 0xEB, 0x03, 0x66, 0x29, 0x01, 0x80, 0x3D, .. flag, 0x00, 0x74, 0x07, 0x66, 0x81, 0x03, 0x0C, 0x00, 0xEB, 0x04, 0x66, 0x83, 0x03, 0x40, 0xE9];
        Assert.Equal(expectedContact, curveImage.Read(contact, expectedContact.Length));
        Assert.Equal(0x475D84, curveImage.Rel32Target(contact + expectedContact.Length - 1));

        // the step follows the setting; out of range throws
        var strong = new PeImage(ExePatcher.Build(original, options with { StrongerCurve = true, StrongerCurvePercent = 10 }));
        Assert.Equal([0x66, 0x81, 0x03, 0x06, 0x00], strong.Read(strong.Rel32Target(0x475D76) + 19, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { StrongerCurve = true, StrongerCurvePercent = 4 }));

        // the kick call of the shot function goes to a cave that scales the speed of a set piece by the shooter's shot power,
        // then to the kick function; validated in game on 2026-12-01 (research/patches.json: free-kick-power)
        var shot = ExeLocator.Locate(original).Shot!;
        var power = ExePatcher.Build(original, options with { FreeKickPower = true });
        var image = new PeImage(power);
        int cave = image.Rel32Target(0x5BBC9A);
        Assert.Equal(0xE8, power[image.Offset(0x5BBC9A)]);
        byte[] expected =
        [
            0x80, 0x3D, .. BitConverter.GetBytes(shot.HumanScores + CodeCaves.SetPieceOffset), 0x00, 0x74, 0x3B,   // cmp byte [set piece],0 ; je kick
            0x8B, 0x54, 0x24, 0x04, 0x0F, 0xB6, 0x42, 0x12, 0xC1, 0xE0, 0x05, 0x0F, 0xB6, 0x52, 0x11, 0x03, 0xC2,   // the shooter's stats
            0x69, 0xC0, 0x48, 0x03, 0x00, 0x00, 0x0F, 0xB6, 0x80, .. BitConverter.GetBytes(shot.FavouredFoot + CodeCaves.ShotPowerStat),
            0x83, 0xE0, 0x7F, 0x83, 0xC0, 0x16, 0x83, 0xF8, 0x64, 0x7D, 0x03, 0x6A, 0x64, 0x58,   // and 0x7F ; add 22 ; max(100, ...)
            0x0F, 0xAF, 0x44, 0x24, 0x0C, 0x99, 0x6A, 0x64, 0x59, 0xF7, 0xF9, 0x89, 0x44, 0x24, 0x0C,   // speed = speed * eax / 100
            0xE9,
        ];
        Assert.Equal(expected, power.AsSpan(image.Offset(cave), expected.Length).ToArray());
        Assert.Equal(shot.KickEntry, image.Rel32Target(cave + expected.Length - 1));   // jmp kick function

        // with the shot accuracy, the cave goes first and jumps to the accuracy cave
        var both = ExePatcher.Build(original, options with { FreeKickPower = true, ShotAccuracy = 50 });
        var bothImage = new PeImage(both);
        int first = bothImage.Rel32Target(0x5BBC9A);
        int accuracyCave = bothImage.Rel32Target(first + expected.Length - 1);
        Assert.NotEqual(shot.KickEntry, accuracyCave);
        Assert.True(FindKickJump(both, bothImage, accuracyCave, shot.KickEntry) >= 0);   // the accuracy cave still ends with the jump to the kick function

        // the stronger curl chains on both hooked places: its call cave goes on to the free kick power's cave, its kick function cave to the pass curve's
        var chained = ExePatcher.Build(original, options with { FreeKickPower = true, GroundPassCurve = true, StrongerCurve = true });
        var chainedImage = new PeImage(chained);
        int curveCave = chainedImage.Rel32Target(0x5BBC9A);
        int powerCave = chainedImage.Rel32Target(curveCave + 7);
        Assert.Equal(0x80, chained[chainedImage.Offset(powerCave)]);   // the free kick power's cave: cmp byte [set piece],0
        int halving = chainedImage.Rel32Target(0x47814D);
        int clearing = chainedImage.Rel32Target(halving + 16);   // after pushfd ... popfd: the pass curve's cave, which clears its own flag
        Assert.Equal([0xC6, 0x05], chainedImage.Read(clearing, 2));
        Assert.Equal(0x478153, chainedImage.Rel32Target(clearing + 13));
    }

    private static int FindKickJump(byte[] exe, PeImage image, int cave, int kickEntry)
    {
        // the accuracy cave ends with "jmp kick function"
        int start = image.Offset(cave);
        for (int i = 0; i < 700; i++)
            if (exe[start + i] == 0xE9 && image.Rel32Target(cave + i) == kickEntry) return i;
        return -1;
    }

    [Fact]
    public void Stride_window_shortens_the_wait_before_the_carriers_next_dribbling_stride()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).StrideWindow);
        var sites = ExeLocator.LocateStrideWindow(original)!;
        Assert.Equal(0x4E39A5, sites.Shift);   // sar edx,2 of the /10 in back_to_dribble_stride
        Assert.Equal(0x4E39AE, sites.Base);    // mov edx,11h: the frames to wait, 17 - stat / 10

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { StrideWindow = true });
        var image = new PeImage(with);
        var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
        Assert.Equal([image.Offset(sites.Shift), image.Offset(sites.Base)], changed);
        Assert.Equal(1, with[image.Offset(sites.Shift)]);      // validated in game as research/patches.json: agility-window (23 - stat / 5)
        Assert.Equal(23, with[image.Offset(sites.Base)]);
        Assert.Equal(0xBA, with[image.Offset(sites.Base) - 1]);   // still mov edx,imm32
    }

    /// <summary>
    /// The AI dribbling block, validated in game on 2026-12-02 (research/patches.json: ai-touch360b) at 0x5D4C70, chained before
    /// the installed relay cave: its last 5 bytes (the jmp to that cave) are not part of the block. With the run taken half way and
    /// the nudge at 0x200, validated in game on 2026-12-08 (research/patches.json: ai-dribble-half, over the 1.43 exe's block).
    /// </summary>
    private const string AiDribbleValidated =
        "8B 44 24 04 8A 48 16 80 F9 02 74 0E 80 F9 13 74 09 80 F9 19 0F 85 0D 01 00 00 66 F7 44 24 08 FF 1F 0F 85 00 01 00 00 8A 10 B9 D0 EC BC 03 " +
        "3A 11 0F 84 F1 00 00 00 83 C1 28 81 F9 10 EE BC 03 7C ED 56 8B F0 0F B7 46 28 A9 FF 1F 00 00 74 27 0F B7 4C 24 0C 8B D0 2B D1 0F BF D2 " +
        "8B C2 85 C0 7D 02 F7 D8 3D 00 10 00 00 7F 0C D1 FA 66 01 54 24 0C E9 B0 00 00 00 FF 76 70 FF 76 6C 56 E8 DE 22 EC FF 83 C4 0C 0F B7 C0 " +
        "A9 FF 1F 00 00 74 24 0F B7 4C 24 0C 8B D0 2B D1 0F BF D2 85 D2 7D 02 F7 DA 81 FA 00 10 00 00 7F 0A 66 89 44 24 0C E9 73 00 00 00 0F B7 " +
        "46 2C 0F B7 C0 A9 FF 1F 00 00 74 24 0F B7 4C 24 0C 8B D0 2B D1 0F BF D2 85 D2 7D 02 F7 DA 81 FA 00 10 00 00 7F 0A 66 89 44 24 0C E9 41 " +
        "00 00 00 FF 76 70 FF 76 6C 56 E8 6F 22 EC FF 83 C4 0C 0F B7 C0 0F B7 4C 24 0C 8B D0 2B D1 0F BF D2 81 FA 00 02 00 00 7E 05 BA 00 02 00 " +
        "00 81 FA 00 FE FF FF 7D 05 BA 00 FE FF FF 85 D2 74 05 66 01 54 24 0C 5E";

    /// <summary>
    /// The AI touchline block, validated in game on 2026-12-07 (research/patches.json: ai-touchline2) at 0x5D7200, chained before
    /// the installed relay cave: its last 5 bytes (the jmp to that cave) are not part of the block.
    /// </summary>
    private const string AiTouchlineValidated =
        "8B 44 24 04 8A 48 16 80 F9 02 74 0A 80 F9 13 74 05 80 F9 19 75 73 8A 10 B9 D0 EC BC 03 3A 11 74 68 83 C1 28 81 F9 10 EE BC 03 7C F1 51 " +
        "D9 80 E8 00 00 00 DB 1C 24 59 0F BF 54 24 08 81 F9 00 1E 00 00 7F 0A 81 F9 00 E2 FF FF 7C 1A EB 3B 85 D2 7F 37 81 FA 00 C0 FF FF 7C 06 " +
        "66 BA 00 02 EB 24 66 BA 00 7E EB 1E 81 FA 00 80 FF FF 74 12 85 D2 7C 17 81 FA 00 40 00 00 7F 06 66 BA 00 FE EB 04 66 BA 00 82 66 89 54 " +
        "24 08";

    [Fact]
    public void Ai_dribbling_takes_the_computers_touches_off_the_8_directions_and_keeps_them_in_at_the_touchline()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).AiDribble);
        var dribble = ExeLocator.Locate(original).Dribble!;
        Assert.Equal(0x3BCECD0, dribble.PadPlayers);       // the pads' controlled players, 8 slots of 0x28 bytes
        Assert.Equal(0x3BCEE10, dribble.PadPlayersEnd);
        Assert.Equal(0x496FD0, dribble.AnglePoint);        // angle_to_point(player, x, z)

        // the two blocks are the ones validated in game: the touchline one (short jumps only, the same bytes anywhere), then the
        // 8 directions one, built here where it was validated (its calls to angle_to_point are relative)
        var touchline = AiTouchlineValidated.Split(' ').Select(b => Convert.ToByte(b, 16)).ToArray();
        var directions = AiDribbleValidated.Split(' ').Select(b => Convert.ToByte(b, 16)).ToArray();
        Assert.Equal(CodeCaves.RelayAiTouchlineSize, touchline.Length);
        Assert.Equal(CodeCaves.RelayAiDribbleSize, directions.Length);
        int blocks = touchline.Length + directions.Length;
        var alone = CodeCaves.KickRelay(0x5D4C70 - touchline.Length, dribble, null, closeDribble: false, aiDribble: true).CaveBytes;
        Assert.Equal(touchline, alone[..touchline.Length]);
        Assert.Equal(directions, alone[touchline.Length..blocks]);
        Assert.Equal(CodeCaves.KickRelaySize(direction: false, closeDribble: false, aiDribble: true), alone.Length);
        Assert.Equal(new byte[] { 0x8B, 0x4C, 0x24, 0x0C, 0x8B, 0xC1, 0xE9 }, alone[blocks..(blocks + 7)]);   // the replayed bytes, jmp back

        // alone, the option installs the relay hook; with the free direction and close dribbling, it comes first in the same cave
        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { AiDribble = true });
        int cave = AssertSameExceptKickRelay(without, with, CodeCaves.KickRelaySize(direction: false, closeDribble: false, aiDribble: true));
        int caveVa = KickRelay + 5 + BitConverter.ToInt32(with, new PeImage(with).Offset(KickRelay) + 1);
        var expected = CodeCaves.KickRelay(caveVa, dribble, null, closeDribble: false, aiDribble: true).CaveBytes;
        Assert.Equal(expected, with[cave..(cave + expected.Length)]);
        Assert.Equal(touchline, with[cave..(cave + touchline.Length)]);
        int back = blocks + 6;   // the jmp after the replayed bytes
        Assert.Equal(KickRelay + 6, caveVa + back + 5 + BitConverter.ToInt32(with, cave + back + 1));

        var all = new PatchOptions(398, FreeDirection: true, CloseDribble: true, AiDribble: true);
        var built = ExePatcher.Build(original, all);
        var image = new PeImage(built);
        int relayCave = image.Offset(KickRelay + 5 + BitConverter.ToInt32(built, image.Offset(KickRelay) + 1));
        Assert.Equal(touchline, built[relayCave..(relayCave + touchline.Length)]);
        Assert.Equal(alone[touchline.Length..(touchline.Length + 20)], built[(relayCave + touchline.Length)..(relayCave + touchline.Length + 20)]);   // up to the first relative jump
        Assert.Equal(0x8B, built[relayCave + blocks]);        // then the free direction's mov eax,[esp]
        Assert.Equal(0x04, built[relayCave + blocks + 1]);
    }

    [Fact]
    public void Close_dribble_alone_is_detected_as_patched()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var built = ExePatcher.Build(original, new PatchOptions(398, FreeDirection: false, Display: false, CloseDribble: true));
        Assert.True(ExePatcher.Analyze(built).AlreadyPatched);
        Assert.False(ExePatcher.IsSupported(built));
    }

    [Fact]
    public void Free_kick_hooks_the_set_piece_shot_the_kick_entry_and_the_ball_weight()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).FreeKick);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { FreeKick = true });

        // measured in game: call shot at 0x58CC11, kick function at 0x478020, fadd [weight] at 0x475EEF
        var image = new PeImage(with);
        Assert.Equal(0xE9, with[image.Offset(0x58CC11)]);
        int cave = image.Rel32Target(0x58CC11);
        Assert.Equal(cave + 76, image.Rel32Target(0x478020));
        Assert.Equal(cave + 102, image.Rel32Target(0x475EEF));
        Assert.Equal(0x5B9130, image.Rel32Target(cave + 59));                // the cave still calls the shot, after reading the sticks
        Assert.Equal(1.88f, image.ReadFloat(cave + FreeKickCaveSize - 4));   // 1 % of 188
        Assert.Equal(0x1016680 + 2, image.ReadInt32(cave + 26));             // pad magnitudes of the stick table
        Assert.Equal(0x10, with[image.Offset(cave + 40)]);                  // stick pushed up
        Assert.Equal(0x3BCEE48, image.ReadInt32(cave + 9));                  // the D-pad's up first: the pads' held buttons
        Assert.Equal(50, PercentInCave(with, image, cave));
        var heavier = ExePatcher.Build(original, options with { FreeKick = true, FreeKickWeight = 100 });
        Assert.Equal(100, PercentInCave(heavier, new PeImage(heavier), cave));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { FreeKick = true, FreeKickWeight = 500 }));

        // only those 3 entries (5 + 7 + 6 bytes) and the cave change (.rdata is already writable for close dribbling)
        var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
        int[] entries = [.. Range(image, 0x58CC11, 5), .. Range(image, 0x478020, 7), .. Range(image, 0x475EEF, 6)];
        Assert.DoesNotContain(changed.Except(entries), i => i < image.Offset(cave) || i >= image.Offset(cave) + FreeKickCaveSize);

        // test keys: the first kick sets up a Kitserver hook (F2: texts for 0 to 200 %, F3 and F4: 0 to 100 %)
        var debug = ExePatcher.Build(original, options with
        {
            FreeKick = true, FreeKickDebug = true, ShotPower = 80, ShotPowerDebug = true, ShotAccuracy = 50, ShotAccuracyDebug = true,
        });
        var debugImage = new PeImage(debug);
        int debugCave = debugImage.Rel32Target(0x58CC11);   // after the texts and test keys caves
        Assert.Equal(debugCave + 76, debugImage.Rel32Target(0x478020));
        Assert.Equal(debugCave + 287, debugImage.Rel32Target(0x475EEF));   // the kick part also learns the human teams
        // by the active player's team (+0x12), which the teams keep when they change ends at half-time
        byte[] teamRead = [0x0F, 0xB6, 0xA8, .. BitConverter.GetBytes(0x3BDC980 + 0x12)];
        Assert.True(debug.AsSpan(debugImage.Offset(debugCave), 287).IndexOf(teamRead) > 0);
        int setUp = debugImage.Rel32Target(debugCave + 76 + 10);
        var text = System.Text.Encoding.ASCII.GetString(debug, debugImage.Offset(setUp), 600);
        Assert.Contains("kload.dll\0KDrawText\0HookFunction\0", text);
        var keysCode = debug.AsSpan(debugImage.Offset(setUp), 600);
        int firstTexts = keysCode.IndexOf(new byte[] { 0x69, 0xC0 }), secondTexts = firstTexts + 6 + keysCode[(firstTexts + 6)..].IndexOf(new byte[] { 0x69, 0xC0 });
        string Texts(int imul) => System.Text.Encoding.ASCII.GetString(debug, debugImage.Offset(debugImage.ReadInt32(setUp + imul + 7)), 1000);
        Assert.Contains(ExePatcher.Ascii(Loc.T("Overlay.FreeKickWeight", 200)), Texts(firstTexts));
        Assert.Contains(ExePatcher.Ascii(Loc.T("Overlay.ShotPower", 100)), Texts(secondTexts));
        int thirdTexts = secondTexts + 6 + keysCode[(secondTexts + 6)..].IndexOf(new byte[] { 0x69, 0xC0 });
        Assert.Contains(ExePatcher.Ascii(Loc.T("Overlay.ShotAccuracy", 100)), Texts(thirdTexts));

        // shot power: the shot function's entry jumps to code that scales the power, F3's percent first
        int shotCave = debugImage.Rel32Target(0x5B9130);
        Assert.Equal(new byte[] { 0xC6, 0x05 }, debug.AsSpan(debugImage.Offset(shotCave + 10), 2).ToArray());   // flags a set piece (after saving the direction asked)
        Assert.Equal(0x58CC16, debugImage.ReadInt32(shotCave + 21));         // set piece shots keep their power
        Assert.Equal(debugCave + 64, debugImage.ReadInt32(shotCave + 28));   // and those through the free kick cave
        // aim: the shot's kick call goes through code that brings the direction and height closer to the ones asked
        int kickCall = debugImage.Rel32Target(0x5BBC9A);
        Assert.NotEqual(0x478020, kickCall);
        Assert.Equal(0xE9, debug[debugImage.Offset(0x478020)]);              // still reaches the kick function's hook
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { ShotPower = 40 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { ShotAccuracy = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { ShotAccuracy = 50, LobPower = 30 }));

        // each one alone: power without the aim hook, accuracy with the entry (it keeps the direction asked)
        var power = new PeImage(ExePatcher.Build(original, options with { ShotPower = 80 }));
        Assert.Equal(0x478020, power.Rel32Target(0x5BBC9A));
        var accuracy = new PeImage(ExePatcher.Build(original, options with { ShotAccuracy = 50 }));
        Assert.NotEqual(0x478020, accuracy.Rel32Target(0x5BBC9A));
        Assert.Equal(0x58CC16, accuracy.ReadInt32(accuracy.Rel32Target(0x5B9130) + 21));
        // a set piece (flagged by the entry) skips the accuracy: its kick call goes straight to the kick function
        int accuracyCave = accuracy.Rel32Target(0x5BBC9A), flag = accuracy.ReadInt32(accuracy.Rel32Target(0x5B9130) + 12);
        Assert.Equal(flag, accuracy.ReadInt32(accuracyCave + 22));   // after the human team check: cmp byte [set piece],0

        // a lob (L1 held, 0x400 in player+0xB0) is lowered to 75 % of its height and gets the lob power (70 % here) on its speed, as set in game on 2026-11-30 (research/patches.json: lob-flatter)
        var lob = ExePatcher.Build(original, options with { ShotAccuracy = 0, LobPower = 70 });
        var lobImage = new PeImage(lob);
        int lobCave = lobImage.Offset(lobImage.Rel32Target(0x5BBC9A));
        Assert.True(lob.AsSpan(lobCave, 300).IndexOf(new byte[] { 0xF7, 0x80, 0xB0, 0, 0, 0, 0x00, 0x04, 0, 0 }) > 0);
        Assert.True(lob.AsSpan(lobCave, 300).IndexOf(new byte[] { 0x8B, 0x44, 0x24, 0x10, 0x6B, 0xC0, 70 }) > 0);
        Assert.True(lob.AsSpan(lobCave, 300).IndexOf(new byte[] { 0x8B, 0x44, 0x24, 0x14, 0x6B, 0xC0, CodeCaves.LobHeight }) > 0);
        // the share follows the shooter's shot accuracy (stat +0x12): movzx eax,byte [eax+stats+0x12], floor 20 %
        byte[] accuracyRead = [0x0F, 0xB6, 0x80, .. BitConverter.GetBytes(0x3BCF5A8 + CodeCaves.ShotAccuracyStat)];
        Assert.True(lob.AsSpan(lobCave, 300).IndexOf(accuracyRead) > 0);
        Assert.True(lob.AsSpan(lobCave, 300).IndexOf(new byte[] { 0x83, 0xF8, CodeCaves.AccuracyFloor }) > 0);

        // alone, it makes .rdata writable and is detected as patched
        var alone = ExePatcher.Build(original, new PatchOptions(398, false, Display: false, FreeKick: true));
        Assert.Equal(0x80000000u, BitConverter.ToUInt32(alone, RdataFlagsOffset(alone)) & 0x80000000u);
        Assert.True(ExePatcher.Analyze(ExePatcher.Build(original, new PatchOptions(398, false, Display: false, FreeKick: true))).AlreadyPatched);

        static IEnumerable<int> Range(PeImage image, int va, int length) => Enumerable.Range(image.Offset(va), length);

        // "test eax,eax ; jne ; mov eax,percent" in the weight part
        static int PercentInCave(byte[] exe, PeImage image, int cave)
        {
            int at = exe.AsSpan(image.Offset(cave), FreeKickCaveSize).IndexOf(new byte[] { 0x85, 0xC0, 0x75, 0x05, 0xB8 });
            return BitConverter.ToInt32(exe, image.Offset(cave) + at + 5);
        }
    }

    /// <summary>Free kick cave without the test key: shot (76), kick (26), weight (51), 1 % of the weight (4).</summary>
    private const int FreeKickCaveSize = 76 + 26 + 51 + 4;

    [Fact]
    public void Spread_moves_the_targets_across_the_pitch_only()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).Spread);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { Spread = 20 });

        // measured in game: the target setter (player, x, z) at 0x4C9DC0, players from 0x3BDC980 (0x240 each)
        var image = new PeImage(with);
        Assert.Equal(0xE9, with[image.Offset(0x4C9DC0)]);
        int cave = image.Rel32Target(0x4C9DC0);
        var code = with.AsSpan(image.Offset(cave), 200);
        Assert.True(code.IndexOf((byte[])[0xBF, .. BitConverter.GetBytes(0x3BDC980 + 0x240)]) >= 0);   // mov edi,players+1
        Assert.True(code.IndexOf((byte[])[0xB8, .. BitConverter.GetBytes(20)]) >= 0);                  // mov eax,20 %
        Assert.True(code.IndexOf(new byte[] { 0xD9, 0x5C, 0x24, 0x30 }) >= 0);                              // fstp [esp+0x30] ; z
        Assert.True(code.IndexOf(new byte[] { 0xD9, 0x5C, 0x24, 0x2C }) < 0);                               // x is left alone

        // only the setter's first 5 bytes and the cave change
        var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
        Assert.All(changed, i => Assert.True(i - image.Offset(0x4C9DC0) is >= 0 and < 5 || i - image.Offset(cave) is >= 0 and < 200));
        Assert.True(ExePatcher.Analyze(ExePatcher.Build(original, new PatchOptions(398, false, Display: false, Spread: 20))).AnyFix);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { Spread = 50 }));
    }

    [Fact]
    public void Off_ball_pace_caps_the_speed_of_the_players_placing_themselves()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).OffBallPace);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { OffBallPace = 100 });   // the bytes below ran in matches at 100 %
        var image = new PeImage(with);

        // measured in game: the speed the running animation asks for is in edi at 0x4D34F5 (mov ecx,[esi+4] ; xor edx,edx),
        // and the function stepping the speed towards a speed (player, speed aimed at, step) opens with jmp [0x44603DC] at 0x48FEF0
        const int animation = 0x4D34F5, mover = 0x48FEF0;
        Assert.Equal(0xE9, with[image.Offset(animation)]);
        Assert.Equal(0xE9, with[image.Offset(mover)]);
        Assert.Equal(0x90, with[image.Offset(mover) + 5]);
        int animationCave = image.Rel32Target(animation), moverCave = image.Rel32Target(mover);

        // the two caves, byte for byte (the encodings are those that ran in matches, pace12 in research/patches.json, with the
        // distance scaled by imul ecx,ecx,256 ; shr ecx,8 for 100 %): state 7 only, the runs (modes 9, 0x0A, 0x0F) left alone,
        // 0x600 + 100 % of the distance; in front, the defenders (roles 1-7) of the side without the ball while the ball is in their half (issue #118, no research/patches.json entry: the block is a mirror of the forwards one, checked below), and the forwards (role 0x18 and over) whose side has the ball more than 0x1400 into the
        // half they attack are left alone (issue #64, pace-box-forwards in research/patches.json); the first replays the 5 bytes, the second the jmp [pointer]
        const string animationCode =
            "8A 4E 10 FE C9 80 F9 06 77 2C 0F B6 4E 12 80 B9 E7 09 BE 03 00 74 1F 8B 0D 94 CE BC 00 85 C9 74 15 D9 41 10 DE 4E 14 83 EC 04 DB 1C 24 59 85 C9 0F 8C 8C 00 00 00 " +
            "80 7E 10 18 72 30 0F B6 4E 12 80 B9 E7 09 BE 03 00 75 23 8B 0D 94 CE BC 00 85 C9 74 19 D9 41 10 DE 4E 14 83 EC 04 DB 1C 24 59 81 F9 00 14 00 00 0F 8F 56 00 00 00 " +
            "80 3D A4 0A BE 03 00 75 4D 80 7E 16 07 75 47 8A 8E DD 01 00 00 80 E9 09 80 F9 01 76 39 80 F9 06 74 34 D9 46 6C D8 A6 E0 00 00 00 D9 E1 " +
            "D9 46 70 D8 A6 E8 00 00 00 D9 E1 DE C1 83 EC 04 DB 1C 24 59 69 C9 00 01 00 00 C1 E9 08 81 C1 00 06 00 00 " +
            "3B F9 7E 02 8B F9 8B 4E 04 33 D2 E9";
        const string moverCode =
            "50 51 8B 44 24 0C 3D 80 C9 BD 03 0F 82 D1 00 00 00 3D 40 FD BD 03 0F 83 C6 00 00 00 " +
            "8A 48 10 FE C9 80 F9 06 77 2C 0F B6 48 12 80 B9 E7 09 BE 03 00 74 1F 8B 0D 94 CE BC 00 85 C9 74 15 D9 41 10 DE 48 14 83 EC 04 DB 1C 24 59 85 C9 0F 8C 90 00 00 00 " +
            "80 78 10 18 72 30 0F B6 48 12 80 B9 E7 09 BE 03 00 75 23 8B 0D 94 CE BC 00 85 C9 74 19 D9 41 10 DE 48 14 83 EC 04 DB 1C 24 59 81 F9 00 14 00 00 0F 8F 5A 00 00 00 " +
            "80 3D A4 0A BE 03 00 75 51 80 78 16 07 75 4B 8A 88 DD 01 00 00 80 E9 09 80 F9 01 " +
            "76 3D 80 F9 06 74 38 D9 40 6C D8 A0 E0 00 00 00 D9 E1 D9 40 70 D8 A0 E8 00 00 00 D9 E1 DE C1 83 EC 04 DB 1C 24 59 " +
            "69 C9 00 01 00 00 C1 E9 08 81 C1 00 06 00 00 3B 4C 24 10 7D 04 89 4C 24 10 59 58 FF 25 DC 03 46 04";
        var firstExpected = Convert.FromHexString(animationCode.Replace(" ", ""));
        var secondExpected = Convert.FromHexString(moverCode.Replace(" ", ""));
        Assert.Equal(firstExpected, with.AsSpan(image.Offset(animationCave), firstExpected.Length).ToArray());
        Assert.Equal(animation + 5, animationCave + firstExpected.Length + 4 + BitConverter.ToInt32(with, image.Offset(animationCave) + firstExpected.Length));   // jumps back after the 5 bytes
        Assert.Equal(secondExpected, with.AsSpan(image.Offset(moverCave), secondExpected.Length).ToArray());

        // the third hook, at the entry of the function starting an animation (anim_start, mov ax,[esp+8]): a running animation asked
        // for a capped player becomes the post-goal jog 1030 (cap under 0xE00) or the end-of-match walk 1166 (under 0x780), and
        // the call returns when he already plays it. As validated in game on 2026-12-10 (research/patches.json on research/sliding:
        // trotcap75, cave 0x5D9600, 75 %), but the jump back and one encoding: the shared cap block's jg (forwards with the ball deep)
        // is the near 0F 8F of the two other pace caves where the prototype had the short 7F, so the cave is 4 bytes longer
        const int animStart = 0x65D7D0;
        Assert.Equal(0xE9, with[image.Offset(animStart)]);
        int trotCave = image.Rel32Target(animStart);
const string trotCode =
            "50 51 52 56 0F B7 44 24 18 66 3D B6 00 74 41 66 3D BF 00 74 3B 66 3D B8 02 74 35 66 3D C0 02 74 2F 66 3D B4 02 74 29 66 3D C4 00 74 23 66 3D C2 00 74 1D 66 3D 2B 00 74 17 66 3D C5 " +
            "00 74 11 66 3D C3 00 74 0B 66 3D 2D 00 74 05 E9 07 01 00 00 8B 54 24 14 BE C0 CB BD 03 B9 16 00 00 00 39 56 04 74 0E 81 C6 40 02 00 00 49 75 F2 E9 E6 00 00 00 8A 4E 10 FE C9 80 F9 06 77 2C 0F B6 4E 12 80 B9 E7 09 BE 03 00 74 1F 8B 0D 94 CE BC 00 85 C9 74 15 D9 41 10 DE 4E 14 83 EC 04 DB 1C 24 59 85 C9 0F 8C B0 00 00 00 80 7E 10 18 72 30 0F " +
            "B6 4E 12 80 B9 E7 09 BE 03 00 75 23 8B 0D 94 CE BC 00 85 C9 74 19 D9 41 10 DE 4E 14 83 EC 04 DB 1C 24 59 81 F9 00 14 00 00 0F 8F 7A 00 00 00 80 3D A4 0A BE 03 00 75 71 80 7E 16 07 " +
            "75 6B 8A 8E DD 01 00 00 80 E9 09 80 F9 01 76 5D 80 F9 06 74 58 D9 46 6C D8 A6 E0 00 00 00 D9 E1 D9 46 70 D8 A6 E8 00 00 00 D9 E1 DE C1 83 EC 04 DB 1C 24 59 69 C9 C0 00 00 00 C1 E9 " +
            "08 81 C1 00 06 00 00 81 F9 80 07 00 00 73 06 66 B8 8E 04 EB 0C 81 F9 00 0E 00 00 73 14 66 B8 06 04 66 89 44 24 18 66 39 42 30 75 05 5E 5A 59 58 C3 5E 5A 59 58 66 8B 44 24 08 E9";
        var trotExpected = Convert.FromHexString(trotCode.Replace(" ", ""));
        var sites = ExeLocator.LocateOffBallPace(original)!;
        Assert.Equal(CodeCaves.OffBallPaceTrot(trotCave, sites, 100).CaveBytes, with.AsSpan(image.Offset(trotCave), trotExpected.Length + 4).ToArray());   // built at 100 %
        Assert.Equal(animStart + 5, trotCave + trotExpected.Length + 4 + BitConverter.ToInt32(with, image.Offset(trotCave) + trotExpected.Length));
        Assert.Equal(animStart, sites.AnimStart);
        Assert.Equal(trotExpected, CodeCaves.OffBallPaceTrot(0x5D9600, sites, 75).CaveBytes.AsSpan(0, trotExpected.Length).ToArray());

        // the percent is the scale: 50 % -> 128, 200 % -> 512
        Assert.Equal(128, CodeCaves.OffBallPaceScale(50));
        Assert.Equal(512, CodeCaves.OffBallPaceScale(200));
        var half = ExePatcher.Build(original, options with { OffBallPace = 50 });
        Assert.Equal(0x80, half[image.Offset(animationCave) + 54 + 54 + 58 + 9]);   // imul ecx,ecx,128: the scale's low byte (after the defenders, the forwards and restart state tests)

        // nothing else changes: the two entries and the two caves
        int firstSize = firstExpected.Length + 4, secondSize = secondExpected.Length, trotSize = trotExpected.Length + 4;
        var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
        Assert.All(changed, i =>
            Assert.True(i - image.Offset(animation) is >= 0 and < 5 || i - image.Offset(mover) is >= 0 and < 6
                || i - image.Offset(animationCave) is >= 0 && i - image.Offset(animationCave) < firstSize
                || i - image.Offset(moverCave) is >= 0 && i - image.Offset(moverCave) < secondSize
                || i - image.Offset(animStart) is >= 0 and < 5 || i - image.Offset(trotCave) is >= 0 && i - image.Offset(trotCave) < trotSize));
        Assert.True(ExePatcher.Analyze(ExePatcher.Build(original, new PatchOptions(398, false, Display: false, OffBallPace: 100))).AnyFix);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { OffBallPace = 10 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { OffBallPace = 500 }));
    }

    [Fact]
    public void Speed_gap_rebuilds_the_maximum_running_speed_around_a_player_at_75()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).SpeedGap);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { SpeedGap = 300 });

        // measured in game: the maximum speed formula at 0x447BF52 (protection section), stored at 0x447BF67
        var image = new PeImage(with);
        Assert.Equal(0xE9, with[image.Offset(0x447BF52)]);
        int cave = image.Rel32Target(0x447BF52);
        Assert.Equal(12 * 300, image.ReadInt32(cave + 2));                          // imul eax,eax,12*300
        Assert.Equal(0x1D76 + 12 * CodeCaves.SpeedPivot * (100 - 300) / 100, image.ReadInt32(cave + 14));   // add eax,offset
        Assert.Equal(0x447BF67, image.Rel32Target(cave + 29));                      // back to mov [esi+0x46],edx

        // a player at 75 keeps his speed: 7542 + 12 * 58 either way
        int stat = CodeCaves.SpeedPivot;
        Assert.Equal(0x1D76 + 12 * stat, 12 * 300 * stat / 100 + 0x1D76 + 12 * stat * (100 - 300) / 100);

        // only the formula's first 7 bytes and the cave change
        var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
        Assert.All(changed, i => Assert.True(i - image.Offset(0x447BF52) is >= 0 and < 7 || i - image.Offset(cave) is >= 0 and < 40));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { SpeedGap = 500 }));
    }

    [Fact]
    public void Pass_lead_scales_both_reads_of_the_lead_that_place_the_pass_point()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).PassLead);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { PassLead = 60 });
        var image = new PeImage(with);

        // measured in game: mov eax,[edi+0xA8] at 0x4D0AF8 and mov ecx,[edi+0xA8] at 0x4D0B05
        Assert.Equal(new byte[] { 0x8B, 0x87, 0xA8, 0, 0, 0 }, without[image.Offset(0x4D0AF8)..(image.Offset(0x4D0AF8) + 6)]);
        Assert.Equal(new byte[] { 0x8B, 0x8F, 0xA8, 0, 0, 0 }, without[image.Offset(0x4D0B05)..(image.Offset(0x4D0B05) + 6)]);
        Assert.Equal(0xE9, with[image.Offset(0x4D0AF8)]);
        Assert.Equal(0xE9, with[image.Offset(0x4D0B05)]);
        int first = image.Rel32Target(0x4D0AF8), second = image.Rel32Target(0x4D0B05);
        Assert.Equal(new byte[] { 0x8B, 0x87, 0xA8, 0, 0, 0, 0x6B, 0xC0, 60 }, with[image.Offset(first)..(image.Offset(first) + 9)]);
        Assert.Equal(0x4D0AFE, image.Rel32Target(first + 15));                      // back after the first read
        Assert.Equal(new byte[] { 0x50, 0x52, 0x8B, 0x87, 0xA8, 0, 0, 0 }, with[image.Offset(second)..(image.Offset(second) + 8)]);
        Assert.Equal(0x4D0B0B, image.Rel32Target(second + 21));                     // back after the second read, ecx = scaled lead
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { PassLead = 20 }));

        // with F9: the percent comes from the test keys' state (+30)
        var debug = ExePatcher.Build(original, options with { FreeKick = true, PassLead = 60, PassLeadDebug = true });
        var debugImage = new PeImage(debug);
        int debugFirst = debugImage.Offset(debugImage.Rel32Target(0x4D0AF8));
        Assert.True(debug.AsSpan(debugFirst, 40).IndexOf(new byte[] { 0x0F, 0xB7, 0x0D }) > 0);
    }

    [Fact]
    public void Gentler_headers_cap_the_rise_after_the_trajectory_prediction_of_the_kick()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).HeaderRise);
        var sites = Assert.IsType<HeaderRiseSites>(ExeLocator.LocateHeaderRise(original));
        Assert.Equal((0x4781B1, 0x4777A0, 0xBCCE94), (sites.Call, sites.Predict, sites.Ball));
        var options = new PatchOptions(398, FreeDirection: false, Display: false);
        var image = new PeImage(ExePatcher.Build(original, options));
        Assert.Equal(sites.Predict, image.Rel32Target(sites.Call));              // off: the game's call

        var built = new PeImage(ExePatcher.Build(original, options with { HeaderRise = 100 }));
        int cave = built.Rel32Target(sites.Call);
        Assert.Equal(0xE8, built.Read(sites.Call, 1)[0]);
        var expected = HeaderRise.Code(cave, sites, 100, 0);
        Assert.Equal(expected, built.Read(cave, expected.Length));
        // the logic validated in game on 2026-12-19 (research/patches.json: header-rise): the prediction runs first, the header states
        // 30 / 33 / 34, the limit (224 units for 1 m), the vertical speed scaled by sqrt(limit / rise), the prediction runs again
        var body = expected.AsSpan();
        Assert.Equal(0x60, body[0]);                                               // pushad
        Assert.True(body.IndexOf(new byte[] { 0x3C, 30, 0x74 }) > 0 && body.IndexOf(new byte[] { 0x3C, 33, 0x74 }) > 0 && body.IndexOf(new byte[] { 0x3C, 34, 0x0F, 0x85 }) > 0);
        Assert.True(body.IndexOf(new byte[] { 0x3D, 224, 0, 0, 0 }) > 0);         // cmp eax,224
        Assert.True(body.IndexOf(new byte[] { 0xDE, 0xF9, 0xD9, 0xFA, 0xD8, 0x4B, 0x30, 0xD9, 0x5B, 0x30 }) > 0);   // fdivp ; fsqrt ; fmul [ebx+0x30] ; fstp [ebx+0x30]
        Assert.True(body.IndexOf(new byte[] { 0x80, 0x7E, 0x47 }) < 0);           // every player: no pad test
        Assert.Equal(new byte[] { 0x83, 0xC4, 0x10, 0x61, 0xC3 }, body[^5..].ToArray());   // add esp,0x10 ; popad ; ret
        int calls = 0;
        for (int i = 0; i + 5 <= expected.Length; i++)
            if (expected[i] == 0xE8 && cave + i + 5 + BitConverter.ToInt32(expected, i + 1) == sites.Predict) calls++;
        Assert.Equal(2, calls);

        // the teams and the rise change the cave; out of range throws
        Assert.True(HeaderRise.Code(cave, sites, 150, 1).AsSpan().IndexOf(new byte[] { 0x80, 0x7E, 0x47, 0x08, 0x0F, 0x83 }) > 0);   // jae: humans only
        Assert.True(HeaderRise.Code(cave, sites, 50, 2).AsSpan().IndexOf(new byte[] { 0x80, 0x7E, 0x47, 0x08, 0x0F, 0x82 }) > 0);    // jb: the computer only
        Assert.True(HeaderRise.Code(cave, sites, 50, 0).AsSpan().IndexOf(new byte[] { 0x3D, 112, 0, 0, 0 }) > 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { HeaderRise = 40 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { HeaderRise = 100, HeaderRiseTeams = 3 }));

        // with every option (the kick entry is hooked too), the call is still the cave's
        var every = new PeImage(ExePatcher.Build(original, options with { FreeKick = true, ShotPower = 80, ShotAccuracy = 50, SuperShot = 32, PassPowerGauges = true, HeaderRise = 100 }));
        Assert.Equal(HeaderRise.Code(every.Rel32Target(sites.Call), sites, 100, 0), every.Read(every.Rel32Target(sites.Call), expected.Length));
    }

    [Fact]
    public void Header_passes_are_lowered_by_scaling_the_height_given_to_the_kick_function()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).HeaderPass);
        var sites = Assert.IsType<HeaderPassSites>(ExeLocator.LocateHeaderPass(original));
        Assert.Equal((0x62A1D5, 0x478020), (sites.Call, sites.Kick));
        var options = new PatchOptions(398, FreeDirection: false, Display: false);
        byte[] game = [0xE8, 0x46, 0xDE, 0xE4, 0xFF];                              // call kick_ball
        Assert.Equal(game, new PeImage(ExePatcher.Build(original, options)).Read(sites.Call, 5));   // off: the game's code

        var built = new PeImage(ExePatcher.Build(original, options with { HeaderPass = 50 }));
        Assert.Equal(0xE8, built.Read(sites.Call, 1)[0]);
        int cave = built.Rel32Target(sites.Call);
        // validated in game on 2026-12-21 (research/patches.json: header-pass-patcher), there at 0x47D710 with 50 % = 0x32
        byte[] validated = [
            0x51, 0x52, 0x8B, 0x44, 0x24, 0x18, 0x69, 0xC0, 0x32, 0x00, 0x00, 0x00, 0x99, 0xB9, 0x64, 0x00, 0x00, 0x00, 0xF7, 0xF9,
            0x89, 0x44, 0x24, 0x18, 0x5A, 0x59, 0xE9, 0x00, 0x00, 0x00, 0x00,
        ];
        BitConverter.GetBytes(sites.Kick - (cave + validated.Length)).CopyTo(validated, 27);
        Assert.Equal(validated, built.Read(cave, validated.Length));

        // the setting is the multiplier; out of range throws
        Assert.True(HeaderPass.Code(cave, sites, 30).AsSpan().IndexOf(new byte[] { 0x69, 0xC0, 0x1E, 0x00, 0x00, 0x00 }) > 0);
        Assert.True(HeaderPass.Code(cave, sites, 100).AsSpan().IndexOf(new byte[] { 0x69, 0xC0, 0x64, 0x00, 0x00, 0x00 }) > 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { HeaderPass = 29 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { HeaderPass = 101 }));

        // with the options that hook the kick, the call is still the cave's and the kick function's own entry is the other options'
        var every = new PeImage(ExePatcher.Build(original, options with { FreeKick = true, ShotPower = 80, SuperShot = 32, HeaderRise = 100, PressSpeed = 80, HeaderPass = 50 }));
        Assert.Equal(validated.Length, HeaderPass.Code(0, sites, 50).Length);
        Assert.Equal(0xE8, every.Read(sites.Call, 1)[0]);
        Assert.NotEqual(game, every.Read(sites.Call, 5));
    }

    [Fact]
    public void Pass_direction_lock_hooks_the_two_reads_of_the_stick_and_the_ground_pass_handler()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).PassAimLock);
        var sites = ExeLocator.LocatePassAimLock(original)!;
        Assert.Equal((0x4D0E9B, 0x4D0E70, 0x3BE09FC, 0x4CE797, 0x4B3050, 0x5A68F0),
            (sites.Refresh, sites.RefreshFunction, sites.InputBits, sites.StickCall, sites.StickDirection, sites.Handler));

        var options = new PatchOptions(398, FreeDirection: false, Display: false);
        var off = new PeImage(ExePatcher.Build(original, options));
        var game = new PeImage(original);
        Assert.Equal(game.Read(sites.Handler, 8), off.Read(sites.Handler, 8));   // off: the game's code

        var built = new PeImage(ExePatcher.Build(original, options with { PassAimDelay = 150 }));
        Assert.Equal(0xE9, built.Read(sites.Refresh, 1)[0]);
        Assert.Equal(0xE8, built.Read(sites.StickCall, 1)[0]);
        Assert.Equal(0xE9, built.Read(sites.Handler, 1)[0]);
        int cave = built.Rel32Target(sites.Refresh);
        var code = PassAimLock.Code(cave, sites, 150);
        cave -= code.Refresh - cave;                                              // the cave starts before the first hook's target
        code = PassAimLock.Code(cave, sites, 150);
        Assert.Equal(code.Bytes, built.Read(cave, code.Bytes.Length));
        Assert.Equal(code.Stick, built.Rel32Target(sites.StickCall));
        Assert.Equal(code.Frame, built.Rel32Target(sites.Handler));
        // validated in game on 2026-12-22 (research/patches.json: pass-aim-lock), there at 0x40D8A0 with its state at 0x40D9AC, 150 ms;
        // since then, the D-pad test before "stick at rest" (75 0D F6 86 B0 00 00 00 F0), not validated in game
        byte[] validated = [
            0x80, 0x7A, 0x47, 0x08, 0x73, 0x2F, 0x8A, 0x42, 0x16, 0x2C, 0x05, 0x3C, 0x01, 0x77, 0x26, 0xF6, 0x82, 0xB1, 0x00, 0x00,
            0x00, 0x50, 0x75, 0x1D, 0x0F, 0xB6, 0x42, 0x47, 0x8B, 0x04, 0x85, 0xAC, 0xD9, 0x40, 0x00, 0xF7, 0xD8, 0x03, 0x05, 0x08,
            0x00, 0xFE, 0x7F, 0x3D, 0x60, 0xE3, 0x16, 0x00, 0x72, 0x03, 0x31, 0xC0, 0xC3, 0x83, 0xC8, 0x01, 0xC3, 0x52, 0x89, 0xF2,
            0xE8, 0xBF, 0xFF, 0xFF, 0xFF, 0x5A, 0x75, 0x07, 0x31, 0xC0, 0xE9, 0xB5, 0x35, 0x0C, 0x00, 0xA1, 0xFC, 0x09, 0xBE, 0x03,
            0xE9, 0xAB, 0x35, 0x0C, 0x00, 0x52, 0x89, 0xFA, 0xE8, 0xA3, 0xFF, 0xFF, 0xFF, 0x5A, 0x75, 0x07, 0x8B, 0x87, 0x28, 0x02,
            0x00, 0x00, 0xC3, 0xE9, 0x44, 0x57, 0x0A, 0x00, 0x51, 0x53, 0x55, 0x56, 0x8B, 0x74, 0x24, 0x14, 0x60, 0x9C, 0x80, 0x7E,
            0x47, 0x08, 0x0F, 0x83, 0x8D, 0x00, 0x00, 0x00, 0x0F, 0xB6, 0x46, 0x47, 0xF6, 0x86, 0xB1, 0x00, 0x00, 0x00, 0x50, 0x74,
            0x12, 0x8B, 0x0D, 0x08, 0x00, 0xFE, 0x7F, 0x89, 0x0C, 0x85, 0xAC, 0xD9, 0x40, 0x00, 0xE9, 0x6E, 0x00, 0x00, 0x00, 0x8B,
            0x04, 0x85, 0xAC, 0xD9, 0x40, 0x00, 0xF7, 0xD8, 0x03, 0x05, 0x08, 0x00, 0xFE, 0x7F, 0x3D, 0x60, 0xE3, 0x16, 0x00, 0x0F,
            0x83, 0x54, 0x00, 0x00, 0x00, 0x80, 0x7E, 0x18, 0x10, 0x0F, 0x82, 0x4A, 0x00, 0x00, 0x00, 0x80, 0xBE, 0x01, 0x01, 0x00,
            0x00, 0x00, 0x75, 0x0D, 0xF6, 0x86, 0xB0, 0x00, 0x00, 0x00, 0xF0, 0x0F, 0x84, 0x34, 0x00, 0x00, 0x00, 0x8A, 0x46, 0x48, 0xFE, 0xC8, 0x3C, 0x15, 0x0F, 0x87, 0x27, 0x00, 0x00,
            0x00, 0x56, 0xE8, 0xC4, 0x56, 0x0A, 0x00, 0x83, 0xC4, 0x04, 0x66, 0x2B, 0x86, 0x28, 0x02, 0x00, 0x00, 0x66, 0x05, 0x00,
            0x08, 0x66, 0x3D, 0x00, 0x10, 0x76, 0x0D, 0xC6, 0x46, 0x48, 0xFF, 0x56, 0xE8, 0xC6, 0x34, 0x0C, 0x00, 0x83, 0xC4, 0x04,
            0x9D, 0x61, 0xE9, 0x44, 0x8F, 0x19, 0x00,
        ];
        Assert.Equal(validated, PassAimLock.Code(0x40D8A0, sites with { State = 0x40D9AC }, 150).Bytes);

        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { PassAimDelay = 49 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { PassAimDelay = 301 }));

        // with the other options on the passes and the headers, the three hooks are still the lock's
        var every = new PeImage(ExePatcher.Build(original, options with { FreeKick = true, ShotPower = 80, PassPowerGauges = true, PassAccuracy = true, HeaderPass = 50, Vibration = true, PassAimDelay = 150 }));
        Assert.Equal(0xE9, every.Read(sites.Refresh, 1)[0]);
        Assert.Equal(0xE8, every.Read(sites.StickCall, 1)[0]);
        Assert.Equal(0xE9, every.Read(sites.Handler, 1)[0]);
    }

    [Fact]
    public void Pressing_speed_caps_the_target_speed_of_the_pressing_state_for_the_human_player()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).PressSpeed);
        var sites = Assert.IsType<PressSpeedSites>(ExeLocator.LocatePressSpeed(original));
        Assert.Equal((0x523F70, 0x523FBF), (sites.Hook, sites.Continue));
        var options = new PatchOptions(398, FreeDirection: false, Display: false);
        byte[] game = [0xB8, 0x00, 0x19, 0x00, 0x00, 0xEB, 0x48];                // mov eax,0x1900 ; jmp 0x523FBF
        Assert.Equal(game, new PeImage(ExePatcher.Build(original, options)).Read(sites.Hook, 7));   // off: the game's code

        var built = new PeImage(ExePatcher.Build(original, options with { PressSpeed = 80 }));
        Assert.Equal(0xE9, built.Read(sites.Hook, 1)[0]);
        Assert.Equal(new byte[] { 0x90, 0x90 }, built.Read(sites.Hook + 5, 2));
        int cave = built.Rel32Target(sites.Hook);
        // validated in game on 2026-12-19 (research/patches.json: press-speed-human), there at 0x5E2A00 with 80 % = 0x1400
        byte[] validated = [
            0x80, 0x7E, 0x24, 0x00, 0x75, 0x07, 0xB8, 0x00, 0x14, 0x00, 0x00, 0xEB, 0x05, 0xB8, 0x00, 0x19, 0x00, 0x00, 0xE9, 0x00, 0x00, 0x00, 0x00,
        ];
        BitConverter.GetBytes(sites.Continue - (cave + 23)).CopyTo(validated, 19);
        Assert.Equal(validated, built.Read(cave, validated.Length));

        // the setting changes the human's speed only: 50 % = 0xC80, 100 % = the game's 0x1900; out of range throws
        Assert.True(PressSpeed.Code(cave, sites, 50).AsSpan().IndexOf(new byte[] { 0xB8, 0x80, 0x0C, 0x00, 0x00 }) > 0);
        Assert.True(PressSpeed.Code(cave, sites, 100).AsSpan().IndexOf(new byte[] { 0xB8, 0x00, 0x19, 0x00, 0x00, 0xEB }) > 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { PressSpeed = 49 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { PressSpeed = 101 }));

        // with the options that hook the pressing and the kick, the hook is still the cave's
        var every = new PeImage(ExePatcher.Build(original, options with { PressingStrategy = true, FreeKick = true, ShotPower = 80, SuperShot = 32, HeaderRise = 100, PressSpeed = 80 }));
        Assert.Equal(validated.Length, PressSpeed.Code(0, sites, 80).Length);
        Assert.Equal(0xE9, every.Read(sites.Hook, 1)[0]);
    }

    [Fact]
    public void The_shot_gauge_can_be_slowed()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).ShotGauge);
        var options = new PatchOptions(398, FreeDirection: false, Display: false);
        // movzx ecx,byte [esi+0x4D] ; movzx edx,byte [esi+0xD0] ; cmp ecx,edx: the gauge against the copy kept in the player record
        byte[] gauge = [0x0F, 0xB6, 0x4E, 0x4D, 0x0F, 0xB6, 0x96, 0xD0, 0, 0, 0, 0x39, 0xD1];
        Assert.True(ExePatcher.Build(original, options).AsSpan().IndexOf(gauge) < 0);

        var built = ExePatcher.Build(original, options with { ShotGaugeSpeed = 75 });
        Assert.True(built.AsSpan().IndexOf(gauge) > 0);
        Assert.True(built.AsSpan().IndexOf(new byte[] { 0x69, 0xC9, 96, 0, 0, 0 }) > 0);        // imul ecx,ecx,96: 75 % of 128
        var sites = ExeLocator.LocateShotGauge(original)!;
        Assert.Equal(0xE9, built[new PeImage(built).Offset(sites.Dispatch)]);                  // the state dispatch jumps to the cave

        // with the pass gauges, their dispatch cave carries it
        var both = ExePatcher.Build(original, options with { PassPowerGauges = true, ShotGaugeSpeed = 60 });
        Assert.True(both.AsSpan().IndexOf(gauge) > 0);
        Assert.True(both.AsSpan().IndexOf(new byte[] { 0x69, 0xC9, 77, 0, 0, 0 }) > 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { ShotGaugeSpeed = 20 }));
    }

    [Fact]
    public void Super_shot_makes_a_human_l1_r1_shot_flat_and_fast()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SuperShotWeight: 0);
        // mov esi,[esp+0x24] ; cmp dword [esp+0x20],... : the kick comes from the shot function, not from a pass
        byte[] shot = [0x8B, 0x74, 0x24, 0x24, 0x81, 0x7C, 0x24, 0x20];
        Assert.True(ExePatcher.Build(original, options).AsSpan().IndexOf(shot) < 0);

        var built = ExePatcher.Build(original, options with { SuperShot = 14 });
        int at = built.AsSpan().IndexOf(shot);
        Assert.True(at > 0);
        var body = built.AsSpan(at, 400);
        // mov eax,[esi+0xB0] ; and eax,0x01000C00 ; cmp eax,0x01000C00 (L1 and a right shoulder, measured at the kick)
        Assert.True(body.IndexOf(new byte[] { 0x8B, 0x86, 0xB0, 0, 0, 0, 0x25, 0x00, 0x0C, 0x00, 0x01, 0x3D, 0x00, 0x0C, 0x00, 0x01 }) > 0);
        Assert.True(body.IndexOf(new byte[] { 0xB9, 14, 0, 0, 0 }) > 0);                // mov ecx,14 (the height)
        byte[] speed = [0x69, 0xC0, .. BitConverter.GetBytes(PatchOptions.DefaultSuperShotSpeed)];   // imul eax,eax,speed (x (power + 50) / 149)
        Assert.True(body.IndexOf(speed) > 0);
        // the speed is a setting of its own
        var faster = ExePatcher.Build(original, options with { SuperShot = 14, SuperShotSpeed = 42000 });
        byte[] chosen = [0x69, 0xC0, .. BitConverter.GetBytes(42000)];
        Assert.True(faster.AsSpan().IndexOf(chosen) > 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { SuperShot = 14, SuperShotSpeed = 9000 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { SuperShot = 14, SuperShotSpeed = 70000 }));
        Assert.True(body.IndexOf(new byte[] { 0x89, 0x4C, 0x24, 0x30 }) > 0);           // mov [esp+0x30],ecx
        // the gauge read and capped, then the speed factor that stops rising at half the bar (218 + 38 x min(g, 64) / 64, in 256ths)
        Assert.True(body.IndexOf(new byte[] { 0x0F, 0xB6, 0x56, CodeCaves.ShotGaugeField, 0x81, 0xFA, 0x80, 0, 0, 0, 0x76, 0x05, 0xBA, 0x80, 0, 0, 0, 0x89, 0xD3, 0x83, 0xFB, 0x40, 0x76, 0x05, 0xBB, 0x40, 0, 0, 0, 0x6B, 0xDB, 0x26, 0xC1, 0xEB, 0x06, 0x81, 0xC3, 218, 0, 0, 0 }) > 0);
        // the height: x 168 / 128, capped at the option's maximum, then 9 + (top - 9) x g / 128 in a straight line
        byte max = (byte)PatchOptions.MaxSuperShot;
        Assert.True(body.IndexOf(new byte[] { 0x69, 0xC9, 168, 0, 0, 0, 0xC1, 0xE9, 0x07, 0x83, 0xF9, max, 0x76, 0x05, 0xB9, max, 0, 0, 0, 0x83, 0xF9, 0x09, 0x76, 0x0C, 0x83, 0xE9, 0x09, 0x0F, 0xAF, 0xCA, 0xC1, 0xE9, 0x07, 0x83, 0xC1, 0x09 }) > 0);
        Assert.Equal(0xE9, built[new PeImage(built).Offset(0x478020)]);

        var debug = ExePatcher.Build(original, options with { SuperShot = 14, SuperShotDebug = true });
        Assert.True(debug.AsSpan().IndexOf(new byte[] { 0x6A, CodeCaves.SuperShotKey, 0xFF, 0x15 }) > 0);   // F12 is read
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { SuperShot = 3 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { SuperShot = 70 }));
    }

    [Fact]
    public void A_stars_super_shot_keeps_extra_weight_while_it_flies()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SuperShot: 46);
        // movzx eax,byte [edi+shot technique] ; and eax,0x7F ; sub eax,star - ramp : the weight grows with the technique
        byte[] star = [0x83, 0xE0, 0x7F, 0x83, 0xE8, PatchOptions.DefaultSuperShotStar - CodeCaves.StarRamp, 0x7E];
        Assert.True(ExePatcher.Build(original, options with { SuperShotWeight = 0 }).AsSpan().IndexOf(star) < 0);

        var built = ExePatcher.Build(original, options);
        Assert.True(built.AsSpan().IndexOf(star) > 0);
        // imul eax,eax,percent ; shr eax,7 ; push eax ; fild dword [esp] ; fmul dword [unit] ; faddp st(1),st
        byte[] weight = [.. BitConverter.GetBytes(PatchOptions.DefaultSuperShotWeight), 0xC1, 0xE8, 0x07, 0x50, 0xDB, 0x04, 0x24, 0xD8, 0x0D];
        Assert.True(built.AsSpan().IndexOf(weight) > 0);
        Assert.True(ExePatcher.Build(original, options with { FreeKick = true }).AsSpan().IndexOf(weight) > 0);
        // everything on at once: the longest the block gets, where its jumps to the end stopped being short ones
        var every = ExePatcher.Build(original, options with { FreeKick = true, SuperShotDebug = true, ShotPower = 80, ShotAccuracy = 50, Headers = 70 });
        Assert.True(every.AsSpan().IndexOf(star) > 0);
        Assert.True(every.AsSpan().IndexOf(weight) > 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { SuperShotWeight = 200 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { SuperShotStar = 50 }));
    }

    [Fact]
    public void Super_shot_hides_l1_from_every_lob_decision()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var sites = ExeLocator.LocateLob(original);
        Assert.NotNull(sites);
        Assert.Equal(8, sites!.ButtonReads.Length);

        var options = new PatchOptions(398, FreeDirection: false, Display: false);
        // mov eax,[esi+0xB0] ; test ah,4: the lob decisions, left alone until the super shot is asked for
        byte[] read = [0x8B, 0x86, 0xB0, 0, 0, 0, 0xF6, 0xC4, 0x04];
        Assert.True(ExePatcher.Build(original, options).AsSpan().IndexOf(read) > 0);

        var built = ExePatcher.Build(original, options with { SuperShot = 34 });
        Assert.True(built.AsSpan().IndexOf(read) < 0);                                  // every one of them now calls the cave
        var image = new PeImage(built);
        foreach (int site in sites.ButtonReads) Assert.Equal(0xE8, built[image.Offset(site)]);
        Assert.Equal(0xE9, built[image.Offset(sites.ButtonRebuild)]);
        // the cave: mov eax,[esi+0xB0] ; cmp esi,[flag] ; jne ; and eax,~0x400 (the flag holds the shooter)
        byte[] hide = [0x8B, 0x86, 0xB0, 0, 0, 0, 0x3B, 0x35];
        int cave = built.AsSpan().IndexOf(hide);
        Assert.True(cave > 0);
        Assert.True(built.AsSpan(cave, 24).IndexOf(new byte[] { 0x25, 0xFF, 0xFB, 0xFF, 0xFF }) > 0);

        // the shot's animation is chosen while L1 is held too: the shot decision 0x547AB0 (called at 0x4E3B94, 0x549B9A, 0x5BC10D and 0x5BC213) and the
        // two protected stubs 0x545710 and 0x5457C0 (called with (player, 1) in every shot case) go through cdecl wrappers that hide L1
        // for a player holding L1 and a right shoulder (validated in game on 2026-11-30, research/patches.json: super-shot-no-lob-wrapper
        // and super-shot-no-lob-recheck)
        var decision = ExeLocator.LocateLobDecision(original);
        Assert.NotNull(decision);
        Assert.Equal(0x547AB0, decision!.Decision);
        Assert.Equal([0x4E3B94, 0x549B9A, 0x5BC10D, 0x5BC213], decision.Calls.OrderBy(call => call).ToArray());   // 0x549B9A is the one-two / pass check's: wrapped too, it was not in the prototype
        Assert.Equal(0x545710, decision.RecheckFirst);
        Assert.Equal(0x5457C0, decision.RecheckSecond);
        var plain = new PeImage(ExePatcher.Build(original, options));
        foreach (int call in decision.Calls) Assert.Equal(decision.Decision, plain.Rel32Target(call));
        foreach (int call in decision.Calls) Assert.NotEqual(decision.Decision, image.Rel32Target(call));
        Assert.Equal(0xE9, built[image.Offset(decision.RecheckFirst)]);
        Assert.Equal(0xE9, built[image.Offset(decision.RecheckSecond)]);
        // the wrapper: mov eax,[esp+4] ; mov ecx,[eax+0xB0] ; and ecx,L1|R1 ; cmp ecx,L1|R1 ; jne ; push ebx ; mov ebx,eax ; and dword [ebx+0xB0],~L1
        byte[] wrapper = [0x8B, 0x44, 0x24, 0x04, 0x8B, 0x88, 0xB0, 0, 0, 0, 0x81, 0xE1, 0x00, 0x0C, 0x00, 0x01, 0x81, 0xF9, 0x00, 0x0C, 0x00, 0x01, 0x75];
        Assert.True(built.AsSpan().IndexOf(wrapper) > 0);
        byte[] clear = [0x53, 0x89, 0xC3, 0x81, 0xA3, 0xB0, 0, 0, 0, 0xFF, 0xFB, 0xFF, 0xFF];
        Assert.True(built.AsSpan().IndexOf(clear) > 0);
    }

    [Fact]
    public void Manual_shots_hook_the_aim_function_and_take_the_sticks_angle()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).ManualShots);
        var sites = ExeLocator.LocateManualShot(original);
        Assert.NotNull(sites);
        // the last step of FUN_00546E20 (the shot's direction), the game's angle from a player to a point, the stick table
        Assert.Equal(0x5473D9, sites!.Hook);
        Assert.Equal(0x5473DF, sites.Continuation);
        Assert.Equal(0x496FD0, sites.AnglePoint);
        Assert.Equal(0x1016680, sites.StickTable);

        var options = new PatchOptions(398, FreeDirection: false, Display: false);
        byte[] replaced = [0x33, 0xC9, 0x66, 0x8B, 0x4E, 0x28];                          // xor ecx,ecx ; mov cx,[esi+0x28]
        var plain = ExePatcher.Build(original, options);
        Assert.True(new PeImage(plain).Offset(sites.Hook) > 0);
        Assert.True(plain.AsSpan(new PeImage(plain).Offset(sites.Hook), 6).SequenceEqual(replaced));

        var built = ExePatcher.Build(original, options with { ManualShots = PatchOptions.DefaultManualShots });
        var image = new PeImage(built);
        Assert.Equal(0xE9, built[image.Offset(sites.Hook)]);
        Assert.Equal(0x90, built[image.Offset(sites.Hook) + 5]);
        int cave = image.Rel32Target(sites.Hook);
        var body = built.AsSpan(image.Offset(cave), 160);
        // cmp byte [esi+0x47],8 (a human on a pad) ; jae ; push eax,ecx,edx,ebx ; movzx eax,[esi+0x47] ; mov ecx,[eax*4+stick table]
        Assert.True(body.IndexOf(new byte[] { 0x80, 0x7E, 0x47, 0x08, 0x0F, 0x83 }) == 0);
        byte[] stick = [0x8B, 0x0C, 0x85, .. BitConverter.GetBytes(sites.StickTable)];
        Assert.True(body.IndexOf(stick) > 0);
        // the goal axis: angle_to_point(player, +-13440, 0)
        Assert.True(body.IndexOf(BitConverter.GetBytes(13440f)) > 0);
        Assert.True(body.IndexOf(BitConverter.GetBytes(-13440f)) > 0);
        // imul ebx,ebx,gain ; ... the gain is the setting
        Assert.True(body.IndexOf(new byte[] { 0x69, 0xDB, (byte)PatchOptions.DefaultManualShots, 0, 0, 0 }) > 0);
        var other = ExePatcher.Build(original, options with { ManualShots = 60 });
        Assert.True(new PeImage(other).Offset(cave) > 0);
        Assert.True(other.AsSpan(new PeImage(other).Offset(new PeImage(other).Rel32Target(sites.Hook)), 160).IndexOf(new byte[] { 0x69, 0xDB, 60, 0, 0, 0 }) > 0);
        // the cave ends with the replaced bytes and the jump back
        int end = body.IndexOf(replaced);
        Assert.True(end > 0);
        Assert.Equal(0xE9, body[end + 6]);
        Assert.Equal(sites.Continuation, cave + end + 6 + 5 + BitConverter.ToInt32(body.Slice(end + 7, 4)));

        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { ManualShots = PatchOptions.MinManualShots - 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { ManualShots = PatchOptions.MaxManualShots + 1 }));
    }

    [Fact]
    public void Carrier_turn_raises_the_two_turn_steps_for_the_ball_carrier_only()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var found = ExeLocator.LocateCarrierTurn(original)!;
        Assert.True(ExePatcher.Analyze(original).CarrierTurn);
        Assert.Equal(0x3BE09CC, found.Carrier);   // the carrier's id, read from the game's own compare after the turn
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { CarrierTurn = PatchOptions.DefaultCarrierTurn });
        var image = new PeImage(with);
        var game = new PeImage(without);

        // measured in game (write breakpoint on the carrier's +0x28): push 100h at 0x4C2088, add ecx,100h at 0x4C25C9
        Assert.Equal(0x4C2089, found.First);
        Assert.Equal(0x4C25CB, found.Second);
        Assert.Equal(0xFA5, CodeCaves.CarrierTurnStep(22));   // 22 degrees: about 16 times the game's 0x100 (1.4 degrees)
        Assert.Equal([0x68, 0x00, 0x01, 0x00, 0x00], game.Read(0x4C2088, 5));
        Assert.Equal([0x81, 0xC1, 0x00, 0x01, 0x00, 0x00], game.Read(0x4C25C9, 6));

        // both instructions jump to a cave that gives the option's step to the carrier and the game's 0x100 to the other players;
        // the cave bytes are those validated in game on 2026-12-02 (research/patches.json: carrier-turn-carrier-only), here at other addresses
        Assert.Equal(0xE9, image.Read(0x4C2088, 1)[0]);
        Assert.Equal(0xE9, image.Read(0x4C25C9, 1)[0]);
        Assert.Equal(0x90, image.Read(0x4C25CE, 1)[0]);
        int push = image.Rel32Target(0x4C2088), add = image.Rel32Target(0x4C25C9);
        Assert.Equal([0x8A, 0x0E, 0x3A, 0x0D, .. BitConverter.GetBytes(found.Carrier), 0x75, 0x0A, 0x68, 0xA5, 0x0F, 0x00, 0x00, 0xE9], image.Read(push, 16));
        Assert.Equal(0x4C208D, image.Rel32Target(push + 15));   // back after the replaced push
        Assert.Equal([0x68, 0x00, 0x01, 0x00, 0x00, 0xE9], image.Read(push + 20, 6));
        Assert.Equal(0x4C208D, image.Rel32Target(push + 25));
        Assert.Equal([0x8A, 0x16, 0x3A, 0x15, .. BitConverter.GetBytes(found.Carrier), 0x75, 0x0B, 0x81, 0xC1, 0xA5, 0x0F, 0x00, 0x00, 0xE9], image.Read(add, 17));
        Assert.Equal(0x4C25CF, image.Rel32Target(add + 16));   // back after the replaced add
        Assert.Equal([0x81, 0xC1, 0x00, 0x01, 0x00, 0x00, 0xE9], image.Read(add + 21, 7));
        Assert.Equal(0x4C25CF, image.Rel32Target(add + 27));

        // another angle changes only the immediates of the two carrier branches
        var other = new PeImage(ExePatcher.Build(original, options with { CarrierTurn = 30 }));
        Assert.Equal(CodeCaves.CarrierTurnStep(30), other.ReadInt32(other.Rel32Target(0x4C2088) + 11));
        Assert.Equal(CodeCaves.CarrierTurnStep(30), other.ReadInt32(other.Rel32Target(0x4C25C9) + 12));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { CarrierTurn = 51 }));
    }

    [Fact]
    public void Ground_pass_curve_bends_the_rolling_ball_with_R2_and_straightens_the_humans_passes_without_it()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var found = ExeLocator.LocateGroundPassCurve(original)!;
        Assert.True(ExePatcher.Analyze(original).GroundPassCurve);
        // the five sites of the reference build (research/patches.json: ground-pass-curve)
        Assert.Equal(0x4762BF, found.Rolling);
        Assert.Equal(0x41ACF0, found.Call);
        Assert.Equal(0xB8AE90, found.TwoThousand);
        Assert.Equal(0x5A6399, found.Kick);
        Assert.Equal(0x47814D, found.Clear);
        Assert.Equal(0x5A632C, found.Curl);
        var plain = new PeImage(original);
        Assert.Equal(plain.Named(".rdata")!.End - 0x108, found.Flag);
        Assert.Equal([0x8B, 0x16, 0x33, 0xC0, 0x66, 0x8B, 0x07], plain.Read(0x4762BF, 7));
        Assert.Equal([0xA3, 0x0C, 0x09, 0xBE, 0x03], plain.Read(0x5A6399, 5));
        Assert.Equal([0x8B, 0x0D, 0x94, 0xCE, 0xBC, 0x00], plain.Read(0x47814D, 6));
        Assert.Equal([0x66, 0x89, 0x41, 0x6A, 0x8A, 0x46, 0x4C], plain.Read(0x5A632C, 7));

        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var built = ExePatcher.Build(original, options with { GroundPassCurve = true });
        var image = new PeImage(built);
        byte[] flag = BitConverter.GetBytes(found.Flag);
        Assert.NotEqual(0, built[RdataFlagsOffset(built) + 3] & 0x80);   // .rdata is writable: the flag lives in its end

        // the hooks and the caves are those validated in game on 2026-12-03 (research/patches.json: ground-pass-curve), here at other addresses
        Assert.Equal(0xE9, image.Read(0x4762BF, 1)[0]);
        Assert.Equal([0x90, 0x90], image.Read(0x4762C4, 2));
        int rolling = image.Rel32Target(0x4762BF);
        byte[] expectedRolling = [0x80, 0x3D, .. flag, 0x00, 0x74, 0x53, 0x8B, 0x4C, 0x24, 0x4C, 0x66, 0x8B, 0x01, 0x66, 0x85, 0xC0, 0x74, 0x47, 0x66, 0x3D, 0x00, 0x02, 0x77, 0x41,
            0xDB, 0x06, 0x8B, 0x54, 0x24, 0x50, 0x80, 0x3A, 0x00, 0xD8, 0x4C, 0x24, 0x58, 0xD8, 0x0D, .. BitConverter.GetBytes(found.TwoThousand), 0x74, 0x13,
            0x0F, 0xB7, 0xC0, 0x69, 0xC0, 0x00, 0x1C, 0x00, 0x00, 0x89, 0x44, 0x24, 0x14, 0xDA, 0x74, 0x24, 0x14, 0xEB, 0x11,
            0x0F, 0xB7, 0xC8, 0x69, 0xC9, 0x00, 0xE4, 0xFF, 0xFF, 0x89, 0x4C, 0x24, 0x14, 0xDA, 0x74, 0x24, 0x14];
        Assert.Equal(expectedRolling, image.Read(rolling, expectedRolling.Length));
        Assert.Equal(0x41ACF0, image.Rel32Target(rolling + 84));                                   // float to int, as the flight code's own curve
        Assert.Equal([0x66, 0x01, 0x07, 0x8B, 0x16, 0x33, 0xC0, 0x66, 0x8B, 0x07, 0xE9], image.Read(rolling + 89, 11));
        Assert.Equal(0x4762C6, image.Rel32Target(rolling + 99));                                   // back after the replaced 7 bytes

        int kick = image.Rel32Target(0x5A6399);
        // the flag, then the curl of a human R2 pass by the ball's speed (research/patches.json: ground-pass-curve-distance)
        Assert.Equal([0xA3, 0x0C, 0x09, 0xBE, 0x03, 0xF6, 0x86, 0xB1, 0x00, 0x00, 0x00, 0x02, 0x0F, 0x95, 0xC0, 0xA2, .. flag], image.Read(kick, 20));
        byte[] expectedDistance = [0x74, 0x49, 0x80, 0x7E, 0x47, 0x08, 0x73, 0x43,
            0x50, 0x52, 0x53, 0x0F, 0xB7, 0x41, 0x6A, 0x85, 0xC0, 0x74, 0x35, 0x8B, 0x59, 0x50, 0x81, 0xEB, 0xAC, 0x0D, 0x00, 0x00, 0x7E, 0x24, 0x81, 0xFB, 0xAC, 0x0D, 0x00, 0x00,
            0x7D, 0x22, 0x69, 0xC0, 0xAC, 0x0D, 0x00, 0x00, 0x33, 0xD2, 0xF7, 0xF3, 0x3D, 0xFF, 0xFF, 0x00, 0x00, 0x76, 0x05, 0xB8, 0xFF, 0xFF, 0x00, 0x00, 0x66, 0x89, 0x41, 0x6A,
            0xEB, 0x06, 0x66, 0xC7, 0x41, 0x6A, 0x00, 0x00, 0x5B, 0x5A, 0x58, 0xE9];
        Assert.Equal(expectedDistance, image.Read(kick + 20, expectedDistance.Length));
        Assert.Equal(0x5A639E, image.Rel32Target(kick + 20 + expectedDistance.Length - 1));

        int clear = image.Rel32Target(0x47814D);
        Assert.Equal(0x90, image.Read(0x478152, 1)[0]);
        Assert.Equal([0xC6, 0x05, .. flag, 0x00, 0x8B, 0x0D, 0x94, 0xCE, 0xBC, 0x00, 0xE9], image.Read(clear, 14));
        Assert.Equal(0x478153, image.Rel32Target(clear + 13));

        int curl = image.Rel32Target(0x5A632C);
        Assert.Equal([0x90, 0x90], image.Read(0x5A6331, 2));
        // no curl for a human without R2, the curl scaled by the passer's Curve stat with R2: (268 - 2 x stat) / 128 (research/patches.json: ground-pass-curve-stat)
        Assert.Equal(0x3BCF5BC, found.Curve);
        byte[] expectedCurl = [0x80, 0x7E, 0x47, 0x08, 0x73, 0x4C, 0xF6, 0x86, 0xB1, 0x00, 0x00, 0x00, 0x02, 0x75, 0x11, 0x8A, 0x56, 0x4C, 0x80, 0xFA, 0x03, 0x74, 0x3B,
            0x80, 0xFA, 0x07, 0x74, 0x36, 0x31, 0xC0, 0xEB, 0x32, 0x51, 0x0F, 0xB6, 0x56, 0x12, 0x0F, 0xB6, 0x4E, 0x11, 0xC1, 0xE2, 0x05, 0x01, 0xCA, 0x69, 0xD2, 0x48, 0x03, 0x00, 0x00,
            0x0F, 0xB6, 0x92, .. BitConverter.GetBytes(found.Curve), 0x83, 0xE2, 0x7F, 0x59, 0x01, 0xD2, 0xF7, 0xDA, 0x81, 0xC2, 0x0C, 0x01, 0x00, 0x00,
            0x0F, 0xB7, 0xC0, 0x0F, 0xAF, 0xC2, 0xC1, 0xE8, 0x07, 0x66, 0x89, 0x41, 0x6A, 0x8A, 0x46, 0x4C, 0xE9];
        Assert.Equal(expectedCurl, image.Read(curl, expectedCurl.Length));
        Assert.Equal(0x5A6333, image.Rel32Target(curl + expectedCurl.Length - 1));

        // it chains with the pass gauges (they hook the kick function's entry, not these sites)
        var both = ExePatcher.Build(original, options with { GroundPassCurve = true, PassPowerGauges = true });
        Assert.Equal(0xE9, new PeImage(both).Read(0x4762BF, 1)[0]);
    }

    [Fact]
    public void Ground_pass_curve_modes_curve_the_humans_passes_without_R2_and_the_computers()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var found = ExeLocator.LocateGroundPassCurve(original)!;
        byte[] flag = BitConverter.GetBytes(found.Flag);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true, GroundPassCurve: true);
        var plain = new PeImage(ExePatcher.Build(original, options));
        int plainKick = plain.Rel32Target(0x5A6399), plainCurl = plain.Rel32Target(0x5A632C);
        byte[] scaling = plain.Read(plainKick + 28, 68);   // push eax ; push edx ; push ebx ... pop eax (the curl by the ball's speed), up to the jump back
        byte[] stat = plain.Read(plainCurl + 32, 50);      // push ecx ... shr eax,7 (the curl by the Curve stat)
        byte[] keep = [0x66, 0x89, 0x41, 0x6A, 0x8A, 0x46, 0x4C, 0xE9];
        byte[] head = [0xA3, 0x0C, 0x09, 0xBE, 0x03];      // the replaced mov [last pass],eax

        (int Kick, int Curl, PeImage Image) Build(bool auto, bool computer)
        {
            var image = new PeImage(ExePatcher.Build(original, options with { GroundPassCurveAuto = auto, GroundPassCurveComputer = computer }));
            return (image.Rel32Target(0x5A6399), image.Rel32Target(0x5A632C), image);
        }

        // both (research/patches.json: ground-pass-curve-auto, validated in game on 2026-12-05): every pass sets the flag and is scaled by the speed and the stat
        var (kick, curl, image) = Build(true, true);
        Assert.Equal([.. head, 0xB0, 0x01, 0x84, 0xC0, 0xA2, .. flag, 0x74, 0x43, .. scaling], image.Read(kick, 16 + 68));   // mov al,1 ; test al,al ; no human-only jae
        Assert.Equal(0x5A639E, image.Rel32Target(kick + 16 + 68 - 1));
        Assert.Equal([0x80, 0x7E, 0x47, 0x08, 0x73, 0x02, 0xEB, 0x00, .. stat, .. keep], image.Read(curl, 8 + 50 + 8));        // the computer and the human both go to the stat
        Assert.Equal(0x5A6333, image.Rel32Target(curl + 8 + 50 + 7));

        // without R2 for the human only: R2 or a human sets the flag (setb), the computer keeps the game's curl
        (kick, curl, image) = Build(true, false);
        byte[] humanFlag = [0xF6, 0x86, 0xB1, 0x00, 0x00, 0x00, 0x02, 0x75, 0x09, 0x80, 0x7E, 0x47, 0x08, 0x0F, 0x92, 0xC0, 0xEB, 0x02, 0xB0, 0x01, 0x84, 0xC0];
        Assert.Equal([.. head, .. humanFlag, 0xA2, .. flag, 0x74, 0x49, 0x80, 0x7E, 0x47, 0x08, 0x73, 0x43, .. scaling], image.Read(kick, 5 + 22 + 7 + 6 + 68));
        Assert.Equal([0x80, 0x7E, 0x47, 0x08, 0x73, 0x34, 0xEB, 0x00, .. stat, .. keep], image.Read(curl, 8 + 50 + 8));        // jae keep, jmp stat

        // the computer only: R2 or the computer sets the flag (setae), a human's pass without R2 stays straight
        (kick, curl, image) = Build(false, true);
        humanFlag[14] = 0x93;
        Assert.Equal([.. head, .. humanFlag, 0xA2, .. flag, 0x74, 0x43, .. scaling], image.Read(kick, 5 + 22 + 7 + 68));
        Assert.Equal([0x80, 0x7E, 0x47, 0x08, 0x73, 0x1A, .. plain.Read(plainCurl + 6, 26), .. stat, .. keep], image.Read(curl, 6 + 26 + 50 + 8));   // jae stat
    }

    [Fact]
    public void Forward_runs_send_roles_24_and_over_to_the_runner_pick()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).ForwardRuns);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var with = new PeImage(ExePatcher.Build(original, options with { ForwardRuns = true }));

        // the runner picker 0x61DAC0 leaves for roles above 23 by ja 0x61E482 at 0x61E0AB; it now jumps to a cave that gives
        // roles 1 to 23 back to the code after the ja (cmp eax,0x16 ; jbe resume: the game's own rules for the defenders),
        // takes roles 24 to 64 (cmp eax,0x40 ; jae skip) as the runner (jmp 0x61E49D) and leaves the rest to 0x61E482
        const int test = 0x61E0AB, skipTarget = 0x61E482, accept = 0x61E49D, resume = test + 6;
        Assert.Equal(0xE9, with.Bytes[with.Offset(test)]);
        int cave = test + 5 + with.ReadInt32(test + 1);
        int at = with.Offset(cave);
        Assert.Equal(new byte[] { 0x83, 0xF8, 0x16, 0x76 }, with.Bytes[at..(at + 4)]);
        Assert.Equal(new byte[] { 0x83, 0xF8, 0x40, 0x73 }, with.Bytes[(at + 5)..(at + 9)]);
        Assert.Equal(0xE9, with.Bytes[at + 10]);
        Assert.Equal(accept, cave + 15 + with.ReadInt32(cave + 11));
        Assert.Equal(0xE9, with.Bytes[at + 15]);
        Assert.Equal(skipTarget, cave + 20 + with.ReadInt32(cave + 16));
        Assert.Equal(0xE9, with.Bytes[at + 20]);
        Assert.Equal(resume, cave + 25 + with.ReadInt32(cave + 21));
        Assert.Equal(25, CodeCaves.ForwardRunsSize);
    }
    [Fact]
    public void Ball_push_hooks_the_pad_reader_and_the_dribble_relay_call()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).BallPush);
        var sites = ExeLocator.LocateBallPush(original)!;
        // the pad reader 0x8B7D10 (structures of 0x58 bytes from 0x3A5C390), the stick tables written by 0x4B2300 (left 0x1016680,
        // right 0x10165A0), the kick function's call in the dribble relay 0x4781F0 and its target 0x478020
        Assert.Equal(0x8B7D10, sites.PadEntry);
        Assert.Equal(0x3A5C390, sites.PadBase);
        Assert.Equal(0x10165A0, sites.RightStick);
        Assert.Equal(0x1016680, sites.LeftStick);
        Assert.Equal(0x47822B, sites.RelayCall);
        Assert.Equal(0x478020, sites.KickEntry);
        Assert.Equal(new PeImage(original).Named(".rdata")!.End - 0x60, sites.State);

        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var with = new PeImage(ExePatcher.Build(original, options with { BallPush = true }));

        // pad half: the first 7 bytes of the pad reader become a jump to a cave that replays them and jumps back after them
        Assert.Equal(0xE9, with.Bytes[with.Offset(sites.PadEntry)]);
        int pad = sites.PadEntry + 5 + with.ReadInt32(sites.PadEntry + 1);
        byte[] replayed = [0x51, 0x53, 0x55, 0x8B, 0x6C, 0x24, 0x10];
        Assert.True(with.Matches(pad, replayed));
        int padSize = CodeCaves.BallPushPad(0, sites).CaveBytes.Length;
        Assert.Equal(0xE9, with.Bytes[with.Offset(pad + padSize - 5)]);
        Assert.Equal(sites.PadEntry + 7, pad + padSize + with.ReadInt32(pad + padSize - 4));

        // touch half: the call of the kick function in the relay goes to a cave that ends by jumping to the kick function
        Assert.Equal(0xE8, with.Bytes[with.Offset(sites.RelayCall)]);
        int touch = sites.RelayCall + 5 + with.ReadInt32(sites.RelayCall + 1);
        Assert.NotEqual(sites.KickEntry, touch);
        var shot = ExeLocator.Locate(original).Shot!;
        int touchSize = CodeCaves.BallPushTouch(0, sites, shot).CaveBytes.Length;
        Assert.Equal(0xE9, with.Bytes[with.Offset(touch + touchSize - 5)]);
        Assert.Equal(sites.KickEntry, touch + touchSize + with.ReadInt32(touch + touchSize - 4));

    }

    [Fact]
    public void Cross_gauge_hooks_the_three_calls_the_wait_phase_the_power_and_the_cap()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).CrossGauge);
        var sites = ExeLocator.LocateCrossGauge(original)!;
        // the cross start 0x588010, called from the state 9 handler's two waiting places and from a planner; the wait counter's
        // increment, the power the game asks (fatigue word 0x3BE0DE8 loaded right after) and the stat's cap
        Assert.Equal(0x588779, sites.Call1);
        Assert.Equal(0x58891D, sites.Call2);
        Assert.Equal(0x4E4010, sites.Call3);
        Assert.Equal(0x588010, sites.StartCross);
        Assert.Equal(0x58889E, sites.Phase);
        Assert.Equal(0x587A51, sites.Power);
        Assert.Equal(0x3BE0DE8, sites.Fatigue);
        Assert.Equal(0x587AD2, sites.Cap);
        Assert.NotEqual(0, sites.TickCount);
        // the aim: in the cross start right after the receiver choice, with the game functions and the lead byte it uses
        Assert.Equal(0x58802B, sites.Aim);
        Assert.Equal(0x496FA0, sites.AngleBetween);
        Assert.Equal(0x4B2F70, sites.StickAngle);
        Assert.Equal(0x5091E0, sites.OnPitch);
        Assert.Equal(0x3BE127C, sites.Lead);
        Assert.Equal(0x4E3F6A, sites.PlannerWait);

        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var built = ExePatcher.Build(original, options with { CrossGauge = true });
        var with = new PeImage(built);

        // the state (the fill time, then the pads' holds) is in the end of .rdata, made writable
        Assert.Equal(PatchOptions.DefaultCrossGaugeMs, with.ReadInt32(sites.State));
        Assert.Equal(new PeImage(original).Named(".rdata")!.End - 0xA8, sites.State);
        Assert.Equal(0x80000000u, BitConverter.ToUInt32(built, RdataFlagsOffset(built)) & 0x80000000u);

        // every hooked place is a jump into a cave
        (int Site, int Length)[] hooks = [(sites.Call1, 5), (sites.Call2, 5), (sites.Call3, 5), (sites.Phase, 5), (sites.Power, 6), (sites.Cap, 8), (sites.Aim, 7), (sites.PlannerWait, 6)];
        foreach (var (site, length) in hooks)
        {
            Assert.Equal(0xE9, with.Bytes[with.Offset(site)]);
            for (int n = 5; n < length; n++) Assert.Equal(0x90, with.Bytes[with.Offset(site) + n]);
            Assert.NotEqual(0xCC, with.Bytes[with.Offset(with.Rel32Target(site))]);
        }

        // a relay starts with the human test, ends with the call and a jump back after the hooked call
        int relay = with.Rel32Target(sites.Call1);
        Assert.True(with.Matches(relay, [0x80, 0x7E, 0x47, 0x08]));
        Assert.Equal(sites.StartCross, with.Rel32Target(relay + 38));
        Assert.Equal(sites.Call1 + 5, with.Rel32Target(relay + 43));

        // the helper (the one validated in game, 0.35 s, started 33 ms early), with the three addresses it uses
        int helper = with.Rel32Target(relay + 18);
        byte[] expected =
        [
            0x60, 0x9C, 0xFF, 0x15, .. BitConverter.GetBytes(sites.TickCount),
            0x0F, 0xB6, 0x4E, 0x47, 0xC1, 0xE1, 0x03, 0x81, 0xC1, .. BitConverter.GetBytes(sites.State + 4),
            0x8B, 0x51, 0x04, 0x85, 0xD2, 0x74, 0x10, 0x89, 0xC3, 0x29, 0xD3, 0x81, 0xFB, 0x64, 0x00, 0x00, 0x00, 0x77, 0x04, 0x8B, 0x19, 0xEB, 0x05,
            0x8D, 0x58, 0xDF, 0x89, 0x19, 0x89, 0x41, 0x04, 0x29, 0xD8, 0xC1, 0xE0, 0x07, 0x31, 0xD2, 0x8B, 0x0D, .. BitConverter.GetBytes(sites.State),
            0xF7, 0xF1, 0x3D, 0x80, 0x00, 0x00, 0x00, 0x76, 0x05, 0xB8, 0x80, 0x00, 0x00, 0x00, 0x88, 0x46, 0x4D, 0x9D, 0x61, 0xC3,
        ];
        Assert.True(with.Matches(helper, expected));

        // the power: the fatigue load replayed, a human's power from the gauge (0x4000 + 0x5000 at most), then back after the hooked load
        int power = with.Rel32Target(sites.Power);
        Assert.True(with.Matches(power, [0x8B, 0x3D, .. BitConverter.GetBytes(sites.Fatigue), 0x80, 0x7E, 0x47, 0x08, 0x73, 0x24, 0x52]));
        Assert.True(with.Matches(power + 30, [0x69, 0xD2, 0x00, 0x50, 0x00, 0x00, 0xC1, 0xEA, 0x07, 0x81, 0xC2, 0x00, 0x40, 0x00, 0x00, 0x89, 0xD0, 0x5A]));
        Assert.Equal(sites.Power + 6, with.Rel32Target(power + 48));

        // the cap: the add replayed, a human's gauge adds 0x3000 at most, then the pushes replayed and back after the hooked bytes
        int cap = with.Rel32Target(sites.Cap);
        Assert.True(with.Matches(cap, [0x03, 0xC2, 0x80, 0x7E, 0x47, 0x08, 0x73, 0x0F, 0x0F, 0xB6, 0x4E, 0x4D, 0x69, 0xC9, 0x00, 0x30, 0x00, 0x00, 0xC1, 0xE9, 0x07, 0x01, 0xC8, 0x50, 0x53, 0x89, 0x44, 0x24, 0x28]));
        Assert.Equal(sites.Cap + 8, with.Rel32Target(cap + 29));

        // the aim: the two instructions replayed, humans only, the direction from the stick or the facing; it ends with the jump back and the angle unit
        int aim = with.Rel32Target(sites.Aim);
        Assert.True(with.Matches(aim, [0x8B, 0x4C, 0x24, 0x28, 0x88, 0x46, 0x48, 0x80, 0x7E, 0x47, 0x08, 0x72, 0x05, 0xE9]));
        Assert.Equal(sites.Aim + 7, with.Rel32Target(aim + 13));
        Assert.True(with.Matches(aim + 18, [0x60, 0xF6, 0x86, 0xB0, 0x00, 0x00, 0x00, 0xF0, 0x74, 0x0E, 0x56, 0xE8]));
        Assert.Equal(sites.StickAngle, with.Rel32Target(aim + 29));
        Assert.True(with.Matches(aim + 34, [0x83, 0xC4, 0x04, 0x0F, 0xB7, 0xE8, 0xEB, 0x04, 0x0F, 0xB7, 0x6E, 0x26]));
        byte[] turn = BitConverter.GetBytes((float)(2 * Math.PI / 65536));
        int aimSize = Enumerable.Range(0, 600).First(n => with.Matches(aim + n, turn)) + 4;
        Assert.Equal(0x61, with.Bytes[with.Offset(aim + aimSize - 10)]);
        Assert.Equal(sites.Aim + 7, with.Rel32Target(aim + aimSize - 9));
        Assert.Equal((float)(2 * Math.PI / 65536), BitConverter.ToSingle(with.Bytes, with.Offset(aim + aimSize - 4)));

        // the planner's wait (a cross asked on the run): a human's counter set to 7, the load replayed, back after the hooked load (validated in game)
        int plannerWait = with.Rel32Target(sites.PlannerWait);
        Assert.True(with.Matches(plannerWait, [0x80, 0x7E, 0x47, 0x08, 0x73, 0x07, 0xC6, 0x86, 0x20, 0x02, 0x00, 0x00, 0x07, 0x8A, 0x96, 0x20, 0x02, 0x00, 0x00, 0xE9]));
        Assert.Equal(sites.PlannerWait + 6, with.Rel32Target(plannerWait + 19));

        // the fill time has limits
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { CrossGauge = true, CrossGaugeMs = PatchOptions.MinCrossGaugeMs - 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { CrossGauge = true, CrossGaugeMs = PatchOptions.MaxCrossGaugeMs + 1 }));
    }

    [Fact]
    public void Defence_line_takes_the_fixed_drop_off_in_both_halves()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).DefenceLine);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { DefenceLine = PatchOptions.DefaultDefenceLine });
        var image = new PeImage(with);

        // read in the line function (0x5E1BD0) and zeroed in memory during a match: mov edx,-0xA00 at 0x5E1E66 (ball in
        // the side's own half), sub eax,0xA00 at 0x5E1FC5 (ball in the other half)
        const int ownHalf = 0x5E1E67, otherHalf = 0x5E1FC6;
        Assert.Equal(-0xA00, BitConverter.ToInt32(without, image.Offset(ownHalf)));
        Assert.Equal(0xA00, BitConverter.ToInt32(without, image.Offset(otherHalf)));
        Assert.Equal(0, image.ReadInt32(ownHalf));
        Assert.Equal(0, image.ReadInt32(otherHalf));
        var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
        Assert.All(changed, i => Assert.True(new[] { ownHalf, otherHalf }.Any(va => i - image.Offset(va) is >= 0 and < 4)));

        // half of the drop left at 50 %
        Assert.Equal(0x500, CodeCaves.DefenceLineDrop(50));
        var half = new PeImage(ExePatcher.Build(original, options with { DefenceLine = 50 }));
        Assert.Equal(-0x500, half.ReadInt32(ownHalf));
        Assert.Equal(0x500, half.ReadInt32(otherHalf));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { DefenceLine = 10 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { DefenceLine = 110 }));
    }

    [Fact]
    public void Stick_dead_zone_lowers_the_four_axis_limits_and_eases_the_set_piece_aims()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).StickDeadZone);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { StickDeadZone = PatchOptions.DefaultStickDeadZone });
        var image = new PeImage(with);

        // measured in game: the imm8 of the 4 "cmp eax,25h" of the pad reader; 18 % of 127 -> 23
        int[] sites = [0x8B7D83, 0x8B7DAA, 0x8B7DD1, 0x8B7DFC];
        Assert.Equal(23, CodeCaves.StickDeadZoneLimit(PatchOptions.DefaultStickDeadZone));
        Assert.Equal(0x25, CodeCaves.StickDeadZoneLimit(PatchOptions.GameStickDeadZone));
        Assert.All(sites, va => Assert.Equal(0x25, without[image.Offset(va)]));
        Assert.All(sites, va => Assert.Equal(23, with[image.Offset(va)]));
        // measured in game: the corner (0x58EFE1), free kick (0x58AEF6) and goal kick (0x5986FC, 0x598B5B) aims, now hooked
        (int Va, bool GoalKick)[] aims = [(0x58AEF6, false), (0x58EFE1, false), (0x5986FC, true), (0x598B5B, true)];
        var hooked = new List<(int Start, int Length)>();
        foreach (var (va, goalKick) in aims)
        {
            int length = goalKick ? CodeCaves.GoalKickAimLength : CodeCaves.SetPieceAimLength;
            Assert.Equal(0x84, without[image.Offset(va)]);                       // test al,al
            Assert.Equal(0xE9, with[image.Offset(va)]);                          // jmp cave
            int cave = va + 5 + image.ReadInt32(va + 1);
            var expected = CodeCaves.SetPieceAim(cave, va, goalKick);
            Assert.Equal(expected.EntryBytes, with.AsSpan(image.Offset(va), length).ToArray());
            Assert.Equal(expected.CaveBytes, with.AsSpan(image.Offset(cave), expected.CaveBytes.Length).ToArray());
            Assert.Equal(va + length, cave + expected.CaveBytes.Length + image.ReadInt32(cave + expected.CaveBytes.Length - 4));
            hooked.Add((image.Offset(va), length));
            hooked.Add((image.Offset(cave), expected.CaveBytes.Length));
        }
        Assert.Equal(2, CodeCaves.SetPieceAim(0, 0, goalKick: true).CaveBytes.Length - CodeCaves.SetPieceAim(0, 0).CaveBytes.Length);   // shl ecx,1

        // measured in game: the training free kick ball placement (0x4AF58E) and its two "+0x40" moves (x 0x3BCE926, z 0x3BCE928)
        const int placement = 0x4AF58E;
        Assert.Equal(new byte[] { 0x84, 0xDB, 0xBF, 0xC0, 0xFF, 0xFF, 0xFF }, without.AsSpan(image.Offset(placement), CodeCaves.BallPlacementLength).ToArray());
        int placementCave = placement + 5 + image.ReadInt32(placement + 1);
        var placementHook = CodeCaves.BallPlacement(placementCave, placement, 0x1016680);
        Assert.Equal(placementHook.EntryBytes, with.AsSpan(image.Offset(placement), CodeCaves.BallPlacementLength).ToArray());
        Assert.Equal(placementHook.CaveBytes, with.AsSpan(image.Offset(placementCave), placementHook.CaveBytes.Length).ToArray());
        hooked.Add((image.Offset(placement), CodeCaves.BallPlacementLength));
        hooked.Add((image.Offset(placementCave), placementHook.CaveBytes.Length));
        foreach (var (va, position) in new[] { (0x4AF5B4, 0x3BCE926), (0x4AF5EE, 0x3BCE928) })
        {
            Assert.Equal((byte[])[0x66, 0x83, 0x05, .. BitConverter.GetBytes(position), 0x40], without.AsSpan(image.Offset(va), 8).ToArray());
            Assert.Equal((byte[])[0x66, 0x29, 0x3D, .. BitConverter.GetBytes(position), 0x90], with.AsSpan(image.Offset(va), 8).ToArray());
            hooked.Add((image.Offset(va), 8));
        }
        var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
        Assert.DoesNotContain(changed, i => !sites.Select(image.Offset).Contains(i) && !hooked.Any(h => i >= h.Start && i < h.Start + h.Length));
        Assert.All(sites, va => Assert.Contains(image.Offset(va), changed));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { StickDeadZone = 1 }));
    }

    [Fact]
    public void Lofted_aim_squares_the_gauge_and_narrows_the_receiver_angle()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).LoftedAim);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { LoftedAim = true });
        var image = new PeImage(with);

        // measured in game: the gauge conversion at 0x5690F4 (12 bytes) and the angle byte of cmp word [esp+0x1C],0x20 at 0x569394
        Assert.Equal(new byte[] { 0x0F, 0xB6, 0xC0, 0xC1, 0xE8, 0x03, 0x69, 0xC0, 0x80, 0x03, 0x00, 0x00 }, without[image.Offset(0x5690F4)..(image.Offset(0x5690F4) + 12)]);
        Assert.Equal(CodeCaves.LoftedGaugeSquare, with[image.Offset(0x5690F4)..(image.Offset(0x5690F4) + 12)]);
        Assert.Equal(0x20, without[image.Offset(0x569394)]);
        Assert.Equal(CodeCaves.LoftedAngle, with[image.Offset(0x569394)]);
        var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
        Assert.All(changed, i => Assert.True(i - image.Offset(0x5690F4) is >= 0 and < 12 || i == image.Offset(0x569394)));

        // same distance as the game at a full gauge (0x80): 0x80 * 0x80 * 7 / 8 = 0x3800
        Assert.Equal(0x3800, 0x80 * 0x80 * 7 / 8);
    }

    [Fact]
    public void Tackle_widens_the_pressing_challenge_reach_and_the_attempt_distance()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).Tackle);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var without = ExePatcher.Build(original, options);

        // measured in game: cmp edi,0xA0 ; jge ; push 0x50 at 0x572AE8, before the take-ball attempt 0x461DC0
        var image = new PeImage(without);
        Assert.Equal(new byte[] { 0x81, 0xFF, 0xA0, 0x00, 0x00, 0x00, 0x7D, 0x5B, 0x6A, 0x50 }, without[image.Offset(0x572AE8)..(image.Offset(0x572AE8) + 10)]);

        // 180 % (reach 288, parameter 144 capped at 127, a signed byte) for the human teams only: the reach test jumps to a
        // cave that gives a pressing player (esi) of a team that is not human the game's 100 %, and the human teams are learnt
        // at the kick function's entry (hooked although no shot option is on)
        Assert.Equal((0xA0 * 140 / 100, (byte)112), CodeCaves.TackleValues(140));
        var with = ExePatcher.Build(original, options with { Tackle = 180 });
        var withImage = new PeImage(with);
        Assert.Equal(0xE9, with[withImage.Offset(0x572AE8)]);
        int humanCave = withImage.Rel32Target(0x572AE8);
        var shot = ExeLocator.Locate(original).Shot!;
        byte[] humanTest = [0x0F, 0xB6, 0x4E, 0x12, 0x83, 0xE1, 0x01, 0x80, 0xB9, .. BitConverter.GetBytes(shot.HumanScores), CodeCaves.HumanScore, 0x73];
        Assert.True(with.AsSpan(withImage.Offset(humanCave), humanTest.Length).SequenceEqual(humanTest));
        Assert.Contains(Enumerable.Range(humanCave, 40), a => with[withImage.Offset(a)] == 0x6A && with[withImage.Offset(a) + 1] == 100 && with[withImage.Offset(a) + 2] == 0x58);
        Assert.Contains(Enumerable.Range(humanCave, 120), a => with[withImage.Offset(a)] == 0xE9 && withImage.Rel32Target(a) == 0x572AF2);
        Assert.Equal(0xE9, with[withImage.Offset(shot.KickEntry)]);

        // the AI's own reach (TackleAi 140): its branch loads 140 (mov eax,140) instead of push 100 ; pop eax, the humans' branch is unchanged
        var ai = ExePatcher.Build(original, options with { Tackle = 180, TackleAi = 140 });
        var aiImage = new PeImage(ai);
        int aiCave = aiImage.Rel32Target(0x572AE8);
        Assert.True(ai.AsSpan(aiImage.Offset(aiCave), humanTest.Length).SequenceEqual(humanTest));
        Assert.Contains(Enumerable.Range(aiCave, 40), a => ai[aiImage.Offset(a)] == 0xB8 && BitConverter.ToInt32(ai, aiImage.Offset(a) + 1) == 140);
        Assert.DoesNotContain(Enumerable.Range(aiCave, 40), a => ai[aiImage.Offset(a)] == 0x6A && ai[aiImage.Offset(a) + 1] == 100 && ai[aiImage.Offset(a) + 2] == 0x58);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { Tackle = 180, TackleAi = 90 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { Tackle = 180, TackleAi = 200 }));

        // with F8: a jump to a cave that comes back to push edi, or goes to the attempt's skip (0x572B4B)
        var debug = ExePatcher.Build(original, options with { Tackle = 180, TackleDebug = true });
        image = new PeImage(debug);
        Assert.Equal(0xE9, debug[image.Offset(0x572AE8)]);
        int cave = image.Rel32Target(0x572AE8);
        Assert.Contains(Enumerable.Range(cave, 120), a => debug[image.Offset(a)] == 0xE9 && image.Rel32Target(a) == 0x572B4B);
        Assert.Contains(Enumerable.Range(cave, 120), a => debug[image.Offset(a)] == 0xE9 && image.Rel32Target(a) == 0x572AF2);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { Tackle = 200 }));
    }

    [Fact]
    public void Sprint_turns_raise_the_turn_limit_turn_the_player_at_both_touches_and_play_the_turning_animation_sooner()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).SprintTurn);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { SprintTurn = 90 });
        var image = new PeImage(with);

        // measured in game: push 0x1000 at 0x4E2AE6 (ball turn limit of a sprint stride), touch at 0x5AFB32
        Assert.Equal(new byte[] { 0x68, 0x00, 0x10, 0x00, 0x00 }, without[image.Offset(0x4E2AE6)..(image.Offset(0x4E2AE6) + 5)]);
        Assert.Equal(0xE9, with[image.Offset(0x4E2AE6)]);
        int limit = image.Rel32Target(0x4E2AE6);
        Assert.Equal(0x3BCF5B2, image.ReadInt32(limit + 23));                       // mov eax,[eax+dribble accuracy]
        Assert.Contains(BitConverter.GetBytes(CodeCaves.Angle(90)), Chunks(with, image.Offset(limit), 83));
        Assert.Equal(0x4E2AEB, image.Rel32Target(limit + 78));                      // back after the push

        // both sprint touches (one per foot) turn the player with the ball
        Assert.Equal(0xE9, with[image.Offset(0x5AFB32)]);
        Assert.Equal(new byte[] { 0x90, 0x90 }, with[(image.Offset(0x5AFB32) + 5)..(image.Offset(0x5AFB32) + 7)]);
        int touch = image.Rel32Target(0x5AFB32);
        Assert.Equal(0xBCCE94, image.ReadInt32(touch + 4));                         // ball pointer
        Assert.Equal(new byte[] { 0x50, 0x33, 0xC0, 0x66, 0x8B, 0x47, 0x30 }, with[(image.Offset(touch) + 53)..(image.Offset(touch) + 60)]);
        Assert.Equal(0x5AFB39, image.Rel32Target(touch + 60));                      // back after the 7 replaced bytes

        Assert.Equal(0xE9, with[image.Offset(0x5AFE5C)]);
        Assert.Equal(new byte[] { 0x90, 0x90, 0x90, 0x90 }, with[(image.Offset(0x5AFE5C) + 5)..(image.Offset(0x5AFE5C) + 9)]);
        int other = image.Rel32Target(0x5AFE5C);
        Assert.Equal(0xBCCE94, image.ReadInt32(other + 4));
        Assert.Equal(new byte[] { 0x33, 0xC9, 0x66, 0x8B, 0x4F, 0x30, 0x83, 0xC4, 0x0C }, with[(image.Offset(other) + 53)..(image.Offset(other) + 62)]);
        Assert.Equal(0x5AFE65, image.Rel32Target(other + 62));                      // back after the 9 replaced bytes

        // the turning animation from 45 degrees (cmp ax,0x50 -> 0x20 at 0x4E287C)
        Assert.Equal(0x50, without[image.Offset(0x4E287E)]);
        Assert.Equal(0x20, with[image.Offset(0x4E287E)]);

        // only the entries, their caves and the animation byte change
        var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
        Assert.All(changed, i => Assert.True(i - image.Offset(0x4E2AE6) is >= 0 and < 5 || i - image.Offset(0x5AFB32) is >= 0 and < 7
            || i - image.Offset(0x5AFE5C) is >= 0 and < 9 || i == image.Offset(0x4E287E)
            || i - image.Offset(limit) is >= 0 and < 83 || i - image.Offset(touch) is >= 0 and < 65 || i - image.Offset(other) is >= 0 and < 67));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { SprintTurn = 30 }));

        // with F7, the maximum is read from the test keys' state (+26), in degrees
        var debug = ExePatcher.Build(original, options with { SprintTurn = 90, SprintTurnDebug = true });
        image = new PeImage(debug);
        Assert.Equal(0xE9, debug[image.Offset(0x4E2AE6)]);

        static IEnumerable<byte[]> Chunks(byte[] bytes, int from, int length) =>
            Enumerable.Range(from, length - 3).Select(i => bytes[i..(i + 4)]);
    }

    [Fact]
    public void Skip_intro_only_turns_the_three_skip_jumps_into_nops()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).SkipIntro);
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true);
        var without = ExePatcher.Build(original, options);
        var with = ExePatcher.Build(original, options with { SkipIntro = true });

        // movie: je at 0x88E361 ; logos: je at 0x9AFAD5 and 0x9AFAE4 (measured in game)
        var image = new PeImage(original);
        int[] jumps = [0x88E361, 0x9AFAD5, 0x9AFAE4];
        var expected = jumps.SelectMany(j => new[] { image.Offset(j), image.Offset(j) + 1 }).Order().ToList();
        var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
        Assert.Equal(expected, changed);
        Assert.All(changed, i => Assert.Equal(0x90, with[i]));
        Assert.All(jumps, j => Assert.Equal(0x74, original[image.Offset(j)]));
    }

    [Fact]
    public void Skip_intro_alone_is_detected_as_patched()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var built = ExePatcher.Build(original, new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true));
        Assert.True(ExePatcher.Analyze(built).AlreadyPatched);
        Assert.False(ExePatcher.IsSupported(built));
    }

    [Fact]
    public void Build_refuses_an_exe_where_a_location_is_missing()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var altered = (byte[])original.Clone();
        altered[new PeImage(original).Offset(0x40D740)] ^= 0xFF;   // clip function entry
        var report = ExePatcher.Analyze(altered);
        Assert.False(report.Display);
        Assert.NotEmpty(report.Problems);
        Assert.Throws<PatchException>(() => ExePatcher.Build(altered, new PatchOptions(398, true)));
    }

    [Fact]
    public void Analyze_recognises_the_validated_build_and_finds_every_location()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var report = ExePatcher.Analyze(original);
        Assert.Empty(report.Problems);
        Assert.True(report.Validated);
        Assert.False(report.AlreadyPatched);
        Assert.True(report.Display);
        Assert.True(report.FreeDirection);
    }

    [Theory]
    [InlineData("PES6_v6_16x9.exe")]
    [InlineData("PES6_v6_32x9.exe")]
    public void Analyze_detects_an_exe_patched_by_earlier_versions(string patched)
    {
        var exe = Load(patched);
        if (exe == null) return;

        var report = ExePatcher.Analyze(exe);
        Assert.True(report.AlreadyPatched);
        Assert.False(ExePatcher.IsSupported(exe));
    }

    [Fact]
    public void Report_names_the_file_its_hash_and_what_can_be_applied()
    {
        var path = Reference == null ? null : Path.Combine(Reference, "PES6.orig.exe");
        if (path == null || !File.Exists(path)) return;

        var text = Diagnostics.Report(path);
        Assert.Contains("PES6.orig.exe", text);
        Assert.Contains(ExePatcher.ValidatedSha256.First(), text);
    }

    [Fact]
    public void A_build_with_another_hash_but_the_same_code_is_patched_the_same_way()
    {
        var original = Load("PES6.orig.exe");
        var expected = Load("PES6_v6_16x9.exe");
        if (original == null || expected == null) return;

        // change the PE timestamp: another hash, same code
        var other = (byte[])original.Clone();
        int timestamp = BitConverter.ToInt32(other, 0x3C) + 8;
        other[timestamp] ^= 0x5A;

        var report = ExePatcher.Analyze(other);
        Assert.False(report.Validated);
        Assert.True(report.Display && report.FreeDirection);

        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true);
        var built = ExePatcher.Build(other, options, avoidNemesis: false);
        var reference = ExePatcher.Build(original, options, avoidNemesis: false);
        reference[timestamp] ^= 0x5A;
        Assert.Equal(reference, built);
        expected[timestamp] ^= 0x5A;
        AssertSameExceptKickRelay(expected, built, CodeCaves.KickRelaySize(direction: true, closeDribble: true));
    }

    [Fact]
    public void Free_direction_rounds_the_snapped_dribble_touch_back_to_the_stick_angle()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        // only the free direction: the cave starts with the snapped touch test, then the pad loop
        var built = ExePatcher.Build(original, new PatchOptions(398, FreeDirection: true, Display: false));
        var image = new PeImage(built);
        int relay = image.Offset(KickRelay);
        int cave = image.Offset(KickRelay + 5 + BitConverter.ToInt32(built, relay + 1));
        Assert.Equal(0x3D, built[cave + 3]);
        Assert.Equal(0x5ADEC6, BitConverter.ToInt32(built, cave + 4));
        Assert.Equal(0x1016682, BitConverter.ToInt32(built, cave + 18));   // pad 0 stick magnitude
        Assert.Equal(0x1016680, BitConverter.ToInt32(built, cave + 29));   // pad 0 stick angle

        // close dribbling alone is unchanged since 1.4: no direction part
        var close = ExePatcher.Build(original, new PatchOptions(398, FreeDirection: false, Display: false, CloseDribble: true));
        var closeImage = new PeImage(close);
        int closeCave = closeImage.Offset(KickRelay + 5 + BitConverter.ToInt32(close, closeImage.Offset(KickRelay) + 1));
        Assert.Equal(0x5AF6D3, BitConverter.ToInt32(close, closeCave + CloseDribbleSwitchSize + 4));
    }

    /// <summary>
    /// F1 switch at the start of the close dribbling part: set-up call on the first touch, then (when the
    /// Kitserver message is not installed) push ; call [GetAsyncKeyState] ; test ; je ; xor ; then cmp ; jne.
    /// </summary>
    private const int CloseDribbleSwitchSize = 51 + CodeCaves.RelayStickScanSize;   // the F1 switch, then the stick scan

    private const int SwitchState = 0xBC3FF0;   // last 16 bytes of .rdata

    [Fact]
    public void Close_dribble_can_be_switched_with_F1_through_a_flag_in_writable_rdata()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var built = ExePatcher.Build(original, new PatchOptions(398, FreeDirection: false, Display: false, CloseDribble: true));
        var image = new PeImage(built);
        int relayCave = KickRelay + 5 + BitConverter.ToInt32(built, image.Offset(KickRelay) + 1);
        int cave = image.Offset(relayCave);

        Assert.Equal(SwitchState + 1, BitConverter.ToInt32(built, cave + 2));          // cmp byte [set up],0
        int setUp = relayCave + 14 + BitConverter.ToInt32(built, cave + 10);          // call set-up
        Assert.Equal(SwitchState + 2, BitConverter.ToInt32(built, cave + 16));         // cmp byte [message hook],0
        Assert.Equal([0x6A, 0x70, 0xFF, 0x15], built.AsSpan(cave + 23, 4).ToArray());  // push VK_F1 ; call [...]
        Assert.Equal(0xB7D2E0, BitConverter.ToInt32(built, cave + 27));               // user32!GetAsyncKeyState
        Assert.Equal(SwitchState, BitConverter.ToInt32(built, cave + 37));             // xor byte [off],1
        Assert.Equal(SwitchState, BitConverter.ToInt32(built, cave + 44));             // cmp byte [off],0
        Assert.Equal(0x80000000u, BitConverter.ToUInt32(built, RdataFlagsOffset(built)) & 0x80000000u);

        // the stick scan also reads the pads' button word (the d-pad is not in the stick table): imul edx,ecx,0x58 ; mov eax,[edx+pad]
        Assert.Equal([0x33, 0xC9, 0x80, 0x3C, 0x8D], built.AsSpan(cave + 51, 5).ToArray());
        Assert.Equal([0x6B, 0xD1, 0x58, 0x8B, 0x82], built.AsSpan(cave + 63, 5).ToArray());
        Assert.Equal(0x3A5C390, BitConverter.ToInt32(built, cave + 68));

        // the set-up cave asks kload.dll for HookFunction and KDrawText, and holds both messages
        var text = System.Text.Encoding.ASCII.GetString(built, image.Offset(setUp), 400);
        Assert.Contains("kload.dll\0KDrawText\0HookFunction\0", text);
        Assert.Contains(ExePatcher.Ascii(Loc.T("Overlay.CloseDribbleOn")) + "\0", text);
        Assert.Contains(ExePatcher.Ascii(Loc.T("Overlay.CloseDribbleOff")) + "\0", text);
        Assert.Equal(0u, BitConverter.ToUInt32(original, RdataFlagsOffset(original)) & 0x80000000u);

        // without close dribbling, .rdata stays read-only
        var without = ExePatcher.Build(original, new PatchOptions(398, FreeDirection: true));
        Assert.Equal(0u, BitConverter.ToUInt32(without, RdataFlagsOffset(without)) & 0x80000000u);
    }

    [Theory]
    [InlineData(1920, 1080, 398)]
    [InlineData(2560, 1440, 398)]
    [InlineData(5120, 1440, 796)]
    [InlineData(3440, 1440, 535)]
    public void Half_width_follows_the_aspect_ratio(int width, int height, int half) =>
        Assert.Equal(half, new InstallSettings(width, height, true, true, 1.0).Half);

    [Fact]
    public void Kload_for_32x9_matches_the_validated_profile()
    {
        var before = Load(@"profiles\16x9\kload.cfg");
        var expected = Load(@"profiles\32x9\kload.cfg");
        if (before == null || expected == null) return;

        var text = KloadConfig.Apply(System.Text.Encoding.ASCII.GetString(before), 5120, 1440, borderlessWindow: true);
        Assert.Equal(System.Text.Encoding.ASCII.GetString(expected), text);
    }

    [Fact]
    public void Kload_without_borderless_window_comments_the_window_lines_out()
    {
        var text = KloadConfig.Apply("dx.window.x = 0\r\ndx.window.width = 5120\r\ninternal.resolution.width = 0\r\n", 2560, 1440, borderlessWindow: false);
        Assert.Contains("#dx.window.x = 0", text);
        Assert.Contains("#dx.window.width = 5120", text);
        Assert.Contains("internal.resolution.width = 2560", text);
    }

    [Theory]
    [InlineData(5760, 3240, 1920, 1080, true)]    // supersampling, same aspect ratio
    [InlineData(1920, 1080, 1920, 1080, true)]
    [InlineData(1920, 1080, 2560, 1440, false)]   // smaller than the display
    [InlineData(2560, 1440, 5120, 1440, false)]   // other aspect ratio
    [InlineData(0, 0, 1920, 1080, false)]
    public void Kload_keeps_a_supersampled_internal_resolution(int iw, int ih, int width, int height, bool kept)
    {
        var text = KloadConfig.Apply($"internal.resolution.width = {iw}\r\ninternal.resolution.height = {ih}\r\n", width, height, borderlessWindow: false);
        var (w, h) = kept ? (iw, ih) : (width, height);
        Assert.Contains($"internal.resolution.width = {w}\r\ninternal.resolution.height = {h}", text);
    }

    private const string KloadWithDlls =
        "debug = 1\r\n\r\nDLL.num = 3\r\nDLL.0 = \"kitserver\\zlib1.dll\"\r\nDLL.1 = \"kitserver\\lodmixer.dll\"\r\nDLL.2 = \"kitserver\\speeder.dll\"\r\n\r\ndx.fullscreen.width = 1920\r\n";

    [Fact]
    public void Physics_mod_is_added_at_the_end_of_the_dll_list_and_removed_cleanly()
    {
        var added = KloadConfig.SetDll(KloadWithDlls, PhysicsMod.KloadPath, loaded: true);
        Assert.Contains("DLL.num = 4\r\n", added);
        Assert.Contains("DLL.2 = \"kitserver\\speeder.dll\"\r\nDLL.3 = \"kitserver\\pes6_game_physics_mod.dll\"\r\n\r\ndx.fullscreen.width = 1920", added);
        Assert.Equal(added, KloadConfig.SetDll(added, PhysicsMod.KloadPath, loaded: true));   // already there

        Assert.Equal(KloadWithDlls, KloadConfig.SetDll(added, PhysicsMod.KloadPath, loaded: false));
        Assert.Equal(KloadWithDlls, KloadConfig.SetDll(KloadWithDlls, PhysicsMod.KloadPath, loaded: false));
    }

    [Fact]
    public void Removing_a_dll_in_the_middle_renumbers_the_list()
    {
        var text = KloadWithDlls.Replace("DLL.num = 3", "DLL.num = 4").Replace("DLL.2 = ", "DLL.3 = ")
            .Replace("DLL.1 = \"kitserver\\lodmixer.dll\"\r\n", "DLL.1 = \"kitserver\\lodmixer.dll\"\r\nDLL.2 = \"kitserver\\PES6_GAME_PHYSICS_MOD.DLL\"\r\n");
        Assert.Equal(KloadWithDlls, KloadConfig.SetDll(text, PhysicsMod.KloadPath, loaded: false));
        Assert.Equal(["kitserver\\zlib1.dll", "kitserver\\lodmixer.dll", "kitserver\\speeder.dll"], KloadConfig.Dlls(KloadWithDlls));
    }

    [Fact]
    public void Lodmixer_of_another_format_is_not_recognised()
    {
        Assert.False(LodmixerData.IsRecognized(new byte[41]));
        Assert.True(LodmixerData.IsRecognized(new byte[45]));
    }

    [Fact]
    public void Lodmixer_and_settings_for_32x9_match_the_validated_profile()
    {
        var lod16 = Load(@"profiles\16x9\lodmixer.dat");
        var lod32 = Load(@"profiles\32x9\lodmixer.dat");
        var set16 = Load(@"profiles\16x9\settings.dat");
        var set32 = Load(@"profiles\32x9\settings.dat");
        if (lod16 == null || lod32 == null || set16 == null || set32 == null) return;

        Assert.Equal(lod32, LodmixerData.SetAspect(lod16, 32f / 9));
        Assert.True(GameSettingsData.HasValidChecksum(set16));
        Assert.Equal(set32, GameSettingsData.SetResolution(set16, 5120, 1440));
    }

    [Fact]
    public void Settings_checksum_is_the_sum_of_the_bytes_from_offset_4()
    {
        var data = new byte[] { 3, 0, 0, 0, 0x80, 0x07, 0x38, 0x04, 1, 2, 3 };
        var updated = GameSettingsData.SetResolution(data, 5120, 1440);
        Assert.Equal((5120, 1440), GameSettingsData.GetResolution(updated));
        Assert.True(GameSettingsData.HasValidChecksum(updated));
    }

    [Fact]
    public void Build_adds_a_section_when_the_padding_runs_are_not_enough()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        // an exe whose code has no padding run: every 0xCC run of the code section is filled
        var crowded = (byte[])original.Clone();
        var code = new PeImage(crowded).Code;
        for (int p = code.RawOffset, end = p + code.MappedSize; p < end;)
        {
            int run = p;
            while (run < end && crowded[run] == 0xCC) run++;
            if (run - p >= 80) Array.Fill(crowded, (byte)0x90, p, run - p);
            p = run == p ? p + 1 : run;
        }
        Assert.True(ExePatcher.IsSupported(crowded));

        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, CloseDribbleStrengthDebug: true,
            FreeKick: true, ShotPower: 80, ShotPowerDebug: true, ShotAccuracy: 50);
        var built = ExePatcher.Build(crowded, options);

        var image = new PeImage(built);
        var added = image.Named(PeImage.OverflowSectionName);
        Assert.NotNull(added);
        Assert.Equal(0, built.Length % 0x200);
        Assert.Equal(new PeImage(crowded).Sections.Count + 1, image.Sections.Count);
        Assert.True(ExePatcher.Analyze(built)!.AlreadyPatched);
    }

    [Fact]
    public void Counter_runs_open_the_gate_of_the_run_around_the_marker()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).CounterRuns);
        Assert.Equal(0x6213E4, ExeLocator.LocateCounterRuns(original));

        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        var off = new PeImage(ExePatcher.Build(original, options));
        var on = new PeImage(ExePatcher.Build(original, options with { CounterRuns = true }));

        // validated in game on 2026-12-22 (research/patches.json: counter-runs-more)
        Assert.True(off.Matches(0x62140A, [0x7F, 0x6B]));
        Assert.True(on.Matches(0x62140A, [0x90, 0x90]));
        Assert.True(off.Matches(0x621450, [0x7A, 0x25]));
        Assert.True(on.Matches(0x621450, [0x90, 0x90]));
        Assert.Equal(0x01000000, off.ReadInt32(0x621458));
        Assert.Equal(0x04000000, on.ReadInt32(0x621458));
    }

    [Fact]
    public void Inside_foot_shots_hook_the_low_shot_chooser()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;
        Assert.True(ExePatcher.Analyze(original).InsideFootShots);
        var sites = ExeLocator.LocateInsideFootShots(original)!;
        Assert.Equal((0x46F644, 0x469F70, 0x4DACC0), (sites.Check, sites.CheckTarget, sites.Step));
        Assert.Equal([0x545F2A, 0x548966, 0x548E55, 0x5495E8], sites.Returns);
        var options = new PatchOptions(398, FreeDirection: false, Display: false, SkipIntro: true);
        var on = new PeImage(ExePatcher.Build(original, options with { InsideFootShots = true }));
        var hook = on.Read(sites.Check, 5);
        Assert.Equal(0xE8, hook[0]);
        int cave = sites.Check + 5 + BitConverter.ToInt32(hook, 1);
        var expected = InsideFootShots.Cave(cave, sites);
        Assert.Equal(expected, on.Read(cave, expected.Length));
        Assert.Equal(new byte[] { 0xE9 }, expected[^5..^4]);                        // ends in a jmp to the game's check
        Assert.Equal(sites.CheckTarget, cave + expected.Length + BitConverter.ToInt32(expected, expected.Length - 4));
        Assert.Equal(new PeImage(original).Read(sites.Check, 5), new PeImage(ExePatcher.Build(original, options)).Read(sites.Check, 5));
    }

    [Fact]
    public void Passes_by_the_stats_and_the_lofted_through_ball_hook_the_ground_pass_code()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).PassStats);
        var sites = ExeLocator.LocatePassStats(original)!;
        // the two calls of the signed draw that adds a ground pass's direction error, the through ball's point, the final speed and height,
        // the meeting point after the kick, the ball pointer and the stats records
        Assert.Equal(0x5A4C3F, sites.DirectionMain);
        Assert.Equal(0x5A2FD7, sites.DirectionVariant);
        Assert.Equal(0x483F90, sites.Random);
        Assert.Equal(0x4D0B2D, sites.Point);
        Assert.Equal(0x5A5D3C, sites.Speed);
        Assert.Equal(0x4CBCF0, sites.SpeedCall);
        Assert.Equal(0x5A64DA, sites.Spin);
        Assert.Equal(0xBCCE94, sites.Ball);
        Assert.Equal(0x3BCF5A8, sites.Stats);

        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var with = new PeImage(ExePatcher.Build(original, options with { PassAccuracy = true, LoftedThrough = true }));

        // the caves validated in game on 2026-11-25 (research/patches.json: pass-dir-stat4, lofted-through-speed3, lofted-through-backspin),
        // but for their last jump, which depends on where the cave is
        static byte[] Hex(string text) => Convert.FromHexString(text.Replace(" ", ""));
        void Cave(int target, string validated, int back)
        {
            var expected = Hex(validated);
            var cave = with.Bytes.AsSpan(with.Offset(target), expected.Length + 5).ToArray();
            Assert.Equal(expected, cave[..expected.Length]);
            Assert.Equal(0xE9, cave[expected.Length]);
            Assert.Equal(back, with.Rel32Target(target + expected.Length));
        }

        int direction = with.Rel32Target(sites.DirectionMain);
        Assert.Equal(0xE8, with.Bytes[with.Offset(sites.DirectionMain)]);
        Assert.Equal(direction, with.Rel32Target(sites.DirectionVariant));
        Cave(direction, "0F B6 46 12 0F B6 4E 11 C1 E0 05 01 C8 69 C0 48 03 00 00 8A 4E 4C 80 E1 FB 80 F9 03 75 03 83 C0 02 0F B6 88 B4 F5 BC 03 " +
            "83 E1 7F B8 63 00 00 00 29 C8 79 02 31 C0 83 F8 2D 7E 05 B8 2D 00 00 00 89 C1 0F AF C0 0F AF C1 0F AF 44 24 04 B9 CB 1A 00 00 99 F7 F9 " +
            "3D 00 18 00 00 7E 05 B8 00 18 00 00 89 44 24 04", sites.Random);

        Assert.Equal(0xE9, with.Bytes[with.Offset(sites.Speed)]);
        Assert.Equal(0x90, with.Bytes[with.Offset(sites.Speed + 5)]);
        int speed = with.Rel32Target(sites.Speed);
        var speedCave = Hex("80 7E 4C 03 74 0A 80 7E 4C 07 0F 85 81 00 00 00 69 FF 5A 00 00 00 C1 FF 07 69 ED 93 00 00 00 C1 FD 07 50 51 52 " +
            "0F B6 46 12 0F B6 4E 11 C1 E0 05 01 C8 69 C0 48 03 00 00 0F B6 88 B6 F5 BC 03 83 E1 7F B8 63 00 00 00 29 C8 79 02 31 C0 83 F8 2D 7E 05 " +
            "B8 2D 00 00 00 0F AF C0 6B C0 3C B9 69 01 00 00 99 F7 F9 3D FA 00 00 00 7E 05 B8 FA 00 00 00 50");
        Assert.Equal(speedCave, with.Bytes.AsSpan(with.Offset(speed), speedCave.Length).ToArray());
        Assert.Equal(sites.Random, with.Rel32Target(speed + speedCave.Length));                 // the distance error's draw
        Assert.Equal(sites.SpeedCall, with.Rel32Target(speed + speedCave.Length + 0x20));       // the game's call, replayed
        Assert.Equal(sites.Speed + 6, with.Rel32Target(speed + speedCave.Length + 0x25));

        Assert.Equal(0x90, with.Bytes[with.Offset(sites.Spin + 8)]);
        // the backspin: 23 % by default is -29/128 (the game validated -30/128, 23.4 %)
        Cave(with.Rel32Target(sites.Spin), "6A 03 C6 05 9A 0A BE 03 00 80 7E 4C 03 74 06 80 7E 4C 07 75 15 50 51 A1 94 CE BC 00 8B 48 50 6B C9 E3 C1 F9 07 89 48 74 59 58",
            sites.Spin + 9);

        // the point: the game's bytes replayed (cmp al,3 last, for its je), the goal and touchline bounds, back to the je
        int point = with.Rel32Target(sites.Point);
        Assert.Equal(Hex("83 C4 10 3C 03 89 97 A0 00 00 00"), with.Bytes.AsSpan(with.Offset(point), 11).ToArray());
        var pointCave = with.Bytes.AsSpan(with.Offset(point), 160).ToArray();
        Assert.True(pointCave.AsSpan().IndexOf(Hex("3D 80 25 00 00")) > 0);    // |x| against 9600
        Assert.True(pointCave.AsSpan().IndexOf(Hex("3D C8 19 00 00")) > 0);    // |z| against 6600
        int end = pointCave.AsSpan().IndexOf(Hex("5A 59 58 8A 47 4C 3C 03 E9"));
        Assert.Equal(sites.Point + 14, with.Rel32Target(point + end + 8));

        // the pass gauges keep working while sprinting (R1): only shoot and circle cancel a charge
        var gauges = new PeImage(ExePatcher.Build(original, options with { PassPowerGauges = true }));
        var passbar = gauges.Named(".passbar")!;
        var code = gauges.Bytes.AsSpan(gauges.Offset(passbar.Va), passbar.VirtualSize);
        Assert.True(code.IndexOf(Hex("8B 96 B0 00 00 00 F7 C2 00 A0 00 00")) > 0);
        Assert.True(code.IndexOf(Hex("F7 C2 00 A8 00 00")) < 0);

        // the settings: another neutral accuracy changes the divisors (n = 99 - neutral: n^3 for the direction, n^2 for the distance),
        // the lofted through ball's speed, height and backspin are in 1/128
        var tuned = new PeImage(ExePatcher.Build(original, options with
        {
            PassAccuracy = true, LoftedThrough = true, PassAccuracyNeutral = 90, LoftedSpeed = 50, LoftedHeight = 150, LoftedSpin = 40,
        }));
        int tunedDirection = tuned.Rel32Target(sites.DirectionMain);
        Assert.True(tuned.Bytes.AsSpan(tuned.Offset(tunedDirection), 120).IndexOf(Hex("B9 D9 02 00 00")) > 0);      // 9^3 = 729
        var tunedSpeed = tuned.Bytes.AsSpan(tuned.Offset(tuned.Rel32Target(sites.Speed)), 160).ToArray();
        Assert.True(tunedSpeed.AsSpan().IndexOf(Hex("69 FF 40 00 00 00")) > 0);                                     // speed x 64/128
        Assert.True(tunedSpeed.AsSpan().IndexOf(Hex("69 ED C0 00 00 00")) > 0);                                     // height x 192/128
        Assert.True(tunedSpeed.AsSpan().IndexOf(Hex("B9 51 00 00 00")) > 0);                                        // 9^2 = 81
        Assert.True(tuned.Bytes.AsSpan(tuned.Offset(tuned.Rel32Target(sites.Spin)), 60).IndexOf(Hex("6B C9 CD")) > 0); // spin x -51/128
        foreach (var wrong in new[]
        {
            options with { PassAccuracy = true, PassAccuracyNeutral = PatchOptions.MinPassAccuracyNeutral - 1 },
            options with { PassAccuracy = true, PassAccuracyNeutral = PatchOptions.MaxPassAccuracyNeutral + 1 },
            options with { LoftedThrough = true, LoftedSpeed = PatchOptions.MinLoftedSpeed - 1 },
            options with { LoftedThrough = true, LoftedHeight = PatchOptions.MaxLoftedHeight + 1 },
            options with { LoftedThrough = true, LoftedSpin = PatchOptions.MaxLoftedSpin + 1 },
        })
            Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, wrong));

        // with the options that hook the same pass code nearby (the pass lead and the gauges at the point's lead reads, the cross gauge)
        var all = options with { PassAccuracy = true, LoftedThrough = true, PassPowerGauges = true, PassLead = PatchOptions.DefaultPassLead, CrossGauge = true, OffBallPace = PatchOptions.DefaultOffBallPace };
        var combined = new PeImage(ExePatcher.Build(original, all));
        Assert.Equal(0xE8, combined.Bytes[combined.Offset(sites.DirectionMain)]);
        Assert.Equal(0xE9, combined.Bytes[combined.Offset(sites.Point)]);
        Assert.Equal(0xE9, combined.Bytes[combined.Offset(sites.Speed)]);
        Assert.Equal(0xE9, combined.Bytes[combined.Offset(sites.Spin)]);
    }

    [Fact]
    public void Wider_central_players_scale_the_base_target_z_after_the_role_adjustment()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).CentralWidth);
        var sites = ExeLocator.LocateCentralWidth(original)!;
        // the calls of the role adjustment in the two base target routines (defending, attacking), the adjustment, the target's z
        Assert.Equal(0x642E67, sites.Defending);
        Assert.Equal(0x64261C, sites.Attacking);
        Assert.Equal(0x47F8D0, sites.Adjust);
        Assert.Equal(0x3BCDCC0, sites.TargetZ);

        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        static byte[] Hex(string text) => Convert.FromHexString(text.Replace(" ", ""));

        // off, or at 100 %: the game's calls
        foreach (var off in new[] { options, options with { CentralWidth = 100 } })
        {
            var plain = new PeImage(ExePatcher.Build(original, off));
            Assert.Equal(0x47F8D0, plain.Rel32Target(sites.Defending));
            Assert.Equal(0x47F8D0, plain.Rel32Target(sites.Attacking));
        }

        var with = new PeImage(ExePatcher.Build(original, options with { CentralWidth = 140 }));
        Assert.Equal(0xE8, with.Bytes[with.Offset(sites.Defending)]);
        Assert.Equal(0xE8, with.Bytes[with.Offset(sites.Attacking)]);
        int cave = with.Rel32Target(sites.Defending);
        Assert.Equal(cave, with.Rel32Target(sites.Attacking));
        var code = with.Bytes.AsSpan(with.Offset(cave), 61).ToArray();

        // the cave validated in game on 2026-11-28 (research/patches.json: central-wider-x14), but for its call, the factor's address and the factor
        // (the prototype stored 66 66 B3 3F = 1.4016, the patcher the exact 1.4f):
        // the adjustment again with its argument, then z x factor for the roles up to 7, 10 to 21 and 0x21 and over
        Assert.Equal(Hex("FF 74 24 04 E8"), code[..5]);
        Assert.Equal(sites.Adjust, with.Rel32Target(cave + 4));
        Assert.Equal(Hex("83 C4 04 8B 44 24 04 0F B6 48 10 83 F9 07 76 0D 8D 51 F6 83 FA 0B 76 05 83 F9 21 72 12 D9 05 C0 DC BC 03 D8 0D"), code[9..46]);
        Assert.Equal(cave + 57, BitConverter.ToInt32(code, 46));                      // the factor, right after the ret
        Assert.Equal(Hex("D9 1D C0 DC BC 03 C3 33 33 B3 3F"), code[50..]);            // 140 % = 1.4f

        // the setting is the float's value
        foreach (var (percent, factor) in new[] { (110, "CD CC 8C 3F"), (150, "00 00 C0 3F") })
        {
            var tuned = new PeImage(ExePatcher.Build(original, options with { CentralWidth = percent }));
            var tunedCave = tuned.Rel32Target(sites.Defending);
            Assert.Equal(Hex(factor), tuned.Bytes.AsSpan(tuned.Offset(tunedCave) + 57, 4).ToArray());
        }
        foreach (var wrong in new[] { PatchOptions.MinCentralWidth - 1, PatchOptions.MaxCentralWidth + 1 })
            Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { CentralWidth = wrong }));

        // with the options that hook nearby code
        var all = options with { CentralWidth = 140, Spread = 20, DefenceLine = 50, OffBallPace = 100, PassAccuracy = true, LoftedThrough = true };
        var combined = new PeImage(ExePatcher.Build(original, all));
        Assert.Equal(Hex("FF 74 24 04 E8"), combined.Bytes.AsSpan(combined.Offset(combined.Rel32Target(sites.Defending)), 5).ToArray());
    }

    [Fact]
    public void Tighter_defence_scales_the_fullbacks_and_the_marking_target_z()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        Assert.True(ExePatcher.Analyze(original).DefenceWidth);
        var width = ExeLocator.LocateCentralWidth(original)!;
        var sites = ExeLocator.LocateDefenceWidth(original)!;
        // the call in the marking mode that copies the opponent's z, and its target (a protected jump)
        Assert.Equal(0x60D005, sites.MarkingCall);
        Assert.Equal(0x60A7C0, sites.MarkingTarget);

        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        static byte[] Hex(string text) => Convert.FromHexString(text.Replace(" ", ""));

        // off, or at 100 %: the game's calls
        foreach (var off in new[] { options, options with { FullbackWidth = 100, MarkingWidth = 100 } })
        {
            var plain = new PeImage(ExePatcher.Build(original, off));
            Assert.Equal(0x47F8D0, plain.Rel32Target(width.Defending));
            Assert.Equal(0x60A7C0, plain.Rel32Target(sites.MarkingCall));
        }

        // the caves validated in game on 2026-11-29 (research/patches.json: defence-narrow), but for their calls, the factor's address and the factor
        var with = new PeImage(ExePatcher.Build(original, options with { FullbackWidth = 85, MarkingWidth = 70 }));
        int fullback = with.Rel32Target(width.Defending);
        Assert.Equal(0x47F8D0, with.Rel32Target(fullback + 4));                           // no wider central players: the role adjustment
        var code = with.Bytes.AsSpan(with.Offset(fullback), 52).ToArray();
        Assert.Equal(Hex("FF 74 24 04 E8"), code[..5]);
        Assert.Equal(Hex("83 C4 04 8B 44 24 04 0F B6 48 10 83 E9 08 83 F9 01 77 12 D9 05 C0 DC BC 03 D8 0D"), code[9..36]);
        Assert.Equal(fullback + 48, BitConverter.ToInt32(code, 36));                      // the factor, after the ret and one byte of padding
        Assert.Equal(Hex("D9 1D C0 DC BC 03 C3 CC 9A 99 59 3F"), code[40..]);             // 85 % = 0.85f

        int marking = with.Rel32Target(sites.MarkingCall);
        var mcode = with.Bytes.AsSpan(with.Offset(marking), 56).ToArray();
        Assert.Equal(Hex("FF 74 24 08 FF 74 24 08 E8"), mcode[..9]);
        Assert.Equal(0x60A7C0, with.Rel32Target(marking + 8));
        Assert.Equal(Hex("83 C4 08 8B 44 24 04 0F B6 48 10 83 F9 07 77 12 D9 05 C0 DC BC 03 D8 0D"), mcode[13..37]);
        Assert.Equal(marking + 52, BitConverter.ToInt32(mcode, 37));
        Assert.Equal(Hex("D9 1D C0 DC BC 03 C3 CC CC CC CC 33 33 33 3F"), mcode[41..]);   // 70 % = 0.7f

        // chained after the wider central players' cave
        var both = new PeImage(ExePatcher.Build(original, options with { CentralWidth = 140, FullbackWidth = 85 }));
        int outer = both.Rel32Target(width.Defending);
        int inner = both.Rel32Target(outer + 4);
        Assert.Equal(width.Adjust, both.Rel32Target(inner + 4));
        Assert.Equal(0xE8, both.Bytes[both.Offset(width.Attacking)]);
        Assert.NotEqual(outer, both.Rel32Target(width.Attacking));                       // the attacking call keeps the central width's cave only

        // one of the two alone
        Assert.Equal(0x60A7C0, new PeImage(ExePatcher.Build(original, options with { FullbackWidth = 85 })).Rel32Target(sites.MarkingCall));
        Assert.Equal(0x47F8D0, new PeImage(ExePatcher.Build(original, options with { MarkingWidth = 70 })).Rel32Target(width.Defending));

        foreach (var wrong in new[] { PatchOptions.MinFullbackWidth - 1, 0 })
            Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { FullbackWidth = wrong }));
        foreach (var wrong in new[] { PatchOptions.MinMarkingWidth - 1, 0 })
            Assert.Throws<ArgumentOutOfRangeException>(() => ExePatcher.Build(original, options with { MarkingWidth = wrong }));
    }

    /// <summary>
    /// The options on the width of the placement (players spread wider, the central players, the fullbacks, the marking) all act on the same
    /// target z: whatever the combination, each hook is where its own option puts it, and a site no option takes stays the game's.
    /// </summary>
    [Fact]
    public void Every_combination_of_the_placement_width_options_builds_with_its_own_hooks()
    {
        var original = Load("PES6.orig.exe");
        if (original == null) return;

        var width = ExeLocator.LocateCentralWidth(original)!;
        var marking = ExeLocator.LocateDefenceWidth(original)!;
        var options = new PatchOptions(398, FreeDirection: true, CloseDribble: true, SkipIntro: true);
        var game = new PeImage(ExePatcher.Build(original, options));
        byte[] Setter(PeImage image) => image.Bytes.AsSpan(image.Offset(0x4C9DC0), 5).ToArray();

        var count = 0;
        for (var mask = 0; mask < 16; mask++)
        {
            bool spread = (mask & 1) != 0, central = (mask & 2) != 0, fullback = (mask & 4) != 0, mark = (mask & 8) != 0;
            var built = new PeImage(ExePatcher.Build(original, options with
            {
                Spread = spread ? 20 : 0,
                CentralWidth = central ? PatchOptions.DefaultCentralWidth : 100,
                FullbackWidth = fullback ? PatchOptions.DefaultFullbackWidth : 100,
                MarkingWidth = mark ? PatchOptions.DefaultMarkingWidth : 100,
            }));
            var name = $"spread {spread}, central {central}, fullbacks {fullback}, marking {mark}";

            // the attacking call: the central players' cave, or the game's role adjustment
            if (central) Assert.NotEqual(width.Adjust, built.Rel32Target(width.Attacking));
            else Assert.Equal(width.Adjust, built.Rel32Target(width.Attacking));

            // the defending call: the fullbacks' cave (which calls the central players' cave or the adjustment), or the central cave, or the game's
            int defending = built.Rel32Target(width.Defending);
            if (fullback)
            {
                Assert.NotEqual(width.Adjust, defending);
                var inner = built.Rel32Target(defending + 4);
                Assert.Equal(central ? built.Rel32Target(width.Attacking) : width.Adjust, inner);
            }
            else if (central) Assert.Equal(built.Rel32Target(width.Attacking), defending);
            else Assert.Equal(width.Adjust, defending);

            // the marking call: its cave (which calls the game's protected jump), or the game's call
            if (mark)
            {
                int cave = built.Rel32Target(marking.MarkingCall);
                Assert.NotEqual(marking.MarkingTarget, cave);
                Assert.Equal(marking.MarkingTarget, built.Rel32Target(cave + 8));
            }
            else Assert.Equal(marking.MarkingTarget, built.Rel32Target(marking.MarkingCall));

            // the target setter: hooked by the spread alone
            if (spread) Assert.Equal(0xE9, built.Bytes[built.Offset(0x4C9DC0)]);
            else Assert.True(Setter(game).SequenceEqual(Setter(built)), $"setter, {name}");
            count++;
        }
        Assert.Equal(16, count);
    }
}

public class EveryPresetBuildsTests(ITestOutputHelper output)
{
    /// <summary>
    /// Each preset with every test key on (F1 to F12) builds on the reference exe: the super shot and the defensive line
    /// came from two branches, and together with the other fixes they share the caves, the .rdata state and the key texts.
    /// </summary>
    [Fact]
    public void Each_preset_with_every_test_key_builds_on_the_reference_exe()
    {
        var path = FindReference();
        if (path == null) { output.WriteLine("Fichier de référence absent, test ignoré : PES6.orig.exe"); return; }
        var original = File.ReadAllBytes(path);
        foreach (var preset in GameplayPresets.All)
        {
            var s = GameplayPresets.Apply(new InstallSettings(2560, 1440, false, true, 1.0), preset);
            var options = new PatchOptions(s.Half, s.FreeDirection, true, s.CloseDribble, true, s.FreeKick, s.FreeKickWeight, true, s.ShotPower, true,
                s.ShotAccuracy, true, s.Spread, true, s.SpeedGap, true, s.SprintTurn, true, s.Tackle, true, s.LobPower, s.LoftedAim,
                s.PassLead, true, s.StickDeadZone, s.CarrierTurn, s.CloseDribbleStrength, true, s.AccelerationGap, s.Headers, true, s.DefenceLine,
                s.SuperShot, true, s.SuperShotSpeed, s.SuperShotWeight, s.SuperShotStar, s.OffBallPace, HeaderRise: s.HeaderRise);
            var built = ExePatcher.Build(original, options);
            Assert.True(ExePatcher.Analyze(built).AlreadyPatched, preset.ToString());

            // the off-ball pace caves share the exe with every other fix: both are still whole, jumped to from their entries
            var image = new PeImage(built);
            var sites = ExeLocator.LocateOffBallPace(original)!;
            var animation = CodeCaves.OffBallPaceAnimation(image.Rel32Target(sites.Animation), sites, s.OffBallPace);
            var mover = CodeCaves.OffBallPaceMover(image.Rel32Target(sites.Mover), sites, s.OffBallPace);
            Assert.Equal(animation.CaveBytes, built.AsSpan(image.Offset(animation.Cave), animation.CaveBytes.Length).ToArray());
            Assert.Equal(mover.CaveBytes, built.AsSpan(image.Offset(mover.Cave), mover.CaveBytes.Length).ToArray());
            Assert.Equal(animation.EntryBytes, built.AsSpan(image.Offset(sites.Animation), 5).ToArray());
            Assert.Equal(mover.EntryBytes, built.AsSpan(image.Offset(sites.Mover), 6).ToArray());
            var trot = CodeCaves.OffBallPaceTrot(image.Rel32Target(sites.AnimStart), sites, s.OffBallPace);
            Assert.Equal(trot.CaveBytes, built.AsSpan(image.Offset(trot.Cave), trot.CaveBytes.Length).ToArray());
            Assert.Equal(trot.EntryBytes, built.AsSpan(image.Offset(sites.AnimStart), 5).ToArray());
        }
    }

    private static string? FindReference()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "research", "reference", "PES6.orig.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

}
