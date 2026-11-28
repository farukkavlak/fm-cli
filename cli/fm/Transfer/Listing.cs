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
	private const string ListingAction = "PersonSetPlayersTransferStatus", ListingBinds = "status.SetTransferStatusTransferStatus";
	private const int Unlisted = 0, Listed = 1, TransferListedFlag = 5;
	// The price box's amount, by its data path: the transfer status session's asking price list.
	private const string AskingPriceValue = ".SetTransferStatusAskingPriceListProps.ForeignValue.PropertyValue";

	private static async Task<int> Listing(bool json, string[] args)
	{
		if (await NotNow() is { } refused) return refused;
		var words = Words(args).ToList();
		if (words.Count == 0)
		{
			Ui.Hint(L("usage: listing <player> [--off] [--status] [--price <amount>]   (put one of our players on the transfer list, --price with an asking price, --off takes him off it, --status only says where he stands)"), Console.Error);
			return 64;
		}
		var off = args.Contains("--off");
		var wanted = off ? Unlisted : Listed;
		long? price = null;
		if (Option(args, "--price") is { } typedPrice)
		{
			if (MoneyFormat.Parse(typedPrice) is not { } amount || amount <= 0 || off)
			{
				Ui.Hint(L("usage: listing <player> --price <amount>   (an amount as the game shows money, e.g. 2.5M; not with --off)"), Console.Error);
				return 64;
			}
			price = amount;
		}

		if (await PersonMenu(string.Join(" ", words), "Player") is not { } menu) return 1;
		var name = menu.Name;
		// Where he stands now, from his own status flags: the window's list shows a default until the session fills it.
		async Task<bool?> OnList() => (await SquadFlags()).TryGetValue(name, out var mine) ? mine.Any(f => f.Id == TransferListedFlag) : null;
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
			var asking = before.Value && await AskingPriceOf(name) is > 0 and var held ? MoneyFormat.Shown(held) : (long?)null;
			if (json) Console.WriteLine(JsonOut.Of(new { Name = name, Listed = before.Value, AskingPrice = asking }));
			else Console.WriteLine(before.Value ? L($"{name} is already on the transfer list.") : L($"{name} is not on the transfer list."));
			return 0;
		}
		if (before == !off && price == null)
		{
			await Fm.Get("actions", ("close", "1"));
			Console.WriteLine(off ? L($"{name} is not on the transfer list.") : L($"{name} is already on the transfer list."));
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
		async Task<bool> Window()
		{
			list = (await Fm.GetJson("dropdowns", ("json", "1"))).EnumerateArray().FirstOrDefault(d => Field(d, "Binds") == ListingBinds);
			var buttons = (await Fm.GetJson("buttons", ("json", "1"))).EnumerateArray().ToList();
			confirm = buttons.FirstOrDefault(b => Field(b, "Events").Contains("EventFmxConfirmChanges", StringComparison.Ordinal));
			cancel = buttons.FirstOrDefault(b => Field(b, "Events").Contains("EventFmxRevert", StringComparison.Ordinal));
			return list.ValueKind == JsonValueKind.Object && confirm.ValueKind == JsonValueKind.Object && cancel.ValueKind == JsonValueKind.Object;
		}
		// The list is drawn before the session fills it: its values are the sign it is ready.
		async Task<bool> Filled() => await Window() && list.TryGetProperty("Values", out var vs) && vs.GetArrayLength() > 0;
		if (!await Until(Filled, seconds: 8, every: 0.25))
		{
			Console.Error.WriteLine(L("The transfer status window did not open."));
			return 1;
		}
		async Task<int> Leave(int code)
		{
			await Fm.Get("press", ("ptr", Field(cancel, "Pointer")));
			await Until(async () => !await Window(), seconds: 4, every: 0.2);
			return code;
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
			Console.Error.WriteLine(L("The transfer status could not be chosen."));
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
			Console.Error.WriteLine(listed ? L($"The game did not take it: {name} is still on the transfer list.") : L($"The game did not take it: {name} is not on the transfer list."));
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
		if (json) Console.WriteLine(JsonOut.Of(new { Name = name, Listed = listed, AskingPrice = shownPrice }));
		else if (shownPrice is { } p) Console.WriteLine(L($"{name} is on the transfer list, asking {MoneyFormat.Short(p)}."));
		else Console.WriteLine(off ? L($"{name} is off the transfer list.") : L($"{name} is on the transfer list."));
		return 0;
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
