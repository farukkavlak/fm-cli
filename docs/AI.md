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

## Next (in this order)

- [ ] T231 A small local model picks among the game's choices: measured 3 Dec, FAILS the bar (kept for a later model)
  - Candidates: the 8 nearest by the game's own words (`paraphrase-multilingual-mpnet`, not the router's model); a save
    player named → only player choices, else only the team's. The right one among 8: T232 TR 14/20, EN 17/20; in-match tweaks
    (`2026-12-02-inmatch`) TR 11/24, EN 18/20
  - Picker (qwen2.5 3B, llama3.2 3B, qwen3 1.7B via Ollama): the right group first at best T232 TR 11/20, EN 14/20,
    in-match tweaks 5/24 and 4/20. Never says "none" (0/6 sentences that are no choice). 3–4.5 s with the game open (8 GB Mac)
  - Bar was: the one meant among those shown ≥80%, run unasked and wrong ~0, <2 s
  - [ ] Try again with a newer small model or the user's cloud key (smart mode)
  - Script: `~/.cache/fm-cli/genexp/llm2.py` (to move into `tools/` if it is used again)
- [ ] T235 Example sentences from several models (`tools/nl-gen.py`, checked by another model with `tools/nl-check.py`):
  4563 in `tests/nl/gen/fast.jsonl`; worse than the game's words for tweaks (not used there), better for instructions (T233)
  - [ ] Measured with `tools/nl-choices.py`, each choice given the same number of examples. Now (game words alone):
    T232 TR first 6, in 3 12/20; EN 8, 15/20. In-match tweaks TR 2, 8/24; EN 6, 14/20
  - [ ] Kept only if it beats the game's words alone there; never used as an exam
- [ ] T233 Instructions by the game's words, examples and the user's picks, in place of the phrase lists
  - [ ] `tactic pi` / `tactic instructions` values asked among the 3 nearest choices (from `/meanings`), like tweaks, the pick
    learned; `More…` lists the rest. Live TR + EN 2/2, but the right one among the 3 shown is weak
  - [ ] Still weak in TR (`tools/nl-instructions.py`, 18 sentences a language, right one in 3): router model with the shipped
    `instruction-answers.tsv` TR 7, EN 11; the general model (`paraphrase-multilingual-mpnet`, ~300 MB more) TR 10, EN 12.
    "Hrelja ceza sahasına daha fazla koşu atsın" is missed by every model. General model or the sentence left open: Faruk decides
  - [ ] The phrase lists (`TweakIds`, `PlayerInstructions`, `TeamInstructions`, terms…) stay until the new way beats them on
    the same tests, TR + EN (3 Dec: lists 5 of 34 right unasked, the reader about half among 3, always asked)
  - [ ] The tool for tactic sentences. 6 Dec: 2 generated sentences per team instruction choice and language
    (`tests/nl/train/gen-team.jsonl`, 296, from `tests/nl/gen/fast.jsonl`; there were 49 team instruction examples, 227
    tweak ones). Right first, with the game's state: Faruk's exam 83 → 88 of 100 (sure and wrong 1 → 0; used to choose,
    no longer fresh), tools 77 → 78 of 89, 2026-12-01 54 → 53 (sure and wrong 5 → 4), in-match 41 → 40 of 64 (tweak
    sentences now team instructions, also a change of the match), base held 87.3% → 87.1%, played unchanged.
    Left in Faruk's exam: the side to attack down (TR), a player moved to another place, a role taken for his instructions
- [ ] T236 Played by talking for 3–5 days (Faruk), every sentence logged (`~/.config/fm-cli/talk-log.jsonl`,
  `tools/talk-report.py`): then where it got stuck, read together; its sentences become the next exam
- Known sentences for the exam, not to be patched one by one: "koşar, bekin üstüne git", "conti stop overplaying it, release it
  early", "take your foot off the gas", "park the bus", "ücreti olsun", "let the assistant pick the squad list and send it"

## Open

- Seen 7 Dec, playing over MCP (save `oyun-7-aralik`):
  - [x] T237 Offer numbers: `offers` counts closed offers too (a refused contract is 1), the stop's table only answerable
    ones; and every answer shifts the rest. "3 accept" can take another offer. Numbers the same in both, held by the offer
  - [x] T238 Reject every offer, or every offer for one player, in one call (14 calls today)
  - [x] T239 A starter by first name: "Ali" is no slot when only one Ali starts (two in the squad); `Ali Yeşilyurt` works
  - [ ] T240 After the captain's talk the message stays open, the game waits for another answer; the tool said it closes
    - [x] No longer promised; at a talk's end a message still waiting is said (by the game's own blocking mark)
    - [ ] Seen live (needs an unhappy player's talk handed to the captain)
  - [ ] T241 `next` lists a retirement or a loan ending (three starters gone) as one more read line: say what touches the eleven
  - [x] T242 Docs: which terminals have 24-bit colour (iTerm2, Ghostty, VS Code, WezTerm; Apple Terminal before macOS 26
    not), in README and MANUAL; the live keys `p`, `k`, `d` in MANUAL; opencode v2 config (`mcp.servers`) next to Claude's
  - [ ] T243 A saved `pixel` radar in a terminal without 24-bit colour draws garbage: say so and name the styles that work
  - [ ] T244 MCP play has no live view: a read-only `fmcli watch` in a second terminal (match panel, else date and what waits).
    MCP stays one way to play beside the terminal, not the main one (Faruk, 7 Dec)
  - [x] T245 macOS 27 ships its own `fm` (Apple's Foundation Models CLI): the command is `fmcli` now (Faruk, 7 Dec);
    installs take an old `fm` of ours away. MCP tool names (`fm_*`) and `~/.config/fm-cli` stay
    - [ ] Two older manual images still show `fm` (another renderer, the command in the body too): `inbox/reply-done.png`,
      `squad/register-done.png`; draw again with `tools/manual-shot.py`

- [ ] T216 Transfers by talking: what is left
  - [ ] Attributes are read by the game's own names (a player's card, by number): "hızlı bir santrfor" is Pace ≥ 15.
    Words that are not the game's name are not read: EN "fast", "quick" (the game says Pace); TR "kafa topu" (Kafa Vuruşu)
  - [x] A player search by an attribute is the player search, offered first (not run unasked: TR ~0.73, EN ~0.54);
    a staff search ("kulübe yeni bir gözlemci bul") is not taken for one. Fresh exam 15 → 25 of 30
  - [x] Smart mode picks the player search for it: the cloud's answer was cut at 300 tokens (it spent them thinking,
    `finish_reason: length`, so no answer came); now 2000, and the player search's card names position and attributes.
    Tools exam with the cloud 78 → 82 of 89; held runs without a list 62 (56 right) → 69 (59 right)
- [x] T217 The week by talking: the match preparation
  - [x] "maç hazırlığını savunmaya odakla": `prep <session>` puts a session of the game's on the day before the next
    match (`NextFixture`), in that day's Match Preparation place (type 100–199); none or several there: asked
    (`--slot`). The sentence: looked at or set by example (`prep-answers.tsv`); the session asked between the nearest 3
    of the game's own names, Match Preparation ones first (their category known by a session's type on the calendar).
    Fresh exam `2026-12-06-prep.jsonl`: TR tool 12/13, a look never asks 4/4, session in the first 3: 7/9; EN with the
    right tool 2/2, 3/3. Live TR + EN 2/2
  - [x] The game's sessions read where none are kept: the week's editor opened once and left as it was; each session
    chosen there gives its type (100–199 Match Preparation, for every session, not only those on the calendar) and the
    game's description of it (~15 s, once per language)
  - [x] Ranked by name and description, with what every "set the preparation" sentence shares taken off the sentence
    (the defensive ones no longer come first for any sentence). 32 examples for the tool (TR + EN). Fresh exams, first
    3 asked: `prep` TR 7 → 9 of 9; `prep2` (TR, attacking) 4 → 8 of 12; `prep3` (EN) 4 → 5 of 7; sure and wrong 2 → 0.
    Base, played, tools exam and stop answers unchanged or up
  - [ ] Left: EN "drill our defensive shape before kick-off" still goes to the tactic; "maç öncesi hücum organizasyonuna
    çalışalım" is taken as a look; "maçtan önce penaltı çalışalım" / "work on penalties before the match" offer the
    penalty takers first (prep second, share 0.31)
- [ ] T219 A month played by sentences only, TR + EN: what is left
  - [ ] Bugs seen once, not brought about again: match result asked while the event queue is held; the game froze after 11 h;
    a start ~5 min slower; "no such player" at match day; "no message has '<subject>'" right after another reply
- [ ] T208 Anthropic's own API (no key to test with)
- [ ] T213 README demo

## Before the release

- [x] T228 README and `docs/MANUAL.md` tell the talking play as it is (Playing by talking); a session and a counter-offer image
  - [ ] An offered command's line says the game's data names in a Turkish game ("Tackling takım talimatını Get Stuck In
    yapar"), while what it ran says the game's words ("Top Kapma: Standart → Topa Dal")
- [ ] T227 Release notes since v0.9.5, a clean install test (curl + brew), the NL model released again if it changed
  - Model unchanged (`mpnet-l-q`). Retrained 5 Dec on dev + held + final + examples (`mpnet-s`), judged on
    `tests/nl/fresh/2026-12-05-tools.jsonl` (`tools/nl-fresh.py`): l-q 74/89, sure and wrong 4; 1 epoch 76, 5; 2 epochs
    80, 4, but TR 40 to 39 and the stop answers 143 to 138 of 153, 55 to 49 of 59, wrong answer 0 to 8. Not taken.
    A model for stops apart from the one for tools (~275 MB more) is untried

## Later (cloud mode only; Faruk, 4 Dec)

- [ ] T211 Transfer and tactic advice reasoned from real match data (needs a model; the game's own advice is `advice`, `tactic advice`)
- [ ] T212 Personality setting (the assistant's tone; no tone without a model)
