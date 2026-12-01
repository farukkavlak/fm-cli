using System.Text.Json;

namespace FmCli;

/// <summary>
/// The staff database (Recruitment › Staff Database): the coaches, scouts and
/// physios the game knows, as its page lists them — job, contract, wage — with the page's own
/// ready filters (staff interested in joining) and views (coaching, medical, scouting ratings).
/// </summary>
internal static partial class Program
{
	private static async Task<int> StaffFind(bool json, string[] args)
	{
		if (await NotNow() is { } refused) return refused;
		var opened = await OpenPage(Screen.StaffDatabase);
		if (opened.StartsWith("error", StringComparison.Ordinal)) return Report(opened);

		JsonElement? views = null, filters = null;
		await Until(async () =>
		{
			var lists = (await Fm.GetJson("dropdowns", ("json", "1"))).EnumerateArray().ToList();
			views = lists.Where(d => Field(d, "Name") == "ViewAltDropdown").Cast<JsonElement?>().FirstOrDefault();
			// The page's own list of who to leave out (SelectedExcludeOption): a player search left open
			// underneath has a list with the same element name.
			filters = lists.Where(d => Field(d, "Binds") == "SelectedExcludeOption").Cast<JsonElement?>().FirstOrDefault();
			return views != null && filters != null;
		}, seconds: 12);
		if (views == null || filters == null)
		{
			Console.Error.WriteLine(L("The staff search page did not show the lists expected."));
			return 1;
		}
		var offered = TableViews(views.Value) ?? [];
		var viewNames = offered.Select(v => v.Name).ToList();
		var filterNames = (filters.Value.TryGetProperty("Shown", out var shownFilters) ? shownFilters : filters.Value.GetProperty("Choices")).EnumerateArray().Select(c => c.GetString() ?? "").ToList();
		if (args.Contains("--filters")) { foreach (var name in filterNames) Console.WriteLine(name); return 0; }
		if (args.Contains("--views")) { foreach (var name in viewNames) Console.WriteLine(name); return 0; }

		// A player search left open under this page lists its rows too: a member of staff's row is the one
		// that carries a job (JobString), a player's carries positions instead.
		static async Task<JsonElement> StaffRows()
		{
			var all = await Fm.GetJson("people", ("teamless", "1"));
			return all.ValueKind != JsonValueKind.Array ? all
				: JsonSerializer.SerializeToElement(all.EnumerateArray().Where(p => p.TryGetProperty("JobString", out _)).ToList());
		}
		var before = (await StaffRows()).ToString();
		var asked = false;
		// The page's own Clear takes off what an earlier search left on.
		if (args.Contains("--clear"))
		{
			var clear = (await Fm.GetJson("buttons", ("json", "1"))).EnumerateArray().FirstOrDefault(b => Field(b, "Events").Contains("EventFmxResetFilter", StringComparison.Ordinal));
			if (clear.ValueKind == JsonValueKind.Object && Field(clear, "Enabled") == "True") await Fm.Get("click", ("ptr", Field(clear, "Pointer")));
			asked = true;
		}

		// Job, employment and reputation are set in the page's search panel ("Edit Search") and
		// applied; they stay on, like any search there, until cleared.
		var role = Option(args, "--role");
		var employed = args.Contains("--free") ? "No" : Option(args, "--employed");
		var reputation = Option(args, "--reputation");
		if (role != null || employed != null || reputation != null)
		{
			// Found by what it does: its label changes once a search is on ("Edit Search (2)").
			JsonElement edit = default;
			await Until(async () => (edit = (await Fm.GetJson("buttons", ("json", "1"))).EnumerateArray()
				.FirstOrDefault(b => Field(b, "Events").Contains("EventFmxFilterStoreFilter", StringComparison.Ordinal))).ValueKind == JsonValueKind.Object, seconds: 6, every: 0.4);
			if (edit!.ValueKind != JsonValueKind.Object) return Report(L("error: no search panel button on the page"));
			var panel = await Fm.Get("click", ("ptr", Field(edit, "Pointer")));
			if (panel.StartsWith("error", StringComparison.Ordinal)) return Report(panel);
			// The panel's rules write to the club's own fields, whatever the language calls them,
			// so each is found by the path it binds to — not by a word among its choices
			// ("By Nation", "Medical ›": the game's lists are its own to rename).
			const string RoleRule = "filter.filterrulestaffrole.filtervalue";
			const string EmployedRule = "filter.filterruleemployed.filtervalue";
			const string ReputationRule = "Filter.FilterRuleWorldReputation.FilterValue";
			List<JsonElement> lists = [];
			await Until(async () =>
			{
				lists = (await Fm.GetJson("dropdowns", ("json", "1"), ("deep", "1"))).EnumerateArray().ToList();
				return lists.Any(d => Field(d, "Binds") == RoleRule)
					&& lists.Any(d => Field(d, "Binds") == EmployedRule)
					&& lists.Any(d => Field(d, "Binds") == ReputationRule);
			}, seconds: 8, every: 0.4);

			// A choice is in the rule once the rule's own list stands on it. Measured, the game
			// writes the choice as the select returns, so this waits only on a machine that lags;
			// the bound says when a choice has been lost rather than sleeping through it.
			async Task<bool> Landed(string binds, string choice) => await Until(async () =>
				Field((await Fm.GetJson("dropdowns", ("json", "1"))).EnumerateArray()
					.FirstOrDefault(d => Field(d, "Binds") == binds), "Label") == choice, seconds: 6, every: 0.25);

			async Task<int> Cancel(int code)
			{
				// The panel's own Cancel sends the same event as Apply with "false"; the word on it
				// is this language's, so the payload decides and no word is ever pressed.
				if (await PanelSent(false) is { } cancel) await Fm.Get("click", ("ptr", cancel));
				return code;
			}

			if (role != null)
			{
				var list = lists.FirstOrDefault(d => Field(d, "Binds") == RoleRule);
				if (list!.ValueKind != JsonValueKind.Object) return await Cancel(Report(L("error: no job list in the search panel")));
				// Jobs sit one level down, under the department they belong to.
				var top = list.GetProperty("Choices").EnumerateArray().Select(c => c.GetString() ?? "").ToList();
				var jobs = new List<(string Department, string Job)>();
				if (list.TryGetProperty("Submenus", out var subs) && subs.ValueKind == JsonValueKind.Object)
					foreach (var sub in subs.EnumerateObject())
						if (int.TryParse(sub.Name, out var at) && at < top.Count)
							jobs.AddRange(sub!.Value.EnumerateArray().Select(j => (top[at]![..^2], j.GetString() ?? "")));
				if (Choose(jobs.Select(j => j.Job).ToList(), role, L("Job")) is not { } job) return await Cancel(64);
				var picked = await Fm.Get("select", ("ptr", Field(list, "Pointer")), ("names", $"{jobs.First(j => j.Job == job).Department}>{job}"), ("fire", "1"));
				if (picked.StartsWith("error", StringComparison.Ordinal)) return await Cancel(Report(picked));
				if (!await Landed(RoleRule, job)) return await Cancel(Report(L($"error: '{job}' did not fit the job list")));
			}
			if (employed != null)
			{
				var list = lists.FirstOrDefault(d => Field(d, "Binds") == EmployedRule);
				if (list!.ValueKind != JsonValueKind.Object) return await Cancel(Report(L("error: no employment status list in the search panel")));
				var choices = list.GetProperty("Choices").EnumerateArray().Select(c => c.GetString() ?? "").ToList();
				if (Choose(choices, employed, L("Working status")) is not { } choice) return await Cancel(64);
				var picked = await Fm.Get("select", ("ptr", Field(list, "Pointer")), ("choice", choice), ("fire", "1"));
				if (picked.StartsWith("error", StringComparison.Ordinal)) return await Cancel(Report(picked));
				if (!await Landed(EmployedRule, choice)) return await Cancel(Report(L($"error: '{choice}' did not fit the employment status list")));
			}
			if (reputation != null)
			{
				var list = lists.FirstOrDefault(d => Field(d, "Binds") == ReputationRule);
				if (list!.ValueKind != JsonValueKind.Object) return await Cancel(Report(L("error: no reputation list in the search panel")));
				var choices = list.GetProperty("Choices").EnumerateArray().Select(c => c.GetString() ?? "").ToList();
				if (Choose(choices, reputation, L("Reputation")) is not { } choice) return await Cancel(64);
				var picked = await Fm.Get("select", ("ptr", Field(list, "Pointer")), ("choice", choice), ("fire", "1"));
				if (picked.StartsWith("error", StringComparison.Ordinal)) return await Cancel(Report(picked));
				if (!await Landed(ReputationRule, choice)) return await Cancel(Report(L($"error: '{choice}' did not fit the reputation list")));
			}
			var apply = await PanelSent(true);
			if (apply == null) return await Cancel(Report(L("error: Apply button not found in the search panel")));
			var applied = await Fm.Get("click", ("ptr", apply));
			if (applied.StartsWith("error", StringComparison.Ordinal)) return await Cancel(Report(applied));
			asked = true;
		}

		if (Option(args, "--filter") is { } wantedFilter)
		{
			if (Choose(filterNames, wantedFilter, L("Filter")) is not { } filter) return 1;
			var chosen = await Fm.Get("select", ("ptr", Field(filters.Value, "Pointer")), ("index", filterNames.IndexOf(filter).ToString()), ("fire", "1"));
			if (chosen.StartsWith("error", StringComparison.Ordinal)) return Report(chosen);
			asked = true;
		}
		// Our own staff among the results or not: the page's switch sending EventFmxFilterSetIncludeOwnStaff.
		if (args.Contains("--own") || args.Contains("--no-own"))
		{
			var toggle = (await Fm.GetJson("buttons", ("json", "1"))).EnumerateArray()
				.FirstOrDefault(b => Field(b, "Page") == Screen.StaffDatabase && Field(b, "Events").Contains("EventFmxFilterSetIncludeOwnStaff", StringComparison.Ordinal));
			if (toggle.ValueKind != JsonValueKind.Object)
			{
				Console.Error.WriteLine(L("The staff search has no switch for our own staff."));
				return 1;
			}
			var set = await Fm.Get("setcontrol", ("ptr", Field(toggle, "Pointer")), ("value", args.Contains("--own") ? "1" : "0"));
			if (set.StartsWith("error", StringComparison.Ordinal)) return Report(set);
			asked = true;
		}
		if (Option(args, "--view") is { } wantedView)
		{
			if (Choose(viewNames, wantedView, L("View")) is not { } view) return 1;
			var chosen = await Fm.Get("select", ("ptr", Field(views.Value, "Pointer")), ("index", offered[viewNames.IndexOf(view)].Row.ToString()));
			if (chosen.StartsWith("error", StringComparison.Ordinal)) return Report(chosen);
			asked = true;
		}

		// The rows refill a moment after a filter or view changes.
		JsonElement people = default;
		var last = "";
		var waited = 0;
		await Until(async () =>
		{
			var now = await StaffRows();
			var text = now.ToString();
			var settled = text == last && now.GetArrayLength() > 0 && (!asked || text != before || ++waited >= 5);
			last = text;
			if (settled) people = now;
			return settled;
		}, seconds: 20);
		if (people.ValueKind != JsonValueKind.Array) people = await StaffRows();

		// What is typed after `find` narrows what the page shows: a name, a job ("scout").
		var typed = Fold(string.Join(" ", Words(args).Skip(1)));
		var rows = people.EnumerateArray().Where(p => typed.Length == 0 || Fold(Field(p, "Name") + " " + Field(p, "JobString")).Contains(typed)).ToList();

		if (json)
		{
			Console.WriteLine(JsonSerializer.Serialize(rows));
			return 0;
		}
		if (rows.Count == 0)
		{
			Console.WriteLine(L("Nothing matches among what the page shows."));
			Ui.Hint(L("A search set before stays on in the game; to take it off: staff find --clear"));
			return 0;
		}
		Columns(rows, L("PERSON"));
		Ui.Hint(L($"\n{rows.Count} people (as many as the page shows). To narrow it: --role <job> · --free · --reputation <level> · --view <view> · to reset: --clear"));
		return 0;
	}
	/// <summary>
	/// Sets lists in a database page's search panel ("Edit Search") and applies them: each is
	/// found by the heading it stands under (the second list of a pair by the word between them,
	/// "and"), chosen in, and waited for — a choice made before the last one has landed is lost.
	/// Null when applied; otherwise what went wrong, with the panel closed again.
	/// </summary>
	// The game's position names by the short ones written on the pitch.
}
