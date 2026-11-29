using System.Text.Json;

namespace FmCli;

internal static partial class Program
{
	/// <summary>
	/// Saves under another name. From then on that is the file the game saves to — its own
	/// automatic saves included — and the one it was loaded from stays as it was.
	/// </summary>
	private static async Task<int> SaveAs(string typed, JsonElement state, bool yes)
	{
		var name = Composed((typed.EndsWith(".fm", StringComparison.OrdinalIgnoreCase) ? typed[..^3] : typed).Trim());
		if (name.Length == 0 || name.IndexOfAny(['/', ':', '\\']) >= 0)
		{
			Console.Error.WriteLine(L("A save name cannot be empty or contain / : \\"));
			return 64;
		}

		var file = Path.Combine(SavesFolder, name + ".fm");
		var exists = File.Exists(file);
		var agreed = Ui.Agreed(yes, exists
			? L($"There is a save called '{name}'; overwrite it (with the state of {SaveDay(state)})?")
			: L($"Save to a new file called '{name}' ({SaveDay(state)})? Later saves go there too."));
		if (agreed == false) return 0;
		if (agreed == null)
		{
			Console.Error.WriteLine(exists
				? L($"There is a save called '{name}'; this overwrites it (with the state of {SaveDay(state)}), and cannot be undone.")
				: L($"The game is saved to a new file called '{name}' ({SaveDay(state)}); later saves go there too."));
			Console.Error.WriteLine(L($"To confirm: save --as \"{name}\" --yes"));
			return 1;
		}

		if (await OpenSaveBrowser() is not { } browser) return 1;
		var before = exists ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue;

		var typedIn = await Fm.Get("type", ("ptr", browser.Box), ("text", name));
		if (typedIn.StartsWith("error", StringComparison.Ordinal))
		{
			await CloseSaveBrowser();
			return Report(typedIn);
		}
		var clicked = await BrowserButton(save: true);
		if (clicked.StartsWith("error", StringComparison.Ordinal))
		{
			await CloseSaveBrowser();
			return Report(clicked);
		}

		// An existing name is asked about once; anything else the game asks is not ours to answer.
		var started = await Until(async () =>
		{
			var now = await Fm.GetJson("state");
			if (Field(now, "Saving") == "True" || Field(now, "State") == "Saving") return true;
			if (File.Exists(file) && File.GetLastWriteTimeUtc(file) > before) return true;
			// Asked again while it stays up: a click while the dialog is still drawn is lost.
			if (await DialogButton("ConfirmSaveOverrideDialog") is { } confirm)
			{
				await Fm.Get("click", ("ptr", confirm));
			}
			return false;
		}, seconds: 12, every: 0.25);

		if (!started)
		{
			var dialogs = await Fm.GetJson("dialog");
			if (dialogs.GetArrayLength() > 0)
				Console.Error.WriteLine(L($"The game is asking something: {DialogWords(dialogs[0], "Title")} — {DialogWords(dialogs[0], "Description")}   (to answer: dialog)"));
			else
			{
				Console.Error.WriteLine(L("Told to save, but the game did not start saving."));
				await CloseSaveBrowser();
			}
			return 1;
		}

		var done = await Until(async () =>
		{
			var now = await Fm.GetJson("state");
			return Field(now, "Saving") != "True" && Field(now, "State") != "Saving" && File.Exists(file) && File.GetLastWriteTimeUtc(file) > before;
		}, seconds: 180);

		Console.WriteLine(done
			? L($"Saved: {name} ({SaveDay(state)}). From now on the game saves to this file.")
			: L("Saving has been going on for three minutes; I stopped waiting."));
		return done ? 0 : 75;
	}
}
