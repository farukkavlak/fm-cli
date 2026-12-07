# fm-cli

Play the real **Football Manager 27** from a terminal.

- A BepInEx plugin inside the game shares its data and events over local HTTP.
- The `fmcli` CLI turns them into commands. An MCP server gives AI clients the same commands.
- The game stays open in the background. No screen capture, no mouse.

<p align="center">
  <img src="docs/readme/live-match.png" alt="fmcli match --play: a live match with the radar, stats and commentary" width="820">
</p>

```
$ fmcli status
FM is open, save loaded. 25 September 2038 Saturday 13:00
Next match: FC Den Bosch · away · Keuken Kampioen Divisie · 1 October Friday 20:00 (in 6 days)
Transfers: window closed
Ready to continue: next
```

## What it does

- Squad, players, tactics, training, transfers, contracts, scouting, staff, club, saves.
- Match day with a live panel and radar; press conferences and talks.
- Output in the game's language. `fmcli lang english|turkish|auto` changes only the CLI.
- Sentences instead of commands (Turkish or English). Anything that changes the game asks first.

<table>
  <tr>
    <td width="50%"><img src="docs/readme/player.png" alt="fmcli player: a player's card with attributes and ability"></td>
    <td width="50%"><img src="docs/readme/tactic.png" alt="fmcli tactic: the formation with and without the ball, roles and players"></td>
  </tr>
  <tr>
    <td align="center"><code>fmcli player "&lt;name&gt;"</code></td>
    <td align="center"><code>fmcli tactic</code></td>
  </tr>
</table>

<table>
  <tr>
    <td width="33%"><img src="docs/readme/radar-braille.png" alt="the match radar drawn in braille"></td>
    <td width="33%"><img src="docs/readme/radar-pixel.png" alt="the match radar drawn in pixels"></td>
    <td width="33%"><img src="docs/readme/radar-iso.png" alt="the match radar drawn in isometric view"></td>
  </tr>
  <tr>
    <td align="center" colspan="3">The match radar in three of its seven styles, drawn from the game's own positions: <code>r</code> during a match</td>
  </tr>
</table>

### Play by talking

`fmcli` opens a session where sentences work as well as commands, in Turkish or English, with no key and no cloud.
Where it is not sure it shows what it would run and asks; anything that cannot be taken back asks for a yes.

<p align="center">
  <img src="docs/manual/img/ask/talking.png" alt="a session: a look, a team instruction and a counter-offer said in sentences" width="820">
</p>

What it understands well and what less: [Playing by talking](docs/MANUAL.md#playing-by-talking).

More in the [illustrated manual](docs/MANUAL.md).

## Requirements

- macOS on Apple Silicon, or Windows x64; Football Manager 27 from Steam.
- Development: .NET SDK 10. The packaged `fmcli` needs nothing else.
- The live match radar draws best with 24-bit colour: iTerm2, Ghostty, WezTerm, VS Code, Windows Terminal.
  macOS Terminal before macOS 26 has 256 colours: three radar styles (`braille`, `colour`, `ascii`), no `pixel`, `iso`, `raycast`, `voxel`.

## Install

The command is `fmcli` (it was `fm` before 0.9.6; macOS 27 brings an `fm` of its own). Installing takes an old `fm` of ours away.


Needs a Mac with Apple Silicon and Football Manager 27 from Steam. Open the game once by hand, start a career and save it:
`fmcli start` loads the last save; it does not make a new career. Steam has to be open and signed in for `fmcli start`.

Then one of:

- **One line** (nothing else needed):

  ```bash
  curl -fsSL https://raw.githubusercontent.com/farukkavlak/fm-cli/main/install.sh | zsh
  ```

- **Homebrew:**

  ```bash
  brew tap farukkavlak/fm-cli https://github.com/farukkavlak/fm-cli
  brew trust --formula farukkavlak/fm-cli/fm-cli   # Homebrew asks this for a formula outside its own
  brew install fm-cli
  fmcli doctor --install   # puts BepInEx and the plugin beside the game; again after each brew upgrade, game closed
  ```

- **By hand:** download `fm-cli-osx-arm64.zip` from [Releases](https://github.com/farukkavlak/fm-cli/releases), unpack it and run
  `zsh install.sh` in the folder (not `./install.sh`: macOS may refuse a downloaded script run directly).

`zsh` comes with every macOS, whatever shell you use. The one line and the zip put `fmcli` in `~/.local/bin`;
if that is not on your PATH, the install prints the line for your shell (zsh, bash or fish).

`fmcli doctor --install` downloads the language model (~290 MB) and checks 8 steps. Before the first `fmcli start`, "Shadow bundle" is ✗: the first start builds it.
The first start takes longer: BepInEx reads the game once.

- Game in another folder: `FM_HOME=/path/to/Football Manager 27`.
- From source (.NET SDK 10, BepInEx 6 IL2CPP arm64 unpacked in `~/fm27_bep/game`): `tools/install.sh`.

### Windows

Windows x64 with Football Manager 27 from Steam. As on macOS: open the game once, start a career and save it; Steam open
and signed in for `fmcli start`.

1. Download `fm-cli-win-x64.zip` from [Releases](https://github.com/farukkavlak/fm-cli/releases) and unpack it.
2. In PowerShell, in that folder: `powershell -ExecutionPolicy Bypass -File install.ps1`. It puts `fmcli` in
   `%LOCALAPPDATA%\fm-cli`, adds it to your PATH and runs `fmcli doctor --install` (BepInEx and the plugin beside the game).
3. Open a new terminal: `fmcli start`.

The game's window stays hidden, as on macOS; `fmcli start --debug` shows it (to begin a career, for one). A new install has
the game's tutorials on: their steps are moved past while the game is hidden.

## First steps

```bash
fmcli start          # open the game hidden, load the last save
fmcli status         # date, next match, what is waiting
fmcli todo           # what wants doing now, each with its command
fmcli inbox          # messages, numbered; fmcli reply 3 to open one
fmcli next           # continue; stops at anything that needs an answer
fmcli go             # on to match day, with what came in on the way
fmcli match          # play match day (--instant for a quick result)
fmcli save --yes     # save the game
fmcli stop           # close the game (asks to save first: --save / --no-save)
fmcli help           # the command groups; fmcli help squad: one group; fmcli help --all: every command
```

During a match: `p` pause, `s` sub, `h` shout, `t` tactic, `d` assistant's advice, `k` skip a replay, `v` view, `a` radar, `r` radar style, `+/-` speed, `:` any command.
Scripts: `--json` on reads, `--dry` on writes, `--yes` where a command would ask.

## MCP (AI clients)

`fmcli mcp` serves the commands as MCP tools over stdio. Start the game with `fmcli start` first.

```bash
claude mcp add fm -- ~/.local/bin/fmcli mcp          # Claude Code
```

Claude Desktop and most clients:

```json
{ "mcpServers": { "fm": { "command": "/Users/<you>/.local/bin/fmcli", "args": ["mcp"] } } }
```

opencode (`~/.config/opencode/opencode.json`; check with `opencode mcp list`):

```json
{ "mcp": { "servers": { "fm": { "type": "local", "command": ["/Users/<you>/.local/bin/fmcli", "mcp"] } } } }
```

- Pick a large model (Sonnet, Opus or alike): there are about 150 tools.
- MCP gives text, not the live panel: to watch a match, run `fmcli match --play` in a terminal beside the chat.

## Layout

```
plugin/FmCliProbe/   the plugin inside the game (C#, BepInEx 6 IL2CPP)
cli/fm/              the fmcli command (.NET)
tests/               unit tests, sentence tests, live test lists
tools/               install, package, tests, dumps
docs/reference/      data dumped from the game
```

## Docs

- [MANUAL.md](docs/MANUAL.md): illustrated manual
- [AI.md](docs/AI.md): open work, playing by sentence
- [PORTING.md](docs/PORTING.md): how the bridge works, FM27 notes
- [CODE-LAYOUT.md](docs/CODE-LAYOUT.md): which file holds what
- [AI.md](docs/AI.md): sentences and the assistant

## Checks

```bash
tools/ci.sh                  # build and tests, no game needed
tools/sweep.sh               # every read command against the running game
python3 tools/mcp-check.py   # a real MCP client, read only
```

## License

MIT, see [LICENSE](LICENSE). The sentence model is fine-tuned from `paraphrase-multilingual-mpnet-base-v2` (Apache-2.0).

Not affiliated with Sports Interactive or SEGA. Football Manager is their trademark; you need your own copy of the game.
