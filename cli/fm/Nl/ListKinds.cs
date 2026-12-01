using System.Text.Json.Nodes;

namespace FmCli.Nl;

/// <summary>
/// Whether a sentence about the squad list or the squad numbers (fm_register, fm_numbers) asks it sent, left to the
/// assistant, both or neither: the kind of its nearest example (list-answers.tsv), "neither" favoured a little. It reads
/// what the word list does not know ("send the list", "yolla") and holds back what the list reads as sending ("gönderildi
/// mi"). A send is asked about first in any case. Fresh sentences (tests/nl/fresh, 41): list alone 16 right, both 29.
/// </summary>
internal sealed class ListKinds(Embedder embedder, string cacheDir)
{
	/// <summary>The one of the loaded model; null without a model, and then nothing is read.</summary>
	public static ListKinds? Current;

	/// <summary>How much "neither" is favoured: fewer sentences read as asking what they do not.</summary>
	private const float Favour = 0.02f;

	private readonly Neighbours _kinds = new(embedder, Examples(), cacheDir);

	private static List<(string Text, string Call)> Examples()
	{
		using var stream = typeof(ListKinds).Assembly.GetManifestResourceStream("list-answers.tsv")!;
		using var reader = new StreamReader(stream);
		var rows = new List<(string, string)>();
		while (reader.ReadLine() is { } line)
			if (line.Length > 0 && !line.StartsWith('#') && line.Split('\t') is [var kind, var text])
				rows.Add((text, kind));
		return rows;
	}

	/// <summary>Sets send and auto as asked; true when either was. <paramref name="sendsItself"/>: auto sends them too.</summary>
	public static bool Read(Ctx c, bool sendsItself = false)
	{
		// Players named to put on or take off: that is asked, not the list's sending.
		if (Current is not { } kinds || c.Args.ContainsKey("add") || c.Args.ContainsKey("remove")) return false;
		var q = kinds._kinds.Embed([c.T.Raw])[0];
		var kind = kinds._kinds.Nearest(q, 200).GroupBy(n => n.Call)
			.Select(g => (g.Key, Near: g.Max(n => n.Sim) + (g.Key == "-" ? Favour : 0))).MaxBy(g => g.Near).Key;
		if (kind.Contains("auto")) c.Set("auto", true);
		if (kind.Contains("send") && !(sendsItself && kind.Contains("auto"))) c.Set("send", true);
		return kind != "-";
	}
}
