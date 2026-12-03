namespace FmCli.Nl;

/// <summary>
/// The tweaks a sentence may ask where the word list knows none ("koşar biraz ağırdan alsın"), by its nearest examples
/// (tweak-answers.tsv): a player named, only the players' own tweaks; none named, only the team's. Always asked between
/// the nearest few, the nearest first: a tweak changes the match, and the nearest is not always the one meant
/// ("pres yapmayalım, geride bekleyelim" came nearest to more patience). Fresh sentences (tests/nl/fresh, 54): the one
/// meant among the three shown for 51.
/// </summary>
internal static class TweakKinds
{
	/// <summary>The one of the loaded model; null without a model, and then nothing is read.</summary>
	public static ArgKinds? Current;

	/// <summary>The tweaks a player is given on his own (the rest are the team's).</summary>
	internal static readonly HashSet<string> Own = ["KeepItSimple", "MakeSomethingHappen", "ExpressYourself", "StickToThePlan", "EngageYourOpponent", "EaseOff"];

	/// <summary>How many are asked between.</summary>
	internal const int Shown = 3;

	/// <summary>
	/// Every tweak of the kind (the player's own or the team's), the nearest first: the first <see cref="Shown"/> are asked
	/// between, the rest offered after them; none when none is asked ("hangi ince ayarlar var").
	/// </summary>
	public static (List<string> Near, string? Player, string Text) Read(Ctx c)
	{
		if (Current is not { } kinds) return ([], null, "");
		var (text, player) = WithoutPlayer(c);
		var ranked = kinds.Rank(text, k => k == "-" || Own.Contains(k) == (player != null));
		if (ranked.Count < 2 || ranked[0].Kind == "-") return ([], player, text);
		return ([.. ranked.Where(r => r.Kind != "-").Select(r => r.Kind)], player, text);
	}

	/// <summary>
	/// The sentence as written without the save player it names, and that player (null when none): a reader of values
	/// reads the rest, so the same words for another man read the same.
	/// </summary>
	internal static (string Text, string? Player) WithoutPlayer(Ctx c)
	{
		// a player of the save: any other word taken for a name ("ritmini") is one of the sentence
		var named = c.Names().Where(n => n.Name.Split(' ').Any(w => Ctx.FullNames.Any(f => f.Any(x => x.Length >= 4 && NameFit.Fit(w, x) >= NameFit.Ended)))).ToList();
		// as written, without the player's name: the folded words are read otherwise by the model
		var left = c.T.Raw.Split(' ', StringSplitOptions.RemoveEmptyEntries)
			.Where(t => !new Text(t).Words.Any(w => named.Any(n => c.W.Skip(n.At).Take(n.Len).Contains(w))));
		return (string.Join(' ', left), named.Count > 0 ? named[0].Name : null);
	}
}
