# CLI Minesweeper

Terminal Minesweeper, currently **presentation only**: it draws the field, moves a
cursor, decodes keyboard and mouse input, and calls into hooks — but it does not
yet implement any game rules.

## Requirements

- .NET 10 SDK
- Linux or macOS terminal (`stty` is used to switch the tty into raw mode)

```bash
dotnet run                            # 9x9, 10 mines
dotnet run -- --demo                  # seeded board + throwaway hooks so states are visible
dotnet run -- --config expert         # named preset from minesweeper.json
dotnet run -- --width 16 --height 12 --mines 20
dotnet run -- --dump                  # print one frame and exit (no tty needed)
```

Options: `--width N`, `--height N`, `--mines N`, `--config NAME`,
`--config-file PATH`, `--list-configs`, `--demo`, `--no-color` (also honours
`NO_COLOR`), `--dump`, `-h/--help`.

Explicit `--width` / `--height` / `--mines` override the named configuration,
so `--config expert --width 10` gives a 10x16 board with 99 mines.

## Configuration file

`minesweeper.json` holds named board presets:

```json
{
  "beginner": { "width": 9, "height": 9, "mines": 10 },
  "intermediate": { "width": 16, "height": 16, "mines": 40 },
  "expert": { "width": 30, "height": 16, "mines": 99 }
}
```

Lookup order for the default file: `./minesweeper.json`, then
`$XDG_CONFIG_HOME/minesweeper/minesweeper.json` (or
`~/.config/minesweeper/minesweeper.json`). Override with `--config-file PATH`.

```bash
dotnet run -- --list-configs                 # names, sizes and mine counts
dotnet run -- --config beginner              # case-insensitive lookup
dotnet run -- --config-file ~/my-boards.json --config huge
```

The file is parsed strictly: a preset with a missing/invalid `width`, `height`
or `mines`, or with more mines than cells, rejects the whole file with a message
naming the offending entry. Comments and trailing commas are allowed.

Precedence: built-in defaults (9x9, 10 mines) → named configuration → explicit
flags. Mines must satisfy `0 <= mines < width * height`.

## Controls

| Input | Action |
|---|---|
| Arrow keys or `hjkl` | move the cursor |
| `Enter` / `Space` | reveal the cell under the cursor |
| `F` | flag / unflag the cell under the cursor |
| Left click | reveal that cell |
| Right click | flag / unflag that cell |
| Mouse move | move the cursor |
| `Q` / `Esc` / `Ctrl+C` | quit and restore the terminal |

## Cell states

All state glyphs are ASCII, and digits are reserved for uncovered cells:

| Glyph | State | Meaning |
|---|---|---|
| `#` | `Covered` | still unknown |
| `!` | `Flagged` | user marked it as a suspected mine |
| `*` | `BlownMine` | a mine that was uncovered and exploded |
| `1`–`8` | `Revealed` | that many neighbouring mines |
| blank | `Revealed` | uncovered with zero neighbouring mines |

The cursor is shown with reverse video (colors on) or a `>` prefix (plain mode).

## Layout

```
MINESWEEPER   9x9, 10 mines

  +------------------+
  |! # # # # # # # # |
  |# # # # #   # # # |
  |# # 3 # # # # # # |
  |# # # # # # # # # |
  |# # # # # # # # # |
  |# # # # # # # # # |
  |# # # # # # # # # |
  |# # # # # # # # # |
  |# # # # # # # # * |
  +------------------+

  (4,4)   # covered   ! flagged   * blown   1-8 nearby
  Arrows move   Enter reveal   F flag   Q quit
```

Each cell is two terminal columns wide. The frame starts at column 2, the first
cell row is row 4 (zero-based); `Presentation/BoardMetrics.cs` is the single
source of truth for that geometry, shared by the renderer and mouse hit-testing.

## Where the rules will go

`Presentation/IBoardHooks.cs` is the seam:

```csharp
public interface IBoardHooks
{
    void OnReveal(int x, int y) { }        // Enter/Space or left click
    void OnFlagToggle(int x, int y) { }    // F or right click
    void OnCursorMoved(int x, int y) { }
    void OnQuit() { }
}
```

`GameShell` never mutates the board. It reports events, then redraws — so a
controller can place mines, flood-fill reveals, track win/lose, etc., and the
screen simply reflects the model afterwards. The shell re-renders after every
hook call, so mutations are picked up immediately.

`Model/Board.cs` is a dumb store: cell state and adjacent-mine count per cell,
plus the configured mine count for display. It has no knowledge of mines being
placed, rules, or moves.

## Project layout

```
Program.cs                    argument parsing, preset resolution, composition
Model/CellState.cs            the four visible states
Model/GameStatus.cs           Playing/Won/Lost, as the presentation sees it
Model/IBoardView.cs           read-only port the renderer and shell depend on
Model/Board.cs                demo-only state container implementing IBoardView
Configuration/BoardPreset.cs  named board setup and config errors
Configuration/ConfigurationStore.cs  minesweeper.json loader
Presentation/BoardRenderer.cs pure board + cursor -> text lines
Presentation/BoardMetrics.cs  cell size and terminal-coordinate hit-testing
Presentation/GameShell.cs     input loop, cursor movement, hook dispatch, redraw
Presentation/TerminalInput.cs byte decoder (plain keys, arrows, SGR mouse)
Presentation/TerminalSession.cs raw mode, alternate screen, mouse reporting
Presentation/IBoardHooks.cs   the rule seams
Presentation/DemoHooks.cs     throwaway --demo wiring (no real rules)
Presentation/RunOptions.cs    command-line options
minesweeper.json              named board presets
```

## Implementation notes

- **Input does not use `Console.Read`.** .NET's console input stream re-applies
  the tty state it captured at startup on its first read, which silently undoes
  raw mode and wedges the read. Input is therefore read from `/dev/tty` through a
  `FileStream` on a background thread.
- **Raw mode** is applied with `stty` (`-icanon -echo -ixon`), and the exact
  previous state (`stty -g`) is restored on exit, including on `Ctrl+C` and on
  exceptions.
- **Alternate screen** (DEC 1049) keeps the game out of scrollback.
- **Mouse** uses SGR reporting (DEC 1003 + 1006). Any-motion tracking drives the
  cursor; releases and wheel events are ignored.
- **Escape** is disambiguated from the start of an escape sequence by a 60 ms
  quiet period (arrow keys arrive as `ESC [ x`).
- `--demo` only exists to eyeball the renderer before the rules exist. It stamps
  arbitrary numbers on reveal and toggles flags; it is not the game.
