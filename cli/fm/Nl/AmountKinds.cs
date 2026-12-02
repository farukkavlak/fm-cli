namespace FmCli.Nl;

/// <summary>
/// What a sentence with an amount at a deal's card does with it, by its nearest examples (amount-answers.tsv): the term
/// becomes the amount ("to"), or the amount is added ("up") or taken off ("down"). Never taken alone: all three are
/// shown with what the term would become, the nearest first. Fresh sentences (tests/nl/fresh/2026-12-02-amount.tsv, 45):
/// the nearest first is the one meant for 34; a clear lead could not be found (at best 22 taken, 2 of them wrong); leaving out the words of the terms' names: 32.
/// </summary>
internal static class AmountKinds
{
	/// <summary>The one of the loaded model; null without a model, and then the ways come in their own order.</summary>
	public static ArgKinds? Current;

	public static readonly string[] All = ["to", "up", "down"];

	/// <summary>Every figure the same ("40 bine" → "5 bine", "2.5M" → "5M"): the way is in the words round it, not in the figure.</summary>
	public static string Masked(string sentence) =>
		System.Text.RegularExpressions.Regex.Replace(sentence, @"\d[\d.,]*", "5");

	/// <summary>The three ways, the nearest first.</summary>
	public static List<string> Ways(string sentence)
	{
		if (Current is not { } kinds) return [.. All];
		var ranked = kinds.Rank(sentence).Select(r => r.Kind).Where(All.Contains).ToList();
		return [.. ranked, .. All.Except(ranked)];
	}
}
