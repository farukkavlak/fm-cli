using System.Text.Json.Nodes;
using FmCli.Nl;

namespace FmCli;

/// <summary>
/// A sentence typed in place of a command ("önümüzdeki maç ne zaman", "rinaldiyi sat"): the
/// router turns it into the command it asks for, which then runs as if typed. When the model
/// is not sure it offers the likeliest commands with their share of the vote (three, or five
/// when it is far from sure) instead of guessing; what a call needs and the sentence leaves
/// open is asked; a command that spends, signs, sells, lets go or cannot be taken back is shown
/// and run only on a yes.
/// </summary>
internal static partial class Program
{
	private static Neighbours? near;
	private static Embedder? embedder;

	/// <summary>Commands of the CLI's own (no tool) that read no words: "go attacking" is a sentence, not `go`.</summary>
	private static readonly HashSet<string> TakesNoWords = ["go"];

	/// <summary>
	/// A line is a sentence, not a command, when it has more than one word and no --option, and
	/// does not start with a short alias such as `p`. One that starts with a command's own name is
	/// a sentence only when that command takes no free text and the rest is not numbers and its own
	/// words: "next 3", "dugout 2 uygula" and "player rinaldi" stay commands, "next opponent" or
	/// "table please" do not. A one-word
	/// line stays a command, as does "squad --fitness"; "kadro ne" or "maç ne zaman" start with
	/// an alias but read as sentences. An alias of a command no tool runs (`sor`, `planla`, `hafıza`)
	/// stays that command: it reads its words itself.
	/// </summary>
	public static bool IsSentence(string[] args) =>
		// fm "maç ne zaman" arrives as one argument
		string.Join(' ', args).Split(' ', StringSplitOptions.RemoveEmptyEntries) is var words
		&& words.Length > 1
		&& !words.Any(w => w.StartsWith("--", StringComparison.Ordinal))
		&& (CommandNames.Contains(words[0]) ? (!Mcp.TakesText(words[0]) || TakesNoWords.Contains(words[0]))
			&& !words.Skip(1).All(w => w.All(char.IsDigit) || CommandFlags.GetValueOrDefault(words[0], []).Contains(Nl.Text.Fold(w)))
			// "p rinaldi" is player; "i want to talk to him" is no inbox, which reads no words
			: !(words[0].Length <= 2 && CommandAliases.TryGetValue(words[0], out var meant) && (words.Length == 2 || Mcp.TakesText(meant)))
				// "sor kaç puanımız var", "hafıza sil 2": an alias of a command of the CLI's own (no tool), which reads its words itself
				&& !(CommandAliases.TryGetValue(Nl.Text.Fold(words[0]), out var own) && Mcp.OwnCommand(own)));

	/// <summary>
	/// Plain words, three or more, with no option and no quoted phrase among them; two, when the command they start
	/// with took none of them (its usage, 64: "shortlist him").
	/// </summary>
	internal static bool CouldBeSentence(string[] words, int code = 1) =>
		words.Length >= (code == 64 ? 2 : 3) && Model() != null && !words.Any(w => w.StartsWith('-') || w.Contains(' '));

	/// <summary>
	/// A word alone that is no command ("devam") and that the model surely reads as asking for one; any other such
	/// word is told as an unknown command, with the command it is near to.
	/// </summary>
	internal static bool IsSureWord(string[] words) =>
		words is [var word] && word.Length > 1 && word.All(char.IsLetter) && !IsCommandWord(word)
		&& Model() is { } model && Nl.Router.Understand(word, model).Calls.Count == 1;

	/// <param name="tried">the line was run as the command it starts with, and that did not understand it</param>
	public static async Task<int> Understand(string sentence, Func<string[], Task<int>> execute, bool tried = false)
	{
		// every sentence and what came of it is kept for looking back (T236)
		Nl.TalkLog.Begin(sentence, tried);
		var code = 1;
		try
		{
			return code = await UnderstandSentence(sentence, words => Nl.TalkLog.Ran(words, execute), tried);
		}
		finally { Nl.TalkLog.End(code, inMatch); }
	}

	private static async Task<int> UnderstandSentence(string sentence, Func<string[], Task<int>> execute, bool tried)
	{
		if (Model() is not { } model)
		{
			Console.Error.WriteLine(L($"unknown command: {sentence.Split(' ')[0]} — for the commands: `help`"));
			Console.Error.WriteLine(L("To ask in a sentence the language model is needed: `fmcli doctor --install` downloads it."));
			return 64;
		}

		var known = await SaveNames();
		// the game's choices in its language, for reading what a sentence asks of them
		await Nl.Meanings.Load(Fm, TrainingMeanings);
		sentence = NameFit.ClubsNamed(sentence, known);
		Nl.Ctx.ClubWords = [.. known.Where(k => k.Kind == SaveName.Club).SelectMany(k => new Nl.Text(k.Name).Words)];
		Nl.Ctx.FullNames = [.. known.Where(k => k.Kind == SaveName.Player).Select(k => new Nl.Text(k.Name).Words.ToArray()).Where(w => w.Length >= 1)];
		var seen = NameFit.StandIn(sentence, known);
		var shut = await ShutNow();
		var understood = Nl.Router.Understand(sentence, model, seen, shut);
		// a training sentence where no training position is kept yet in the game's language: they are read once (their
		// page is opened, as the command does) and the sentence read again, so a position or role it names is found
		if (!Nl.Meanings.Current.Any(m => m.Kind == Nl.Meanings.Position) && understood.Calls is [{ Tool: "fm_training" } training]
		    && training.Args.Count <= 1 && training.Ask.Count == 0 && await ReadTrainingPositions(training.Args["player"]?.GetValue<string>() ?? ""))
			understood = Nl.Router.Understand(sentence, model, seen, shut);
		// a trait taught or dropped and not named, or none kept yet in the game's language: the player's own list is read
		// (his training page opened, as the command does) and the sentence read again; one still not named is asked
		// among his, those it has words of first
		if (understood.Calls is [{ Tool: "fm_training" } taught] && TraitArg(taught) is { } traitArg
		    && (taught.Ask.Contains(traitArg) || !Nl.Meanings.Current.Any(m => m.Kind == Nl.Meanings.Trait))
		    && taught.Args["player"]?.GetValue<string>() is { Length: > 0 } learner && await ReadTraits(learner) is { } his)
		{
			understood = Nl.Router.Understand(sentence, model, seen, shut);
			var list = traitArg == "trait" ? his.Teachable : his.Removable;
			if (understood.Calls is [{ Tool: "fm_training" } again] && again.Ask.Contains(traitArg) && list.Count > 0)
			{
				var near = again.Near.TryGetValue(traitArg, out var few) ? few.Where(list.Contains).ToList() : [];
				again.Near[traitArg] = near.Count > 0 ? near : list;
				if (near.Count > 0) again.More[traitArg] = [.. list.Except(near)];
			}
		}
		// a match preparation set where the game's sessions are not kept yet in its language: they are read once (the
		// week's editor opened and left as it was) and the sentence read again, so the session is asked among them. Also
		// where it is only offered: without a session to ask, it can come second to another tool ("work on penalties…")
		if ((understood.Calls is [{ Tool: "fm_prep" } prep] ? prep.Args.Count == 0 && prep.Ask.Count == 0
		        : understood.Calls.Count == 0 && understood.Options.Any(o => o.Call.Tool == "fm_prep"))
		    && Nl.SessionKinds.Sets(sentence) && await ReadSessions())
			understood = Nl.Router.Understand(sentence, model, seen, shut);
		// a player search where not every attribute is kept yet in the game's language: they are read once (players' cards)
		// and the sentence read again, so an attribute it names is found
		if (!AllAttributesKept
		    && understood.Calls.Concat(understood.Options.Select(o => o.Call)).Any(c => c.Tool == "fm_players") && await ReadAttributes())
			understood = Nl.Router.Understand(sentence, model, seen, shut);
		Nl.TalkLog.Read(understood);
		// smart mode: the cloud model the user set up, asked only when the router is not sure
		if (understood.Calls.Count == 0 && Cloud.Current() is { } cloud)
		{
			Console.WriteLine(Dim(L($"Not sure; asking {cloud.Model}…")));
			understood = await Nl.Router.AskCloud(sentence, model, seen, cloud, understood) ?? understood;
			Nl.TalkLog.Read(understood);
		}
		if (understood.Calls.Count == 0 && understood.Options.Count == 0)
		{
			// Asked for something the game does not take now: that is said, by the command itself.
			if (shut != null && Nl.Router.Understand(sentence, model, seen) is { Calls: [var closed] } && Typed(closed) is { } refused)
			{
				Console.WriteLine(Dim($"→ {Shown(refused)}"));
				return await execute(refused);
			}
			Console.WriteLine(L("No command does that. For the commands: `help`"));
			return 1;
		}

		// A line that starts with the command it means is that command, every word kept: the command says
		// what it does not understand, where a filled-in call would drop the word ("dugout 1 zzz" opening advice 1).
		var typed = sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (!tried && understood.Calls is [var only] && only.Tool == $"fm_{typed[0]}")
		{
			Learned.Next(typed[0]);
			var ran = await execute(typed);
			// The command made nothing of the words, and what the sentence asks only reads: that ("contracts running out").
			if (ran is not (1 or 64) || !SessionShowsStops || !CouldBeSentence(typed) || Mcp.EffectOf(only.Tool, only.Args) != Mcp.Effect.Read) return ran;
			Console.WriteLine(Dim(L("Read as a sentence instead:")));
		}

		// another club's page, read as one of ours: `read --of` that club
		for (var i = 0; i < understood.Calls.Count; i++) understood.Calls[i] = await OfAnother(understood.Calls[i], sentence, known);
		for (var i = 0; i < understood.Options.Count; i++)
			understood.Options[i] = (await OfAnother(understood.Options[i].Call, sentence, known), understood.Options[i].Weight);
		if (understood.Options.Count > 1)
			understood = understood with { Options = [.. understood.Options.DistinctBy(o => Typed(o.Call) is { } t ? string.Join(' ', t) : o.Call.Tool)] };

		var calls = understood.Calls;
		var chosen = false;
		var byEnter = false;
		if (calls.Count == 0)
		{
			(var pick, var own, byEnter) = Choose(understood.Options, known);
			Nl.TalkLog.Picked(own != null ? $"typed: {string.Join(' ', own)}" : pick != null ? $"command: {pick.Tool}{(byEnter ? " (Enter)" : "")}" : "command: none");
			if (own != null) return await RunInstead(own, understood, seen ?? sentence, sentence, execute);
			if (pick == null) return NothingRun;
			calls = [pick];
			chosen = true;
		}

		// A sentence cut in two that is not surely those two: shown whole and asked about before the first of them runs.
		if (understood.Doubt != null && !chosen)
		{
			Console.WriteLine(L("Did you mean this?"));
			foreach (var part in calls) Console.WriteLine($"  {(Typed(part) is { } said ? Shown(said) : part.Tool)}");
			if (!Confirm(L("Run it?"))) return NothingRun;
		}

		var code = 0;
		var done = new List<string>();
		for (var i = 0; i < calls.Count; i++)
		{
			var call = calls[i];
			await DropWeakNames(call);
			await WithLead(call, sentence);
			valuePicks.Clear();
			if (!AskFor(call) || !await NamePlayers(call)) return Stopped(done, calls.Skip(i), NothingRun, calls.Count);
			OptionWords(call);
			if (Typed(call) is not { } words) continue;
			var shown = Shown(words);
			var yes = chosen;
			// a pick from the list, with nothing asked after, was already a yes; one the cloud model and
			// the router agreed on runs by itself only when it changes nothing in the game
			var agreed = understood.FromCloud && !chosen && Mcp.EffectOf(call.Tool, call.Args) != Mcp.Effect.Read;
			// a bare Enter took the first without naming it: what cannot be taken back is still asked
			if (IsWeighty(call) && !AsksItself(call) && (byEnter || !(chosen && call.Ask.Count == 0)) || agreed)
			{
				if (!Confirm(L($"Run `{shown}`?"))) return Stopped(done, calls.Skip(i), NothingRun, calls.Count);
				yes = true;
			}
			else Console.WriteLine(Dim($"→ {shown}"));
			Learned.Next(words[0]);
			OpenedPlayer = null;
			code = await execute(words);
			if (code == 0) KeepLastPlayer(call);
			// a value picked among the few shown, which then ran, is learned for the words it was read from (T234)
			if (code == 0)
				foreach (var (arg, id, said, from) in valuePicks)
					Learned.ValuePicked(new Learned.Value(from, sentence, call.Tool, arg, id, said));
			// what the user chose for a sentence of one ask is learned (the tool only), unless it failed
			if (code == 0 && yes && calls.Count == 1)
				Learned.Chose(new Learned.Sentence(seen ?? sentence, sentence, call.Tool, shown), Rivals(understood, call));
			// a step that failed stops the rest: they were asked for after it, and may count on it
			if (code != 0) return Stopped(done, calls.Skip(i + 1), code, calls.Count);
			done.Add(shown);
		}
		return code;
	}

	/// <summary>
	/// None of the offered commands was meant and the user typed the one that was: it runs, and when it
	/// works the sentence is learned for its tool, like a pick from the list (open since T206).
	/// </summary>
	private static async Task<int> RunInstead(string[] typed, Nl.Router.Understood understood, string text, string sentence, Func<string[], Task<int>> execute)
	{
		var command = Shown(typed);
		Learned.Next(typed[0]);
		var code = await execute(typed);
		if (code == 0 && Mcp.ToolForTyped(typed) is { } tool)
		{
			var rivals = understood.Options.Select(o => Typed(o.Call) is [var name, ..] ? name : null).OfType<string>().Where(n => n != typed[0]);
			Learned.Chose(new Learned.Sentence(text, sentence, tool, command), rivals);
		}
		return code;
	}

	/// <summary>The commands of the other tools the sentence was near: a next command among them puts a choice right.</summary>
	private static IEnumerable<string> Rivals(Nl.Router.Understood understood, Nl.Router.Call chosen) =>
		understood.Options.Select(o => o.Call.Tool).Concat(understood.Tools).Where(t => t != chosen.Tool).Distinct()
			.Select(t => Mcp.CommandFor(t, new JsonObject()) is [var name, ..] ? name : null).OfType<string>()
			.Where(name => name != (Typed(chosen) is [var mine, ..] ? mine : null));

	/// <summary>The exit code of a line left undone: a person said no, a script got nothing it asked for.</summary>
	private static int NothingRun => Ui.Interactive ? 0 : 1;

	private static string Shown(IEnumerable<string> words) => string.Join(' ', words.Select(w => w.Contains(' ') ? $"\"{w}\"" : w));

	/// <summary>
	/// A chain of commands ended before its last: says which ran and which did not, so nothing
	/// is left to guess. A single command says nothing more than its own output.
	/// </summary>
	private static int Stopped(List<string> done, IEnumerable<Nl.Router.Call> left, int code, int asked) =>
		Halfway.Stop(done, left.Select(c => Typed(c) is { } w ? Shown(w) : c.Tool), code, always: asked > 1);

	private static string ModelDir =>
		Environment.GetEnvironmentVariable("FM_NL_MODEL") is { Length: > 0 } dir ? dir
		: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "fm-cli", "nl", "model");

	/// <summary>The model, loaded once and kept for the session; null when it is not installed.</summary>
	private static Neighbours? Model()
	{
		var dir = ModelDir;
		if (near != null) return Taught(near, dir);
		if (!File.Exists(Path.Combine(dir, "model.onnx"))) return null;
		var examples = Neighbours.Embedded();
		if (!Neighbours.Indexed(dir, examples))
			Console.WriteLine(L("Getting the language model ready (only the first time, about half a minute)…"));
		embedder = new Embedder(dir);
		near = new Neighbours(embedder, examples, dir);
		ListKinds.Current = new ArgKinds(embedder, "list-answers.tsv", dir);
		SessionKinds.Asks = new ArgKinds(embedder, "prep-answers.tsv", dir);
		TweakKinds.Current = new ArgKinds(embedder, "tweak-answers.tsv", dir);
		Nl.InstructionKinds.Embedder = embedder;
		Nl.InstructionKinds.CacheDir = dir;
		AmountKinds.Current = new ArgKinds(embedder, "amount-answers.tsv", dir, AmountKinds.Masked);
		learnedFrom = null;
		return Taught(near, dir);
	}

	/// <summary>
	/// The tools that do something while a match is on: no page opens then, and every other command is refused
	/// (measured command by command in a match, 30 Nov 2026).
	/// </summary>
	internal static readonly HashSet<string> TakenInMatch =
	[
		"fm_status", "fm_match", "fm_sub", "fm_shout", "fm_tweak", "fm_dugout", "fm_pause", "fm_talk", "fm_dialog",
		"fm_tactic", "fm_tactic_set", "fm_tactic_role", "fm_tactic_instructions", "fm_tactic_pi", "fm_tactic_personal", "fm_tactic_file",
		"fm_squad", "fm_board", "fm_contracts", "fm_internationals", "fm_diff", "fm_saves", "fm_save", "fm_load", "fm_continue", "fm_stop", "fm_doctor",
		"fm_buttons", "fm_press", "fm_dropdowns", "fm_select", "fm_type", "fm_pages",
	];

	/// <summary>
	/// What the game cannot take now, by its own state. With a match on: every tool not in <see cref="TakenInMatch"/>.
	/// With none: shouts, tweaks, the assistant's in-match advice and the match's pause, playing a match when the next is on another day, and a substitution that is not
	/// two men (with both it is who starts, who sits). Null when the game cannot be asked.
	/// </summary>
	private static async Task<Func<Nl.Router.Call, bool>?> ShutNow()
	{
		inMatch = false;
		try
		{
			inMatch = Field(await Fm.GetJson("state"), "DuringMatch") == "True";
			if (inMatch)
			{
				var ours = await SaveNames();
				var playing = await Playing();
				return call => !TakenInMatch.Contains(call.Tool)
					// the result at once is only given before the team sheet is in
					|| call.Tool == "fm_match" && call.Args["mode"] is JsonValue mode && mode.ToString() == "instant"
					|| Nl.Router.BringsOnPlaying(call, ours, playing);
			}
		}
		catch (Exception e) when (e is FmError or FmUnavailable or FmBusy or HttpRequestException or TaskCanceledException) { return null; }
		var noMatch = newsBefore?.MatchDays is > 0;
		return call => call.Tool is "fm_shout" or "fm_tweak" or "fm_dugout" or "fm_pause" || noMatch && call.Tool == "fm_match"
			|| call.Tool == "fm_sub" && !(call.Args.ContainsKey("on") && call.Args.ContainsKey("off"));
	}

	/// <summary>The ids of our eleven playing now, by the match's own tactic; none when it cannot be read (a stop, a talk).</summary>
	private static async Task<HashSet<string>> Playing()
	{
		try { return [.. (await MatchPositions()).Keys]; }
		catch (Exception e) when (e is FmError or FmBusy or System.Text.Json.JsonException) { return []; }
	}

	/// <summary>A match was on when the last sentence was read (<see cref="ShutNow"/>).</summary>
	private static bool inMatch;

	/// <summary>The values the user picked among the few shown for the call being asked (T234): kept once it runs.</summary>
	private static readonly List<(string Arg, string Id, string Shown, string From)> valuePicks = [];

	/// <summary>The kind of /meanings choice an instruction call's value is, when it was asked among the game's options.</summary>
	private static string? OptionOf(Nl.Router.Call call) => call.Near.ContainsKey("value") ? call.Tool switch
	{
		"fm_tactic_pi" => Nl.Meanings.Player,
		"fm_tactic_instructions" => Nl.Meanings.Team,
		_ => null,
	} : null;

	/// <summary>The trait argument a training call teaches or drops by (said or asked); null for another.</summary>
	private static string? TraitArg(Nl.Router.Call call) =>
		new[] { "trait", "trait_remove" }.FirstOrDefault(a => call.Args.ContainsKey(a) || call.Ask.Contains(a));

	/// <summary>
	/// An option picked by the game's id is handed to the command by the instruction's and the option's numbers in the
	/// tactic's data ("#3" "#22"): names differ by language and save, the numbers do not (T233).
	/// </summary>
	private static void OptionWords(Nl.Router.Call call)
	{
		// a training focus, read by its number in the game's data: the command takes its name in the game's language now
		if (call.Tool == "fm_training" && call.Args["focus"]?.GetValue<string>() is { } focus && Nl.Meanings.Of(Nl.Meanings.Focus, focus) is { } f)
			call.Args["focus"] = f.Full;
		// a training position and role, read by the game's flag for the position: the command takes their names as the
		// game's list shows them now
		if (call.Tool == "fm_training" && call.Args["position"]?.GetValue<string>() is { } place && Nl.Meanings.Of(Nl.Meanings.Position, place) is { } p)
			call.Args["position"] = p.Full;
		// an attribute, read by the game's number for it: the search takes its English name, which it holds by the game's code
		if (call.Tool == "fm_players" && call.Args["attributes"] is System.Text.Json.Nodes.JsonArray conditions)
			call.Args["attributes"] = new System.Text.Json.Nodes.JsonArray([.. conditions.Select(x => x?.GetValue<string>() ?? "")
				.Select(x => System.Text.RegularExpressions.Regex.Match(x, @"^(\d+)(.*)$") is { Success: true } a && Nl.Meanings.Of(Nl.Meanings.Attribute, a.Groups[1].Value) is { } attribute
					? attribute.Full + a.Groups[2].Value : x).Select(x => (System.Text.Json.Nodes.JsonNode)x)]);
		// a trait, read by the menu entry's name: the command takes its words as the menu shows them now
		foreach (var arg in new[] { "trait", "trait_remove" })
			if (call.Tool == "fm_training" && call.Args[arg]?.GetValue<string>() is { } move && Nl.Meanings.Of(Nl.Meanings.Trait, move) is { } t)
				call.Args[arg] = t.Name;
		if (OptionOf(call) is not { } kind || call.Args["value"]?.GetValue<string>() is not { } id || Nl.Meanings.Of(kind, id) is not { } m) return;
		call.Args["name"] = $"#{m.GroupNo}";
		call.Args["value"] = $"#{m.No}";
	}

	/// <summary>
	/// The rest of an instruction's options in the game's own order (instruction, then option), easier to look through;
	/// tweaks as read, the nearest first.
	/// </summary>
	private static List<string> Ordered(Nl.Router.Call call, List<string> rest) => OptionOf(call) is { } kind
		? [.. rest.OrderBy(id => Nl.Meanings.Of(kind, id)?.GroupNo ?? long.MaxValue).ThenBy(id => Nl.Meanings.Of(kind, id)?.No ?? long.MaxValue)]
		: rest;

	/// <summary>
	/// A row typed by its id (the game's, as /meanings and the tweaks name them), as a script picks one; ids from
	/// <paramref name="after"/> on are rows past the menu's own (the cancel row between).
	/// </summary>
	private static Ui.RowSaid RowById(List<string> ids, int after) => (string line, out int? row) =>
	{
		var at = ids.FindIndex(id => id.Equals(line.Trim(), StringComparison.OrdinalIgnoreCase));
		row = at < 0 ? null : at < after - 1 ? at : at + 1;
		return at >= 0;
	};

	/// <summary>A value picked among a few shown: noted when the reader said which words it read them from.</summary>
	private static void PickedValue(Nl.Router.Call call, string name, string id, string shown)
	{
		Nl.TalkLog.Picked($"{name}: {id}");
		if (call.Near.ContainsKey(name) && call.NearFrom.TryGetValue(name, out var from) && from.Length > 0)
			valuePicks.Add((name, id, shown, from));
	}

	private static string? learnedFrom;

	/// <summary>The user's own sentences put in the vote, again whenever the file has changed (a session goes on learning).</summary>
	private static Neighbours Taught(Neighbours model, string dir)
	{
		var stamp = File.Exists(Learned.File) ? $"{File.GetLastWriteTimeUtc(Learned.File).Ticks}" : "";
		if (stamp == learnedFrom) return model;
		var store = Learned.Load();
		model.Learn(Learned.Examples(store), dir);
		Nl.TweakKinds.Current?.Learn(Learned.Values(store, "fm_tweak", "tweak"));
		learnedFrom = stamp;
		return model;
	}

	/// <summary>
	/// The command as a person would type it: the tool's words without the --json some tools add
	/// for a model reading them, since here a person reads the output.
	/// </summary>
	private static string[]? Typed(Nl.Router.Call call) =>
		Mcp.CommandFor(call.Tool, call.Args) is { } words ? [.. words.Where(w => w != "--json")] : null;

	/// <summary>A call that cannot be taken back and matters (Mcp.Effect.Weighty): shown and run only on a yes.</summary>
	internal static bool IsWeighty(Nl.Router.Call call) => Mcp.EffectOf(call.Tool, call.Args) == Mcp.Effect.Weighty;

	/// <summary>
	/// The commands that show what they will do and ask at a terminal before doing it (an offer answered, a player
	/// offered round or let go, staff let go, a friendly proposed, contract terms on their card): asking here too would ask twice, and say less.
	/// </summary>
	private static bool AsksItself(Nl.Router.Call call) =>
		Ui.Interactive && call.Tool is ("fm_offers" or "fm_propose" or "fm_release" or "fm_staff_fire" or "fm_friendly" or "fm_contract"
			or "fm_save" or "fm_saves" or "fm_board_request" or "fm_tactic_clear" or "fm_tactic_file")
		&& !(Typed(call) ?? []).Any(w => w is "--yes" or "--sign" or "--cancel");

	/// <summary>
	/// The likely commands, each with its share of the vote and a short line of what that call does
	/// with its arguments. Enter takes the first (ByEnter: a weighty one is still asked); 0 says none is meant and asks for the command that
	/// is (Typed), which runs and is learned for the sentence. Null when nothing is chosen.
	/// </summary>
	private static (Nl.Router.Call? Pick, string[]? Typed, bool ByEnter) Choose(List<(Nl.Router.Call Call, float Weight)> options, List<SaveName> known)
	{
		Console.WriteLine(options.Count == 1 ? L("Did you mean this?") : L("Did you mean one of these?"));
		var described = CommandDescriptions();
		var rows = options.Select(o =>
		{
			var call = ShownNames(o.Call, known);
			// a choice held by the game's id is shown as the command will take it (its words, not its number)
			var said = call with { Args = (JsonObject)call.Args.DeepClone() };
			OptionWords(said);
			var words = Typed(said) ?? [call.Tool];
			// an argument still to be asked stands empty in the words
			var shown = string.Join(' ', words.Select(w => w.Length == 0 ? "…" : w.Contains(' ') ? $"\"{w}\"" : w));
			var share = o.Weight == Nl.Router.FromCloudWeight ? L("ai").PadLeft(4) : $"{o.Weight * 100,3:0}%";
			var about = CallLines.Of(call.Tool, call.Args, (arg, value) => ChoiceText(call.Tool, arg, value))
				?? Short(described.GetValueOrDefault(words[0], ""));
			return (shown, share, about);
		}).ToList();
		var width = Math.Min(rows.Max(r => r.shown.Length), 40);
		for (var i = 0; i < rows.Count; i++)
			Console.WriteLine($"  {i + 1}. {rows[i].shown.PadRight(width)}  {rows[i].share}  {Dim(rows[i].about)}");
		// one is as a list of one: Enter takes it, as it takes the first of several (a weighty one is still asked)
		if (options.Count == 1) return Confirm(L("Run it?"), out var byEnter, yes: true) ? (options[0].Call, null, byEnter) : (null, null, false);
		Console.Write(L($"Which one (1-{options.Count}, Enter: 1, 0: none)? "));
		var answer = TestMarks.ReadLine("list")?.Trim();
		// no input at all (a script's closed stdin) picks nothing; an empty line is Enter
		if (answer == null) return (null, null, false);
		if (AnotherLine(answer)) return (null, null, false);
		if (answer.Length == 0) return (options[0].Call, null, true);
		if (int.TryParse(answer, out var n) && n >= 1 && n <= options.Count) return (options[n - 1].Call, null, false);
		if (answer != "0") return (null, null, false);
		Console.Write(L("Which command did you mean (Enter: nothing)? "));
		var meant = TestMarks.ReadLine("command") ?? "";
		var typed = meant.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (typed.Length == 0) return (null, null, false);
		if (!CommandNames.Contains(typed[0]))
		{
			if (AnotherLine(meant.Trim())) return (null, null, false);
			Console.WriteLine(L($"unknown command: {typed[0]} — for the commands: `help`"));
			return (null, null, false);
		}
		return (null, typed, false);
	}

	internal static string Dim(string text) => Ui.Rich ? $"\u001b[2m{text}\u001b[0m" : text;

	private static string Short(string text) => text.Length <= 60 ? text : text[..57] + "…";

	/// <summary>
	/// The question for an argument a sentence left open, by "tool.argument" or, for the rest, by
	/// the argument's name. In English here, in the game's language on screen (labels-turkish.tsv).
	/// </summary>
	internal static readonly Dictionary<string, string> Questions = new()
	{
		["fm_tweak.tweak"] = "Which tactical tweak?",
		["fm_match.mode"] = "How do you want to play the match?",
		["fm_approach.move"] = "What kind of move?",
		["fm_scout_focus.action"] = "What to do with the recruitment focus?",
		["fm_tactic_set.setting"] = "Which setting?",
		["fm_load.name"] = "Which save?",
		["fm_load.save"] = "Save the current game first?",
		["fm_stop.save"] = "Save before closing?",
		["fm_tactic_file.save"] = "Name to save the tactic as?",
		["fm_staff_fire.name"] = "Which member of staff?",
		["fm_staff_hire.name"] = "Who to approach for the staff?",
		["fm_compare.a"] = "First player?",
		["fm_compare.b"] = "Second player?",
		["fm_reply.answer"] = "Which answer (number or a piece of its text)?",
		["fm_dugout.number"] = "Which piece of advice (its number)?",
		["fm_captains.captain"] = "Who is the new captain?",
		["fm_scout_focus.priority"] = "How important is it?",
		["fm_holiday.until"] = "Until when?",
		["kind"] = "Which set piece?",
		["side"] = "Which side?",
		["player"] = "Which player?",
		["name"] = "Which player?",
		["person"] = "Who?",
		["page"] = "Which page?",
		["label"] = "Which control (its label)?",
		["where"] = "Which players (e.g. age<23 and position=ST)?",
		["message"] = "Which message (number or a piece of its subject)?",
		["text"] = "Search for what?",
		["list"] = "Which list?",
		["choice"] = "Which choice?",
		["position"] = "Which position (e.g. ST, DC)?",
		["trait"] = "Which trait?",
		["trait_remove"] = "Which trait should he drop?",
		["length"] = "For how long (e.g. 1 month)?",
		["on"] = "Who comes on?",
		["off"] = "Who comes off?",
		["club"] = "Which club?",
		["month"] = "Which month?",
		["competition"] = "Which competition?",
		["slot"] = "Which tactic slot (1-3)?",
		["day"] = "Which day?",
		["offer"] = "Which offer?",
		["answer"] = "Which answer?",
		["number"] = "Which number?",
	};

	/// <summary>What a choice of an argument means, by "tool.argument=value" or "argument=value".</summary>
	internal static readonly Dictionary<string, string> AskChoices = new()
	{
		["fm_match.mode=instant"] = "Instant result (the staff play it)",
		["fm_match.mode=play"] = "Play it, with the team talks",
		["fm_match.mode=play_no_talk"] = "Play it, skipping the team talks",
		["fm_approach.move=interest"] = "Show interest",
		["fm_approach.move=enquire"] = "Ask his club what it would take",
		["fm_approach.move=trial"] = "Invite him on trial",
		["fm_scout_focus.priority=top"] = "Top priority",
		["fm_scout_focus.priority=standard"] = "Standard priority",
		["fm_scout_focus.priority=ongoing"] = "Ongoing",
		["fm_scout_focus.action=new"] = "Set up a new focus",
		["fm_scout_focus.action=edit"] = "Change a focus",
		["fm_scout_focus.action=areas"] = "List the areas",
		["fm_scout_focus.action=remove"] = "Stop a focus",
		["fm_scout_focus.action=restart"] = "Restart a focus",
		["fm_scout_focus.action=staff"] = "List the scouts",
		["fm_tactic_set.setting=mentality"] = "Mentality",
		["fm_tactic_set.setting=style"] = "Style",
		["kind=corner"] = "Corner",
		["kind=freekick"] = "Free kick",
		["kind=wide"] = "Wide free kick",
		["kind=deep"] = "Deep free kick",
		["kind=throw"] = "Throw-in",
		["side=right"] = "Right side",
		["side=left"] = "Left side",
		["answer=view"] = "View it",
		["answer=accept"] = "Accept",
		["answer=stall"] = "Stall",
		["answer=reject"] = "Reject",
		["fm_holiday.until=week"] = "For a week",
		["fm_holiday.until=month"] = "For a month",
		["fm_holiday.until=match"] = "Until the next match",
		["fm_setpieces.delivery=in"] = "Inswinging",
		["fm_setpieces.delivery=out"] = "Outswinging",
		["fm_vision.action=suggest"] = "Suggest",
		["fm_vision.action=undo"] = "Undo",
		["fm_vision.action=reset"] = "Reset",
		["fm_vision.action=confirm"] = "Confirm",
		["fm_vision.action=end"] = "End the meeting",
		["fm_vision.action=plan"] = "The plan",
		["fm_pause.do=pause"] = "Pause",
		["fm_pause.do=resume"] = "Play on",
		["fm_pause.do=skip"] = "Skip the replay",
		["fm_scout_teams.action=top"] = "Move to the top",
		["fm_scout_teams.action=cancel"] = "Cancel",
		["fm_transferroom.action=offer"] = "Offer a player",
		["fm_transferroom.action=activity"] = "The players offered",
		["fm_transferroom.action=wanted"] = "Our requirements",
		["fm_transferroom.action=responses"] = "The replies",
		["fm_transferroom.action=new"] = "A new requirement",
		["fm_transferroom.action=delete"] = "Delete a requirement",
		["fm_transferroom.action=agents"] = "The agents",
		["fm_transferroom.action=discard"] = "Discard",
		["fm_schedule_week.do=copy"] = "Copy the week",
		["fm_schedule_week.do=paste"] = "Paste a week",
		["fm_schedule_week.do=clear"] = "Clear the week",
		["action=move"] = "Move",
		["action=add"] = "Add",
		["action=remove"] = "Remove",
		["action=suggest"] = "Suggest",
	};

	private static string Question(string tool, string arg) =>
		L(Questions.GetValueOrDefault($"{tool}.{arg}") ?? Questions.GetValueOrDefault(arg) ?? $"{arg}?");

	private static string ChoiceText(string tool, string arg, string value) =>
		L(AskChoices.GetValueOrDefault($"{tool}.{arg}={value}") ?? AskChoices.GetValueOrDefault($"{arg}={value}") ?? value);

	/// <summary>Asks for what the call needs and the sentence did not say; false when one is left empty.</summary>
	private static bool AskFor(Nl.Router.Call call)
	{
		foreach (var name in call.Ask)
		{
			// A match already on is only played on.
			if (inMatch && call.Tool == "fm_match" && name == "mode")
			{
				call.Args[name] = "play";
				continue;
			}
			var schema = Mcp.ArgumentSchema(call.Tool, name);
			var question = Question(call.Tool, name);
			if (schema?["type"]?.GetValue<string>() == "boolean")
			{
				call.Args[name] = Confirm(question);
				// another sentence typed there is no "no": nothing of this one is done
				if (NextLine != null) return false;
				continue;
			}
			var choices = call.Near.TryGetValue(name, out var few) ? few : schema?["enum"] is JsonArray e ? e.Select(c => c!.GetValue<string>()).ToList() : [];
			if (choices.Count > 0)
			{
				string Show(string c) => call.Tool == "fm_tweak" && name == "tweak" ? TweakWord(c)
					: call.Tool == "fm_training" && name == "focus" && Nl.Meanings.Of(Nl.Meanings.Focus, c) is { } focus ? focus.Name
					: call.Tool == "fm_prep" && name == "focus" && Nl.Meanings.Of(Nl.Meanings.Session, c) is { } session ? session.Name
					: call.Tool == "fm_training" && name == "position" && Nl.Meanings.Of(Nl.Meanings.Position, c) is { } place ? place.Full.Replace(">", " › ")
					: call.Tool == "fm_training" && name is "trait" or "trait_remove" && Nl.Meanings.Of(Nl.Meanings.Trait, c) is { } move ? (move.GroupName.Length > 0 ? $"{move.GroupName}: {move.Name}" : move.Name)
					: few != null && OptionOf(call) is { } kind && Nl.Meanings.Of(kind, c) is { } m ? $"{m.GroupName}: {m.Name}"
					: ChoiceText(call.Tool, name, c);
				var shown = choices.Select(Show).ToList();
				// the rest of the kind, after the few shown: the one meant may not be among them, and a pick there is
				// learned like one of the few, so the same words have it first the next time
				var more = few != null && call.More.TryGetValue(name, out var rest) && rest.Count > 0 ? Ordered(call, rest) : null;
				var rows = more != null ? [.. shown, L("More…")] : shown;
				// the menu takes its number, its words or the arrows; a sentence that is none of them is the next line
				if (Ui.Interactive)
				{
					// one of the rest typed here by its id or its words is taken as well: rows after the cancel row
					var restSaid = more?.Select(Show).ToList();
					Ui.RowSaid? ofRest = more == null ? null : (string line, out int? to) =>
					{
						var t = line.Trim();
						var j = more.FindIndex(id => id.Equals(t, StringComparison.OrdinalIgnoreCase)) is var k and >= 0 ? k
							: restSaid!.FindIndex(w => Nl.Text.Fold(w) == Nl.Text.Fold(t));
						var i = choices.FindIndex(id => id.Equals(t, StringComparison.OrdinalIgnoreCase));
						to = i >= 0 ? i : j >= 0 ? choices.Count + 1 + j : null;
						return to != null;
					};
					if (Ui.Ask(question, rows, cancel: L("None"), rowSaid: ofRest) is not { } row) return false;
					var (list, words) = (choices, shown);
					if (row > choices.Count && more != null)
						(list, words, row) = (more, restSaid!, row - choices.Count - 1);
					else if (row == choices.Count && more != null)
					{
						(list, words) = (more, [.. more.Select(Show)]);
						// one of the few typed here by its id is taken too: rows after the cancel row
						if (Ui.Ask(question, words, cancel: L("None"), rowSaid: RowById([.. more, .. choices], more.Count + 1)) is not { } other) return false;
						if (other > more.Count) (list, words, other) = (choices, shown, other - more.Count - 1);
						row = other;
					}
					call.Args[name] = list[row];
					PickedValue(call, name, list[row], words[row]);
					continue;
				}
				var (all, said) = (choices, shown);
				Console.WriteLine(question);
				for (var i = 0; i < rows.Count; i++) Console.WriteLine($"  {i + 1}. {rows[i]}");
				Console.Write(L($"Which one (1-{rows.Count}, Enter: none)? "));
				var typed = TestMarks.ReadLine("which")?.Trim() ?? "";
				if (more != null && int.TryParse(typed, out var asked) && asked == rows.Count)
				{
					(all, said) = (more, [.. more.Select(Show)]);
					for (var i = 0; i < all.Count; i++) Console.WriteLine($"  {i + 1}. {said[i]}");
					Console.Write(L($"Which one (1-{all.Count}, Enter: none)? "));
					typed = TestMarks.ReadLine("which")?.Trim() ?? "";
				}
				var at = int.TryParse(typed, out var n) && n >= 1 && n <= all.Count ? n - 1
					: all.FindIndex(c => c.Equals(typed, StringComparison.OrdinalIgnoreCase)) is var i2 and >= 0 ? i2
					: said.FindIndex(c => Nl.Text.Fold(c) == Nl.Text.Fold(typed));
				if (at < 0)
				{
					AnotherLine(typed);
					return false;
				}
				call.Args[name] = all[at];
				PickedValue(call, name, all[at], said[at]);
				continue;
			}
			// a player the sentence did not name: the one last named in this session is offered ("bu
			// oyuncuyu kısa listeye ekle", "teklifi 4 milyona çıkar"), shown, never taken unasked
			var last = PlayerArgs.TryGetValue(call.Tool, out var playerArgs) && playerArgs.Contains(name) ? lastPlayer : null;
			// "teklifi gönder": the offer just drawn up; what runs is shown with his name and asked before it is sent
			if (last != null && call.Tool == "fm_offer" && call.Args["send"] is JsonValue sent && sent.TryGetValue<bool>(out var send) && send)
			{
				call.Args[name] = last;
				continue;
			}
			Console.Write(last != null ? $"{question} {L($"(Enter: {last})")} " : $"{question} ");
			// Enter takes the one offered; the end of the input takes nothing
			if (TestMarks.ReadLine("text")?.Trim() is not { } answer) return false;
			if (answer.Length == 0 && last != null) answer = last;
			if (answer.Length == 0) return false;
			// no length, no position in it: something else was said ("kimler sakat")
			if ((name == "length" && Nl.Router.LengthSaid(answer) == null || name == "position" && !Nl.Router.PositionSaid(answer)
				|| (name is "player" or "name" or "person") && !NamesSomeone(answer)) && AnotherLine(answer)) return false;
			call.Args[name] = answer;
		}
		return true;
	}

	/// <summary>A yes or no. <paramref name="yes"/>: an empty line (Enter) is yes; no input at all (a closed stdin) is still no.</summary>
	private static bool Confirm(string question, bool yes = false) => Confirm(question, out _, yes);

	/// <inheritdoc cref="Confirm(string, bool)"/>
	/// <param name="byEnter">the answer was an empty line</param>
	private static bool Confirm(string question, out bool byEnter, bool yes = false)
	{
		byEnter = false;
		while (true)
		{
			Console.Write($"{question} {(yes ? L("[Y/n]") : L("[y/N]"))} ");
			if (TestMarks.ReadLine("yesno")?.Trim() is not { } answer) return false;
			if (answer.Length == 0) return (byEnter = true) && yes;
			if (IsYes(answer)) return true;
			if (IsNo(answer) || AnotherLine(answer)) return false;
			// "yeah", "hm": neither, so asked again
			if (!Ui.Interactive || Session.Split(answer).Length > 1) return false;
		}
	}

	/// <summary>A command's own name typed alone ("squad"), unless it is a name in the save as well.</summary>
	private static bool CommandAlone(string[] words) =>
		words is [{ Length: > 2 } word] && (CommandNames.Contains(word) || CommandAliases.ContainsKey(Nl.Text.Fold(word))) && !SaysSaveName([Nl.Text.Fold(word)]);

	/// <summary>
	/// Whether the answer to "which player?" can be a name: one of the save's, a word or two that are no command, or words
	/// that are for the most part no words of a sentence ("ok send it", "let nac have marijn on loan" are sentences).
	/// </summary>
	private static bool NamesSomeone(string answer)
	{
		if (CommandAlone(Session.Split(answer))) return false;
		var words = new Nl.Text(answer).Words;
		// Two words, none of them a name of the save, that the model surely reads as a command ("kimler sakat"),
		// unless the game's search has someone with both in his name ("joao neves" read as `next`).
		if (words.Length == 2 && !SaysSaveName(words) && Model() is { } model
		    && Nl.Router.Understand(answer, model).Calls is [var only] && only.Tool != "fm_player"
		    && !PersonFound(words).GetAwaiter().GetResult()) return false;
		return words.Length < 3 || words.Count(w => Ctx.IsStop(w) || Ctx.IsCommon(w) || Nl.Router.KnowsWord(w)) * 2 < words.Length;
	}

	/// <summary>
	/// A sentence typed in the session in place of the answer asked for: the answer is no, and the sentence is the
	/// session's next line (<see cref="NextLine"/>); so is a command with its words ("ask leonesa for 300k"). One that
	/// starts with a yes or a no is only an answer.
	/// </summary>
	private static bool AnotherLine(string answer)
	{
		var words = Session.Split(answer);
		if (!SessionShowsStops || words.Length == 0 || !(IsSentence(words) || words.Length > 1 && CommandNames.Contains(words[0]) || CommandAlone(words)) || IsYes(words[0]) || IsNo(words[0])) return false;
		NextLine = answer;
		return true;
	}

	/// <summary>
	/// A line typed at a menu (<see cref="Ui.Menu"/>): the row it says, by its number, its text or the user's own
	/// words; the rows' count for the way out. Not Taken: none of them, and it is the session's next line. Null: none
	/// of them, and the menu waits. A yes or a no is only ever said by its own word.
	/// </summary>
	internal static (int? Row, bool Taken)? MenuSaid(List<string> rows, string cancel, string line, bool yesNo)
	{
		var words = Session.Split(line);
		if (words.Length == 0) return null;
		var typed = Nl.Text.Fold(line);
		if (!yesNo && int.TryParse(line, out var n)) return n >= 1 && n <= rows.Count ? (n - 1, true) : null;
		if (yesNo && words.Length <= 2 && IsYes(words[0])) return (0, true);
		if (yesNo && IsNo(words[0])) return (1, true);
		// as shown, whole or its start
		List<string> all = [.. rows, cancel];
		var at = Enumerable.Range(0, all.Count).Where(i => Nl.Text.Fold(all[i].Trim()) == typed).ToList();
		if (at.Count == 0) at = [.. Enumerable.Range(0, all.Count).Where(i => Nl.Text.Fold(all[i].Trim()).StartsWith(typed, StringComparison.Ordinal))];
		if (at is [var row]) return (row, true);
		if (!yesNo)
		{
			var stop = new HeldStop(LinesKind, [], [.. rows.Select((r, i) => (r, new[] { "row", i.ToString(System.Globalization.CultureInfo.InvariantCulture) }))]);
			if (StopAnswer(stop, line) is { } said)
				return said.Command is ["row", var r] ? (int.Parse(r, System.Globalization.CultureInfo.InvariantCulture), true) : NextLine != null ? (null, false) : null;
		}
		return AnotherLine(line) ? (null, false) : null;
	}

	/// <summary>The line the session runs next, typed where an answer was asked for.</summary>
	internal static string? NextLine;

	private static bool IsNo(string answer) => Nl.Text.Fold(answer) is "n" or "no" or "h" or "hayir";

	private static bool IsYes(string answer) => Nl.Text.Fold(answer) is "y" or "yes" or "e" or "evet" or "true";
}
