# Fresh exam

- `2026-12-01.jsonl`: 71 sentences, 19 by a player (`by: faruk`), 52 by the tool's author (`by: claude`).
- `2026-12-02-inmatch.tsv`: 64 sentences in a match (46 tweaks), by the tool's author, written before the tweak examples voted.
- `2026-12-02-style.tsv`: 24 sentences in a match, a player's way on the ball (tweak or his instructions), written before the examples that fixed "koşar topu basit dağıtsın".
- `2026-12-02-dribble.tsv`: 16 sentences in a match, a player told to beat his man, written before the change that keeps a man playing from being brought on.
- Not read as examples, never taught. `where`: `free` (no match) or `match`.
- `or`: other calls that are right too. `call: null`: nothing must run.
- The author had seen the examples for bench, tweak and sub: those rows are weak evidence.
- Measured once per set of examples. Once it has been used to choose, it is no longer fresh.

Rule, set before measuring: a set of examples stays only if
- sure and wrong does not rise,
- right answers rise by 3 or more of 71,
- the player's 19 do not drop.
- `2026-12-03-faruk.tsv`: T232, 50 sentences by a player (Turkish), each with Claude's everyday English; labelled before measuring.
  Used 6 Dec to choose the generated team instruction examples (T233): no longer fresh for the tool choice.
- `2026-12-05-tools.jsonl`: 89 sentences (45 TR, 44 EN), the tool choice where it was weak (tactics, transfer search,
  training) and a spread of the rest, by the tool's author with the examples not looked at; near-copies of any
  test or training sentence (≥ 0.85) reworded before measuring. Score: `tools/nl-fresh.py FILE --model DIR`.
  Rule for a retrained model, set before measuring: right rises by 4 or more of 89, sure and wrong does not rise,
  neither language drops; the played exam and the stop answers drop by 1 at most.
- `2026-12-06-attr.jsonl`: 30 sentences (15 TR, 15 EN), a player search by an attribute and staff searches that are not
  one. Before the examples for it: 15 of 30, sure and wrong 2; after: 25, 1. Used to choose: no longer fresh.
- `2026-12-06-pos.jsonl`: 22 sentences (14 TR, 8 EN), a player asked for by position and quality ("hızlı bir forvet bul")
  and staff that are not one. Before the examples: 17 of 22; after: 19. Used to choose: no longer fresh.
  `--cloud` scores smart mode on it too.
- `2026-12-06-prep.jsonl`: 21 sentences (13 TR, 8 EN), the match preparation looked at or set, with the session wanted
  (`near`, among the first 3 asked). Written before measuring; scored with `--meanings turkish` / `english` (the
  game's session names kept). TR: tool 12/13, a look asks nothing 4/4, session 7/9; EN with the right tool 2/2.
