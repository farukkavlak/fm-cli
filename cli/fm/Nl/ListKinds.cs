namespace FmCli.Nl;

/// <summary>
/// Whether a sentence about the squad list or the squad numbers (fm_register, fm_numbers) asks it sent, left to the
/// assistant, both or neither: the kind of its nearest example (list-answers.tsv), "neither" favoured a little. It reads
/// what the word list does not know ("send the list", "yolla") and holds back what the list reads as sending ("gönderildi
/// mi"). A send is asked about first in any case. Fresh sentences (tests/nl/fresh, 41): list alone 16 right, both 29.
/// </summary>
internal static class ListKinds
{
	/// <summary>The one of the loaded model; null without a model, and then nothing is read.</summary>
	public static ArgKinds? Current;

	/// <summary>How much "neither" is favoured: fewer sentences read as asking what they do not.</summary>
	private const float Favour = 0.02f;

	/// <summary>Sets send and auto as asked; true when either was. <paramref name="sendsItself"/>: auto sends them too.</summary>
	public static bool Read(Ctx c, bool sendsItself = false)
	{
		// Players named to put on or take off: that is asked, not the list's sending.
		if (Current is not { } kinds || c.Args.ContainsKey("add") || c.Args.ContainsKey("remove")) return false;
		var kind = kinds.Rank(c.T.Raw).MaxBy(r => r.Near + (r.Kind == "-" ? Favour : 0)).Kind;
		if (kind.Contains("auto")) c.Set("auto", true);
		if (kind.Contains("send") && !(sendsItself && kind.Contains("auto"))) c.Set("send", true);
		return kind != "-";
	}
}
