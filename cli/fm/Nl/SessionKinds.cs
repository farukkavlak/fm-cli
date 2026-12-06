namespace FmCli.Nl;

/// <summary>
/// The training session a match-preparation sentence asks for (T217): read among the game's own sessions (Meanings, kind
/// session, kept when the week's editor was read), by how near the sentence comes to their names in the game's language.
/// The Match Preparation sessions are offered first: those of the category one of whose sessions the calendar showed with
/// the game's Match Preparation kind (SessionType 100–199, kept as No). Always asked between the nearest few.
/// </summary>
internal static class SessionKinds
{
	private static Neighbours? near;
	private static string? builtFor;

	/// <summary>Whether a sentence sets the preparation or looks at it (prep-answers.tsv); null without a model.</summary>
	public static ArgKinds? Asks;

	/// <summary>
	/// A sentence that sets the preparation (its nearest example says so): the session asked between the nearest few, the
	/// rest offered after them. Nothing when it only looks, or when no session is kept yet.
	/// </summary>
	public static void Ask(Ctx c)
	{
		if (Asks is not { } kinds || kinds.Rank(c.T.Raw).FirstOrDefault().Kind != "set") return;
		var ranked = Read(c);
		if (ranked.Count == 0) return;
		c.Ask("focus");
		c.Near["focus"] = [.. ranked.Take(InstructionKinds.Shown)];
		c.More["focus"] = [.. ranked.Skip(InstructionKinds.Shown)];
		c.NearFrom["focus"] = c.T.Raw;
	}

	/// <summary>The sessions offered, the nearest first (their ids), the Match Preparation ones before the rest; none when nothing is kept.</summary>
	public static List<string> Read(Ctx c)
	{
		var sessions = Meanings.Current.Where(m => m.Kind == Meanings.Session).ToList();
		if (sessions.Count == 0 || Index(sessions) is not { } index) return [];
		var prep = sessions.Where(m => m.No is >= 100 and < 200).Select(m => m.Group).ToHashSet();
		var q = index.Embed([c.T.Raw])[0];
		var ranked = index.Nearest(q, int.MaxValue, _ => true).GroupBy(n => n.Call).Select(g => g.Key).ToList();
		var groupOf = sessions.GroupBy(m => m.Id).ToDictionary(g => g.Key, g => g.First().Group);
		return [.. ranked.Where(id => prep.Contains(groupOf.GetValueOrDefault(id, ""))), .. ranked.Where(id => !prep.Contains(groupOf.GetValueOrDefault(id, "")))];
	}

	/// <summary>The sessions' names as an index, built again when the language or the sessions kept change.</summary>
	private static Neighbours? Index(List<Meaning> sessions)
	{
		if (InstructionKinds.Embedder is not { } embedder) return null;
		var stamp = $"{GameLanguage}|{string.Join('|', sessions.Select(s => s.Id + "=" + s.Name))}";
		if (stamp == builtFor && near != null) return near;
		// the name alone: the category's name beside it pulls every session of it toward a sentence that names the category
		near = new Neighbours(embedder, [.. sessions.Select(s => (s.Name, s.Id))], InstructionKinds.CacheDir);
		builtFor = stamp;
		return near;
	}
}
