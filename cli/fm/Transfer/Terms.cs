namespace FmCli;

/// <summary>
/// Changing one term of a deal on screen: the transfer offer (route "offer") and the contract
/// talks (route "contract") are built from the same rows, and both are changed through these.
/// </summary>
internal static partial class Program
{
	/// <summary>What a sentence at a deal's card gave with the row it picked (<see cref="CardSaid"/>): an amount or a choice; taken once.</summary>
	private static (long? Amount, string? Choice) cardGiven;

	/// <summary>
	/// A sentence at a deal's card, about its terms (by their place in the menu): one of a term's choices by the start of
	/// the game's own words for it ("2 yıl olsun" → "2 yıl (Haz 2028 - Haz 2030)"), else an amount (<see cref="AmountSaid"/>).
	/// Each is shown and set on a yes; the row picked then sets it without asking again.
	/// </summary>
	internal static Ui.RowSaid CardSaid(IReadOnlyDictionary<int, OfferScreen.Term> terms) => (string line, out int? row) =>
	{
		cardGiven = default;
		row = null;
		if (ChoiceSaid(terms, line) is { } chosen)
		{
			if (!Confirm($"{OfferScreen.Say(terms[chosen.Row].Label)} → {chosen.Choice}?")) return true;
			cardGiven = (null, chosen.Choice);
			row = chosen.Row;
			return true;
		}
		var amounts = terms.Where(t => t.Value.Amount != null).ToDictionary(t => t.Key, t => (OfferScreen.Say(t.Value.Label), t.Value.Amount.Value));
		if (amounts.Count == 0 || AmountSaid(amounts, line) is not { } set) return false;
		if (set.Row is { } at)
		{
			cardGiven = (set.Amount, null);
			row = at;
		}
		return true;
	};

	/// <summary>
	/// The term and the choice of it whose words a sentence holds from their start, two words at least, the most of them
	/// winning; several alike are asked between. A figure is the same figure, a word the same at its start ("year" of
	/// "years", "yıllık" of "yıl").
	/// </summary>
	private static (int Row, string Choice)? ChoiceSaid(IReadOnlyDictionary<int, OfferScreen.Term> terms, string line)
	{
		var words = Nl.Text.Fold(line).Split(' ', StringSplitOptions.RemoveEmptyEntries);
		static bool Fits(string said, string shown) => said.Any(char.IsDigit) || shown.Any(char.IsDigit) ? said == shown
			: Math.Min(said.Length, shown.Length) >= 3 && (said.StartsWith(shown, StringComparison.Ordinal) || shown.StartsWith(said, StringComparison.Ordinal));
		int Held(string choice)
		{
			var shown = Nl.Text.Fold(choice).Split(' ', StringSplitOptions.RemoveEmptyEntries);
			var best = 0;
			for (var i = 0; i < words.Length; i++)
			{
				var k = 0;
				while (k < shown.Length && i + k < words.Length && Fits(words[i + k], shown[k])) k++;
				best = Math.Max(best, k);
			}
			return best >= 2 ? best : 0;
		}
		var found = terms.Where(t => t.Value.Choice is { Choices.Count: > 1 })
			.SelectMany(t => t.Value.Choice.Choices.Where(c => !c.EndsWith(" ›", StringComparison.Ordinal)).Select(c => (Row: t.Key, Choice: c, Held: Held(c))))
			.Where(f => f.Held > 0).ToList();
		if (found.Count == 0) return null;
		var most = found.Where(f => f.Held == found.Max(g => g.Held)).ToList();
		if (most.Count == 1) return (most[0].Row, most[0].Choice);
		return Ui.Ask(L("Which term?"), [.. most.Select(f => $"{OfferScreen.Say(terms[f.Row].Label)} → {f.Choice}")], cancel: L("None")) is { } one
			? (most[one].Row, most[one].Choice) : null;
	}

	/// <summary>
	/// A sentence with an amount at a deal's card: the term it is about, among those that hold an amount, by their names
	/// alone, and what it becomes: the amount, or the amount added or taken off (<see cref="Nl.AmountKinds"/>), all three
	/// shown to pick from. Rows that do something else (sign, send, call off) are never meant by it. No row: none of
	/// them, or not agreed to; null: no amount in it.
	/// </summary>
	internal static (int? Row, long Amount)? AmountSaid(IReadOnlyDictionary<int, (string Name, string Now)> amounts, string line)
	{
		var tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (tokens.Length < 2) return null;
		var at = Array.FindIndex(tokens, t => t.Any(char.IsDigit));
		if (at < 0 || tokens[at].Contains('%')) return null;
		// "20 bin", "3 million": the unit after the number is part of it; a small number alone is no amount ("2 years")
		var unit = at + 1 < tokens.Length && new Nl.Ctx(new Nl.Text($"{tokens[at]} {tokens[at + 1]}")).Money() is { } two
			&& new Nl.Ctx(new Nl.Text(tokens[at])).Money() != two;
		var spoken = new Nl.Ctx(new Nl.Text(unit ? $"{tokens[at]} {tokens[at + 1]}" : tokens[at])).Money()
			?? (tokens[at].Length >= 3 && tokens[at].All(char.IsDigit) ? tokens[at] : null);
		if (spoken == null || Money(spoken) is not { } amount) return null;

		var rows = amounts.Keys.ToList();
		var rest = string.Join(' ', tokens.Where((_, i) => i != at && !(unit && i == at + 1)));
		var places = TermSaid([.. rows.Select(r => amounts[r].Name)], rest);
		if (places.Count == 0) return (null, amount);
		var place = places.Count == 1 ? places[0]
			: Ui.Ask(L("Which term?"), [.. places.Select(p => amounts[rows[p]].Name)], cancel: L("None")) is { } one ? places[one] : -1;
		if (place < 0) return (null, amount);
		var (name, now) = amounts[rows[place]];
		if (Money(MoneyFormat.Find(now) ?? now) is not { } was)
			return Confirm($"{name} → {spoken}?") ? (rows[place], amount) : (null, amount);

		// "5K artır": what is there and 5K, or 5K, or what is there less 5K; the nearest way first, none below nothing
		var ways = Nl.AmountKinds.Ways(line)
			.Select(w => (Way: w, To: w switch { "up" => was + amount, "down" => was - amount, _ => amount }))
			.Where(w => w.To >= 0 && w.To != was).DistinctBy(w => w.To).ToList();
		if (ways.Count == 0) return (null, amount);
		string Shown((string Way, long To) w) => MoneyFormat.Short(w.To) + w.Way switch
		{
			"up" => $"  (+{MoneyFormat.Short(amount)})",
			"down" => $"  (−{MoneyFormat.Short(amount)})",
			_ => "",
		};
		return Ui.Ask($"{name}: {now} →", [.. ways.Select(Shown)], cancel: L("None")) is { } picked
			? (rows[place], ways[picked].To) : (null, amount);
	}

	/// <summary>
	/// The terms a sentence (its amount left out) is about, by their names (the game's): the nearest by the model, and the
	/// one it names by a word no other name has (<see cref="NamedAlone"/>). Where they differ both are asked between.
	/// </summary>
	/// <summary>`fm __terms --model-only`: the model's places alone, to set beside.</summary>
	private static bool termsByModelOnly;

	internal static List<int> TermSaid(IReadOnlyList<string> names, string rest)
	{
		var stop = new HeldStop(LinesKind, [], [.. names.Select(n => (n, new[] { "row" }))]);
		List<int> places = LinesSaid(stop, rest) is { Places.Count: > 0 } said ? [.. said.Places] : [];
		if (termsByModelOnly) return places;
		var alone = NamedAlone(names, rest);
		if (alone < 0) return places;
		return places.Count == 0 || places.Contains(alone) ? [alone] : [alone, .. places];
	}

	/// <summary>
	/// The one name a sentence says by a word of it no other name has ("gol" of "Gol Primi", not "primi" that "Sadakat
	/// Primi" has too), or -1: none, or words of several. A word typed holds the name's whole ("goals", "temsilciye"; "game" is not "games").
	/// </summary>
	internal static int NamedAlone(IReadOnlyList<string> names, string line)
	{
		var words = names.Select(n => new Nl.Text(n).Words.Where(w => w.Length >= 3).ToHashSet()).ToList();
		var said = new Nl.Text(line).Words;
		static bool Fits(string typed, string word) => typed.StartsWith(word, StringComparison.Ordinal);
		var hit = Enumerable.Range(0, names.Count)
			.Where(i => words[i].Any(w => !words.Where((_, j) => j != i).Any(o => o.Contains(w)) && said.Any(t => Fits(t, w)))).ToList();
		return hit is [var one] ? one : -1;
	}

	/// <summary>One term, at a terminal: its choice, its amount, its lock, or taking it out.</summary>
	private static async Task<string?> EditTerm(string route, OfferScreen.Term row)
	{
		// Picked by a sentence with its amount or choice: not asked again.
		var given = cardGiven;
		cardGiven = default;
		if (given.Amount is { } said && row.Amount != null)
			return await OfferScreen.Type(Fm, row.Amount, said, s => s.Row(row)?.Amount, route);
		if (given.Choice is { } choice && row.Choice != null)
			return choice == row.Choice.Value ? null : await OfferScreen.Choose(Fm, row.Choice, choice, s => s.Row(row)?.Choice, route);

		// What each way is, by its place: the words are in the game's language.
		var ways = new List<string>();
		var kinds = new List<string>();
		if (row.Choice != null && row.Choice.Choices.Count > 1) { ways.Add(L($"Change the choice ({row.Choice.Value})")); kinds.Add("choice"); }
		if (row.Amount != null) { ways.Add(L($"Change the amount ({row.Amount!.Value})")); kinds.Add("amount"); }
		if (row.Lock != null && row.Lock.Choices.Count > 1) { ways.Add(L($"Negotiation status ({OfferScreen.SayLock(row.Lock.Value)})")); kinds.Add("lock"); }
		if (row.Remove.Length > 0) { ways.Add(L("Dismiss")); kinds.Add("remove"); }
		if (ways.Count == 0) return L("This term cannot be changed.");

		var way = ways.Count == 1 ? 0 : Ui.Ask(OfferScreen.Say(row.Label), ways, cancel: L("Back"));
		if (way == null) return null;
		var chosen = kinds[way.Value];
		if (chosen == "choice")
			return await PickTermChoice(route, OfferScreen.Say(row.Label), row.Choice, s => s.Row(row)?.Choice);
		if (chosen == "amount")
		{
			if (Ui.Text(L($"{OfferScreen.Say(row.Label)} amount (e.g. 7.5M, 250K, 12000; empty: cancel)")) is not { } typed) return null;
			if (Money(typed) is not { } amount) return L($"'{typed}' is not an amount.");
			return await OfferScreen.Type(Fm, row.Amount, amount, s => s.Row(row)?.Amount, route);
		}
		if (chosen == "lock")
			return await PickLock(route, row, s => s.Row(row)?.Lock);
		if (Ui.Ask(L($"Remove {OfferScreen.Say(row.Label)}?"), [L("Dismiss")], cancel: L("Back")) == null) return null;
		return await OfferScreen.Remove(Fm, row, route);
	}

	private static async Task<string?> PickLock(string route, OfferScreen.Term term, Func<OfferScreen, OfferScreen.Control> after)
	{
		var names = term.Lock!.Choices.Select(OfferScreen.SayLock).ToList();
		if (Ui.Ask(L($"{OfferScreen.Say(term.Label)} — how much may the other side change this?"), names, current: term.Lock!.Choices.IndexOf(term.Lock!.Value), cancel: L("Back")) is not { } picked) return null;
		return term.Lock.Choices[picked] == term.Lock.Value ? null : await OfferScreen.SetLock(Fm, term, term.Lock.Choices[picked], route, after);
	}

	private static async Task<string?> PickTermChoice(string route, string title, OfferScreen.Control control, Func<OfferScreen, OfferScreen.Control> after)
	{
		if (Ui.Ask(title, control.Choices, current: control.Choices.IndexOf(control.Value), cancel: L("Back")) is not { } picked) return null;
		return control.Choices[picked] == control.Value ? null : await OfferScreen.Choose(Fm, control, control.Choices[picked], after, route);
	}

	/// <summary>The menu line for one of the "Add" lists: its heading in the game's words, or on the
	/// contract talks the list's own name ("Add Bonus").</summary>
	private static string AddLine(string route, OfferScreen.Term add) =>
		route == "contract" ? $"+ {OfferScreen.Say(add.Section)}" : L($"+ Add: {OfferScreen.Say(add.Section)}");

	private static async Task<string?> AddTerm(string route, OfferScreen.Term add)
	{
		var question = OfferScreen.Say(add.Section);

		// A choice ending in › opens a submenu (a trophy, an award, a player of the squad): the
		// menu walks down it until a choice without one.
		var path = new List<string>();
		var choices = add.Choice.Open;
		while (true)
		{
			if (choices.Count == 0) return L("This menu is empty.");
			var title = path.Count == 0 ? question : string.Join(" › ", path.Select(OfferScreen.Say));
			if (Ui.Ask(title, choices.Select(OfferScreen.Say).ToList(), cancel: path.Count == 0 ? L("Back") : L("Up a menu")) is not { } picked)
			{
				if (path.Count == 0) return null;
				path.RemoveAt(path.Count - 1);
				choices = path.Count == 0 ? add.Choice.Open : await OfferScreen.Submenu(Fm, add, path);
				continue;
			}
			var choice = choices[picked];
			if (!choice.EndsWith(" ›", StringComparison.Ordinal))
			{
				if (path.Count == 0) return await OfferScreen.Add(Fm, add, choice, route);
				path.Add(choice);
				return (await OfferScreen.AddPath(Fm, add, path, route)).Error;
			}
			path.Add(choice[..^2]);
			choices = await OfferScreen.Submenu(Fm, add, path);
		}
	}

	/// <summary>The last term asked for (<see cref="SetTerm"/>) is not among this step's: it may be another step's.</summary>
	private static bool termMissing;

	/// <summary>
	/// "Label=value[,value]": the term is added if it is not there yet, then each value goes to
	/// its lock when it names one, to its dropdown when it is one of its choices, and to its
	/// amount box otherwise.
	/// </summary>
	private static async Task<string?> SetTerm(string route, string asked)
	{
		termMissing = false;
		// A name alone adds the term as it comes ("Will appoint player as captain").
		var eq = asked.IndexOf('=');
		if (eq == 0) return L("format: \"Term=value\", e.g. \"Percentage Of Next Sale=20%\"");
		var label = (eq < 0 ? asked : asked[..eq]).Trim();
		var values = eq < 0 ? [] : asked[(eq + 1)..].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
		bool Named(string l) => Fold(l.TrimEnd(':')) == Fold(label.TrimEnd(':')) || Fold(OfferScreen.Say(l)) == Fold(label);
		string? LockNamed(OfferScreen.Control control, string value) =>
			control?.Choices.FirstOrDefault(l => Fold(l) == Fold(value) || Fold(OfferScreen.SayLock(l)) == Fold(value));

		if (await OfferScreen.Read(Fm, route) is not { } now) return L("the screen is not open");
		if (now.Options.FirstOrDefault(o => (o.Choice != null && Named(OfferScreen.OptionKey(o))) || Named(o.Label)) is { } option)
		{
			if (option.Lock != null)
			{
				return values.Length == 1 && LockNamed(option.Lock, values[0]) is { } lockName
					? await OfferScreen.SetLock(Fm, option, lockName, route, s => s.Options.FirstOrDefault(o => o.Lock?.Pointer == option.Lock.Pointer)?.Lock)
					: L($"options: {string.Join(", ", option.Lock.Choices)}");
			}
			var picked = values.Length == 1 ? option.Choice.Choices.FirstOrDefault(c => Fold(c) == Fold(values[0]) || Fold(OfferScreen.Say(c)) == Fold(values[0])) : null;
			return picked != null
				? await OfferScreen.Choose(Fm, option.Choice, picked, s => s.Options.FirstOrDefault(o => o.Choice?.Pointer == option.Choice.Pointer)?.Choice, route)
				: L($"options: {string.Join(", ", option.Choice.Choices)}");
		}

		// A contract term also by the CLI's word for its kind ("Wage", "Agent Fee"), the same in any language.
		var row = now.Rows.FirstOrDefault(r => Named(r.Label) || OfferScreen.KeyWord(r.Key) is { Length: > 0 } word && Named(word));
		// A term already in, by the code of its entry in an "Add" list: the list keeps it (closed) under the
		// same words as its row, so the CLI's word for the code finds the row in any language.
		if (row == null && now.Adds.Select(a => a.Choice.Named(label, Fold)).FirstOrDefault(c => c != null) is { } listed)
			row = now.Row(listed);
		if (row == null && label.Contains('>'))
		{
			// A submenu's leaf: "Bonus After Competition Achievement>Turkish Cup>Bonus upon winning…".
			var names = label.Split('>', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
			// A list's entry by the game's code for it too ("cmpb"), and the CLI's word for that code, in any language.
			var add = now.Adds.FirstOrDefault(a => a.Choice.Named(names[0], Fold) != null);
			if (add == null) return L($"'{names[0]}' is in none of the lists to add from");
			names[0] = add.Choice.Named(names[0], Fold)!.Replace(" ›", "");
			var (failed, added) = await OfferScreen.AddPath(Fm, add, names, route);
			if (failed != null) return failed;
			row = added;
		}
		if (row == null)
		{
			var add = now.Adds.FirstOrDefault(a => a.Choice.Named(label, Fold) != null);
			if (add == null)
			{
				termMissing = true;
				return L($"there is no such term. Those that can be added: {string.Join(", ", now.Adds.SelectMany(a => a.Choice.Open))}");
			}
			var full = add.Choice.Named(label, Fold)!;
			if (add.Choice.Disabled.Contains(full)) return L($"the game does not give the '{label}' clause in this offer (closed in the list)");
			if (await OfferScreen.Add(Fm, add, full, route) is { } failed) return failed;
			var after = await OfferScreen.Read(Fm, route);
			if (after?.Adds.Any(a => Fold(a.Section) == Fold(full)) == true && values.Length == 0) return null;
			row = after?.Row(full);
			if (row == null) return L("added, but not found on screen");
		}

		// A choice can carry figures that change with the offer ("2 Instalments (£500 each)"),
		// so the start of one is enough when only one starts that way.
		string? ChoiceFor(OfferScreen.Control control, string value)
		{
			if (control == null) return null;
			// A submenu ("Coaching ›") is not a choice of its own: what is in it is looked for apart.
			var leaves = control.Choices.Where(c => !c.EndsWith(" ›", StringComparison.Ordinal)).ToList();
			// Typed as the game shows it ("Sezon Sonu") or as the plugin names it ("End Of Season").
			if (leaves.FirstOrDefault(c => Fold(c) == Fold(value) || Fold(OfferScreen.Say(c)) == Fold(value)) is { } exact) return exact;
			// A percentage's sign stands before the figure in some languages ("%20" in Turkish).
			if (value.Contains('%') && leaves.Where(c => c.Contains('%') && Fold(c).Replace("%", "").Trim() == Fold(value).Replace("%", "").Trim()).ToList() is [var percent]) return percent;
			var starting = leaves.Where(c => Fold(c).StartsWith(Fold(value), StringComparison.Ordinal) || Fold(OfferScreen.Say(c)).StartsWith(Fold(value), StringComparison.Ordinal)).ToList();
			return starting.Count == 1 ? starting[0] : null;
		}

		foreach (var value in values)
		{
			string? failed;
			if (Fold(value) is "remove" or "kaldir")
				return row.Remove.Length > 0 ? await OfferScreen.Remove(Fm, row, route) : L($"{row.Label} cannot be removed");
			if (LockNamed(row.Lock, value) is { } lockName)
				failed = await OfferScreen.SetLock(Fm, row, lockName, route);
			else if (ChoiceFor(row.Choice, value) is { } picked)
				failed = await OfferScreen.Choose(Fm, row.Choice, picked, s => s.Row(row)?.Choice, route);
			else if (row.Amount != null && Money(value) is { } amount)
				failed = await OfferScreen.Type(Fm, row.Amount, amount, s => s.Row(row)?.Amount, route);
			else if (row.Choice != null && await OfferScreen.SubChoice(Fm, row.Choice, value) is { } path)
				failed = await OfferScreen.ChoosePath(Fm, row.Choice, path, s => s.Row(row)?.Choice, route);
			else if (row.Choice is { Enabled: false })
				// The game holds the term fixed for now (a wage rise that would pass the wage the board allows): its list does not open.
				failed = L($"{OfferScreen.Say(row.Label)}: the game does not let this term be changed now") + (row.Detail.Length > 0 ? $" ({OfferScreen.SayDetail(row.Detail)})" : "");
			else
				failed = row.Choice != null ? L($"no '{value}'; options: {string.Join(", ", row.Choice.Choices)}") : L($"'{value}' is not an amount");
			if (failed != null) return failed;
			row = (await OfferScreen.Read(Fm, route))?.Row(row) ?? row;
		}
		return null;
	}
}
