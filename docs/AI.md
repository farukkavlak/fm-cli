# AI

Playing by sentence (`fm <sentence>`) and the assistant. The one list of open work: tick a box in the commit that does it; what was done is in git.

## Rules

- A sentence that must be typed one way is a command, not natural language. No phrase or word lists for what a sentence means.
- A model only proposes. Our code checks, asks and runs.
- Facts and choices come from the game, by identity, in its language. Say what was checked.
- Every feature is a command first.
- Local and free by default. A cloud model is the user's choice, with the user's key.
- Any provider: one interface (OpenAI-compatible and others); the user picks the model.
- The assistant has no name in the app.
- Measured on sentences nobody tuned for (`tests/nl/fresh`, written before the change). One sentence passing proves nothing.

## Today

- Router: a fine-tuned multilingual embedding model (ONNX, 280 MB, ~5 ms), kNN vote, rules (`cli/fm/Nl/`, tests `tests/nl/`).
  - Picks the tool well. ≥80% sure: run it (asked first if it cannot be taken back). 50–80%: offer 3. Below: offer 5.
- Arguments (which instruction, tweak, term) are read by hand-written phrase lists (`Nl/Lexicons.cs`, `Nl/Rules.cs`, `Nl/*-answers.tsv`).
  Frozen: no new phrases. TR + EN only.
- The game's own choices, by id, with name, description, pros and cons in its language: `/meanings` (54 player instructions,
  101 team instruction options, 21 tweaks). Matched by a plain embedding model alone they are weak (3 Dec: tweaks 10/44 first, dribble 1/16).
- Names held by the game's ids, fuzzy (Turkish endings, typos), asked when two fit (`Nl/Assistant.Names.cs`, `Nl/NameFit.cs`).
- Learns from the user: the command picked from the options or a yes, a player picked between two; `fm learned`.
- Smart mode: a cloud model asked only when the router is not sure (`Nl/Cloud.cs`, `fm ai`).
- `fm ask` (read-only), `fm plan` (steps checked, run on a yes, read back), notes per save (`fm memory`, `fm remember`).
- Stops: `next` finds what the game waits for by identity and the session takes the next sentence as its answer first (`Core/Clock.cs`).
- Live tests: `tests/live/talking.toml`, `match-talk.toml`, `assistant.toml`.

## Safety

- Every tool is marked by what it does (`cli/fm/Core/Mcp.Tools.cs`): Read, Change (can be set back), Play (moves the game on),
  Weighty (cannot be taken back: money, contracts, people, saves, the job).
- A weighty call runs only on its own yes, from the CLI, MCP or a sentence. A chain that stops part way says what was done.
- Tests: `tests/FmCli.Tests/SafetyTests.cs`; live `tests/live/tool.toml` (T153).

## Next (in this order)

- [x] T230 The game's choices as the arguments: `/meanings` (176 choices by id, TR + EN, menu / game / tactics alike);
  the CLI reads it once per game language (`Nl.Meanings`), kept in `~/.config/fm-cli/meanings/<language>.json`
- [x] T232 Faruk's exam: 50 sentences, Turkish, with everyday English (`tests/nl/fresh/2026-12-03-faruk.tsv`), labelled before measuring
- [ ] T231 A small local model picks among the game's choices: measured 3 Dec, FAILS the bar (kept for a later model)
  - Candidates: the 8 nearest by the game's own words (`paraphrase-multilingual-mpnet`, not the router's model); a save
    player named → only player choices, else only the team's. The right one among 8: T232 TR 14/20, EN 17/20; in-match tweaks
    (`2026-12-02-inmatch`) TR 11/24, EN 18/20
  - Picker (qwen2.5 3B, llama3.2 3B, qwen3 1.7B via Ollama): the right group first at best T232 TR 11/20, EN 14/20,
    in-match tweaks 5/24 and 4/20. Never says "none" (0/6 sentences that are no choice). 3–4.5 s with the game open (8 GB Mac)
  - Bar was: the one meant among those shown ≥80%, run unasked and wrong ~0, <2 s
  - [ ] Try again with a newer small model or the user's cloud key (smart mode)
  - Script: `~/.cache/fm-cli/genexp/llm2.py` (to move into `tools/` if it is used again)
- [x] T234 The user's picks teach it: a tweak picked among the few shown is kept with the words it was read from (without the
  player's name), by the game's id, and comes first the next time; data, not code (`fm learned` shows and removes them).
  Live `tests/live/match-talk.toml` TR + EN 2/2; offline: the same words for another player too, other sentences unchanged
  - [ ] Instructions (`tactic pi`, `tactic instructions`) once their values are asked among a few shown (T233)
- [ ] T235 Example sentences from several models (`tools/nl-gen.py`, checked by another model with `tools/nl-check.py`)
  - [x] Every choice, 3 fast models (`FAST`), 5 choices a request, TR + EN: 4563 sentences in `tests/nl/gen/fast.jsonl` (3 Dec)
  - [x] Measured (general model, all choices, in 3): T232 TR 12 → 10, EN 15 → 12; in-match tweaks TR 8 → 8, EN 14 → 11.
    Worse for tweaks: not used there. Better for instructions only (T233)
  - [ ] Measured with `tools/nl-choices.py`, each choice given the same number of examples. Now (game words alone):
    T232 TR first 6, in 3 12/20; EN 8, 15/20. In-match tweaks TR 2, 8/24; EN 6, 14/20
  - [ ] Kept only if it beats the game's words alone there; never used as an exam
- [ ] T233 Instructions by the game's words, examples and the user's picks, in place of the phrase lists
  - [ ] `tactic pi` / `tactic instructions` values asked among the 3 nearest choices (from `/meanings`), like tweaks; the pick
    learned (T234). Written (`Nl.InstructionKinds`, numbers from `/meanings` mapped to the command's catalogue by id), not yet
    tried live. Offline on T232 with the game's words alone: the right one among those shown TR 4/20, EN 4/20 (router model)
  - [x] `instruction-answers.tsv` filled from T235 (3867 sentences, player and team instructions, both languages in one file).
    Measured as shipped (`tools/nl-instructions.py --examples cli/fm/Nl/instruction-answers.tsv`), router model, in 3:
    TR 3 → 7, EN 6 → 11 (/18)
  - [ ] Still weak in TR: if still weak, the general model (`paraphrase-multilingual-mpnet`,
    ~300 MB more) for this reader: Faruk decides
  - [x] Measured 3 Dec (`tools/nl-instructions.py`): 18 instruction sentences a language (T232 + the live one), right one
    among the 3 shown. Router model TR 3, EN 6; general model TR 5, EN 8; general with the game's descriptions TR 7, EN 9.
    Better, still under half: weakest on line height, tempo, passing length, holding a player back
  - [x] With the T235 examples beside the game's words (same tool, `--examples`): router TR 7, EN 9; general TR 10, EN 12.
    Next: ship them in `instruction-answers.tsv` for the router model (no download), then live T233 TR; the general model
    (best, ~300 MB): Faruk decides
  - [x] `tactic pi` offered settings the role shuts (Make More Runs for a Centre Forward): the shut ones are read for the group
    asked and refused by name, TR + EN 2/2
  - [x] Handed over by number (`tactic pi Hrelja #3 #22`, `tactic instructions #21 #1345339954`), as names differ by language
    and save ("Shots" / "Shooting"); both commands take `#n`. Read back TR + EN 2/2, an unknown number lists the options
  - [x] Live (`tests/live/squad.toml` T233): TR + EN 2/2 with `More…` (3 Dec). Before it, TR 0/1: the pick ran by number and was set, but the three shown for
    "Hrelja ceza sahasına daha fazla koşu atsın" held no Forward Runs (Dribble More, Shoot Less, Shoot More): understanding,
    left to T235 or the general model. With the shipped examples (3 Dec) still TR 0/1: no model reaches this sentence offline
    either (router: Dribble More, Shoot Less, Shoot More; general: box sides). Examples with the generator's names taken out:
    TR same, EN 11 → 8, not kept. 1324 more TR sentences from two strong models (`deepseek-v4-pro`, `qwen4-max`,
    `tests/nl/gen/strong-tr.jsonl`, no exam copy): TR still 7/18, the runs sentence still missed, not kept.
    The router model's limit for this reader; next is the general model (Faruk decides) or the sentence left open
  - [x] `More…` after the few shown (instructions and tweaks): the rest of the kind, instructions in the game's order; a pick
    there is learned like one of the few, so the same words show it first next time. Any of them also taken by its id at the
    first menu. Live T233 (picked by id, then first by itself) TR + EN 2/2; `More…` row, a pick there, and leaving it TR + EN 1/1
  - [x] Each phrase list (`TweakIds`, `PlayerInstructions`, `TeamInstructions`, terms…) goes only where the new way beats it
    on the same tests, TR + EN. Measured 3 Dec (T232's 34 instruction sentences, `fm __route --model`): the lists answer 6,
    5 right and nothing asked (wrong: "topu kaybedince hemen pres" → Trigger Press, not counter-press); the reader has the
    right one among 3 for about half, always asked. The lists stay
  - [ ] 10 of those 34 go to a wrong command (`table`, `contract`, `role`, `match`, `shout`, `opposition`, `player`, or `pi` for
    a team instruction). The tool choice for tactic sentences is the larger gap (a round of its own)
- [ ] T236 Played by talking for 3–5 days (Faruk), every sentence logged: then where it got stuck, read together
  - [x] `~/.config/fm-cli/talk-log.jsonl`: time, in a match, the sentence, what was read (calls, options, near values), picks,
    each command with its code and the start of its answer; the test tool's sentences kept apart; `tools/talk-report.py`
  - [ ] The days played, then the report read together; its sentences become the next exam
- Known sentences for the exam, not to be patched one by one: "koşar, bekin üstüne git", "conti stop overplaying it, release it
  early", "take your foot off the gas", "park the bus", "ücreti olsun", "let the assistant pick the squad list and send it"

## Open

- [ ] T216 Transfers by talking: find ("sol bek ara, 23 yaş altı, 2 milyona kadar"), shortlist, bid, haggle, sell
  - [x] Offline (3 Dec, `fm __route --model`): find with position, age and value, shortlist, bid, raise, sell, list, offers:
    right command and arguments, TR + EN
  - [x] "X'in kulübüyle pazarlık yap": a suffix after an apostrophe ends the name, and "kulüp"/"club"/"takımı" forms are
    never a name (was: name "kulubu")
  - [x] The rules' one call with a cue of its own (score 3+) goes first among those an unsure model offers. Held set, the
    right command first: 401 → 411 of 455 (threshold picked there); final set: 221 → 232 of 264.
    `tools/nl-offered.py` measures what is shown
  - [ ] Adding the rules' call when the model left it out ("haggle over X" offers sub, player, pi): final set +1 right,
    +4 of 43 chat sentences shown something. Not kept
  - [x] One held sentence no longer split: "… sonra kulübe genel bakış" was board request + player "kulube" (right by luck
    in the vote count, recall@3 held 95.9 → 95.7%); not tuned back, it is held
  - [ ] English "negotiate with X" reads near `contract` (a real double meaning): both shown. "negotiate with X's club"
    offers approach, offer, contract
  - [ ] "hızlı bir santrfor": the attribute is not read (no attribute words from the game yet)
  - [ ] "kiralık listesine koy": `listing` has no loan list; not read
  - [x] Live: the 7 earlier T216 talking tests (listing, bids, haggling, prices) TR + EN 3/3 after the router changes
  - [x] Live, the new search + shortlist test: the search runs, the length is asked, then the game asks which shortlist;
    added, read back, removed (4 Dec, TR + EN 2/2)
- [ ] T217 The week by talking: `tactic bench` not sure ("ferrari maça yedek başlasın" goes to `tactic player`)
  - [x] "yedek başlasın" is a bench cue, and the rules' pick goes first: bench, player, role offered (3 Dec, offline)
  - [x] Offline TR + EN: rest, lighter training, individual training, schedule, opponent, prep: right command
  - [x] Individual training focus by the game's own choices (Meanings kind `focus`): every player's
    `PossibleIndividualTrainingTypes`, held by `SortValue`, with its name and `ImportantAttributes` in the game's language.
    A name said is taken ("şut"); an attribute said asks between the focuses that train it ("bitiricilik"); a long word
    of a name asks ("orta" → Orta Yapma). The FM26 word list is gone (its "Finishing" is no FM27 focus)
  - [x] A focus's name differs by language ("Shots" read in a Turkish game, "Shooting" in an English one): held by its
    number, named at run time
  - [x] Live (4 Dec, `talking.toml`): focus said, read back, put back; an attribute's choice left, nothing changes. TR + EN 2/2
  - [ ] "maç hazırlığını savunmaya odakla": FM27 has no match focus to pick (`prep` says so); the preparation is the
    week's sessions. Not read as `schedule set` yet
  - [ ] Individual training position and role are still read from word lists (`TrainingPositions`, `TrainingRoles`); the
    game holds positions as flags (`PossibleTrainingPositions.Position`), not yet tied to their shown names
- [ ] T218 Match day by talking
  - [x] A player's own tweaks: set, read back, taken off and asked about in a match, TR + EN 3/3 (4 Dec); in a match the
    router puts `tweak` first for "turn off ease off for koşar" and "show koşar's tweaks"
  - [x] The talks at a terminal said in words (tunnel, walking out, half time, full time): EN 2/2, TR 1/2 (4 Dec);
    the full-time talk comes in LeaveMatch; the TR miss was an injury's who-comes-on menu the test had not answered
  - [ ] TR once more with that menu answered by the test
- [ ] T221 The game's own lines by words
  - [x] The dressing-room talk passed by unasked once (EN, 1 Dec): in 5 matches at a terminal (4 Dec) no talk was passed by
- [ ] T219 A month played by sentences only, TR + EN: what is left
  - [ ] Contract talks left for another page are known only from the tool's own opening
  - [ ] A free-text question's answer: 4 of 35 real names not in the save read as a command
  - [ ] Bugs seen once, not brought about again: match result asked while the event queue is held; the game froze after 11 h;
    a start ~5 min slower; "no such player" at match day; "no message has '<subject>'" right after another reply
- [x] T223 Readable output: `health` injured and tired tables seen live TR + EN (4 Dec); the manual image shot again
- [ ] T229 The split rule counted again on sentences it has not seen; `captains` answering the game's "are you sure" itself (Faruk decides)
  - [x] Counted on T232 (100 sentences, in a match, 3 Dec): 6 split, 5 with a wrong part, all from a reason after a comma
    and a word taken for a name ("artırın", "dont", "önde", "percent"). Reads only, or asked first: none ran unasked
  - [x] An unsure model no longer lets a split pass unchecked: each part has to be near its own call. On T232: 3 of the
    wrong splits now offer instructions / tweaks; 2 went to commands a match refuses anyway. Base set unchanged
    (multi 46.4%), held and final shown unchanged
  - [x] Words taken for a name ("dont", "önde", "percent"): a name alone as a whole cue (`#name`) counts only with an uncommon
    word or a save player's. T232 splits 6 → 1; recall@3 held 95.7 → 95.9%, final 91.8 → 92.2%; top-1 and shown unchanged
  - [ ] "artırın" (an imperative, not a common word) still reads as a name
- [ ] T206 Club nicknames fans use that the game does not have ("cimbom")
  - [x] `learned nick <name> <club>`: the user's own name for a club of the save, kept by the club's id; sentences take it
    with an ending ("fındıkçılarınkine bakalım"). A club the save does not know is refused. Live TR + EN 2/2 (talking.toml)
  - [ ] Clubs the session knows only: ours, the fixtures', the offers', the shortlist's; any other club is not found yet
- [ ] T208 Anthropic's own API (no key to test with)
- [ ] T209 A plan sometimes has a step for what already holds (shown as "already so")
- [ ] T211 Transfer and tactic advice from real match data
- [ ] T212 Personality setting
- [ ] T213 README demo

## Before the release

- [ ] T226 Windows: everything since v0.9.5 (`ask`, `plan`, memory, stops, talking play), TR + EN
- [ ] T228 README and `docs/MANUAL.md` tell the talking play as it is; images refreshed (`tools/manual-shot.py`); a counter-offer image
- [ ] T227 Release notes since v0.9.5, a clean install test (curl + brew), the NL model released again if it changed
