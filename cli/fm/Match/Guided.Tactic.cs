using System.Text.Json;

namespace FmCli;

internal static partial class Program
{
	private static async Task<int> Tactic(bool json, string[] args)
	{
		var words = Words(args).ToList();
		if (words.Count > 0 && words[0] == "new") return await TacticNew(words.Skip(1).ToList(), args.Contains("--dry"));

		if (!await Fm.InGame())
		{
			Console.Error.WriteLine(L("No save is loaded. Load one with `fmcli continue`."));
			return 69;
		}

		var dry = args.Contains("--dry");
		var wanted = words.Count > 1 ? words[1] : null;
		// Positions are shown, and may be typed, in the game's own codes.
		await EngineTexts.Positions(Fm);

		// During a match the planner's pages are gone; the match screen has its own list.
		if (words.Count > 0 && words[0] == "mentality" && Field(await Fm.GetJson("state"), "DuringMatch") == "True")
			return await MatchMentality(wanted, dry);
		if (words.Count > 0 && words[0] == "role" && Field(await Fm.GetJson("state"), "DuringMatch") == "True")
			return await MatchRole(words.Skip(1).ToList(), args.Contains("--oop"), dry);

		switch (words.Count > 0 ? words[0] : "")
		{
			case "": break;
			// Each setting is a dropdown on the planner, known by the data it writes.
			case "mentality": return await TacticSetting(L("Mentality"), "MentalityString", "Tactic.MentalityDropdown", wanted, dry);
			case "style": return await TacticSetting(L("Style"), "Style", "tactic.TacticalStyleDropdown", wanted, dry);
			// "pick DL" once ran the whole Quick Pick and replaced two starters (29 April 2029).
			case "pick" when words.Count > 1:
				Console.Error.WriteLine(L("tactic pick lets the assistant choose the whole eleven and takes nothing after it. For one position: tactic player <position> <player>"));
				return 64;
			case "pick": return await TacticPick(dry, youth: args.Contains("--youth"));
			case "role": return await TacticRole(words.Skip(1).ToList(), args.Contains("--oop"), dry);
			case "player" when args.Contains("--clear"): return await TacticClearPlace(words.Skip(1).ToList(), dry);
			case "personal" or "kisisel": return await TacticPersonal(json, words.Skip(1).ToList(), dry);
			case "player": return await TacticPlayer(words.Skip(1).ToList(), dry);
			case "bench": return await TacticBench(words.Skip(1).ToList(), dry);
			case "slot": return await TacticSlot(wanted, dry);
			case "copy": return await TacticCopy(wanted, dry);
			case "clear": return await TacticClear(wanted, args.Contains("--yes"), dry);
			case "save": return await TacticSave(words.Skip(1).ToList(), Array.IndexOf(args, "--note") is >= 0 and var n && n + 1 < args.Length ? args[n + 1] : null, args.Contains("--yes"), dry);
			case "load": return await TacticLoad(words.Skip(1).ToList(), args.Contains("--yes"), dry);
			case "saved": return TacticSaved(words.Skip(1).ToList(), args.Contains("--yes"));
			case "advice": return await TacticAdvice(words.Skip(1).FirstOrDefault(), dry);
			case "pi": return await PlayerInstructions(words.Skip(1).ToList(), dry);
			case "instructions" or "instruction": return await TacticInstructions(words.Skip(1).ToList(), args.Contains("--oop"), dry, args.Contains("--refresh"));
			default:
				Console.Error.WriteLine(L("usage: tactic | tactic new … | tactic slot [<n>] | tactic copy [<tactic>] | tactic clear [<n>] --yes | tactic pi <position> [<instruction> [<value>]] | tactic instructions [<instruction> [<value>]] | tactic mentality [<x>] | tactic style [<x>] | tactic pick | tactic role <position> [<role>] [--oop] | tactic player <position> <player>   [--dry]"));
				return 64;
		}

		if (await Planner() is not { } tactic)
		{
			Console.Error.WriteLine(L("The team has no tactic. To create one: tactic new"));
			return 1;
		}
		// The squad table under the pitch, where each player's familiarity is, fills a moment
		// after the planner itself.
		if (!Familiar(tactic))
			await Until(async () =>
			{
				var now = await Fm.GetJson("tactic");
				if (now.TryGetProperty("Tactic", out _)) tactic = now;
				return Familiar(tactic);
			}, seconds: 4, every: 0.25);
		var header = tactic.GetProperty("Tactic");
		// The game rates each player's and the team's tactical effectiveness out of 100; the word is its own.
		var rated = Field(header, "Effectiveness").Length > 0;
		if (rated) await GameWords.Ask(Fm, "Effectiveness");
		var ratedWord = GameWords.Of("Effectiveness");

		if (json)
		{
			Console.WriteLine(tactic.ToString());
			return 0;
		}

		Console.WriteLine(Field(header, "Name"));
		Console.WriteLine(L($"Style: {Field(header, "Style")} · Mentality: {Field(header, "MentalityString")}")
		                  + (rated
			                  ? L($" · Intensity: {Field(header, "TacticalIntensity")}") + $" · {ratedWord}: {Field(header, "Effectiveness")}\n"
			                  : L($" · Intensity: {Field(header, "TacticalIntensity")} · Fluidity: {Familiarity(header, "TacticalFamiliarity")}\n")));

		if (Ui.Rich && !args.Contains("--list"))
		{
			Pitch.Draw(tactic);
			if (Bench(tactic) is { Count: > 0 } benched) Console.WriteLine(L($"\nSubstitutes: {string.Join(", ", benched)}"));
			if (Unfamiliar(tactic) is { Count: > 0 } learning) Console.WriteLine(L($"Not yet fully familiar with the tactic: {string.Join(", ", learning)}"));
			return 0;
		}

		var rows = tactic.GetProperty("Slots").EnumerateArray().Select(slot => new[]
		{
			SpotShown(Field(slot, "IPPosition")),
			RoleOf(slot, withoutBall: false),
			SpotShown(Field(slot, "OOPPosition")),
			RoleOf(slot, withoutBall: true),
			Field(slot, "Player") is { Length: > 0 } player ? player : "-",
			rated ? Field(slot, "Effectiveness") is { Length: > 0 } score ? score : "-"
				: Field(slot, "Familiarity") is { Length: > 0 } known ? GameNumbers.Percent(known) : "-",
		}).ToList();

		Table.Write([L("IN POSS."), L("ROLE"), L("OUT OF POSS."), L("ROLE"), L("PLAYER"), rated ? ratedWord : L("FLUIDITY")], rows);

		if (Bench(tactic) is { Count: > 0 } bench) Console.WriteLine(L($"\nSubstitutes: {string.Join(", ", bench)}"));
		if (Ui.Rich && Unfamiliar(tactic) is { Count: > 0 } notYet) Console.WriteLine(L($"Not yet fully familiar with the tactic: {string.Join(", ", notYet)}"));
		return 0;
	}

	/// <summary>"AMR   Asensio · Inside Forward": a slot as it reads in a list to choose from.</summary>
	private static List<string> SlotLabels(List<JsonElement> slots, string roleField) =>
		slots.Select(s => $"{SpotShown(Field(s, "IPPosition")),-4}  {(Field(s, "Player") is { Length: > 0 } p ? p : "—")} · {RoleOf(s, roleField == "OOPRoleName")}").ToList();

	/// <summary>After a change, the pitch with what changed marked, for someone at a terminal.</summary>
	private static async Task ShowChange(HashSet<(int, bool)> changed)
	{
		if (!Ui.Rich) return;
		var tactic = await Fm.GetJson("tactic");
		if (!tactic.TryGetProperty("Slots", out _)) return;
		Console.WriteLine();
		Pitch.Draw(tactic, changed);
	}

	/// <summary>The team's familiarity, which the game keeps out of 10000, as a percentage.</summary>
	private static string Familiarity(JsonElement header, string field) =>
		int.TryParse(Field(header, field), out var tenThousandths) ? GameNumbers.Percent((tenThousandths + 50) / 100) : "-";

	private static bool Familiar(JsonElement tactic) =>
		tactic.TryGetProperty("Slots", out var slots) && slots.EnumerateArray().Any(s => Field(s, "Familiarity").Length > 0 || Field(s, "Effectiveness").Length > 0);

	/// <summary>"Oosterwolde 71%": the eleven who do not know the tactic fully yet, least first.</summary>
	private static List<string> Unfamiliar(JsonElement tactic) =>
		tactic.GetProperty("Slots").EnumerateArray()
			.Select(s => (Name: Field(s, "Player"), Known: int.TryParse(Field(s, "Familiarity"), out var k) ? k : 100))
			.Where(p => p.Known < 100 && p.Name.Length > 0)
			.OrderBy(p => p.Known)
			.Select(p => $"{p.Name} {GameNumbers.Percent(p.Known)}")
			.ToList();

	/// <summary>The match squad lists the eleven first; whoever comes after is on the bench.</summary>
	private static List<string> Bench(JsonElement tactic)
	{
		if (!tactic.TryGetProperty("Squad", out var squad)) return [];
		var eleven = tactic.GetProperty("Slots").GetArrayLength();
		return squad.EnumerateArray()
			.Where(e => int.TryParse(Field(e, "Index"), out var place) && place >= eleven && Field(e, "PlayerIndex") != "-1")
			.Select(e => Field(e, "Familiarity") is { Length: > 0 } known && known != "100" ? $"{Field(e, "Name")} {GameNumbers.Percent(known)}" : Field(e, "Name"))
			.ToList();
	}

	/// <summary>
	/// Puts a substitute into a slot of the eleven. Whoever was there changes places with him,
	/// as it does when the same is chosen from the slot's list on the planner. Only the bench
	/// is bound with names there, so only the bench can be named.
	/// </summary>
	/// <summary>
	/// A starter to the bench: his place found by his index in the squad (not his name's spot), and
	/// someone else put in it by the same path as `tactic player`; the game moves him to the
	/// newcomer's place on the bench when the newcomer came from it. Who comes in is asked when not given.
	/// </summary>
	private static async Task<int> TacticBench(List<string> words, bool dry)
	{
		if (words.Count == 0)
		{
			Console.Error.WriteLine(L("usage: tactic bench <player> [<who comes in>]"));
			return 64;
		}
		if (await Planner() is not { } tactic)
		{
			Console.Error.WriteLine(L("The team has no tactic. To create one: tactic new"));
			return 1;
		}
		var slots = tactic.GetProperty("Slots").EnumerateArray().ToList();
		var squad = tactic.TryGetProperty("Squad", out var listed) ? listed.EnumerateArray().Where(e => Field(e, "PlayerIndex") != "-1").ToList() : [];
		if (await SlotOfPlayer(slots, words[0]) is not { } at)
		{
			// Not a starter: on the bench or out of the match squad already, which is what was asked.
			var known = await SquadByIndex(squad);
			var onBench = known.Where(p => squad.Any(e => Field(e, "PlayerIndex") == p.Index)).ToList();
			if (Matching(onBench, p => p.Name, words[0]) is { Count: 1 } sub)
			{
				Console.WriteLine(L($"{sub[0].Name} is not in the starting eleven already."));
				return 0;
			}
			Console.Error.WriteLine(L($"No starter called '{words[0]}'."));
			return 1;
		}
		var place = (at + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
		if (words.Count < 2)
		{
			var benchNames = squad.Select(e => Field(e, "Name")).ToList();
			if (!Ui.Interactive || benchNames.Count == 0)
			{
				Console.Error.WriteLine(L($"Who comes in for him? tactic bench {words[0]} <player>   substitutes: {string.Join(", ", benchNames)}"));
				return 64;
			}
			if (Ui.Ask(L($"Who comes in for {Field(slots[at], "Player")}?"), benchNames) is not { } asked) return 0;
			words.Add(benchNames[asked]);
		}
		return await TacticPlayer([place, words[1]], dry);
	}

	private static async Task<int> TacticPlayer(List<string> words, bool dry)
	{
		// Reached from sub as well as from tactic: positions are named in the game's words either way.
		await EngineTexts.Positions(Fm);
		if (await Planner() is not { } tactic)
		{
			Console.Error.WriteLine(L("The team has no tactic. To create one: tactic new"));
			return 1;
		}

		var slots = tactic.GetProperty("Slots").EnumerateArray().ToList();
		var spots = slots.Select(s => Spot(Field(s, "IPPosition"))).ToList();
		var squad = tactic.TryGetProperty("Squad", out var listed) ? listed.EnumerateArray().Where(e => Field(e, "PlayerIndex") != "-1").ToList() : [];
		var benchNames = squad.Select(e => Field(e, "Name")).ToList();

		if (words.Count == 0 && Ui.Interactive && squad.Count > 0)
		{
			if (Ui.Ask(L("Which position?"), SlotLabels(slots, "IPRoleName")) is not { } slotAsked) return 0;
			words.Add((slotAsked + 1).ToString());
		}
		var masks = slots.Select(s => Field(s, "IPPosition")).ToList();
		if (words.Count == 0)
		{
			Console.Error.WriteLine(L($"usage: tactic player <position> <player>   positions: {string.Join(" ", masks.Select(m => SpotShown(m)))}"));
			if (squad.Count > 0) Console.Error.WriteLine(L($"substitutes: {string.Join(", ", benchNames)}"));
			return 64;
		}

		// A substitute's place has no position, so it goes by who is in it now: "tactic player Tosto
		// Nabian" took an injured man off the bench, which the game will not start a match with.
		var at = SlotOf(masks, words[0], L("Position"), quiet: true) ?? -1;
		var benched = at >= 0 ? -1 : await BenchPlace(squad, words[0]);
		if (at < 0 && benched < 0)
		{
			// several places fit: the one asked for
			if (SlotOf(masks, words[0], L("Position")) is not { } asked)
			{
				if (benchNames.Count > 0) Console.Error.WriteLine(L($"substitutes: {string.Join(", ", benchNames)}"));
				return 1;
			}
			at = asked;
		}
		var spot = at >= 0 ? SpotShown(masks[at]) : benchNames[benched];
		var place = at >= 0 ? slots[at] : squad[benched];
		var slot = Field(place, at >= 0 ? "TeamSelectionIndex" : "Index");
		var current = Field(place, at >= 0 ? "Player" : "Name");
		var label = at >= 0 ? spot : L("bench");

		// Everyone the place's own list offers, the reserves too; the match squad when it cannot be read.
		// Just after the page opens both can read empty: asked again until one has come (the seconds only an upper bound).
		List<(string Index, string Name)>? choices = null;
		await Until(async () => (choices = await SlotChoices(slot)) != null || squad.Any(e => Field(e, "Name").Length > 0), seconds: 8, every: 0.25);
		var offered = choices;
		if (offered == null)
		{
			// The match squad holds short names ("Mustafa"): each by his full one, as a sentence names him.
			var full = (await SquadByIndex(squad)).GroupBy(p => p.Index).ToDictionary(g => g.Key, g => g.First().Name);
			offered = squad.Select(e => (Index: Field(e, "PlayerIndex"), Name: full.GetValueOrDefault(Field(e, "PlayerIndex")) is { Length: > 0 } n ? n : Field(e, "Name"))).ToList();
		}
		var names = offered.Select(o => o.Name).ToList();
		if (names.Count == 0)
		{
			Console.Error.WriteLine(L("The matchday squad is empty; first: tactic pick"));
			return 1;
		}
		if (words.Count < 2)
		{
			if (!Ui.Interactive)
			{
				Console.Error.WriteLine(L($"usage: tactic player <position> <player>   positions: {string.Join(" ", masks.Select(m => SpotShown(m)))}"));
				return 64;
			}
			if (Ui.Ask(L($"Who plays {label}?"), names) is not { } asked) return 0;
			words.Add(names[asked]);
		}
		// The one in the place now is not on its list: named, it is no change. He is known by the
		// place's own PlayerIndex, his full name from the squad.
		if (Matching(names, n => n, words[1]).Count == 0 && Field(place, "PlayerIndex") is { Length: > 0 } inPlace and not "-1")
		{
			var full = (await SquadByIndex([place])).FirstOrDefault(p => p.Index == inPlace).Name ?? "";
			if (Matching(new[] { full, current }.Where(n => n.Length > 0), n => n, words[1]).Count > 0)
			{
				Console.WriteLine(L($"{label} is already {(full.Length > 0 ? full : current)}."));
				return 0;
			}
		}
		if (Choose(names, words[1], L("Player")) is not { } name) return 1;

		var player = offered[names.IndexOf(name)].Index;
		if (Field(place, "PlayerIndex") == player)
		{
			Console.WriteLine(L($"{label} is already {name}."));
			return 0;
		}
		// A substitute's place given someone already in the match squad: the game swaps the two, so the one
		// named first stays in the squad (or moves into the eleven). Known by PlayerIndex, not by name.
		if (at < 0 && (squad.Any(e => Field(e, "PlayerIndex") == player) || slots.Any(s => Field(s, "PlayerIndex") == player)))
		{
			Console.Error.WriteLine(L($"{name} is already in the match squad; the game would only swap the two. Name someone outside the squad, or empty the place: tactic player {current} --clear"));
			return 1;
		}

		var query = new List<(string, string)> { ("slot", slot), ("player", player) };
		if (dry) query.Add(("dry", "1"));

		var picked = await Arriving("pickplayer", query.ToArray());
		if (picked.StartsWith("error", StringComparison.Ordinal)) return Report(picked);
		if (dry)
		{
			Console.WriteLine(L($"(dry run) {label}: {GameWords.Of(current)} → {GameWords.Of(name)} would have been done."));
			return 0;
		}

		JsonElement after = default;
		var took = await Until(async () =>
		{
			after = await Fm.GetJson("tactic");
			// In a match a substitute keeps his own place number and takes the position: he is read back by
			// the position he now plays, not by the place number the man he replaced had.
			return at >= 0
				? after.TryGetProperty("Slots", out var now) && now.EnumerateArray().Any(s => Field(s, "PlayerIndex") == player && Field(s, "IPPosition") == masks[at])
				: after.TryGetProperty("Squad", out var bench) && bench.EnumerateArray().Any(e => Field(e, "Index") == slot && Field(e, "PlayerIndex") == player);
		}, seconds: 8);
		Console.WriteLine(took ? $"{label}: {(current.Length > 0 ? current : L("empty"))} → {name}" : L($"{name} was chosen, but {label} still shows {current}."));
		// A starter named for another starter's place: the game swaps the two. Where the one taken off went is
		// read back by his own PlayerIndex, so the line above is not read as him leaving the side.
		if (took && at >= 0 && Field(place, "PlayerIndex") is { Length: > 0 } moved and not "-1"
		    && after.TryGetProperty("Slots", out var nowSlots)
		    && nowSlots.EnumerateArray().FirstOrDefault(s => Field(s, "PlayerIndex") == moved) is { ValueKind: JsonValueKind.Object } there
		    && Field(there, "IPPosition") != masks[at])
			Console.WriteLine(L($"{current} moves to {SpotShown(Field(there, "IPPosition"))} (the two swapped places)."));
		// The one taken off goes to the newcomer's place on the bench when the newcomer came from it.
		if (took)
			try
			{
				// Known by the player's own index, which the squad's data and the selection share.
				var injured = (await Fm.Pull("Human.Team.Players", "Name,Index,IsInjured", list: true)).EnumerateArray()
					.Where(p => Field(p, "IsInjured") == "True").Select(p => Field(p, "Index")).ToHashSet();
				var gone = Field(place, "PlayerIndex");
				var stillOnBench = after.TryGetProperty("Squad", out var bench) && bench.EnumerateArray().Any(e => Field(e, "PlayerIndex") == gone);
				if (injured.Contains(player)) Console.WriteLine(L($"Note: {name} is injured; the game may still let them play, at the risk of making it worse."));
				if (gone is { Length: > 0 } and not "-1" && injured.Contains(gone) && stillOnBench) Console.WriteLine(L($"Note: {current} is injured and now on the bench. To take them out of the squad: tactic player {current} <player>, or tactic player {current} --clear"));
			}
			catch (FmError) { }
		if (took && at >= 0) await ShowChange([(at, false), (at, true)]);
		return took ? 0 : 1;
	}

	/// <summary>
	/// Takes the player out of a place and leaves it empty. The place's button sends this on its right-click list
	/// (EventFmxTeamSelectionClearOrPickPlayerAuto); it is told from the others by its row's own PlayerIndex,
	/// read back from the place's PlayerIndex (-1 is empty).
	/// </summary>
	private static async Task<int> TacticClearPlace(List<string> words, bool dry)
	{
		if (await Planner() is not { } tactic)
		{
			Console.Error.WriteLine(L("The team has no tactic. To create one: tactic new"));
			return 1;
		}
		var slots = tactic.GetProperty("Slots").EnumerateArray().ToList();
		var masks = slots.Select(s => Field(s, "IPPosition")).ToList();
		if (words.Count == 0)
		{
			Console.Error.WriteLine(L($"usage: tactic player <position> --clear   positions: {string.Join(" ", masks.Select(m => SpotShown(m)))}"));
			return 64;
		}
		// A place in the eleven by its position; a substitute's by the man in it (short name or full), as tactic player takes it.
		var squad = tactic.TryGetProperty("Squad", out var listed) ? listed.EnumerateArray().Where(e => Field(e, "PlayerIndex") != "-1").ToList() : [];
		var at = SlotOf(masks, words[0], L("Position"), quiet: true) ?? -1;
		var benched = at >= 0 ? -1 : await BenchPlace(squad, words[0]);
		if (at < 0 && benched < 0)
		{
			if (SlotOf(masks, words[0], L("Position")) is not { } asked)
			{
				if (squad.Count > 0) Console.Error.WriteLine(L($"substitutes: {string.Join(", ", squad.Select(e => Field(e, "Name")))}"));
				return 1;
			}
			at = asked;
		}
		var spot = at >= 0 ? SpotShown(masks[at]) : $"{L("bench")} ({Field(squad[benched], "Name")})";
		var place = at >= 0 ? Field(slots[at], "TeamSelectionIndex") : Field(squad[benched], "Index");
		var inPlace = at >= 0 ? Field(slots[at], "PlayerIndex") : Field(squad[benched], "PlayerIndex");
		var leaving = at >= 0 ? Field(slots[at], "Player") : Field(squad[benched], "Name");
		if (inPlace is "" or "-1")
		{
			Console.WriteLine(L($"{spot} is already empty."));
			return 0;
		}

		// The eleven's buttons open a panel, the bench's swap players; both carry the clear on their right-click
		// list and are told apart by the PlayerIndex of the row they stand in.
		async Task<JsonElement?> Button()
		{
			var rows = at >= 0
				? await Fm.GetJson("rowcontrols", ("event", "OpenPanel"), ("name", "XIButton"), ("buttons", "1"), ("gen", Environment.TickCount64.ToString()))
				: await Fm.GetJson("rowcontrols", ("event", "EventFmxSwapPlayers"), ("gen", Environment.TickCount64.ToString()));
			foreach (var row in rows.EnumerateArray())
				if (Field(row, "Item") is { Length: > 0 } item && Field(await Fm.Pull(item, "PlayerIndex"), "PlayerIndex") == inPlace)
					return row;
			return null;
		}

		// The tactic stays bound under another page, so having read it does not mean its buttons are up.
		var button = await Button();
		if (button == null)
		{
			var opened = await OpenPage(Screen.Tactics);
			if (opened.StartsWith("error", StringComparison.Ordinal)) return Report(opened);
			await Until(async () => (button = await Button()) != null, seconds: 10, every: 0.25);
		}
		// The bench lays out six rows; a seventh substitute's is drawn once the list is moved to its end.
		// The row is still found by the man in it, as above; moving the list only gets it drawn.
		if (button == null && at < 0
		    && (await Fm.GetJson("rowcontrols", ("event", "EventFmxSwapPlayers"), ("gen", Environment.TickCount64.ToString()))).EnumerateArray()
			    .Select(r => Field(r, "Pointer")).FirstOrDefault(ptr => ptr.Length > 0) is { } anyRow)
		{
			await Fm.Get("scroll", ("ptr", anyRow), ("to", "1"));
			await Until(async () => (button = await Button()) != null, seconds: 4, every: 0.25);
		}
		if (button == null)
		{
			Console.Error.WriteLine(L($"{spot}: the place's button is not on the tactics page."));
			return 1;
		}
		if (dry)
		{
			Console.WriteLine(L($"(dry run) {spot} would be left empty."));
			return 0;
		}
		var said = await Fm.Get("press", ("ptr", Field(button.Value, "Pointer")), ("list", "RightClickEvents"));
		if (said.StartsWith("error", StringComparison.Ordinal)) return Report(said);

		var empty = await Until(async () => await Planner() is { } now && (at >= 0
			? now.GetProperty("Slots").EnumerateArray().FirstOrDefault(s => Field(s, "TeamSelectionIndex") == place) is { ValueKind: JsonValueKind.Object } slot
			  && Field(slot, "PlayerIndex") == "-1"
			: !(now.TryGetProperty("Squad", out var bench) && bench.EnumerateArray().Any(e => Field(e, "PlayerIndex") == inPlace))), seconds: 5, every: 0.25);
		if (!empty)
		{
			Console.Error.WriteLine(L($"{spot}: the button was pressed, but the player is still there."));
			return 1;
		}
		Console.WriteLine(L($"{spot} is empty now: {leaving} left it."));
		return 0;
	}

	/// <summary>
	/// A substitute's place by the man in it: the bench shows short names ("Engel"), so each is also known by the
	/// full name of the man in it, found by his index. -1 for none or more than one.
	/// </summary>
	private static async Task<int> BenchPlace(List<JsonElement> squad, string typed)
	{
		var benchNames = squad.Select(e => Field(e, "Name")).ToList();
		if (Matching(benchNames, n => n, typed) is [var one]) return benchNames.IndexOf(one);
		if (squad.Count == 0) return -1;
		var fullNames = (await Fm.Pull("Human.Team.Players", "Name,Index", list: true)).EnumerateArray()
			.GroupBy(p => Field(p, "Index")).ToDictionary(g => g.Key, g => Field(g.First(), "Name"));
		var benchFull = squad.Select(e => fullNames.GetValueOrDefault(Field(e, "PlayerIndex")) ?? "").ToList();
		return Matching(benchFull.Where(n => n.Length > 0).ToList(), n => n, typed) is [var whole] ? benchFull.IndexOf(whole) : -1;
	}

	private static async Task<List<(string Index, string Name)>?> SlotChoices(string slot)
	{
		try
		{
			var list = await Fm.GetJson("pickable", ("slot", slot));
			if (list.ValueKind != JsonValueKind.Array) return null;
			// The list names its players by their index; the squad says whose each is.
			var squad = (await Fm.Pull("Human.Team.Players", "Name,Index", list: true)).EnumerateArray()
				.Where(p => Field(p, "Name").Length > 0).GroupBy(p => Field(p, "Index")).ToDictionary(g => g.Key, g => Field(g.First(), "Name"));
			var found = list.EnumerateArray()
				.Select(e => (Index: Field(e, "PlayerIndex"), Name: squad.GetValueOrDefault(Field(e, "PlayerIndex"), "")))
				.Where(o => o.Index.Length > 0 && o.Name.Length > 0).OrderBy(o => o.Name).ToList();
			return found.Count > 0 ? found : null;
		}
		catch (FmError) { return null; }
	}

	/// <summary>The tactic as the planner binds it, opening the planner if it is not up; null without a tactic.</summary>
	private static async Task<JsonElement?> Planner()
	{
		var tactic = await Fm.GetJson("tactic");
		if (!tactic.TryGetProperty("Tactic", out _))
		{
			var opened = await OpenPage(Screen.Tactics);
			if (opened.StartsWith("error", StringComparison.Ordinal)) throw new FmError(opened);

			await Until(async () => (tactic = await Fm.GetJson("tactic")).TryGetProperty("Slots", out var s) && s.GetArrayLength() >= 11, seconds: 10);
		}
		// The pitch shows the eleven slots only in its overall view ("All"); after "In / Out of
		// Possession" or "Both" it lays out no slots, so it is put back. The view tabs are told by
		// their element names in the tab group (#overview, #IP, #OOP, #both), not by their words.
		if (tactic.TryGetProperty("Tactic", out _) && (!tactic.TryGetProperty("Slots", out var slots) || slots.GetArrayLength() == 0)
			&& !(await Fm.Get("click", ("within", "sivisible-tabs"), ("name", "overview"))).StartsWith("error", StringComparison.Ordinal))
			await Until(async () => Laid(tactic = await Fm.GetJson("tactic")), seconds: 6, every: 0.25);
		// The team instructions take the pitch's place; the "Team Shape" button in their group puts
		// it back, and it answers only a real click. It is found by the group the game lays it out
		// in rather than by its translated label.
		if (tactic.TryGetProperty("Tactic", out _) && (!tactic.TryGetProperty("Slots", out var shown) || shown.GetArrayLength() == 0)
			&& !(await Fm.Get("click", ("within", "FMShapeAndInstructionsButtons"), ("name", "team-shape"))).StartsWith("error", StringComparison.Ordinal))
			await Until(async () => Laid(tactic = await Fm.GetJson("tactic")), seconds: 6, every: 0.25);
		if (!tactic.TryGetProperty("Tactic", out _)) return null;
		await KnowRoles(tactic);
		return tactic;
	}

	/// <summary>
	/// The pitch is laid out again: eleven slots, and each slot that holds a player (his index comes
	/// first) also has his name, which the game binds a moment later.
	/// </summary>
	private static bool Laid(JsonElement tactic) =>
		tactic.TryGetProperty("Slots", out var slots) && slots.GetArrayLength() >= 11
		&& slots.EnumerateArray().All(slot => !(long.TryParse(Field(slot, "PlayerIndex"), out var index) && index > 0) || Field(slot, "Player").Length > 0);
}
