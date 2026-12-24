using PES6Patcher.Core.Config;
using PES6Patcher.Core.Patching;

namespace PES6Patcher.Core;

/// <summary>What to install.</summary>
/// <param name="Width">Display resolution width (physical pixels).</param>
/// <param name="Height">Display resolution height.</param>
/// <param name="BorderlessWindow">Borderless window covering the screen (needed above 1920 x 1080).</param>
/// <param name="FreeDirection">Analog stick precise direction.</param>
/// <param name="Speed">Game speed factor (1.0 = original).</param>
/// <param name="Display">Widescreen fix and display files (kload.cfg, lodmixer.dat, settings.dat); off = left untouched.</param>
/// <param name="Gameplay">Free direction, close dribbling and game speed (speeder.cfg); off = none is changed.</param>
/// <param name="CloseDribble">Shorter dribble touches.</param>
/// <param name="SkipIntro">Skip the opening movie and the logos.</param>
/// <param name="FreeKick">Heavier ball after a free kick shot.</param>
/// <param name="FreeKickWeight">Weight added to that ball, in % of the game's ball weight.</param>
/// <param name="FreeKickDebug">Test key: F2 in a match changes the free kick weight.</param>
/// <param name="ShotPower">Power of the human players' shots, in % of the game's (100 = unchanged).</param>
/// <param name="ShotPowerDebug">Test key: F3 in a match changes the shot power.</param>
/// <param name="ShotAccuracy">Aim error of the human players' shots kept, in % of the game's (100 = unchanged).</param>
/// <param name="ShotAccuracyDebug">Test key: F4 in a match changes the aim error kept.</param>
/// <param name="LobPower">With the shot accuracy, the speed of a lob in % of the game's (its height is lowered to 75 %).</param>
/// <param name="LoftedAim">Lofted passes: the press sets the distance, the stick the direction.</param>
/// <param name="PassLead">How far ahead of the receiver a pass is aimed, in % of the game's (100 = unchanged).</param>
/// <param name="PassLeadDebug">Test key: F9 in a match changes the pass lead.</param>
/// <param name="CarrierTurn">Running with the ball, the most the player turns per frame, in degrees (0 = unchanged).</param>
/// <param name="StickDeadZone">Analog stick dead zone of each axis, in % (29 = the game's, unchanged).</param>
/// <param name="Spread">Players spread across the pitch, in % away from their team's centre (0 = unchanged).</param>
/// <param name="SpreadDebug">Test key: F5 in a match changes the spread.</param>
/// <param name="SpeedGap">Top speed gap between players, in % of the game's (100 = unchanged).</param>
/// <param name="SpeedGapDebug">Test key: F6 in a match changes the speed gap.</param>
/// <param name="SprintTurn">Most the ball may turn per sprint touch for a star dribbler, in degrees (0 = unchanged).</param>
/// <param name="SprintTurnDebug">Test key: F7 in a match changes the sprint turn maximum.</param>
/// <param name="Tackle">Loose ball reach, in % of the game's (100 = unchanged).</param>
/// <param name="TackleAi">With <paramref name="Tackle"/>, the loose ball reach of the AI's teams, in % of the game's (100 = the game's).</param>
/// <param name="RefereeLadder">Referees ranked from soft to strict: the whistle and the card lines of the ten menu referees (Mario to Kazuki) are rewritten, yellow card from a foul total of 54 down to 35, straight red from a foul score of 110 down to 71.</param>
/// <param name="RefereeBoxCut">A light foul in the fouler's own box no longer goes through the game's dice: it loses a fixed cut set by the referee (9 for Mario down to 0 for Kazuki).</param>
/// <param name="PenaltyYellow">A foul that stands in the fouler's own box is always given and gets at least a yellow card; a booked player is sent off.</param>
/// <param name="GroundPassCurve">R2 held with the pass button (cross or triangle) bends a ground pass; the human's ground passes without R2 go straight.</param>
/// <param name="StrongerCurve">Stronger curl on the shots (not the passes): a curled ball (brushed free kick, wrapped shot) keeps more of its curve on the ground.</param>
/// <param name="FiveSubstitutions">Five substitutions instead of three in a competition match (an exhibition match keeps its menu setting).</param>
/// <param name="FastTiring">Fast players tire faster: an energy loss grows by <paramref name="FastTiringPercent"/> % per point of top speed over 75.</param>
/// <param name="FastTiringPercent">The share added to an energy loss per point of top speed over 75, in %.</param>
/// <param name="GroundPassCurveAuto">With GroundPassCurve: every human ground pass curves, R2 held or not.</param>
/// <param name="GroundPassCurveComputer">With GroundPassCurve: the computer's ground passes curve too.</param>
/// <param name="GroundPassLift">Ground passes leave the ground a little (a higher kick, a little slower).</param>
/// <param name="CounterRuns">Team-mates get free of their marker: the run around the marker is granted far more often.</param>
/// <param name="InsideFootShots">Low shots with the outside of the foot are played with the inside of the foot when it reaches the ball.</param>
/// <param name="BoxRush">Box rush on wing attacks: the forwards and the attacking and wide midfielders of the team with the ball on a wing of the final third go to the posts.</param>
/// <param name="StrideTurns">Sharper turns with the ball: the carrier turns 70 to 112 degrees as quickly as the smaller turns.</param>
/// <param name="StickSkills">With BallPush: step-overs (from the front of the player to a side) and roulettes (a full turn) on the right stick; a flick to the front pushes the ball on release.</param>
/// <param name="BodyBalance">Wider Body Balance gaps: the game's balance checks get clamp(3 x balance - 175, 0, 100) instead of 2 x (balance - 50).</param>
/// <param name="CounterLongBall">Counter-attack long ball: a computer team with the Counter attack strategy on plays its passes from its own half to a team-mate ahead and more than 25 m away as lofted passes (#115).</param>
/// <param name="BallHit">Ball in the face or in the groin: a player hit by a powerful ball falls; in the groin he stays on the ground, lightly injured, for about 8 s while play goes on.</param>
/// <param name="BallHitTorso">Ball hit: the chance, in %, that a powerful ball on the chest or a shoulder makes the player fall; on the chest, with Breath, it also takes his breath.</param>
/// <param name="Handball">Handball: an elbow or wrist touch of the ball is a foul anywhere (the keeper only outside his box), a penalty in the player's own box, with no direct card.</param>
/// <param name="KeeperExit">Keeper: comes out later, by <paramref name="KeeperExitFrames"/> frames of estimated reach time.</param>
/// <param name="KeeperExitFrames">Frames taken off the keeper's estimated time to reach the ball.</param>
/// <param name="PressingStrategy">Pressing strategy: a team with the Pressing strategy on presses the ball carrier with more players.</param>
/// <param name="HandballLenient">With Handball: no handball on a deflection or a ball from point-blank range (touched or kicked less than HandballLenientMs of game time before).</param>
/// <param name="HandballLenientMs">Lenient handball: that game time, in milliseconds; more is a more lenient referee.</param>
/// <param name="Breath">Breath: a player who empties his sprint gauge cannot sprint until it is back to BreathResume %; a bar under each energy bar shows it.</param>
/// <param name="BreathDrain">Breath: how fast the sprint gauge drains, in % of the game's.</param>
/// <param name="BreathResume">Breath: the gauge level, in %, at which an out-of-breath player can sprint again.</param>
/// <param name="Cramps">Cramps, with the breath: a tired player who empties his sprint gauge while running may get a cramp: slowed, then he falls and plays on slowed.</param>
/// <param name="CrampChance">Cramps: the chance, in %, that an emptied gauge gives a cramp.</param>
/// <param name="CrampEnergy">Cramps: the energy, in %, under which a player may get a cramp.</param>
/// <param name="CrampWarning">Cramps: the seconds a cramped player runs slowed before he falls.</param>
/// <param name="HeaderRise">Gentler headers: a header at goal rises at most this many cm above the contact (0 = off).</param>
/// <param name="HeaderRiseTeams">Gentler headers: 0 = every player, 1 = the humans only, 2 = the computer only.</param>
/// <param name="PressSpeed">Pressing speed: a human player who presses with the pressing button alone runs at most at <paramref name="PressSpeedPercent"/> of the sprint speed.</param>
/// <param name="PressSpeedPercent">Pressing speed: the top speed, in % of the sprint (<see cref="PatchOptions.MinPressSpeed"/> to <see cref="PatchOptions.MaxPressSpeed"/>).</param>
/// <param name="CornerBox">Corners: on a corner the tallest players of the defending team who are outside the box are put in it, until <paramref name="CornerBoxPlayers"/> outfield players are there (one more for a team that leads in the last minutes). The game itself puts 5 to 7 there.</param>
/// <param name="CornerBoxPlayers">The outfield players of the defending team wanted in the box on a corner, 5 to 10.</param>
/// <param name="CornerKeeper">Corners: the keeper of the team that attacks the corner goes up in front of the opponents' goal as a forward, and back when the action is over, when his team is behind from the 85th minute (the 115th in extra time).</param>
/// <param name="HeaderPass">Lower header passes: the height of a header pass is scaled to <paramref name="HeaderPassPercent"/> of the game's.</param>
/// <param name="HeaderPassPercent">Lower header passes: the height, in % of the game's (<see cref="PatchOptions.MinHeaderPass"/> to <see cref="PatchOptions.MaxHeaderPass"/>).</param>
/// <param name="Vibration">Controller vibration: the pad shakes for 250 ms when the ball hits a post or the crossbar (XInput).</param>
/// <param name="PassAimLock">Pass direction lock: the stick no longer changes a ground pass a short while after the pass button is released.</param>
/// <param name="PassAimDelay">Pass direction lock: that while, in milliseconds (<see cref="PatchOptions.MinPassAimDelay"/> to <see cref="PatchOptions.MaxPassAimDelay"/>).</param>
/// <param name="CloseDribbleMessage">With close dribbling: show the "CLOSE DRIBBLING: ON/OFF (F1)" message at kick-off and after an F1 switch. Off: no message, F1 still switches.</param>
/// <param name="StrongerCurvePercent">With StrongerCurve, the curve lost at each frame of ground contact, in % of the game's (19: it bends about 2.5 times more).</param>
/// <param name="FreeKickPower">Free kick power: a free kick leaves at max(100, shot power + 22) % of the game's speed (120 % at 98).</param>
/// <param name="AiDribble">AI dribbling in 360 degrees: the computer's dribble touches leave the game's 8 directions.</param>
/// <param name="StrideWindow">Quicker strides with the ball: the stick is read again sooner after a touch (the ball carrier touches the ball and changes direction more often).</param>
/// <param name="TackleDebug">Test key: F8 in a match changes the challenge reach.</param>
/// <param name="CloseDribbleStrength">With close dribbling, how much the touches are shortened, in % of the first version's reduction.</param>
/// <param name="CloseDribbleStrengthDebug">Test key: F10 in a match changes the close dribbling strength.</param>
/// <param name="CloseDribbleStrength">With close dribbling, how much the touches are shortened, in % of the first version's reduction.</param>
/// <param name="CloseDribbleStrengthDebug">Test key: F10 in a match changes the close dribbling strength.</param>
/// <param name="AccelerationGap">Acceleration gap between players: the acceleration stat weighs twice as much.</param>
/// <param name="Headers">Ignored since the gentler headers became <paramref name="HeaderRise"/> (#138); kept in its place (the parameters are positional).</param>
/// <param name="HeadersDebug">Ignored (it was the F11 test key of the old gentler headers).</param>
/// <param name="DefenceLine">Higher defensive line: share of the game's fixed drop taken off, in % (0 = unchanged).</param>
/// <param name="ForwardRuns">The forwards can be picked as the runner of the run beyond the last line (the game only picked defenders and midfielders): more runs into the box.</param>
/// <param name="ShotGaugeSpeed">Speed at which the shot gauge fills, in % of the game's (100 = unchanged).</param>
/// <param name="ManualShots">Manual shots: a human's shot goes where the left stick points, the stick's angle from the goal axis times this gain in % (0 = off).</param>
/// <param name="BallPush">R1 pressed three times, or the right stick pushed to the edge while a human player runs, sends his next touch further ahead (right stick: toward the stick, 20 degrees at most from his running direction).</param>
/// <param name="CrossGauge">The cross (circle from a wing) is held while the circle stays down and its power follows how long it was held; it starts when the circle is let go, or at once when the gauge is full. The left stick aims it; with no direction held it goes where the player faces.</param>
/// <param name="CrossGaugeMs">Time the circle must be held to fill the cross gauge, in milliseconds.</param>
/// <param name="PassAccuracy">The direction error of a ground pass follows the passer's pass accuracy (short pass; long pass for L1 + triangle), and L1 + triangle misses its distance by the long pass accuracy.</param>
/// <param name="LoftedThrough">L1 + triangle stays in play and before the goal area, leaves slower and a little higher, with a little more backspin.</param>
/// <param name="PassAccuracyNeutral">The accuracy at which a pass misses as in the game.</param>
/// <param name="LoftedSpeed">L1 + triangle's speed, in % of the game's.</param>
/// <param name="LoftedHeight">L1 + triangle's height, in % of the game's.</param>
/// <param name="LoftedSpin">L1 + triangle's backspin, in % of the ball's speed.</param>
/// <param name="OffBallPace">Off-ball pace: a player placing himself runs at most at 1.4 m/s plus this share of the distance to his place, in % (0 = unchanged).</param>
/// <param name="SuperShot">Height of a human team's shot taken with L1 and R1 held (the super shot: a shot, not a lob), in the kick function's units (the game's shots: 13 to 35; 0 = off).</param>
/// <param name="SuperShotDebug">Test key: F12 in game changes <paramref name="SuperShot"/> by 2 and shows it (through Kitserver).</param>
/// <param name="SuperShotSpeed">Speed of a super shot, in the kick function's units (the game's shots peak around 30 700).</param>
/// <param name="SuperShotWeight">Extra ball weight while a star's super shot flies, in % of the game's (0 = none).</param>
/// <param name="SuperShotStar">Shot technique stat from which a shooter gets that dipping ball.</param>
/// <param name="PhysicsMod">Load PityCharly's physics mod DLL (kload.cfg); null = leave as it is.</param>
public sealed record InstallSettings(
    int Width,
    int Height,
    bool BorderlessWindow,
    bool FreeDirection,
    double Speed,
    bool Display = true,
    bool Gameplay = true,
    bool CloseDribble = false,
    bool SkipIntro = false,
    bool? PhysicsMod = null,
    bool FreeKick = false,
    int FreeKickWeight = PatchOptions.DefaultFreeKickWeight,
    bool FreeKickDebug = false,
    int ShotPower = 100,
    bool ShotPowerDebug = false,
    int ShotAccuracy = 100,
    bool ShotAccuracyDebug = false,
    int Spread = 0,
    bool SpreadDebug = false,
    int SpeedGap = 100,
    bool SpeedGapDebug = false,
    int SprintTurn = 0,
    bool SprintTurnDebug = false,
    int Tackle = 100,
    bool TackleDebug = false,
    int LobPower = 100,
    bool LoftedAim = false,
    int PassLead = 100,
    bool PassLeadDebug = false,
    int StickDeadZone = PatchOptions.GameStickDeadZone,
    int CarrierTurn = 0,
    int CloseDribbleStrength = PatchOptions.DefaultCloseDribbleStrength,
    bool CloseDribbleStrengthDebug = false,
    bool AccelerationGap = false,
    int Headers = 100,
    bool HeadersDebug = false,
    int DefenceLine = 0,
    int OffBallPace = 0,
    int SuperShot = 0,
    bool SuperShotDebug = false,
    int SuperShotSpeed = PatchOptions.DefaultSuperShotSpeed,
    int SuperShotWeight = PatchOptions.DefaultSuperShotWeight,
    int SuperShotStar = PatchOptions.DefaultSuperShotStar,
    bool PassPowerGauges = false,
    int ShortPassFrames = 25,
    int ThroughPassFrames = 25,
    int LoftedThroughFrames = 25,
    bool ForwardRuns = false,
    int ShotGaugeSpeed = 100,
    bool BallPush = false,
    bool CrossGauge = false,
    int CrossGaugeMs = PatchOptions.DefaultCrossGaugeMs,
    bool PassAccuracy = false,
    bool LoftedThrough = false,
    int PassAccuracyNeutral = PatchOptions.DefaultPassAccuracyNeutral,
    int LoftedSpeed = PatchOptions.DefaultLoftedSpeed,
    int LoftedHeight = PatchOptions.DefaultLoftedHeight,
    int LoftedSpin = PatchOptions.DefaultLoftedSpin,
    int ManualShots = 0,
    int TackleAi = 100,
    bool StrideWindow = false,
    bool StrongerCurve = false,
    bool FreeKickPower = false,
    bool AiDribble = false,
    bool RefereeLadder = false,
    bool RefereeBoxCut = false,
    bool PenaltyYellow = false,
    bool GroundPassCurve = false,
    int StrongerCurvePercent = PatchOptions.DefaultStrongerCurve,
    bool FiveSubstitutions = false,
    bool FastTiring = false,
    int FastTiringPercent = PatchOptions.DefaultFastTiring,
    bool GroundPassCurveAuto = false,
    bool GroundPassCurveComputer = false,
    bool GroundPassLift = false,
    bool BoxRush = false,
    bool StrideTurns = false,
    bool StickSkills = false,
    bool BodyBalance = false,
    bool CloseDribbleMessage = true,
    bool CounterLongBall = false,
    bool BallHit = false,
    int BallHitTorso = PatchOptions.DefaultBallHitTorso,
    bool Handball = false,
    bool PressingStrategy = false,
    bool KeeperExit = false,
    int KeeperExitFrames = PatchOptions.DefaultKeeperExit,
    bool HandballLenient = false,
    int HandballLenientMs = PatchOptions.DefaultHandballLenientMs,
    bool Breath = false,
    int BreathDrain = PatchOptions.DefaultBreathDrain,
    int BreathResume = PatchOptions.DefaultBreathResume,
    bool Cramps = false,
    int CrampChance = PatchOptions.DefaultCrampChance,
    int CrampEnergy = PatchOptions.DefaultCrampEnergy,
    int CrampWarning = PatchOptions.DefaultCrampWarning,
    int HeaderRise = 0,
    int HeaderRiseTeams = 0,
    bool PressSpeed = false,
    int PressSpeedPercent = PatchOptions.DefaultPressSpeed,
    bool CornerBox = false,
    int CornerBoxPlayers = PatchOptions.DefaultCornerBoxPlayers,
    bool CornerKeeper = false,
    bool HeaderPass = false,
    int HeaderPassPercent = PatchOptions.DefaultHeaderPass,
    bool Vibration = false,
    bool PassAimLock = false,
    int PassAimDelay = PatchOptions.DefaultPassAimDelay,
    bool CounterRuns = false,
    bool InsideFootShots = false
)
{
    /// <summary>Half-width of the 2D layer: the original 448-unit height times the aspect ratio, halved.</summary>
    public int Half => (int)Math.Round(224.0 * Width / Height);
    public float Aspect => (float)Width / Height;
}

public static class Installer
{
    public static void Apply(GameInstall game, InstallSettings settings, Action<string> log)
    {
        if (GameInstall.IsGameRunning())
            throw new InvalidOperationException(Loc.T("Error.GameRunning"));
        if (!game.HasKitserver)
            throw new InvalidOperationException(Loc.T("Error.NoKitserver"));

        if (!settings.Display && !settings.Gameplay && !settings.SkipIntro)
            throw new InvalidOperationException(Loc.T("Error.NothingSelected"));

        // Prepare every file first: nothing is touched if one of them cannot be handled.
        byte[] original = game.ReadOriginalExe();
        var report = ExePatcher.Analyze(original);
        if (!report.Validated)
            log(Loc.T("Log.Untested", report.Sha256));
        bool freeDirection = settings.Gameplay && settings.FreeDirection;
        bool closeDribble = settings.Gameplay && settings.CloseDribble;
        bool freeKick = settings.Gameplay && settings.FreeKick;
        int shotPower = settings.Gameplay ? settings.ShotPower : 100,
            shotAccuracy = settings.Gameplay ? settings.ShotAccuracy : 100;
        int spread = settings.Gameplay ? settings.Spread : 0,
            speedGap = settings.Gameplay ? settings.SpeedGap : 100,
            sprintTurn = settings.Gameplay ? settings.SprintTurn : 0,
            tackle = settings.Gameplay ? settings.Tackle : 100,
            passLead = settings.Gameplay ? settings.PassLead : 100,
            stickDeadZone = settings.Gameplay
                ? settings.StickDeadZone
                : PatchOptions.GameStickDeadZone,
            carrierTurn = settings.Gameplay ? settings.CarrierTurn : 0,
            defenceLine = settings.Gameplay ? settings.DefenceLine : 0,
            offBallPace = settings.Gameplay ? settings.OffBallPace : 0,
            superShot = settings.Gameplay ? settings.SuperShot : 0;
        bool accelerationGap = settings.Gameplay && settings.AccelerationGap;
        bool passPowerGauges = settings.Gameplay && settings.PassPowerGauges;
        bool forwardRuns = settings.Gameplay && settings.ForwardRuns;
        int shotGauge = settings.Gameplay ? settings.ShotGaugeSpeed : 100;
        bool ballPush = settings.Gameplay && settings.BallPush;
        int manualShots = settings.Gameplay ? settings.ManualShots : 0;
        int tackleAi = tackle != 100 ? settings.TackleAi : 100;
        bool strideWindow = settings.Gameplay && settings.StrideWindow;
        bool strongerCurve = settings.Gameplay && settings.StrongerCurve;
        bool freeKickPower = settings.Gameplay && settings.FreeKickPower;
        bool aiDribble = settings.Gameplay && settings.AiDribble;
        bool refereeLadder = settings.Gameplay && settings.RefereeLadder;
        bool refereeBoxCut = settings.Gameplay && settings.RefereeBoxCut;
        bool penaltyYellow = settings.Gameplay && settings.PenaltyYellow;
        bool groundPassCurve = settings.Gameplay && settings.GroundPassCurve;
        bool fiveSubstitutions = settings.Gameplay && settings.FiveSubstitutions;
        bool fastTiring = settings.Gameplay && settings.FastTiring;
        bool groundPassLift = settings.Gameplay && settings.GroundPassLift;
        bool boxRush = settings.Gameplay && settings.BoxRush;
        bool counterRuns = settings.Gameplay && settings.CounterRuns;
        bool insideFootShots = settings.Gameplay && settings.InsideFootShots;
        bool strideTurns = settings.Gameplay && settings.StrideTurns;
        bool stickSkills = ballPush && settings.StickSkills;
        bool bodyBalance = settings.Gameplay && settings.BodyBalance;
        bool counterLongBall = settings.Gameplay && settings.CounterLongBall;
        bool ballHit = settings.Gameplay && settings.BallHit;
        bool handball = settings.Gameplay && settings.Handball;
        bool pressingStrategy = settings.Gameplay && settings.PressingStrategy;
        bool vibration = settings.Gameplay && settings.Vibration;
        int keeperExit = settings.Gameplay && settings.KeeperExit ? settings.KeeperExitFrames : 0;
        bool breath = settings.Gameplay && settings.Breath;
        bool cramps = breath && settings.Cramps;
        int headerRise = settings.Gameplay ? settings.HeaderRise : 0;
        int pressSpeed = settings.Gameplay && settings.PressSpeed ? settings.PressSpeedPercent : 0;
        bool cornerBox = settings.Gameplay && settings.CornerBox;
        bool cornerKeeper = settings.Gameplay && settings.CornerKeeper;
        int headerPass = settings.Gameplay && settings.HeaderPass ? settings.HeaderPassPercent : 0;
        int passAimDelay = settings.Gameplay && settings.PassAimLock ? settings.PassAimDelay : 0;
        bool crossGauge = settings.Gameplay && settings.CrossGauge;
        bool passAccuracy = settings.Gameplay && settings.PassAccuracy;
        bool loftedThrough = settings.Gameplay && settings.LoftedThrough;
        bool spacing = settings.Gameplay && settings.Spread > 0;   // the spread option also sets the shape factors
        int centralWidth = spacing ? PatchOptions.DefaultCentralWidth : 100;
        int fullbackWidth = spacing ? PatchOptions.DefaultFullbackWidth : 100;
        int markingWidth = spacing ? PatchOptions.DefaultMarkingWidth : 100;
        // without any exe fix, the exe goes back to the original
        byte[] patched =
            passPowerGauges
            || settings.Display
            || freeDirection
            || closeDribble
            || freeKick
            || shotPower < 100
            || shotAccuracy < 100
            || spread > 0
            || speedGap != 100
            || sprintTurn > 0
            || tackle != 100
            || (settings.Gameplay && settings.LoftedAim)
            || passLead < 100
            || headerRise != 0
            || pressSpeed != 0
            || headerPass != 0
            || passAimDelay != 0
            || superShot > 0
            || stickDeadZone != PatchOptions.GameStickDeadZone
            || carrierTurn > 0
            || accelerationGap
            || defenceLine > 0
            || offBallPace > 0
            || forwardRuns
            || shotGauge < 100
            || ballPush
            || manualShots > 0
            || crossGauge
            || passAccuracy
            || loftedThrough
            || strideWindow
            || strongerCurve
            || freeKickPower
            || aiDribble
            || refereeLadder
            || refereeBoxCut
            || penaltyYellow
            || groundPassCurve
            || fiveSubstitutions
            || fastTiring
            || groundPassLift
            || boxRush
            || counterRuns
            || insideFootShots
            || strideTurns
            || stickSkills
            || bodyBalance
            || counterLongBall
            || ballHit
            || handball
            || pressingStrategy
            || keeperExit > 0
            || breath
            || cornerBox
            || cornerKeeper
            || vibration
            || spacing
            || settings.SkipIntro
                ? ExePatcher.Build(
                    original,
                    new PatchOptions(
                        settings.Half,
                        freeDirection,
                        settings.Display,
                        closeDribble,
                        settings.SkipIntro,
                        freeKick,
                        settings.FreeKickWeight,
                        freeKick && settings.FreeKickDebug,
                        shotPower,
                        shotPower < 100 && settings.ShotPowerDebug,
                        shotAccuracy,
                        shotAccuracy < 100 && settings.ShotAccuracyDebug,
                        spread,
                        spread > 0 && settings.SpreadDebug,
                        speedGap,
                        speedGap != 100 && settings.SpeedGapDebug,
                        sprintTurn,
                        sprintTurn > 0 && settings.SprintTurnDebug,
                        tackle,
                        tackle != 100 && settings.TackleDebug,
                        shotAccuracy < 100 ? settings.LobPower : 100,
                        settings.Gameplay && settings.LoftedAim,
                        passLead,
                        passLead < 100 && settings.PassLeadDebug,
                        stickDeadZone,
                        carrierTurn,
                        settings.CloseDribbleStrength,
                        closeDribble && settings.CloseDribbleStrengthDebug,
                        accelerationGap,
                        100,
                        false,
                        defenceLine,
                        superShot,
                        superShot > 0 && settings.SuperShotDebug,
                        settings.SuperShotSpeed,
                        settings.SuperShotWeight,
                        settings.SuperShotStar,
                        offBallPace,
                        passPowerGauges,
                        settings.ShortPassFrames,
                        settings.ThroughPassFrames,
                        settings.LoftedThroughFrames,
                        forwardRuns,
                        shotGauge,
                        ballPush,
                        crossGauge,
                        settings.CrossGaugeMs,
                        passAccuracy,
                        loftedThrough,
                        settings.PassAccuracyNeutral,
                        settings.LoftedSpeed,
                        settings.LoftedHeight,
                        settings.LoftedSpin,
                        centralWidth,
                        fullbackWidth,
                        markingWidth,
                        manualShots,
                        tackleAi,
                        strideWindow,
                        strongerCurve,
                        freeKickPower,
                        aiDribble,
                        refereeLadder,
                        refereeBoxCut,
                        penaltyYellow,
                        groundPassCurve,
                        settings.StrongerCurvePercent,
                        fiveSubstitutions,
                        fastTiring,
                        settings.FastTiringPercent,
                        groundPassCurve && settings.GroundPassCurveAuto,
                        groundPassCurve && settings.GroundPassCurveComputer,
                        groundPassLift,
                        boxRush,
                        strideTurns,
                        stickSkills,
                        bodyBalance,
                        settings.CloseDribbleMessage,
                        counterLongBall,
                        ballHit,
                        settings.BallHitTorso,
                        handball,
                        pressingStrategy,
                        keeperExit,
                        handball && settings.HandballLenient,
                        settings.HandballLenientMs,
                        breath,
                        settings.BreathDrain,
                        settings.BreathResume,
                        cramps,
                        settings.CrampChance,
                        settings.CrampEnergy,
                        settings.CrampWarning,
                        headerRise,
                        settings.HeaderRiseTeams,
                        pressSpeed,
                        cornerBox,
                        settings.CornerBoxPlayers,
                        cornerKeeper,
                        headerPass,
                        vibration,
                        passAimDelay,
                        counterRuns,
                        insideFootShots
                    )
                )
                : original;
        string yesNo = Loc.T(freeDirection ? "Common.Yes" : "Common.No");
        log(
            settings.Display
                ? Loc.T("Log.ExeBuilt", settings.Half, yesNo)
                : Loc.T("Log.ExeBuiltNoDisplay", yesNo)
        );
        if (stickDeadZone != PatchOptions.GameStickDeadZone)
            log(Loc.T("Log.StickDeadZone", stickDeadZone));
        if (closeDribble)
            log(Loc.T("Log.CloseDribble", settings.CloseDribbleStrength));
        if (closeDribble && settings.CloseDribbleStrengthDebug)
            log(Loc.T("Log.CloseDribbleStrengthDebug"));
        if (freeKick)
            log(Loc.T("Log.FreeKick", settings.FreeKickWeight));
        if (freeKick && settings.FreeKickDebug)
            log(Loc.T("Log.FreeKickDebug"));
        if (shotPower < 100)
            log(Loc.T("Log.Shot", shotPower));
        if (shotPower < 100 && settings.ShotPowerDebug)
            log(Loc.T("Log.ShotPowerDebug"));
        if (shotAccuracy < 100)
            log(Loc.T("Log.ShotAccuracy", shotAccuracy));
        if (shotAccuracy < 100 && settings.ShotAccuracyDebug)
            log(Loc.T("Log.ShotAccuracyDebug"));
        if (shotAccuracy < 100)
            log(Loc.T("Log.LobPower", settings.LobPower));
        if (spread > 0)
            log(Loc.T("Log.Spread", spread));
        if (spread > 0 && settings.SpreadDebug)
            log(Loc.T("Log.SpreadDebug"));
        if (speedGap != 100)
            log(Loc.T("Log.SpeedGap", speedGap));
        if (speedGap != 100 && settings.SpeedGapDebug)
            log(Loc.T("Log.SpeedGapDebug"));
        if (sprintTurn > 0)
            log(Loc.T("Log.SprintTurn", sprintTurn));
        if (sprintTurn > 0 && settings.SprintTurnDebug)
            log(Loc.T("Log.SprintTurnDebug"));
        if (carrierTurn > 0)
            log(Loc.T("Log.CarrierTurn", carrierTurn));
        if (accelerationGap)
            log(Loc.T("Log.AccelerationGap"));
        if (offBallPace > 0)
            log(Loc.T("Log.OffBallPace", offBallPace));
        if (forwardRuns)
            log(Loc.T("Log.ForwardRuns"));
        if (crossGauge)
            log(Loc.T("Log.CrossGauge", settings.CrossGaugeMs));
        if (passAccuracy)
            log(Loc.T("Log.PassAccuracy", settings.PassAccuracyNeutral));
        if (loftedThrough)
            log(Loc.T("Log.LoftedThrough", settings.LoftedSpeed, settings.LoftedHeight, settings.LoftedSpin));
        if (ballPush)
            log(Loc.T("Log.BallPush"));
        if (manualShots > 0)
            log(Loc.T("Log.ManualShots", manualShots));
        if (spacing)
            log(Loc.T("Log.Spacing", centralWidth, fullbackWidth, markingWidth));
        if (shotGauge < 100)
            log(Loc.T("Log.ShotGauge", shotGauge));
        if (defenceLine > 0)
            log(Loc.T("Log.DefenceLine", defenceLine));
        if (tackle != 100)
            log(Loc.T("Log.Tackle", tackle));
        if (tackleAi != 100)
            log(Loc.T("Log.TackleAi", tackleAi));
        if (strideWindow)
            log(Loc.T("Log.StrideWindow"));
        if (strongerCurve)
            log(Loc.T("Log.StrongerCurve", settings.StrongerCurvePercent));
        if (freeKickPower)
            log(Loc.T("Log.FreeKickPower"));
        if (aiDribble)
            log(Loc.T("Log.AiDribble"));
        if (refereeLadder)
            log(Loc.T("Log.RefereeLadder"));
        if (refereeBoxCut)
            log(Loc.T("Log.RefereeBoxCut"));
        if (penaltyYellow)
            log(Loc.T("Log.PenaltyYellow"));
        if (groundPassCurve)
            log(Loc.T("Log.GroundPassCurve"));
        if (groundPassCurve && settings.GroundPassCurveAuto)
            log(Loc.T("Log.GroundPassCurveAuto"));
        if (groundPassCurve && settings.GroundPassCurveComputer)
            log(Loc.T("Log.GroundPassCurveComputer"));
        if (fiveSubstitutions)
            log(Loc.T("Log.FiveSubstitutions"));
        if (fastTiring)
            log(Loc.T("Log.FastTiring", settings.FastTiringPercent));
        if (groundPassLift)
            log(Loc.T("Log.GroundPassLift"));
        if (boxRush)
            log(Loc.T("Log.BoxRush"));
        if (counterRuns)
            log(Loc.T("Log.CounterRuns"));
        if (insideFootShots)
            log(Loc.T("Log.InsideFootShots"));
        if (strideTurns)
            log(Loc.T("Log.StrideTurns"));
        if (stickSkills)
            log(Loc.T("Log.StickSkills"));
        if (bodyBalance)
            log(Loc.T("Log.BodyBalance"));
        if (counterLongBall)
            log(Loc.T("Log.CounterLongBall"));
        if (ballHit)
            log(Loc.T("Log.BallHit", settings.BallHitTorso));
        if (handball)
            log(Loc.T("Log.Handball"));
        if (keeperExit > 0)
            log(Loc.T("Log.KeeperExit", keeperExit));
        if (pressingStrategy)
            log(Loc.T("Log.PressingStrategy"));
        if (handball && settings.HandballLenient)
            log(Loc.T("Log.HandballLenient", settings.HandballLenientMs));
        if (breath)
            log(Loc.T("Log.Breath", settings.BreathDrain, settings.BreathResume));
        if (cramps)
            log(Loc.T("Log.Cramps", settings.CrampChance, settings.CrampEnergy, settings.CrampWarning));
        if (cornerBox)
            log(Loc.T("Log.CornerBox", settings.CornerBoxPlayers));
        if (cornerKeeper)
            log(Loc.T("Log.CornerKeeper"));
        if (vibration)
            log(Loc.T("Log.Vibration"));
        if (tackle != 100 && settings.TackleDebug)
            log(Loc.T("Log.TackleDebug"));
        if (settings.Gameplay && settings.LoftedAim)
            log(Loc.T("Log.LoftedAim"));
        if (passPowerGauges)
            log(Loc.T("Log.PassPowerGauges", passLead));
        if (passLead < 100)
            log(Loc.T("Log.PassLead", passLead));
        if (passLead < 100 && settings.PassLeadDebug)
            log(Loc.T("Log.PassLeadDebug"));
        if (pressSpeed != 0)
            log(Loc.T("Log.PressSpeed", pressSpeed));
        if (headerPass != 0)
            log(Loc.T("Log.HeaderPass", headerPass));
        if (passAimDelay != 0)
            log(Loc.T("Log.PassAimLock", passAimDelay));
        if (headerRise != 0)
            log(Loc.T("Log.HeaderRise", headerRise / 100.0, Loc.T("Gameplay.HeaderRiseTeams" + settings.HeaderRiseTeams)));
        if (superShot > 0)
            log(Loc.T("Log.SuperShot", settings.SuperShotSpeed, superShot));
        if (superShot > 0 && settings.SuperShotWeight > 0)
            log(Loc.T("Log.SuperShotWeight", settings.SuperShotWeight, settings.SuperShotStar));
        if (superShot > 0 && settings.SuperShotDebug)
            log(Loc.T("Log.SuperShotDebug"));
        if (settings.SkipIntro)
            log(Loc.T("Log.SkipIntro"));

        string kloadBefore = File.ReadAllText(game.Kload, TextFiles.Ascii),
            kload = kloadBefore;
        byte[]? lodmixer = null,
            gameSettings = null;
        bool lodmixerKnown = false;
        if (settings.Display)
        {
            kload = KloadConfig.Apply(
                kloadBefore,
                settings.Width,
                settings.Height,
                settings.BorderlessWindow
            );

            lodmixer = File.Exists(game.Lodmixer) ? File.ReadAllBytes(game.Lodmixer) : null;
            lodmixerKnown = lodmixer != null && LodmixerData.IsRecognized(lodmixer);
            if (lodmixerKnown)
                lodmixer = LodmixerData.SetAspect(lodmixer!, settings.Aspect);

            gameSettings = File.Exists(GameInstall.GameSettings)
                ? GameSettingsData.SetResolution(
                    File.ReadAllBytes(GameInstall.GameSettings),
                    settings.Width,
                    settings.Height
                )
                : null;
        }

        BackUp(game, original, log);

        File.WriteAllBytes(game.Exe, patched);
        log(Loc.T("Log.ExeInstalled"));
        // what this exe has, for the next opening of the window (an unpatched exe needs no record)
        if (patched == original)
            PatchRecord.Delete(game);
        else
            PatchRecord.Save(game, settings, patched);

        // physics mod: only its line in the DLL list, never the rest of kload.cfg
        bool? physicsMod = settings.Gameplay ? settings.PhysicsMod : null;
        if (physicsMod == true && !game.HasPhysicsMod)
        {
            log(Loc.T("Log.PhysicsModMissing", PhysicsMod.FileName));
            physicsMod = null;
        }
        if (physicsMod is bool loaded)
            kload = KloadConfig.SetDll(kload, PhysicsMod.KloadPath, loaded);
        if (kload != kloadBefore)
            File.WriteAllText(game.Kload, kload, TextFiles.Ascii);
        if (physicsMod == true)
        {
            log(Loc.T("Log.PhysicsModOn", PhysicsMod.Credit));
            if (!report.Validated)
                log(Loc.T("Log.PhysicsModUntested"));
        }
        else if (physicsMod == false)
            log(Loc.T("Log.PhysicsModOff"));

        if (settings.Display)
        {
            log(
                Loc.T(
                    settings.BorderlessWindow ? "Log.KloadBorderless" : "Log.Kload",
                    settings.Width,
                    settings.Height
                )
            );
            if (
                KloadConfig.KeptInternalResolution(kloadBefore, settings.Width, settings.Height)
                is var (w, h)
            )
                log(Loc.T("Log.KloadInternalKept", w, h));

            if (lodmixer == null)
                log(Loc.T("Log.LodmixerMissing"));
            else if (!lodmixerKnown)
                log(Loc.T("Log.LodmixerUnknown", settings.Aspect));
            else
            {
                File.WriteAllBytes(game.Lodmixer, lodmixer);
                log(Loc.T("Log.Lodmixer", settings.Aspect));
            }

            if (gameSettings != null)
            {
                File.WriteAllBytes(GameInstall.GameSettings, gameSettings);
                log(Loc.T("Log.Settings", settings.Width, settings.Height));
            }
            else
                log(Loc.T("Log.SettingsMissing"));
        }
        else
            log(Loc.T("Log.DisplayUntouched"));

        if (settings.Gameplay)
        {
            File.WriteAllText(game.Speeder, SpeederConfig.Create(settings.Speed), TextFiles.Ascii);
            log(Loc.T("Log.Speeder", settings.Speed));
        }

        log(Loc.T("Log.Done"));
    }

    public static void Restore(GameInstall game, Action<string> log)
    {
        if (GameInstall.IsGameRunning())
            throw new InvalidOperationException(Loc.T("Error.GameRunning"));
        int restored = 0;
        foreach (var file in game.ConfigFiles.Prepend(game.Exe))
        {
            string backup = GameInstall.BackupOf(file);
            if (!File.Exists(backup))
                continue;
            File.Copy(backup, file, overwrite: true);
            File.Delete(backup);
            log(Loc.T("Log.Restored", Path.GetFileName(file)));
            restored++;
        }
        PatchRecord.Delete(game);
        log(Loc.T(restored == 0 ? "Log.NothingToRestore" : "Log.RestoreDone"));
    }

    /// <summary>Saves the files as they were before the first apply; later applies keep that first copy.</summary>
    private static void BackUp(GameInstall game, byte[] originalExe, Action<string> log)
    {
        if (!File.Exists(game.ExeBackup))
        {
            File.WriteAllBytes(game.ExeBackup, originalExe);
            log(Loc.T("Log.Backup", Path.GetFileName(game.ExeBackup)));
        }
        foreach (var file in game.ConfigFiles)
        {
            string backup = GameInstall.BackupOf(file);
            if (File.Exists(file) && !File.Exists(backup))
            {
                File.Copy(file, backup);
                log(Loc.T("Log.Backup", Path.GetFileName(backup)));
            }
        }
    }
}
