using System.Text.Json;

namespace FmCli;

/// <summary>Moving the game's clock forward, and saying where it stands.</summary>
internal static partial class Program
{
	// Read each time: the CLI's language is known only once the game has answered.
	private static string[] Months =>
		[L("January"), L("February"), L("March"), L("April"), L("May"), L("June"), L("July"), L("August"), L("September"), L("October"), L("November"), L("December")];

	private static string[] Days => [L("Sunday"), L("Monday"), L("Tuesday"), L("Wednesday"), L("Thursday"), L("Friday"), L("Saturday")];

	/// <summary>
	/// Presses Continue and waits for the game to come to rest, then says what changed: the
	/// date, the messages that arrived, and what it is waiting for if it will not go further.
	///
	/// The game names its own state — free to continue, waiting on an answer, a press
	/// conference, a match — so nothing is inferred from the inbox or from a button's label.
	/// </summary>
	private static async Task<int> Next(string[] args)
	{
		if (!await Fm.InGame())
		{
			Console.Error.WriteLine(L("No save is loaded. Load one with `fmcli continue`."));
			return 69;
		}

		if (!args.Contains("--json")) return await NextSteps(args);

		// --json: what was said, as lines, and where it stopped, as a stop with its answers' commands.
		var said = new StringWriter();
		var shown = Console.Out;
		var shows = SessionShowsStops;
		Console.SetOut(said);
		int code;
		try
		{
			SessionShowsStops = true;
			code = await NextSteps(args);
		}
		finally
		{
			Console.SetOut(shown);
			SessionShowsStops = shows;
		}
		var stop = StopNow;
		Console.WriteLine(JsonOut.Of(new
		{
			Moved = code == 0,
			Said = said.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
			Stop = stop == null ? null : new
			{
				stop.Kind,
				stop.About,
				Answers = stop.Answers.Select(a => new { a.Label, Command = string.Join(' ', a.Command.Select(w => w.Contains(' ') ? $"\"{w}\"" : w)) }),
				Told = stop.Told.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
				stop.Notes,
			},
		}));
		// Not moved is said in the JSON (a stop); only a failure is an exit code.
		return code == 1 ? 0 : code;
	}

	private const int UntilSteps = 60;

	private static async Task<int> NextSteps(string[] args)
	{
		var times = Words(args).Select(w => int.TryParse(w, out var n) ? n : 0).FirstOrDefault(n => n > 0);
		// --until match goes on until match day, which stops Continue by itself, as does anything
		// that wants an answer; --until message stops as well once a message comes in. Either
		// way at most UntilSteps presses.
		var until = Array.IndexOf(args, "--until") is var u and >= 0 && u + 1 < args.Length ? args[u + 1] : null;
		if (until is not (null or "match" or "message"))
		{
			Console.Error.WriteLine(L($"'{until}' is not something to continue until: match or message"));
			return 64;
		}
		if (times == 0) times = until != null ? UntilSteps : 1;
		ForgetStop();
		GoalNow = until;

		var shown = false;
		var reads = 0;
		// Something moved on: the date or the hour, a message come in, or one the game wanted read opened.
		var moved = false;
		for (var taken = 0; taken < times; taken++)
		{
			var state = await Fm.GetJson("state");

			// The game busy with something of its own (an autosave, processing that went on after the last
			// press): its Continue does nothing until it is done, so the step waits for that, not a set time.
			if (Busy(state))
			{
				var free = await Until(async () => !Busy(state = await Fm.GetJson("state")), seconds: 180, every: 0.25);
				if (!free)
				{
					Console.Error.WriteLine(L("The game has been processing for three minutes; I stopped waiting. For the state: status"));
					return 75;
				}
			}

			// Match day has its own line of stops and its own Continue buttons, and reading the
			// inbox from inside the match would mean opening the portal over it.
			if (Field(state, "DuringMatch") == "True" || Field(state, "State") is "Tactics" or "SubmitTeam")
			{
				var underway = HaltMatchDay(state);
				if (!SessionShowsStops) (taken == 0 ? Console.Error : Console.Out).WriteLine(underway ? L("A match is under way. To watch on: match") : L("Match day. To play: match"));
				return taken == 0 ? 1 : 0;
			}

			// Contract talks open, or a bid drawn up and not sent: reading the messages on the way would open pages over it and lose it.
			if (taken == 0 && !args.Contains("--skip") && (await HaltOnTalks() ?? await HaltOnDraft()) is { } drawn)
			{
				if (!SessionShowsStops) Console.Error.WriteLine(drawn);
				return 1;
			}

			var inbox = (await TopInbox()).EnumerateArray().ToList();

			// Straight after a load the game still calls itself free to continue while messages
			// are waiting; the inbox knows better until the first real stop.
			var flow = Field(state, "State");
			if (flow == "CanContinue" && inbox.Any(Blocking))
			{
				// What holds it is the game's to say (an offer: Respond 3), not the inbox's: one press asks it. Held,
				// the press moves nothing; not held after all, it is the step this was for.
				var (pressed, _) = await PressAndRead(state);
				if (pressed is not { } said)
				{
					Console.Error.WriteLine(L("The game has been processing for three minutes; I stopped waiting. For the state: status"));
					return 75;
				}
				if (Field(said, "Date") != Field(state, "Date") || Field(said, "Clock") != Field(state, "Clock"))
				{
					moved = true;
					if (Field(said, "Date") != Field(state, "Date")) Console.WriteLine($"{Pretty(Field(state, "Date"))} → {Pretty(Field(said, "Date"))} {Time(said)}");
					else Console.WriteLine($"{Pretty(Field(said, "Date"))} {Time(state)} → {Time(said)}");
					continue;
				}
				state = said;
				inbox = (await TopInbox()).EnumerateArray().ToList();
				flow = Field(state, "State");
				if (flow == "CanContinue" && inbox.Any(Blocking)) flow = "NeedAction";
			}

			// A message the game wants read: one press opens it and frees the clock. It is named.
			if (flow == "NeedAction" && await OnlyToRead(state, inbox))
			{
				var (read, opened) = await PressAndRead(state);
				if (read is not { } freed)
				{
					Console.Error.WriteLine(L("The game has been processing for three minutes; I stopped waiting. For the state: status"));
					return 75;
				}
				if (opened.Length > 0) Console.WriteLine(L($"  opened: {GameWords.Of(opened)}"));
				moved |= opened.Length > 0 || Field(freed, "Date") != Field(state, "Date") || Field(freed, "Clock") != Field(state, "Clock");
				// The same press can go on past the message (27 → 28 Tem 2026 in one press).
				if (Field(freed, "Date") != Field(state, "Date")) Console.WriteLine($"{Pretty(Field(state, "Date"))} → {Pretty(Field(freed, "Date"))} {Time(freed)}");
				else if (Field(freed, "Clock") != Field(state, "Clock")) Console.WriteLine($"{Pretty(Field(freed, "Date"))} {Time(state)} → {Time(freed)}");
				// Still held with nothing new opened: not a message to read after all; said as any
				// other stop. Held after opening one: another may wait (two in a row, 24 Tem 2026).
				if ((Field(freed, "State") == "NeedAction" && opened.Length == 0) || ++reads > UntilSteps)
				{
					await Explain(freed, taken == 0 ? Console.Error : Console.Out);
					return taken == 0 ? 1 : 0;
				}
				taken--;
				continue;
			}

			// The game wants its unread messages read before it goes on: read, as a player pressing on would.
			if (flow is "Messages" or "NextUnreadMessage" && ++reads <= UntilSteps && await ReadUnread() > 0)
			{
				moved = true;
				taken--;
				continue;
			}

			if (!Passable(flow))
			{
				await Explain(state, taken == 0 ? Console.Error : Console.Out, flow);
				return taken == 0 ? 1 : 0;
			}

			// A question left open after a match is the manager's to answer; Continue would
			// walk past it. It is said once and the step left to him, unless told to skip it.
			if (taken == 0 && !args.Contains("--skip") && await OpenQuestion() is { } asked)
			{
				Halt("question", [asked], (L("answer it"), ["talk"]), (L("go on without answering"), ["next", "--skip"]));
				if (SessionShowsStops) return 1;
				Console.Error.WriteLine(L($"There is an open question{(asked.Length > 0 ? $": \"{asked}\"" : "")}"));
				Ui.Hint(L("To answer: talk   ·   to go on without answering: next --skip"), Console.Error);
				return 1;
			}

			var known = inbox.Select(m => Field(m, "UniqueId")).ToHashSet();
			var newest = inbox.Select(Id).DefaultIfEmpty(-1).Max();

			var sent = await Fm.Get("next");
			if (sent.StartsWith("error", StringComparison.Ordinal)) return Report(sent);

			var after = await Settled(state);
			if (after is not { } now)
			{
				Console.Error.WriteLine(L("The game has been processing for three minutes; I stopped waiting. For the state: status"));
				return 75;
			}

			// The press only brought the unread messages up (straight after a load the game calls itself free to
			// continue): they are read on the next turn, and the press after them is the step asked for.
			if (Field(now, "State") is "Messages" or "NextUnreadMessage" && flow is not ("Messages" or "NextUnreadMessage")
			    && Field(now, "Date") == Field(state, "Date") && Field(now, "Clock") == Field(state, "Clock") && reads < UntilSteps)
			{
				taken--;
				continue;
			}

			// Every other press after a stop is swallowed: the date, the hour and the state all
			// stay as they were and the next press goes through. One more press is that next one.
			if (flow == "CanContinue" && Field(now, "Date") == Field(state, "Date") && Field(now, "Clock") == Field(state, "Clock")
			    && Field(now, "State") == flow)
			{
				sent = await Fm.Get("next");
				if (sent.StartsWith("error", StringComparison.Ordinal)) return Report(sent);
				if (await Settled(now) is not { } again)
				{
					Console.Error.WriteLine(L("The game has been processing for three minutes; I stopped waiting. For the state: status"));
					return 75;
				}
				now = again;
			}

			// The inbox binds a window of its list that grows as it is scrolled (14 rows, then 41), so
			// a message missing before may only have been out of the window. One that came in has a
			// newer id than any held before.
			var arrived = (await TopInbox()).EnumerateArray()
				.Where(m => !known.Contains(Field(m, "UniqueId")) && Id(m) > newest)
				.ToList();

			var from = Field(state, "Date");
			var to = Field(now, "Date");
			if (from != to) { moved = true; Console.WriteLine($"{Pretty(from)} → {Pretty(to)} {Time(now)}"); }
			else if (Field(state, "Clock") != Field(now, "Clock") || arrived.Count > 0) { moved = true; Console.WriteLine($"{Pretty(to)} {Time(state)} → {Time(now)}"); }
			else if (flow != "CanContinue" && !shown)
			{
				// The press only brought a page up (the results after a match); the step asked
				// for is the one after it.
				shown = true;
				taken--;
				continue;
			}
			else if (times == 1)
			{
				// Continue can also mean "show me this": the button sometimes opens a page. Over
				// several steps such a step is only noise between the ones that moved.
				Console.WriteLine(flow == "CanContinue"
					? L("Told to continue, but neither the clock nor the inbox changed.")
					: L($"The game showed a page first ({flow}); time did not move on."));
			}
			foreach (var message in arrived)
			{
				MessagesSaid.Add(Field(message, "UniqueId"));
				Console.WriteLine(L($"  new: {Field(message, "NewsTitleString")}{(Blocking(message) ? L("  (awaiting an answer)") : "")}"));
			}
			if (until == "message" && arrived.Count > 0) break;
			if (until != null && taken == times - 1)
				Console.WriteLine(L($"Stopped after {times} steps without getting there."));
		}

		var last = await Fm.GetJson("state");
		if (!Passable(Field(last, "State"))) await Explain(last, Console.Out);
		// Nothing moved with the game free to go on: a message waiting under the inbox's Tasks filter only holds the day
		// (a new club's Dynamics briefing, 27 Mar 2031: Continue said "Messages" and showed the page, again and again).
		if (!moved && Passable(Field(last, "State")))
		{
			var waiting = (await TaskInbox()).Where(Blocking).ToList();
			// The message open on screen is in no list read (opening it unbinds that list): named by the game's own
			// record of the one last opened.
			if (waiting.Count == 0 && await LastOpenedMessage() is { } open && Blocking(open))
			{
				HaltOnMessages("message", [open]);
				if (!SessionShowsStops)
				{
					Console.WriteLine(L("Waiting for an answer, the message open on screen:"));
					Console.WriteLine($"  {GameWords.Of(Field(open, "NewsTitleString"))}");
					Console.WriteLine(L($"To answer: reply \"{Field(open, "NewsTitleString")}\""));
				}
			}
			if (waiting.Count > 0)
			{
				HaltOnMessages("message", waiting);
				if (!SessionShowsStops)
				{
					Console.WriteLine(L("Waiting for an answer, listed under the inbox's Tasks filter:"));
					foreach (var m in waiting) Console.WriteLine($"  {GameWords.Of(Field(m, "NewsTitleString"))}");
					Console.WriteLine(L("To answer: inbox --tasks, then reply <#>"));
				}
			}
		}
		// Nothing moved: the game holds the day for something (a message asked again), and a script or the
		// MCP must not read it as a step taken.
		return moved ? 0 : 1;
	}

	/// <summary>
	/// FM27 also stops on NeedAction with nothing to answer, when a message it wants read is waiting
	/// (a forwarded match story, not in the inbox's first window). The Continue's must-respond kind
	/// says which: 0 then, 1 for a message wanting an answer, 3 an offer, 14 the set-piece wizard.
	/// One Continue opens the message (23–24 Tem 2026, TR). The game's required task
	/// (`Game.ImmediateUserRequiredTask.HasTask`) is false in both, so it does not tell them apart.
	/// </summary>
	private static async Task<bool> OnlyToRead(JsonElement state, List<JsonElement> inbox) =>
		Field(state, "Respond") == "0" && !inbox.Any(Blocking)
		&& (await TalkOptions()).Count == 0 && await VisionControls() == null;

	/// <summary>The game's kinds (`NewsItemId`) of a message about offers made to us: 81 one offer, 114 several for one player
	/// (EN + TR, 26 June 2028). A bid of ours accepted is 82.</summary>
	private static readonly string[] OfferKinds = ["81", "114"];

	/// <summary>
	/// Every message holding the game is one about offers made to us, by the kind its own record gives (the list's rows
	/// do not carry it; the record each row points at does).
	/// </summary>
	private static async Task<bool> OnlyOfferMessages()
	{
		await Bound("inbox", "PortalScreen");
		var holding = (await Fm.GetJson("inbox", ("paths", "1"))).EnumerateArray().Where(Blocking).Select(m => m.Clone()).ToList();
		if (holding.Count == 0) return false;
		foreach (var message in holding)
		{
			var kind = Field(message, "Path") is { Length: > 0 } at ? await MessageKind(at) : "";
			if (Array.IndexOf(OfferKinds, kind) < 0) return false;
		}
		return true;
	}

	/// <summary>A message's kind from the record its row points at; "" when it does not answer.</summary>
	private static async Task<string> MessageKind(string at)
	{
		var node = $"fmcli.kind{DateTime.UtcNow.Ticks % 100000}";
		var kind = "";
		try
		{
			await Fm.Get("pathset", ("to", node), ("from", at));
			// A reference read at a new node answers on the next read.
			await Until(async () => (kind = Field(await Fm.Pull(node, "NewsItemId"), "NewsItemId")).Length > 0, seconds: 2, every: 0.2);
		}
		catch (FmError) { }
		finally { await ReleaseNode(node); }
		return kind;
	}

	/// <summary>
	/// Presses Continue on a message stop: the state after, or null when the game never settled,
	/// and the title of the message it opened ("" when no new one is up).
	/// </summary>
	private static async Task<(JsonElement? State, string Title)> PressAndRead(JsonElement state)
	{
		async Task<string> Title()
		{
			var texts = await MessageTexts();
			return texts.ValueKind == JsonValueKind.Array
				? texts.EnumerateArray().Where(t => Field(t, "Path") == "newsitem.NewsTitleString").Select(t => Field(t, "Text")).FirstOrDefault() ?? ""
				: "";
		}

		// A message already open stays drawn: only a different title is the one this press opened.
		var before = await Title();
		var sent = await Fm.Get("next");
		if (sent.StartsWith("error", StringComparison.Ordinal)) return (state, "");
		if (await Settled(state) is not { } now) return (null, "");
		var title = "";
		await Until(async () => (title = await Title()).Length > 0 && title != before, seconds: 3, every: 0.3);
		return (now, title != before ? title : "");
	}

	// Screens the game only wants looked at; Continue goes on from them. FM27's round-up of a league
	// matchday is "CompetitionHub": one press and the flow is CanContinue again (13 Eyl 2026); its
	// manager vacancies page for an unemployed manager is "ManagerVacancies", the same (21 Haz 2027).
	// The pages the game only wants looked at, which Continue shows and then moves on from: FM27 adds the
	// transfer hub as a window opens, and the training, news, competition, data hub and youth pages
	// (ContinueFlowFlags; each has its EventFmxRemove…ForcedScreen).
	/// <summary>
	/// States in which Continue goes on. Besides being free to continue, the game stops
	/// to show a page — the news site, the latest scores — and pressing Continue there is how
	/// a player gets past it. Everything else wants something done first. FM27 also stops on new
	/// messages (Messages) and on the world news page (AroundTheWorld), with nothing to answer:
	/// one press goes on.
	/// </summary>
	private static bool Passable(string flow) =>
		flow is "CanContinue" or "NewsAggregator" or "Portal" or "LatestScores" or "Fixtures" or "Results" or "Messages" or "AroundTheWorld"
			or "CompetitionHub" or "ManagerVacancies" or "TransferHub" or "NewsForYou" or "CompetitionOverview" or "DataHub" or "YouthSetup";

	/// <summary>
	/// Under the game's "unread messages: read messages" preference, the Messages flow waits until every unread
	/// message has been read (13 Nov, `calm`: marking them all read freed it at once). The game's button opens the
	/// next one itself only now and then with its window hidden (40 presses, none read), so each is opened through
	/// the inbox, oldest first as that button does, and its title said. Held by the message's id: the row is
	/// pressed and the game's record of the one last opened must name it. The flow is `Messages`, or
	/// `NextUnreadMessage` once one has been opened. The number read.
	/// </summary>
	private static async Task<int> ReadUnread()
	{
		static bool Unread(JsonElement m) => Field(m, "NewsItemHasBeenRead") != "True" && Field(m, "UniqueId").Length > 0;
		async Task<bool> Waiting() => Field(await Fm.GetJson("state"), "State") is "Messages" or "NextUnreadMessage";
		var read = 0;
		// Each message is pressed once: one opened and still unread is not read by opening, and is left.
		var tried = new HashSet<string>();
		// The inbox's first window is read once and its unread opened in turn; the whole inbox (a long scroll) only
		// when the game still waits after those.
		var whole = false;
		while (read < UntilSteps && await Waiting())
		{
			var listed = whole ? await AllInbox() : (await TopInbox()).EnumerateArray().Select(m => m.Clone()).ToList();
			var unread = listed.Where(m => Unread(m) && !tried.Contains(Field(m, "UniqueId"))).OrderBy(Id).ToList();
			if (unread.Count == 0)
			{
				if (whole) break;
				whole = true;
				continue;
			}
			foreach (var message in unread)
			{
				if (read >= UntilSteps || (read > 0 && !await Waiting())) break;
				var id = Field(message, "UniqueId");
				var title = Field(message, "NewsTitleString");
				tried.Add(id);
				if (!await DrawMessage(id)) continue;
				var pressed = await MessageRow(id) is { } row ? await Arriving("press", [("ptr", row)]) : "error: the message's row is not drawn";
				if (pressed.StartsWith("error", StringComparison.Ordinal)) continue;
				if (!await Until(async () => await OpenedMessageId() == id, seconds: 8, every: 0.25)) continue;
				Console.WriteLine(L($"  read: {GameWords.Of(title)}"));
				read++;
			}
		}
		return read;
	}

	/// <summary>The game's own id of the message last opened, "" when none is.</summary>
	private static async Task<string> OpenedMessageId() =>
		await LastOpenedMessage() is { } open ? Field(open, "UniqueId") : "";

	/// <summary>
	/// Presses the game's Continue: its own button (element `continue-button`, sending `ContinueGame`) when it is
	/// drawn, else the event. Since 27.0.1 the event alone no longer takes a match day past Today's Fixtures to
	/// the team selection; the button does (13 Nov, `kickoff`).
	/// </summary>
	internal static async Task<string> PressContinue()
	{
		var button = (await Fm.GetJson("buttons", ("json", "1"))).EnumerateArray()
			.FirstOrDefault(b => Field(b, "Name") == "continue-button" && Field(b, "Events").Split(',', StringSplitOptions.TrimEntries).Contains("ContinueGame")
				&& Field(b, "Enabled") == "True");
		return button.ValueKind == JsonValueKind.Object
			? await Fm.Get("click", ("ptr", Field(button, "Pointer")))
			: await Fm.Get("next");
	}

	/// <summary>
	/// The state once the game has dealt with a Continue press, or null if it was still at it after
	/// three minutes. <paramref name="before"/> is the state read before the press.
	///
	/// The Continue button's own module says it (`/continueflags`): a press that sets the game working
	/// turns its `IsProcessing` on, and it stays on, with its processing card, until the flow has come
	/// to rest — past the page the game shows for a moment after (Fixtures, CompetitionHub). A press on
	/// a page the game only wanted looked at changes the flow and starts no work. So the press has been
	/// taken once either is seen (or the date moved), and dealt with once the module is no longer
	/// processing. Measured 1 Nov 2026: the first sign came 0.3–1.1 s after the press.
	/// </summary>
	private static async Task<JsonElement?> Settled(JsonElement before)
	{
		var flow = Field(before, "State");
		JsonElement now = before;
		JsonElement module = default;
		// With the game's "unread messages: read messages" preference (27.0.1's default), each press on the
		// messages opens the next unread one and nothing else changes: the game's record of the message last
		// opened is then the sign the press was taken.
		var opened = flow == "Messages" ? await OpenedMessageId() : null;
		async Task Read()
		{
			now = await Fm.GetJson("state");
			module = await Fm.GetJson("continueflags");
		}
		bool Working() => Field(module, "IsProcessing") == "True" || Field(module, "ProcessingCard") == "True" || Busy(now);

		// A press nothing came of (the game had nothing to do) leaves everything as it was: said once the bound is up.
		if (!await Until(async () =>
		    {
			    await Read();
			    return Working() || Field(now, "State") != flow || Field(now, "Date") != Field(before, "Date") || Field(now, "Clock") != Field(before, "Clock")
				    || (opened != null && await OpenedMessageId() != opened);
		    }, seconds: 8, every: 0.1))
			return now;

		var finished = await Until(async () =>
		{
			await Read();
			if (Working() && Field(now, "Date") is { Length: > 0 } day) Ui.Progress($"  {Pretty(day)}");
			return !Working();
		}, seconds: 180, every: 0.1);
		Ui.Progress(null);
		return finished ? now : null;
	}

	/// <summary>The game at work of its own: processing, saving, or waiting on either.</summary>
	private static bool Busy(JsonElement state) =>
		Field(state, "Processing") == "True" || Field(state, "Saving") == "True"
		|| Field(state, "State") is "Processing" or "Saving" or "Waiting";

	/// <summary>
	/// No club to manage: the manager has a name but `Human.Team` gives none (after the sack,
	/// 10 January 2026). The manager's own record says so without a timed second
	/// look: a working manager's `Team` names a team reference, and an unemployed one's `Club`
	/// is the game's null reference. Until either has answered the record is still binding, so
	/// it is asked again rather than nodded through.
	/// </summary>
	internal static async Task<bool> Unemployed()
	{
		for (var look = 0; look < 5; look++)
		{
			// Asked raw: a manager with no club has no `Team` property, and the ordinary
			// read would take that for an unfinished answer and keep asking.
			var human = await Fm.GetJson("pull", ("path", "Human"), ("props", "Name,Team,Club"), ("list", "0"), ("gen", ""));
			if (Field(human, "Name").Length == 0) return false;
			if (Field(human, "Team").Length > 0) return false;
			if (Field(human, "Club") is { Length: > 0 } club) return club.Contains("NullReference", StringComparison.Ordinal);
			await Task.Delay(200);
		}
		return false;
	}

	/// <summary>
	/// After a stop is answered with nowhere to go (a plain `next`, a load): what the game holds for now, read
	/// and never pressed, so the offers still waiting are a stop again and a free game moves no day. Held by the
	/// game's own flow and its must-respond kind, as `next` reads them. True when it is free to go on.
	/// </summary>
	internal static async Task<bool> LookAgain()
	{
		var state = await Fm.GetJson("state");
		if (Busy(state) && !await Until(async () => !Busy(state = await Fm.GetJson("state")), seconds: 60, every: 0.25))
			return false;
		var flow = Field(state, "State");
		if (Field(state, "DuringMatch") == "True" || flow is "Tactics" or "SubmitTeam")
		{
			HaltMatchDay(state);
			return false;
		}
		if (Passable(flow)) return true;
		await Explain(state, Console.Out, flow);
		return false;
	}

	/// <summary>Why the game will not continue, in the terms of what to do about it.</summary>
	private static async Task Explain(JsonElement state, TextWriter output, string? flow = null)
	{
		// What is said is kept with the stop; the session shows the stop in its own way, as answers.
		var told = new StringWriter();
		StopNow = null;
		try { await Explained(state, told, flow); }
		finally
		{
			StopNow ??= new HeldStop("other", [], []);
			StopNow.Told = told.ToString();
			if (!SessionShowsStops) output.Write(StopNow.Told);
		}
	}

	private static async Task Explained(JsonElement state, TextWriter output, string? flow)
	{
		flow ??= Field(state, "State");
		var button = Field(state, "Button");
		// The state is read apart from any request, so the button's words come without the game's own;
		// they are asked for.
		await GameWords.Ask(Fm, button);

		switch (flow)
		{
			case "NeedAction":
				// A transfer offer blocks the clock until it is accepted or rejected; stalling it
				// leaves the game waiting (measured, 23 Oct).
				// The game's number for it (3) stands for a bid of ours being accepted as well ("<club> accept bids for
				// <player>", 26 July 2038); the incoming offer is told by the offer list itself: one for a player of ours
				// that can still be accepted.
				// Right after a load the number is still 0, until a press; the messages and the offers say it then.
				var early = Field(state, "State") == "CanContinue" && Field(state, "Respond") == "0" && await OnlyOfferMessages();
				if (Field(state, "Respond") == "3" || early)
				{
					List<WaitingOffer> waiting = [];
					try { waiting = await WaitingOffers(); }
					catch (FmError) { }
					// Each answer goes by the offer's id. One answer an offer: choosing it puts that offer's own answers
					// (see, accept, stall, reject). The table's numbers are kept, so "offers 3" is its third row.
					var chosen = waiting.Where(o => o.Incoming && o.CanAccept).ToList();
					var answers = chosen.Select(o => ($"{o.Club} → {o.Player} · {o.Fee}", new[] { "offers", "id:" + o.Id })).ToArray();
					if (answers.Length > 0)
					{
						Halt("offer", null, answers);
						StopNow!.Table = ([L("CLUB"), L("PLAYER"), L("FEE"), L("TERMS")], chosen.Select(o => (string[])[o.Club, o.Player, o.Fee, o.Terms]).ToList());
						RememberOffers(chosen);
					}
					else if (!early) Halt("bid");
					if (answers.Length > 0 || !early) output.WriteLine(waiting.Any(o => o.Incoming && o.CanAccept)
						? L("Transfer offer waiting: offers   ·   reject: offers <#> reject --yes   (stall does not close this step)")
						: L("A bid of ours was accepted: its message waits for what to do next (contract talks, hand over, walk away)."));
				}
				// The set piece wizard the game opens once: nothing goes on until it is done. Its number (14)
				// is the game's for an introduction too (a new club's briefings, 29 Haz 2027), so the wizard is
				// told by its own buttons' events; a briefing is a message, said below. A finished wizard
				// leaves its buttons in the tree out of sight, so only ones on screen count.
				if (Field(state, "Respond") == "14" && (await Fm.GetJson("buttons", ("json", "1"))).EnumerateArray()
					    .Any(b => Field(b, "Events").Contains("EventFmxSetPieceCreator", StringComparison.Ordinal) && Field(b, "Visible") == "True"))
				{
					Halt("setpieces", null, (L("answer its questions"), ["setpieces", "new"]));
					output.WriteLine(L("The set piece wizard is open. To answer it: setpieces new   (the game's choices: setpieces new, then Enter at each question)"));
					return;
				}
				// A meeting with the board left open is what the game waits on, whatever else is unanswered.
				// The meeting covers the portal, so the inbox cannot be bound under it: looking there
				// only waits out every read (3 minutes, 6 Nov).
				if (await VisionControls() != null)
				{
					Halt("vision", null, (L("see the objectives and bargain"), ["vision"]), (L("finish the meeting"), ["vision", "end"]));
					Ui.Hint(L("The club vision meeting is open. Objectives and bargaining: vision   ·   to finish: vision end"), output);
					return;
				}
				// A conversation an answer opened holds its message until it ends; the message is not the step.
				if (await TalkOptions() is { Count: > 0 } lines)
				{
					// Contract talks are a conversation with an agent, told by their screen of terms; a bid of ours not
					// sent has the director's words beside it, and is told by its card.
					if ((await HaltOnTalks() ?? await HaltOnDraft()) is { } told)
					{
						output.WriteLine(told);
						return;
					}
					if (SessionShowsStops) await HaltOnLines(lines, await OpenQuestion());
					else Halt("talk", null, (L("go on with the conversation"), ["talk"]));
					output.WriteLine(L("A conversation opened. To go on: talk   (when it is over, the message may still want an answer; it is said then)"));
					return;
				}
				var blocking = (await Bound("inbox", "PortalScreen")).EnumerateArray().Where(Blocking).ToList();
				// The game says a message waits and the inbox read shows none: it may be an old one,
				// or one below the first window.
				if (blocking.Count == 0) blocking = (await FreshInbox()).EnumerateArray().Where(Blocking).ToList();
				// The whole inbox is read once: scrolling it takes a dozen seconds.
				List<JsonElement>? all = null;
				if (blocking.Count == 0) blocking = (all = await AllInbox()).Where(Blocking).ToList();
				if (blocking.Count == 0) blocking = (await TaskInbox()).Where(Blocking).ToList();
				// The message open on screen is in no list read: the game's record of the one last opened names it.
				if (blocking.Count == 0) blocking = await WithLastOpened(blocking);
				if (blocking.Count > 0)
				{
					// Say what each waiting message needs: a notice only has to be opened, a question
					// has answers; a transfer offer is cleared by accept or reject, not by stall.
					// A bid of ours accepted is answered in its message: the stop keeps that kind.
					HaltOnMessages("message", blocking);
					foreach (var m in blocking)
						output.WriteLine($"  {GameWords.Of(Field(m, "NewsTitleString"))}");
					var one = blocking.Count == 1 ? Field(blocking[0], "NewsTitleString") : "";
					output.WriteLine(one.Length > 0 && !one.Contains('"')
						? L($"To open or answer: reply \"{one}\"   (opening and closing is enough when there are no options)")
						: L("To open or answer: reply <#>   (numbers: inbox)"));
					return;
				}
				if (blocking.Count == 0)
				{
					// A message answered once that the game opens again: after a teammate asked to talk a
					// player round fails, the player's message offers its choices anew but stays marked
					// as answered.
					static bool AskedAgain(JsonElement m) =>
						Field(m, "NewsItemIsPriority") == "True" && Field(m, "CanRespond") == "True" && Field(m, "NewsTitleString").Length > 0;
					var againMessages = (await Bound("inbox", "PortalScreen")).EnumerateArray().Where(AskedAgain).Select(m => m.Clone()).ToList();
					// Like the blocking messages above, it may be below the first window.
					if (againMessages.Count == 0) againMessages = (all ?? await AllInbox()).Where(AskedAgain).ToList();
					var again = againMessages.Select(m => Field(m, "NewsTitleString")).ToList();
					if (again.Count > 0)
					{
						HaltOnMessages("again", againMessages);
						output.WriteLine(L("The game may be waiting for a message to be answered again:"));
						foreach (var title in again) output.WriteLine($"  {title}");
						output.WriteLine(again.Count == 1 && !again[0].Contains('"')
							? L($"To look: reply \"{again[0]}\"")
							: L("To look: reply <#>   (for the numbers: inbox)"));
						if (button is { Length: > 0 } and not ("Continue" or "Response Required")) output.WriteLine(L($"Continue button: {GameWords.Of(button)}"));
						return;
					}
					// The kind of thing waiting, by the game's number (3: an offer for one of ours, 16 July
					// 2026); the button's words are another language's in another game.
					if (Field(state, "Respond") == "3")
					{
						if (StopNow is not { Kind: "offer", Answers.Count: > 0 }) Halt("offer", null, (L("see the offers"), ["offers"]));
						Ui.Hint(L("An offer for one of our players awaits an answer. To see it: offers   ·   to answer: offers <#> view | accept | stall | reject"), output);
						return;
					}
					if (await OnlyToRead(state, (await Bound("inbox", "PortalScreen")).EnumerateArray().ToList()))
					{
						Halt("read", null, (L("open it"), ["next"]));
						output.WriteLine(L("The game is waiting for a message to be read; next opens it."));
						return;
					}
					// Something to do that no message holds: a deal to go on with, a screen to finish.
					// Not a button to press blind: Continue with "Negotiate Contract" showing moved
					// time on and the deal was withdrawn.
					Halt("other", [button]);
					output.WriteLine(button is { Length: > 0 }
						? L($"The game is waiting on a step: \"{button}\". It may be a message whose answer was left half-way (inbox, then reply <#>) or a pending offer (offers); otherwise this step cannot be done by command yet, and `next` may skip it (e.g. withdraw the transfer).")
						: L("The game is waiting on a step but does not say what. For what is on screen: buttons"));
					return;
				}
				output.WriteLine(L($"Blocked: {blocking.Count} messages await an answer."));
				foreach (var message in blocking)
					output.WriteLine($"  {Field(message, "NewsItemTimeSent")}  {GameWords.Of(Field(message, "NewsTitleString"))}");
				// One message waiting: name it by its subject, which `reply` takes as well as a number
				// and which does not go stale the way the numbers of the last `inbox` do.
				var only = blocking.Count == 1 ? Field(blocking[0], "NewsTitleString") : null;
				var touring = await TourOpen();
				if (touring) Halt("tour", null, (L("walk through it"), ["tour"]));
				else HaltOnMessages("message", blocking);
				output.WriteLine(touring
					? L("A guided tour is open; to run it: tour")
					: only is { Length: > 0 } && !only.Contains('"')
						? L($"To answer: reply \"{GameWords.Of(only)}\"")
						: L("To answer: reply <#>   (for the numbers: inbox)"));
				break;

			case "PressConference":
				// The press message is the one waiting; named, it can be answered without a look at the inbox.
				var press = (await Bound("inbox", "PortalScreen")).EnumerateArray().Where(Blocking).ToList();
				var inboxNow = press.Count == 0 ? (await FreshInbox()).EnumerateArray().ToList() : [];
				if (press.Count == 0) press = inboxNow.Where(Blocking).ToList();
				// Handed to a staff member the message counts as answered while the game goes on waiting at it (T147):
				// the newest priority message still offering answers is the one.
				if (press.Count == 0)
					press = [.. inboxNow.Where(m => Field(m, "NewsItemIsPriority") == "True" && Field(m, "CanRespond") == "True").OrderBy(m => Field(m, "Date") + Field(m, "NewsItemTimeSent"), StringComparer.Ordinal).TakeLast(1)];
				var pressTitle = press.Count == 1 ? Field(press[0], "NewsTitleString") : "";
				HaltOnMessages("press", press);
				output.WriteLine(pressTitle.Length > 0 && !pressTitle.Contains('"')
					? L($"The game is waiting for a press conference: {pressTitle}\nTo attend or skip it: reply \"{pressTitle}\"")
					: L("The game is waiting for a press conference. To attend or skip it, answer the press message: inbox, reply <#>"));
				break;
			case "Tactics" or "SubmitTeam":
				HaltMatchDay();
				output.WriteLine(L("Match day. To play: match"));
				if (await InjuryNote() is { } note)
				{
					output.WriteLine(note);
					StopNow!.Notes.Add(note);
				}
				break;
			case "TeamNews": Halt("teamnews", null, (L("go on to the match"), ["match"])); output.WriteLine(L("The game is waiting for the pre-match team news.")); break;
			case "TeamTalk": Halt("teamtalk", null, (L("go on to the match"), ["match"])); output.WriteLine(L("The game is waiting for a team talk.")); break;
			case "TunnelInterview": Halt("tunnel", null, (L("go on to the match"), ["match"])); output.WriteLine(L("The game is waiting for a tunnel interview.")); break;
			case "Match": HaltMatchDay(); output.WriteLine(L("There is a match.")); break;
			case "Processing" or "Saving" or "Waiting": Halt("busy"); output.WriteLine(L("The game is busy (processing or saving).")); break;
			case "OnHoliday": Halt("holiday"); output.WriteLine(L("The manager is on holiday.")); break;
			// A message opened from the inbox holds Continue at "next unread message"; a guided tour opened by one keeps it
			// there until the tour ends (a new club's tactics briefing, T131).
			case "NextUnreadMessage":
				if (await TourOpen()) Halt("tour", null, (L("walk through it"), ["tour"]));
				else Halt("read", null, (L("open it"), ["next"]));
				output.WriteLine(await TourOpen() ? L("A guided tour is open; to run it: tour") : L("The game is waiting for a message to be read; next opens it."));
				break;
			default: output.WriteLine(L($"The game does not move on: {flow}")); break;
		}

		if (!string.IsNullOrEmpty(button) && button is not ("Continue" or "Response Required")) output.WriteLine(L($"Continue button: {GameWords.Of(button)}"));
	}

	/// <summary>Another save, or the game closed: no talks are known.</summary>
	internal static void ForgetTalks() => openedTalks.Clear();

	/// <summary>Contract talks open as a stop of their own, and the line that says it; null when their screen is not up.</summary>
	private static async Task<string?> HaltOnTalks()
	{
		if (await OfferScreen.Read(Fm, "contract") is not { } talks)
		{
			// Left for another page: the game keeps them, and going on would pass them by.
			if (openedTalks.FirstOrDefault() is not { } left) return null;
			Halt("contract", [left], (L("go on with the talks"), ["contract", left]), (L("leave the talks"), ["contract", left, "--cancel"]));
			return L($"Contract talks with {left} were left for another page. To go on: contract \"{left}\"   ·   to leave: contract \"{left}\" --cancel");
		}
		Halt("contract", [talks.Player], (L("go on with the talks"), ["contract"]), (L("leave the talks"), ["contract", "--cancel"]));
		return L($"Contract talks with {talks.Player} are open. To go on: contract   ·   to leave: contract --cancel");
	}

	/// <summary>A bid of ours drawn up and not sent as a stop, and the line that says it; null when there is none. Only our own bid has the game's answer that sends one, and no answer that rejects.</summary>
	private static async Task<string?> HaltOnDraft()
	{
		if (await OfferScreen.Read(Fm) is not { } draft || draft.Player.Length == 0 || await SpeakToActionWith("ActionResponseValue", SendOffer) == null
		    || await SpeakToActionWith("ActionResponseValue", RejectOffer) != null) return null;
		HaltDraft(draft.Player, false);
		return L($"An offer for {draft.Player} is drawn up, not sent. To look at it: offer   ·   to send: offer \"{draft.Player}\" --yes   ·   to close: offer --close");
	}

	private static void HaltDraft(string name, bool negotiate) =>
		Halt("draft", [name], (L("send the offer"), ["offer", name, .. negotiate ? new[] { "--negotiate" } : [], "--yes"]),
			(L("close it without sending"), ["offer", "--close"]));

	/// <summary>Match day as a stop: played as the game plays it, or straight to the result.</summary>
	private static void HaltMatchDay() =>
		Halt("match", null, (L("play the match"), ["match", "--play"]), (L("straight to the result"), ["match", "--instant"]));

	/// <summary>
	/// Match day, or a match already under way (the game's Period set; at half-time there is none, and the match's own
	/// clock has run): then the only answer is to watch on, and
	/// a sentence (a shout, a change, the mentality) goes to the router. True when it is under way.
	/// </summary>
	private static bool HaltMatchDay(JsonElement state)
	{
		if (Field(state, "DuringMatch") == "True" && (Field(state, "Period").Length > 0 || Field(state, "MatchTime").Any(c => c is >= '1' and <= '9')))
		{
			Halt("inmatch", null, (L("watch the match on"), ["match"]));
			return true;
		}
		HaltMatchDay();
		return false;
	}
}
