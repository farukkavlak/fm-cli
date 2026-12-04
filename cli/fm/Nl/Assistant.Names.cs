using System.Text.Json;
using System.Text.Json.Nodes;
using FmCli.Nl;

namespace FmCli;

/// <summary>
/// The names a sentence gives, held by the game's own ids: before a call runs, a player named
/// in it is looked for among the save's people ("rinaldiye", "dadukun", "kalaftı"), and the call
/// gets his full name. Two who fit as well are asked between; one who fits nobody keeps the
/// words typed, and the command looks for him in the game as it would for a typed command. A
/// club named ahead of him ("frosinonenin rinaldi") is not taken for part of his name.
/// </summary>
internal static partial class Program
{
	/// <summary>The arguments that name a player, by tool.</summary>
	private static readonly Dictionary<string, string[]> PlayerArgs = new()
	{
		["fm_player"] = ["name"], ["fm_offer"] = ["name"], ["fm_contract"] = ["name"], ["fm_compare"] = ["a", "b"],
		["fm_numbers"] = ["player"], ["fm_tactic_player"] = ["player"], ["fm_training"] = ["player"], ["fm_intensity"] = ["player"],
		["fm_release"] = ["player"], ["fm_propose"] = ["player"], ["fm_penalties"] = ["player"], ["fm_takers"] = ["player"],
		["fm_happiness"] = ["player"], ["fm_captains"] = ["captain", "vice", "player"], ["fm_tweak"] = ["player"], ["fm_sub"] = ["on", "off"],
		["fm_shortlist_change"] = ["player"], ["fm_listing"] = ["player"], ["fm_scout_player"] = ["player"], ["fm_approach"] = ["player"],
	};

	/// <summary>The player the last command that worked in this session named, as the command was given him.</summary>
	private static string? lastPlayer;

	/// <summary>A command typed in the session that worked: the player it names is kept as a sentence's would be.</summary>
	internal static void NoteTyped(string[] words)
	{
		if (words.Length > 1 && Router.Route(string.Join(' ', words)).Calls is [var call] && Typed(call) is [var command, ..] && command == words[0]) KeepLastPlayer(call);
	}

	/// <summary>
	/// Keeps the player a call that worked named, when it named one alone: by the name his page showed
	/// when the command opened it ("zedadka" typed is Karim Zedadka), else as the call gave him.
	/// </summary>
	private static void KeepLastPlayer(Router.Call call)
	{
		var opened = OpenedPlayer;
		OpenedPlayer = null;
		if (!PlayerArgs.TryGetValue(call.Tool, out var args)) return;
		var named = args.Select(a => call.Args[a] is JsonValue v && v.TryGetValue<string>(out var n) ? n : null).OfType<string>().Where(n => n.Length > 0).ToList();
		// "Name #id" tells one of two of ours apart: it is kept as it is
		if (named is [var one]) lastPlayer = opened != null && !one.Contains('#') ? opened : one;
	}

	/// <summary>The tools whose command opens the player's page, and so takes "Name #id" for one of two with a name.</summary>
	private static readonly HashSet<string> OpensPlayerPage = ["fm_player", "fm_offer", "fm_contract", "fm_release"];

	/// <summary>The tools whose command finds anyone by the game's search, not our own players only.</summary>
	private static readonly HashSet<string> Searches = ["fm_player", "fm_offer", "fm_contract", "fm_approach", "fm_scout_player", "fm_shortlist_change"];

	private static (string Key, List<SaveName> Names)? saveNames;

	/// <summary>
	/// Our players (the youth sides too), our club and the next opponent, by their ids. Kept while
	/// the game's date and our club stay the same. Empty when the game cannot be asked.
	/// </summary>
	private static async Task<List<SaveName>> SaveNames()
	{
		try
		{
			var state = await Fm.GetJson("state");
			var club = await Fm.Pull("Human.Club", "Name,UniqueId");
			var key = $"{Field(state, "Date")}|{Field(club, "UniqueId")}";
			// what was shown in this session, and the clubs the user named (`learned nick`, found by the game's search), by id
			List<SaveName> WithShown(List<SaveName> held)
			{
				List<SaveName> all = [.. held, .. shownPeople.Where(s => held.All(h => h.Id != s.Id || h.Kind != s.Kind))];
				foreach (var n in Learned.Load().Names.Where(n => n.Kind == SaveName.Club))
					if (all.All(k => k.Id != n.Id || k.Kind != SaveName.Club)) all.Add(new SaveName(SaveName.Club, n.Id, n.Full));
				return all;
			}
			if (saveNames is { } kept && kept.Key == key) return WithShown(kept.Names);

			var names = new List<SaveName>();
			void Add(string kind, JsonElement r)
			{
				if (Field(r, "UniqueId") is { Length: > 0 } id && Field(r, "Name") is { Length: > 0 } name && names.All(n => n.Id != id || n.Kind != kind))
					names.Add(new SaveName(kind, id, name, kind == SaveName.Club ? Field(r, "Nickname") : ""));
			}
			// Just after a load the squad can read as ids without names: waited for, the seconds only an upper bound.
			List<JsonElement> players = [];
			await Until(async () =>
			{
				players = (await Fm.Pull("Human.Team.Players", "Name,UniqueId", list: true, seconds: 5)).EnumerateArray().ToList();
				return players.Count > 0 && players.All(p => Field(p, "Name").Length > 0);
			}, seconds: 10, every: 0.1);
			foreach (var p in players.Concat(await YouthPlayers())) Add(SaveName.Player, p);
			Add(SaveName.Club, club);
			Add(SaveName.Club, await Fm.Pull("Human.Team.NextMatchOpponent", "Name,UniqueId,Nickname"));
			// Every club we play this season, from our own fixture list (no page opened): a league's whole field.
			if (await FixtureList(100, 100, "HomeTeam.Name,HomeTeam.UniqueId,HomeTeam.Nickname,AwayTeam.Name,AwayTeam.UniqueId,AwayTeam.Nickname") is { ValueKind: JsonValueKind.Array } fixtures)
				foreach (var f in fixtures.EnumerateArray())
					foreach (var side in new[] { "HomeTeam", "AwayTeam" })
						if (Field(f, $"{side}.UniqueId") is { Length: > 0 } id && Field(f, $"{side}.Name") is { Length: > 0 } name && names.All(n => n.Id != id))
							names.Add(new SaveName(SaveName.Club, id, name, Field(f, $"{side}.Nickname")));
			// The shortlist as `shortlist` last read it here (it is read only with its page open).
			foreach (var s in SeenNames.At(await SeenKey())) if (names.All(n => n.Id != s.Id || n.Kind != s.Kind)) names.Add(s);
			// The players and clubs of the transfer activity: offers made and received, by their ids.
			foreach (var p in await TransferActivityNames()) if (names.All(n => n.Id != p.Id || n.Kind != p.Kind)) names.Add(p);
			saveNames = (key, names);
			return WithShown(names);
		}
		catch (Exception e) when (e is FmError or FmUnavailable or FmBusy or HttpRequestException or JsonException or TaskCanceledException or InvalidOperationException)
		{
			return [];
		}
	}

	/// <summary>A player or club of the save named in the words, by the names read last; a common word or a command's is no name.</summary>
	private static bool SaysSaveName(IEnumerable<string> words)
	{
		var names = (saveNames?.Names ?? []).Concat(shownPeople).SelectMany(n => NameFit.Words(n.Name)).Where(w => w.Length >= 4).ToHashSet();
		return words.Any(w => w.Length >= 4 && !Ctx.IsCommon(w) && !Router.KnowsWord(w) && names.Any(n => NameFit.Fit(w, n) >= NameFit.Ended));
	}

	/// <summary>The save's names read ahead of a sentence that may be a stop's.</summary>
	internal static Task ReadyNames() => SaveNames();

	/// <summary>The shortlist's players and their clubs, by their ids, kept for later sentences.</summary>
	private static async Task KeepShortlistNames(List<JsonElement> players)
	{
		var names = new List<SaveName>();
		foreach (var p in players)
		{
			if (Field(p, "UniqueId") is { Length: > 0 } id) names.Add(new SaveName(SaveName.Player, id, Field(p, "Name")));
			if (Field(p, "Club.UniqueId") is { Length: > 0 } cid && Field(p, "Club.Name") is { Length: > 0 } cname && names.All(n => n.Id != cid))
				names.Add(new SaveName(SaveName.Club, cid, cname));
		}
		SeenNames.Keep("shortlist", await SeenKey(), names);
	}

	/// <summary>
	/// Where names seen on a page hold: our club's id and the save's name, as the game gives them
	/// ("" when either cannot be read). Another save of the same club keeps its own.
	/// </summary>
	private static async Task<string> SeenKey()
	{
		try
		{
			var club = Field(await Fm.Pull("Human.Club", "UniqueId"), "UniqueId");
			var save = Field(await Fm.Pull("app.LastSaveSummary", "GameSummaryGameName"), "GameSummaryGameName");
			return club.Length > 0 && save.Length > 0 ? $"{club}|{save}" : "";
		}
		catch (Exception e) when (e is FmError or FmUnavailable or FmBusy) { return ""; }
	}

	private static async Task<int> PrintSaveNames()
	{
		foreach (var n in await SaveNames()) Console.WriteLine($"{n.Kind}\t{n.Id}\t{n.Name}{(n.Nick.Length > 0 ? $"\t{n.Nick}" : "")}");
		return 0;
	}

	/// <summary>
	/// The players with offers in the club's transfer activity (ours and to us) and the clubs on
	/// the other side of each, by their ids. Empty when there is none or it cannot be read.
	/// </summary>
	private static async Task<List<SaveName>> TransferActivityNames()
	{
		var found = new List<SaveName>();
		try
		{
			var players = await Fm.Pull(Activity, "Person.Name,Person.UniqueId", list: true);
			if (players.ValueKind != JsonValueKind.Array) return found;
			foreach (var player in players.EnumerateArray())
			{
				if (Field(player, "Person.UniqueId") is { Length: > 0 } pid && Field(player, "Person.Name") is { Length: > 0 } pname)
					found.Add(new SaveName(SaveName.Player, pid, pname));
				var offers = await Fm.Pull($"{Field(player, "Row")}.TransferOffers", "BuyingClub.Name,BuyingClub.UniqueId,BuyingClub.MainTeam.Nickname,SellingClub.Name,SellingClub.UniqueId,SellingClub.MainTeam.Nickname", list: true);
				if (offers.ValueKind != JsonValueKind.Array) continue;
				foreach (var o in offers.EnumerateArray())
					foreach (var side in new[] { "BuyingClub", "SellingClub" })
						if (Field(o, $"{side}.UniqueId") is { Length: > 0 } cid && Field(o, $"{side}.Name") is { Length: > 0 } cname)
							found.Add(new SaveName(SaveName.Club, cid, cname, Field(o, $"{side}.MainTeam.Nickname")));
			}
		}
		catch (Exception e) when (e is FmError or FmUnavailable or FmBusy) { }
		return found;
	}

	/// <summary>
	/// The players the call names, put as the save knows them. False when a choice between two
	/// was asked and left unanswered.
	/// </summary>
	/// <summary>
	/// A player argument that is one common word only starting a name ("onu" is no Onuralp, "him"
	/// no Himmet) is taken out and asked for, where the player last named is offered.
	/// </summary>
	private static async Task DropWeakNames(Router.Call call)
	{
		if (!PlayerArgs.TryGetValue(call.Tool, out var args)) return;
		List<SaveName>? known = null;
		foreach (var arg in args)
		{
			if (call.Args[arg] is not JsonValue v || !v.TryGetValue<string>(out var typed)) continue;
			var words = new Nl.Text(typed).Words;
			if (words is not [var word] || !Ctx.IsCommon(word)) continue;
			known ??= await SaveNames();
			if (known.Any(k => k.Kind == SaveName.Player && NameFit.Words(k.Name).Any(w => NameFit.Fit(word, w) >= 3))) continue;
			// "becker" is a common word and a name: kept when the game's own search knows a player by it
			if (!Ctx.IsStop(word) && !Nl.Router.KnowsWord(word) && Searches.Contains(call.Tool)
				&& await InSearch(word, name => NameFit.Words(name).Contains(word))) continue;
			call.Args.Remove(arg);
			if (!call.Ask.Contains(arg)) call.Ask.Add(arg);
		}
	}

	/// <summary>
	/// A word the reader takes for no name can start one: "ben" (Turkish "I") in "Ben Woodburn", "can"
	/// in "Can Uzun". A stop word or a common one just before a player's name, or a common one just after it ("kaid becker"), goes with it only when the game has a
	/// player of both words: one of the save's, or, for a command that opens his page, one its search
	/// finds. Otherwise the name stays as read ("ben rinaldiyi satarım" is Rinaldi).
	/// </summary>
	private static async Task WithLead(Router.Call call, string sentence)
	{
		foundInSearch = null;
		if (!PlayerArgs.TryGetValue(call.Tool, out var args)) return;
		var words = new Nl.Text(sentence).Words;
		List<SaveName>? known = null;
		foreach (var arg in args)
		{
			if (call.Args[arg] is not JsonValue v || !v.TryGetValue<string>(out var typed) || new Nl.Text(typed).Words is not [var first, ..] typedWords) continue;
			var at = Array.FindIndex(words, w => w == first || Ctx.Strip(w) == first);
			if (at < 0) continue;
			// the word before, one the reader takes for no name ("ben woodburn"); the word after, a common one ("kaid becker")
			var after = at + typedWords.Count();
			string[][] wider = [
				.. at >= 1 && words[at - 1] is { Length: >= 2 } lead && (Ctx.IsStop(lead) || lead.Length >= 4 && Ctx.IsCommon(lead) && !Nl.Router.KnowsWord(lead)) && lead.All(char.IsAsciiLetterLower) ? new[] { (string[])[lead, .. typedWords] } : [],
				.. after < words.Length && words[after] is { Length: >= 4 } tail && Ctx.IsCommon(tail) && !Ctx.IsStop(tail) && !Nl.Router.KnowsWord(tail) && tail.All(char.IsAsciiLetterLower)
					? new[] { (string[])[.. typedWords, tail] } : [],
			];
			known ??= await SaveNames();
			foreach (var both in wider)
			{
				var added = both[0] == typedWords[0] ? both[^1] : both[0];
				bool Holds(string name) => NameFit.Words(name).Contains(added) && NameFit.Score(both, name) > 0;
				if (!known.Any(k => k.Kind == SaveName.Player && Holds(k.Name)))
				{
					if (!Searches.Contains(call.Tool) || !await InSearch(string.Join(' ', both), Holds)) continue;
					foundInSearch = string.Join(' ', both);
				}
				call.Args[arg] = string.Join(' ', both);
				break;
			}
		}
	}

	/// <summary>The name the game's search settled for the sentence being read, more of it than the save's own names hold.</summary>
	private static string? foundInSearch;

	/// <summary>Whether the game's search finds a player by the words whose name holds.</summary>
	private static async Task<bool> InSearch(string words, Func<string, bool> holds)
	{
		try { return (await SearchFor(words)).Any(r => Field(r, "Kind") == "Player" && holds(Field(r, "Name"))); }
		catch (Exception e) when (e is FmError or FmUnavailable or FmBusy) { return false; }
	}

	private static async Task<bool> NamePlayers(Router.Call call)
	{
		if (!PlayerArgs.TryGetValue(call.Tool, out var args) || !args.Any(a => call.Args[a] is JsonValue)) return true;
		var known = await SaveNames();
		foreach (var arg in args)
		{
			if (call.Args[arg] is not JsonValue v || !v.TryGetValue<string>(out var typed) || typed.Length == 0) continue;
			// "kevin kelsy", found by the game's search, is no Kévin of ours
			if (typed == foundInSearch) continue;
			if (Named(typed, known, OpensPlayerPage.Contains(call.Tool)) is not { } name) return false;
			call.Args[arg] = WithClub(call, name, typed);
		}
		return true;
	}

	/// <summary>
	/// Another club's offer for one of ours is held by the player and the club ("Baray Samsunspor"):
	/// the typed words that are not his name stay with it.
	/// </summary>
	private static string WithClub(Router.Call call, string name, string typed)
	{
		if (call.Tool != "fm_offer" || call.Args["negotiate"] is not JsonValue n || !n.TryGetValue<bool>(out var talks) || !talks || name.Contains('#')) return name;
		var his = new Nl.Text(name).Words.ToList();
		var club = new Nl.Text(typed).Words.Where(w => !his.Any(t => w.StartsWith(t[..Math.Min(4, t.Length)], StringComparison.Ordinal))).ToList();
		return club.Count > 0 && club.Count < new Nl.Text(typed).Words.Count() ? $"{name} {string.Join(' ', club)}" : name;
	}

	/// <summary>The name to give the command for what was typed; null when a choice was left unanswered.</summary>
	internal static string? Named(string typed, List<SaveName> known, bool byId = false)
	{
		var (words, players) = Fits(typed, known);
		if (words.Count == 0) return typed;
		if (players.Count == 0) return string.Join(' ', words);
		var who = players[0];
		if (players.Count > 1)
		{
			// the one the user picked for these words before, while he is still in the save
			var key = string.Join(' ', words);
			if (Learned.IdFor(key, SaveName.Player, players.Select(p => p.Id)) is { } id) who = players.First(p => p.Id == id);
			else
			{
				if (!Ui.Interactive) return key;
				if (Ui.Ask(L($"Which player: '{typed}'?"), [.. players.Select(p => p.Name)], cancel: L("None")) is not { } at) return null;
				who = players[at];
				Learned.Picked(key, SaveName.Player, who.Id, who.Name);
			}
		}
		// Two of ours with one name are told apart by the id, as `player` reads it.
		return byId && known.Count(k => k.Kind == SaveName.Player && k.Name == who.Name) > 1 ? $"{who.Name} #{who.Id}" : who.Name;
	}

	/// <summary>The words of a typed name and the save's players they fit, best first.</summary>
	private static (List<string> Words, List<SaveName> Players) Fits(string typed, List<SaveName> known)
	{
		var words = new Nl.Text(typed).Words.ToList();
		if (words.Count == 0) return (words, []);
		var players = NameFit.Who(words, known, SaveName.Player);
		// "frosinonenin rinaldi": the club's words are not his name.
		if (players.Count == 0 && NameFit.ClubFirst(words, known) is { } split)
		{
			words = [.. split.Left];
			players = NameFit.Who(words, known, SaveName.Player);
		}
		// "salifounun bilgilerini": a word the reader took into the name that is no part of one
		if (players.Count == 0 && NameFit.Within(words, known, SaveName.Player) is { } part) (words, players) = part;
		return (words, players);
	}

	/// <summary>
	/// The call as the list of likely commands shows it: each player it names put as the save knows
	/// him when that is sure without asking (one fits, or the one picked for these words before);
	/// otherwise as typed. The call itself is left as it is: its names are settled once it is chosen.
	/// </summary>
	private static Router.Call ShownNames(Router.Call call, List<SaveName> known)
	{
		if (!PlayerArgs.TryGetValue(call.Tool, out var args) || known.Count == 0) return call;
		var shown = (JsonObject)call.Args.DeepClone();
		foreach (var arg in args)
		{
			if (shown[arg] is not JsonValue v || !v.TryGetValue<string>(out var typed) || typed.Length == 0) continue;
			var (words, players) = Fits(typed, known);
			var learned = players.Count > 1 ? Learned.IdFor(string.Join(' ', words), SaveName.Player, players.Select(p => p.Id)) : null;
			if (players.Count == 1) shown[arg] = WithClub(call, players[0].Name, typed);
			else if (learned != null) shown[arg] = WithClub(call, players.First(p => p.Id == learned).Name, typed);
		}
		return call with { Args = shown };
	}
}
