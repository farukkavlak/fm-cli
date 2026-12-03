using System.Text.Json;

namespace FmCli.Nl;

/// <summary>
/// One of the game's choices a sentence can mean: a player instruction option, a team instruction option or a
/// tactical tweak, by the game's own id, with its name, description, pros and cons in the game's language.
/// </summary>
internal sealed record Meaning(string Kind, string Group, string Id, string GroupName, string Name, string Full,
	string Description, string Pros, string Cons);

/// <summary>
/// The game's choices (the plugin's /meanings), read once per game language and kept: in memory for the
/// session, and in ~/.config/fm-cli/meanings/&lt;language&gt;.json for the readers that run without the game
/// (the router's measurements). The game is asked again in a new session, so a new game version's words
/// replace the kept ones.
/// </summary>
internal static class Meanings
{
	public const string Player = "player", Team = "team", Tweak = "tweak";

	/// <summary>The choices in the game's language as last read; empty before.</summary>
	public static IReadOnlyList<Meaning> Current { get; private set; } = [];

	private static readonly Dictionary<string, List<Meaning>> read = new(StringComparer.OrdinalIgnoreCase);

	public static string Folder =>
		Environment.GetEnvironmentVariable("FM_MEANINGS") is { Length: > 0 } other ? other
		: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "fm-cli", "meanings");

	/// <summary>
	/// Makes <see cref="Current"/> the game's choices in its language now: asked of the game only the first time
	/// in a language (every answer says the game's language, so a language changed in the game is asked again).
	/// </summary>
	public static async Task Load(Bridge fm)
	{
		if (GameLanguage is { Length: > 0 } known && read.TryGetValue(known, out var kept))
		{
			// the language as the last answer gave it: one of the game's changed since is read again
			Current = kept;
			return;
		}
		JsonElement answer;
		try { answer = await fm.GetJson("meanings"); }
		catch (Exception e) when (e is FmUnavailable or FmBusy or HttpRequestException) { return; }
		var all = Parse(answer);
		// read in the language the answer came in, which the bridge has noted by now
		if (all.Count == 0 || GameLanguage is not { Length: > 0 } language) return;
		read[language] = all;
		Current = all;
		try
		{
			Directory.CreateDirectory(Folder);
			File.WriteAllText(Path.Combine(Folder, language + ".json"), JsonSerializer.Serialize(all));
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
	}

	/// <summary>The choices kept for a language, read without the game; empty when none were kept.</summary>
	public static List<Meaning> Kept(string language)
	{
		try { return JsonSerializer.Deserialize<List<Meaning>>(File.ReadAllText(Path.Combine(Folder, language + ".json"))) ?? []; }
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return []; }
	}

	internal static List<Meaning> Parse(JsonElement answer)
	{
		if (answer.ValueKind != JsonValueKind.Array) return [];
		var all = new List<Meaning>();
		foreach (var r in answer.EnumerateArray())
		{
			string F(string name) => r.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
			if (F("Kind") is not { Length: > 0 } kind || F("Id") is not { Length: > 0 } id) continue;
			all.Add(new Meaning(kind, F("Group"), id, F("GroupName"), F("Name"), F("Full"), F("Description"), F("Pros"), F("Cons")));
		}
		return all;
	}
}
