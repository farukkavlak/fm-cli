namespace FmCli.Nl;

/// <summary>What a sentence says of one argument, by how near it comes to example sentences (a kind, a tab, a sentence a line).</summary>
internal sealed class ArgKinds(Embedder embedder, string resource, string cacheDir)
{
	private readonly Neighbours _kinds = new(embedder, Examples(resource), cacheDir);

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

	/// <summary>The kinds kept, the nearest first, each by its nearest example.</summary>
	public List<(string Kind, float Near)> Rank(string sentence, Func<string, bool>? keep = null)
	{
		var q = _kinds.Embed([sentence])[0];
		return [.. _kinds.Nearest(q, int.MaxValue, keep).GroupBy(n => n.Call).Select(g => (g.Key, g.Max(n => n.Sim))).OrderByDescending(g => g.Item2)];
	}
}
