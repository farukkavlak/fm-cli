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
  - ≥80% sure: run it (asked first if it cannot be taken back). A sentence cut in two, with a part not sure and something that changes the game: shown and asked first. 50–80%: offer 3. Below: offer 5.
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
  - [ ] Team talks and the tunnel interview in `match` (a terminal), by words: said live by a sentence, the line as the game took it
    (2 Dec by hand, EN + TR 2/2; a question there sends nothing). A sentence two lines fit is asked between. Not seen: half time, the end
  - [ ] The dressing-room talk once passed by unasked (EN, 1 Dec): the lines and the buttons were two reads, the screen drawn in
    between. Brought about by a forced empty read, EN + TR: before, passed; now, asked. The one seen was not watched itself
- [ ] T223 Readable output: find the outputs that read better as a table or with dividers, then do them in one round
  - [ ] `health` injured and tired tables not seen live (no injured or tired player in the scenario)
  - Left as they are: label/value blocks (`board`, `club`, `finances`, `supporters`, `facilities`) read fine;
    at 80 columns a long game sentence wraps without its indent
- [ ] T216 Transfers by talking: find ("sol bek ara, 23 yaş altı, 2 milyona kadar"), shortlist, bid, haggle, sell
  - [ ] The model reads English "negotiate with X over Y" near `contract` (a real double meaning): the list shows both
- [ ] T217 The week by talking: training, intensity, the tactic and roles, who plays
  - [ ] `fm_tactic_bench` is not sure ("ferrari maça yedek başlasın" is `tactic player`). 82 + 12 examples tried and taken out:
    the fresh exam went 53 → 54 right of 71, sure and wrong 8 → 8 (82) and 9 (94); the rule asked for 3 more right
- [ ] T218 Match day by talking: the XI and tactic asked, the match played, shouts, subs and tweaks in it, half time and the end told
  - [ ] A tweak in words the list does not know is asked between the three nearest by examples, never set unasked (round109,
    round115). The tweak examples also vote for `fm_tweak`. Fresh in-match exam (`tests/nl/fresh/2026-12-02-inmatch.tsv`, 46 tweaks):
    the tweak tool first 21 → 25, another tool run or read 6 → 3; of its 18 other lines none changed. Main set top-1 88.7 → 88.5%,
    none 96.0 → 95.6% (out of a match the tweak is shut). A player's tweak with his name: the save's name stood in for the model's
    kept the other words folded ("agirdan alsin"); now as typed, and a player's own tweak examples also stand with a taught name.
    In-match exam 24 → 26 tweak first, another tool run 3 → 4 ("koşar topu basit dağıtsın" runs `tactic pi`); tweak exam (54) 37 → 43,
    run elsewhere 5 → 3; 286 noisy sentences with a name, TR 191 → 196 right, sure and wrong 7 → 8; main set the same.
    round118 TR + EN 2/2. Still first elsewhere: "koşar, take your foot off the gas" (a sub 52%, the tweak 34%), "park the bus"
    (a sub, the tweak now second)
  - [x] "koşar take on your man" said of a man playing is no sub: a sub bringing on one of our eleven (by the match tactic's
    ids) is shut, the rest asked; "take him on", "bire bir", "çalımla" fill Dribble More. Fresh exam `2026-12-02-dribble.tsv`
    (16): run unasked and wrong 5 → 1, right tool offered first 6 → 12; style exam wrong 5 → 4; main set the same.
    round121 TR + EN 2/2, a man on the bench still a sub
  - [x] "conti, take the full back on": a save player's name alone before or after a comma is the man spoken to, not a split
    with a look at his page. A vote for several calls was not shut in a match, so "koşar bire bire gir" brought a man playing
    on unasked: it is shut when one of the rules' calls is. "take the full back on" fills Dribble More. Dribble exam wrong unasked 1 → 0, style the same, base and
    expanded sets the same (with and without the save's names, in a match too). round122 TR + EN 2/2.
    Left: "koşar, bekin üstüne git" offers a sub first; "conti stop overplaying it, release it early" reads his page and
    asks to release him
  - [ ] A player's own tweaks by a sentence (`PlayerTweakIds`, the game's ids; `/tweaks?names=1` names them in the game's language).
    round97, 29 Nov, `FM_AI_OFF=1`: TR 3/3, but reps 2–3 ran what rep 1's Enter had taught, and the read counts a waiting change
    as on (rep 3's was still waiting after 60 s, cause not known). EN failed: "tell koşar to ease off" set it, "turn off ease off
    for koşar" listed `tactic player` first (51%, `tweak` 42%). A question about his tweaks goes to `training` (TR) or `player`
    (EN), changes nothing. Next: the T227 retrain (fm-round now starts each try with nothing learned and the cloud model off)
- [ ] T219 Measured: a month of a season played by sentences only, TR + EN; every stuck place a tool bug
  (both months played; rounds 98–100 test the fixes)
  - [ ] Contract talks left for another page are known only from the tool's own opening (no record in the game found): not after
    the session is closed, not for talks opened in the game's window or for another club's player
  - [ ] Match result asked while the event queue is held (1x EN, cleared and asked again): not brought about
  - [ ] Match day's sentences: 28 more examples tried and taken out (36 fresh sentences 27 → 28, the rule asked for two more).
    A word for a place in a sentence of its own ("ilk on biri göster", "son maçın sonucu neydi") is no answer now: 27 → 30 (round112, EN + TR 2/2)
  - [ ] The game froze once (busy loop, 11 h open, memory swapped out) some minutes after the queue was cleared; not seen again
    after a restart, where the queue did not stick, so neither cause is shown
  - [ ] The squad list sent by a sentence: "send the list", "listeyi gönder" are asked first and sent (round107, EN + TR 2/2, a no
    sends nothing; the game's wait for it read as over). The list reader is now examples beside the word list (41 sentences: 16 → 29
    right, the code changed while looking at them: a fresh count is needed). A send verb in the negative or
    "don't" / "not yet" / "hold off" holds the send back ("kadro listesini gönderme daha": the list shown, nothing asked or sent;
    round116, EN + TR 2/2); its numbers no longer guess "dont" as a player. "gönderme zamanı" (a noun) shows the list only.
    "let the assistant pick the squad list and send it" is read as auto only
  - [ ] A start sometimes takes about 5 minutes more (30 Nov): the game stays at 540 MB before its main menu, the save is not
    the slow part. Not seen since the Mac was restarted; cause not known
  - [ ] A sentence with an amount at a contract's terms: the term among those with an amount, shown with it and set on a yes (round111,
    TR + EN 2/2, a no sets nothing). Of 37 fresh sentences 24 find or ask the term (`tests/nl/lines/terms.tsv`), the rest are refused.
    A transfer offer's card the same (round113, TR + EN 2/2). "raise it by 5K": the amount, it added and it taken off are shown with
    what the term becomes, the nearest way first (45 fresh sentences: the one meant first for 34, without the model 18; the model is
    never sure enough to take it alone). A choice by its words ("3 yıl olsun") is that term's choice on a yes, not a row's number.
    A word only one term's name has ("gol") is asked beside the model's term (37 sentences: 20 → 21 right, wrong 4 → 3, seen before).
    round114 TR + EN 2/2 each, "none" / a no sets nothing. "ücreti olsun" still goes to Appearance Fee
  - [ ] A free-text question takes another sentence as its answer: told apart for a length, a position and a player's name (round108,
    TR + EN 2/2: two words of a command, no name of the save, are the next line; 4 of 35 real names not in the save read as a command)
  - [ ] Word lists read the arguments (`Rules.cs`): measured 30 Nov, examples cannot replace them with today's data
    (right tool given, 252 held: lists 95%, nearest examples 72%, a plain classifier 76%). Next: many more examples per
    argument value, tool and argument learned together, a list deleted only where the model beats it
  - [ ] Once at match day the player search said "no such player" (3 later tries fine)
  - [ ] A reply sent just after another reply once said "no message has '<subject>'" (EN, 1 Dec); the next try found it; 40 messages opened one after
    another did not bring it about (2 Dec, opened only, none answered)

## Open

- [ ] T206 Nicknames for clubs: the game's own, for clubs of the season and of the offers (round101); others, and what fans
  say but the game does not have ("cimbom"), are not known
- [ ] T208 Anthropic's own API (no key to test with); OpenAI-style providers only for now
- [ ] T209 A plan sometimes has a step for what already holds (shown as "already so", harmless)
- [ ] T211 Transfer and tactic advice from real match data
- [ ] T212 Personality setting
- [ ] T213 README demo

## Polish (before the release)

- [ ] T226 Windows: everything since v0.9.5 tried on Windows (`ask`, `plan`, memory, session stops, talking play), TR + EN
- [ ] T227 Release: notes since v0.9.5, a clean install test (curl + brew), the NL model released again if it changed
  (it did not: two retrains were worse on final, `mpnet-l-q` stays)
- [ ] T229 A fresh exam before any next examples or retrain (`tests/nl/fresh`; that of 1 Dec has been used: 71 sentences)
  - [ ] Sure and wrong, left after the split rule (round106, EN + TR): "kaptan kim olsun sence" asks who (round110, TR + EN 2/2;
    "bence kaptan bekir olsun" is Bekir). To decide (Faruk): `captains` answers the game's own "are you sure" itself. Only reads: "kadroda kimler var bi bakayım"
    is `doctor`, "sence messi mi ronaldo mu" `compare`
  - [ ] The split rule was chosen on 13-multi (25 wrong splits that change the game: 4 run unasked, 5 of 76 right ones asked;
    in a match 8 of 76): count it again on sentences it has not seen
- [ ] T228 Docs: README and `docs/MANUAL.md` tell the talking play as it is now; every image refreshed with `tools/manual-shot.py`
  - [ ] No image of a club's counter-offer (its card, then the stop) in `docs/MANUAL.md`
