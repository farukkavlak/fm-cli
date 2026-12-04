using System.Globalization;
using System.Text.Json;

namespace FmCli;

/// <summary>
/// Putting one of our players on the transfer list, or taking him off it. His actions hold
/// "Set Transfer Status" (PersonSetPlayersTransferStatus), which opens the status window of the
/// SetTransferStatus edit session: its list bound to SetTransferStatusTransferStatus holds the
/// game's values (0 not set, 1 transfer listed). The value is chosen, Confirm
/// (EventFmxConfirmChanges) sends it, and his status flags are read back: TransferListed (5).
/// The game asks nothing and it is undone by --off, so it is done at once; --status only reads.
/// The loan list (--loan) is on the window's other tab (the game's tab id LoanStatus, chosen through /tabs), bound to
/// SetTransferStatusLoanStatus (2 available for loan), read back by ListedForLoan (7).
///
/// An asking price (--price, in the currency the game shows) goes in through the price box's list:
/// typing into the box does nothing in the game itself (each check only rounds what the session
/// holds), while a choice in its list copies the selected item into the session
/// (SetDatastoreValue: selectedAskingPrice → SetTransferStatusEditSession.SetTransferStatusAskingPrice).
/// The selected item is given the amount in the game's own money (the shown amount over
/// <see cref="MoneyFormat.Rate"/>), the list's choice is sent, and the session holding that amount is
/// the sign it took. After Confirm it is read back from the player: TransferValueRange.AskingPrice.
/// </summary>
internal static partial class Program
{
	private const string ListingAction = "PersonSetPlayersTransferStatus", ListingBinds = "status.SetTransferStatusTransferStatus",
		LoanListingBinds = "status.SetTransferStatusLoanStatus";
	// The loan list's values: 0 no status set, 2 available for loan (64 unavailable for loan, not asked for here).
	private const int Unlisted = 0, Listed = 1, AvailableForLoan = 2, TransferListedFlag = 5, LoanListedFlag = 7;
	// The window's tab of the loan list, by the game's tab id (/tabs).
	private const string LoanTab = "LoanStatus";
	// The price box's amount, by its data path: the transfer status session's asking price list.
	private const string AskingPriceValue = ".SetTransferStatusAskingPriceListProps.ForeignValue.PropertyValue";

	private static async Task<int> Listing(bool json, string[] args)
	{
		if (await NotNow() is { } refused) return refused;
		var words = Words(args).ToList();
		if (words.Count == 0)
		{
			Ui.Hint(L("usage: listing <player> [--loan] [--off] [--status] [--price <amount>]   (put one of our players on the transfer list, --loan on the loan list, --price with an asking price, --off takes him off it, --status only says where he stands)"), Console.Error);
			return 64;
		}
		var off = args.Contains("--off");
		var loan = args.Contains("--loan");
		var (binds, flag) = loan ? (LoanListingBinds, LoanListedFlag) : (ListingBinds, TransferListedFlag);
		var wanted = off ? Unlisted : loan ? AvailableForLoan : Listed;
		long? price = null;
		if (Option(args, "--price") is { } typedPrice)
		{
			if (MoneyFormat.Parse(typedPrice) is not { } amount || amount <= 0 || off || loan)
			{
				Ui.Hint(L("usage: listing <player> --price <amount>   (an amount as the game shows money, e.g. 2.5M; not with --off or --loan)"), Console.Error);
				return 64;
			}
			price = amount;
		}

		if (await PersonMenu(string.Join(" ", words), "Player") is not { } menu) return 1;
		var name = menu.Name;
		// Where he stands now, from his own status flags: the window's list shows a default until the session fills it.
		async Task<bool?> OnList() => (await SquadFlags()).TryGetValue(name, out var mine) ? mine.Any(f => f.Id == flag) : null;
		var before = await OnList();
		if (before == null)
		{
			await Fm.Get("actions", ("close", "1"));
			Console.Error.WriteLine(L($"{name} is not in our squad."));
			return 1;
		}
		// --status asks where he stands and changes nothing
		if (args.Contains("--status"))
		{
			await Fm.Get("actions", ("close", "1"));
			// the asking price, in the money shown, only while he is listed (the game keeps an old one after)
			var asking = !loan && before.Value && await AskingPriceOf(name) is > 0 and var held ? MoneyFormat.Shown(held) : (long?)null;
			if (json) Console.WriteLine(loan ? JsonOut.Of(new { Name = name, LoanListed = before.Value }) : JsonOut.Of(new { Name = name, Listed = before.Value, AskingPrice = asking }));
			else Console.WriteLine(Where(before.Value, already: true));
			return 0;
		}
		if (before == !off && price == null)
		{
			await Fm.Get("actions", ("close", "1"));
			Console.WriteLine(Where(!off, already: true));
			return 0;
		}
		if (FirstOf(menu.Entries, ListingAction) is not { } entry || !IsEnabled(entry))
		{
			await Fm.Get("actions", ("close", "1"));
			Console.Error.WriteLine(L($"{name} has no transfer status to set (he may not be ours)."));
			return 1;
		}
		var pressed = await ChooseEntry(entry, menu.Entries);
		if (pressed.StartsWith("error", StringComparison.Ordinal)) return Report(pressed);

		JsonElement list = default, confirm = default, cancel = default;
		// The window is up while its transfer list and its buttons are; the list asked for is read beside them.
		async Task<bool> Window()
		{
			var lists = (await Fm.GetJson("dropdowns", ("json", "1"))).EnumerateArray().ToList();
			list = lists.FirstOrDefault(d => Field(d, "Binds") == binds);
			var buttons = (await Fm.GetJson("buttons", ("json", "1"))).EnumerateArray().ToList();
			confirm = buttons.FirstOrDefault(b => Field(b, "Events").Contains("EventFmxConfirmChanges", StringComparison.Ordinal));
			cancel = buttons.FirstOrDefault(b => Field(b, "Events").Contains("EventFmxRevert", StringComparison.Ordinal));
			return lists.Any(d => Field(d, "Binds") == ListingBinds) && confirm.ValueKind == JsonValueKind.Object && cancel.ValueKind == JsonValueKind.Object;
		}
		// The list is drawn before the session fills it: its values are the sign it is ready.
		async Task<bool> Filled() => await Window() && list.ValueKind == JsonValueKind.Object && list.TryGetProperty("Values", out var vs) && vs.GetArrayLength() > 0;
		async Task<int> Leave(int code)
		{
			await Fm.Get("press", ("ptr", Field(cancel, "Pointer")));
			await Until(async () => !await Window(), seconds: 4, every: 0.2);
			return code;
		}
		if (!await Until(loan ? Window : Filled, seconds: 8, every: 0.25))
		{
			Console.Error.WriteLine(L("The transfer status window did not open."));
			return cancel.ValueKind == JsonValueKind.Object ? await Leave(1) : 1;
		}
		// The loan list is drawn only on its own tab: the tab is chosen by its id, and its list's values say it is up.
		if (loan)
		{
			var tabs = (await Fm.GetJson("tabs")).EnumerateArray()
				.FirstOrDefault(g => g.GetProperty("Ids").EnumerateArray().Any(i => i.GetString() == LoanTab));
			var opened = tabs.ValueKind == JsonValueKind.Object ? await Fm.Get("tabs", ("ptr", Field(tabs, "Pointer")), ("id", LoanTab)) : "error: no loan tab";
			if (opened.StartsWith("error", StringComparison.Ordinal) || !await Until(Filled, seconds: 8, every: 0.25))
			{
				Console.Error.WriteLine(L("The loan status could not be opened in the transfer status window."));
				return await Leave(1);
			}
		}

		var values = list.TryGetProperty("Values", out var v) ? v.EnumerateArray().Select(x => x.ToString()).ToList() : [];
		var shown = list.TryGetProperty("Shown", out var s) ? s.EnumerateArray().Select(x => x.ToString()).ToList() : [];
		var at = values.IndexOf(wanted.ToString());
		if (at < 0)
		{
			Console.Error.WriteLine(L($"The game offers no such transfer status for {name}: {string.Join(" · ", shown)}"));
			return await Leave(1);
		}
		var said = at < shown.Count ? shown[at] : "";
		// the game asks nothing here, and it is undone the same way: no question of our own either
		if (!json) Console.WriteLine(Dim($"{name} → {said}"));

		var chosen = await Fm.Get("select", ("ptr", Field(list, "Pointer")), ("value", wanted.ToString()));
		if (chosen.StartsWith("error", StringComparison.Ordinal)) { await Leave(1); return Report(chosen); }
		// The list writes the value back as its selection: the game's sign the session took it.
		if (!await Until(async () => await Window() && int.TryParse(Field(list, "Selected"), out var i) && i >= 0 && i < values.Count && values[i] == wanted.ToString(), seconds: 4, every: 0.2))
		{
			Console.Error.WriteLine(loan ? L("The loan status could not be chosen.") : L("The transfer status could not be chosen."));
			return await Leave(1);
		}
		if (price is { } asked && await SetAskingPrice(asked) is { } failed)
		{
			Console.Error.WriteLine(failed);
			return await Leave(1);
		}
		await Fm.Get("press", ("ptr", Field(confirm, "Pointer")));
		await Until(async () => !await Window(), seconds: 6, every: 0.2);

		// Read back: the game often says yes and does nothing.
		var listed = false;
		var landed = await Until(async () => (listed = await OnList() == true) == !off, seconds: 6, every: 0.5);
		if (!landed)
		{
			Console.Error.WriteLine(L($"The game did not take it: {Where(listed, already: false)}"));
			return 1;
		}
		long? shownPrice = null;
		if (price is { } wantedPrice)
		{
			// Read back from the player: the game may hold another amount than the one sent (its minimum).
			long held = -1;
			await Until(async () => (held = await AskingPriceOf(name)) > 0, seconds: 6, every: 0.3);
			shownPrice = held > 0 ? MoneyFormat.Shown(held) : null;
			if (shownPrice is not { } got || Math.Abs(got - wantedPrice) > Math.Max(1, (long)Math.Ceiling(MoneyFormat.Rate)))
			{
				Console.Error.WriteLine(shownPrice is { } other
					? L($"The game took {name}'s asking price as {MoneyFormat.Short(other)}, not {MoneyFormat.Short(wantedPrice)}.")
					: L($"The game did not take {name}'s asking price."));
				return 1;
			}
		}
		if (json) Console.WriteLine(loan ? JsonOut.Of(new { Name = name, LoanListed = listed }) : JsonOut.Of(new { Name = name, Listed = listed, AskingPrice = shownPrice }));
		else if (shownPrice is { } p) Console.WriteLine(L($"{name} is on the transfer list, asking {MoneyFormat.Short(p)}."));
		else Console.WriteLine(loan ? (off ? L($"{name} is off the loan list.") : L($"{name} is on the loan list."))
			: off ? L($"{name} is off the transfer list.") : L($"{name} is on the transfer list."));
		return 0;

		// where he stands on the list asked for
		string Where(bool on, bool already) => loan
			? on ? (already ? L($"{name} is already on the loan list.") : L($"{name} is still on the loan list.")) : L($"{name} is not on the loan list.")
			: on ? (already ? L($"{name} is already on the transfer list.") : L($"{name} is still on the transfer list.")) : L($"{name} is not on the transfer list.");
	}

	/// <summary>
	/// Puts an asking price into the open transfer status window: the price box is found by the data
	/// path its amount is bound to, its list by the path of its choice; the list's selected item is given
	/// the amount in the game's money and the list's own choice is sent. Null when the session holds it,
	/// else what went wrong.
	/// </summary>
	private static async Task<string?> SetAskingPrice(long shown)
	{
		var amount = (long)Math.Round(shown / MoneyFormat.Rate);
		string status = "", selected = "";
		foreach (var box in (await Fm.GetJson("buttons", ("json", "1"))).EnumerateArray())
		{
			if (!Field(box, "Events").Contains("EventFmxValidateCashValue", StringComparison.Ordinal)) continue;
			var paths = await Fm.GetJson("setnumber", ("ptr", Field(box, "Pointer")), ("value", "0"), ("inspect", "1"), ("json", "1"));
			if (paths.ValueKind != JsonValueKind.Object || !Field(paths, "Value").EndsWith(AskingPriceValue, StringComparison.Ordinal)) continue;
			status = Field(paths, "Value")[..^AskingPriceValue.Length];
			selected = Field(paths, "Selected");
			break;
		}
		if (status.Length == 0 || selected.Length == 0) return L("The window has no asking price box.");
		var choice = selected[(selected.LastIndexOf('.') + 1)..];
		var list = (await Fm.GetJson("dropdowns", ("json", "1"))).EnumerateArray().FirstOrDefault(d => Field(d, "Binds") == choice);
		if (list.ValueKind != JsonValueKind.Object) return L("The asking price box has no list.");

		// The list holds an item only while the session's amount is one of its steps: one is chosen first
		// (a choice alone writes only the page, not the game), and that item is given the amount.
		if (list.TryGetProperty("Values", out var values) && values.EnumerateArray().FirstOrDefault() is { ValueKind: not JsonValueKind.Undefined } any)
		{
			var chosen = await Fm.Get("select", ("ptr", Field(list, "Pointer")), ("value", any.ToString()));
			if (chosen.StartsWith("error", StringComparison.Ordinal)) return chosen;
		}
		var set = await Fm.Get("refset", ("path", selected), ("prop", "PropertyValue"), ("int", amount.ToString(CultureInfo.InvariantCulture)));
		if (set.StartsWith("error", StringComparison.Ordinal)) return set;
		var sent = await Fm.Get("press", ("ptr", Field(list, "Pointer")));
		if (sent.StartsWith("error", StringComparison.Ordinal)) return sent;
		// The session holding the amount is the game's sign the choice landed.
		var held = "";
		if (await Until(async () => (held = Field(await Fm.Pull(status, "SetTransferStatusAskingPrice"), "SetTransferStatusAskingPrice")) == amount.ToString(CultureInfo.InvariantCulture), seconds: 4, every: 0.1))
			return null;
		return L($"The asking price did not reach the game (it holds {held}).");
	}

	/// <summary>One of our players' asking price in the game's money, from his record; -1 when he has none.</summary>
	private static async Task<long> AskingPriceOf(string name)
	{
		var players = await Fm.Pull("Human.Team.Players", "Name,TransferValueRange.AskingPrice", list: true);
		if (players.ValueKind != JsonValueKind.Array) return -1;
		var row = players.EnumerateArray().FirstOrDefault(p => Field(p, "Name") == name);
		return long.TryParse(Field(row, "TransferValueRange.AskingPrice"), out var asking) ? asking : -1;
	}
}
