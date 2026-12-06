namespace FmCli.Nl;

/// <summary>What a sentence says of one argument, by how near it comes to example sentences (a kind, a tab, a sentence a line).</summary>
/// <param name="shape">what is read of a sentence, the examples' and the one asked alike ("40 bine" → "5 bine")</param>
internal sealed class ArgKinds(Embedder embedder, string resource, string cacheDir, Func<string, string>? shape = null)
{
	private readonly Func<string, string> _shape = shape ?? (s => s);
	private readonly Neighbours _kinds = new(embedder, [.. Examples(resource).Select(e => ((shape ?? (s => s))(e.Text), e.Call))], cacheDir);

	/// <summary>The example sentences of one kind, as the resource gives them.</summary>
	public List<string> Of(string kind) => [.. Examples(resource).Where(e => e.Call == kind).Select(e => _shape(e.Text))];

	private static List<(string Text, string Call)> Examples(string resource)
	{
		using var stream = typeof(ArgKinds).Assembly.GetManifestResourceStream(resource)!;
		using var reader = new StreamReader(stream);
		var rows = new List<(string, string)>();
		while (reader.ReadLine() is { } line)
			if (line.Length > 0 && !line.StartsWith('#') && line.Split('\t') is [var kind, var text])
				rows.Add((text, kind));
		return rows;
	}

	/// <summary>
	/// The values the user picked for sentences (Learned.Values), read beside the shipped examples: the same sentence again
	/// finds its own pick first. Each call replaces the ones given before.
	/// </summary>
	public void Learn(List<(string Text, string Kind)> picked) =>
		_kinds.Learn([.. picked.Select(p => (_shape(p.Text), p.Kind))], cacheDir, "values-" + Path.GetFileNameWithoutExtension(resource));

	/// <summary>The kinds kept, the nearest first, each by its nearest example.</summary>
	public List<(string Kind, float Near)> Rank(string sentence, Func<string, bool>? keep = null)
	{
		var q = _kinds.Embed([_shape(sentence)])[0];
		return [.. _kinds.Nearest(q, int.MaxValue, keep).GroupBy(n => n.Call).Select(g => (g.Key, g.Max(n => n.Sim))).OrderByDescending(g => g.Item2)];
	}
}
