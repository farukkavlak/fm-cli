namespace FmCli.Nl;

/// <summary>
/// The instruction options a sentence may ask where the phrase lists know none (T233): read among the game's own choices
/// (/meanings), by how near the sentence comes to their words in the game's language, to example sentences
/// (instruction-answers.tsv) and to the user's own picks (Learned.Values). A save player named: only player instructions;
/// none: only the team's. Only options the command's catalogue holds are offered. Always asked between the nearest few:
/// an instruction changes the tactic.
/// </summary>
internal static class InstructionKinds
{
	/// <summary>The model's embedder and cache folder; null before the model is loaded, and then nothing is read.</summary>
	public static Embedder? Embedder;
	public static string CacheDir = "";

	/// <summary>How many are asked between.</summary>
	public const int Shown = 3;

	private static Neighbours? near;
	private static string? builtFor;

	/// <summary>
	/// Every option offered, the nearest first (ids of /meanings): the first <see cref="Shown"/> are asked between, the rest
	/// offered after them; none when nothing can be read.
	/// </summary>
	public static (List<string> Near, string? Player, string Text) Read(Ctx c, bool player)
	{
		var (text, man) = TweakKinds.WithoutPlayer(c);
		if (Index() is not { } index) return ([], man, text);
		var kind = player ? Meanings.Player : Meanings.Team;
		var offered = Meanings.Current.Where(m => m.Kind == kind && !Meanings.IsDefault(m)
			&& Program.InstructionWords(player, m.GroupNo, m.No) != null).Select(m => m.Id).ToHashSet();
		if (offered.Count == 0) return ([], man, text);
		var q = index.Embed([text])[0];
		var ranked = index.Nearest(q, int.MaxValue, offered.Contains).GroupBy(n => n.Call).Select(g => g.Key).ToList();
		return (ranked, man, text);
	}

	/// <summary>
	/// The examples' index for the game's language now, built again when the language, the game's choices or the user's
	/// picks change.
	/// </summary>
	private static Neighbours? Index()
	{
		if (Embedder is null || Meanings.Current.Count == 0) return null;
		var store = Learned.Load();
		var picked = Learned.Values(store, "fm_tactic_pi", "value").Concat(Learned.Values(store, "fm_tactic_instructions", "value")).ToList();
		var stamp = $"{GameLanguage}|{Meanings.Current.Count}|{string.Join('\n', picked.Select(p => p.Text + "\t" + p.Kind))}";
		if (stamp == builtFor && near != null) return near;
		var examples = new List<(string Text, string Call)>();
		foreach (var m in Meanings.Current.Where(m => m.Kind is Meanings.Player or Meanings.Team && !Meanings.IsDefault(m)))
		{
			// the game's own words for it, in its language: the option, and the option with its instruction
			examples.Add((m.Name, m.Id));
			if (m.GroupName.Length > 0) examples.Add(($"{m.GroupName} {m.Name}", m.Id));
			if (m.Full.Length > 0 && m.Full != m.Name) examples.Add((m.Full, m.Id));
		}
		examples.AddRange(Shipped());
		near = new Neighbours(Embedder, examples, CacheDir);
		near.Learn(picked, CacheDir, "values-instructions");
		builtFor = stamp;
		return near;
	}

	/// <summary>The shipped example sentences: an id of /meanings, a tab, a sentence.</summary>
	private static IEnumerable<(string Text, string Call)> Shipped()
	{
		using var stream = typeof(InstructionKinds).Assembly.GetManifestResourceStream("instruction-answers.tsv");
		if (stream == null) yield break;
		using var reader = new StreamReader(stream);
		while (reader.ReadLine() is { } line)
			if (line.Length > 0 && !line.StartsWith('#') && line.Split('\t') is [var id, var text])
				yield return (text, id);
	}
}
