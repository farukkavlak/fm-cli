using System.Text.Json;
using System.Text.Json.Nodes;
using FmCli.Nl;

namespace FmCli;

/// <summary>
/// Another club's page asked in a sentence ("galatasarayın sayfasını aç", "show arsenal's squad"): the router may take it
/// for a player (`player galatasaray`), a page of ours (`open galatasarayin`) or our own club (`club`, `squad`). When what
/// is named is a club of the save that is not ours (by its id), or the game's search finds a club, nation or competition by
/// those words and no player, the call becomes `read --of` that record, with a page `read` itself reads from the sentence.
/// </summary>
internal static partial class Program
{
	/// <summary>Tools that only show something of ours, and the argument that may hold another club's name.</summary>
	private static readonly Dictionary<string, string?> OfOursTools = new()
	{
		["fm_player"] = "name", ["fm_open"] = "page", ["fm_club"] = null, ["fm_squad"] = null, ["fm_fixtures"] = null,
		["fm_pages"] = null, ["fm_read"] = null,
	};

	/// <summary>The call, or `read --of` the record it names when that is another club, a nation or a competition.</summary>
	private static async Task<Router.Call> OfAnother(Router.Call call, string sentence, List<SaveName> known)
	{
		if (!OfOursTools.TryGetValue(call.Tool, out var arg) || call.Args["of"] is JsonValue) return call;
		var ours = await OurClubId();
		string? record = null;
		if (arg != null && call.Args[arg] is JsonValue v && v.TryGetValue<string>(out var typed) && new Nl.Text(typed).Words is { Length: > 0 } words)
		{
			// one of the save's players by these words is who was meant
			if (NameFit.Who(words, known, SaveName.Player).Count > 0) return call;
			record = ClubNamed(words, known, ours);
			// a name the save does not hold: the game's search, when it finds no player by it
			if (record == null && ClubWorded(words)) record = await RecordFound(words);
		}
		else
		{
			// words side by side, the longest first, naming one club of the save that is not ours and none of our players
			var all = new Nl.Text(sentence).Words;
			for (var n = Math.Min(3, all.Length); n >= 1 && record == null; n--)
				for (var at = 0; at + n <= all.Length && record == null; at++)
					if (all[at..(at + n)] is var run && !known.Any(k => k.Kind == SaveName.Player && Strong(run, k.Name)))
						record = ClubNamed(run, known, ours);
		}
		if (record == null) return call;
		var read = Router.FillFor("fm_read", sentence);
		var args = new JsonObject { ["of"] = record };
		if (read.Args["page"] is JsonValue page) args["page"] = page.DeepClone();
		return new Router.Call("fm_read", args, [], call.Score);
	}

	/// <summary>The one club of the save, not ours, whose name holds every typed word (a Turkish ending after one allowed).</summary>
	private static string? ClubNamed(IReadOnlyList<string> words, List<SaveName> known, string? ours)
	{
		if (!ClubWorded(words)) return null;
		var clubs = known.Where(k => k.Kind == SaveName.Club && Strong(words, k.Name)).DistinctBy(k => k.Id).ToList();
		// by its id: the game's search can hold two of one name (a reserve side "with no league")
		return clubs is [var one] && one.Id != ours ? $"{one.Name} #{one.Id}" : null;
	}

	/// <summary>Words that can be a name: not every one a common word or a command's own.</summary>
	private static bool ClubWorded(IReadOnlyList<string> words) =>
		words.Count is > 0 and <= 4 && words.Any(w => w.Length >= 4 && !Ctx.IsCommon(w) && !Router.KnowsWord(w));

	/// <summary>Every typed word is a word of the name, as typed or with an ending; a typo or a start is not enough.</summary>
	private static bool Strong(IReadOnlyList<string> words, string name)
	{
		var its = NameFit.Words(name);
		return words.All(w => its.Any(x => NameFit.Fit(w, x) >= NameFit.Ended));
	}

	/// <summary>The game's search for the words: a club, nation or competition with every word in its name, when no player has them.</summary>
	private static async Task<string?> RecordFound(IReadOnlyList<string> words)
	{
		try
		{
			// the game's search reads a name as it is written: the last word without its ending ("galatasarayın")
			var query = string.Join(' ', words.Take(words.Count - 1).Append(NameFit.Stem(words[^1])));
			var found = await SearchFor(query);
			bool Holds(JsonElement r, string kind) => Strong(words, Field(r, kind));
			if (found.Any(r => Field(r, "Kind") == "Player" && Holds(r, "Name"))) return null;
			var records = found.Where(r => RecordKinds.Contains(Field(r, "Kind")) && Holds(r, Field(r, "Kind"))).ToList();
			if (records.Count == 0) await CloseSearch();
			// several of one name (two clubs called so): `read --of` asks among them; of other names, by the words searched
			return records.Count == 0 ? null : records.Select(RecordName).Distinct().ToList() is [var one] ? one : query;
		}
		catch (Exception e) when (e is FmError or FmUnavailable or FmBusy) { return null; }
	}

	/// <summary>
	/// The game's search has a player or member of staff with every word in his name; asked only where a page may open
	/// (not over a match or its results). The search window is shut again: the command that follows looks for him itself.
	/// </summary>
	private static async Task<bool> PersonFound(IReadOnlyList<string> words)
	{
		try
		{
			if (!await Fm.InGame()) return false;
			var state = await Fm.GetJson("state");
			if (Field(state, "DuringMatch") == "True" || Field(state, "State") == "Results") return false;
			var query = string.Join(' ', words.Take(words.Count - 1).Append(NameFit.Stem(words[^1])));
			var found = await SearchFor(query);
			await CloseSearch();
			return found.Any(r => Field(r, "Kind") is "Player" or "Staff" && Strong(words, Field(r, "Name")));
		}
		catch (Exception e) when (e is FmError or FmUnavailable or FmBusy or HttpRequestException or JsonException or TaskCanceledException) { return false; }
	}

	private static async Task<string?> OurClubId()
	{
		try { return Field(await Fm.Pull("Human.Club", "UniqueId"), "UniqueId"); }
		catch (Exception e) when (e is FmError or FmUnavailable or FmBusy or HttpRequestException or JsonException or TaskCanceledException) { return null; }
	}
}
