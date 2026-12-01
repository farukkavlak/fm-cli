using System.Text;
using Spectre.Console.Rendering;

namespace FmCli;

/// <summary>
/// The menu a question is answered on: the arrows and Enter, or typing - a row's number, the start of its
/// text, the user's own words for it. In the session a sentence that is none of the rows leaves the question
/// unanswered and is the next line. Nothing typed ever picks the row the arrows stand on.
/// </summary>
internal static partial class Ui
{
	private const string Off = "\u001b[0m";

	/// <summary>The amount said with the row last picked ("maaşı 20 bin yap"); taken once.</summary>
	private static long? amountPicked;

	internal static long? AmountPicked()
	{
		var amount = amountPicked;
		amountPicked = null;
		return amount;
	}

	/// <summary>The row picked, or null: left, or another line typed.</summary>
	private static int? Menu(string title, IReadOnlyList<string> choices, int current, string cancel, bool yesNo, IReadOnlyDictionary<int, string>? amounts = null)
	{
		amountPicked = null;
		var rows = choices.Select((c, i) => Plain(c) + (i == current ? L(" ← now") : "")).Append(L(cancel)).ToList();
		var head = Plain(title).Split('\n');
		var numbered = !yesNo;
		var at = current >= 0 && current < choices.Count ? current : 0;
		var typed = new StringBuilder();
		var said = "";
		var spaced = false;
		var drawn = 0;

		void Wipe()
		{
			if (drawn > 0) Console.Write($"\u001b[{drawn}A\r\u001b[0J");
			drawn = 0;
		}
		void Draw()
		{
			var (width, height) = Size();
			var page = Math.Clamp(Math.Min(rows.Count, height - head.Length - 4), 3, 20);
			var top = rows.Count <= page ? 0 : Math.Clamp(at - page / 2, 0, rows.Count - page);
			var text = new StringBuilder();
			var lines = 0;
			void Row(string row, string style = "")
			{
				text.Append(style).Append(Cut(row, width - 1)).Append(style.Length > 0 ? Off : "").Append('\n');
				lines++;
			}
			foreach (var line in head)
				foreach (var part in HintRows(line, width - 1)) Row(part);
			Row("");
			for (var i = top; i < Math.Min(rows.Count, top + page); i++)
			{
				var last = i == rows.Count - 1;
				var label = numbered && !last ? $"{(i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(choices.Count.ToString(System.Globalization.CultureInfo.InvariantCulture).Length)}. {rows[i]}" : rows[i];
				Row((i == at ? "> " : "  ") + label, i == at ? "\u001b[1;33m" : last ? "\u001b[2m" : "");
			}
			if (top + page < rows.Count) Row(L("(more below)"), "\u001b[2m");
			if (typed.Length > 0) Row($"› {typed}");
			else if (said.Length > 0) Row(said, "\u001b[2m");
			Wipe();
			Console.Write(text.ToString());
			drawn = lines;
		}

		Console.Write("\u001b[?25l");
		TestMarks.Reads(yesNo ? "yes" : "menu");
		try
		{
			while (true)
			{
				if (!Console.KeyAvailable) Draw();
				var key = Console.ReadKey(true);
				switch (key.Key)
				{
					case ConsoleKey.UpArrow: at = (at + rows.Count - 1) % rows.Count; continue;
					case ConsoleKey.DownArrow: at = (at + 1) % rows.Count; continue;
					case ConsoleKey.Home: at = 0; continue;
					case ConsoleKey.End: at = rows.Count - 1; continue;
					case ConsoleKey.PageUp: at = Math.Max(0, at - 10); continue;
					case ConsoleKey.PageDown: at = Math.Min(rows.Count - 1, at + 10); continue;
					case ConsoleKey.Backspace:
						if (typed.Length > 0) typed.Length--;
						continue;
					case ConsoleKey.Escape:
						if (typed.Length == 0) return null;
						typed.Clear();
						continue;
					case ConsoleKey.Enter:
						break;
					default:
						if (!char.IsControl(key.KeyChar) && (typed.Length > 0 || key.KeyChar != ' ')) typed.Append(key.KeyChar);
						said = "";
						spaced |= key.KeyChar == ' ' && typed.Length == 0;
						continue;
				}
				var line = typed.ToString().Trim();
				typed.Clear();
				// a space is something typed: only Enter alone takes the row
				var blank = spaced;
				spaced = false;
				if (line.Length == 0 && !blank) return at == rows.Count - 1 ? null : at;
				if (line.Length == 0)
				{
					TestMarks.Reads(yesNo ? "yes" : "menu");
					continue;
				}
				// what is said and asked about it stays on screen, under a line of its own
				Wipe();
				Console.Write("\u001b[?25h");
				foreach (var h in head) Console.WriteLine(h);
				Console.WriteLine($"› {line}");
				if (amounts is { Count: > 0 } && Program.AmountSaid(amounts, line) is { } set)
				{
					if (set.Row is { } to)
					{
						amountPicked = set.Amount;
						return to;
					}
				}
				else if (Program.MenuSaid(choices.Select(Plain).ToList(), L(cancel), line, yesNo) is { } answer)
				{
					if (!answer.Taken) return null;
					if (answer.Row is { } row) return row < choices.Count ? row : null;
				}
				said = yesNo ? L("Yes or no, or the arrows and Enter.") : L("That is none of these: its number, its words, or the arrows and Enter.");
				Console.Write("\u001b[?25l");
				TestMarks.Reads(yesNo ? "yes" : "menu");
			}
		}
		finally
		{
			Wipe();
			Console.Write("\u001b[?25h");
		}
	}

	private static string Plain(string text) => GameWords.Of(text) ?? "";

	private static (int Width, int Height) Size()
	{
		try { return (Console.WindowWidth >= 20 ? Console.WindowWidth : 80, Console.WindowHeight >= 8 ? Console.WindowHeight : 24); }
		catch (IOException) { return (80, 24); }
	}

	// Cut to what fits on one line, wide letters counted as the two columns they take.
	private static string Cut(string text, int width)
	{
		if (Segment.CellCount([new Segment(text)]) <= width) return text;
		var cut = text;
		while (cut.Length > 0 && Segment.CellCount([new Segment(cut)]) > width - 1) cut = cut[..^1];
		return cut + "…";
	}
}
