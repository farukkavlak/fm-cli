using System.Text.Json;
using System.Text.Json.Nodes;

namespace FmCli.Nl;

/// <summary>
/// Every sentence the user types and what came of it, one JSON line each in ~/.config/fm-cli/talk-log.jsonl (T236): when,
/// whether a match was on, the sentence, what the router read (its calls, the options it offered, how sure), what the user
/// picked, what ran and how it ended. Kept on this machine only, for looking back at where talking got stuck. FM_TALK_LOG
/// names another file ("off": none; the test tool gives each round its own). A line that cannot be written is left out:
/// the log never stops a sentence.
/// </summary>
internal static class TalkLog
{
	public static string? File =>
		Environment.GetEnvironmentVariable("FM_TALK_LOG") is { Length: > 0 } other ? other == "off" ? null : other
		: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "fm-cli", "talk-log.jsonl");

	/// <summary>The sentence being read now; null between sentences.</summary>
	private static JsonObject? current;

	public static void Begin(string sentence, bool tried)
	{
		current = new JsonObject
		{
			["at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
			["sentence"] = sentence,
			["tried_as_command"] = tried,
			["ran"] = new JsonArray(),
			["picked"] = new JsonArray(),
		};
	}

	/// <summary>What the router read of it.</summary>
	public static void Read(Router.Understood u)
	{
		if (current == null) return;
		current["calls"] = new JsonArray([.. u.Calls.Select(c => (JsonNode)$"{c.Tool} {c.Args.ToJsonString()}")]);
		current["options"] = new JsonArray([.. u.Options.Select(o => (JsonNode)$"{o.Call.Tool} {o.Weight:0.00}")]);
		current["near"] = new JsonArray([.. u.Calls.Concat(u.Options.Select(o => o.Call)).Take(1)
			.SelectMany(c => c.Near.Select(n => (JsonNode)$"{n.Key}: {string.Join(", ", n.Value)}"))]);
		if (u.FromCloud) current["cloud"] = true;
		if (u.Doubt != null) current["doubt"] = u.Doubt;
	}

	/// <summary>A choice the user made: a command from the list, a value among the few shown, a player between two.</summary>
	public static void Picked(string what) => (current?["picked"] as JsonArray)?.Add(what);

	/// <summary>How much of a command's answer is kept: enough to see what it said, not a whole squad list.</summary>
	private const int Kept = 3000;

	/// <summary>
	/// Runs a command for the sentence and keeps it, its exit code and the start of what it printed, which still goes to
	/// the screen as it is.
	/// </summary>
	public static async Task<int> Ran(string[] words, Func<string[], Task<int>> run)
	{
		if (current?["ran"] is not JsonArray ran) return await run(words);
		var screen = Console.Out;
		var copy = new Copy(screen);
		Console.SetOut(copy);
		var code = 1;
		try { return code = await run(words); }
		finally
		{
			if (Console.Out == copy) Console.SetOut(screen);
			ran.Add(new JsonObject { ["command"] = string.Join(' ', words), ["code"] = code, ["answer"] = copy.Text });
		}
	}

	/// <summary>Writes through to the screen and keeps the first <see cref="Kept"/> characters, without colour codes.</summary>
	private sealed class Copy(TextWriter inner) : TextWriter
	{
		private readonly System.Text.StringBuilder kept = new();

		public override System.Text.Encoding Encoding => inner.Encoding;

		public string Text => System.Text.RegularExpressions.Regex.Replace(kept.ToString(), @"\x1b\[[0-9;?]*[A-Za-z]", "");

		public override void Write(char value)
		{
			inner.Write(value);
			if (kept.Length < Kept) kept.Append(value);
		}

		public override void Write(string? value)
		{
			inner.Write(value);
			if (value != null && kept.Length < Kept) kept.Append(value.AsSpan(0, Math.Min(value.Length, Kept - kept.Length)));
		}

		public override void WriteLine(string? value)
		{
			Write(value);
			Write(Environment.NewLine);
		}

		public override void Flush() => inner.Flush();
	}

	public static void End(int code, bool inMatch)
	{
		if (current is not { } entry || File is not { } file) { current = null; return; }
		current = null;
		entry["in_match"] = inMatch;
		entry["code"] = code;
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(file)!);
			System.IO.File.AppendAllText(file, entry.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n");
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
	}
}
