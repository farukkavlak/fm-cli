namespace FmCli.Nl;

/// <summary>
/// The tweak a sentence asks where the word list knows none ("koşar biraz ağırdan alsın"), by its nearest examples
/// (tweak-answers.tsv): a player named, only the players' own tweaks; none named, only the team's. Clearly the nearest,
/// it is taken; else the nearest few are asked between. Fresh sentences (tests/nl/fresh, 54): the list alone 5 right;
/// with this 22 taken, none wrong, 32 asked, the one meant among the three shown for 51.
/// </summary>
internal static class TweakKinds
{
	/// <summary>The one of the loaded model; null without a model, and then nothing is read.</summary>
	public static ArgKinds? Current;

	private static readonly HashSet<string> Own = ["KeepItSimple", "MakeSomethingHappen", "ExpressYourself", "StickToThePlan", "EngageYourOpponent", "EaseOff"];

	/// <summary>How far ahead of the next the nearest must be to be taken: set leaving one example out at a time (37 right, 3 wrong, 70 asked of 110).</summary>
	private const float Gap = 0.1f;

	/// <summary>How many are asked between.</summary>
	private const int Shown = 3;

	/// <summary>The tweak, or the ones near alike; neither when none is asked ("hangi ince ayarlar var").</summary>
	public static (string? Tweak, List<string> Near, string? Player) Read(Ctx c)
	{
		if (Current is not { } kinds) return (null, [], null);
		// a player of the save: any other word taken for a name ("ritmini") is one of the sentence
		var named = c.Names().Where(n => n.Name.Split(' ').Any(w => Ctx.FullNames.Any(f => f.Any(x => x.Length >= 4 && NameFit.Fit(w, x) >= NameFit.Ended)))).ToList();
		var player = named.Count > 0 ? named[0].Name : null;
		// as written, without the player's name: the folded words are read otherwise by the model
		var left = c.T.Raw.Split(' ', StringSplitOptions.RemoveEmptyEntries)
			.Where(t => !new Text(t).Words.Any(w => named.Any(n => c.W.Skip(n.At).Take(n.Len).Contains(w))));
		var ranked = kinds.Rank(string.Join(' ', left), k => k == "-" || Own.Contains(k) == named.Count > 0);
		if (ranked.Count < 2 || ranked[0].Kind == "-") return (null, [], player);
		return ranked[0].Near - ranked[1].Near >= Gap ? (ranked[0].Kind, [], player)
			: (null, [.. ranked.Where(r => r.Kind != "-").Take(Shown).Select(r => r.Kind)], player);
	}
}
