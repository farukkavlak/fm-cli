namespace FmCli;

/// <summary>
/// The team instructions with the ball and without it, read and changed with no page opened
///. Each instruction is a number: `data.TacticTeamInstruction` answers for it
/// once an `ID` variable sits beside the static data, with its name and the numbers of its
/// settings, and `data.TacticTeamInstructionOption` names a setting the same way. The team's
/// tactic (`Human.Team.Tactic`, with a `Boolean` variable set True — False is another copy the
/// planner does not show) gives the setting in use as `SelectedTeamInstructionOption` beside a
/// `TeamInstructionID`, and writing a setting's number there changes it in the game.
/// </summary>
internal static partial class Program
{
	private sealed record TeamInstruction(int Id, string Name, string Group, bool WithBall, List<(long Id, string Name)> Options);

	private static string TeamInstructionsFile => CacheFile("team-instructions.json");

	/// <summary>
	/// Where each instruction is shown, in the game's order: the planner's four phases with the
	/// ball (Dribbling is one setting shown in two of them) and the instructions without it.
	/// 31, a second "Supporting Runs", is on no page.
	/// </summary>
	private static (string Language, (string Group, bool WithBall, int[] Ids)[] Value)? TeamInstructionGroupsKept;

	private static (string Group, bool WithBall, int[] Ids)[] TeamInstructionGroups => PerLanguage(ref TeamInstructionGroupsKept, () =>
	[
		(L("Overall"), true, [1, 21, 4, 3, 5, 7, 6]),
		(L("Final third"), true, [19, 18, 27, 26]),
		(L("Progression"), true, [28, 30, 20]),
		(L("Playmaking"), true, [24, 29, 17, 16]),
		(L("Out of possession"), false, [8, 9, 15, 10, 25, 11, 12, 22, 23]),
	]);

	/// <summary>Learns the game's words for the instructions' and their settings' names (one call; none in an English game).</summary>
	private static Task AskInstructionWords(List<TeamInstruction> catalogue) =>
		GameWords.Ask(Fm, [.. catalogue.Select(i => i.Name), .. catalogue.SelectMany(i => i.Options.Select(o => o.Name))]);

	/// <summary>
	/// An instruction or a setting by the game's own number ("#22"), the same in every language and save: how the
	/// language layer hands over a choice it read by id (T233). Default when it is not one of them: the name is tried, and
	/// the options are listed.
	/// </summary>
	private static T? ByNumber<T>(IEnumerable<T> items, Func<T, long> id, string word) =>
		word.StartsWith('#') && long.TryParse(word[1..], out var n) ? items.SingleOrDefault(i => id(i) == n) : default;

	private static async Task<int> TacticInstructions(List<string> words, bool oop, bool dry, bool refresh)
	{
		if (!await Fm.InGame())
		{
			Console.Error.WriteLine(L("No save is loaded. Load one with `fmcli continue`."));
			return 69;
		}
		if (!await FindMatchTactic())
		{
			Console.Error.WriteLine(L("The match's tactic was not found."));
			return 1;
		}
		var catalogue = await TeamInstructionCatalogue(refresh);
		if (catalogue.Count == 0)
		{
			Console.Error.WriteLine(L("The team instructions could not be read from the game."));
			return 1;
		}
		var now = await TeamInstructionsNow(catalogue);
		if (now.Count == 0)
		{
			Console.Error.WriteLine(L("The team's tactic could not be read. If there is no tactic: tactic new"));
			return 1;
		}
		string Setting(TeamInstruction i) => now.TryGetValue(i.Id, out var o) ? i.Options.FirstOrDefault(x => x.Id == o).Name ?? o.ToString() : "?";
		// The names are the plugin's English (kept in a file); they are shown in the game's words.
		await AskInstructionWords(catalogue);
		string Shown(string name) => GameWords.Of(name);

		if (words.Count == 0)
		{
			var shown = catalogue.Where(i => !oop || !i.WithBall).ToList();
			if (Ui.Json)
			{
				Console.WriteLine(JsonOut.Of(shown.Select(i => new { Phase = i.Group, WithBall = i.WithBall, Label = i.Name, ShownLabel = Shown(i.Name), Value = Setting(i), ShownValue = Shown(Setting(i)), Choices = i.Options.Select(o => o.Name), ShownChoices = i.Options.Select(o => Shown(o.Name)) })));
				return 0;
			}
			var first = true;
			foreach (var group in shown.GroupBy(i => i.WithBall))
			{
				if (!first) Console.WriteLine();
				first = false;
				if (Ui.Rich) Ui.Line($"[bold underline]{(group.Key ? L("In possession") : L("Out of possession"))}[/]"); else Console.WriteLine(group.Key ? L("IN POSS.") : L("OUT OF POSS."));
				foreach (var phase in group.GroupBy(i => i.Group))
				{
					if (group.Key) { if (Ui.Rich) Ui.Line($"[bold]{Ui.Safe(phase.Key)}[/]"); else Console.WriteLine(phase.Key); }
					foreach (var i in phase)
						if (Ui.Rich) Ui.Line($"  [dim]{Ui.Safe(Shown(i.Name)),-30}[/] [yellow]{Ui.Safe(Shown(Setting(i)))}[/]");
						else Console.WriteLine($"  {Shown(i.Name)}: {Shown(Setting(i))}");
				}
			}
			Console.WriteLine(L("\nTo change: tactic instructions \"<instruction>\" [<value>]"));
			return 0;
		}

		// "Final Third/Dribbling" was how the screen's two Dribbling cells were told apart; it is one setting.
		var asked = words[0];
		if (asked.IndexOf('/') is var slash and > 0) asked = asked[(slash + 1)..];
		var target = ByNumber(catalogue, i => i.Id, asked.Trim());
		if (target == null)
		{
			if (Choose(catalogue.Select(i => i.Name).ToList(), asked.Trim(), L("Instruction")) is not { } named) return 1;
			target = catalogue.First(i => i.Name == named);
		}
		var current = Setting(target);
		var choices = target.Options.Select(o => o.Name).ToList();

		string choice;
		if (words.Count > 1)
		{
			var typed = string.Join(" ", words.Skip(1));
			if ((ByNumber(target.Options, o => o.Id, typed) is { Name: { } byId } ? byId : Choose(choices, typed, Shown(target.Name))) is not { } picked) return 1;
			choice = picked;
		}
		else if (Ui.Interactive && !dry)
		{
			if (Ui.Ask(Shown(target.Name), choices.Select(Shown).ToList(), current: choices.IndexOf(current), cancel: L("Cancel")) is not { } picked) return 0;
			choice = choices[picked];
		}
		else if (Ui.Json)
		{
			Console.WriteLine(JsonOut.Of(new { Instruction = target.Name, ShownInstruction = Shown(target.Name), Value = current, ShownValue = Shown(current), Choices = choices, ShownChoices = choices.Select(Shown) }));
			return 0;
		}
		else
		{
			Console.WriteLine(L($"{Shown(target.Name)}: {Shown(current)}\nOptions: {string.Join(" · ", choices.Select(Shown))}"));
			return 0;
		}

		if (dry || choice == current)
		{
			Console.WriteLine(dry ? L($"(dry run) {Shown(target.Name)}: {Shown(current)} → {Shown(choice)}") : L($"{Shown(target.Name)} is already {Shown(choice)}."));
			return 0;
		}

		var option = target.Options.First(o => o.Name == choice).Id;
		var scope = await TacticScope(target.Id);
		if (scope == null) return Report(L("error: the tactic could not be bound"));
		// Written before it is bound, the setting stays a value of that place and never reaches the game.
		await PullEach([($"{TacticAt(scope)}", "SelectedTeamInstructionOption")]);
		var said = await Fm.Get("pathset", ("to", $"{TacticAt(scope)}.SelectedTeamInstructionOption"), ("int", option.ToString()));
		if (said.StartsWith("error", StringComparison.Ordinal)) return Report(said);

		// Read back from a place of its own: the one written to answers with what was written.
		long? after = null;
		var took = await Until(async () => (after = (await TeamInstructionsNow([target])).GetValueOrDefault(target.Id)) == option, seconds: 5, every: 0.3);
		if (Ui.Json) Console.WriteLine(JsonOut.Of(new { Instruction = target.Name, Was = current, Value = took ? choice : Setting(target), Changed = took }));
		else Console.WriteLine(took ? $"{Shown(target.Name)}: {Shown(current)} → {Shown(choice)}{Stoppage()}" : L($"{Shown(target.Name)}: the game did not take the change."));
		return took ? 0 : 1;
	}
}
