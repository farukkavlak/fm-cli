namespace FmCli.Nl;

/// <summary>
/// Value words and the readers too long to sit in the rule table. A value in the game's own
/// words is written in the language of the phrase that names it ("savunma çizgisi" gives
/// "Defansif Çizgi", "defensive line" gives "Defensive Line"); the tool lists the choices
/// when a value is off.
/// </summary>
internal static partial class Router
{
	private static readonly Lex TalkTones = new(
		("sakin", "sakin"), ("gurur", "gurur"), ("daha fazla", "daha fazla"), ("hayal kirikligi", "hayal kırıklığı"), ("calm", "calm"), ("proud", "proud"),
		("disappointed", "disappointed"), ("well done", "well done"), ("aferin", "aferin"));

	private static readonly Lex ReplyAnswers = new(
		("reddet", "reddet"), ("kabul et", "kabul"), ("accept", "accept"), ("reject", "reject"), ("decline", "decline"));

	private static readonly Lex PenaltyMoves = new(
		("ekle", "add"), ("listesine", "add"), ("add", "add"), ("put", "add"), ("atmasin", "remove"), ("atmayacak", "remove"), ("cikar", "remove"), ("listeden", "remove"),
		("remove", "remove"), ("take off", "remove"), ("drop", "remove"));

	private static readonly Lex DialogAnswers = new(
		("evet", "Yes"), ("yes", "Yes"), ("hayir", "No"), ("no$", "No"), ("tamam", "OK"), ("ok$", "OK"), ("iptal", "Cancel"), ("cancel", "Cancel"));

	/// <summary>
	/// The shouts by the game's own action code (TouchlineShoutAction, read in TR and EN matches): 2 Well Done,
	/// 4 Up Your Game, 8 No Pressure, 16 Calm Down, 32 Dig Deeper, 64 Wake Up. A shout with no code seen is not guessed.
	/// </summary>
	private static readonly Lex Shouts = new(
		("aferin", "2"), ("ov$", "2"), ("tebrik", "2"), ("well done", "2"), ("praise", "2"), ("good job", "2"),
		("daha iyi oyna*", "4"), ("daha fazlasini iste", "4"), ("up your game", "4"), ("demand more", "4"), ("want more", "4"),
		("baski yok", "8"), ("rahat oyna", "8"), ("rahatla", "8"), ("no pressure", "8"), ("relax", "8"),
		("sakin ol*", "16"), ("sakinlestir", "16"), ("sakin", "16"), ("calm down", "16"), ("settle down", "16"), ("calm", "16"),
		("daha fazla cabala", "32"), ("cabala", "32"), ("mucadele", "32"), ("dig deeper", "32"), ("fight", "32"),
		("kendinize gelin", "64"), ("uyanin", "64"), ("silkelen", "64"), ("wake up", "64"), ("firca", "64"), ("azarla", "64"), ("berate", "64"));

	/// <summary>
	/// The team tweaks of a match by the game's own id (FM.UI.TacticalTweak); `tweak` takes the id in any language.
	/// The players' own tweaks need a player: PlayerTweakIds.
	/// </summary>
	private static readonly Lex TweakIds = new(
		("soluklan*", "TakeABreather"), ("nefeslen*", "TakeABreather"), ("take a breather", "TakeABreather"), ("breather", "TakeABreather"), ("catch our breath", "TakeABreather"),
		("geriden oyun kur*", "PlayOutTheBack"), ("geriden kur*", "PlayOutTheBack"), ("geriden oyna*", "PlayOutTheBack"), ("play out the back", "PlayOutTheBack"),
		("play out from the back", "PlayOutTheBack"), ("play out of defence", "PlayOutTheBack"), ("play it out from the back", "PlayOutTheBack"),
		("tum kozlari", "ThrowTheKitchenSink"), ("butun kozlari", "ThrowTheKitchenSink"), ("kozlari oyna*", "ThrowTheKitchenSink"), ("kitchen sink", "ThrowTheKitchenSink"),
		("throw everything", "ThrowTheKitchenSink"),
		("kepenkleri indir*", "LockItDown"), ("kepenkleri kapat*", "LockItDown"), ("kepenk*", "LockItDown"), ("lock it down", "LockItDown"), ("lock the game down", "LockItDown"), ("shut up shop", "LockItDown"), ("lock down", "LockItDown"), ("lock things down", "LockItDown"),
		("kaleci duran top*", "GkUpForSetPieces"), ("kaleciyi ileri", "GkUpForSetPieces"), ("kaleci ileri", "GkUpForSetPieces"), ("kaleci one", "GkUpForSetPieces"),
		("keeper up", "GkUpForSetPieces"), ("goalkeeper up", "GkUpForSetPieces"), ("gk up", "GkUpForSetPieces"),
		("uzun oyna*", "GoLong"), ("uzun top*", "GoLong"), ("go long", "GoLong"), ("long ball*", "GoLong"),
		("acil oyna*", "PlayWithMoreUrgency"), ("aciliyet*", "PlayWithMoreUrgency"), ("more urgency", "PlayWithMoreUrgency"), ("urgency", "PlayWithMoreUrgency"),
		("sabirli oyna*", "PlayWithMorePatience"), ("sabirli ol*", "PlayWithMorePatience"), ("more patience", "PlayWithMorePatience"), ("patience", "PlayWithMorePatience"),
		("fiziksel oyna*", "GetPhysical"), ("fiziksel ol*", "GetPhysical"), ("get physical", "GetPhysical"),
		("genisligi kullan*", "ExploitTheWidth"), ("genis oyna*", "ExploitTheWidth"), ("exploit the width", "ExploitTheWidth"), ("use the width", "ExploitTheWidth"),
		("dar oyna*", "GoNarrower"), ("daral*", "GoNarrower"), ("go narrower", "GoNarrower"), ("narrower", "GoNarrower"),
		("oyununu boz*", "Disrupt"), ("oyunlarini boz*", "Disrupt"), ("disrupt*", "Disrupt"),
		("agresif pres*", "PressAggressively"), ("press aggressively", "PressAggressively"), ("press harder", "PressAggressively"),
		("az agresif", "PressLessAggressively"), ("presi azalt*", "PressLessAggressively"), ("daha az pres*", "PressLessAggressively"),
		("press less", "PressLessAggressively"), ("less aggressive*", "PressLessAggressively"),
		("kanatlari degis*", "SwapWings"), ("kanat degis*", "SwapWings"), ("swap the wing*", "SwapWings"), ("swap wings", "SwapWings"), ("switch the wing*", "SwapWings"));

	/// <summary>One player's own tweaks, by the game's id (FM.UI.TacticalTweak 14-19).</summary>
	private static readonly Lex PlayerTweakIds = new(
		("basit oyna*", "KeepItSimple"), ("basit tut*", "KeepItSimple"), ("keep it simple", "KeepItSimple"), ("play it simple", "KeepItSimple"), ("play simple", "KeepItSimple"),
		("bir seyler uret*", "MakeSomethingHappen"), ("bir seyler yarat*", "MakeSomethingHappen"), ("bir seyler yap*", "MakeSomethingHappen"), ("make something happen", "MakeSomethingHappen"),
		("kendini goster*", "ExpressYourself"), ("ozgur oyna*", "ExpressYourself"), ("ozgurce oyna*", "ExpressYourself"), ("kendini ifade et*", "ExpressYourself"),
		("express yourself", "ExpressYourself"), ("express himself", "ExpressYourself"), ("play with freedom", "ExpressYourself"),
		("plana sadik", "StickToThePlan"), ("plana bagli", "StickToThePlan"), ("stick to the plan", "StickToThePlan"), ("stick to the game plan", "StickToThePlan"),
		("rakibinle temas*", "EngageYourOpponent"), ("rakibiyle temas*", "EngageYourOpponent"), ("temasa gec*", "EngageYourOpponent"), ("rakibine yuklen*", "EngageYourOpponent"), ("rakibinin ustune git*", "EngageYourOpponent"), ("engage your opponent", "EngageYourOpponent"), ("engage his opponent", "EngageYourOpponent"), ("engage his man", "EngageYourOpponent"),
		("temkinli oyna*", "EaseOff"), ("geri cekil*", "EaseOff"), ("ease off", "EaseOff"));

	private static readonly Lex OppositionSets = new(
		("baski", "Pressing=Always"), ("press$", "Pressing=Always"), ("sert", "Tackling=Hard"), ("tackle hard", "Tackling=Hard"), ("sag ayag", "Foot=Right"),
		("right foot", "Foot=Right"), ("sol ayag", "Foot=Left"), ("left foot", "Foot=Left"), ("tight mark", "Marking=Tight"));

	private static readonly Lex PrepFocus = new(
		("ilerleme", "Progression"), ("orta blok", "Mid Block"), ("savunma kornerleri", "Defending Corners"), ("hucum kornerleri", "Attacking Corners"),
		("progression", "Progression"), ("mid block", "Mid Block"), ("defending corners", "Defending Corners"),
		("hucum serbest vurus", "Attacking Free Kicks"), ("hucum frikik", "Attacking Free Kicks"), ("attacking free kick*", "Attacking Free Kicks"),
		("savunma serbest vurus", "Defending Free Kicks"), ("savunma frikik", "Defending Free Kicks"), ("defending free kick*", "Defending Free Kicks"),
		("attacking corners", "Attacking Corners"), ("alcak blok", "Low Block"), ("dusuk blok", "Low Block"), ("low block", "Low Block"), ("yuksek blok", "High Block"),
		("high block", "High Block"));

	private static readonly Lex SquadViews = new(
		("kondisyon", "fitness"), ("mac formu", "fitness"), ("yorgun", "fitness"), ("fitness", "fitness"), ("sharpness", "fitness"),
		("moral", "morale"), ("morale", "morale"), ("mood", "morale"), ("keyif", "morale"), ("keskinlik", "fitness"), ("yorgunluk", "fitness"), ("condition", "fitness"),
		("tired", "fitness"), ("gol$", "stats"), ("goller", "stats"), ("goals", "stats"), ("appearances", "stats"), ("ratings", "stats"), ("cards", "stats"),
		("sozlesme", "Contract"), ("contracts", "Contract"), ("sakatlik", "Injuries"), ("injur*", "Injuries"),
		("kac gol", "stats"), ("istatistik", "stats"), ("golcusu", "stats"), ("kac mac", "stats"), ("reyting", "stats"), ("kart cezasi", "stats"), ("stats", "stats"), ("most goals", "stats"),
		("altyapi takim", "youth"), ("youth squads", "youth"), ("genc takim", "youth"), ("youth team", "youth"), ("u18", "youth"), ("u21", "youth"), ("u23", "youth"),
		("asist", "stats"), ("assists", "stats"),
		("sozlesme gorunum", "Contract"), ("contract view", "Contract"), ("transfer gorunum", "Transfer"), ("oynama sure", "Playing Time"), ("gorunumleri neler", "list"));

	private static readonly Lex Styles = new(
		("gegenpress", "Gegenpress"), ("kontra", "Counter"), ("tiki taka", "Tiki-Taka"), ("counter", "Counter"), ("tiki-taka", "Tiki-Taka"));

	private static readonly Lex Mentalities = new(
		("otobus", "Very Defensive"), ("cok defansif", "Very Defensive"), ("defansif", "Defensive"), ("kapan", "Defensive"), ("skoru koru", "Defensive"),
		("dengeli", "Balanced"), ("pozitif", "Positive"), ("hucum", "Attacking"), ("saldir", "Attacking"), ("cok hucum", "Very Attacking"), ("temkinli", "Cautious"),
		("dikkatli", "Cautious"), ("savunmaci", "Defensive"), ("geride kal", "Defensive"), ("cautious", "Cautious"), ("sit back", "Defensive"), ("defend the lead", "Defensive"),
		("go for it", "Very Attacking"),
		("very attacking", "Very Attacking"), ("all out attack", "Very Attacking"), ("attacking", "Attacking"), ("balanced", "Balanced"), ("positive", "Positive"),
		("see out the game", "Defensive"), ("defensive", "Defensive"), ("very defensive", "Very Defensive"), ("park the bus", "Very Defensive"));

	private static readonly Lex TeamInstructions = new(
		("savunma cizgi", "Defensive Line=Higher"), ("defans cizgi", "Defensive Line=Higher"), ("daha cok pres", "Trigger Press=More Often"),
		("daha fazla pres", "Trigger Press=More Often"), ("pres yap*", "Trigger Press=More Often"), ("sert mudahale", "Tackling=Get Stuck In"),
		("ofsayt", "Defensive Line Behaviour=Step Up More"), ("tempo", "Tempo=Higher"), ("zaman gecir", "Time Wasting=More Often"), ("kontra pres", "Defensive Transition=Counter-Press"),
		("kanatlardan", "Attacking Width=Wider"), ("pres hatti", "Line of Engagement="), ("kaleci topu", "GK Distribution="),
		("press more", "Trigger Press=More Often"), ("get stuck in", "Tackling=Get Stuck In"), ("slow the tempo", "Tempo=Lower"), ("line of engagement", "Line of Engagement="),
		("defensive line", "Defensive Line=Higher"), ("waste time", "Time Wasting=More Often"),
		("defans hatt", "Defensive Line=Higher"), ("savunma hatt", "Defensive Line=Higher"), ("pres*", "Trigger Press=More Often"), ("presi azalt", "Trigger Press=Less Often"),
		("hizli oyna", "Tempo=Higher"), ("yavas oyna", "Tempo=Lower"), ("oyunu yavaslat", "Tempo=Lower"), ("pas mesafe", "Passing Directness=Shorter"),
		("kisa pas", "Passing Directness=Shorter"), ("uzun pas", "Passing Directness=More Direct"), ("uzun top", "Passing Directness=More Direct"), ("genis oyna", "Attacking Width=Wider"),
		("hucum genislig", "Attacking Width=Wider"), ("dar oyna", "Attacking Width=Narrower"), ("mudahale", "Tackling=Get Stuck In"), ("zaman kazan", "Time Wasting=More Often"),
		("back line", "Defensive Line=Higher"), ("drop deeper", "Defensive Line=Lower"), ("press*", "Trigger Press=More Often"), ("tempo", "Tempo=Higher"),
		("slow down", "Tempo=Lower"), ("play faster", "Tempo=Higher"), ("time wasting", "Time Wasting=More Often"), ("tackle harder", "Tackling=Get Stuck In"));

	private static readonly Lex PlayerInstructions = new(
		("sut", "Shooting=Shoot More Often"), ("bindirme", "Forward Runs=Make More Runs"), ("ileri cik", "Forward Runs=Make More Runs"), ("calim", "Dribbling Frequency=Dribble More"),
		("prese cik", "Trigger Press=More Often"), ("tutsun", "Marking Target="), ("shoot", "Shooting=Shoot More Often"), ("dribble", "Dribbling Frequency=Dribble More"),
		("fewer risks", "Passing Risk=Take Fewer Risks"), ("man mark", "Marking Target="),
		("sut cek*", "Shooting=Shoot More Often"), ("ileri kos*", "Forward Runs=Make More Runs"), ("hucuma cik*", "Forward Runs=Make More Runs"), ("bindir*", "Forward Runs=Make More Runs"),
		("top sur*", "Dribbling Frequency=Dribble More"), ("riskli pas", "Passing Risk=Take More Risks"), ("pas riski", "Passing Risk=Take More Risks"), ("risk al*", "Passing Risk=Take More Risks"),
		("pres*", "Trigger Press=More Often"), ("markaj", "Marking Target="), ("adam adama", "Marking Target="),
		("get forward", "Forward Runs=Make More Runs"), ("forward runs", "Forward Runs=Make More Runs"), ("overlap*", "Forward Runs=Make More Runs"), ("stay back", "Forward Runs=Make Fewer Runs"),
		("run with the ball", "Dribbling Frequency=Dribble More"), ("risky passes", "Passing Risk=Take More Risks"), ("take risks", "Passing Risk=Take More Risks"), ("safer passes", "Passing Risk=Take Fewer Risks"),
		("mark their", "Marking Target="),
		("take on", "Dribbling Frequency=Dribble More"), ("take him on", "Dribbling Frequency=Dribble More"), ("take his man on", "Dribbling Frequency=Dribble More"),
		("take your man on", "Dribbling Frequency=Dribble More"), ("take them on", "Dribbling Frequency=Dribble More"), ("take players on", "Dribbling Frequency=Dribble More"),
		("take people on", "Dribbling Frequency=Dribble More"), ("beat his man", "Dribbling Frequency=Dribble More"), ("beat your man", "Dribbling Frequency=Dribble More"),
		("bire bir*", "Dribbling Frequency=Dribble More"), ("birebir*", "Dribbling Frequency=Dribble More"), ("calimla*", "Dribbling Frequency=Dribble More"),
		("adamini gec*", "Dribbling Frequency=Dribble More"), ("take the full back on", "Dribbling Frequency=Dribble More"),
		("take the fullback on", "Dribbling Frequency=Dribble More"), ("take the defender on", "Dribbling Frequency=Dribble More"),
		("take his marker on", "Dribbling Frequency=Dribble More"), ("take your marker on", "Dribbling Frequency=Dribble More"));

	private static readonly (string Up, string Down)[] Directions =
	[
		// FM27's settings by their English data names, the same in every language
		("Higher", "Lower"), ("More Often", "Less Often"), ("Wider", "Narrower"), ("More Direct", "Shorter"), ("Get Stuck In", "Stay On Feet"),
		("Step Up More", "Drop Off More"), ("Shoot More Often", "Shoot Less Often"), ("Make More Runs", "Make Fewer Runs"), ("Dribble More", "Dribble Less"),
		("Take More Risks", "Take Fewer Risks"), ("Tackle Harder", "Ease Off Tackles"),
	];

	private static readonly string[] UpWords = ["yukselt", "yukari", "artir", "arttir", "daha cok", "daha fazla", "more", "higher", "up$", "push", "increase", "raise", "faster"];
	private static readonly string[] DownWords = ["dusur", "geri", "azalt", "asagi", "daha az", "less", "lower", "drop", "deeper", "decrease", "reduce", "fewer", "slow", "yavas", "seyrek"];

	[System.Text.RegularExpressions.GeneratedRegex("^[a-z]{2,}(masin|mesin|masinlar|mesinler|mayin|meyin)$")]
	private static partial System.Text.RegularExpressions.Regex TurkishDont();

	/// <summary>
	/// A value with a direction turned the way the sentence says: "defans hattını geri çek" lowers
	/// the line, "sol bek ileri çıkmasın" makes the runs rarer ("-masın", "don't" turn it round).
	/// </summary>
	private static string Steer(Ctx c, string value)
	{
		var pair = Directions.FirstOrDefault(d => d.Up == value || d.Down == value);
		if (pair == default) return value;
		var (up, down) = (c.Has(UpWords), c.Has(DownWords));
		var low = value == pair.Down;
		if (down && !up) low = true;
		else if (up && !down) low = false;
		if (c.W.Any(w => TurkishDont().IsMatch(w)) || c.Has("dont", "do not", "stop", "no more", "never")) low = !low;
		return low ? pair.Down : pair.Up;
	}

	/// <summary>
	/// Roles as people type them, in Turkish and English, each to the game's own code for it
	/// (FmCli.RoleCodes): the role list is then picked by the role's bit, whatever the game's language.
	/// A name both phases share is the in-possession role; "topsuz" turns it. Names that are also
	/// positions ("bek", "stoper", "winger") are left out: "sol bek" is a slot. "kanat bek" stays, as the
	/// reader keeps a role's words out of the position.
	/// </summary>
	internal static readonly Lex Roles = new(
		("advanced centre back", "AdvancedCentreBack"), ("topla cikan stoper", "AdvancedCentreBack"), ("advanced playmaker", "AdvancedPlaymaker"),
		("ileri oyun kurucu", "AdvancedPlaymaker"), ("ofansif oyun kurucu", "AdvancedPlaymaker"), ("advanced wing back", "AdvancedWingBack"), ("kanat bek", "WingBack"), ("wing back", "WingBack"),
		("anchor", "Anchor"), ("ayagi iyi stoper", "BallPlayingCentreBack"), ("ball playing centre back", "BallPlayingCentreBack"),
		("ball playing defender", "BallPlayingCentreBack"), ("ayagi iyi kaleci", "BallPlayingGoalkeeper"),
		("ball playing goalkeeper", "BallPlayingGoalkeeper"), ("ball winning midfielder", "BallWinningMidfielder"), ("box to box", "BoxToBoxMidfielder"),
		("box to box midfielder", "BoxToBoxMidfielder"), ("iki yonlu orta saha", "BoxToBoxMidfielder"), ("box to box playmaker", "BoxToBoxPlaymaker"),
		("iki yonlu oyun kurucu", "BoxToBoxPlaymaker"), ("channel forward", "ChannelForward"), ("ic forvet", "ChannelForward"),
		("channel midfielder", "ChannelMidfielder"), ("ic merkez orta saha", "ChannelMidfielder"), ("complete forward", "CompleteForward"),
		("deep lying forward", "DeepLyingForward"), ("yardimci forvet", "DeepLyingForward"), ("deep lying playmaker", "DeepLyingPlaymaker"),
		("derin oyun kurucu", "DeepLyingPlaymaker"), ("defensive winger", "DefensiveWinger"), ("enganche", "Enganche"), ("false 9", "FalseNine"),
		("false nine", "FalseNine"), ("sahte 9", "FalseNine"), ("sahte dokuz", "FalseNine"), ("free role", "FreeRole"), ("serbest oyuncu", "FreeRole"),
		("gizli libero", "HalfBack"), ("half back", "HalfBack"), ("ice kat eden forvet", "InsideForward"), ("inside forward", "InsideForward"),
		("kanat forvet", "InsideForward"), ("inside full back", "InsideFullBack"), ("stoperlesen bek", "InsideFullBack"),
		("ic koridorda oynayan kanat bek", "InsideWingBack"), ("inside wing back", "InsideWingBack"), ("ic kanat oyuncusu", "InsideWinger"),
		("inside winger", "InsideWinger"), ("mezzala", "Mezzala"), ("midfield playmaker", "MidfieldPlaymaker"),
		("oyun kurucu orta saha", "MidfieldPlaymaker"), ("cakili stoper", "NoNonsenseCentreBack"), ("no nonsense centre back", "NoNonsenseCentreBack"),
		("no nonsense full back", "NoNonsenseFullBack"), ("no nonsense goalkeeper", "NoNonsenseGoalkeeper"),
		("risksiz oynayan kaleci", "NoNonsenseGoalkeeper"), ("central outlet attacking midfielder", "OPCentralOutletAttackingMidfielder"),
		("pres kirici merkez ofansif orta saha", "OPCentralOutletAttackingMidfielder"), ("baglanti oyuncusu", "OPCentralOutletCentreForward"),
		("central outlet centre forward", "OPCentralOutletCentreForward"), ("alan savunan stoper", "OPCoveringCentreBack"),
		("covering centre back", "OPCoveringCentreBack"), ("covering wide centre back", "OPCoveringWideCentreBack"),
		("dropping defensive midfielder", "OPDroppingDefensiveMidfielder"), ("iceri sarkan defansif orta saha", "OPDroppingDefensiveMidfielder"),
		("alan savunan bek", "OPHoldingFullBack"), ("holding full back", "OPHoldingFullBack"), ("holding wing back", "OPHoldingWingBack"),
		("ic koridorda bekleyen kanat", "OPInsideOutletWinger"), ("inside outlet winger", "OPInsideOutletWinger"), ("cizgi kalecisi", "OPLineKeeper"),
		("line keeper", "OPLineKeeper"), ("presci merkez orta saha", "OPPressingCentralMidfielder"),
		("pressing central midfielder", "OPPressingCentralMidfielder"), ("presci defansif orta saha", "OPPressingDefensiveMidfielder"),
		("pressing defensive midfielder", "OPPressingDefensiveMidfielder"), ("presci bek", "OPPressingFullBack"),
		("pressing full back", "OPPressingFullBack"), ("pressing wing back", "OPPressingWingBack"),
		("markajci merkez orta saha", "OPScreeningCentralMidfielder"), ("screening central midfielder", "OPScreeningCentralMidfielder"),
		("karsilayici defansif orta saha", "OPScreeningDefensiveMidfielder"), ("screening defensive midfielder", "OPScreeningDefensiveMidfielder"),
		("splitting outlet attacking midfielder", "OPSplittingOutletAttackingMidfielder"),
		("splitting outlet centre forward", "OPSplittingOutletCentreForward"), ("kesici stoper", "OPStoppingCentreBack"),
		("stopping centre back", "OPStoppingCentreBack"), ("stopping wide centre back", "OPStoppingWideCentreBack"), ("libero kaleci", "OPSweeperKeeper"),
		("sweeper keeper", "OPSweeperKeeper"), ("takipci ofansif orta saha", "OPTrackingAttackingMidfielder"),
		("tracking attacking midfielder", "OPTrackingAttackingMidfielder"), ("takipci forvet", "OPTrackingCentreForward"),
		("tracking centre forward", "OPTrackingCentreForward"), ("caliskan dis orta saha", "OPTrackingWideMidfielder"),
		("tracking wide midfielder", "OPTrackingWideMidfielder"), ("takipci kanat", "OPTrackingWinger"), ("tracking winger", "OPTrackingWinger"),
		("genis bolgede oynayan merkez orta saha", "OPWideCoverCentralMidfielder"), ("wide cover central midfielder", "OPWideCoverCentralMidfielder"),
		("genis alanda oynayan defansif orta saha", "OPWideCoverDefensiveMidfielder"),
		("wide cover defensive midfielder", "OPWideCoverDefensiveMidfielder"), ("pres kirici dis orta saha", "OPWideOutletWideMidfielder"),
		("wide outlet wide midfielder", "OPWideOutletWideMidfielder"), ("hareketli kanat oyuncusu", "OPWideOutletWinger"),
		("wide outlet winger", "OPWideOutletWinger"), ("overlapping centre back", "OverlappingCentreBack"),
		("oyun kurucu kanat bek", "PlaymakingWingBack"), ("playmaking wing back", "PlaymakingWingBack"), ("oyun kurucu kanat", "PlaymakingWinger"),
		("playmaking winger", "PlaymakingWinger"), ("firsatci oyuncu", "Poacher"), ("poacher", "Poacher"), ("regista", "Regista"),
		("golge forvet", "SecondStriker"), ("ikinci forvet", "SecondStriker"), ("second striker", "SecondStriker"), ("shadow striker", "SecondStriker"),
		("segundo volante", "SegundoVolante"), ("hedef adam", "TargetForward"), ("pivot santrafor", "TargetForward"), ("target forward", "TargetForward"),
		("target man", "TargetForward"), ("genis alanda oynayan merkez orta saha", "WideCentralMidfielder"),
		("wide central midfielder", "WideCentralMidfielder"), ("wide centre back", "WideCentreBack"), ("dis kanat forvet", "WideForward"),
		("wide forward", "WideForward"), ("wide target forward", "WideTargetForward"));

	private static readonly Lex SetPieceKinds = new(
		("uzak mesafe frikik", "deep"), ("uzak frikik", "deep"), ("deep", "deep"), ("kanattan frikik", "wide"), ("wide free kick", "wide"),
		("korner", "corner"), ("corner", "corner"), ("frikik", "freekick"), ("free kick", "freekick"), ("free kicks", "freekick"),
		("tac", "throw"), ("throw", "throw"), ("throw ins", "throw"), ("long throw", "throw"));

	private static readonly Lex SetPieceAims = new(
		("arka direk", "Arka Direk"), ("on direk", "Ön Direk"), ("ceza sahasina", "Ceza Sahası"), ("near post", "Near Post"), ("far post", "Far Post"));

	private static readonly Lex SetPieceTasks = new(
		("kaleciyi rahatsiz", "Kaleciyi Rahatsız Et"), ("mark the keeper", "Distract Keeper"), ("distract the keeper", "Distract Keeper"));

	private static readonly Lex CoachAreas = new(
		("kaleci", "kaleci"), ("fiziksel", "fitness"), ("fizik", "fitness"), ("kondisyon", "fitness"), ("goalkeeping", "goalkeeping"), ("goalkeepers", "goalkeeping"),
		("keepers", "goalkeeping"), ("fitness", "fitness"), ("physical", "fitness"), ("savunma", "savunma"), ("defans", "savunma"), ("hucum", "hücum"), ("defence", "defending"),
		("defense", "defending"), ("attack", "attacking"), ("duran top", "duran top"), ("set piece*", "set pieces"), ("topla taktik", "topla taktik"),
		("topsuz taktik", "topsuz taktik"), ("possession tactical", "Poss Tact"),
		("defending", "defending"), ("attacking", "attacking"), ("teknik", "teknik"), ("technical", "technical"));

	private static readonly Lex ScheduleStyles = new(
		("hafif sezon oncesi", "Pre-Season Early/Light"), ("dengeli antrenman", "Training Style/Balanced"), ("balanced training", "Training Style/Balanced"));

	private static readonly Lex Sessions = new(
		("cabukluk", "Quickness"), ("quickness", "Quickness"), ("dinlenme", "Rest"), ("rest$", "Rest"), ("toparlanma", "Physical/Recovery"), ("recovery", "Physical/Recovery"));

	private static readonly Lex StaffRoles = new(
		("yardimci antrenor", "Assistant Manager"), ("assistant manager", "Assistant Manager"), ("fizyoterapist", "Physio"), ("physio", "Physio"),
		("fitnes hocasi", "Fitness Coach"), ("fitness coach", "Fitness Coach"), ("kaleci antrenoru", "Goalkeeping Coach"), ("goalkeeping coaches", "Goalkeeping Coach"),
		("goalkeeping coach", "Goalkeeping Coach"), ("kaleci hoca", "Goalkeeping Coach"), ("kaleci koc", "Goalkeeping Coach"), ("scout", "Scout"), ("gozlemci", "Scout"), ("antrenor", "Coach"), ("coach", "Coach"));

	private static readonly Lex Duties = new(
		("sozlesme uzatma", "contract"), ("contract renewals", "contract"), ("hazirlik maci", "friendlies"), ("friendlies", "friendlies"),
		("basin toplanti", "press conference"), ("press conferences", "press conference"), ("press conference", "press conference"),
		("personel alimi", "hiring"), ("hiring", "hiring"), ("antrenorluk kurs", "coaching courses"), ("coaching courses", "coaching courses"),
		("team selection", "team selection"), ("takim secimi", "team selection"));

	private static readonly Lex BoardRequests = new(
		("transfer butcesi", "transfer budget"), ("transfer money", "transfer budget"), ("para$", "transfer budget"), ("antrenman tesis", "training facilities"),
		("training facilities", "training facilities"), ("altyapi tesis", "youth facilities"), ("youth facilities", "youth facilities"), ("stadyum", "stadium"),
		("stadium", "stadium"), ("scout", "scout"), ("sozlesme", "contract"), ("contract", "contract"), ("maas butce", "wage budget"), ("wage budget", "wage budget"));

	private static readonly Lex SettingNames = new(
		("vurgu hizi", "highlight speed"), ("highlight speed", "highlight speed"), ("otomatik kayd", "auto save"), ("otomatik kayit", "auto save"), ("autosave", "auto save"), ("auto save", "auto save"),
		("para birimi", "currency"), ("currency", "currency"), ("dil", "language"), ("dilini", "language"), ("language", "language"),
		("key highlights", "highlights"), ("match speed", "match speed"), ("mac hizi", "match speed"),
		("kayit aralig", "save interval"), ("save interval", "save interval"), ("birim", "units"), ("units", "units"), ("vurgular", "highlights"), ("highlights", "highlights"),
		("onemli an", "highlights"), ("key moments", "highlights"));

	private static readonly Lex SettingValues = new(
		("2x", "2x"), ("1x", "1x"), ("4x", "4x"), ("ac$", "On"), ("acik olsun", "On"), ("turn on", "On"), ("enable", "On"), ("on$", "On"), ("kapat", "Off"), ("turn off", "Off"),
		("disable", "Off"), ("off$", "Off"), ("english", "English"), ("turkish", "Türkçe"), ("euro", "Euro"), ("turk lirasi", "Turkish Lira"),
		("sterlin", "Pound"), ("dolar", "Dollar"), ("ingilizce", "English"), ("turkceye", "Türkçe"), ("turkce", "Türkçe"), ("key$", "Key"));

	private static readonly Lex PersonActions = new(
		("antrenorluk kurs", "Send On Coaching Course"), ("koçluk kurs", "Send On Coaching Course"), ("kocluk kurs", "Send On Coaching Course"),
		("coaching course", "Send On Coaching Course"), ("kadro planlayici", "Squad Planner"), ("kadro plan", "Squad Planner"), ("squad planner", "Squad Planner"));

	private static readonly Lex Pages = new(
		("kadro planlayici", "Kadro Planlayıcı"), ("veri merkez", "Veri Merkezi"), ("transfer merkez", "Transfer Merkezi"), ("ana sayfa", "Ana Sayfa"),
		("squad planner", "Squad Planner"), ("data hub", "Data Hub"), ("transfer centre", "Transfer Centre"), ("home page", "Home"));

	private static readonly Lex ScoutAreas = new(
		("super lig", "Competition>Turkey>Super League"), ("turkiye", "Turkey"), ("guney amerika", "South America"), ("almanya", "Germany"), ("germany", "Germany"),
		("avrupa", "Europe"), ("europe", "Europe"), ("italya", "Italy"), ("italy", "Italy"), ("ispanya", "Spain"), ("spain", "Spain"), ("brezilya", "Brazil"));

	private static readonly Lex Priorities = new(
		("yuksek", "top"), ("oncelikli", "top"), ("top priority", "top"), ("surekli", "ongoing"), ("ongoing", "ongoing"), ("standart", "standard"), ("standard", "standard"));

	private static void Training(Ctx c)
	{
		if (c.Name() is string p) c.Set("player", p);
		if (c.Has("iptal", "cancel")) { c.Set("trait_cancel", true); return; }
		// the listing's own words; "traits" only where nothing is taught or dropped ("teach X a new trait" reads as "traits")
		if (c.Has("ogrenebilir", "can learn", "ppms") || c.Has("traits") && !c.Has("teach", "unlearn")) { c.Set("traits", true); return; }
		if (c.Has("unlearn", "birak*", "unutsun", "unuttur")) { TraitOf(c, "trait_remove"); return; }
		if (c.Has("teach", "ogret", "ogrensin")) { TraitOf(c, "trait"); return; }
		if (c.Has("rapor", "report")) { c.Set("report", true); return; }
		if (TrainingPositionOf(c, whole: true)) return;
		if (TrainingFocusOf(c)) return;
		// no focus either: the roles that have some of its words are asked between ("left back": the game's Full-Back
		// and Wing-Back on the left)
		TrainingPositionOf(c, whole: false);
	}

	/// <summary>
	/// The trait (preferred move) a sentence names, among the game's own (Meanings, kind trait: the moves the training
	/// page's actions offer, in the game's language). One named whole is taken; when several are, or only a long word of
	/// one is said, they are asked between. One the user picked for the same words before is taken. When none is named,
	/// it is asked: the player's own list is shown then (Assistant).
	/// </summary>
	private static void TraitOf(Ctx c, string arg)
	{
		var all = Meanings.Current.Where(m => m.Kind == Meanings.Trait).ToList();
		var words = TrainingWords(c).Where(w => !Ctx.IsStop(w)).ToArray();
		var from = string.Join(' ', words);
		bool Has(string w) => words.Any(x => Text.Matches(x, w) || NameFit.Fit(x, w) >= NameFit.Ended);
		var learned = Learned.Values(Learned.Load(), "fm_training", arg).LastOrDefault(v => v.Text == from).Kind;
		if (learned != null && all.Any(m => m.Id == learned))
		{
			c.Set(arg, learned);
			return;
		}
		// a name's words said, its short ones and stop words ("de", "from") left out unless it has no other
		string[] Own(Meaning m) => new Text(m.Name).Words is var ws && ws.Where(w => w.Length >= 3 && !Ctx.IsStop(w)).ToArray() is { Length: > 0 } longer ? longer : ws;
		var hits = all.Select(m => (Trait: m, Said: Own(m).Distinct().Count(Has), Of: Own(m).Distinct().Count())).Where(h => h.Said > 0).ToList();
		var whole = hits.Where(h => h.Said == h.Of).ToList();
		var top = (whole.Count > 0 ? whole : hits).Select(h => h.Said).DefaultIfEmpty(0).Max();
		var named = (whole.Count > 0 ? whole : hits).Where(h => h.Said == top).Select(h => h.Trait).ToList();
		if (named.Count == 1 && whole.Count > 0)
		{
			c.Set(arg, named[0].Id);
			return;
		}
		c.Ask(arg);
		if (named.Count > 0) c.Near[arg] = [.. named.Select(m => m.Id)];
		if (words.Length > 0) c.NearFrom[arg] = from;
	}

	/// <summary>
	/// The words of a training sentence that are no word of the command's own nor the player's name.
	/// </summary>
	private static string[] TrainingWords(Ctx c)
	{
		// the command's own words ("bireysel", "individual training") name no focus, position or attribute ("Individuals")
		var own = Rules.Where(r => r.Tool == "fm_training").SelectMany(r => r.Cues).SelectMany(q => q.Words).Select(w => w.TrimEnd('$', '*')).ToHashSet();
		return [.. new Text(TweakKinds.WithoutPlayer(c).Text).Words.Where(w => !own.Any(o => Text.Matches(w, o, typo: false)))];
	}

	/// <summary>
	/// The training position and role a sentence names, among the game's own (Meanings, kind position, read from the
	/// page's list in the game's language): a role and the position it is under, by their words ("sol bek": the role
	/// "Bek" under "Defans (Sol)"). The one that has the most of the sentence's words is taken when it alone has a role
	/// named whole; others that fit as well are asked between, and so are the roles of a position named alone. One the
	/// user picked for the same words before is taken. False when no position or role is named.
	/// </summary>
	private static bool TrainingPositionOf(Ctx c, bool whole)
	{
		var all = Meanings.Current.Where(m => m.Kind == Meanings.Position).ToList();
		if (all.Count == 0) return false;
		// a common word may be one of a name ("sol"), so only the stop words are left out
		var words = TrainingWords(c).Where(w => !Ctx.IsStop(w)).ToArray();
		if (words.Length == 0) return false;
		// as typed, with a Turkish ending ("bekte") or a typo, as a name is read
		bool Has(string w) => words.Any(x => Text.Matches(x, w) || NameFit.Fit(x, w) >= NameFit.Ended);
		// a name is said whole when every word of it is (its brackets dropped: "Defans (Sol)")
		bool Whole(string name) => new Text(name).Words is { Length: > 0 } ws && ws.All(Has);
		int Hits(string name) => new Text(name).Words.Distinct().Count(Has);
		var from = string.Join(' ', words);
		// the same words picked for before, still one of the game's choices
		var learned = Learned.Values(Learned.Load(), "fm_training", "position").LastOrDefault(v => v.Text == from).Kind;
		if (learned != null && all.Any(m => m.Id == learned))
		{
			c.Set("position", learned);
			return true;
		}
		var roles = all.Where(m => m.Group.Length > 0).ToList();
		var named = roles.Where(r => Whole(r.Name)).Select(r => (Role: r, Hits: Hits($"{r.GroupName} {r.Name}"))).ToList();
		List<Meaning> offered;
		if (!whole)
		{
			// a long word of the role's own name said, the position's words counted beside it
			var some = roles.Where(r => new Text(r.Name).Words.Any(w => w.Length >= 4 && Has(w)))
				.Select(r => (Role: r, Hits: Hits($"{r.GroupName} {r.Name}"))).ToList();
			if (some.Count == 0) return false;
			var most = some.Max(n => n.Hits);
			offered = [.. some.Where(n => n.Hits == most).Select(n => n.Role)];
			named = [];
		}
		else if (named.Count > 0)
		{
			var best = named.Max(n => n.Hits);
			offered = [.. named.Where(n => n.Hits == best).Select(n => n.Role)];
		}
		else
		{
			// a position named whole, with no role: its roles are asked between
			var tops = all.Where(m => m.Group.Length == 0 && Whole(m.Name)).Select(m => m.Id).ToHashSet();
			offered = [.. roles.Where(r => tops.Contains(r.Group))];
			if (offered.Count == 0) return false;
		}
		if (offered.Count == 1 && named.Count > 0) c.Set("position", offered[0].Id);
		else
		{
			c.Ask("position");
			c.Near["position"] = [.. offered.Select(m => m.Id)];
		}
		c.NearFrom["position"] = from;
		return true;
	}

	/// <summary>
	/// The individual training focus a sentence names, among the game's own (Meanings, kind focus): one named by its
	/// words is taken; when none is, those that train an attribute named ("bitiricilik", "finishing") are asked between,
	/// and when none does, those one long word of whose name is said ("orta" of "Orta Yapma"), asked even if one.
	/// The value is the focus's number in the game's data, the same in every language (its name is not: "Shots" read in a
	/// Turkish game is "Shooting" in an English one); the call takes the name in the game's language (Assistant.OptionWords).
	/// </summary>
	private static bool TrainingFocusOf(Ctx c)
	{
		var words = TrainingWords(c);
		bool Said(string phrase)
		{
			var p = new Text(phrase).Words;
			return p.Length > 0 && Enumerable.Range(0, Math.Max(0, words.Length - p.Length + 1))
				.Any(i => p.Select((w, j) => Text.Matches(words[i + j], w)).All(m => m));
		}
		var focuses = Meanings.Current.Where(m => m.Kind == Meanings.Focus).ToList();
		var named = focuses.Where(m => Said(m.Name) || Said(m.Full)).ToList();
		if (named.Count == 0) named = [.. focuses.Where(m => m.Attributes.Split(" | ").Any(Said))];
		var part = named.Count == 0;
		if (part) named = [.. focuses.Where(m => new Text($"{m.Name} {m.Full}").Words.Any(w => w.Length >= 4 && words.Any(x => Text.Matches(x, w))))];
		if (named.Count == 1 && !part) c.Set("focus", named[0].Id);
		else if (named.Count > 0)
		{
			c.Ask("focus");
			c.Near["focus"] = [.. named.Select(m => m.Id)];
		}
		return named.Count > 0;
	}

	private static void Contract(Ctx c)
	{
		// the talks already open are the default, so a common word is not taken for a name here
		if (c.StrongName() is string n && !c.Has("maddelere", "menajere")) c.Set("name", n);
		var terms = new List<string>();
		var years = c.Nums().FirstOrDefault(x => x.At + 1 < c.W.Length && (Text.Matches(c.W[x.At + 1], "yil*") || Text.Matches(c.W[x.At + 1], "year*")));
		if (years != default) terms.Add($"Contract Length={years.Value} years");
		if (c.Has("prim", "appearance fee")) terms.Add("Appearance Fee=remove");
		var moneys = c.Moneys();
		var agentFee = c.Find("menajer ucret");
		var clause = Math.Max(c.Find("serbest kalma"), c.Find("release clause"));
		foreach (var (m, at) in moneys)
		{
			if (agentFee >= 0 && at > agentFee) terms.Add($"Agent Fee={m}");
			else if (clause >= 0) terms.Add($"Minimum Fee Release Clause={m}");
			else c.Set("wage", m);
		}
		if (terms.Count > 0) c.Set("terms", Arr(terms));
		if (c.Has("maddelere", "move on to the terms")) c.Set("next", true);
		if (c.Has("menajere sun", "imzala", "sign")) c.Set("sign", true);
		if (c.Has("iptal", "gorusmesinden cik", "vazgec", "walk away", "cancel", "call off")) c.Set("cancel", true);
		if (c.Has("agent if", "menajerine sor")) c.Set("agent", true);
	}

	private static readonly Lex QueryFields = new(
		("yas", "age"), ("yasindan", "age"), ("yasini", "age"), ("yasinda", "age"), ("younger", "age"), ("older", "age"), ("age", "age"), ("under", "age"), ("potansiyel", "potential"), ("potential", "potential"), ("kondisyon", "condition"),
		("condition", "condition"), ("maas", "wage"), ("earns", "wage"), ("wage", "wage"), ("sozlesme", "contract"), ("boyu", "height"), ("taller", "height"),
		("height", "height"), ("gol", "goals"), ("goals", "goals"), ("asist", "assists"), ("assists", "assists"), ("reyting", "rating"), ("rating", "rating"),
		("mac formu", "sharpness"), ("sharpness", "sharpness"));

	private static void Query(Ctx c)
	{
		var parts = new List<string>();
		string? sort = null;
		foreach (var (field, at, len) in c.LexAll(QueryFields))
		{
			if (field == "age" && c.W[at] == "under" && parts.Any(p => p.StartsWith("age"))) continue;
			var near = c.Nums().Concat(c.Moneys().Select(m => (Value: (int)MoneyValue(m.Value), m.At))).Where(n => Math.Abs(n.At - at) <= 3 && n.At != at).OrderBy(n => Math.Abs(n.At - at)).FirstOrDefault();
			var window = string.Join(' ', c.W[Math.Max(0, at - 1)..Math.Min(c.W.Length, at + len + 4)]);
			// "en fazla" / "at most" is a ceiling and "en az" / "at least" a floor, whatever the word alone says
			var wide = string.Join(' ', c.W[Math.Max(0, at - 3)..Math.Min(c.W.Length, at + len + 4)]);
			var most = wide.Contains("en fazla") || wide.Contains("at most");
			var least = wide.Contains("en az") || wide.Contains("at least");
			var less = most || (!least && new[] { "alti", "altinda", "kucuk", "under", "below", "az", "less", "dusuk", "younger", "gecmemis", "asmayan" }.Any(w => window.Split(' ').Any(x => Text.Matches(x, w))));
			var more = least || (!most && new[] { "ustu", "fazla", "buyuk", "over", "more", "taller", "above", "yuksek", "older" }.Any(w => window.Split(' ').Any(x => Text.Matches(x, w))));
			if (c.Has("sirala", "sorted", "sort", "baslayarak") && near == default)
			{
				sort = field;
				if (!c.Has("sorted by")) parts.Add($"{field}>0");
				continue;
			}
			if (near == default)
			{
				if (field == "sharpness" && less) parts.Add("sharpness<70");
				continue;
			}
			var v = near.Value;
			if (field == "contract" && window.Contains("yil")) v *= 12;
			if (field == "wage" && v < 1000) v *= 1000;
			parts.Add($"{field}{(less ? "<" : more || !less ? ">" : "<")}{v}");
		}
		if (c.Has("italyan", "italian")) parts.Add("nation=Italy");
		if (c.Has("sakat")) parts.Add("injured=true");
		if (c.Has("stoperlerimiz", "centre backs")) parts.Add("position=DC");
		if (c.Has("hic maca", "zero apps")) parts.Add("apps=0");
		if (c.Has("yedekte")) parts.Add("status=Backup");
		if (c.Has("sorted by") && c.Find("sorted by") is var sb && sb + 2 < c.W.Length) sort = c.LexValue(QueryFields) is string && c.W[sb + 2] == "age" ? "age" : c.W[sb + 2];
		if (parts.Count > 0) c.Set("where", string.Join(" and ", parts.Distinct()));
		if (sort != null) c.Set("sort", sort);
		if (c.Has("en ucuz", "baslayarak", "ascending")) c.Set("ascending", true);
	}

	private static double MoneyValue(string m) =>
		double.Parse(m.TrimEnd('M', 'K'), System.Globalization.CultureInfo.InvariantCulture) * (m.EndsWith('M') ? 1e6 : m.EndsWith('K') ? 1e3 : 1);

	private static readonly Lex PlayerFilters = new(
		("bonservissiz", "Contract Expired"), ("serbest oyuncu", "Contract Expired"), ("mutsuz", "Unhappy"), ("unhappy", "Unhappy"), ("free agents", "Contract Expired"),
		("kontrati bitmis", "Contract Expired"), ("sozlesmesi bitmis", "Contract Expired"), ("expired contract", "Contract Expired"), ("out of contract", "Contract Expired"));

	private static void Players(Ctx c)
	{
		if (c.Has("filtreyi kaldir", "temizle", "sifirla", "clear the")) { c.Set("clear", true); return; }
		if (c.Has("gorunum", "views")) { c.Set("list", "views"); return; }
		if (c.Has("quick filters", "hizli filtre")) { c.Set("list", "filters"); return; }
		// "şutu" reads as "sütun" by a typo: an attribute named is a search, not the columns
		if (c.Has("sutun", "columns") && AttributesSaid(c).Count == 0) { c.Set("view", "Contract"); return; }
		if (c.LexValue(PlayerFilters) is string f) c.Set("filter", f);
		if (c.Has("satis listesi", "transfer listesi", "transfer listed", "transfer list")) c.Set("listed", true);
		if (c.Has("kiralik", "kiralanabil", "kiraya", "loan listed", "for loan", "on loan")) c.Set("loan_listed", true);
		if (c.Has("kulubu olmayan", "unattached")) c.Set("contract", "Unattached");
		else if (c.Has("sozlesme", "deal", "left on")) c.Set("contract", c.Has("6 ay", "6 months") ? "Expiring (6 Months)" : "Expiring (1 Year)");
		var age = c.AgeRange();
		var strikers = c.Has("santrfor", "strikers", "forvetler");
		if (c.Has("kanat bek", "wing back")) c.Set("role", "Wing-Back");
		else if (strikers && age != null) c.Set("role", "Centre Forward");
		else if (c.Pos() is string p) c.Set("position", p);
		if (age != null) c.Set("age", age);
		if (c.Money() is string m) c.Set("max_value", m);
		else if (c.Has("ucuz", "cheap")) c.Ask("max_value");
		var grade = c.W.Select((w, i) => (w, i)).FirstOrDefault(x => x.w.Length == 1 && "abcd".Contains(x.w) && (c.Has("grade", "notu"))).w;
		if (grade != null) c.Set("grade", grade.ToUpperInvariant());
		var attrs = new List<string>();
		foreach (var (attr, at, len) in AttributesSaid(c))
		{
			var n = c.W.Skip(at + len).Take(2).Select(w => System.Text.RegularExpressions.Regex.Match(w, @"^(\d+)\+?$")).FirstOrDefault(x => x.Success);
			// one said with no number asks for a good one ("hızlı bir santrfor"): 15 of 20
			attrs.Add($"{attr}>={(n != null ? n.Groups[1].Value : "15")}");
		}
		if (attrs.Count > 0) c.Set("attributes", Arr(attrs));
	}

	/// <summary>
	/// The attributes a sentence names, among the game's own (Meanings, kind attribute: read from a player's card in the
	/// game's language), by the game's number for each, where its words stand: as typed, with a Turkish ending ("hızı",
	/// "hızlı") or a typo. Where two overlap the longer name is taken ("Long Shots" over "Shots").
	/// </summary>
	private static List<(string Id, int At, int Len)> AttributesSaid(Ctx c)
	{
		var said = new List<(string Id, int At, int Len)>();
		foreach (var m in Meanings.Current.Where(k => k.Kind == Meanings.Attribute))
		{
			var ws = new Text(m.Name).Words;
			if (ws.Length == 0 || said.Any(s => s.Id == m.Id)) continue;
			for (var i = 0; i + ws.Length <= c.W.Length; i++)
				if (ws.Select((w, j) => Text.Matches(c.W[i + j], w) || Ctx.Ended(c.W[i + j], w) || NameFit.Fit(c.W[i + j], w) >= NameFit.Ended).All(x => x))
				{
					said.Add((m.Id, i, ws.Length));
					break;
				}
		}
		return [.. said.Where(a => !said.Any(b => b.Len > a.Len && a.At < b.At + b.Len && b.At < a.At + a.Len)).OrderBy(a => a.At)];
	}

	private static void ScoutFocus(Ctx c)
	{
		if (c.Has("bolge", "areas", "regions")) { c.Set("action", "areas"); if (c.LexValue(ScoutAreas) is string a0) c.Set("area", a0); return; }
		if (c.Has("gozlemcilerim", "scout kadrom", "my scouts", "scouts ratings")) { c.Set("action", "staff"); return; }
		var focusNum = c.Num()?.ToString();
		var named = c.Find("odaginin");
		if (named < 0) named = c.Find("odagini");
		var focusName = named > 0 ? c.Between(0, named) : null;
		var focus = focusNum ?? focusName;
		var isNew = c.Has("yeni", "new");
		if (!isNew && c.Has("iptal", "sil", "kaldir", "durdur", "stop", "delete", "remove", "cancel")) { c.Set("action", "remove"); if (focus != null) c.Set("focus", focus); return; }
		if (c.Has("restart", "yeniden")) { c.Set("action", "restart"); if (focus != null) c.Set("focus", focus); return; }
		var edit = !isNew && c.Has("odaga", "to focus", "odaginin");
		c.Set("action", edit ? "edit" : "new");
		if (edit && focus != null) c.Set("focus", focus);
		if (!edit)
		{
			if (c.Pos() is string p) c.Set("position", p);
			if (c.Find("ile") is var by && by > 0 && c.Name() is string scout) c.Set("by", scout);
		}
		if (c.LexValue(ScoutAreas) is string a) c.Set("area", a);
		if (c.AgeRange() is string age) c.Set("age", age);
		if (c.Has("potansiyel", "potential") && c.Num() is int stars) { c.Set("potential", stars.ToString()); }
		if (c.LexValue(Priorities) is string pr) c.Set("priority", pr);
		else if (!edit) c.Ask("priority");
	}
}
