namespace FmCli.Nl;

/// <summary>
/// The training session a match-preparation sentence asks for (T217): read among the game's own sessions (Meanings, kind
/// session, kept when the week's editor was read), by how near the sentence comes to their names and descriptions in the
/// game's language. The Match Preparation sessions are offered first: those of the category holding the game's Match
/// Preparation kind (SessionType 100–199, kept as No). Always asked between the nearest few.
/// </summary>
internal static class SessionKinds
{
	private static string? builtFor;

	/// <summary>Whether a sentence sets the preparation or looks at it (prep-answers.tsv); null without a model.</summary>
	public static ArgKinds? Asks;

	/// <summary>
	/// A sentence that sets the preparation (its nearest example says so): the session asked between the nearest few, the
	/// rest offered after them. Nothing when it only looks, or when no session is kept yet.
	/// </summary>
	public static void Ask(Ctx c)
	{
		if (!Sets(c.T.Raw)) return;
		var ranked = Read(c);
		if (ranked.Count == 0) return;
		c.Ask("focus");
		c.Near["focus"] = [.. ranked.Take(InstructionKinds.Shown)];
		c.More["focus"] = [.. ranked.Skip(InstructionKinds.Shown)];
		c.NearFrom["focus"] = c.T.Raw;
	}

	/// <summary>Whether a sentence sets the preparation (its nearest example says so), not only looks at it.</summary>
	public static bool Sets(string sentence) => Asks is { } kinds && kinds.Rank(sentence).FirstOrDefault().Kind == "set";

	/// <summary>The sessions offered, the nearest first (their ids), the Match Preparation ones before the rest; none when nothing is kept.</summary>
	public static List<string> Read(Ctx c)
	{
		var sessions = Meanings.Current.Where(m => m.Kind == Meanings.Session).GroupBy(m => m.Id).Select(g => g.First()).ToList();
		if (sessions.Count == 0 || Index(sessions) is not { } index) return [];
		var prep = sessions.Where(m => m.No is >= 100 and < 200).Select(m => m.Group).ToHashSet();
		var q = InstructionKinds.Embedder!.Embed([c.T.Raw])[0];
		// what every sentence that sets the preparation shares (the mean of its examples) taken away: with it, the same few
		// sessions came first for any sentence about the preparation (TR: 4 of 12 right in the first 3; without it 7)
		if (index.Asked is { } shared) q = Without(q, shared);
		var ranked = sessions.Select((s, i) => (s.Id, Score: Embedder.Dot(q, index.Names[i]) + (index.Told[i] is { } told ? Weight * Embedder.Dot(q, told) : 0)))
			.OrderByDescending(x => x.Score).Select(x => x.Id).ToList();
		var groupOf = sessions.ToDictionary(m => m.Id, m => m.Group);
		return [.. ranked.Where(id => prep.Contains(groupOf[id])), .. ranked.Where(id => !prep.Contains(groupOf[id]))];
	}

	/// <summary>How much a description counts beside the name (measured on two exams: 0.5 above 0, no gain at 1).</summary>
	private const float Weight = 0.5f;

	private sealed record Vectors(float[][] Names, float[]?[] Told, float[]? Asked);
	private static Vectors? vectors;

	/// <summary>
	/// The sessions' names, and the game's description of each (what it works on, in the game's words) with what every
	/// description shares taken away (their mean): the part they share ("before the next match") would pull every one
	/// toward any sentence about the preparation. Not the category's name, for the same reason. Built again when the
	/// language or the sessions kept change.
	/// </summary>
	private static Vectors? Index(List<Meaning> sessions)
	{
		if (InstructionKinds.Embedder is not { } embedder) return null;
		var stamp = $"{GameLanguage}|{string.Join('|', sessions.Select(s => s.Id + "=" + s.Name + "=" + s.Description))}";
		if (stamp == builtFor && vectors != null) return vectors;
		var names = embedder.Embed([.. sessions.Select(s => s.Name)]);
		var told = sessions.Where(s => s.Description.Length > 0).ToList();
		var said = told.Count > 1 ? embedder.Embed([.. told.Select(s => s.Description)]) : [];
		var mean = Mean(said);
		var asked = Asks?.Of("set") is { Count: > 0 } examples ? Mean(embedder.Embed(examples)) : null;
		vectors = new Vectors(names, [.. sessions.Select(s => told.IndexOf(s) is var at and >= 0 && mean != null ? Without(said[at], mean) : null)], asked);
		builtFor = stamp;
		return vectors;
	}

	private static float[]? Mean(float[][] all)
	{
		if (all.Length == 0) return null;
		var mean = new float[all[0].Length];
		foreach (var v in all) for (var i = 0; i < mean.Length; i++) mean[i] += v[i] / all.Length;
		return mean;
	}

	/// <summary>A vector with a shared part taken away, of length 1 again.</summary>
	private static float[] Without(float[] v, float[] shared)
	{
		var d = v.Select((x, i) => x - shared[i]).ToArray();
		var n = MathF.Sqrt(Embedder.Dot(d, d));
		return n > 0 ? [.. d.Select(x => x / n)] : d;
	}
}
