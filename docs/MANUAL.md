# fm-cli manual

The main workflows, with screenshots. Every command: `fmcli help`.

- The game stays open in the background; `fmcli` reads its data and sends its events.
- Screenshots are mostly from a Turkish game: labels follow the game's language.

## 1. Start and status

```bash
fmcli start          # launch the game, load the last save, enter a session
fmcli status         # date, next match, what is waiting
fmcli todo           # what wants doing now, each with its command (yapilacaklar)
fmcli next           # continue; stops at a real blocker
fmcli next --until match    # on to match day (or the first thing that wants an answer)
fmcli go             # the same in two letters (macgunu in Turkish)
fmcli holiday week|month|match   # the assistant runs the club until then
fmcli continue       # load the last save in the open game
fmcli stop [--save|--no-save]    # close the game; asks about saving first
```

![fmcli status](manual/img/start/status.png)

- `start` and `load` say which stage the game is in while they wait (its process, the plugin, the main menu, the save) and, at a terminal, the time so far.
- `status` names injured players when the match is today or tomorrow: the picked ones when the tactics screen is up, otherwise the squad's.
- `next` stops for an unanswered message, a press conference, match day, or a question after a match.
- With the game's "Read Messages" setting, `next` first opens the unread messages, oldest first, as the game does.
- `inbox --read-all` marks every message read at once.

### Help

- `help`: one line a group, the five commands used most. `help <group>`: that group's commands and options. `help <command>` or `<command> ?`: one command. `help --all`: everything (also what a pipe or script gets).
- Groups, and where they are in this manual:
  - `start`: start, save, move on, inbox (§1, §2, §10)
  - `squad`: the squad and its players (§3, §4)
  - `match`: tactics, match day, competitions (§5, §6, §7)
  - `transfers`: transfers, scouting, contracts (§8)
  - `training`: training (§5)
  - `club`: the club, staff and board (§9)
  - `settings`: settings, language, output (§10, §11)
  - `tools`: the game's screen by hand (§12, §13)
- Group words in Turkish work too: `kadro`, `mac`, `antrenman`, `kulup` …

### The session

- `fmcli` alone (or `fmcli start`) opens the `fm›` prompt: commands without `fmcli`, until `quit` or ctrl-D.
- The first session on a terminal shows six lines on typing, tab, the arrows and `?`; once only (`~/.config/fm-cli/welcomed`).
- The prompt says where things stand: `23 Ekim · maç 2 gün sonra · 1 cevap bekliyor fm›` (the date, days to the next match, priority messages still to answer). Read from the data tree after a command that moved the clock or answered something; no page is opened.
- When a week of game days has gone by since the last save it saw, the prompt says so (`· 10 gündür kaydedilmedi`); it never saves. A save is seen by the newest file in the save folder (by hand or automatic) or a load; one made before the tool saw any is not counted.
- Up/down: the lines typed before, kept between sessions (`~/.config/fm-cli/history`, last 500).
- Ctrl-R: search them; type part of a line, ctrl-R again for an older one, enter runs it, esc or an arrow keeps it to edit, ctrl-G gives the line back.
- A number alone picks a row of the list shown last, by the number in its # column: after `inbox`, `3` is `reply 3`; after `players` or `search`, that row's player; after `squad`, the player wearing that shirt number. Players are opened by the game's id. It says which list it took; any other command forgets the list.
- Tab: a command, its sub-commands (`scout new`, `tactic role`, `schedule paste`) and options; after `player`, `contract`, `compare` … our players, by any part of the name (`camp` → `"Àlex Campos"`); our competitions after `table`, `stages`, `league`; our staff after `coaches`, `staff fire`, `--coach`, `--by`; the last `inbox`'s numbers after `reply`. Tab twice lists the choices.
- After a command that moves the clock (`next`, `holiday`, `match` …): the new messages (5, then how many more) and who got injured, came back, joined or left. Read without opening a page; nothing when the clock stood still or a save was loaded.
- A read asked again while the game's clock stands still (`squad`, `player`, `table`, `health` …) is answered from the last time, in the session and over MCP: `squad` 6 s, then 0.3 s. Any command that may change the game forgets them; `--fresh` reads again.
- ctrl-C drops the line (or stops a running command, not the session); ctrl-A/E, ctrl-W, ctrl-U/K and alt-arrows edit as in a shell.

### Stops

- Where `next` stops, the session says what waits and its answers, numbered: offers, a message, the press, a talk, the vision meeting, the set piece wizard, match day (play, or straight to the result).
- Offers come one line each; a number picks one and puts its own answers (see, accept, stall when the game gives it, reject). `offers <#>` does the same outside the session.
- A number answers. So does typing the command (`offers 1 reject`) or a sentence.
- `offers <#>` is the number as last shown (by `offers` or the stop's table), kept while other offers are answered.
- A sentence is held to the stop's answers first, in Turkish or English:
  - its place in the list: `ikincisi`, `the last one`, `5'i beklet`;
  - what to do: `kabul et`, `reddet`, `beklet`, `teklife bak`, `maçı izle`, `direkt sonuç`, `devam`;
  - what the game shows it is about: `fenerin teklifini beklet` picks that offer and stalls it in one line.
  - What to do is read by the language model, not by a word list: other ways of saying it, endings and typos work too.
  - Not sure what was meant: the answer is shown and runs on a yes. Two as good (one player, two clubs) are asked between.
  - A question or a sentence about something else goes to the router; the stop waits.
- A message opened, or a conversation (a press conference, a talk with a player), puts the game's own lines as the stop:
  - a number says one; so does a sentence in your own words: `kin beslemiyorum` finds "… hiçbir şekilde kin beslemem";
  - the model holds the sentence against what each line says, and your words found in a line count too;
  - a line clearly nearest is said; one less sure, or a message's answer, is shown and said on a yes; a few as near are asked between;
  - each line said brings the next question's lines, until the talk is over.
- A question in between (`rakip kim`, `kim sakat`) is answered and the stop waits; its answers stay on the numbers, unless the question showed a list of its own.
- After `next --until match` (`maça kadar ilerle`) an answered stop goes on to the match by itself; match day ends it.
- After a plain `next` an answered stop is read again, nothing pressed: the other offers come back as the stop; a game left free moves no day.
- Anything weighty (accept, reject, sell) still asks for a yes.
- `next --json` gives the stop too: `Stop.Kind`, `Stop.About`, `Stop.Answers[].Command`.

![a stop in the session](manual/img/start/stop.png)

### Playing by talking

- `fmcli` opens the session; a whole season can be played in sentences, Turkish or English. No key and no cloud: the
  language model runs on this computer.
- What you can say, by part of the week (each one from the live tests):
  - Moving on: `devam edelim`, `maça kadar ilerle` / `carry on`; at a stop a number or a sentence answers (see Stops).
  - Looking: `kimler sakat`, `son maçın sonucu neydi`, `mentalitemiz ne` / `who is injured`, `what was our last result`.
  - Squad: `<player> kaptan olsun`, `<player> çıksın <player> girsin` / `make <player> captain`.
  - Training: `herkes yarım yoğunlukta çalışsın`, `<player> bireysel antrenmanda stoper olarak çalışsın`,
    `<player> toplara plase vurmayı öğrensin`, `maç hazırlığını savunmaya odakla` /
    `everyone on half intensity`, `focus the match prep on defending`.
  - Tactics: `daha sert müdahale edelim`, `<player> iki yönlü orta saha oynasın` / `tackle harder`,
    `DML should be a dropping defensive midfielder out of possession`.
  - Transfers: `sol bek ara, 23 yaş altı, 2 milyona kadar`, `Zedadka için 150 bin teklif hazırla`, `gönder gitsin`,
    `Samsunspor ile Baray için 60 bine pazarlık yap`, `<player> 2,5 milyona satış listesine koy`.
  - Match: `direkt sonucu göster`; during it `hücuma geç`, `sakin olun diye bağır`, `tell koşar to ease off`.
- Not sure: it shows the command and what it would do, and asks; Enter takes the first, also when only one is shown.
- Anything that cannot be taken back asks for a yes; `göndermeden` / `don't send` only shows an offer.
- Weaker today:
  - Tactics: the command is mostly right; which instruction or value is often asked between three.
  - An attribute in words the game does not use (`fast` for Pace, `kafa topu` for Heading) is not read.
  - Smart mode (below) is asked where the router is not sure, if you set one up.

![playing by talking: a look, a team instruction and a counter-offer, in sentences](manual/img/ask/talking.png)

### Asking in a sentence

- Turkish or English: `önümüzdeki maç ne zaman`, `rinaldiyi sat`, `who is injured`.
- The command it became is shown, then runs.
- Not sure: it offers 3–5 commands, each with a short line of what that call would do.
  - A number picks one; Enter takes the first, also when only one is shown (a yes is still asked for anything that cannot be undone).
  - `0`: none of them; type the command you meant. It runs and is learned for the sentence.
- Missing details are asked (`maça çık` asks how).
  - A player not named (`put him on the transfer list`, `teklifi gönder`) is asked with the one last named: `(Enter: Bekir Karadeniz)`.
- Anything that spends, signs, sells or cannot be undone runs only on a yes.
- One word, a command's name first, or `--options`: it stays a command.
- The model (~290 MB) comes with `fmcli doctor --install`. The first sentence takes ~30 s.

![a sentence the model is not sure of](manual/img/ask/options.png)

- What you pick from the list is learned: the same sentence, or one close to it, then runs that command.
- A pick put right by the next command (another of the offered ones) is forgotten.
- The command is learned, and a tweak or an instruction picked from the few shown: the same words again show it first.
  - The one meant not among them: `More…` opens the rest (all the player's instructions, in the game's order). A pick there is learned too.
- Names and numbers are read again every time.
- A player picked between two with one name is remembered, while he is in the save.
- `fmcli learned` lists what was learned; `fmcli learned delete 2` (or `all`) forgets it.
- `fmcli learned nick cimbom Galatasaray`: your own name for any club of the save, found by the game's search (two of one name: asked, or `Galatasaray (Süper Lig)`). Sentences then take it: `cimbomun teklifine bakalım`.
- Every sentence and what came of it (what was read, what you picked, what ran and the start of its answer) is kept on
  this computer in `~/.config/fm-cli/talk-log.jsonl`; `FM_TALK_LOG=off` keeps none. `tools/talk-report.py` sums it up.

![what was learned](manual/img/ask/learned.png)

### Smart mode

- Off by default: sentences stay on this computer.
- With a cloud model set up, a sentence the router is not sure of is sent to it (your key, your provider).
- It agrees with the router: the command runs (a yes first if it changes the game). It picks another: that one comes first in the list, marked `ai`.
- Names and numbers are taken only from what you typed; a yes is always yours.

```bash
fmcli ai set https://opencode.ai/zen/go claude-haiku-5-5 --key <key> --header "x-opencode-session: {session}"
fmcli ai test    # one question to check the URL, model and key
fmcli ai         # what is set up
fmcli ai off
```

Any OpenAI-style provider works (`<url>/v1/chat/completions`).

![a sentence the cloud model answered](manual/img/ask/smart.png)

### The assistant

- `fmcli ask <question>` answers from what it reads in the game, with the model set up by `fmcli ai set`.
- It only reads: it is offered the read commands, and each call is checked again before it runs.
- Under the answer: the commands it read. A name in the answer that nothing read holds is flagged.
- Asked to do something, it says what it read and the command that does it.
- The talk is kept for the save for two hours, so "his contract" means the player of the last answer. `fmcli ask --new …` starts a new one.
- Your question and what it reads (names, numbers) go to your provider.

```bash
fmcli ask "sakat var mı, kim yorgun?"
fmcli ask "onun sözleşmesi ne zaman bitiyor?"
fmcli ask --new "how many points do we have?"
```

![an answer from the assistant](manual/img/ask/assistant.png)

### Plans

- `fmcli plan <what to do>` reads the game and proposes the steps, each a command, with a read that checks it.
- Nothing runs before your yes. A step that cannot be taken back asks again; in a script it is not run.
- Each step is read before and after: ✓ done, = already so, ✗ not shown or failed. A step that did not hold stops the rest.
- Time, matches, talks and saves are never in a plan.
- `--dry` only shows the plan; `--yes` runs it without the question.

```bash
fmcli plan "yorgun oyuncuların antrenman yoğunluğunu yarıya indir"
fmcli plan --dry "set our two least fit players to half intensity"
```

![a plan run and read back](manual/img/ask/plan.png)

### Notes

- Notes are kept for the save (club and save), and `ask` and `plan` are given them.
- `fmcli remember <note>` keeps one; `--rule`, `--plan`, `--about` give its kind (a wish otherwise).
- Tell `ask` something to keep ("bundan sonra gençleri oynat, unutma"): it offers the note, kept only on your yes.
- A note is your word, not a fact: what it says of the game is read again. An answer that stands on one says so.
- Each note keeps its number. `fmcli memory` lists them; `fmcli memory fix 2 <note>`, `fmcli memory delete 2` (or `all`).
- Turkish: `fmcli hatırla …`, `fmcli hafıza`, `fmcli hafıza düzelt 2 …`, `fmcli hafıza sil 2`.

```bash
fmcli remember --rule "kaptanı satma"
fmcli memory
fmcli ask "kaptanı satabilir miyim?"
```

![notes kept for the save](manual/img/ask/memory.png)

### Language

The CLI follows the game's language. To use another language for the CLI alone:

```bash
fmcli lang english    # CLI text in English; the game's data keeps its own language
fmcli lang turkish
fmcli lang auto       # follow the game
FM_LANG=english fmcli status
```

Kept in `~/.config/fm-cli/language-choice`.

## 2. Inbox, replies and talks

```bash
fmcli inbox              # the newest 30 messages, and any older one awaiting an answer
fmcli inbox --all        # every message
fmcli inbox --tasks      # offers and registration messages on the Tasks tab
fmcli reply 4            # read message 4 and list its answers
fmcli reply 4 2          # answer it with choice 2
fmcli talk               # the open conversation: what was said and what can be said
```

![fmcli inbox](manual/img/inbox/inbox.png)

- At a terminal each day's messages come under a line with the day on it (the message's own date), unread marked ●, one awaiting an answer in red and first under its day. Each keeps its number, which is what `reply` takes. `--json` has each message's `Date`.

![fmcli inbox --tasks](manual/img/inbox/inbox-tasks.png)

- A message that needs an answer stops `next`.
- A message with no answer is read and closed.

![fmcli reply](manual/img/inbox/reply.png)

![fmcli reply, answered](manual/img/inbox/reply-done.png)

## 3. Squad

```bash
fmcli squad                 # position, age, status, wage, value
fmcli squad --fitness       # condition and match sharpness, most tired first
fmcli squad --morale        # morale, hierarchy and social groups
fmcli squad --stats         # apps, minutes, goals, assists, average rating, cards
fmcli squad --u19           # the youth sides
fmcli squad --views         # the table's own views
```

![fmcli squad](manual/img/squad/squad.png)

![fmcli squad --fitness](manual/img/squad/squad-fitness.png)

![fmcli squad --morale](manual/img/squad/squad-morale.png)

![fmcli squad --stats](manual/img/squad/squad-stats.png)

### Contracts, health and depth

```bash
fmcli contracts             # whose contract ends when, soonest first
fmcli contracts "A Player"
fmcli contracts --expiring  # the "contracts set to expire" message: each player's recommended action
fmcli contracts --expiring "A Player" 2   # that row's decision by its number (2: trigger the extension)
fmcli health                # injured, tired, low sharpness, highest injury risk
fmcli doctor                # what is wrong, with the command for each finding
fmcli depth                 # who can play each position, age profile
fmcli happiness             # morale and the reasons
fmcli progress              # who is improving or declining
```

![fmcli contracts](manual/img/squad/contracts.png)

![fmcli health](manual/img/squad/health.png)

![fmcli doctor](manual/img/squad/doctor.png)

![fmcli progress](manual/img/squad/progress.png)

## 4. Players

```bash
fmcli player "A Player"          # page: identity, contract, traits, attributes, positions
fmcli player "A Player" --report # scout report
fmcli player "A Player" --career # season by season
fmcli player "A Player" --matches
fmcli search "text"              # the game's search
fmcli compare "A Player" "B Player"
fmcli query "age<23 and potential>140" [--sort field] [--asc]
```

![fmcli player](manual/img/players/player.png)

![fmcli search](manual/img/players/search.png)

![fmcli player --career](manual/img/players/career.png)

## 5. Tactics and training

```bash
fmcli tactic                    # shape, style, mentality, roles, effectiveness
fmcli tactic pick               # let the game pick the eleven
fmcli tactic pick --youth       # youth players too, when the first team is short
fmcli tactic advice             # the assistant's evaluation of the tactic; also: xi, opposition
fmcli tactic role <position|player> [<role>] [--oop]   # a role by its name or the game's code (DeepLyingPlaymaker)
fmcli tactic player <position> <player>    # anyone; a starter named swaps places with the one there
fmcli tactic player <substitute> <player>  # swap a substitute (an injured one) for another
fmcli tactic player <position> --clear     # leave the position empty
fmcli tactic bench <player> [<who comes in>]  # a starter to the bench; who comes in is asked when not given
fmcli tactic instructions ["<instruction>" [<value>]]
fmcli tactic pi <position|player> ["<instruction>" [<value>]]
fmcli opposition [<player> <instruction>=<value>]
```

![fmcli tactic](manual/img/tactics/tactic.png)

```bash
fmcli training [<player>] [--focus ...] [--position ...] [--role ...] [--control player|month|all]
fmcli training <player> --report [--coach <name>]
fmcli training <player> --trait ["<trait>"]   # --json: what he can be taught, has, and whether one is worked on
fmcli training <player> --trait-remove "<trait>" | --trait-cancel
fmcli schedule                  # this week and next, three sessions a day
fmcli schedule --team "<team>"  # the same for the B team or the U19s; set, style, copy, paste, clear take --team too
fmcli schedule copy | paste | clear [this|<weeks ahead>]   # the week's own buttons (paste: within one team)
fmcli intensity                 # per-player intensity
fmcli intensity --all half      # every player whose intensity can be changed (no team-wide level in the game)
fmcli coaches                   # coaching assignments
fmcli prep --sessions           # match preparation sessions up to the next match
fmcli prep "Defensive Block"    # that session on the day before the next match (the place asked when unclear: --slot 1-3)
fmcli setpieces new             # set-piece routines
fmcli takers                    # set-piece takers
fmcli penalties                 # penalty order and rules
fmcli scout                     # scouting focuses; scout <#|name>: the players one found
fmcli scout teams               # team reports being prepared; top / cancel <#|team>
fmcli youth [candidates]        # academy and prospects; the year's intake
```

![fmcli schedule](manual/img/tactics/schedule.png)

![fmcli scout](manual/img/tactics/scout-focus.png)

![fmcli youth](manual/img/tactics/youth.png)

![fmcli youth candidates](manual/img/tactics/youth-candidates.png)

## 6. Match day

```bash
fmcli prep              # the next match on one screen: opponent, our side, injured, preparation sessions
fmcli match             # asks: watch in the terminal or instant result
fmcli match --play      # watch: commentary, goals, talks
fmcli match --instant   # leave it to the assistants
fmcli match --instant --pick   # the U19s play the same day: take their staff's suggested team
fmcli sub               # during a match: on the pitch and the bench
fmcli sub <off> <on>    # before a match: the same change to the starting eleven
fmcli shout [<x>]       # --action <code>: by the game's code, the same in every language
fmcli tweak [<x>] [--off]   # tactical tweaks: Take a Breather, Lock It Down…
fmcli tweak [<x>] --player <player>   # one player's tweaks
fmcli tweak --reset team|individual|all
fmcli pause             # during a match; fmcli resume goes on
fmcli skip              # skip the replay that is playing
fmcli dugout [apply | <no> <apply|dismiss>] [--yes]
fmcli report            # the last match: score, scorers, player of the match, stats
fmcli opponent          # the next opponent: form, formation, key players, news
```

- `tweak` lists the team's tweaks; `tweak <x>` puts one on, `--off` takes it off.
- The game applies it within seconds, or at the next break.
- Tweaks work after kick-off. `--player` and `--reset` need the match screen.
- `--player`: what the game offers that player; greyed ones cannot be put on.
- `--reset` also takes back changes still waiting.
- A goal with a change waiting: the game asks; `match` stops and says `dialog`.
- After `pause`, `match` carries on as `resume` does.
- `dugout apply` during play holds the match, takes the card, reads back what changed, then plays on.
- A card that would take a tweak off: the game asks first. Without `--yes` nothing is applied and the question is shown.

![Tactical tweaks of one player](manual/img/match/tweak.png)

`match --play` at a terminal draws a live panel: score, clock, radar, last events.
Scripts and MCP get plain lines.

- Keys: `p` pause / go on, `s` sub, `h` shout, `t` tactic, `d` the assistant's advice, `k` skip a replay, `v` view, `a` radar on/off, `r` radar style, `+`/`-` speed, `:` any command.
- At an injury stop it names the player and asks who comes on.
- The radar draws the ball and every player from the game's own simulation.
- Seven styles: `pixel`, `iso`, `raycast`, `voxel` (24-bit colour), `braille`, `colour`, `ascii` (any terminal).
- 24-bit colour: iTerm2, Ghostty, WezTerm, VS Code, Windows Terminal. macOS Terminal before macOS 26 has none: `r` goes through `braille`, `colour`, `ascii` there; a `pixel` kept from another terminal draws wrong, press `r`.
- `auto` (default): `pixel` with 24-bit colour, else `braille`.
- Too small a window: it says how much room it needs.
- No live possession or shots in a match; `report` has them after.

![fmcli match --play](manual/img/match/live-match.png)

The seven radar styles (`fmcli settings panel radar <style>` previews one):

| | |
|---|---|
| `pixel` ![pixel](manual/img/match/radar-pixel.png) | `iso` ![iso](manual/img/match/radar-iso.png) |
| `raycast` ![raycast](manual/img/match/radar-raycast.png) | `voxel` ![voxel](manual/img/match/radar-voxel.png) |
| `braille` ![braille](manual/img/match/radar-braille.png) | `colour` ![colour](manual/img/match/radar-colour.png) |
| `ascii` ![ascii](manual/img/match/radar-ascii.png) | |

Panel settings (`~/.config/fm-cli/panel.json`):

```bash
fmcli settings panel                              # show them
fmcli settings panel view key                     # full, key or score
fmcli settings panel pitch off events 5 colour off radar on
fmcli settings panel radar braille                # pixel, iso, raycast, voxel, braille, colour, ascii or auto; shows a preview
fmcli settings panel reset
```

![fmcli report](manual/img/match/report.png)

![fmcli opponent](manual/img/match/opponent.png)

## 7. League, fixtures and cups

```bash
fmcli table [competition]
fmcli fixtures [--all]
fmcli calendar [month] [--u19]
fmcli league [competition] [--stat <name>] [--teams] [--top <n>]
fmcli stages [competition] [stage] [--all] [--list]
```

![fmcli table](manual/img/league/table.png)

![fmcli fixtures](manual/img/league/fixtures.png)

![fmcli fixtures --all](manual/img/league/fixtures-all.png)

![fmcli calendar](manual/img/league/calendar.png)

![fmcli stages](manual/img/league/stages.png)

## 8. Transfers and contracts

```bash
fmcli targets [<position>] [--max-value <money>] [--age <range>]
fmcli players [--filter ...] [--view ...]
fmcli offer "<player>" [fee] [--term "Label=value"] [--loan] [--dry]
fmcli offer "<player>" --yes    # sends the offer on screen
fmcli offers                    # offers for our players, and our own bids
fmcli offers [<player>] reject --all --yes   # every waiting offer, or every one for that player
fmcli offer "<player> <club>" <fee> --yes [--negotiate]   # their offer back with our terms
fmcli propose "<player>" [fee] [--loan] [--yes]
fmcli listing "<player>" [--loan] [--off] [--status] [--price 2.5M]   # on the transfer list (--loan: the loan list), or off it; --price sets the asking price
fmcli release "<player>" [--free|--mutual] [--yes]
fmcli contract ["<player>"]     # talks: promises, then terms
fmcli contract "<player>" --next
fmcli contract "<player>" --sign --yes
fmcli contract "<player>" --agent
fmcli budget                    # transfer, wage and scouting budgets
```

- In a sentence: `Zedadka için 150 bin teklif hazırla` (`make a 150K bid for Zedadka`) prepares the bid and shows it; nothing is sent.
  - `send the offer` (`teklifi gönder`) sends it, after a yes.
  - `Samsunspor ile Baray için 60 bine pazarlık yap` talks their offer for our player over; the club's name tells several bids apart.
    With `göndermeden` (`don't send`) it is only shown.
  - `put him on the transfer list` (`bu oyuncu transfer listesine girsin`) takes the player last named (Enter).
- `listing` asks nothing: `--off` takes it back. `--price` is in the money the game shows; the price is read back from the player. `--loan` uses the window's loan tab (available for loan), read back the same way.

![a bid in a sentence](manual/img/transfers/bid-sentence.png)

![a counter-offer in a sentence, shown and not sent](manual/img/transfers/counter-offer.png)

![fmcli offer](manual/img/transfers/offer.png)

![fmcli offer, edited](manual/img/transfers/offer-edited.png)

![fmcli offer, locked terms](manual/img/transfers/offer-locked.png)

![fmcli contract, promises](manual/img/transfers/contract-promises.png)

![fmcli contract, terms](manual/img/transfers/contract-terms.png)

![fmcli contract, agent's answer](manual/img/transfers/contract-answer.png)

![fmcli budget](manual/img/transfers/budget.png)

### Registration and numbers

```bash
fmcli register [--in <player>] [--out <player>] [--auto] [--send]
fmcli numbers [<player> <no>] [--auto] [--send]
```

![fmcli register](manual/img/squad/register.png)

![fmcli register, picking](manual/img/squad/register-pick.png)

![fmcli register, rules met](manual/img/squad/register-ready.png)

![fmcli register, sent](manual/img/squad/register-done.png)

## 9. Club

```bash
fmcli club           # board, vision, supporters, money, facilities, staff gaps
fmcli board          # the board's and supporters' view
fmcli finances [income|expenditure] [period]
fmcli supporters
fmcli staff
fmcli facilities
fmcli responsibilities [<duty>]
fmcli advice         # the staff's advice by area; advice <no>|<name> apply | seen; advice all seen
fmcli world          # loaded save, date, nations, leagues, players
```

![fmcli club](manual/img/club/club.png)

![fmcli board](manual/img/club/board.png)

![fmcli finances](manual/img/club/finances.png)

![fmcli finances expenditure](manual/img/club/finances-expenditure.png)

![fmcli supporters](manual/img/club/supporters.png)

![fmcli staff](manual/img/club/staff.png)

![fmcli facilities](manual/img/club/facilities.png)

![fmcli responsibilities](manual/img/club/responsibilities.png)

- `advice` lists what the staff advise: who it is about, what they say, the action they offer.
- `apply` carries one out (tactics advice: for the next match); `seen` marks it seen. Both are read back.
- Advice that opens a card of its own in the game is listed, not carried out.

![fmcli advice](manual/img/club/advice.png)

![fmcli world](manual/img/start/world.png)

## 10. Saves and settings

```bash
fmcli saves
fmcli save --yes
fmcli save --as "<name>" --yes
fmcli load "<name>" [--save|--no-save]
fmcli settings                    # the game's main preferences
fmcli settings all                # every preference, each with its key
fmcli settings "<setting>" [<value>]   # a name, the game's title or a key
fmcli settings "text scaling" Large    # interface sizes: text scaling, information display
```

`fmcli settings` changes the game. The CLI's own language: `fmcli lang`.

## 11. MCP and scripts

```bash
fmcli mcp                     # the commands as MCP tools over stdio
python3 tools/mcp-check.py # a real MCP client check (needs: pip install mcp)
tools/sweep.sh             # run every read-only command against the game
```

- Reads have `--json` (often `--csv` / `--md`).
- Writes that cannot be undone ask at a terminal; scripts pass `--yes`.

## 12. More commands

```bash
fmcli news [#]                 # the press: headlines, or one story in full
fmcli shortlist [add|remove <player> --for <length>]
fmcli transferroom [--loan]    # clubs' adverts for players you could offer
fmcli transferroom offer <no or club> [player]   # send one; activity lists those sent
fmcli transferroom wanted | responses            # your own requirements and the replies
fmcli transferroom new --position "ST (C)" [--role <r>] [--max-age <n>] [--time <t>] [--type <t>]   # --choices: what each list offers, by value
fmcli transferroom delete <no>
fmcli transferroom agents | discard <player> | discard --all    # players agents offered
fmcli planner [--season current|next|after] [--position <p>]    # the Squad Planner
fmcli planner add|remove <player> · move <player> <place>
fmcli planner suggest position|tactic|season|all
fmcli interest "<player>" --top|--transfer|--loan [--yes]
fmcli enquire "<player>"       # ask the club what it wants
fmcli trial "<player>" --for <1-4 weeks> [--yes]
fmcli diff [--keep|--reset]    # what changed since the last look
fmcli export <file.md|csv> [commands…]
fmcli internationals           # our players' national teams
fmcli mentoring [--auto|new|remove]
fmcli dynamics                 # dressing room: atmosphere, support, hierarchy
fmcli captains [--captain|--vice <player>]
fmcli actions "<person|club>" ["<option>"]   # the game's right-click menu
fmcli vision [confirm|remove|suggest|undo|reset|end|plan|add]   # plan: the 5 Year Plan
fmcli jobs [<club>] [apply|interest] [--yes] [--all]
fmcli resign [--yes]
fmcli read [<page>]            # the game's look-only pages, read as they stand
fmcli read [<page>] --of "<name>"   # a club not ours, a nation, a national team, a competition
fmcli meeting                  # a team meeting of your own; answer with talk
fmcli draw                     # a cup draw its message opened: runs it, shows the ties
fmcli friendly [<#|club> [--date yyyy-mm-dd] [--away] [--rules <no>] --yes]   # opponents, dates, rules
fmcli manager                  # your record: clubs, transfers, results
```

![fmcli read](manual/img/club/read.png)

- `fmcli read` lists the look-only pages; `fmcli read club-honours` reads one.
- `fmcli read --of "Galatasaray (Super League)"` also lists the pages on that club's bar.
- `fmcli read --of "Sivasspor #130382"`: one club of two with a name, by its id. A sentence ("galatasarayın sayfasını aç", "show me sivasspor's squad") becomes `read --of` that club.
- Two of one name are told apart in brackets (kind, league).

![fmcli read --of](manual/img/club/read-of.png)

## 13. Everything else

```bash
fmcli pages                    # the game's pages
fmcli open "<page>" [--tab <tab>]
fmcli buttons [text] [--all]
fmcli press "<label>" [--name <name>] [--dry]
fmcli dropdowns [text]
fmcli select <list> "<option>" [--dry]
fmcli type "<text>" [--dry]
fmcli dialog [answer]
fmcli tour [--skip]
fmcli completion zsh|bash      # tab completion
fmcli crawl <out.json> [--here] [--deep]   # for developers: a map of the game's pages
```

Not here: `fmcli help <command>`. A screen with no command: `pages`, `buttons`, `press`.
