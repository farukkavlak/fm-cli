# AI

Playing by sentence (`fm <sentence>`) and the assistant. The one list of open work: tick a box in the commit that does it; what was done is in git.

## Rules

- A model only proposes. Our code checks, asks and runs.
- Facts come from the game. Say what was checked.
- Every feature is a command first.
- Local and free by default. A cloud model is the user's choice, with the user's key.
- Any provider: one interface (OpenAI-compatible and others); the user picks the model.
- The assistant has no name in the app.

## Today

- Router: a fine-tuned multilingual embedding model (ONNX, 280 MB, ~5 ms), kNN vote, rules (`cli/fm/Nl/`, tests `tests/nl/`).
  - ≥80% sure: run it (ask first if it changes the game). 50–80%: offer 3. Below: offer 5.
  - Model installed by `fm doctor --install`. Local LLMs measured on this Mac (29 Oct): all failed, not used.
- Names held by the game's ids: our players, our club, the season's opponents, the shortlist, offers (`Nl/Assistant.Names.cs`).
- Fuzzy names: Turkish endings, typos, a club before the name; asks when two fit (`Nl/NameFit.cs`).
- Learns from the user: the command picked from the options or a yes, a player picked between two; `fm learned` (`Nl/Learned.cs`).
- Smart mode: a cloud model (any OpenAI-style provider, the user's key) asked only when the router is not sure (`Nl/Cloud.cs`, `fm ai`).
- `fm ask`: read-only assistant; each call checked again, says what it read, flags names no read holds (`Nl/Ask.cs`).
- `fm plan`: steps proposed by the model, checked by our code, run on a yes, each read back (`Nl/Plan.cs`).
- Notes per save, given to `ask` and `plan` as the user's word; `ask` offers one, kept only on a yes; a plan against a note names it (`Nl/Memory.cs`, `fm memory`, `fm remember`).
- Live tests: `tests/live/round79.toml` (ask), `round80.toml` (plan), `round81.toml` (notes).

## Safety

- Every tool is marked next to its definition (`cli/fm/Core/Mcp.Tools.cs`), with the arguments that bring it about:
  - Read: changes nothing
  - Change: can be set back (tactic, training, settings, lists)
  - Play: moves the game on (Continue, a match, a word in a talk); not asked for
  - Weighty: cannot be taken back (money, contracts, people, saves and files, the job)
- One table for all three ways in:
  - CLI: a weighty command acts only on its own yes (`--yes`, `--send`, `--sign`) or the argument that is the act
  - MCP: hosts get `readOnlyHint` / `destructiveHint`; a call missing a required argument is refused, nothing run
  - Sentences: a weighty call is shown and runs only on a yes
- A chain of commands that stops part way says what was done and what was not.
- Bench: `tests/FmCli.Tests/SafetyTests.cs`; live: `tests/live/round68.toml` (read-only tools change nothing).

## Free play by talking

Most of a season is the same loop: find players, buy, sell, set training, set the tactic, go on,
read and answer the news, play the match, decide in it, go on. That loop in plain sentences, with
no model and no key, is the goal. A cloud model (haiku …) stays an extra, never a need.

- The game leads, not a model: at each stop the tool says what the game waits for, in the game's
  language, and what can be answered. Stops are read by identity (events, data paths), never by text.
- At a stop the router picks among that stop's few answers (accept, refuse, ask for more, the 2nd one),
  not among all commands: far surer, local, ~5 ms.
- A question at any stop ("kim yorgun", "rakip kim") is answered and the stop waits.
- Anything weighty is shown and runs on a yes, as now.

### Stops (source read 25 Nov, for T214–T215)

`next` already finds every stop by identity (`Core/Clock.cs`: `Passable`, `Explain`); today it ends by naming a command.

| Stop | Told by | Answers | Today |
|---|---|---|---|
| Free to go on, a page to look at | `State` CanContinue or a `Passable` page | go on | `next` |
| A message only to read | NeedAction + `OnlyToRead`, `Messages`, `NextUnreadMessage` | open it | `next` |
| A message with answers | inbox item `NewsItemIsPriority` + `CanRespond` | the message's own answers | `reply` |
| An offer for our player | `Respond` 3 + an incoming offer that `CanAccept` | accept, reject, stall, negotiate | `offers` |
| Our bid accepted | `Respond` 3, no incoming offer | contract talks, hand over, walk away | `reply`, `contract` |
| Set piece wizard | `Respond` 14 + a visible `EventFmxSetPieceCreator` button | six questions' options | `setpieces new` |
| Club vision meeting | its controls drawn (`VisionControls`) | remove, suggest, confirm, end | `vision` |
| A conversation open | `TalkOptions` not empty | its numbered lines, leave | `talk` |
| Guided tour | `TourOpen` | walk, skip | `tour` |
| Press conference | `State` PressConference | attend, skip; then lines | `reply`, `talk` |
| Match day | `State` Tactics / SubmitTeam | how (instant, play), the XI, the tactic | `match` |
| Team news, team talk, tunnel interview | `State` TeamNews / TeamTalk / TunnelInterview | lines | `talk`, `match` |
| In a match | `DuringMatch` | shout, sub, tweak, tactic; half-time talk | `shout`, `sub`, `tweak` |
| A confirmation window | `/dialog` `Type` | its buttons | `dialog` |
| No club | `Human.Team` none, `Club` null reference | jobs | `jobs` |
| A step with a button and nothing else | NeedAction, none of the above | none yet | gap |

- `Respond` is `continue.ContinueButtonMustRespondGrouping`; its kinds are native (no managed enum found by sigdump). Known: 0, 1, 3, 14.
- Two kinds of answers:
  - Fixed: accept, reject, go on, instant/play. A small set per stop, the same in every save: local examples per stop.
  - The game's own lines: message answers, talk and press lines, wizard options. Picked by number or by the user's words
    held against the lines as the game shows them; the pick is sent by its index or id, never by the text.
- T214 shape: `Explain` gives a stop (kind, its id, subject, answers) instead of only a line of text; the session shows it
  and takes the next sentence as an answer to it first, a command or question second.

Order (before T211–T213). New work is added in this file, by id.

- [ ] T221 The game's own lines by words: a message's answers, talk and press lines picked by a sentence held against
  the lines as shown; sent by index or id
  - [x] Coded: a message opened and a conversation are a stop of lines in the session (Core/StopLines.cs);
    bench `fm __lines tests/nl/lines/{cases,held}-{tr,en}.tsv` (held TR 16/23, EN 28/30, no wrong line without a yes)
  - [x] round85 live: TR + EN 3/3 all three tests
  - [x] Team talks and the tunnel interview in `match` (a terminal): its number or the user's words, held against the lines as
    the session's talk stop does; Enter gives the arrow list. Not tried live yet (needs a terminal: Faruk)
- [ ] T223 Readable output: find the outputs that read better as a table or with dividers, then do them in one round
  - [x] Offer stop: a table (#, club, player, fee, terms); "did you mean" shows the same rows for its candidates
  - [x] Session: a stop the game gives back as it was after an answer (an offer seen, one stalled) is one line;
    a changed one (an offer gone, other fees) is shown in full
  - [x] "Did you mean" at a stop: the stop's table rows, or numbers aligned when it has none
  - [x] Swept 40 reads (TR, 80 and 140 columns): `staff`, `happiness`, `health` were hand-aligned lines, now tables
    (happiness keeps its level colours); `contracts` headers as the other tables; `squad` nation header was
    Turkish in every language, its flags column had no header
  - [ ] `health` injured and tired tables not seen live (no injured or tired player in the scenario)
  - Left as they are: label/value blocks (`board`, `club`, `finances`, `supporters`, `facilities`) read fine;
    at 80 columns a long game sentence wraps without its indent
- [ ] T224 Just after a load the session opens on "a message waits" (the offers' messages); the offer stop comes
  only after `next` (scn-offer-stop, TR, 26 Nov)
  - Why: after a load the game says CanContinue with Respond 0; Respond 3 (an offer) comes only after one Continue.
    `next` presses once to ask; `status` is a read and must not press (not held, the press moves the day)
  - No identity found yet that marks a message as an offer's without the press: the bound row has only
    title, flags, time, id, TagsList (empty in the tree); `NewsItemAction`/`NewsActionData` are not pullable from it
  - [ ] Look further: the tags' values, the offer's own record against the message id; else leave it (the
    messages open the offers, and `next` turns them into the offer stop)
- [ ] T225 Seeing an offer by a sentence: "bakalım" alone is not read as seeing it ("rizesporunkine bakalım" picks the
  offer and shows its answers, not its card); adding it as an example made "asla" read as seeing
- [ ] T216 Transfers by talking: find ("sol bek ara, 23 yaş altı, 2 milyona kadar"), shortlist, bid, haggle, sell
  - [x] "sol bek ara, 23 yaş altı, 2 milyona kadar" is one search, not three asks; ages as "23 yaşından küçük", "en fazla 23", "younger than 23"
  - [x] A player not named ("bu oyuncuyu…", "teklifi 4 milyona çıkar") is asked with the one last named offered (Enter); "onu" is no name
  - [x] `listing` puts one of our players on the transfer list or takes him off it, read back from his status flag (round87 TR + EN 3/3)
  - [ ] The model reads "satış listesine koy" as `propose` (55%) and "transfer listesine koy" as `register`: examples help a little; retrain with T227
  - [x] An asking price on `listing --price`: the price box's list carries it (typing into the box does nothing in
    the game itself). TR + EN 3/3, two players, read back from the player
  - [x] A sentence with a price ("2,5 milyona satış listesine koy") puts him on the list asking it: a comma between
    digits is no cut; priced examples added. round89 TR + EN 3/3 (read back from the player)
  - [x] A bid said in a sentence is prepared only (offer screen shown, nothing sent); "teklifi gönder" / "send the
    offer" sends it after a yes; "X ile Y için pazarlık yap" talks their offer over (`--negotiate`), the club kept
    with the player's name, a club word with an ending ("samsunsporla") matched by its start
  - [ ] The model reads English "negotiate with X over Y" near `contract` (a real double meaning): the list shows both
  - [x] "Ben Woodburn": a stop word just before a name goes with it when the game has a player of both words (the
    save's, or the search's for a command that opens his page); "(Enter: …)" offers the name his page showed, not the
    typed stem. TR + EN 3/3, "ben utkunun…" / "can you show utku" stay Utku
  - [x] `docs/MANUAL.md`: `listing`, bids by sentence and the "(Enter: …)" question
- [ ] T217 The week by talking: training, intensity, the tactic and roles, who plays
  - [x] Roles by the game's own code (FM.UI.InPossessionRole / OutOfPossessionRole bits): `tactic role <slot|player>
    <Code>` picks the list row by its bit; the player's slot by his squad index. Sentences in TR and EN name the
    role ("derin oyun kurucu", "box to box"); "topsuz" turns it out of possession; a role's words are no position
    ("iki yönlü orta saha" is no MC). The squad is waited for until it holds the starters' indexes (just after a
    load it reads row numbers). round89 TR + EN 3/3, `FM_AI_OFF=1` (the free path)
  - [x] Team and player instructions, mentality: the sentence gives FM27's English data names, the same in every
    language (Turkish shown words failed in an English game; "Pressing Intensity", "Tackling=Harder" do not exist)
  - [x] "penaltıları kim atıyor" only reads the order (it moved a "player" called "atiyor" to first)
  - [x] "yoğunluğunu düşür", "lighter" are no names; slot codes (DML, MCR, WBL…) are positions
  - [x] round89 TR + EN 3/3: role by player, role without the ball, penalty question, team instruction, priced listing
  - [x] `tactic player` "already" check waits for the squad's names by index, as the role by player does (SquadByIndex)
  - [x] Team training intensity: the game has none, so `intensity --all <level>` sets every player whose list is
    open, one by one; "herkes yarım yoğunlukta çalışsın", "everyone on half intensity" do the same. "bu hafta
    antrenmanı hafif tut" is offered in a list (intensity first; the nearest five examples say schedule)
  - [x] `tactic bench <player> [<who comes in>]`: the starter's place by his squad index, the change by `tactic player`;
    before a match `sub <off> <on>` does the same ("rinaldi çıksın tosto girsin" works now)
  - [ ] The router does not know `fm_tactic_bench` yet ("rinaldi yedek kalsın" → tactic player, asks the slot): a new
    tool the model never saw; in the T227 retrain
  - [x] Shouts by the game's code (`shout --action`, TouchlineShoutAction): 2 Well Done, 4 Up Your Game, 8 No Pressure,
    16 Calm Down, 32 Dig Deeper, 64 Wake Up (read in TR and EN matches); FM26's "encourage", "fire up" list the shouts
  - [x] round92 TR + EN 3/3: a shout by its code and by a sentence; the bar is #shouts-cooldown-switch since FM 27.1
- [ ] T218 Match day by talking: the XI and tactic asked, the match played, shouts, subs and tweaks in it, half time and the end told
  - [x] Shouts by the game's code and by a sentence (round92 TR + EN 3/3)
  - [x] A substitution said during the match (round93 TR + EN 3/3): a save's player named in full is a name though a
    word of it reads as a verb ("Ahmet Koşar"); the session gives the router the save's full names (`Ctx.FullNames`)
  - [x] Half time and full time already told (score lines, then the match report)
  - [x] A surname alone that reads as a verb ("koşar çıksın") is a name (round96 TR + EN 3/3); one that is a common
    word or a command's own word ("Usta") still needs the full name
  - [x] Mentality said during the match (round94 TR + EN 3/3): read back from the match bar's list; a question changes nothing
  - [x] Team tweaks said during the match (round95 TR + EN 3/3): the 15 team tweaks by the game's id (`TweakIds`),
    "kapat"/"off" takes one off, the list line names it as the game does; a question changes nothing
  - [ ] A tweak sentence's share is often under sure (a list, or a yes/no with one choice); EN "lock it down" lists
    `stop` second: more examples or the T227 retrain.
  - [ ] A player's own tweaks by a sentence (`PlayerTweakIds`, the game's ids; `/tweaks?names=1` names them in the game's language).
    round97, 29 Nov, `FM_AI_OFF=1`: TR 3/3, but reps 2–3 ran what rep 1's Enter had taught, and the read counts a waiting change
    as on (rep 3's was still waiting after 60 s, cause not known). EN failed: "tell koşar to ease off" set it, "turn off ease off
    for koşar" listed `tactic player` first (51%, `tweak` 42%). A question about his tweaks goes to `training` (TR) or `player`
    (EN), changes nothing. Next: the T227 retrain (fm-round now starts each try with nothing learned and the cloud model off)
  - [x] `sub --json` no longer takes 45 s in a match: the opponents' status list never fills and was waited for man by man; now
    all are asked in one batch, 2 s at most. Old and new alternated, 29 Nov, reads with the pitch up: TR old 45 s in 7 of 25,
    new never over 17 s; EN old 46–55 s in 6 of 9, new never over 21 s; same answer each time both read in the same moment.
    A hurt man found by it not seen live since (same flags, same rule)
  - [ ] Team talk by words in `match` (a terminal): coded, Faruk to try
- [ ] T219 Measured: a month of a season played by sentences only, TR + EN; every stuck place a tool bug
  - [x] TR: 19 Jul to 20 Aug 2028 (scn-season-lists): search, shortlist, bid, contract, sale, training, tactic, talks, press,
    a match played and two by result. About 50 tool bugs fixed, each seen live once or twice, not 3 times
  - [x] Sentences not understood are kept in `tests/nl/played/`, not chased one by one: they are for the T227 retrain
  - [x] EN: 14 Jul to 16 Aug 2029 (scn-window-offers, Den Bosch): offers, bids, squad numbers, a match played, three by result
  - [ ] One batch test list for the month's fixes (TR month's ~50 and the EN ones below), `tests/live`: each 3 times, TR + EN,
    read back, with the negative case. Without the game first, then one save, then one match a language
    - [x] round98 EN + TR 3/3 (a `term` step types at a real terminal; `FM_MARKS` says what it reads and ran): yes/no menus
      (a sentence, a number, a space are no answer), "[y/N]" (a sentence there drops the whole ask), a bid drawn up, a name
      of someone else's player, the squad list as a stop
    - [x] round100 EN + TR: menus of choices, a menu left, words a command does not take, a friendly picked by number, search with
      an offer drawn up, what cannot be undone asked, contract talks as a stop (3 times each);
      a message opened from any page, squad numbers as a stop, a trial offer's view (2 times each)
    - [x] Manual images with numbered menus: the squad list (picking, rules met), an offer edited and locked
    - [x] Contract talks left for another page: the game keeps them, terms and all (6/6, three pages); the session stops for them
      until gone on with or left (round100, 2 times each language)
    - [ ] Known only from the tool's own opening (no record in the game found): not after the session is closed, not for talks
      opened in the game's window or for another club's player
    - [x] round99 EN + TR (2 times each): in a match a mentality that waits for a break and is then read back, a shout and
      another page not taken while it waits, a man already on; match day's result by a sentence, the prompt past the match after
    - [ ] Match result asked while the event queue is held (1x EN, cleared and asked again): not brought about
    - [ ] Match day in Turkish: some ways to say the result are read right but asked first ("maçı direkt sonuca geç"); in the retrain
  - [ ] An answer to their negotiable offer (300K asked) came out agreed at 245K: which button did it was not seen. Now what is
    said is printed and the way out pressed only when it is the one answer; not tried live since
  - [ ] The game froze once (busy loop, 11 h open, memory swapped out) some minutes after the queue was cleared; not seen again
    after a restart, where the queue did not stick, so neither cause is shown
  - [ ] At the squad list stop "listeyi gönder", "send the list" go to the router (nothing wrong runs); in the retrain
  - [ ] A start sometimes takes about 5 minutes more (30 Nov): the game stays at 540 MB before its main menu, the save is not
    the slow part. Not seen since the Mac was restarted; cause not known
  - [ ] Cards (contract terms) take arrow keys only: a sentence leaves them
  - [ ] `players --view` lists the view menu's own actions (copy, rename, delete, export) and takes them: no identity found yet
  - [ ] A free-text question takes another sentence as its answer; told apart for a length, a position and a player's name (not seen live)
  - [ ] Word lists read the arguments (`Rules.cs`): measured 30 Nov, examples cannot replace them with today's data
    (right tool given, 252 held: lists 95%, nearest examples 72%, a plain classifier 76%). Next: many more examples per
    argument value, tool and argument learned together, a list deleted only where the model beats it
  - [ ] Once at match day the player search said "no such player" (3 later tries fine)

## Open

- [ ] T204 Clubs as an argument: `friendly` picks from the game's own list of opponents, not the league's
- [ ] T206 Nicknames for clubs ("cimbom" → the club's id)
- [ ] T208 Anthropic's own API (no key to test with); OpenAI-style providers only for now
- [ ] T209 A plan sometimes has a step for what already holds (shown as "already so", harmless)
- [ ] T211 Transfer and tactic advice from real match data
- [ ] T212 Personality setting
- [ ] T213 README demo

## Polish (before the release)

- [ ] T226 Windows: everything since v0.9.5 tried on Windows (`ask`, `plan`, memory, session stops, talking play), TR + EN
- [ ] T227 Release: notes since v0.9.5, a clean install test (curl + brew), the NL model released again if it changed
  - [x] Examples for the thin tools (30 Nov, `train/more.jsonl`, 2119): no training, `mpnet-l-q` as it is. Held it never saw (195):
    top-1 70.3 to 76.9, recall@3 82.8 to 91.4; final, once (146): 67.1 to 73.3, 79.4 to 85.7 (11 won, 2 lost); run without
    asking and wrong: 29 to 18 (held), 15 to 8 (final). Stop answers: 137 to 142 of 153, held 52 to 54 of 59
  - [x] With the new examples in: round100 EN + TR, 13 tests each, 2 times (nothing in the game's sentences changed for the worse)
  - [x] Retrained twice on them, not taken: `mpnet-p-e1-q` (1 epoch) 79.5 on held but 70.5 on final (`mpnet-l-q` 73.3; 10 won,
    14 lost; run without asking and wrong 13, was 8); 2 epochs hurt the lines and the stops; `mpnet-r-q` (1 epoch, all
    examples) 76.4 on held. Held and final are now used for choosing: a next model needs fresh sentences to be judged on
  - [x] `tests/nl/played/exam.jsonl`: 64 sentences not understood while playing, never taught: 39.1 to 68.8 top-1 (seen
    by the writer of the examples, so a little kind). Score: `nl-score.py --set played`
- [ ] T228 Docs: README and `docs/MANUAL.md` tell the talking play as it is now; every image refreshed with `tools/manual-shot.py`
