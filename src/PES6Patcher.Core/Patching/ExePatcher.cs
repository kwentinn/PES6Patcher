using System.Security.Cryptography;

namespace PES6Patcher.Core.Patching;

/// <summary>Options of a patch build.</summary>
/// <param name="Half">Virtual half-width of the 2D layer: 224 * aspect (398 for 16:9, 796 for 32:9). 256 = original.</param>
/// <param name="FreeDirection">Run along the analog stick's precise angle instead of 8 directions.</param>
/// <param name="Display">Widescreen 2D layer (menus, HUD, list clipping, player cursor).</param>
/// <param name="CloseDribble">Shorter dribble touches: the player can change direction sooner.</param>
/// <param name="SkipIntro">Skip the opening movie and the logos (the game's own skip paths).</param>
/// <param name="FreeKick">Easier free kicks: a heavier ball after a free kick shot, so it dips sooner after the wall.</param>
/// <param name="FreeKickWeight">Weight added to that ball, in % of the game's ball weight.</param>
/// <param name="FreeKickDebug">Test key: F2 in game changes <paramref name="FreeKickWeight"/> by 10 % and shows it (through Kitserver).</param>
/// <param name="ShotPower">Shot power above the lowest one, in % of the game's (100 = unchanged): a short press sends the ball less high.</param>
/// <param name="ShotPowerDebug">Test key: F3 in game changes <paramref name="ShotPower"/> by 10 % and shows it (through Kitserver).</param>
/// <param name="ShotAccuracy">Human shots: share of the game's aim error (direction and height) kept, in % (100 = unchanged).</param>
/// <param name="ShotAccuracyDebug">Test key: F4 in game changes <paramref name="ShotAccuracy"/> by 10 % and shows it (through Kitserver).</param>
/// <param name="LobPower">With <paramref name="ShotAccuracy"/>, the speed of a lob (L1 held) in % of the game's; its height is lowered to 75 % (not taken for an error).</param>
/// <param name="LoftedAim">Lofted passes follow the press and the stick more: the distance wanted grows with the square of the gauge (same maximum), and the receiver must be within 22.5 degrees of the stick (45 in the game).</param>
/// <param name="PassLead">How far ahead of the receiver a pass is aimed, in % of the game's lead (100 = unchanged): through passes no longer run out of play.</param>
/// <param name="PassLeadDebug">Test key: F9 in game changes <paramref name="PassLead"/> by 10 % and shows it (through Kitserver).</param>
/// <param name="Headers">Ignored since the gentler headers became <paramref name="HeaderRise"/> (#138): it was the height of the human teams' headers, in % of the game's.</param>
/// <param name="HeadersDebug">Ignored (it was the F11 test key of <paramref name="Headers"/>).</param>
/// <param name="SuperShot">Height of a human team's shot taken with L1 and R1 held (the super shot: a shot, not a lob), in the kick function's units (the game's shots: 13 to 35; 0 = off).</param>
/// <param name="SuperShotDebug">Test key: F12 in game changes <paramref name="SuperShot"/> by 2 and shows it (through Kitserver).</param>
/// <param name="SuperShotSpeed">Speed of a super shot, in the kick function's units (the game's shots peak around 30 700).</param>
/// <param name="SuperShotWeight">Extra ball weight while a star's super shot flies, in % of the game's weight (0 = none): it rises, then dips.</param>
/// <param name="SuperShotStar">Shot technique stat from which a shooter gets that dipping ball.</param>
/// <param name="CarrierTurn">Running with the ball, the most the player's facing and run turn per frame, in degrees (0 = unchanged; the game's is 1.4): after a sharp touch, he follows the ball instead of running on along his old line.</param>
/// <param name="StickDeadZone">Analog stick dead zone of each axis, in % (<see cref="GameStickDeadZone"/> = unchanged): smaller, a stick held near an axis no longer snaps onto it.</param>
/// <param name="Spread">Players placing themselves spread across the pitch (width only), in % away from their team's centre (0 = unchanged).</param>
/// <param name="SpreadDebug">Test key: F5 in game changes <paramref name="Spread"/> by 10 % and shows it (through Kitserver).</param>
/// <param name="SpeedGapDebug">Test key: F6 in game changes <paramref name="SpeedGap"/> by 25 % and shows it (through Kitserver).</param>
/// <param name="SpeedGap">Top speed gap between players: effect of the top speed stat on the maximum running speed, in % of the game's (100 = unchanged).</param>
/// <param name="SprintTurn">Sharper turns when sprinting: most the ball may turn per sprint touch for a star dribbler, in degrees (0 = unchanged; the game's is 22.5, kept up to 65 in dribble accuracy).</param>
/// <param name="SprintTurnDebug">Test key: F7 in game changes <paramref name="SprintTurn"/> by 15 degrees and shows it (through Kitserver).</param>
/// <param name="Tackle">Loose ball reach: how far from the expected ball point a player going for a loose ball tries to take it, in % of the game's (100 = unchanged).</param>
/// <param name="TackleAi">With <paramref name="Tackle"/>, the loose ball reach of the AI's teams, in % of the game's (100 = the game's, the default): the players' teams keep <paramref name="Tackle"/>.</param>
/// <param name="StrideWindow">Quicker strides with the ball: the wait since the last touch before the carrier's next dribbling stride (which reads the stick) goes from 17 - stat / 10 to 23 - stat / 5 frames.</param>
/// <param name="TackleDebug">Test key: F8 in game changes <paramref name="Tackle"/> by 20 % (back to 100 % after the maximum) and shows it (through Kitserver).</param>
/// <param name="AccelerationGap">Acceleration gap between players: the acceleration stat weighs twice as much on the time to reach a speed.</param>
/// <param name="CloseDribbleStrength">With <paramref name="CloseDribble"/>, how much the touches are shortened, in % of the first version's reduction.</param>
/// <param name="CloseDribbleStrengthDebug">Test key: F10 in game changes <paramref name="CloseDribbleStrength"/> by 25 % and shows it (through Kitserver).</param>
/// <param name="DefenceLine">Higher defensive line: share of the fixed drop the game adds to every team's line (2560 units, about 11 m) taken off, in % (0 = unchanged).</param>
/// <param name="ForwardRuns">The forwards (roles 24 and over) can be picked as the runner of the run beyond the last line (mode 0x0F, one runner a side), which the game never gave them: more runs into the box for crosses.</param>
/// <param name="BallPush">R1 pressed three times, or the right stick pushed to the edge while a human team's player runs, sends his next touch further ahead (right stick: toward the stick, 20 degrees at most from his running direction).</param>
/// <param name="ManualShots">Manual shots: a human's shot goes where the left stick points, the angle of the stick from the goal axis times this gain in % (0 = off, the game's own aim).</param>
/// <param name="StrongerCurve">Stronger curl on the shots (not the passes): a curled ball from the shot function (a brushed free kick, a wrapped shot) loses its curve at each frame of ground contact at <paramref name="StrongerCurvePercent"/> % of the game's rate, so at 19 % it bends about 2.5 times more.</param>
/// <param name="StrongerCurvePercent">With <paramref name="StrongerCurve"/>, the curve a shot loses at each frame of ground contact, in % of the game's (100 = the game's, less = a stronger curve).</param>
/// <param name="FreeKickPower">Free kick power: a free kick leaves at max(100, shot power + 22) % of the game's speed (120 % at 98 shot power); it needs the shot hooks, which tell set pieces from other shots.</param>
/// <param name="ShotGaugeSpeed">Speed at which the shot gauge (the game's own, 0 to 0x80 in about 0.25 s) fills, in % of the game's (100 = unchanged): a slower gauge leaves more time to dose a shot.</param>
/// <param name="PassAccuracy">The direction error of a ground pass follows the passer's short pass accuracy (long pass for L1 + triangle): neutral at 80, much smaller above, much larger below; L1 + triangle also gets a distance error from the long pass accuracy.</param>
/// <param name="LoftedThrough">L1 + triangle: its point stays before the goal area and inside the touchline, it leaves slower and a little higher, with a little more backspin.</param>
/// <param name="PassAccuracyNeutral">With <paramref name="PassAccuracy"/>, the accuracy at which the error is the game's: below, the passer misses more; above, less.</param>
/// <param name="LoftedSpeed">With <paramref name="LoftedThrough"/>, the speed L1 + triangle leaves at, in % of the game's.</param>
/// <param name="LoftedHeight">With <paramref name="LoftedThrough"/>, its height, in % of the game's.</param>
/// <param name="LoftedSpin">With <paramref name="LoftedThrough"/>, its backspin, in % of the ball's speed (the game gives about 17): it brakes the ball at the bounce, and also lifts it in flight.</param>
/// <param name="OffBallPace">Off-ball pace: a player placing himself may run at most at 1.4 m/s plus this share of the distance to his place, in % (0 = unchanged; 100 = the Pro setting, tested in matches): he trots instead of sprinting to a near place, the runs (overlaps, runs behind the last line) stay free.</param>
/// <param name="FullbackWidth">Tighter defence: the target z of the fullbacks (roles 8 and 9) while their team defends is multiplied by this share, in % (100 = unchanged): they stand closer to the pitch's axis.</param>
/// <param name="MarkingWidth">Tighter defence: the target z of the central defenders (roles up to 7, not the fullbacks) in the marking mode, copied from the marked opponent, is multiplied by this share, in % (100 = unchanged).</param>
/// <param name="AiDribble">AI dribbling in 360 degrees: the computer's dribble touches, which the game sends exactly along one of 8 directions, take the player's run, target or aim when it lies within 22.5 degrees, else are moved towards his target by up to 11.25 degrees.</param>
/// <param name="RefereeLadder">Referees ranked from soft to strict: the whistle and the card lines of the ten menu referees (Mario to Kazuki) are rewritten in the referee table, yellow card from a foul total of 54 down to 35, straight red from a foul score of 110 down to 71.</param>
/// <param name="RefereeBoxCut">A light foul (score under 20) in the fouler's own box no longer goes through the game's dice: it loses a fixed cut set by the referee (9 for Mario down to 0 for Kazuki, from the referee's box byte, which the option also writes in the referee table), so a soft referee lets a light contact go and a strict one gives the penalty.</param>
/// <param name="PenaltyYellow">A foul of type 0 that stands in the fouler's own box is always given (no advantage check) and gets at least a yellow card; a player already booked gets the second yellow and is sent off.</param>
/// <param name="CentralWidth">Wider central players: the target z of the defenders, central midfielders and forwards (roles up to 7, 10 to 21, 0x21 and over) is multiplied by this share, in % (100 = unchanged): they stand further from the pitch's axis, with less crowding in the middle.</param>
/// <param name="FiveSubstitutions">Five substitutions instead of three in a competition match (the limit the competition set-up writes; an exhibition match keeps the number of its match settings menu).</param>
/// <param name="FastTiring">Fast players tire faster: every energy loss of a player whose top speed is over 75 grows by <paramref name="FastTiringPercent"/> % per point over 75.</param>
/// <param name="FastTiringPercent">The share added to an energy loss per point of top speed over 75, in %.</param>
/// <param name="GroundPassCurveAuto">With <paramref name="GroundPassCurve"/>: every human ground pass curves, R2 held or not (from the passer's Curve stat and the pass length).</param>
/// <param name="GroundPassLift">Ground passes leave the ground a little: the ground pass kick gets a height of at least 12 (about 20 cm), and when it was lower the speed drops by 15 %, since a ball in the air is not braked like a rolling one.</param>
/// <param name="GroundPassCurveComputer">With <paramref name="GroundPassCurve"/>: the computer's ground passes curve too, the same way.</param>
/// <param name="BoxRush">Box rush on wing attacks: when a player's team has the ball on a wing of the final third, the forwards and the attacking and wide midfielders (role 24 and up) placing themselves go to the near or far post, as deep as the further of the offside line and the ball allows.</param>
/// <param name="CounterRuns">Team-mates get free of their marker: the run around the marker is granted far more often.</param>
/// <param name="InsideFootShots">Low shots with the outside of the foot are played with the inside of the foot when it reaches the ball.</param>
/// <param name="StrideTurns">Sharper turns with the ball: the carrier's dribbling stride takes the turns of 70 to 112 degrees the quick way (the fallback path from 112 degrees instead of 70), with the frame-10 gate widened so that no new stride starts every frame.</param>
/// <param name="StickSkills">With <paramref name="BallPush"/>: step-overs and roulettes on the right stick. From the front of the carrier, a sweep to a side then a stop is a step-over (R2 twice), a full turn a roulette (the game's quarter turn fed to the stick); a flick to the front alone pushes the ball on release.</param>
/// <param name="BodyBalance">Wider Body Balance gaps (#99): the game's balance checks (106 calls of the stat-to-chance function, and 3 in the protected section) get clamp(3 x balance - 175, 0, 100) instead of 2 x (balance - 50): 60 gives 5 instead of 20, 90 gives 95 instead of 80.</param>
/// <param name="CornerBox">Corners (#109): on a corner the tallest players of the defending team who are outside the box are put in it, until <paramref name="CornerBoxPlayers"/> outfield players are there (one more for a team that leads in the last minutes). The game itself puts 5 to 7 there.</param>
/// <param name="CornerBoxPlayers">The outfield players of the defending team wanted in the box on a corner, 5 to 10.</param>
/// <param name="CornerKeeper">Corners (#109): the keeper of the team that attacks the corner goes up in front of the opponents' goal as a forward, and back when the action is over, when his team is behind from the 85th minute (the 115th in extra time).</param>
/// <param name="CloseDribbleMessage">With <paramref name="CloseDribble"/>: show the Kitserver message at kick-off and after an F1 switch (#65). Off: no message, F1 still switches.</param>
/// <param name="CounterLongBall">Counter-attack long ball: a computer ball carrier whose team has the Counter attack strategy on, in his own half, turns his cross (ground pass) into a circle (lofted pass) when the receiver the game chose is a team-mate ahead of him and more than 25 m away (#115).</param>
/// <param name="BallHit">Ball in the face or in the groin: a player hit by a ball of at least 22000 (previous-frame speed +0xFC) falls as after a tackle instead of the game's hit reaction, and the game's injury roll is called; hit on the pelvis or a hip (the groin), the injury stays light and he stays on the ground, injured, for about 8 s while play goes on; hit on the chest or a shoulder, he falls with a chance of <paramref name="BallHitTorso"/> %, with no injury, and on the chest, with <paramref name="Breath"/>, he is out of breath.</param>
/// <param name="BallHitTorso">Ball hit: the chance, in %, that a hard ball on the chest or a shoulder makes the player fall (<see cref="MinBallHitTorso"/> to <see cref="MaxBallHitTorso"/>).</param>
/// <param name="Handball">Handball: in running play, a touch of the ball with an elbow or a wrist calls the game's handball foul (type 1, placed where the player stands, score 2: no direct card) anywhere, the carrier included; the keeper only outside his own box; the foul's random bias and box cut are skipped, so a defender's handball in his own box is a penalty.</param>
/// <param name="KeeperExit">Keeper: comes out later. The keeper's estimated time to reach the ball (frames) is lowered by this many frames, so he decides to leave his line later; 0 leaves the game's value. From 1 to <see cref="MaxKeeperExit"/>.</param>
/// <param name="PressingStrategy">Pressing strategy: a team with the Pressing strategy on picks its extra chasers (who may press the carrier) up to twice the game's distance to the ball, so it presses with more players.</param>
/// <param name="HandballLenient">With <paramref name="Handball"/>: no handball when the ball was touched or kicked less than <paramref name="HandballLenientMs"/> of game time before the arm touch (a deflection or a ball from point-blank range).</param>
/// <param name="HandballLenientMs">Lenient handball: that game time, in milliseconds (<see cref="MinHandballLenientMs"/> to <see cref="MaxHandballLenientMs"/>): more is a more lenient referee.</param>
/// <param name="Breath">Breath (#131): a player who empties his sprint gauge cannot sprint until it is back to <paramref name="BreathResume"/> % (R1 cleared unless L1 is held, speed capped); the gauge drains <paramref name="BreathDrain"/> % as fast as the game's, more with less energy or stamina, refills slowly during a dead ball, and a bar under each energy bar shows the pad-controlled player's.</param>
/// <param name="BreathDrain">Breath: how fast the sprint gauge drains, in % of the game's (<see cref="MinBreathDrain"/> to <see cref="MaxBreathDrain"/>), before the energy and stamina factors.</param>
/// <param name="BreathResume">Breath: the gauge level, in % of its max, at which an out-of-breath player can sprint again (<see cref="MinBreathResume"/> to <see cref="MaxBreathResume"/>).</param>
/// <param name="Cramps">Cramps (#134), with <paramref name="Breath"/>: a player under <paramref name="CrampEnergy"/> % of energy who empties his sprint gauge while running gets a cramp with a chance of <paramref name="CrampChance"/> %: slowed (the jog) for <paramref name="CrampWarning"/> s, then he falls, stays on the ground, and plays on slowed until the end of the match.</param>
/// <param name="CrampChance">Cramps: the chance, in %, that an emptied gauge gives a cramp (<see cref="MinCrampChance"/> to <see cref="MaxCrampChance"/>).</param>
/// <param name="CrampEnergy">Cramps: the energy, in % of its max, under which a player may get a cramp (<see cref="MinCrampEnergy"/> to <see cref="MaxCrampEnergy"/>).</param>
/// <param name="CrampWarning">Cramps: the seconds a cramped player runs slowed before he falls (<see cref="MinCrampWarning"/> to <see cref="MaxCrampWarning"/>; 0 = he falls at once).</param>
/// <param name="HeaderRise">Gentler headers (#138): a header at goal rises at most this many cm above the contact (<see cref="MinHeaderRise"/> to <see cref="MaxHeaderRise"/>; 0 = off).</param>
/// <param name="HeaderRiseTeams">Gentler headers: 0 = every player, 1 = the humans only, 2 = the computer only.</param>
/// <param name="PressSpeed">Pressing speed: the top speed, in % of the sprint, of a human player who presses with the pressing button alone (<see cref="MinPressSpeed"/> to <see cref="MaxPressSpeed"/>; 0 = off, the game's sprint speed).</param>
/// <param name="HeaderPass">Lower header passes: the height the game gives a header pass, in % (<see cref="MinHeaderPass"/> to <see cref="MaxHeaderPass"/>; 0 = off, the game's height).</param>
/// <param name="Vibration">Controller vibration (#129): the pad shakes for 250 ms when the ball hits a post or the crossbar (XInput: an Xbox pad, or a PS4 pad through DS4Windows).</param>
/// <param name="PassAimDelay">Pass direction lock (#143): the milliseconds after the release of the pass button during which the stick still aims a ground pass (<see cref="MinPassAimDelay"/> to <see cref="MaxPassAimDelay"/>; 0 = off, the game's passes).</param>
/// <param name="GroundPassCurve">Curved ground passes: R2 held with the pass button (cross or triangle) bends the pass, with the side the game picked (its curl and side are already written on every pass, but a rolling ball ignored them); a human's ground pass without R2 goes straight (the game bent the ones that lift off by a hair), L1 + triangle keeps the game's curve.</param>
public sealed record PatchOptions(int Half, bool FreeDirection, bool Display = true, bool CloseDribble = false, bool SkipIntro = false, bool FreeKick = false,
	int FreeKickWeight = PatchOptions.DefaultFreeKickWeight, bool FreeKickDebug = false, int ShotPower = 100, bool ShotPowerDebug = false,
	int ShotAccuracy = 100, bool ShotAccuracyDebug = false, int Spread = 0, bool SpreadDebug = false, int SpeedGap = 100, bool SpeedGapDebug = false,
	int SprintTurn = 0, bool SprintTurnDebug = false, int Tackle = 100, bool TackleDebug = false,
	int LobPower = 100, bool LoftedAim = false, int PassLead = 100, bool PassLeadDebug = false, int StickDeadZone = PatchOptions.GameStickDeadZone, int CarrierTurn = 0,
	int CloseDribbleStrength = 100, bool CloseDribbleStrengthDebug = false, bool AccelerationGap = false, int Headers = 100, bool HeadersDebug = false, int DefenceLine = 0,
	int SuperShot = 0, bool SuperShotDebug = false, int SuperShotSpeed = PatchOptions.DefaultSuperShotSpeed,
	int SuperShotWeight = PatchOptions.DefaultSuperShotWeight, int SuperShotStar = PatchOptions.DefaultSuperShotStar, int OffBallPace = 0,
	bool PassPowerGauges = false, int ShortPassFrames = 25, int ThroughPassFrames = 25, int LoftedThroughFrames = 25, bool ForwardRuns = false, int ShotGaugeSpeed = 100, bool BallPush = false, bool CrossGauge = false, int CrossGaugeMs = PatchOptions.DefaultCrossGaugeMs, bool PassAccuracy = false, bool LoftedThrough = false,
	int PassAccuracyNeutral = PatchOptions.DefaultPassAccuracyNeutral, int LoftedSpeed = PatchOptions.DefaultLoftedSpeed, int LoftedHeight = PatchOptions.DefaultLoftedHeight, int LoftedSpin = PatchOptions.DefaultLoftedSpin,
	int CentralWidth = 100, int FullbackWidth = 100, int MarkingWidth = 100, int ManualShots = 0, int TackleAi = 100, bool StrideWindow = false, bool StrongerCurve = false, bool FreeKickPower = false, bool AiDribble = false, bool RefereeLadder = false, bool RefereeBoxCut = false, bool PenaltyYellow = false, bool GroundPassCurve = false, int StrongerCurvePercent = PatchOptions.DefaultStrongerCurve, bool FiveSubstitutions = false, bool FastTiring = false, int FastTiringPercent = PatchOptions.DefaultFastTiring, bool GroundPassCurveAuto = false, bool GroundPassCurveComputer = false, bool GroundPassLift = false, bool BoxRush = false, bool StrideTurns = false, bool StickSkills = false, bool BodyBalance = false, bool CloseDribbleMessage = true, bool CounterLongBall = false, bool BallHit = false, int BallHitTorso = PatchOptions.DefaultBallHitTorso, bool Handball = false, bool PressingStrategy = false, int KeeperExit = 0, bool HandballLenient = false, int HandballLenientMs = PatchOptions.DefaultHandballLenientMs, bool Breath = false, int BreathDrain = PatchOptions.DefaultBreathDrain, int BreathResume = PatchOptions.DefaultBreathResume, bool Cramps = false, int CrampChance = PatchOptions.DefaultCrampChance, int CrampEnergy = PatchOptions.DefaultCrampEnergy, int CrampWarning = PatchOptions.DefaultCrampWarning, int HeaderRise = 0, int HeaderRiseTeams = 0, int PressSpeed = 0, bool CornerBox = false, int CornerBoxPlayers = PatchOptions.DefaultCornerBoxPlayers, bool CornerKeeper = false, int HeaderPass = 0, bool Vibration = false, int PassAimDelay = 0, bool CounterRuns = false, bool InsideFootShots = false)
{
	/// <summary>
	/// Close dribbling strength: how much of the touch reduction (x 14/16 running, x 13/16 sprinting from 95 in dribble
	/// accuracy) applies, in % (100 = the first version's touches for the best dribblers): default (tested in game) and limits.
	/// </summary>
	public const int DefaultCloseDribbleStrength = 100, MinCloseDribbleStrength = 50, MaxCloseDribbleStrength = 200;   // tuned in game (#58, #74): at 125 % the player treads on the ball when turning on the spot; 110 % felt better than 100 % at first, but with the sharper stride turns he trod on it in short turns at 110 % and not at 100 %; above 200 % the touches are too short

	/// <summary>
	/// Carrier turn rate, in degrees per frame (the game's: 1.4): default (22, about 16 times the game's: tested in game) and limits.
	/// </summary>
	public const int DefaultCarrierTurn = 22, MinCarrierTurn = 3, MaxCarrierTurn = 50;

	/// <summary>
	/// Analog stick dead zone of each axis, in % of the axis (the game's: 29 %, 37 of 127): default (tested in game) and limits.
	/// </summary>
	public const int GameStickDeadZone = 29, DefaultStickDeadZone = 18, MinStickDeadZone = 2, MaxStickDeadZone = 26;

	/// <summary>Defensive line: share of the game's fixed drop (2560 units) taken off, in %: default (tested in game) and limits.</summary>
	public const int DefaultDefenceLine = 100, MinDefenceLine = 25, MaxDefenceLine = 100;

	/// <summary>
	/// Off-ball pace: the share of the distance to his place a player placing himself may add to 1.4 m/s as his top speed, in %:
	/// default (tested in matches: median off-ball speed 3.8 -> 2.6 m/s, the real matches' 2.0; sprints 25 -> 10 %, real 2 to 3 %) and
	/// limits. 100 % lets him sprint towards a place more than about 17 m away, 50 % from about 33 m; from 400 % on the cap hardly bites.
	/// </summary>
	public const int DefaultOffBallPace = 75, MinOffBallPace = 25, MaxOffBallPace = 400;

	/// <summary>Shot gauge fill speed, in % of the game's (100 = unchanged): default when the option is on (tuned in game: 75 % fills in about 0.33 s instead of 0.25 s) and limits.</summary>
	public const int DefaultShotGaugeSpeed = 75, MinShotGaugeSpeed = 40, MaxShotGaugeSpeed = 100;

	/// <summary>Manual shots: the gain on the stick's angle from the goal axis, in % (tuned in game: 100 sent 23 of 25 shots wide of the goal, 35 kept 39 of 55 between the posts).</summary>
	public const int DefaultManualShots = 35, MinManualShots = 10, MaxManualShots = 100;

	/// <summary>Passes by the stats: the accuracy at which a pass misses as in the game (tuned in game and matches: 80), and limits.</summary>
	public const int DefaultPassAccuracyNeutral = 80, MinPassAccuracyNeutral = 60, MaxPassAccuracyNeutral = 95;

	/// <summary>Lofted through ball (L1 + triangle): speed and height in % of the game's, backspin in % of the ball's speed: defaults (tuned in training and a match) and limits.</summary>
	public const int DefaultLoftedSpeed = 70, MinLoftedSpeed = 50, MaxLoftedSpeed = 100;
	public const int DefaultLoftedHeight = 115, MinLoftedHeight = 100, MaxLoftedHeight = 150;
	public const int DefaultLoftedSpin = 23, MinLoftedSpin = 0, MaxLoftedSpin = 40;

	/// <summary>Wider central players: the factor of the target z, in % (100 = unchanged): default (judged in a match, A/B-measured against real matches) and limits.</summary>
	public const int DefaultCentralWidth = 140, MinCentralWidth = 110, MaxCentralWidth = 150;

	/// <summary>Tighter defence: the factors of the fullbacks' and the marking's target z, in % (100 = unchanged): defaults (judged in a match, 2026-11-29) and limits.</summary>
	public const int DefaultFullbackWidth = 85, MinFullbackWidth = 60, DefaultMarkingWidth = 70, MinMarkingWidth = 50;

	/// <summary>Cross gauge: time the circle must be held to fill the gauge, in milliseconds (tuned in game: 350 ms), and limits.</summary>
	public const int DefaultCrossGaugeMs = 350, MinCrossGaugeMs = 150, MaxCrossGaugeMs = 1500;

	/// <summary>Lenient handball: game time after a touch or a kick during which an arm touch is spared, in milliseconds. Tuned in game: 500
	/// (15 frames at x2) spared the deflections and the balls from a few metres and kept the balls from 20 m and more.</summary>
	public const int DefaultHandballLenientMs = 500, MinHandballLenientMs = 100, MaxHandballLenientMs = 1000;

	/// <summary>Breath: drain in % of the game's and resume level in % of the gauge. Tuned in game on 2026-12-17: 200 % and 20 % gave out-of-breath
	/// spells of about 5 s at x2 after a long sprint, which the user kept.</summary>
	public const int DefaultBreathDrain = 200, MinBreathDrain = 100, MaxBreathDrain = 400, DefaultBreathResume = 20, MinBreathResume = 5, MaxBreathResume = 80;

	/// <summary>Cramps: chance and energy threshold in %, warning in seconds. The pad tests of 2026-12-18 used 100 % and 100 % (about 1.3 cramps a match,
	/// which the user found too many) and a 3 s warning, which the user asked for. Measured with the patcher's exe over full friendlies
	/// (France - England, 2026-12-18): 25 % and 30 %, 5 cramps in 2 matches; 25 % and 8 %, 4 cramps in 9 matches, all late in the second half,
	/// close to the one cramp every 2 or 3 matches the user aimed for.</summary>
	/// <summary>Ball hit: the chance, in %, that a hard ball on the chest or a shoulder makes the player fall (0 = the game's reaction, as since
	/// the fix of #114; 100 = always, as in 1.46.0).</summary>
	public const int DefaultBallHitTorso = 100, MinBallHitTorso = 0, MaxBallHitTorso = 100;

	public const int DefaultCrampChance = 8, MinCrampChance = 1, MaxCrampChance = 100, DefaultCrampEnergy = 25, MinCrampEnergy = 5, MaxCrampEnergy = 100,
		DefaultCrampWarning = 3, MinCrampWarning = 0, MaxCrampWarning = 4;

	/// <summary>Loose ball reach, in % of the game's (100 = unchanged): default (tested in game) and limits.</summary>
	public const int DefaultTackle = 180, MinTackle = 100, MaxTackle = 180;

	/// <summary>Sprint turns: most a star dribbler's ball may turn per sprint touch, in degrees (the game's is 22.5): default and limits.</summary>
	public const int DefaultSprintTurn = 90, MinSprintTurn = 45, MaxSprintTurn = 90;

	/// <summary>Shot aim error kept: default when the option is checked, and limits (100 = the game's).</summary>
	public const int DefaultShotAccuracy = 50, MinShotAccuracy = 0, MaxShotAccuracy = 100;

	/// <summary>Lob speed with the shot accuracy, in % of the game's (100 = unchanged): default (tested in game) and limits.</summary>
	public const int DefaultLobPower = 100, MinLobPower = 40, MaxLobPower = 100;

	/// <summary>Pass lead, in % of the game's (100 = unchanged): default (tested in game) and limits.</summary>
	public const int DefaultPassLead = 60, MinPassLead = 30, MaxPassLead = 100;


	/// <summary>
	/// Super shot (L1 + R1 held on a shot of a human team): the height it leaves at, in the kick function's units
	/// (the game's shots: 13 to 35; 0 = off). Default 32, tuned in a match together with the weight that makes a
	/// star's ball dip: flatter, the shot goes in every time; higher, it sails over the bar.
	/// </summary>
	public const int DefaultSuperShot = 32, MinSuperShot = 10, MaxSuperShot = 60;

	/// <summary>
	/// Super shot: the speed it leaves at, in the kick function's units. The game's own shots peak around 30 700
	/// (strong shots measured in game got 18 463 to 23 011), and the kick function takes more: 36 300 was tried in a
	/// match and still lacked bite, 38 000 settled on, 40 000 felt too fast.
	/// </summary>
	public const int DefaultSuperShotSpeed = 40000, MinSuperShotSpeed = 20000, MaxSuperShotSpeed = 60000;

	/// <summary>
	/// Super shot of a star: extra ball weight while it flies, in % of the game's weight (0 = none), and the shot
	/// accuracy stat from which a shooter gets it. Tuned in a match: the gravity added every frame went from 198
	/// (PityCharly's physics mod; the game's own is 188) to 300, so the shot rises over the defenders and dips
	/// under the bar; 55 % of 188 is that same +103.
	/// </summary>
	public const int DefaultSuperShotWeight = 55, MinSuperShotWeight = 0, MaxSuperShotWeight = 150;
	public const int DefaultSuperShotStar = 90, MinSuperShotStar = 70, MaxSuperShotStar = 99;

	/// <summary>Weight added to the ball of a free kick shot, in % of the game's weight: default (tuned in game) and limits.</summary>
	public const int DefaultFreeKickWeight = 50, MinFreeKickWeight = 10, MaxFreeKickWeight = 200;

	/// <summary>Shot power: default when the option is checked, and limits (100 = the game's).</summary>
	public const int DefaultShotPower = 80, MinShotPower = 50, MaxShotPower = 100;

	/// <summary>Stronger curl on the shots: the curve lost at each frame of ground contact, in % of the game's (tuned in game: 19 %, a step of 12 instead of 64).</summary>
	public const int DefaultStrongerCurve = 19, MinStrongerCurve = 5, MaxStrongerCurve = 100;

	/// <summary>Fast players tire faster: the share added to an energy loss per point of top speed over 75, in % (measured over whole CPU matches: at 2 % the fast players only crossed half of their energy in the last 40 s, at 4 % the fast ones with little stamina from 4 min 15 s).</summary>
	public const int DefaultFastTiring = 4, MinFastTiring = 1, MaxFastTiring = 8;

	/// <summary>Keeper: comes out later, in frames taken off his estimated time to reach the ball (CPU A/B over 8 matches, 2026-12-14: 12 frames, on-target shots became goals 32 % of the time against 12 % without).</summary>
	public const int DefaultKeeperExit = 8, MinKeeperExit = 1, MaxKeeperExit = 20;

	/// <summary>Gentler headers: highest rise of a header at goal, in cm (pad test 2026-12-19: 1 m, "they leave well"), limits and step.</summary>
	public const int DefaultHeaderRise = 100, MinHeaderRise = 50, MaxHeaderRise = 150, HeaderRiseStep = 25;

	/// <summary>Pressing speed: top speed of a human player pressing with the button alone, in % of the sprint (pad test 2026-12-19: 80 %, "better"), limits.</summary>
	public const int DefaultPressSpeed = 80, MinPressSpeed = 50, MaxPressSpeed = 100;
	/// <summary>The outfield players of the defending team wanted in the box on a corner (the game already puts 5 to 7 there): tuned in game, 7 gave 6.75 against 4.25.</summary>
	public const int DefaultCornerBoxPlayers = 7, MinCornerBoxPlayers = 5, MaxCornerBoxPlayers = 10;

	/// <summary>Lower header passes: the height of a header pass, in % of the game's (pad test 2026-12-21: 50 %, "very good as they are"), limits.</summary>
	public const int DefaultHeaderPass = 50, MinHeaderPass = 30, MaxHeaderPass = 100;

	/// <summary>Pass direction lock: milliseconds after the release of the pass button during which the stick still aims (pad test 2026-12-22: 150 "not bad" in a match; the user then chose 160), limits.</summary>
	public const int DefaultPassAimDelay = 160, MinPassAimDelay = 50, MaxPassAimDelay = 300;

	/// <summary>Team spread across the pitch, in % away from the centre of the team: default and limits (tuned in game).</summary>
	public const int DefaultSpread = 20, MinSpread = 10, MaxSpread = 40;

	/// <summary>Top speed gap between players, in % of the game's (100 = unchanged): default (tuned in game) and limits.</summary>
	public const int DefaultSpeedGap = 300, MinSpeedGap = 100, MaxSpeedGap = 400;
}

/// <summary>What the patcher can do with a given PES6.exe.</summary>
/// <param name="Sha256">Hash of the file.</param>
/// <param name="Validated">This exact build was tested in game.</param>
/// <param name="AlreadyPatched">The file is already patched (2D layer not 512 units wide, lowered turn threshold or hooked kick relay).</param>
/// <param name="Display">The widescreen fix can be applied.</param>
/// <param name="FreeDirection">The free stick direction fix can be applied.</param>
/// <param name="Problems">Locations that could not be found.</param>
public sealed record ExeReport(string Sha256, bool Validated, bool AlreadyPatched, bool Display, bool FreeDirection, IReadOnlyList<string> Problems)
{
	/// <summary>The close-dribbling fix can be applied.</summary>
	public bool CloseDribble { get; init; }

	/// <summary>The intro can be skipped.</summary>
	public bool SkipIntro { get; init; }

	/// <summary>The free kick fix can be applied.</summary>
	public bool FreeKick { get; init; }

	/// <summary>The shot power can be reduced and the shot accuracy raised.</summary>
	public bool ShotPower { get; init; }

	/// <summary>The players can be spread across the pitch.</summary>
	public bool Spread { get; init; }

	/// <summary>The top speed gap between players can be widened.</summary>
	public bool SpeedGap { get; init; }

	/// <summary>The sprint turns can be made sharper.</summary>
	public bool SprintTurn { get; init; }

	/// <summary>The loose ball reach can be widened.</summary>
	public bool Tackle { get; init; }

	/// <summary>The lofted pass aim can be changed.</summary>
	public bool LoftedAim { get; init; }

	/// <summary>The pass lead can be shortened.</summary>
	public bool PassLead { get; init; }

	/// <summary>The analog stick dead zone can be made smaller.</summary>
	public bool StickDeadZone { get; init; }

	/// <summary>The carrier can turn faster with the ball.</summary>
	public bool CarrierTurn { get; init; }

	/// <summary>The acceleration gap between players can be widened.</summary>
	public bool AccelerationGap { get; init; }

	/// <summary>The defensive line can be raised.</summary>
	public bool DefenceLine { get; init; }

	/// <summary>The speed of the players placing themselves can be held back.</summary>
	public bool OffBallPace { get; init; }

	/// <summary>The forwards can be made runners (mode 0x0F).</summary>
	public bool ForwardRuns { get; init; }

	/// <summary>The fill speed of the shot gauge can be slowed (the player state dispatch is found).</summary>
	public bool ShotGauge { get; init; }

	/// <summary>The ball push (R1 three times, right stick) can be added (the pad reader, the stick tables and the dribble relay are found).</summary>
	public bool BallPush { get; init; }

	/// <summary>The manual shots can be added (the aim function's last step, the angle-to-point function and the stick table are found).</summary>
	public bool ManualShots { get; init; }

	/// <summary>The delay before the ball carrier's next dribbling stride can be shortened (the stride gate's two immediates are found).</summary>
	public bool StrideWindow { get; init; }

	/// <summary>The curl step of the ball's flight can be lowered (its signature is found).</summary>
	public bool StrongerCurve { get; init; }

	/// <summary>The free kick power can be raised (the shot sites are found).</summary>
	public bool FreeKickPower { get; init; }

	/// <summary>The computer's dribble touches can leave the 8 directions (the kick relay, the pads' players and the angle-to-point function are found).</summary>
	public bool AiDribble { get; init; }

	/// <summary>The referee table can be rewritten (its first record is found, the menu referees carry their ids).</summary>
	public bool RefereeLadder { get; init; }

	/// <summary>The dice of the box rule are found and the referee table can be rewritten (the box cut also writes the referees' box bytes).</summary>
	public bool RefereeBoxCut { get; init; }

	/// <summary>The card decision of the foul function and the data it reads are found.</summary>
	public bool PenaltyYellow { get; init; }

	/// <summary>The ground passes can be curved (the rolling ball's code, the pass kick, the kick function and the curl write are found, and the flag byte is zero padding).</summary>
	public bool GroundPassCurve { get; init; }

	/// <summary>The competition match's substitution limit is found.</summary>
	public bool FiveSubstitutions { get; init; }

	/// <summary>The energy drain's scaling of a loss is found.</summary>
	public bool FastTiring { get; init; }

	/// <summary>The ground pass code's direction call before its kick is found.</summary>
	public bool GroundPassLift { get; init; }

	/// <summary>The counter-run gate is found.</summary>
	public bool CounterRuns { get; init; }

	/// <summary>The low-shot chooser and the shot code's calls of it are found.</summary>
	public bool InsideFootShots { get; init; }

	/// <summary>The place setter and the match data of the box rush are found.</summary>
	public bool BoxRush { get; init; }

	/// <summary>The stride's frame-10 gate, its jump table and the fallback path's turn threshold are found.</summary>
	public bool StrideTurns { get; init; }

	/// <summary>The ball push, the carrier byte, the player array, the human team scores and a free state are found.</summary>
	public bool StickSkills { get; init; }

	/// <summary>The stat-to-chance function and its 106 + 3 balance calls are found.</summary>
	public bool BodyBalance { get; init; }
	public bool CornerBox { get; init; }

	/// <summary>The computer's buttons-to-action function, the carrier byte, the ball, random_below and the active strategies are found.</summary>
	public bool CounterLongBall { get; init; }

	/// <summary>The game's hit-by-the-ball reaction, start_fall, injury_roll and its follow-up, the injury and contact cells and the match stats are found.</summary>
	public bool BallHit { get; init; }

	/// <summary>The game's handball check, the touch bone and restart state bytes, in_penalty_box and the handball foul are found.</summary>
	public bool Handball { get; init; }

	/// <summary>The keeper's "go for the ball" test and its four time constants are found.</summary>
	public bool KeeperExit { get; init; }

	/// <summary>pick_extra_chasers' distance test and the active strategies are found.</summary>
	public bool PressingStrategy { get; init; }

	/// <summary>The per-frame update of the frames since the last ball event is found (and the handball, for the lenient handball).</summary>
	public bool HandballLenient { get; init; }

	/// <summary>The breath can be added (the sprint gauge update, the dispatch, the off-ball pace sites, the HUD update and the HUD sprite functions are found).</summary>
	public bool Breath { get; init; }

	/// <summary>The cramps can be added (the breath's and the ball hit's sites, and the sprint gauge's clamp, are found).</summary>
	public bool Cramps { get; init; }

	/// <summary>The gentler headers can be added (the trajectory prediction call of the kick function is found).</summary>
	public bool HeaderRise { get; init; }

	/// <summary>The pressing speed can be set (the target speed of the pressing state is found).</summary>
	public bool PressSpeed { get; init; }

	/// <summary>The header passes can be lowered (their call of the kick function is found).</summary>
	public bool HeaderPass { get; init; }

	/// <summary>The per-frame update, the ball's slot, the three KERNEL32 imports and the state are found (controller vibration).</summary>
	public bool Vibration { get; init; }

	/// <summary>The pass direction can be locked (the ground pass handler and its two reads of the stick are found).</summary>
	public bool PassAimLock { get; init; }

	/// <summary>The cross gauge can be added (the cross start, its three calls and the power computation are found).</summary>
	public bool CrossGauge { get; init; }

	/// <summary>The passes by the stats and the lofted through ball can be added (the ground pass code's direction draws, speed, point and spin are found).</summary>
	public bool PassStats { get; init; }

	/// <summary>The central players can be placed wider (the two base target routines and their role adjustment are found).</summary>
	public bool CentralWidth { get; init; }

	/// <summary>The defence can be tightened (the central width sites and the marking mode's call are found).</summary>
	public bool DefenceWidth { get; init; }

	public bool PassPowerGauges { get; init; }

	public bool AnyFix => KeeperExit || ManualShots || DefenceWidth || CentralWidth || PassPowerGauges || Display || FreeDirection || CloseDribble || SkipIntro || FreeKick || ShotPower || Spread || SpeedGap || SprintTurn || Tackle || LoftedAim || PassLead || StickDeadZone || CarrierTurn || AccelerationGap || DefenceLine || OffBallPace || ForwardRuns || ShotGauge || BallPush || CrossGauge || PassStats || StrideWindow || StrongerCurve || FreeKickPower || AiDribble || RefereeLadder || RefereeBoxCut || PenaltyYellow || GroundPassCurve || FiveSubstitutions || FastTiring || GroundPassLift || BoxRush || StrideTurns || StickSkills || BodyBalance || CounterLongBall || BallHit || Handball || PressingStrategy || Breath || Cramps || HeaderRise || PressSpeed || CornerBox || HeaderPass || Vibration || PassAimLock || CounterRuns || InsideFootShots;
}

public sealed class PatchException(IReadOnlyList<string> problems)
	: Exception(Loc.T("Error.UnsupportedExe", string.Join(" ; ", problems)))
{
	public IReadOnlyList<string> Problems { get; } = problems;
}

/// <summary>
/// Builds a patched copy of a PES6.exe. Locations are found by signature (see <see cref="ExeLocator"/>),
/// so any build with the same game code can be patched; nothing is produced if a location is missing.
/// </summary>
public static class ExePatcher
{
	/// <summary>SHA-256 of the builds tested in game.</summary>
	public static readonly IReadOnlySet<string> ValidatedSha256 = new HashSet<string>
	{
		"3FE13850C933C85385F3FB5C45977D2DAA860D1FC03E95E97BE9F4FC24D81382",
	};

	public static string Sha256(byte[] exe) => Convert.ToHexString(SHA256.HashData(exe));

	/// <summary>Text for Kitserver's font: accents removed, other non-ASCII characters dropped.</summary>
	internal static string Ascii(string text) =>
		new([.. text.Normalize(System.Text.NormalizationForm.FormD).Where(c => c < 128)]);

	public static ExeReport Analyze(byte[] exe)
	{
		string hash = Sha256(exe);
		try
		{
			var (display, direction, dribble, intro, freeKick, shot, patched, problems) = ExeLocator.Locate(exe);
			return new ExeReport(hash, ValidatedSha256.Contains(hash), patched || new PeImage(exe).Named(".passbar") != null, display != null, direction != null, problems)
			{
				CloseDribble = dribble != null,
				SkipIntro = intro != null,
				FreeKick = freeKick != null,
				ShotPower = shot != null,
				Spread = ExeLocator.LocateSpread(exe) != null,
				SpeedGap = ExeLocator.LocateSpeed(exe) != null,
				SprintTurn = dribble != null && ExeLocator.LocateSprintTurn(exe) != null,
				Tackle = ExeLocator.LocateTackle(exe) != null,
				LoftedAim = ExeLocator.LocateLoftedAim(exe) != null,
				PassLead = ExeLocator.LocatePassLead(exe) != null,
				StickDeadZone = ExeLocator.LocateStickDeadZone(exe) != null,
				CarrierTurn = ExeLocator.LocateCarrierTurn(exe) != null,
				StrideWindow = ExeLocator.LocateStrideWindow(exe) != null,
				StrongerCurve = shot != null && ExeLocator.LocateShotCurve(exe, shot.KickCall) != null,
				FreeKickPower = shot != null,
				AiDribble = dribble is { PadPlayers: not 0, AnglePoint: not 0 },
				RefereeLadder = ExeLocator.LocateReferees(exe) != null,
				RefereeBoxCut = ExeLocator.LocateBoxCut(exe) != null && ExeLocator.LocateReferees(exe) != null,
				PenaltyYellow = ExeLocator.LocatePenaltyYellow(exe) != null,
				GroundPassCurve = ExeLocator.LocateGroundPassCurve(exe) != null,
				FiveSubstitutions = ExeLocator.LocateSubstitutions(exe) != null,
				FastTiring = ExeLocator.LocateFastTiring(exe) != null,
				GroundPassLift = ExeLocator.LocateGroundPassLift(exe) != null,
				BoxRush = ExeLocator.LocateBoxRush(exe) != null,
				CounterRuns = ExeLocator.LocateCounterRuns(exe) != null,
				InsideFootShots = ExeLocator.LocateInsideFootShots(exe) != null,
				StrideTurns = ExeLocator.LocateStrideTurns(exe) != null,
				StickSkills = ExeLocator.LocateStickSkills(exe) != null,
				BodyBalance = ExeLocator.LocateBodyBalance(exe) != null,
				CounterLongBall = ExeLocator.LocateCounterLongBall(exe) != null,
				BallHit = ExeLocator.LocateBallHit(exe) != null,
				Handball = ExeLocator.LocateHandball(exe) != null,
				PressingStrategy = ExeLocator.LocatePressingStrategy(exe) != null,
				KeeperExit = ExeLocator.LocateKeeperExit(exe) != null,
				HandballLenient = ExeLocator.LocateHandball(exe) != null && ExeLocator.LocateHandballLenient(exe) != null,
				Breath = ExeLocator.LocateBreath(exe) != null,
				Cramps = ExeLocator.LocateCramps(exe) != null,
				HeaderRise = ExeLocator.LocateHeaderRise(exe) != null,
				PressSpeed = ExeLocator.LocatePressSpeed(exe) != null,
				CornerBox = ExeLocator.LocateCornerBox(exe) != null,
				HeaderPass = ExeLocator.LocateHeaderPass(exe) != null,
				Vibration = ExeLocator.LocateVibration(exe) != null,
				PassAimLock = ExeLocator.LocatePassAimLock(exe) != null,
				AccelerationGap = ExeLocator.LocateAcceleration(exe) != null,
				PassPowerGauges = ExeLocator.LocatePassGauges(exe) != null,
				DefenceLine = ExeLocator.LocateDefenceLine(exe) != null,
				OffBallPace = ExeLocator.LocateOffBallPace(exe) != null,
				ForwardRuns = ExeLocator.LocateForwardRuns(exe) != null,
				BallPush = shot != null && ExeLocator.LocateBallPush(exe) != null,
				CrossGauge = ExeLocator.LocateCrossGauge(exe) != null,
				PassStats = ExeLocator.LocatePassStats(exe) != null,
				CentralWidth = ExeLocator.LocateCentralWidth(exe) != null,
				DefenceWidth = ExeLocator.LocateCentralWidth(exe) != null && ExeLocator.LocateDefenceWidth(exe) != null,
				ShotGauge = ExeLocator.LocateShotGauge(exe) != null,
				ManualShots = ExeLocator.LocateManualShot(exe) != null,
			};
		}
		catch (InvalidDataException ex)
		{
			return new ExeReport(hash, false, false, false, false, [ex.Message]);
		}
	}

	/// <summary>An unpatched exe where at least one fix (display, free direction, close dribbling) can be applied.</summary>
	public static bool IsSupported(byte[] exe) => Analyze(exe) is { AlreadyPatched: false } r && r.AnyFix;

	/// <summary>Returns a patched copy of <paramref name="original"/>.</summary>
	public static byte[] Build(byte[] original, PatchOptions options) => Build(original, options, avoidNemesis: true);

	/// <summary><paramref name="avoidNemesis"/> false: the cave layout of the builds before 1.31 (tests against the exes validated in game).</summary>
	internal static byte[] Build(byte[] original, PatchOptions options, bool avoidNemesis)
	{
		if (options.Half is < 256 or > 2048) throw new ArgumentOutOfRangeException(nameof(options), Loc.T("Error.HalfOutOfRange"));

		var image = new PeImage((byte[])original.Clone());
		var (display, direction, dribble, intro, freeKick, shot, patched, problems) = ExeLocator.Locate(original);
		if (patched) throw new InvalidOperationException(Loc.T("Error.AlreadyPatched"));
		if (options.Display && display == null) throw new PatchException(problems);
		if (options.FreeDirection && direction == null) throw new PatchException(problems);
		if (options.CloseDribble && dribble == null) throw new PatchException(problems);
		if (options.AiDribble && dribble is not { PadPlayers: not 0, AnglePoint: not 0 })
			throw new PatchException(dribble == null ? problems : [Loc.T("Check.Location", Loc.T("Hook.AiDribble"), 0)]);
		if (options.SkipIntro && intro == null) throw new PatchException(problems);
		if (options.FreeKick && freeKick == null) throw new PatchException(problems);
		if ((options.ShotPower < 100 || options.ShotAccuracy < 100 || options.SuperShot > 0 || options.BallPush) && shot == null) throw new PatchException(problems);
		if (options.SuperShot != 0 && options.SuperShot is < PatchOptions.MinSuperShot or > PatchOptions.MaxSuperShot)
			throw new ArgumentOutOfRangeException(nameof(options), options.SuperShot, null);
		if (options.SuperShot != 0 && options.SuperShotSpeed is < PatchOptions.MinSuperShotSpeed or > PatchOptions.MaxSuperShotSpeed)
			throw new ArgumentOutOfRangeException(nameof(options), options.SuperShotSpeed, null);
		if (options.SuperShot != 0 && options.SuperShotWeight is < PatchOptions.MinSuperShotWeight or > PatchOptions.MaxSuperShotWeight)
			throw new ArgumentOutOfRangeException(nameof(options), options.SuperShotWeight, null);
		if (options.SuperShot != 0 && options.SuperShotWeight > 0 && options.SuperShotStar is < PatchOptions.MinSuperShotStar or > PatchOptions.MaxSuperShotStar)
			throw new ArgumentOutOfRangeException(nameof(options), options.SuperShotStar, null);
		if (options.SuperShot != 0 && options.SuperShotWeight > 0 && freeKick == null) throw new PatchException(problems);
		if (options.ShotPower is < PatchOptions.MinShotPower or > PatchOptions.MaxShotPower)
			throw new ArgumentOutOfRangeException(nameof(options), options.ShotPower, null);
		if (options.ShotAccuracy is < PatchOptions.MinShotAccuracy or > PatchOptions.MaxShotAccuracy)
			throw new ArgumentOutOfRangeException(nameof(options), options.ShotAccuracy, null);

		var plan = new List<(int Va, byte[] Bytes)>();
		var caves = new CaveAllocator(image, avoidNemesis);
		int Cave(int size) => caves.Allocate(size) is var at and not 0 ? at : throw new PatchException([Loc.T("Check.HookCave", size + " bytes")]);

		if (options.Display) PlanDisplay(display!, options.Half, plan, Cave);

		// free stick direction, and a lower turn threshold (45 -> ~17 degrees) for the running state
		if (options.FreeDirection)
		{
			var hook = CodeCaves.FreeDirection(Cave(CodeCaves.FreeDirectionSize), direction!);
			if (hook.CaveBytes.Length != CodeCaves.FreeDirectionSize) throw new InvalidOperationException("Added code size does not match its reserved space.");
			plan.Add((hook.Cave, hook.CaveBytes));
			plan.Add((hook.Entry, hook.EntryBytes));
			plan.Add((direction!.TurnThreshold + 3, [0x0C]));
		}

		// ball kick relay (allocated last, so the other caves stay where they were): the free direction
		// also covers the dribble touch rounded to 22.5 degrees; close dribbling shortens the touches; the AI's
		// touches leave the 8 directions
		bool dribbleDirection = options.FreeDirection && dribble != null;
		bool strengthKey = options.CloseDribble && options.CloseDribbleStrengthDebug;
		if (options.CloseDribble && options.CloseDribbleStrength is < PatchOptions.MinCloseDribbleStrength or > PatchOptions.MaxCloseDribbleStrength)
			throw new ArgumentOutOfRangeException(nameof(options), options.CloseDribbleStrength, null);
		if (strengthKey && freeKick == null) throw new PatchException(problems);
		if (dribbleDirection || options.CloseDribble || options.AiDribble)
		{
			int size = CodeCaves.KickRelaySize(dribbleDirection, options.CloseDribble, strengthKey, dribble!.StickTable != 0 && dribble.PadBase != 0, options.AiDribble);
			int relayCave = Cave(size);
			int switchSetUp = 0;
			if (options.CloseDribble)
			{
				// F1 switch with a Kitserver message; its state lives in the last 16 bytes of .rdata
				if (options.CloseDribbleMessage)
				{
					string on = Ascii(Loc.T("Overlay.CloseDribbleOn")), off = Ascii(Loc.T("Overlay.CloseDribbleOff"));
					int messageSize = CodeCaves.SwitchMessage(0, dribble!, on, off).Length;
					switchSetUp = Cave(messageSize);
					plan.Add((switchSetUp, CodeCaves.SwitchMessage(switchSetUp, dribble!, on, off)));
				}
				else
				{
					var silent = CodeCaves.SwitchSetUpSilent(dribble!);
					switchSetUp = Cave(silent.Length);
					plan.Add((switchSetUp, silent));
				}
				image.MakeWritable(image.SectionOf(dribble!.SwitchState)!);
			}
			var hook = CodeCaves.KickRelay(relayCave, dribble!, dribbleDirection ? direction : null, options.CloseDribble, switchSetUp,
				options.CloseDribbleStrength, strengthKey ? CodeCaves.CloseDribbleStrengthAddress(freeKick!) : 0, options.AiDribble);
			if (hook.CaveBytes.Length != size) throw new InvalidOperationException("Added code size does not match its reserved space.");
			plan.Add((hook.Cave, hook.CaveBytes));
			plan.Add((hook.Entry, hook.EntryBytes));
		}

		// intro: the movie and logo skip paths are always taken (je -> nop nop)
		if (options.SkipIntro)
			foreach (int jump in intro!.Jumps) plan.Add((jump, [0x90, 0x90]));

		// test keys (F2: free kick weight, F3: shot power, F4: shot aim error), shown through Kitserver; their texts sit
		// in caves of their own (too large to share one with the code), their state with the free kick one
		bool freeKickKey = options.FreeKick && options.FreeKickDebug, shotKey = options.ShotPower < 100 && options.ShotPowerDebug,
			accuracyKey = options.ShotAccuracy < 100 && options.ShotAccuracyDebug, spreadKey = options.Spread > 0 && options.SpreadDebug,
			speedKey = options.SpeedGap != 100 && options.SpeedGapDebug, sprintKey = options.SprintTurn > 0 && options.SprintTurnDebug,
			tackleKey = options.Tackle != 100 && options.TackleDebug,
			passLeadKey = options.PassLead < 100 && options.PassLeadDebug,
			superShotKey = options.SuperShot > 0 && options.SuperShotDebug;
		if ((freeKickKey || shotKey || accuracyKey || spreadKey || speedKey || sprintKey || tackleKey || passLeadKey || strengthKey || superShotKey) && freeKick == null) throw new PatchException(problems);
		var keys = new List<CodeCaves.TestKey>();
		(int Texts, int Stride) KeyTexts(int max, string key, int step = CodeCaves.TestKeyStep)
		{
			var (blob, stride) = CodeCaves.TestKeyTexts([.. Enumerable.Range(0, max / step + 1)
				.Select(k => Ascii(Loc.T(key, k * step)))]);
			int at = Cave(blob.Length);
			plan.Add((at, blob));
			return (at, stride);
		}
		if (freeKickKey)
		{
			var (texts, stride) = KeyTexts(PatchOptions.MaxFreeKickWeight, "Overlay.FreeKickWeight");
			keys.Add(CodeCaves.FreeKickWeightTestKey(options.FreeKickWeight, texts, stride));
		}
		if (shotKey)
		{
			var (texts, stride) = KeyTexts(PatchOptions.MaxShotPower, "Overlay.ShotPower");
			keys.Add(CodeCaves.ShotPowerTestKey(options.ShotPower, texts, stride));
		}
		if (accuracyKey)
		{
			var (texts, stride) = KeyTexts(PatchOptions.MaxShotAccuracy, "Overlay.ShotAccuracy");
			keys.Add(CodeCaves.ShotAccuracyTestKey(options.ShotAccuracy, texts, stride));
		}
		if (spreadKey)
		{
			var (texts, stride) = KeyTexts(PatchOptions.MaxSpread, "Overlay.Spread");
			keys.Add(CodeCaves.SpreadTestKey(options.Spread, texts, stride));
		}
		if (speedKey)
		{
			var (texts, stride) = KeyTexts(PatchOptions.MaxSpeedGap, "Overlay.SpeedGap", CodeCaves.SpeedGapStep);
			keys.Add(CodeCaves.SpeedGapTestKey(options.SpeedGap, texts, stride));
		}
		if (sprintKey)
		{
			var (texts, stride) = KeyTexts(PatchOptions.MaxSprintTurn, "Overlay.SprintTurn", CodeCaves.SprintTurnStep);
			keys.Add(CodeCaves.SprintTurnTestKey(options.SprintTurn, texts, stride));
		}
		if (tackleKey)
		{
			var (texts, stride) = KeyTexts(PatchOptions.MaxTackle, "Overlay.Tackle", CodeCaves.TackleStep);
			keys.Add(CodeCaves.TackleTestKey(options.Tackle, texts, stride));
		}
		if (passLeadKey)
		{
			var (texts, stride) = KeyTexts(PatchOptions.MaxPassLead, "Overlay.PassLead");
			keys.Add(CodeCaves.PassLeadTestKey(options.PassLead, texts, stride));
		}
		if (strengthKey)
		{
			var (texts, stride) = KeyTexts(PatchOptions.MaxCloseDribbleStrength, "Overlay.CloseDribbleStrength", CodeCaves.CloseDribbleStrengthStep);
			keys.Add(CodeCaves.CloseDribbleStrengthTestKey(options.CloseDribbleStrength, texts, stride));
		}
		if (superShotKey)
		{
			var (texts, stride) = KeyTexts(PatchOptions.MaxSuperShot, "Overlay.SuperShot", CodeCaves.SuperShotStep);
			keys.Add(CodeCaves.SuperShotTestKey(options.SuperShot, texts, stride));
		}
		int testKeysSetUp = 0;
		if (keys.Count > 0)
		{
			testKeysSetUp = Cave(CodeCaves.TestKeys(0, freeKick!, keys).Length);
			plan.Add((testKeysSetUp, CodeCaves.TestKeys(testKeysSetUp, freeKick!, keys)));
			image.MakeWritable(image.SectionOf(freeKick!.State)!);
		}

		// free kicks: heavier ball after a free kick shot; its state lives in the end of .rdata
		bool shots = options.ShotPower < 100 || options.ShotAccuracy < 100 || options.FreeKickPower;   // the free kick power needs the set piece flag these hooks write
		bool superShot = options.SuperShot > 0;
		bool tackle = options.Tackle != 100;
		var humans = shots || superShot || tackle || options.BallPush ? shot : null;   // human teams learnt at the kick function's entry
		bool superWeight = superShot && options.SuperShotWeight > 0;
		var superFix = superShot
			? new CodeCaves.SuperShotFix(options.SuperShotSpeed, options.SuperShot, superShotKey ? CodeCaves.SuperShotStateAddress(freeKick!) : 0,
				superWeight ? options.SuperShotWeight : 0, options.SuperShotStar, superWeight ? CodeCaves.SuperShotHeavyAddress(freeKick!) : 0)
			: null;
		if (superShot) image.MakeWritable(image.SectionOf(shot!.HumanScores)!);
		int freeKickShotReturn = 0;
		if (options.FreeKick)
		{
			if (options.FreeKickWeight is < PatchOptions.MinFreeKickWeight or > PatchOptions.MaxFreeKickWeight)
				throw new ArgumentOutOfRangeException(nameof(options), options.FreeKickWeight, null);
			float unit = image.ReadFloat(freeKick!.Weight) / 100f;
			int size = CodeCaves.FreeKick(0, freeKick, unit, options.FreeKickWeight, testKeysSetUp, humans, superFix).Cave.Length;
			int at = Cave(size);
			var (cave, entries, shotReturn) = CodeCaves.FreeKick(at, freeKick, unit, options.FreeKickWeight, testKeysSetUp, humans, superFix);
			plan.Add((at, cave));
			plan.AddRange(entries);
			image.MakeWritable(image.SectionOf(freeKick.State)!);
			freeKickShotReturn = shotReturn;
		}
		else if (keys.Count > 0 || humans != null)
		{
			// without the free kick hook at the kick function's entry, the test keys and human teams get one of their own
			int kickEntry = humans?.KickEntry ?? freeKick!.KickEntry;
			var testKeys = keys.Count > 0 ? freeKick : null;
			var hook = CodeCaves.KickEntryExtras(0, kickEntry, testKeys, testKeysSetUp, humans, superFix);
			hook = CodeCaves.KickEntryExtras(Cave(hook.CaveBytes.Length), kickEntry, testKeys, testKeysSetUp, humans, superFix);
			plan.Add((hook.Cave, hook.CaveBytes));
			plan.Add((hook.Entry, hook.EntryBytes));
		}

		// a star's super shot keeps extra weight while it flies: with the free kick fix the ball flight is already
		// hooked (above), otherwise it gets a hook of its own
		if (superWeight && !options.FreeKick)
		{
			float unit = image.ReadFloat(freeKick!.Weight) / 100f;
			int size = CodeCaves.SuperShotWeight(0, freeKick, unit, superFix!).CaveBytes.Length;
			var weight = CodeCaves.SuperShotWeight(Cave(size), freeKick, unit, superFix!);
			plan.Add((weight.Cave, weight.CaveBytes));
			plan.Add((weight.Entry, weight.EntryBytes));
			image.MakeWritable(image.SectionOf(freeKick.State)!);
		}

		// super shot: while L1 and a right shoulder are held, the lob decisions no longer see L1, so the shot keeps
		// the plain shot's animation and contact (the speed and height are set at the kick function's entry above)
		if (superShot)
		{
			var sites = ExeLocator.LocateLob(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.SuperShot"), 0)]);
			int flag = CodeCaves.LobFlagAddress(shot!);
			int size = CodeCaves.LobSuppression(0, sites, flag).Cave.Length;
			int at = Cave(size);
			var (cave, entries) = CodeCaves.LobSuppression(at, sites, flag);
			plan.Add((at, cave));
			plan.AddRange(entries);

			// and the shot's animation, chosen while L1 is held (a lob's), is chosen without it
			var decision = ExeLocator.LocateLobDecision(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.SuperShot"), 0)]);
			int wrapperSize = CodeCaves.LobDecisionWrappers(0, decision).Cave.Length;
			int wrapperAt = Cave(wrapperSize);
			var (wrappers, wrapperEntries) = CodeCaves.LobDecisionWrappers(wrapperAt, decision);
			plan.Add((wrapperAt, wrappers));
			plan.AddRange(wrapperEntries);
		}

		// shot power: scaled at the shot function's entry, free kicks excepted (the entry also keeps the direction
		// asked, for the accuracy)
		if (shots)
		{
			var testKeys = shotKey ? freeKick : null;
			int size = CodeCaves.ShotPower(0, shot!, options.ShotPower, freeKickShotReturn, testKeys).CaveBytes.Length;
			var hook = CodeCaves.ShotPower(Cave(size), shot!, options.ShotPower, freeKickShotReturn, testKeys);
			plan.Add((hook.Cave, hook.CaveBytes));
			plan.Add((hook.Entry, hook.EntryBytes));
			image.MakeWritable(image.SectionOf(shot!.HumanScores)!);
		}
		// shot accuracy: the random gap in direction and height reduced, for human teams, set pieces excepted
		int kickTarget = shot?.KickEntry ?? 0;   // where the shot function's kick call goes, for the hooks chained on it
		if (options.ShotAccuracy < 100)
		{
			var testKeys = accuracyKey ? freeKick : null;
			if (options.LobPower is < PatchOptions.MinLobPower or > PatchOptions.MaxLobPower) throw new ArgumentOutOfRangeException(nameof(options), options.LobPower, null);
			var accuracy = CodeCaves.ShotAccuracy(0, shot!, options.ShotAccuracy, testKeys, options.LobPower);
			accuracy = CodeCaves.ShotAccuracy(Cave(accuracy.CaveBytes.Length), shot!, options.ShotAccuracy, testKeys, options.LobPower);
			plan.Add((accuracy.Cave, accuracy.CaveBytes));
			plan.Add((accuracy.Entry, accuracy.EntryBytes));
			kickTarget = accuracy.Cave;
		}

		// free kick power: set piece shots leave faster for a strong shooter; chained on the kick call, before the accuracy cave
		if (options.FreeKickPower)
		{
			if (shot == null) throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.FreeKickPower"), 0)]);
			var power = CodeCaves.FreeKickPower(0, shot, kickTarget);
			power = CodeCaves.FreeKickPower(Cave(power.CaveBytes.Length), shot, kickTarget);
			plan.Add((power.Cave, power.CaveBytes));
			plan.Add((power.Entry, power.EntryBytes));
		}

		// team spread: targets of the players placing themselves moved away from their team's centre, across the pitch
		if (options.Spread > 0)
		{
			if (options.Spread is < PatchOptions.MinSpread or > PatchOptions.MaxSpread) throw new ArgumentOutOfRangeException(nameof(options), options.Spread, null);
			var sites = ExeLocator.LocateSpread(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.Spread"), 0)]);
			var testKeys = spreadKey ? freeKick : null;
			var spread = CodeCaves.Spread(0, sites, options.Spread, testKeys);
			spread = CodeCaves.Spread(Cave(spread.CaveBytes.Length), sites, options.Spread, testKeys);
			plan.Add((spread.Cave, spread.CaveBytes));
			plan.Add((spread.Entry, spread.EntryBytes));
		}

		// top speed gap: each player's maximum running speed follows the top speed stat more
		if (options.SpeedGap != 100)
		{
			if (options.SpeedGap is < PatchOptions.MinSpeedGap or > PatchOptions.MaxSpeedGap) throw new ArgumentOutOfRangeException(nameof(options), options.SpeedGap, null);
			var sites = ExeLocator.LocateSpeed(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.Speed"), 0)]);
			var testKeys = speedKey ? freeKick : null;
			var speed = CodeCaves.Speed(0, sites, options.SpeedGap, testKeys);
			speed = CodeCaves.Speed(Cave(speed.CaveBytes.Length), sites, options.SpeedGap, testKeys);
			plan.Add((speed.Cave, speed.CaveBytes));
			plan.Add((speed.Entry, speed.EntryBytes));
		}

		// sprint turns: the ball may turn further per sprint touch for good dribblers, the player leaves with it at
		// either foot's touch, and from 45 degrees the turning animation plays
		if (options.SprintTurn > 0)
		{
			if (options.SprintTurn is < PatchOptions.MinSprintTurn or > PatchOptions.MaxSprintTurn)
				throw new ArgumentOutOfRangeException(nameof(options), options.SprintTurn, null);
			var sites = (dribble != null ? ExeLocator.LocateSprintTurn(original) : null)
				?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.SprintTurn"), 0)]);
			var testKeys = sprintKey ? freeKick : null;
			var limit = CodeCaves.SprintTurnLimit(0, sites, dribble!.DribbleAccuracy, options.SprintTurn, testKeys);
			limit = CodeCaves.SprintTurnLimit(Cave(limit.CaveBytes.Length), sites, dribble.DribbleAccuracy, options.SprintTurn, testKeys);
			Hook Touch(int site, byte[] replaced)
			{
				var size = CodeCaves.SprintTouch(0, site, replaced, sites.Ball).CaveBytes.Length;
				return CodeCaves.SprintTouch(Cave(size), site, replaced, sites.Ball);
			}
			var touch = Touch(sites.Touch, CodeCaves.SprintTouchBytes);
			var other = Touch(sites.OtherTouch, CodeCaves.SprintOtherTouchBytes);
			foreach (var hook in new[] { limit, touch, other }) { plan.Add((hook.Cave, hook.CaveBytes)); plan.Add((hook.Entry, hook.EntryBytes)); }
			plan.Add((sites.Animation, [CodeCaves.SprintTurnAnimationAngle]));
		}

		// loose ball reach: a player of a human team going for a loose ball (state 27) tries to take it from further (the reach test and the
		// attempt's own distance limit); the AI keeps the game's reach. With F8, the hook reads the percent at run time.
		// Without the human teams (an exe where the shot sites are not found), both teams get it, as before 1.27.
		if (tackle)
		{
			if (options.Tackle is < PatchOptions.MinTackle or > PatchOptions.MaxTackle) throw new ArgumentOutOfRangeException(nameof(options), options.Tackle, null);
			if (options.TackleAi is < PatchOptions.MinTackle or > PatchOptions.MaxTackle) throw new ArgumentOutOfRangeException(nameof(options), options.TackleAi, null);
			var sites = ExeLocator.LocateTackle(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.Tackle"), 0)]);
			if (tackleKey || humans != null)
			{
				int state = tackleKey ? CodeCaves.TackleStateAddress(freeKick!) : 0;
				var hook = CodeCaves.Tackle(0, sites, options.Tackle, state, humans, options.TackleAi);
				hook = CodeCaves.Tackle(Cave(hook.CaveBytes.Length), sites, options.Tackle, state, humans, options.TackleAi);
				plan.Add((hook.Cave, hook.CaveBytes));
				plan.Add((hook.Entry, hook.EntryBytes));
			}
			else
			{
				var (range, parameter) = CodeCaves.TackleValues(options.Tackle);
				plan.Add((sites.Range + 2, BitConverter.GetBytes(range)));
				plan.Add((sites.Range + 9, [parameter]));
			}
		}

		// lofted pass aim: the distance wanted follows the square of the gauge (a short press aims nearer, the same
		// maximum), and the receiver is looked for within 22.5 degrees of the stick instead of 45
		if (options.LoftedAim)
		{
			var sites = ExeLocator.LocateLoftedAim(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.LoftedAim"), 0)]);
			plan.Add((sites.Gauge, CodeCaves.LoftedGaugeSquare));
			plan.Add((sites.Angle, [CodeCaves.LoftedAngle]));
		}


		// quicker strides with the ball: the wait before the next dribbling stride (the one that reads the stick) is shortened
		if (options.StrideWindow)
		{
			var sites = ExeLocator.LocateStrideWindow(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.StrideWindow"), 0)]);
			plan.Add((sites.Shift, [CodeCaves.StrideWindowShift]));
			plan.Add((sites.Base, [CodeCaves.StrideWindowBase]));
		}

		// referees ranked from soft to strict: foul values and card lines of the ten menu referees, written in the data (see RefereeLadder)
		if (options.RefereeLadder)
		{
			var sites = ExeLocator.LocateReferees(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.RefereeLadder"), 0)]);
			RefereeLadder.Plan(sites, plan);
		}

		// acceleration gap: the acceleration stat's part of every acceleration time is divided by 5 instead of 10 (x 2; x 4
		// made the times of the best players negative: they crossed the pitch at once)
		if (options.AccelerationGap)
		{
			var sites = ExeLocator.LocateAcceleration(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.AccelerationGap"), 0)]);
			foreach (int shift in sites.Shifts) plan.Add((shift, [CodeCaves.AccelerationGapShift]));
		}

		// defensive line: the game drops every team's line by a fixed 2560 units, in both halves of the pitch; taking it off
		// brings the back line up (it still stays behind the ball)
		if (options.DefenceLine > 0)
		{
			if (options.DefenceLine is < PatchOptions.MinDefenceLine or > PatchOptions.MaxDefenceLine) throw new ArgumentOutOfRangeException(nameof(options), options.DefenceLine, null);
			var sites = ExeLocator.LocateDefenceLine(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.DefenceLine"), 0)]);
			int drop = CodeCaves.DefenceLineDrop(options.DefenceLine);
			plan.Add((sites.OwnHalf, BitConverter.GetBytes(-drop)));
			plan.Add((sites.OtherHalf, BitConverter.GetBytes(drop)));
		}

		// forwards as runners: the runner picker leaves at once for roles 24 and over; a cave takes them as the runner
		if (options.ForwardRuns)
		{
			var sites = ExeLocator.LocateForwardRuns(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.ForwardRuns"), 0)]);
			var hook = CodeCaves.ForwardRuns(Cave(CodeCaves.ForwardRunsSize), sites);
			plan.Add((hook.Cave, hook.CaveBytes));
			plan.Add((hook.Entry, hook.EntryBytes));
		}

		// ball push: R1 three times or the right stick pushed to the edge arms a push of the next touch of a human team (pad half, at the
		// pad reader's entry; touch half, at the dribble relay's call of the kick function); its state lives in the end of .rdata
		int ballPushPad = 0, ballPushPadSize = 0;
		if (options.BallPush)
		{
			var sites = ExeLocator.LocateBallPush(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.BallPush"), 0)]);
			var pad = CodeCaves.BallPushPad(0, sites);
			var touch = CodeCaves.BallPushTouch(0, sites, shot!);
			pad = CodeCaves.BallPushPad(Cave(pad.CaveBytes.Length), sites);
			touch = CodeCaves.BallPushTouch(Cave(touch.CaveBytes.Length), sites, shot!);
			plan.Add((pad.Cave, pad.CaveBytes));
			(ballPushPad, ballPushPadSize) = (pad.Cave, pad.CaveBytes.Length);
			plan.Add((touch.Cave, touch.CaveBytes));
			plan.Add((pad.Entry, pad.EntryBytes));
			plan.Add((touch.Entry, touch.EntryBytes));
			image.MakeWritable(image.SectionOf(sites.State)!);
		}

		// shot gauge: its fill is slowed at the start of the player state dispatch (with the pass gauges, their dispatch cave does it)
		if (options.ShotGaugeSpeed < 100)
		{
			if (options.ShotGaugeSpeed < PatchOptions.MinShotGaugeSpeed) throw new ArgumentOutOfRangeException(nameof(options), options.ShotGaugeSpeed, null);
			var sites = ExeLocator.LocateShotGauge(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.ShotGauge"), 0)]);
			if (!options.PassPowerGauges)
			{
				var hook = CodeCaves.ShotGaugeSlowdown(Cave(CodeCaves.ShotGaugeSlowdown(0, sites, options.ShotGaugeSpeed).CaveBytes.Length), sites, options.ShotGaugeSpeed);
				plan.Add((hook.Cave, hook.CaveBytes));
				plan.Add((hook.Entry, hook.EntryBytes));
			}
		}
		else if (options.ShotGaugeSpeed > PatchOptions.MaxShotGaugeSpeed) throw new ArgumentOutOfRangeException(nameof(options), options.ShotGaugeSpeed, null);

		// analog stick dead zone: each axis is zeroed near the centre; a smaller zone lets a stick held near an axis
		// steer instead of snapping onto it
		if (options.StickDeadZone != PatchOptions.GameStickDeadZone)
		{
			if (options.StickDeadZone is < PatchOptions.MinStickDeadZone or > PatchOptions.MaxStickDeadZone) throw new ArgumentOutOfRangeException(nameof(options), options.StickDeadZone, null);
			var sites = ExeLocator.LocateStickDeadZone(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.StickDeadZone"), 0)]);
			byte limit = CodeCaves.StickDeadZoneLimit(options.StickDeadZone);
			foreach (int site in sites.Limits) plan.Add((site, [limit]));
			// with the smaller zone, a slight push sent the corner, free kick and goal kick aims turning at full speed
			foreach (var (site, goalKick) in sites.Aims.Select(s => (s, false)).Concat(sites.GoalKickAims.Select(s => (s, true))))
			{
				var aim = CodeCaves.SetPieceAim(Cave(CodeCaves.SetPieceAim(0, site, goalKick).CaveBytes.Length), site, goalKick);
				plan.Add((aim.Cave, aim.CaveBytes));
				plan.Add((aim.Entry, aim.EntryBytes));
			}
			// the same for the training free kick ball placement
			var placement = CodeCaves.BallPlacement(Cave(CodeCaves.BallPlacement(0, sites.Placement, sites.StickTable).CaveBytes.Length), sites.Placement, sites.StickTable);
			plan.Add((placement.Cave, placement.CaveBytes));
			plan.Add((placement.Entry, placement.EntryBytes));
			plan.Add((sites.PlusX, CodeCaves.BallPlacementPlus(image.ReadInt32(sites.PlusX + 3))));
			plan.Add((sites.PlusZ, CodeCaves.BallPlacementPlus(image.ReadInt32(sites.PlusZ + 3))));
		}

		// pass lead: the pass point is placed less far ahead of the receiver (through passes stay in play)
		if (options.PassLead < 100 && !options.PassPowerGauges)
		{
			if (options.PassLead < PatchOptions.MinPassLead) throw new ArgumentOutOfRangeException(nameof(options), options.PassLead, null);
			var sites = ExeLocator.LocatePassLead(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.PassLead"), 0)]);
			var testKeys = passLeadKey ? freeKick : null;
			int size = CodeCaves.PassLead(0, sites, options.PassLead, testKeys).Cave.Length;
			int at = Cave(size);
			var (cave, entries) = CodeCaves.PassLead(at, sites, options.PassLead, testKeys);
			plan.Add((at, cave));
			plan.AddRange(entries);
		}

		// off-ball pace (allocated last, so the other caves stay where they were): the players placing themselves no longer
		// sprint to a near place; the speed the running animation asks for, and the speed the run actions step towards,
		// are capped at 1.4 m/s plus a share of the distance to the place (the runs stay free)
		if (options.OffBallPace > 0)
		{
			if (options.OffBallPace is < PatchOptions.MinOffBallPace or > PatchOptions.MaxOffBallPace) throw new ArgumentOutOfRangeException(nameof(options), options.OffBallPace, null);
			var sites = ExeLocator.LocateOffBallPace(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.OffBallPace"), 0)]);
			var animation = CodeCaves.OffBallPaceAnimation(0, sites, options.OffBallPace);
			animation = CodeCaves.OffBallPaceAnimation(Cave(animation.CaveBytes.Length), sites, options.OffBallPace);
			var mover = CodeCaves.OffBallPaceMover(0, sites, options.OffBallPace);
			mover = CodeCaves.OffBallPaceMover(Cave(mover.CaveBytes.Length), sites, options.OffBallPace);
			foreach (var hook in new[] { animation, mover }) { plan.Add((hook.Cave, hook.CaveBytes)); plan.Add((hook.Entry, hook.EntryBytes)); }
		}

		// cross gauge (allocated after the other caves, so they stay where they were): hooked at the three calls of the cross start, the wait phase,
		// the power computation and the stat's cap; its state lives in the end of .rdata
		if (options.CrossGauge)
		{
			var sites = ExeLocator.LocateCrossGauge(original)
				?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.CrossGauge"), 0)]);
			CrossGauge.Plan(sites, options.CrossGaugeMs, plan, Cave);
			image.MakeWritable(image.SectionOf(sites.State)!);
		}

		// passes by the stats and the lofted through ball (allocated after the other caves, so they stay where they were): hooked at the two
		// direction draws of the ground pass code, its final speed, the through ball's point and the meeting point after the kick
		if (options.PassAccuracy || options.LoftedThrough)
		{
			var sites = ExeLocator.LocatePassStats(original)
				?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.PassStats"), 0)]);
			PassStats.Plan(image, sites, options, plan, Cave);
		}

		// wider central players (allocated last, so the other caves stay where they were): the call of the role adjustment in the two base target
		// routines (defending, attacking) goes through a cave that scales the target's z afterwards
		if (options.CentralWidth > 100)
		{
			var sites = ExeLocator.LocateCentralWidth(original)
				?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.CentralWidth"), 0)]);
			CentralWidth.Plan(sites, options, plan, Cave);
		}

		// tighter defence (allocated last, chained after the wider central players' cave on the defending base target's call)
		if (options.FullbackWidth < 100 || options.MarkingWidth < 100)
		{
			var width = ExeLocator.LocateCentralWidth(original)
				?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.DefenceWidth"), 0)]);
			var sites = ExeLocator.LocateDefenceWidth(original)
				?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.DefenceWidth"), 0)]);
			DefenceWidth.Plan(width, sites, options, plan, Cave);
		}

		// manual shots (allocated last): a human's shot takes the left stick's direction, in proportion, with no random error
		if (options.ManualShots > 0)
		{
			var sites = ExeLocator.LocateManualShot(original)
				?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.ManualShots"), 0)]);
			ManualShots.Plan(image, sites, options, plan, Cave);
		}
		else if (options.ManualShots < 0 || options.ManualShots > PatchOptions.MaxManualShots) throw new ArgumentOutOfRangeException(nameof(options), options.ManualShots, null);

		// carrier turn rate (allocated last): running with the ball, the player turns faster towards the ball (after a sharp touch, he no
		// longer runs on along his old line); the players without the ball keep the game's step (2026-12-02: with the step for everyone,
		// the pad's player without the ball changed direction too easily and left his marking)
		if (options.CarrierTurn > 0)
		{
			if (options.CarrierTurn is < PatchOptions.MinCarrierTurn or > PatchOptions.MaxCarrierTurn) throw new ArgumentOutOfRangeException(nameof(options), options.CarrierTurn, null);
			var sites = ExeLocator.LocateCarrierTurn(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.CarrierTurn"), 0)]);
			int step = CodeCaves.CarrierTurnStep(options.CarrierTurn);
			var push = CodeCaves.CarrierTurnPush(0, sites, step);
			var add = CodeCaves.CarrierTurnAdd(0, sites, step);
			push = CodeCaves.CarrierTurnPush(Cave(push.CaveBytes.Length), sites, step);
			add = CodeCaves.CarrierTurnAdd(Cave(add.CaveBytes.Length), sites, step);
			plan.Add((push.Cave, push.CaveBytes));
			plan.Add((add.Cave, add.CaveBytes));
			plan.Add((push.Entry, push.EntryBytes));
			plan.Add((add.Entry, add.EntryBytes));
		}

		// referee box cut (allocated last): the dice of a light foul in the fouler's own box become a cut set by the referee's box byte,
		// which is written for the ten menu referees (see RefereeLadder.PlanBox)
		if (options.RefereeBoxCut)
		{
			var sites = ExeLocator.LocateBoxCut(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.RefereeBoxCut"), 0)]);
			var referees = ExeLocator.LocateReferees(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.RefereeLadder"), 0)]);
			var hook = CodeCaves.BoxCut(0, sites);
			hook = CodeCaves.BoxCut(Cave(hook.CaveBytes.Length), sites);
			plan.Add((hook.Cave, hook.CaveBytes));
			plan.Add((hook.Entry, hook.EntryBytes));
			RefereeLadder.PlanBox(referees, plan);
		}

		// penalty yellow (allocated last): a foul that stands in the fouler's own box is given at once and gets at least a yellow
		if (options.PenaltyYellow)
		{
			var sites = ExeLocator.LocatePenaltyYellow(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.PenaltyYellow"), 0)]);
			var hook = CodeCaves.PenaltyYellow(0, sites);
			hook = CodeCaves.PenaltyYellow(Cave(hook.CaveBytes.Length), sites);
			plan.Add((hook.Cave, hook.CaveBytes));
			plan.Add((hook.Entry, hook.EntryBytes));
		}

		// curved ground passes (allocated last): R2 + the pass button bends a ground pass with the game's curl and side, the human's passes without R2 go straight;
		// its flag lives in the end of .rdata
		if (options.GroundPassCurve)
		{
			var sites = ExeLocator.LocateGroundPassCurve(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.GroundPassCurve"), 0)]);
			GroundPassCurve.Plan(image, sites, plan, Cave, options.GroundPassCurveAuto, options.GroundPassCurveComputer);
		}

		// stronger curl on the shots: chained on the shot function's kick call and on the kick function, so after the hooks above
		if (options.StrongerCurve)
		{
			var sites = (shot == null ? null : ExeLocator.LocateShotCurve(original, shot.KickCall)) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.StrongerCurve"), 0)]);
			ShotCurve.Plan(image, sites, options.StrongerCurvePercent, plan, Cave);
		}

		// five substitutions in a competition match: the immediate of the set-up's mov byte [limit],3
		if (options.FiveSubstitutions)
		{
			var sites = ExeLocator.LocateSubstitutions(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.FiveSubstitutions"), 0)]);
			plan.Add((sites.Limit, [5]));
		}

		// fast players tire faster (allocated last, so the other caves stay where they were): the energy drain's scaling of a loss goes through
		// a cave that adds a share per point of top speed over 75
		if (options.FastTiring)
		{
			var sites = ExeLocator.LocateFastTiring(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.FastTiring"), 0)]);
			FastTiring.Plan(sites, options, plan, Cave);
		}

		// ground passes leave the ground a little (allocated last): the direction call before the ground pass kick goes through a cave that
		// raises the kick's height (EBP) and lowers its speed (EDI) when the height was low
		if (options.GroundPassLift)
		{
			var sites = ExeLocator.LocateGroundPassLift(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.GroundPassLift"), 0)]);
			GroundPassLift.Plan(sites, plan, Cave);
		}

		// box rush on wing attacks (allocated last; after Spread, whose hook on the place setter it chains): the forwards and the attacking
		// midfielders of the team with the ball on a wing of the final third go to the posts
		if (options.BoxRush)
		{
			var sites = ExeLocator.LocateBoxRush(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.BoxRush"), 0)]);
			BoxRush.Plan(sites, plan, Cave);
		}

		// sharper turns with the ball (allocated last): the stride takes the turns of 70 to 112 degrees the quick way, behind a wider frame-10 gate
		if (options.StrideTurns)
		{
			var sites = ExeLocator.LocateStrideTurns(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.StrideTurns"), 0)]);
			StrideTurns.Plan(sites, plan, Cave);
		}

		// step-overs and roulettes on the right stick (allocated last; with the ball push only): the ball push's pad cave goes on to the gesture cave
		if (options.StickSkills && options.BallPush)
		{
			var sites = ExeLocator.LocateStickSkills(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.StickSkills"), 0)]);
			StickSkills.Plan(sites, ballPushPad, ballPushPadSize, plan, Cave);
			image.MakeWritable(image.SectionOf(sites.State)!);
		}

		// wider Body Balance gaps (allocated last): the balance calls of the stat-to-chance function go to a table function
		if (options.BodyBalance)
		{
			var sites = ExeLocator.LocateBodyBalance(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.BodyBalance"), 0)]);
			BodyBalance.Plan(sites, plan, Cave);
		}

		// off-ball pace, the animation (allocated last, so the other caves stay where they were): a capped player jogs or walks
		// with the game's own post-goal jog and end-of-match walk instead of running on the spot
		if (options.OffBallPace > 0)
		{
			var sites = ExeLocator.LocateOffBallPace(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.OffBallPace"), 0)]);
			var trot = CodeCaves.OffBallPaceTrot(0, sites, options.OffBallPace);
			trot = CodeCaves.OffBallPaceTrot(Cave(trot.CaveBytes.Length), sites, options.OffBallPace);
			plan.Add((trot.Cave, trot.CaveBytes)); plan.Add((trot.Entry, trot.EntryBytes));
		}

		// counter-attack long ball (allocated last): the computer's crosses in its own half become circles one time in two
		if (options.CounterLongBall)
		{
			var sites = ExeLocator.LocateCounterLongBall(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.CounterLongBall"), 0)]);
			CounterLongBall.Plan(sites, plan, Cave);
		}
		// the box rush's every-frame placement (allocated after all the other caves)
		if (options.BoxRush)
			BoxRush.PlanFrame(ExeLocator.LocateBoxRush(original)!, plan, Cave);

		// ball in the face or in the groin (allocated last): a powerful ball makes the player fall, and in the groin stay down
		if (options.BallHit)
		{
			var sites = ExeLocator.LocateBallHit(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.BallHit"), 0)]);
			BallHit.Plan(sites, options.BallHitTorso, options.Breath ? ExeLocator.LocateBreath(original) : null, plan, Cave);
		}

		// handball (allocated last): an elbow or wrist touch is a foul anywhere, a penalty in the own box
		if (options.Handball)
		{
			var sites = ExeLocator.LocateHandball(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.Handball"), 0)]);
			Handball.Plan(sites, plan, Cave);
		}

		// pressing strategy (allocated last): a team with Pressing on picks its extra chasers from further
		if (options.PressingStrategy)
		{
			var sites = ExeLocator.LocatePressingStrategy(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.PressingStrategy"), 0)]);
			PressingStrategy.Plan(sites, plan, Cave);
		}

		// keeper comes out later: four immediate bytes, no cave
		if (options.KeeperExit > 0)
		{
			var sites = ExeLocator.LocateKeeperExit(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.KeeperExit"), 0)]);
			KeeperExit.Plan(sites, options, plan);
		}

		// lenient handball (allocated last; with the handball only): the check's hook goes to a cave that spares a deflection or a point-blank ball
		if (options.Handball && options.HandballLenient)
		{
			var handball = ExeLocator.LocateHandball(original)!;
			var sites = ExeLocator.LocateHandballLenient(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.HandballLenient"), 0)]);
			HandballLenient.Plan(handball, sites, options.HandballLenientMs, plan, Cave);
			image.MakeWritable(image.SectionOf(sites.State)!);
		}

		// breath (allocated last, so the other caves stay where they were): after the shot gauge and the off-ball pace, whose hooks it goes on to
		(BreathSites Sites, Breath.Planned Planned)? breath = null;
		if (options.Breath)
		{
			var sites = ExeLocator.LocateBreath(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.Breath"), 0)]);
			breath = (sites, Breath.Plan(sites, options.BreathDrain, options.BreathResume, plan, Cave));
			image.MakeWritable(image.SectionOf(sites.State)!);
		}

		// cramps (allocated last): with the breath, whose flags they set; the animation hook goes on to the off-ball pace's
		if (options.Cramps && options.Breath)
		{
			var sites = ExeLocator.LocateCramps(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.Cramps"), 0)]);
			Cramps.Plan(sites, options.CrampChance, options.CrampEnergy, options.CrampWarning, plan, Cave);
			image.MakeWritable(image.SectionOf(sites.State)!);
		}

		// gentler headers (#138, allocated last): the trajectory prediction call of the kick function goes to a cave that caps the rise
		if (options.HeaderRise != 0)
		{
			var sites = ExeLocator.LocateHeaderRise(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.HeaderRise"), 0)]);
			HeaderRise.Plan(sites, options.HeaderRise, options.HeaderRiseTeams, plan, Cave);
		}

		// pressing speed (allocated last): the target speed of the pressing state goes to a cave that caps it for the human player
		if (options.PressSpeed != 0)
		{
			var sites = ExeLocator.LocatePressSpeed(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.PressSpeed"), 0)]);
			PressSpeed.Plan(sites, options.PressSpeed, plan, Cave);
		}

		// corners (allocated after the box rush's every-frame hook, which it chains): the tallest defenders go into the box, and the keeper of a team
		// that is behind goes up late in the match
		if (options.CornerBox || options.CornerKeeper)
		{
			var sites = ExeLocator.LocateCornerBox(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.CornerBox"), 0)]);
			CornerBox.Plan(sites, options, plan, Cave);
		}

		// lower header passes (allocated last): the call of the kick function made for a header pass goes to a cave that scales the height
		if (options.HeaderPass != 0)
		{
			var sites = ExeLocator.LocateHeaderPass(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.HeaderPass"), 0)]);
			HeaderPass.Plan(sites, options.HeaderPass, plan, Cave);
		}

		// controller vibration (allocated last, after the lenient handball whose copy it chains): the pad shakes when the ball hits the woodwork
		if (options.Vibration)
		{
			var sites = ExeLocator.LocateVibration(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.Vibration"), 0)]);
			Vibration.Plan(sites, plan, Cave);
			image.MakeWritable(image.SectionOf(sites.State)!);
		}

		// pass direction lock (allocated last): the ground pass handler notes when the button was held, and the two reads of the stick stop after the delay
		if (options.PassAimDelay != 0)
		{
			var sites = ExeLocator.LocatePassAimLock(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.PassAimLock"), 0)]);
			PassAimLock.Plan(sites, options.PassAimDelay, plan, Cave);
			image.MakeWritable(image.SectionOf(sites.State)!);
		}


		// counter-runs (no cave): in the gate of the run around the marker, the random draw and the offside line condition are
		// removed, and the ball may be 32 m away instead of 16
		if (options.CounterRuns)
		{
			int gate = ExeLocator.LocateCounterRuns(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.CounterRuns"), 0)]);
			plan.Add((gate + 0x26, [0x90, 0x90])); // jg: the draw against attack/30 %
			plan.Add((gate + 0x6C, [0x90, 0x90])); // jp: within 8 m of the offside line
			plan.Add((gate + 0x74, BitConverter.GetBytes(0x04000000))); // cmp [player+0x110]: distance to the ball, squared
		}

		// low shots with the inside of the foot: the chooser's call of the reach check goes through added code
		if (options.InsideFootShots)
		{
			var sites = ExeLocator.LocateInsideFootShots(original) ?? throw new PatchException([Loc.T("Check.Location", Loc.T("Hook.InsideFootShots"), 0)]);
			int at = Cave(InsideFootShots.Cave(0, sites).Length);
			plan.Add((at, InsideFootShots.Cave(at, sites)));
			plan.Add((sites.Check, CodeBuilder.CallPatch(sites.Check, at, 5)));
		}

		foreach (var (va, bytes) in plan) image.Write(va, bytes);
		if (options.PassPowerGauges)
		{
			var sites = ExeLocator.LocatePassGauges(original)
				?? throw new PatchException([Loc.T("Error.PassGaugeUnavailable")]);
			int leadState = passLeadKey ? freeKick!.State + CodeCaves.PassLeadState : 0;
			var kickHook = plan.FindLast(entry => entry.Va == sites.Kick);
			int kickNext = kickHook.Bytes == null ? 0 : image.Rel32Target(sites.Kick);
			PassGauges.Apply(image, sites, options, leadState, kickNext);
		}
		if (breath is var (breathSites, planned) && options.PassPowerGauges) Breath.ChainDispatch(image, breathSites, planned);
		return image.Bytes;
	}

	/// <summary>Widescreen 2D layer. Its caves are allocated first, so the output matches the builds validated in game.</summary>
	private static void PlanDisplay(DisplaySites display, int half, List<(int Va, byte[] Bytes)> plan, Func<int, int> Cave)
	{
		// 1. private constants: half-width, 1/width, cursor scale
		int scale = display.ConstantsArea + 8;
		plan.Add((display.ConstantsArea, BitConverter.GetBytes((float)half)));
		plan.Add((display.ConstantsArea + 4, BitConverter.GetBytes(1f / (2 * half))));
		plan.Add((scale, BitConverter.GetBytes((2 * half) / 512f)));

		// 2. 2D layer width: the getter returns 2 * half (layout and clipping), but the two calls
		//    feeding it to the 3D projection get 512 (mov eax,0x200: same 5 bytes as the call)
		plan.Add((display.WidthGetter + 1, BitConverter.GetBytes(2 * half)));
		foreach (int call in display.Width3DCalls) plan.Add((call, [0xB8, 0x00, 0x02, 0x00, 0x00]));

		// clipping of scrolling lists, player cursor
		var clip = CodeCaves.Clip(half, Cave(CodeCaves.ClipSize), display.ClipEntry, display.ScreenWidthGetter);
		var cursor = CodeCaves.Cursor(Cave(CodeCaves.CursorSize), display.CursorEntry, scale);
		foreach (var hook in new[] { clip, cursor }) { plan.Add((hook.Cave, hook.CaveBytes)); plan.Add((hook.Entry, hook.EntryBytes)); }

		// 3. 2D conversions read the private constants (gameplay readers of 256.0 are left alone)
		foreach (int ins in display.HalfReaders) plan.Add((ins + 2, BitConverter.GetBytes(display.ConstantsArea)));
		foreach (int ins in display.InverseReaders) plan.Add((ins + 2, BitConverter.GetBytes(display.ConstantsArea + 4)));

		// 4. initial 2D view rectangles (x, y, w, h)
		foreach (int r in new[] { display.ViewRects, display.ViewRects + 16 })
		{
			plan.Add((r, BitConverter.GetBytes((float)-half)));
			plan.Add((r + 8, BitConverter.GetBytes((float)(2 * half))));
		}

		if (clip.CaveBytes.Length != CodeCaves.ClipSize || cursor.CaveBytes.Length != CodeCaves.CursorSize)
			throw new InvalidOperationException("Added code size does not match its reserved space.");
	}
}
