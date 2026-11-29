using System.Text.Json;

namespace FmCli;

/// <summary>
/// Copying a tactic into a slot of its own and clearing a slot. The tactics page
/// has two menus without labels: one for the slot's tactic ("Edit Tactic", "Presets… ›", "Save",
/// "Load…", "Manage Tactics…", "Clear Slot") and one to fill a slot ("Create New Tactic", "Load
/// Tactic", "Copy Tactic ›" with the tactics to copy in its submenu). Known by the data each list
/// writes, rows by their values or the path to them, never by what they read.
/// </summary>
internal static partial class Program
{
	// The tactics page's two menus, known by what each writes: the slot's tactic (edit, save, load,
	// clear) and filling a slot (create, load, copy). Their rows carry numbers the language does not change.
	private const string SlotMenu = "modify-data";
	private const string FillMenu = "add-data";
	private const int SaveRow = 6, LoadRow = 7, ClearRow = 9;

	/// <summary>One of the tactics page's menus, once the page is up.</summary>
	private static async Task<JsonElement?> TacticMenu(string binds)
	{
		var opened = await OpenPage(Screen.Tactics);
		if (opened.StartsWith("error", StringComparison.Ordinal)) { Report(opened); return null; }
		JsonElement menu = default;
		await Until(async () => (menu = (await Fm.GetJson("dropdowns", ("json", "1"), ("deep", "1"))).EnumerateArray()
			.FirstOrDefault(d => Field(d, "Binds") == binds && d.GetProperty("Choices").GetArrayLength() > 0)).ValueKind == JsonValueKind.Object, seconds: 8, every: 0.5);
		return menu!.ValueKind == JsonValueKind.Object ? menu : null;
	}

	private static async Task<int> TacticCopy(string wanted, bool dry)
	{
		// Full slots are told by the tactic count, not by the copy row being missing.
		if (int.TryParse(Field(await TacticInfo(), "TacticCount"), out var held) && held >= 3)
		{
			Console.Error.WriteLine(L("No room to copy to: all three tactic slots are taken (for the slots: tactic slot)."));
			return 1;
		}
		// The copy row is the add list's one row with a submenu; its rows are the tactics, by name.
		var menu = await TacticMenu(FillMenu);
		var folders = menu is { } m && m.TryGetProperty("Submenus", out var subs) ? subs.EnumerateObject().ToList() : [];
		if (menu == null || folders.Count != 1)
		{
			Console.Error.WriteLine(L("The tactics page's copy list was not found."));
			return 1;
		}
		var copyRow = folders[0].Name;
		var tactics = folders[0].Value.EnumerateArray().Select(t => t.GetString() ?? "").ToList();
		if (tactics.Count == 0)
		{
			Console.Error.WriteLine(L("No tactic to copy."));
			return 1;
		}

		string tactic;
		if (wanted != null)
		{
			if (Choose(tactics, wanted, L("Tactics")) is not { } named) return 1;
			tactic = named;
		}
		else if (Ui.Interactive && Ui.Ask(L("Which tactic should be copied?"), tactics) is { } chosen) tactic = tactics[chosen];
		else
		{
			foreach (var t in tactics) Console.WriteLine($"  {t}");
			Console.WriteLine(L("\nTo copy: tactic copy \"<tactic>\""));
			return 0;
		}

		if (dry)
		{
			Console.WriteLine(L($"(dry run) '{tactic}' will be copied to a new slot."));
			return 0;
		}
		var before = int.TryParse(Field(await TacticInfo(), "TacticCount"), out var c0) ? c0 : 0;
		var sent = await Fm.Get("select", ("ptr", Field(menu.Value, "Pointer")), ("path", $"{copyRow},{tactics.IndexOf(tactic)}"), ("fire", "1"));
		if (sent.StartsWith("error", StringComparison.Ordinal)) return Report(sent);
		JsonElement info = default;
		var copied = await Until(async () => int.TryParse(Field(info = await TacticInfo(), "TacticCount"), out var c) && c > before, seconds: 6, every: 0.25);
		Console.WriteLine(copied
			? L($"Copied. Active: slot {(int.TryParse(Field(info, "CurrentTacticSlot"), out var s) ? s + 1 : 0)}, {Field(info, "Name")}. Slots: tactic slot")
			: L("The copy did not appear; look at the slots: tactic slot"));
		return copied ? 0 : 1;
	}

	private static async Task<int> TacticClear(string wanted, bool yes, bool dry)
	{
		var info = await TacticInfo();
		if (Field(info, "TacticCount") == "1")
		{
			Console.Error.WriteLine(L("There is only one tactic; it is not emptied."));
			return 1;
		}
		// The menu clears the slot that is in use, so the one asked for is made so first.
		var active = int.TryParse(Field(info, "CurrentTacticSlot"), out var a) ? (a + 1).ToString() : "";
		if (wanted != null && wanted != active)
		{
			if (dry) { Console.WriteLine(L($"(dry run) Would switch to slot {wanted} and empty it.")); return 0; }
			var switched = await TacticSlot(wanted, false);
			if (switched != 0) return switched;
			info = await TacticInfo();
		}
		var slot = int.TryParse(Field(info, "CurrentTacticSlot"), out var b) ? b + 1 : 0;
		var agreed = dry ? null : Ui.Agreed(yes, L($"Empty slot {slot} ({Field(info, "Name")})?"));
		if (agreed == false) return 0;
		if (agreed == null)
		{
			Console.WriteLine(L($"Slot {slot} ({Field(info, "Name")}) will be emptied. To confirm: tactic clear {slot} --yes"));
			return 0;
		}
		if (await TacticMenu(SlotMenu) is not { } menu)
		{
			Console.Error.WriteLine(L("The tactic menu was not found."));
			return 1;
		}
		var before = int.TryParse(Field(info, "TacticCount"), out var c0) ? c0 : 0;
		var sent = await Fm.Get("select", ("ptr", Field(menu, "Pointer")), ("value", ClearRow.ToString()), ("fire", "1"));
		if (sent.StartsWith("error", StringComparison.Ordinal)) return Report(sent);

		// The game asks first (its deleteTacticConfirmation dialog); it is answered the way the game's
		// own handler does (dialog?press=primary): a simulated click on the button often closed nothing.
		// The question is not given a fixed while of its own: the slot's count dropping is the same answer.
		JsonElement dialogs = default;
		var asked = await Until(async () =>
		{
			dialogs = await Fm.GetJson("dialog");
			return dialogs.ValueKind == JsonValueKind.Array && dialogs.EnumerateArray().Any(d => Field(d, "Type") == "deleteTacticConfirmation")
				|| int.TryParse(Field(info = await TacticInfo(), "TacticCount"), out var c) && c < before;
		}, seconds: 8, every: 0.25);
		if (asked && dialogs.EnumerateArray().FirstOrDefault(d => Field(d, "Type") == "deleteTacticConfirmation") is { ValueKind: JsonValueKind.Object } question)
		{
			var go = question.GetProperty("Buttons").EnumerateArray().FirstOrDefault(x => Field(x, "Slot") == "primary");
			var said = await Fm.Get("dialog", ("press", "primary"));
			if (said.StartsWith("error", StringComparison.Ordinal)) return Report(said);
			Console.WriteLine($"{DialogWords(question, "Title")} → {DialogWords(go, "Label")}");
		}
		var cleared = await Until(async () => int.TryParse(Field(info = await TacticInfo(), "TacticCount"), out var c) && c < before, seconds: 6, every: 0.25);
		Console.WriteLine(cleared ? L($"Slot {slot} emptied. Active: {Field(info, "Name")}") : L("The slot was not emptied; look: tactic slot"));
		return cleared ? 0 : 1;
	}
}
