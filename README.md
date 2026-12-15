# Terminal Sapper

ASCII terminal game that recreates Minesweeper (classic game bundled with
MS Windows). This project is an independent re-implementation and shares
no code or assets with it.

<sub>*The project also includes a browser version, but the primary focus is the terminal. See [Browser version](#browser-version) at the end of this file.*</sub>

## Requirements

- .NET 11 SDK
- Linux or macOS terminal (`stty` is used to switch the tty into raw mode)

```bash
dotnet run                            # 9x9, 10 mines, 3x3 tiles
dotnet run -- --compact               # original 2x1 single-line cells
dotnet run -- --stacked               # messages above/below, even when a panel fits
dotnet run -- --config expert         # named preset from sapper.json
dotnet run -- --width 16 --height 12 --mines 20
dotnet run -- --cell 5x3              # custom tile size
dotnet run -- --seed 42               # reproducible layouts for the same first click
dotnet run -- --dump                  # print one frame and exit (no tty needed)
```

Options: `--width N`, `--height N`, `--mines N`, `--cell WxH`, `--compact`,
`--stacked`, `--config NAME`, `--config-file PATH`, `--list-configs`,
`--seed N`, `--no-color` (also honours `NO_COLOR`), `--dump`,
`-h/--help`.

Explicit `--width` / `--height` / `--mines` override the named configuration,
so `--config expert --width 10` gives a 10x16 board with 99 mines.

## Configuration file

`sapper.json` holds named board presets:

```json
{
  "beginner": { "width": 9, "height": 9, "mines": 10 },
  "intermediate": { "width": 16, "height": 16, "mines": 40 },
  "expert": { "width": 30, "height": 16, "mines": 99 }
}
```

Lookup order for the default file: `./sapper.json`, then
`$XDG_CONFIG_HOME/sapper/sapper.json` (or
`~/.config/sapper/sapper.json`). Override with `--config-file PATH`.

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
| Arrow keys, `hjkl` or `WASD` | move the cursor |
| `Enter` / `Space` | reveal the cell under the cursor, or chord it if it is a revealed number |
| `F` | flag / unflag the cell under the cursor |
| `R` | restart with the same setup |
| Left click | reveal that cell, or chord it if it is a revealed number |
| Right click | flag / unflag that cell |
| Mouse move | move the cursor |
| `Q` / `Esc` / `Ctrl+C` | quit and restore the terminal |

## Chording

Chording is a Minesweeper technique for opening several cells at once. When a
revealed number has exactly as many flags around it as its value, opening that
number reveals all of its remaining covered, unflagged neighbours in one action.

In Terminal Sapper, press `Enter` or `Space` with the cursor on a revealed number,
or left-click it. Nothing happens if the number of adjacent flags doesn't match,
so pressing reveal on a number is safe until its flags are complete.

Chording trusts your flags. If one of them is wrong, the chord can reveal a mine
and end the game, so only chord when every adjacent flag is certain.

Further reading:

- [Minesweeper (video game)](https://en.wikipedia.org/wiki/Minesweeper_(video_game)) on Wikipedia, which describes chording in the context of the original game.

## Cell states

All state glyphs are ASCII, and digits are reserved for uncovered cells:

| Glyph | State | Meaning |
|---|---|---|
| `#` | `Covered` | still unknown |
| `!` | `Flagged` | user marked it as a suspected mine |
| `X` | `ExplodedMine` | the mine that was uncovered and exploded |
| `@` | `Mine` | an intact mine, shown after the round ends |
| `1`–`8` | `Revealed` | that many neighbouring mines |
| blank | `Revealed` | uncovered with zero neighbouring mines |

The default cells are 3x3 tiles, so the covered, flagged, intact-mine and
exploded-mine states are drawn as tiles centred in the block, each with its own
background colour:

```
covered   flag    mine    exploded
 ...      ...     ...     .*.
 .#.      .!.     .@.     *X*
 ...      ...     ...     .*.
```

`--compact` (or any `--cell` below 3x3) returns to the single-glyph table above.

A covered cell is a single hash in the middle of the tile: one glyph cannot
reach an edge, so neighbouring covered cells never share a glyph even though
the field has no separator columns. Because there is no edge glyph, the tile
background alternates between two greens by board position — green (`#008700`)
and bright green (`#00af00`) — which gives the field a checkerboard and keeps
each cell visible. Green keeps the field distinct from the yellow cursor
highlight and the orange flags. The hash is white (`#ffffff`).

A flag is a single `!`, the same glyph as in a compact cell, on a tile that
alternates between orange brown (`#af5f00`) and cone orange (`#d75f00`). The bang
is a pale orange (`#ffd787`), and the two tile shades keep a lump of flags
readable. An intact mine is a lone white `@` on a dark olive background; only
the exploded mine keeps the four spikes, drawn around its `X` on bright red.
Revealed cells keep the terminal background and their number, and the compact
glyphs above are still used with `--compact`. The cursor highlights the whole
cell: art states use reverse video, while revealed cells use a yellow
background with a black digit, so the highlight does not take on the digit's
colour. In plain mode the cursor marks the cell's left edge with `>` instead.

## Layout

```
  +------------------+  SAPPER   6x6, 5 mines
  |                  |
  | !  #  #  #  #  # |  (3,3)   mines 5   flags 1
  |                  |
  |                  |    ...       ...       ...       .*.
  | #  #  #  #  #    |    .#.       .!.       .@.       *X*
  |                  |    ...       ...       ...       .*.
  |                  |    covered   flagged   mine      exploded
  | #  #  3  #  #  # |
  |                  |    Revealed number counts surrounding mines
  |         >        |
  | #  #  # >@  #  # |    TIME
  |         >        |    ###  ###  ###
  |                  |    # #  # #  # #
  | #  #  #  #  #  # |    # #  # #  # #
  |                  |    # #  # #  # #
  |                * |    ###  ###  ###
  | #  #  #  #  # *X*|
  |                * |    ↑↓←→ move   Enter/Space/LMB reveal   F/RMB flag
  +------------------+    R restart   Q/Esc quit
```

The title, cursor position, mine count, flag count, legend, timer and footer sit
in a panel to the right of the field, so the field only needs its top and bottom
border rows. The footer keeps the movement and action keys on one line and the
restart/quit commands on a separate line, pushed down to the bottom border's
row. On a terminal too narrow for the panel, the UI falls back to the older
stacked layout with the title above and the messages below the field. Pass
`--stacked` to use that layout even when a side panel would fit.

The status line shows the cursor, configured mine count and flags in use. After
a win or a loss the footer becomes a bright banner (`YOU WON! :-)` in black on
bright green, `KABOOM! :-(` in white on red) followed by the restart/quit line,
and the board stops accepting reveals, flags and opening around. A win turns
every mine face up as an intact `@`; a loss turns them up too, with the exploded
one marked by the spiked `X`. `R` starts a fresh round with the same width,
height and mine count at any time; with `--seed` the same seed is re-applied, so
restarting and revealing the same first cell reproduces the layout.

Under the legend is the round timer, drawn in classic terminal green. It reads
`000` until the first reveal starts it, advances once a second, and freezes on a
win or a loss; `R` resets it with the board. Compact cells show `TIME 000` on one
line, while cells of 3x3 or larger draw the digits five rows tall.

By default each cell is three terminal columns wide and three rows tall;
`--compact` restores the original two columns by one row. The frame starts at
column 2; with the side panel its top border is row 0 and the first cell row is
row 1 (zero-based). `Presentation/BoardMetrics.cs` is the single source of truth
for that geometry, shared by the renderer and mouse hit-testing.

### Cell size

Cells default to `3x3`, the sparse block where the state glyph sits in the
centre and the rest is blank. `--cell WxH` sets the block size in terminal
characters (width 2-9, height 1-9), and `--compact` is shorthand for
`--cell 2x1`, the original single-line cell. If both are given, the last one
wins. The cursor highlights the whole block: reverse video for covered and art
states, a yellow background for revealed cells. States with larger art use it in
blocks of at least 3x3: covered cells, flags, intact mines and the exploded mine,
each with its own background colour. The legend switches to the same four tiles,
with their names underneath; its covered and flagged tiles are painted like
board tiles instead of showing bare ASCII. The timer also switches to its
five-row digit font at that size.

```bash
dotnet run -- --compact
dotnet run -- --cell 5x3
dotnet run -- --cell 3x3 --dump
```

Cell size is purely visual; board width, height and mine counts remain in
logical cells. Arrows still move one logical cell at a time, and a mouse click
anywhere inside the block selects that cell. Bigger cells use more terminal
rows: with the side panel a 3x3 beginner board needs a 31x29 terminal plus
roughly 40 columns for the panel, so about 73x29. The stacked fallback needs
40x49 instead, because the taller art legend, six-line timer and two-line
footer are longer than their compact versions.

The UI fits the cells to the window, so a short terminal still gets a playable
board instead of a blank "Terminal too small" screen. It prefers the side panel
and falls back to the stacked layout when the window is too narrow; `--stacked`
skips the panel and uses the stacked layout at any width. Within the chosen
layout it picks the largest cell block no bigger than the request that fits:
with the side panel a 3x3 beginner board is drawn with 3x2 cells at 24-28
rows and the requested 3x3 from 29 rows. When the size is reduced the status
line says so, for example `cells 3x2 (3x3 needs 29 rows)`. If even a 2x1 cell
does not fit, the "Terminal too small" message is shown. `--dump` uses a 120x40
virtual terminal and shows the same layout selection.

## Rules layer

`Rules/Game.cs` implements the rules and `IBoardView` itself, so the shell and
renderer read the game directly with no copied state to keep in sync.

- Mines are placed on the first reveal, excluding the clicked cell and its eight
  neighbours when the board has room. If the 3x3 zone leaves too little space
  for the mines, only the clicked cell is excluded; the configuration invariant
  `mines < width * height` guarantees that this always fits. The first click
  therefore never explodes and always opens a region (or wins outright on a
  tiny board).
- A reveal on a zero-adjacent cell floods its neighbours iteratively, skipping
  flagged cells.
- Flags are unlimited and counted. Revealing a flagged or already-revealed cell,
  and any reveal/flag after the game ends, does nothing.
- **Chording:** a reveal on a revealed number opens all covered, unflagged
  neighbours when the adjacent flag count matches the number. If a flag is wrong,
  chording can uncover a mine and lose. It does nothing on a zero-adjacent cell
  or with the wrong flag count.
- Hitting a mine loses and turns every mine face up: `X` on the one that
  exploded (with the four spikes), `@` on the rest. Revealing every non-mine
  cell wins, and a win also turns every mine face up as an intact `@`.
- Placement uses the game's `Random`. With `--seed N` the layout is reproducible
  as long as the same cell is revealed first; a different first click changes
  the excluded zone and therefore the layout.

`Presentation/IBoardHooks.cs` remains the seam between shell and rules:

```csharp
public interface IBoardHooks
{
    void OnReveal(int x, int y) { }        // Enter/Space or left click (chords a revealed number)
    void OnFlagToggle(int x, int y) { }    // F or right click
    void OnCursorMoved(int x, int y) { }
    void OnQuit() { }
}
```

`GameShell` never mutates the board. It reports events, then redraws, so the
screen always reflects the model. `Presentation/GameHooks.cs` forwards the
reveal and flag events to `Game`.

The renderer is tested against hand-built boards (`tests/Sapper.Tests/Fixtures/Board.cs`),
so the screen can be checked in every state without playing a round.

## Tests

```bash
cd tests/Sapper.Tests && dotnet test
```

The tests cover the renderer's layout rules (legend order and spacing, the
blank line before the timer, forced stacked layout), the rules' win and loss
outcomes, restart with the same seed, and the command-line parser.

## Project layout

```
Program.cs                    console: argument parsing, composition
Presentation/GameShell.cs     console: input loop, cursor movement, restart, hook dispatch, redraw
Presentation/TerminalInput.cs console: byte decoder (plain keys, arrows, SGR mouse)
Presentation/TerminalSession.cs console: raw mode, alternate screen, mouse reporting
Presentation/RunOptions.cs    console: command-line options
sapper.json                   named board presets for the console

Sapper.Core/                  shared library, no UI dependencies
  Model/CellState.cs          the five visible states
  Model/GameStatus.cs         Playing/Won/Lost, as the presentation sees it
  Model/IBoardView.cs         read-only port the renderer and shell depend on
  Rules/Game.cs               mine placement, reveals, flags, win/loss
  Configuration/BoardPreset.cs        named board setup and config errors
  Configuration/BoardSetup.cs         size rules shared by every front end
  Configuration/ConfigurationStore.cs sapper.json parser (file or text)
  Presentation/BoardRenderer.cs       pure board + cursor -> text lines
  Presentation/BoardMetrics.cs        cell geometry, frame size and hit-testing
  Presentation/AnsiRuns.cs            SGR text -> styled runs, for the browser
  Presentation/IBoardHooks.cs         the rule seams
  Presentation/GameHooks.cs           adapter from hooks to Rules/Game
  Presentation/InputEvent.cs          decoded user intents

Sapper.Web/                   Blazor WebAssembly front end
  Pages/Home.razor            query parsing, keys and pointer, timer, rendering
  GameRequest.cs              query string -> game options
  wwwroot/js/terminal.js      maps mouse position to board cell
  wwwroot/sapper.json         presets for the browser build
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
- **First-click safety** is implemented by deferring placement: `Game` starts
  with no mines and lays them out on the first reveal around the safe zone.

## Browser version

`Sapper.Web` is a Blazor WebAssembly app. It runs entirely in the browser, so
it needs no server beyond static file hosting.

```bash
cd Sapper.Web && dotnet run                  # development server
dotnet publish Sapper.Web -c Release         # static files in bin/Release/net11.0/publish/wwwroot
```

The page draws the console's side layout at the default 3x3 tiles, with the
same colours, legend and timer, and the same keys and mouse actions. The browser
has no quit command, since a page cannot close itself, so the footer omits
Q/Esc.

Touch screens have no right click, so the panel has a `[ Flag mode: off ]` line
above the footer. It is grey when off and orange when on. Clicking it switches
the mode on. While it is on, a tap on a
covered cell flags or unflags it, and a tap on a revealed number still chords.
The F key works in either mode.

Query parameters take the same names as the console flags:

| Parameter | Meaning |
|-----------|---------|
| `width`, `height` | board size, 1-100 |
| `mines` | mine count |
| `config` | preset name from `Sapper.Web/wwwroot/sapper.json` |
| `seed` | reproducible layout for the same first click |

For example, `/?config=expert&seed=7` or `/?width=16&height=16&mines=40`. Explicit
sizes override the preset, as they do on the console. Invalid values show an
error on the page instead of starting a board.

The web build reads presets from `wwwroot/sapper.json`, which is a copy of the
root `sapper.json`. Edit the copy to change the presets for the browser build.
Compact and stacked layouts, `--cell`, and `--dump` are console-only.
