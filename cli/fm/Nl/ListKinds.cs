namespace FmCli.Nl;

/// <summary>
/// Whether a sentence about the squad list or the squad numbers (fm_register, fm_numbers) asks it sent, left to the
/// assistant, both or neither: the kind of its nearest example (list-answers.tsv), "neither" favoured a little. It reads
/// what the word list does not know ("send the list", "yolla") and holds back what the list reads as sending ("gönderildi
/// mi"). A send is asked about first in any case. Fresh sentences (tests/nl/fresh, 41): list alone 16 right, both 29;
/// left to the assistant and sent or not (16): 3 before its examples, 8 after.
/// </summary>
internal static class ListKinds
{
	/// <summary>The one of the loaded model; null without a model, and then nothing is read.</summary>
	public static ArgKinds? Current;

	/// <summary>How much "neither" is favoured: fewer sentences read as asking what they do not.</summary>
	private const float Favour = 0.02f;

	/// <summary>Sets send and auto as asked; true when either was, or when sending was said not to be done.
	/// <paramref name="sendsItself"/>: auto sends them too.</summary>
	public static bool Read(Ctx c, bool sendsItself = false)
	{
		// Players named to put on or take off: that is asked, not the list's sending.
		if (c.Args.ContainsKey("add") || c.Args.ContainsKey("remove")) return false;
		var denied = Denied(c);
		if (Current is not { } kinds) return denied;
		var kind = kinds.Rank(c.T.Raw).MaxBy(r => r.Near + (r.Kind == "-" ? Favour : 0)).Kind;
		// The nearest example does not hear a "not": "kadro listesini gönderme daha" sits by "kadro listesini gönder".
		if (kind.Contains("auto") && !(denied && sendsItself)) c.Set("auto", true);
		if (kind.Contains("send") && !denied && !(sendsItself && kind.Contains("auto"))) c.Set("send", true);
		return kind != "-" || denied;
	}

	private static readonly string[] SendStems = ["gonder", "yolla", "bildir", "ilet", "onayla"];

	// The verb's negative and what follows it: "gönderme", "göndermeyin", "göndermeyelim", "göndermesin", "göndermeden".
	// Not "göndermeyi" ("göndermeyi unutma" asks it sent). A noun "gönderme" ("gönderme zamanı") is read as not sending too:
	// the list is only shown then, never sent unasked.
	private static readonly string[] Negatives = ["me", "ma", "meyin", "mayin", "meyiniz", "mayiniz", "meyelim", "mayalim", "mesin", "masin", "meden", "madan"];

	/// <summary>Sending said not to be done: a sending verb in the negative ("listeyi gönderme", "teslim etme"), or an English
	/// "don't", "not yet", "hold off" ("don't forget to send it" asks it sent).</summary>
	public static bool Denied(Ctx c)
	{
		if (c.W.Any(w => SendStems.Any(s => w.StartsWith(s, StringComparison.Ordinal) && Negatives.Contains(w[s.Length..])))) return true;
		if (c.Has("teslim etme$", "teslim etmeyin$", "teslim etmeyelim$", "teslim etmeden$")) return true;
		if (c.Has("dont forget", "do not forget", "forget not")) return false;
		return c.Has("dont", "do not", "not yet", "hold off", "never", "without sending", "no need to");
	}
}
