using System.Text.Json;

namespace FmCli.Nl;

/// <summary>
/// One of the game's choices a sentence can mean: a player instruction option, a team instruction option or a
/// tactical tweak, by the game's own id, with its name, description, pros and cons in the game's language.
/// </summary>
/// <param name="GroupNo">the instruction's number in the tactic's data (-1 for a tweak)</param>
/// <param name="No">the option's number in the tactic's data</param>
/// <param name="Attributes">an individual training focus's attributes it trains, as shown and as the game holds them</param>
/// <remarks>An individual training focus (kind focus): Id its number in the game's data, the same in every language; Name
/// as shown, Full as the plugin reads it (in English words, but not the same in every game language), which the training
/// command takes.</remarks>
internal sealed record Meaning(string Kind, string Group, string Id, string GroupName, string Name, string Full,
	string Description, string Pros, string Cons, long GroupNo = -1, long No = -1, string Attributes = "");

/// <summary>
/// The game's choices (the plugin's /meanings), read once per game language and kept: in memory for the
/// session, and in ~/.config/fm-cli/meanings/&lt;language&gt;.json for the readers that run without the game
/// (the router's measurements). The game is asked again in a new session, so a new game version's words
/// replace the kept ones.
/// </summary>
internal static class Meanings
{
	public const string Player = "player", Team = "team", Tweak = "tweak", Focus = "focus", Position = "position", Trait = "trait", Attribute = "attribute", Session = "session";

	/// <summary>A group's default ("Standard", "Balanced"), which a sentence asks for as less of another.</summary>
	public static bool IsDefault(Meaning m) => m.Id.EndsWith("None", StringComparison.Ordinal) || m.Id == "PI_NONE" || m.Id.Contains("Standard", StringComparison.Ordinal);

	/// <summary>The choice of this kind by its id in the game's language now; null when there is none.</summary>
	public static Meaning? Of(string kind, string id) => Current.FirstOrDefault(m => m.Kind == kind && m.Id == id);

	/// <summary>The choices in the game's language as last read; empty before.</summary>
	public static IReadOnlyList<Meaning> Current { get; private set; } = [];

	private static readonly Dictionary<string, List<Meaning>> read = new(StringComparer.OrdinalIgnoreCase);

	public static string Folder =>
		Environment.GetEnvironmentVariable("FM_MEANINGS") is { Length: > 0 } other ? other
		: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "fm-cli", "meanings");

	/// <summary>
	/// Makes <see cref="Current"/> the game's choices in its language now: asked of the game only the first time
	/// in a language (every answer says the game's language, so a language changed in the game is asked again).
	/// <paramref name="more"/> reads the choices the plugin's /meanings does not hold (the training focuses).
	/// </summary>
	public static async Task Load(Bridge fm, Func<Task<List<Meaning>>>? more = null)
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
		if (more != null) all.AddRange(await more());
		// the kinds read elsewhere (training positions, traits, attributes: where their page is open) stay as kept
		var have = all.Select(m => m.Kind).ToHashSet();
		all.AddRange(Kept(language).Where(m => !have.Contains(m.Kind)));
		read[language] = all;
		Current = all;
		try
		{
			Directory.CreateDirectory(Folder);
			File.WriteAllText(Path.Combine(Folder, language + ".json"), JsonSerializer.Serialize(all));
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
	}

	/// <summary>
	/// The choices of one kind replaced by those just read from the game (the training positions, read only where their
	/// page is open), in the game's language now, and kept for the next session.
	/// </summary>
	public static void Put(string kind, List<Meaning> fresh)
	{
		if (GameLanguage is not { Length: > 0 } language || fresh.Count == 0) return;
		var loaded = read.TryGetValue(language, out var kept);
		var all = (loaded ? kept! : Kept(language)).Where(m => m.Kind != kind).Concat(fresh).ToList();
		// the session's choices only when the game's were read already: else Load reads them, these kept beside
		if (loaded)
		{
			read[language] = all;
			Current = all;
		}
		try
		{
			Directory.CreateDirectory(Folder);
			File.WriteAllText(Path.Combine(Folder, language + ".json"), JsonSerializer.Serialize(all));
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
	}

	/// <summary>
	/// The choices of one kind just read from the game added to those kept (each player's trait list is part of the
	/// game's): one read again by its id takes the new words.
	/// </summary>
	public static void Add(string kind, List<Meaning> fresh)
	{
		if (GameLanguage is not { Length: > 0 } language) return;
		var kept = (read.TryGetValue(language, out var now) ? now : Kept(language)).Where(m => m.Kind == kind).ToList();
		// a group read once stays when the same choice is read again where it has none (a trait he has, to drop)
		fresh = [.. fresh.Select(f => f.GroupName.Length == 0 && kept.FirstOrDefault(m => m.Id == f.Id) is { GroupName.Length: > 0 } old ? f with { GroupName = old.GroupName } : f)];
		Put(kind, [.. kept.Where(m => fresh.All(f => f.Id != m.Id)), .. fresh]);
	}

	/// <summary>Reads with these choices (the router's measurements, which run without the game).</summary>
	public static void Use(List<Meaning> all) => Current = all;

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
			long N(string name) => r.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : -1;
			if (F("Kind") is not { Length: > 0 } kind || F("Id") is not { Length: > 0 } id) continue;
			all.Add(new Meaning(kind, F("Group"), id, F("GroupName"), F("Name"), F("Full"), F("Description"), F("Pros"), F("Cons"), N("GroupNo"), N("No"), F("Attributes")));
		}
		return all;
	}
}
