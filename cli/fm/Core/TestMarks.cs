namespace FmCli;

/// <summary>
/// What the tool asks and runs, for the test tool (tools/fm-round.py): with FM_MARKS naming a file, each time the
/// tool starts to read what is typed ("read line", "read menu", …) and each command it runs ("run squad") is a line
/// there. A test then knows when to type and what its sentence ran, in any language. Nothing without it.
/// </summary>
internal static class TestMarks
{
	private static readonly string? file = Environment.GetEnvironmentVariable("FM_MARKS") is { Length: > 0 } f ? f : null;

	public static void Reads(string kind) => Write($"read {kind}");

	public static void Runs(string[] words) => Write($"run {string.Join(' ', words)}");

	/// <summary>A line typed in answer to a question of that kind.</summary>
	public static string? ReadLine(string kind)
	{
		Reads(kind);
		return Console.ReadLine();
	}

	private static void Write(string line)
	{
		if (file != null) File.AppendAllText(file, line.ReplaceLineEndings(" ") + "\n");
	}
}
