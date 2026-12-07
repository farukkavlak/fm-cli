# fm-cli manual

The main workflows, with screenshots. Every command: `fm help`.

- The game stays open in the background; `fm` reads its data and sends its events.
- Screenshots are mostly from a Turkish game: labels follow the game's language.

## 1. Start and status

```bash
fm start          # launch the game, load the last save, enter a session
fm status         # date, next match, what is waiting
fm todo           # what wants doing now, each with its command (yapilacaklar)
fm next           # continue; stops at a real blocker
fm next --until match    # on to match day (or the first thing that wants an answer)
fm go             # the same in two letters (macgunu in Turkish)
fm holiday week|month|match   # the assistant runs the club until then
fm continue       # load the last save in the open game
fm stop [--save|--no-save]    # close the game; asks about saving first
```

![fm status](manual/img/start/status.png)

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

- `fm` alone (or `fm start`) opens the `fm›` prompt: commands without `fm`, until `quit` or ctrl-D.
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

- `fm` opens the session; a whole season can be played in sentences, Turkish or English. No key and no cloud: the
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
- The model (~290 MB) comes with `fm doctor --install`. The first sentence takes ~30 s.

![a sentence the model is not sure of](manual/img/ask/options.png)

- What you pick from the list is learned: the same sentence, or one close to it, then runs that command.
- A pick put right by the next command (another of the offered ones) is forgotten.
- The command is learned, and a tweak or an instruction picked from the few shown: the same words again show it first.
  - The one meant not among them: `More…` opens the rest (all the player's instructions, in the game's order). A pick there is learned too.
- Names and numbers are read again every time.
- A player picked between two with one name is remembered, while he is in the save.
- `fm learned` lists what was learned; `fm learned delete 2` (or `all`) forgets it.
- `fm learned nick cimbom Galatasaray`: your own name for any club of the save, found by the game's search (two of one name: asked, or `Galatasaray (Süper Lig)`). Sentences then take it: `cimbomun teklifine bakalım`.
- Every sentence and what came of it (what was read, what you picked, what ran and the start of its answer) is kept on
  this computer in `~/.config/fm-cli/talk-log.jsonl`; `FM_TALK_LOG=off` keeps none. `tools/talk-report.py` sums it up.

![what was learned](manual/img/ask/learned.png)

### Smart mode

- Off by default: sentences stay on this computer.
- With a cloud model set up, a sentence the router is not sure of is sent to it (your key, your provider).
- It agrees with the router: the command runs (a yes first if it changes the game). It picks another: that one comes first in the list, marked `ai`.
- Names and numbers are taken only from what you typed; a yes is always yours.

```bash
fm ai set https://opencode.ai/zen/go claude-haiku-5-5 --key <key> --header "x-opencode-session: {session}"
fm ai test    # one question to check the URL, model and key
fm ai         # what is set up
fm ai off
```

Any OpenAI-style provider works (`<url>/v1/chat/completions`).

![a sentence the cloud model answered](manual/img/ask/smart.png)

### The assistant

- `fm ask <question>` answers from what it reads in the game, with the model set up by `fm ai set`.
- It only reads: it is offered the read commands, and each call is checked again before it runs.
- Under the answer: the commands it read. A name in the answer that nothing read holds is flagged.
- Asked to do something, it says what it read and the command that does it.
- The talk is kept for the save for two hours, so "his contract" means the player of the last answer. `fm ask --new …` starts a new one.
- Your question and what it reads (names, numbers) go to your provider.

```bash
fm ask "sakat var mı, kim yorgun?"
fm ask "onun sözleşmesi ne zaman bitiyor?"
fm ask --new "how many points do we have?"
```

![an answer from the assistant](manual/img/ask/assistant.png)

### Plans

- `fm plan <what to do>` reads the game and proposes the steps, each a command, with a read that checks it.
- Nothing runs before your yes. A step that cannot be taken back asks again; in a script it is not run.
- Each step is read before and after: ✓ done, = already so, ✗ not shown or failed. A step that did not hold stops the rest.
- Time, matches, talks and saves are never in a plan.
- `--dry` only shows the plan; `--yes` runs it without the question.

```bash
fm plan "yorgun oyuncuların antrenman yoğunluğunu yarıya indir"
fm plan --dry "set our two least fit players to half intensity"
```

![a plan run and read back](manual/img/ask/plan.png)

### Notes

- Notes are kept for the save (club and save), and `ask` and `plan` are given them.
- `fm remember <note>` keeps one; `--rule`, `--plan`, `--about` give its kind (a wish otherwise).
- Tell `ask` something to keep ("bundan sonra gençleri oynat, unutma"): it offers the note, kept only on your yes.
- A note is your word, not a fact: what it says of the game is read again. An answer that stands on one says so.
- Each note keeps its number. `fm memory` lists them; `fm memory fix 2 <note>`, `fm memory delete 2` (or `all`).
- Turkish: `fm hatırla …`, `fm hafıza`, `fm hafıza düzelt 2 …`, `fm hafıza sil 2`.

```bash
fm remember --rule "kaptanı satma"
fm memory
fm ask "kaptanı satabilir miyim?"
```

![notes kept for the save](manual/img/ask/memory.png)

### Language

The CLI follows the game's language. To use another language for the CLI alone:

```bash
fm lang english    # CLI text in English; the game's data keeps its own language
fm lang turkish
fm lang auto       # follow the game
FM_LANG=english fm status
```

Kept in `~/.config/fm-cli/language-choice`.

## 2. Inbox, replies and talks

```bash
fm inbox              # the newest 30 messages, and any older one awaiting an answer
fm inbox --all        # every message
fm inbox --tasks      # offers and registration messages on the Tasks tab
fm reply 4            # read message 4 and list its answers
fm reply 4 2          # answer it with choice 2
fm talk               # the open conversation: what was said and what can be said
```

![fm inbox](manual/img/inbox/inbox.png)

- At a terminal each day's messages come under a line with the day on it (the message's own date), unread marked ●, one awaiting an answer in red and first under its day. Each keeps its number, which is what `reply` takes. `--json` has each message's `Date`.

![fm inbox --tasks](manual/img/inbox/inbox-tasks.png)

- A message that needs an answer stops `next`.
- A message with no answer is read and closed.

![fm reply](manual/img/inbox/reply.png)

![fm reply, answered](manual/img/inbox/reply-done.png)

## 3. Squad

```bash
fm squad                 # position, age, status, wage, value
fm squad --fitness       # condition and match sharpness, most tired first
fm squad --morale        # morale, hierarchy and social groups
fm squad --stats         # apps, minutes, goals, assists, average rating, cards
fm squad --u19           # the youth sides
fm squad --views         # the table's own views
```

![fm squad](manual/img/squad/squad.png)

![fm squad --fitness](manual/img/squad/squad-fitness.png)

![fm squad --morale](manual/img/squad/squad-morale.png)

![fm squad --stats](manual/img/squad/squad-stats.png)

### Contracts, health and depth

```bash
fm contracts             # whose contract ends when, soonest first
fm contracts "A Player"
fm contracts --expiring  # the "contracts set to expire" message: each player's recommended action
fm contracts --expiring "A Player" 2   # that row's decision by its number (2: trigger the extension)
fm health                # injured, tired, low sharpness, highest injury risk
fm doctor                # what is wrong, with the command for each finding
fm depth                 # who can play each position, age profile
fm happiness             # morale and the reasons
fm progress              # who is improving or declining
```

![fm contracts](manual/img/squad/contracts.png)

![fm health](manual/img/squad/health.png)

![fm doctor](manual/img/squad/doctor.png)

![fm progress](manual/img/squad/progress.png)

## 4. Players

```bash
fm player "A Player"          # page: identity, contract, traits, attributes, positions
fm player "A Player" --report # scout report
fm player "A Player" --career # season by season
fm player "A Player" --matches
fm search "text"              # the game's search
fm compare "A Player" "B Player"
fm query "age<23 and potential>140" [--sort field] [--asc]
```

![fm player](manual/img/players/player.png)

![fm search](manual/img/players/search.png)

![fm player --career](manual/img/players/career.png)

## 5. Tactics and training

```bash
fm tactic                    # shape, style, mentality, roles, effectiveness
fm tactic pick               # let the game pick the eleven
fm tactic pick --youth       # youth players too, when the first team is short
fm tactic advice             # the assistant's evaluation of the tactic; also: xi, opposition
fm tactic role <position|player> [<role>] [--oop]   # a role by its name or the game's code (DeepLyingPlaymaker)
fm tactic player <position> <player>    # anyone; a starter named swaps places with the one there
fm tactic player <substitute> <player>  # swap a substitute (an injured one) for another
fm tactic player <position> --clear     # leave the position empty
fm tactic bench <player> [<who comes in>]  # a starter to the bench; who comes in is asked when not given
fm tactic instructions ["<instruction>" [<value>]]
fm tactic pi <position|player> ["<instruction>" [<value>]]
fm opposition [<player> <instruction>=<value>]
```

![fm tactic](manual/img/tactics/tactic.png)

```bash
fm training [<player>] [--focus ...] [--position ...] [--role ...] [--control player|month|all]
fm training <player> --report [--coach <name>]
fm training <player> --trait ["<trait>"]   # --json: what he can be taught, has, and whether one is worked on
fm training <player> --trait-remove "<trait>" | --trait-cancel
fm schedule                  # this week and next, three sessions a day
fm schedule --team "<team>"  # the same for the B team or the U19s; set, style, copy, paste, clear take --team too
fm schedule copy | paste | clear [this|<weeks ahead>]   # the week's own buttons (paste: within one team)
fm intensity                 # per-player intensity
fm intensity --all half      # every player whose intensity can be changed (no team-wide level in the game)
fm coaches                   # coaching assignments
fm prep --sessions           # match preparation sessions up to the next match
fm prep "Defensive Block"    # that session on the day before the next match (the place asked when unclear: --slot 1-3)
fm setpieces new             # set-piece routines
fm takers                    # set-piece takers
fm penalties                 # penalty order and rules
fm scout                     # scouting focuses; scout <#|name>: the players one found
fm scout teams               # team reports being prepared; top / cancel <#|team>
fm youth [candidates]        # academy and prospects; the year's intake
```

![fm schedule](manual/img/tactics/schedule.png)

![fm scout](manual/img/tactics/scout-focus.png)

![fm youth](manual/img/tactics/youth.png)

![fm youth candidates](manual/img/tactics/youth-candidates.png)

## 6. Match day

```bash
fm prep              # the next match on one screen: opponent, our side, injured, preparation sessions
fm match             # asks: watch in the terminal or instant result
fm match --play      # watch: commentary, goals, talks
fm match --instant   # leave it to the assistants
fm match --instant --pick   # the U19s play the same day: take their staff's suggested team
fm sub               # during a match: on the pitch and the bench
fm sub <off> <on>    # before a match: the same change to the starting eleven
fm shout [<x>]       # --action <code>: by the game's code, the same in every language
fm tweak [<x>] [--off]   # tactical tweaks: Take a Breather, Lock It Down…
fm tweak [<x>] --player <player>   # one player's tweaks
fm tweak --reset team|individual|all
fm pause             # during a match; fm resume goes on
fm skip              # skip the replay that is playing
fm dugout [apply | <no> <apply|dismiss>] [--yes]
fm report            # the last match: score, scorers, player of the match, stats
fm opponent          # the next opponent: form, formation, key players, news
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

![fm match --play](manual/img/match/live-match.png)

The seven radar styles (`fm settings panel radar <style>` previews one):

| | |
|---|---|
| `pixel` ![pixel](manual/img/match/radar-pixel.png) | `iso` ![iso](manual/img/match/radar-iso.png) |
| `raycast` ![raycast](manual/img/match/radar-raycast.png) | `voxel` ![voxel](manual/img/match/radar-voxel.png) |
| `braille` ![braille](manual/img/match/radar-braille.png) | `colour` ![colour](manual/img/match/radar-colour.png) |
| `ascii` ![ascii](manual/img/match/radar-ascii.png) | |

Panel settings (`~/.config/fm-cli/panel.json`):

```bash
fm settings panel                              # show them
fm settings panel view key                     # full, key or score
fm settings panel pitch off events 5 colour off radar on
fm settings panel radar braille                # pixel, iso, raycast, voxel, braille, colour, ascii or auto; shows a preview
fm settings panel reset
```

![fm report](manual/img/match/report.png)

![fm opponent](manual/img/match/opponent.png)

## 7. League, fixtures and cups

```bash
fm table [competition]
fm fixtures [--all]
fm calendar [month] [--u19]
fm league [competition] [--stat <name>] [--teams] [--top <n>]
fm stages [competition] [stage] [--all] [--list]
```

![fm table](manual/img/league/table.png)

![fm fixtures](manual/img/league/fixtures.png)

![fm fixtures --all](manual/img/league/fixtures-all.png)

![fm calendar](manual/img/league/calendar.png)

![fm stages](manual/img/league/stages.png)

## 8. Transfers and contracts

```bash
fm targets [<position>] [--max-value <money>] [--age <range>]
fm players [--filter ...] [--view ...]
fm offer "<player>" [fee] [--term "Label=value"] [--loan] [--dry]
fm offer "<player>" --yes    # sends the offer on screen
fm offers                    # offers for our players, and our own bids
fm offers [<player>] reject --all --yes   # every waiting offer, or every one for that player
fm offer "<player> <club>" <fee> --yes [--negotiate]   # their offer back with our terms
fm propose "<player>" [fee] [--loan] [--yes]
fm listing "<player>" [--loan] [--off] [--status] [--price 2.5M]   # on the transfer list (--loan: the loan list), or off it; --price sets the asking price
fm release "<player>" [--free|--mutual] [--yes]
fm contract ["<player>"]     # talks: promises, then terms
fm contract "<player>" --next
fm contract "<player>" --sign --yes
fm contract "<player>" --agent
fm budget                    # transfer, wage and scouting budgets
```

- In a sentence: `Zedadka için 150 bin teklif hazırla` (`make a 150K bid for Zedadka`) prepares the bid and shows it; nothing is sent.
  - `send the offer` (`teklifi gönder`) sends it, after a yes.
  - `Samsunspor ile Baray için 60 bine pazarlık yap` talks their offer for our player over; the club's name tells several bids apart.
    With `göndermeden` (`don't send`) it is only shown.
  - `put him on the transfer list` (`bu oyuncu transfer listesine girsin`) takes the player last named (Enter).
- `listing` asks nothing: `--off` takes it back. `--price` is in the money the game shows; the price is read back from the player. `--loan` uses the window's loan tab (available for loan), read back the same way.

![a bid in a sentence](manual/img/transfers/bid-sentence.png)

![a counter-offer in a sentence, shown and not sent](manual/img/transfers/counter-offer.png)

![fm offer](manual/img/transfers/offer.png)

![fm offer, edited](manual/img/transfers/offer-edited.png)

![fm offer, locked terms](manual/img/transfers/offer-locked.png)

![fm contract, promises](manual/img/transfers/contract-promises.png)

![fm contract, terms](manual/img/transfers/contract-terms.png)

![fm contract, agent's answer](manual/img/transfers/contract-answer.png)

![fm budget](manual/img/transfers/budget.png)

### Registration and numbers

```bash
fm register [--in <player>] [--out <player>] [--auto] [--send]
fm numbers [<player> <no>] [--auto] [--send]
```

![fm register](manual/img/squad/register.png)

![fm register, picking](manual/img/squad/register-pick.png)

![fm register, rules met](manual/img/squad/register-ready.png)

![fm register, sent](manual/img/squad/register-done.png)

## 9. Club

```bash
fm club           # board, vision, supporters, money, facilities, staff gaps
fm board          # the board's and supporters' view
fm finances [income|expenditure] [period]
fm supporters
fm staff
fm facilities
fm responsibilities [<duty>]
fm advice         # the staff's advice by area; advice <no>|<name> apply | seen; advice all seen
fm world          # loaded save, date, nations, leagues, players
```

![fm club](manual/img/club/club.png)

![fm board](manual/img/club/board.png)

![fm finances](manual/img/club/finances.png)

![fm finances expenditure](manual/img/club/finances-expenditure.png)

![fm supporters](manual/img/club/supporters.png)

![fm staff](manual/img/club/staff.png)

![fm facilities](manual/img/club/facilities.png)

![fm responsibilities](manual/img/club/responsibilities.png)

- `advice` lists what the staff advise: who it is about, what they say, the action they offer.
- `apply` carries one out (tactics advice: for the next match); `seen` marks it seen. Both are read back.
- Advice that opens a card of its own in the game is listed, not carried out.

![fm advice](manual/img/club/advice.png)

![fm world](manual/img/start/world.png)

## 10. Saves and settings

```bash
fm saves
fm save --yes
fm save --as "<name>" --yes
fm load "<name>" [--save|--no-save]
fm settings                    # the game's main preferences
fm settings all                # every preference, each with its key
fm settings "<setting>" [<value>]   # a name, the game's title or a key
fm settings "text scaling" Large    # interface sizes: text scaling, information display
```

`fm settings` changes the game. The CLI's own language: `fm lang`.

## 11. MCP and scripts

```bash
fm mcp                     # the commands as MCP tools over stdio
python3 tools/mcp-check.py # a real MCP client check (needs: pip install mcp)
tools/sweep.sh             # run every read-only command against the game
```

- Reads have `--json` (often `--csv` / `--md`).
- Writes that cannot be undone ask at a terminal; scripts pass `--yes`.

## 12. More commands

```bash
fm news [#]                 # the press: headlines, or one story in full
fm shortlist [add|remove <player> --for <length>]
fm transferroom [--loan]    # clubs' adverts for players you could offer
fm transferroom offer <no or club> [player]   # send one; activity lists those sent
fm transferroom wanted | responses            # your own requirements and the replies
fm transferroom new --position "ST (C)" [--role <r>] [--max-age <n>] [--time <t>] [--type <t>]   # --choices: what each list offers, by value
fm transferroom delete <no>
fm transferroom agents | discard <player> | discard --all    # players agents offered
fm planner [--season current|next|after] [--position <p>]    # the Squad Planner
fm planner add|remove <player> · move <player> <place>
fm planner suggest position|tactic|season|all
fm interest "<player>" --top|--transfer|--loan [--yes]
fm enquire "<player>"       # ask the club what it wants
fm trial "<player>" --for <1-4 weeks> [--yes]
fm diff [--keep|--reset]    # what changed since the last look
fm export <file.md|csv> [commands…]
fm internationals           # our players' national teams
fm mentoring [--auto|new|remove]
fm dynamics                 # dressing room: atmosphere, support, hierarchy
fm captains [--captain|--vice <player>]
fm actions "<person|club>" ["<option>"]   # the game's right-click menu
fm vision [confirm|remove|suggest|undo|reset|end|plan|add]   # plan: the 5 Year Plan
fm jobs [<club>] [apply|interest] [--yes] [--all]
fm resign [--yes]
fm read [<page>]            # the game's look-only pages, read as they stand
fm read [<page>] --of "<name>"   # a club not ours, a nation, a national team, a competition
fm meeting                  # a team meeting of your own; answer with talk
fm draw                     # a cup draw its message opened: runs it, shows the ties
fm friendly [<#|club> [--date yyyy-mm-dd] [--away] [--rules <no>] --yes]   # opponents, dates, rules
fm manager                  # your record: clubs, transfers, results
```

![fm read](manual/img/club/read.png)

- `fm read` lists the look-only pages; `fm read club-honours` reads one.
- `fm read --of "Galatasaray (Super League)"` also lists the pages on that club's bar.
- `fm read --of "Sivasspor #130382"`: one club of two with a name, by its id. A sentence ("galatasarayın sayfasını aç", "show me sivasspor's squad") becomes `read --of` that club.
- Two of one name are told apart in brackets (kind, league).

![fm read --of](manual/img/club/read-of.png)

## 13. Everything else

```bash
fm pages                    # the game's pages
fm open "<page>" [--tab <tab>]
fm buttons [text] [--all]
fm press "<label>" [--name <name>] [--dry]
fm dropdowns [text]
fm select <list> "<option>" [--dry]
fm type "<text>" [--dry]
fm dialog [answer]
fm tour [--skip]
fm completion zsh|bash      # tab completion
fm crawl <out.json> [--here] [--deep]   # for developers: a map of the game's pages
```

Not here: `fm help <command>`. A screen with no command: `pages`, `buttons`, `press`.
