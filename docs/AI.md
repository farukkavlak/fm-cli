# AI

Playing by sentence (`fmcli <sentence>`) and the assistant. The one list of open work: tick a box in the commit that does it; what was done is in git.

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
    Enter takes the first offered, also when one is left (a tool the game refuses now is not offered); asked again if it cannot be taken back.
- Arguments (which instruction, tweak, term) are read by hand-written phrase lists (`Nl/Lexicons.cs`, `Nl/Rules.cs`, `Nl/*-answers.tsv`).
  Frozen: no new phrases. TR + EN only.
- The game's own choices, by id, with name, description, pros and cons in its language: `/meanings` (54 player instructions,
  101 team instruction options, 21 tweaks). Matched by a plain embedding model alone they are weak (3 Dec: tweaks 10/44 first, dribble 1/16).
- Names held by the game's ids, fuzzy (Turkish endings, typos), asked when two fit (`Nl/Assistant.Names.cs`, `Nl/NameFit.cs`).
- Learns from the user: the command picked from the options or a yes, a player picked between two; `fmcli learned`.
- Smart mode: a cloud model asked only when the router is not sure (`Nl/Cloud.cs`, `fmcli ai`).
- `fmcli ask` (read-only), `fmcli plan` (steps checked, run on a yes, read back), notes per save (`fmcli memory`, `fmcli remember`).
- Stops: `next` finds what the game waits for by identity and the session takes the next sentence as its answer first (`Core/Clock.cs`).
- Live tests: `tests/live/talking.toml`, `match-talk.toml`, `assistant.toml`.

## Safety

- Every tool is marked by what it does (`cli/fm/Core/Mcp.Tools.cs`): Read, Change (can be set back), Play (moves the game on),
  Weighty (cannot be taken back: money, contracts, people, saves, the job).
- A weighty call runs only on its own yes, from the CLI, MCP or a sentence. A chain that stops part way says what was done.
- Tests: `tests/FmCli.Tests/SafetyTests.cs`; live `tests/live/tool.toml` (T153).

## Next

- [ ] T241 `next` lists a retirement or a loan ending (three starters gone, 7 Dec) as one more read line: say what touches
  the eleven, by the message's kind
- [ ] T244 MCP play has no live view: a read-only `fmcli watch` in a second terminal (match panel, else date and what waits).
  MCP is one way to play beside the terminal, not the main one (Faruk, 7 Dec)
- [ ] T247 `actions Galatasaray` lists two clubs alike ("Galatasaray (Kulüp, TUR)" twice) and asks: the search's two
  rows of one club (or a club and its women's side) are not told apart; seen before T246 too
- [ ] T240 At a talk's end a message still waiting is said: not yet seen live (an unhappy player's talk handed to the captain)
- [ ] Two older manual images still show `fm` (another renderer, the command in the body too): `inbox/reply-done.png`,
  `squad/register-done.png`; draw again with `tools/manual-shot.py`
- [ ] An offered command's line says the game's data names in a Turkish game ("Tackling takım talimatını Get Stuck In
  yapar"), while what it ran says the game's words ("Top Kapma: Standart → Topa Dal")

## Talking play: what is left

- [ ] T233 Instructions by the game's words, examples and the user's picks, in place of the phrase lists
  - [ ] Values asked among the 3 nearest choices (from `/meanings`), the pick learned; `More…` lists the rest. The right one
    among the 3 is weak in TR (`tools/nl-instructions.py`: router TR 7, EN 11 of 18; the general model TR 10, EN 12)
  - [ ] The phrase lists (`TweakIds`, `PlayerInstructions`, `TeamInstructions`, terms…) stay until the new way beats them on
    the same tests, TR + EN
  - [ ] Left in Faruk's exam: the side to attack down (TR), a player moved to another place, a role taken for his instructions
- [ ] T235 Generated example sentences (`tools/nl-gen.py`, `tools/nl-check.py`, `tools/nl-choices.py`): kept only where they
  beat the game's words alone; never an exam
- [ ] T216 Attributes by words that are not the game's name: EN "fast", "quick" (Pace); TR "kafa topu" (Kafa Vuruşu)
- [ ] T217 EN "drill our defensive shape before kick-off" goes to the tactic; "maç öncesi hücum organizasyonuna çalışalım"
  is taken as a look; "maçtan önce penaltı çalışalım" offers the penalty takers first
- [ ] T219 Bugs seen once, not brought about again: match result asked while the event queue is held; the game froze after
  11 h; a start ~5 min slower; "no such player" at match day; "no message has '<subject>'" right after another reply
  (seen again 7 Dec: "Erdem geleceğini" not found, "Ahmet geleceğini" found)
- Sentences for the next exam, not to be patched one by one: "koşar, bekin üstüne git", "conti stop overplaying it, release
  it early", "take your foot off the gas", "park the bus", "ücreti olsun", "let the assistant pick the squad list and send it",
  "hepsini reddet", "Aliyi standart stoper yapalım", "taktik nasıl" (Faruk, 7 Dec: `tools/talk-report.py --since 2026-12-07`)
- Router model unchanged (`mpnet-l-q`); a retrain on 5 Dec lost the stop answers (143 → 138 of 153) and was not taken

## Later

- [ ] T208 Anthropic's own API (no key to test with)
- [ ] T213 README demo
- [ ] T231 A small local model picking among the game's choices failed the bar on 3 Dec (qwen2.5 3B, llama3.2 3B,
  qwen3 1.7B: right first 11–14 of 20, never "none", 3–4.5 s); try a newer one or smart mode
- [ ] T211 Transfer and tactic advice from real match data (cloud mode only; Faruk, 4 Dec)
- [ ] T212 The assistant's tone (cloud mode only)
