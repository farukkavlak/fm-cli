using FmCli.Nl;

namespace FmCli;

internal static partial class Program
{
	/// <summary>
	/// `learned`: what the router learned from the user's choices, numbered; `learned delete N`
	/// (or `all`) forgets it. Nothing in the game is touched.
	/// </summary>
	private static int LearnedCommand(string[] args)
	{
		var said = Words(args).ToList();
		if (said.Count > 0 && Nl.Text.Fold(said[0]) is "nick" or "lakap") return NickCommand(said.Skip(1).ToList());
		var store = Learned.Load();
		var rows = new List<(string Shown, Action Forget)>();
		foreach (var s in store.Sentences)
			rows.Add(($"\"{s.Typed}\" → {s.Shown}", () => store.Sentences.Remove(s)));
		if (store.Pending is { } p)
			rows.Add(($"\"{p.Sentence.Typed}\" → {p.Sentence.Shown}  {Dim(L("(kept at the next command, unless it puts this right)"))}", () => store.Pending = null));
		foreach (var n in store.Names)
			rows.Add(($"\"{n.Typed}\" → {n.Full}", () => store.Names.Remove(n)));
		foreach (var v in store.Values)
			rows.Add(($"\"{v.Typed}\" → {v.Shown}", () => store.Values.Remove(v)));

		var words = Words(args).ToList();
		if (words.Count > 0 && Nl.Text.Fold(words[0]) is "delete" or "sil" or "unut" or "forget")
		{
			if (words.Count < 2)
			{
				Console.Error.WriteLine(L("Which one: learned delete <number> (or all)"));
				return 64;
			}
			if (Nl.Text.Fold(words[1]) is "all" or "hepsi" or "tumu")
			{
				Learned.Save(new Learned.Store());
				Console.WriteLine(L($"Forgot all {rows.Count}."));
				return 0;
			}
			if (!int.TryParse(words[1], out var n) || n < 1 || n > rows.Count)
			{
				Console.Error.WriteLine(L($"No such number: {words[1]} (1-{rows.Count})"));
				return 64;
			}
			var gone = rows[n - 1];
			gone.Forget();
			Learned.Save(store);
			Console.WriteLine(L($"Forgot: {gone.Shown}"));
			return 0;
		}

		if (rows.Count == 0)
		{
			Console.WriteLine(L("Nothing learned yet: a command or a value picked from the list offered for a sentence is learned."));
			return 0;
		}
		Console.WriteLine(L("Learned from your choices:"));
		for (var i = 0; i < rows.Count; i++) Console.WriteLine($"  {i + 1,2}. {rows[i].Shown}");
		Console.WriteLine(Dim(L("Forget one: learned delete <number> · all: learned delete all")));
		return 0;
	}

	/// <summary>
	/// `learned nick <name> <club>`: a name of the user's own for a club of the save ("cimbom" for Galatasaray), kept by the
	/// club's id; a sentence that says it then means that club. The club is one of those the session knows (ours, the
	/// fixtures', the offers').
	/// </summary>
	private static int NickCommand(List<string> words)
	{
		if (words.Count < 2)
		{
			Console.Error.WriteLine(L("Usage: learned nick <name> <club>  (e.g. learned nick cimbom Galatasaray)"));
			return 64;
		}
		var nick = Nl.Text.Fold(words[0]);
		var known = SaveNames().GetAwaiter().GetResult();
		var clubs = NameFit.Who([.. new Nl.Text(string.Join(' ', words.Skip(1))).Words], known, SaveName.Club);
		if (clubs.DistinctBy(c => c.Id).ToList() is not [var club])
		{
			Console.Error.WriteLine(clubs.Count == 0
				? L($"No club of the save fits '{string.Join(' ', words.Skip(1))}' (the game has to be open; the clubs known are ours, the fixtures' and the offers').")
				: L($"More than one club fits: {string.Join(", ", clubs.Select(c => c.Name).Distinct())}."));
			return 1;
		}
		Learned.Picked(nick, SaveName.Club, club.Id, club.Name);
		Console.WriteLine(L($"\"{nick}\" → {club.Name}"));
		return 0;
	}
}
