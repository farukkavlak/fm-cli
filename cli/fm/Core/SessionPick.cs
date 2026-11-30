namespace FmCli;

/// <summary>
/// In the session, a number alone picks a row of the list shown last: the number in its #
/// column, the row's place for `inbox`, `players` and `search`, the shirt number for `squad`.
/// Each row is kept as the command it stands for, held by the game's own ids (a message's number
/// as `inbox` keeps it, a player's UniqueId), never by its place on a page read again. Any other
/// command forgets the list.
/// </summary>
internal static partial class Program
{
	private sealed record PickList(string From, Dictionary<int, (string Label, string[] Command)> Rows, bool Stop = false);

	private static PickList? lastList;

	/// <summary>The rows a list command just showed, numbered from 1 in the order shown.</summary>
	private static void ShowedList(string from, List<(string Label, string[] Command)> rows) =>
		ShowedList(from, rows.Select((r, i) => (i + 1, r)).ToDictionary(x => x.Item1, x => x.r));

	/// <summary>The rows a list command just showed, each under the number it showed for it.</summary>
	private static void ShowedList(string from, Dictionary<int, (string Label, string[] Command)> rows, bool stop = false)
	{
		lastList = rows.Count > 0 ? new PickList(from, rows, stop) : null;
		var people = rows.Values.Select(r => r.Command is ["player", var who] && who.LastIndexOf(" #", StringComparison.Ordinal) is var cut and > 0
			? new Nl.SaveName(Nl.SaveName.Player, who[(cut + 2)..], who[..cut]) : null).OfType<Nl.SaveName>().ToList();
		if (people.Count > 0) shownPeople = [.. people, .. shownPeople.Where(s => people.All(p => p.Id != s.Id)).Take(60 - Math.Min(60, people.Count))];
	}

	/// <summary>The players the lists shown last named, by their ids: a sentence after the list can name one of them.</summary>
	private static List<Nl.SaveName> shownPeople = [];

	internal static void ForgetShownPeople() => shownPeople = [];

	internal static void ForgetList() => lastList = null;

	internal static bool HasList => lastList != null;

	/// <summary>The list shown last is a stop's answers.</summary>
	internal static bool ListIsStop => lastList is { Stop: true };

	/// <summary>The command a number alone stands for, having said which list it came from; null having said why not.</summary>
	internal static string[]? Picked(int number)
	{
		if (lastList is not { } list)
		{
			Console.Error.WriteLine(L($"No list to pick {number} from: inbox, squad, players or search first."));
			return null;
		}
		if (!list.Rows.TryGetValue(number, out var row))
		{
			Console.Error.WriteLine(L($"No {number} in the {list.From} list."));
			return null;
		}
		var (label, command) = row;
		if (command.Length == 0)
		{
			Console.Error.WriteLine(L($"{label}: nothing to open from here."));
			return null;
		}
		if (Ui.Rich) Ui.Line($"[dim]{Ui.Safe(L($"{list.From} {number}: {label}"))}[/]");
		return command;
	}
}
