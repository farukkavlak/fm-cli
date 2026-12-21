using System.Text.RegularExpressions;

namespace FmCli;

/// <summary>
/// How a typed name is held against a person's name. A name's parts can be joined by a mark
/// (Williams-Barnett, Jun'ai, N'Golo): each part counts as a word, and so do the parts run together,
/// so "Williams Barnett", "Williams-Barnett", "Jun ai" and "Junai" all fit. Only marks are looked at,
/// never words of a language.
/// </summary>
internal static partial class Program
{
	private static readonly char[] NameMarks = ['-', '\'', '’', '‘', '`', '´', '.'];

	/// <summary>The words of a typed name, folded: split at spaces and at the marks inside a name.</summary>
	internal static string[] TypedNameWords(string typed) =>
		Fold(typed).Split([' ', .. NameMarks], StringSplitOptions.RemoveEmptyEntries);

	/// <summary>A person's name as words to be fitted: each part, and each space-separated piece with its parts run together.</summary>
	internal static HashSet<string> PersonNameWords(string name)
	{
		var words = new HashSet<string>(StringComparer.Ordinal);
		foreach (var piece in Fold(name).Split(' ', StringSplitOptions.RemoveEmptyEntries))
		{
			var parts = piece.Split(NameMarks, StringSplitOptions.RemoveEmptyEntries);
			words.UnionWith(parts);
			if (parts.Length > 0) words.Add(string.Concat(parts));
		}
		return words;
	}

	/// <summary>The same name, marks and spaces aside: "Jun'ai Byfield" is "Junai Byfield" is "Jun ai Byfield".</summary>
	internal static bool SameName(string name, string typed) =>
		TypedNameWords(typed) is { Length: > 0 } t && string.Concat(TypedNameWords(name)) == string.Concat(t);

	/// <summary>Every typed word is a whole word of the name ("cerin": Čerin, not Nocerino).</summary>
	internal static bool NameHasWords(string name, string typed) =>
		TypedNameWords(typed) is { Length: > 0 } t && PersonNameWords(name) is var words && t.All(words.Contains);

	/// <summary>Every typed word starts a word of the name ("zzzq" is not Matteo Zazza).</summary>
	internal static bool NameStartsWords(string name, string typed) =>
		TypedNameWords(typed) is { Length: > 0 } t && PersonNameWords(name) is var words
		&& t.All(w => words.Any(x => x.StartsWith(w, StringComparison.Ordinal)));

	/// <summary>
	/// The game's id given for a person: "#2000485995" alone, or after a name ("Byfield #2000485995"), as the
	/// squad lists print it. The name without it comes back beside it; null for the id when none is given.
	/// </summary>
	internal static (string Name, string? Id) PersonId(string wanted) =>
		Regex.Match(wanted, @"^(.*?)\s*#(\d+)\s*$") is { Success: true } m ? (m.Groups[1].Value.Trim(), m.Groups[2].Value) : (wanted, null);

	/// <summary>
	/// `--uid 2000485995` put into the person's name as "#2000485995", so it goes where a name goes.
	/// Null when the flag is not given; "" when it is given without an id of digits.
	/// </summary>
	internal static string? UidFlag(string[] args) =>
		Array.IndexOf(args, "--uid") is var at && at < 0 ? null
		: at + 1 < args.Length && Regex.IsMatch(args[at + 1], @"^#?\d+$") ? "#" + args[at + 1].TrimStart('#') : "";
}
