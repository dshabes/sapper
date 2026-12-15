using System.Globalization;
using System.Text;
using Sapper.Model;

namespace Sapper.Presentation;

/// <summary>
/// Turns a board plus a cursor position into lines of text. Pure: no console
/// access, so it can be unit-tested or dumped to a file.
///
/// Each cell occupies a <see cref="BoardMetrics.CellWidth"/> x
/// <see cref="BoardMetrics.CellHeight"/> block. The state glyph sits in the
/// middle of that block; the rest is blank. The cursor highlights the whole
/// block, while the logical cursor remains a board cell, so one arrow press
/// moves one cell rather than one terminal character.
///
/// State glyphs are ASCII, and digits are reserved for uncovered cells:
///
///   #  covered (unknown)          !  flagged by the user
///   X  the mine that exploded     @  an intact mine, shown when the round ends
///   1-8  count of mines in the 8 surrounding cells
///   (blank)  uncovered with zero neighbouring mines
///
/// States may also provide art for blocks of at least 3x3. The art is
/// centred in the block, and each state gets its own background colour, so a
/// covered tile, a flag, an intact mine and the exploded mine stay distinct
/// even when they sit next to each other. Covered cells alternate between two
/// greens by board position: a single centred hash has no edge glyph to
/// separate neighbours, so the shade change is what keeps each tile visible.
/// Green keeps the field clear of the yellow cursor highlight and the orange
/// flags.
/// Flags use a centred `!` on an orange checkerboard: the glyph alone separates
/// them from covered cells, and the two shades keep a lump of flags readable.
/// </summary>
public sealed class BoardRenderer
{
    private const string Reset = "\x1b[0m";

    /// <summary>
    /// Five-row glyphs for the large timer. Each digit is three columns wide;
    /// two spaces separate neighbouring digits so the clock stays airy.
    /// </summary>
    private static readonly string[][] ClockDigits =
    {
        new[] { "###", "# #", "# #", "# #", "###" }, // 0
        new[] { " # ", "## ", " # ", " # ", "###" }, // 1
        new[] { "###", "  #", "###", "#  ", "###" }, // 2
        new[] { "###", "  #", "###", "  #", "###" }, // 3
        new[] { "# #", "# #", "###", "  #", "  #" }, // 4
        new[] { "###", "#  ", "###", "  #", "###" }, // 5
        new[] { "###", "#  ", "###", "# #", "###" }, // 6
        new[] { "###", "  #", "  #", "  #", "  #" }, // 7
        new[] { "###", "# #", "###", "# #", "###" }, // 8
        new[] { "###", "# #", "###", "  #", "###" }, // 9
    };

    /// <summary>
    /// Flag art for cells of at least 3x3: a single centred bang, the same
    /// silhouette as the compact glyph. The cell background is what carries the
    /// state, alternating between two oranges so a lump of flagged cells keeps
    /// visible edges.
    ///
    ///   ...
    ///   .!.
    ///   ...
    /// </summary>
    private static readonly string[] FlagArt = { "...", ".!.", "..." };

    /// <summary>
    /// Covered-cell art: a single hash centred in the block.
    ///
    ///   ...
    ///   .#.
    ///   ...
    ///
    /// A dot is a blank. One glyph cannot touch an edge, so no two tiles share
    /// a glyph even though the field has no separator columns. The cell
    /// background carries the state, and it alternates between two greens by
    /// board position so neighbouring covered cells stay distinguishable.
    /// </summary>
    private static readonly string[] CoveredArt = { "...", ".#.", "..." };

    /// <summary>
    /// Two shades of the covered tile. Alternating them by board position
    /// gives the field a checkerboard, which is what keeps single-hash cells
    /// from merging into one flat block. Green stays clear of the yellow cursor
    /// highlight and the orange flags.
    /// </summary>
    private const string CoveredShadeEven = "48;5;28";   // #008700 green
    private const string CoveredShadeOdd = "48;5;34";    // #00af00 bright green

    /// <summary>Hash colour for the covered tile: white.</summary>
    private const string CoveredForeground = "38;5;231"; // #ffffff

    /// <summary>
    /// Two shades of the flagged tile, both orange. Flags are marks the player
    /// places, so they are often adjacent; alternating the shades keeps a run of
    /// them from reading as one solid block.
    /// </summary>
    private const string FlagShadeEven = "48;5;130";    // #af5f00 orange brown
    private const string FlagShadeOdd = "48;5;166";     // #d75f00 cone orange

    /// <summary>Bang colour for the flagged tile: pale orange.</summary>
    private const string FlagForeground = "38;5;222";   // #ffd787

    /// <summary>
    /// Revealed-mine art: a round body with no spikes. Spikes are reserved for
    /// the exploded mine, so the two tiles differ by shape as well as colour.
    ///
    ///   ...
    ///   .@.
    ///   ...
    /// </summary>
    private static readonly string[] MineArt = { "...", ".@.", "..." };

    /// <summary>
    /// Exploded-mine art: the intact body replaced by an X, with four spikes so
    /// the explosion stands out. The whole block gets a red background.
    ///
    ///   .*.
    ///   *X*
    ///   .*.
    /// </summary>
    private static readonly string[] ExplodedMineArt = { ".*.", "*X*", ".*." };

    private readonly bool _color;
    private readonly bool _showQuit;

    public BoardRenderer(bool color, bool showQuit = true)
    {
        _color = color;
        _showQuit = showQuit;
    }

    /// <param name="note">
    /// Optional status suffix, used to explain an automatically reduced cell
    /// size when the requested one does not fit the terminal.
    /// </param>
    /// <param name="elapsedSeconds">
    /// Round time in whole seconds. The shell owns the clock so the renderer
    /// stays pure; it only decides how to draw the value.
    /// </param>
    public IReadOnlyList<string> Render(
        IBoardView board,
        int cursorX,
        int cursorY,
        int columns,
        BoardMetrics metrics,
        string? note = null,
        long elapsedSeconds = 0,
        bool? flagMode = null)
    {
        IReadOnlyList<string> frame = RenderFrame(board, cursorX, cursorY, metrics);

        return metrics.SidePanel
            ? RenderSide(board, cursorX, cursorY, columns, metrics, note, frame, elapsedSeconds, flagMode)
            : RenderStacked(board, cursorX, cursorY, columns, metrics, note, frame, elapsedSeconds);
    }

    /// <summary>Top border, cell rows and bottom border, without any messages.</summary>
    private IReadOnlyList<string> RenderFrame(
        IBoardView board,
        int cursorX,
        int cursorY,
        BoardMetrics metrics)
    {
        var frame = new List<string>(metrics.FrameHeight(board.Height))
        {
            Border(board.Width, metrics),
        };

        for (int y = 0; y < board.Height; y++)
        {
            for (int subRow = 0; subRow < metrics.CellHeight; subRow++)
            {
                var row = new StringBuilder();
                row.Append(' ', BoardMetrics.LeftMargin).Append('|');

                for (int x = 0; x < board.Width; x++)
                {
                    row.Append(RenderCellRow(
                        board.GetState(x, y),
                        board.GetAdjacentMines(x, y),
                        isCursor: x == cursorX && y == cursorY,
                        subRow,
                        x,
                        y,
                        metrics));
                }

                row.Append('|');
                frame.Add(row.ToString());
            }
        }

        frame.Add(Border(board.Width, metrics));
        return frame;
    }

    private IReadOnlyList<string> RenderStacked(
        IBoardView board,
        int cursorX,
        int cursorY,
        int columns,
        BoardMetrics metrics,
        string? note,
        IReadOnlyList<string> frame,
        long elapsedSeconds)
    {
        var lines = new List<string>(metrics.TotalHeight(board.Height))
        {
            string.Empty,
            Title(board, columns),
            string.Empty,
        };

        lines.AddRange(frame);
        lines.Add(string.Empty);
        lines.Add(Fit(Status(board, cursorX, cursorY, note), columns));
        AppendLegend(lines, metrics, columns, wrap: false);
        AppendTimer(lines, metrics, columns, elapsedSeconds);
        AppendFooter(lines, board, columns, wrap: false);

        return lines;
    }

    /// <summary>
    /// Field on the left, then the messages in a panel to its right. The
    /// footer is pushed down to the bottom border's row so a tall field does
    /// not leave an unbalanced block of empty text.
    /// </summary>
    private IReadOnlyList<string> RenderSide(
        IBoardView board,
        int cursorX,
        int cursorY,
        int columns,
        BoardMetrics metrics,
        string? note,
        IReadOnlyList<string> frame,
        long elapsedSeconds,
        bool? flagMode)
    {
        int panelWidth = metrics.PanelWidth(columns, board.Width);
        List<string> top = SidePanelTop(
            board, cursorX, cursorY, note, metrics, panelWidth, elapsedSeconds);

        var bottom = new List<string>();
        AppendFooter(bottom, board, panelWidth, wrap: true, flagMode);

        int bottomStart = Math.Max(top.Count, frame.Count - bottom.Count);
        int total = Math.Max(frame.Count, bottomStart + bottom.Count);

        var lines = new List<string>(total);
        for (int i = 0; i < total; i++)
        {
            string left = i < frame.Count ? frame[i] : string.Empty;
            string right =
                i < top.Count ? top[i]
                : i >= bottomStart ? bottom[i - bottomStart]
                : string.Empty;

            lines.Add(ComposeLine(left, i < frame.Count, right, metrics, board.Width));
        }

        return lines;
    }

    private List<string> SidePanelTop(
        IBoardView board,
        int cursorX,
        int cursorY,
        string? note,
        BoardMetrics metrics,
        int panelWidth,
        long elapsedSeconds)
    {
        var lines = new List<string>();
        string plainTitle = PlainTitle(board);

        if (_color && plainTitle.Length <= panelWidth)
        {
            lines.Add(ColouredTitle(board));
        }
        else
        {
            AppendWrapped(lines, plainTitle, panelWidth);
        }

        lines.Add(string.Empty);
        AppendWrapped(lines, Status(board, cursorX, cursorY, note), panelWidth);
        lines.Add(string.Empty);
        AppendLegend(lines, metrics, panelWidth, wrap: true);
        lines.Add(string.Empty);
        AppendTimer(lines, metrics, panelWidth, elapsedSeconds);
        return lines;
    }

    private static string ComposeLine(
        string left,
        bool hasFrame,
        string right,
        BoardMetrics metrics,
        int boardWidth)
    {
        if (right.Length == 0)
        {
            return left;
        }

        int visible = hasFrame ? metrics.FrameWidth(boardWidth) : 0;
        int padding = Math.Max(0, metrics.PanelColumn(boardWidth) - visible);
        return left + new string(' ', padding) + right;
    }

    /// <summary>
    /// Word wrap for the plain-text panel messages. Phrases separated by
    /// three spaces (legend entries, footer actions) are kept together, so
    /// "@ mine" does not split across lines when a message wraps.
    /// </summary>
    private static void AppendWrapped(List<string> lines, string text, int width)
    {
        if (width <= 0)
        {
            lines.Add(text.Trim());
            return;
        }

        foreach (string item in text.Trim().Split(
            "   ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            List<string> parts = WrapLongItem(item, width);
            for (int i = 0; i < parts.Count; i++)
            {
                string part = parts[i];
                bool joinsPrevious = i == 0
                    && lines.Count > 0
                    && lines[^1].Length > 0
                    && lines[^1].Length + 3 + part.Length <= width;

                if (joinsPrevious)
                {
                    lines[^1] += "   " + part;
                }
                else
                {
                    lines.Add(part);
                }
            }
        }
    }

    /// <summary>Splits one item that is itself wider than the panel.</summary>
    private static List<string> WrapLongItem(string item, int width)
    {
        var parts = new List<string>();
        string rest = item;

        while (rest.Length > width)
        {
            int cut = rest.LastIndexOf(' ', width);
            if (cut <= 0)
            {
                cut = width;
            }

            parts.Add(rest[..cut].TrimEnd());
            rest = rest[cut..].TrimStart();
        }

        parts.Add(rest);
        return parts;
    }

    private static string PlainTitle(IBoardView board)
    {
        string mines = board.MineCount == 1 ? "1 mine" : $"{board.MineCount} mines";
        return $"SAPPER   {board.Width}x{board.Height}, {mines}";
    }

    private string Title(IBoardView board, int columns)
    {
        string plain = PlainTitle(board);

        // The title has no left margin, so it must not wrap on a narrow
        // terminal; wrapping would shift the whole frame and break the mouse.
        if (!_color || plain.Length > columns)
        {
            return Fit(plain, columns);
        }

        return ColouredTitle(board);
    }

    private string ColouredTitle(IBoardView board)
    {
        string mines = board.MineCount == 1 ? "1 mine" : $"{board.MineCount} mines";
        string setup = $"{board.Width}x{board.Height}, {mines}";
        return $"\x1b[1;96mSAPPER{Reset} \x1b[90m{setup}{Reset}";
    }

    private static string Border(int width, BoardMetrics metrics) =>
        "  +" + new string('-', width * metrics.CellWidth) + "+";

    private static string Status(IBoardView board, int cursorX, int cursorY, string? note)
    {
        // Keep the coordinate field a fixed width so moving between one- and
        // two-digit positions does not shift the rest of the status line.
        int xWidth = Math.Max(1, (board.Width - 1).ToString().Length);
        int yWidth = Math.Max(1, (board.Height - 1).ToString().Length);
        string position =
            $"({cursorX.ToString().PadLeft(xWidth)},{cursorY.ToString().PadLeft(yWidth)})";
        string status =
            $"  {position}   mines {board.MineCount}   flags {board.FlagsUsed}";
        return note is null ? status : $"{status}   {note}";
    }

    /// <summary>Key hints shown while the round is in play.</summary>
    private static readonly (string Key, string Action)[] ControlHints =
    {
        ("↑↓←→", "move"),
        ("Enter/Space/LMB", "reveal"),
        ("F/RMB", "flag"),
    };

    /// <summary>Commands that stay available after the round ends.</summary>
    private static readonly (string Key, string Action)[] CommandHints =
    {
        ("R", "restart"),
        ("Q/Esc", "quit"),
    };

    private IReadOnlyList<(string Key, string Action)> Commands =>
        _showQuit ? CommandHints : CommandHints[..1];

    private const string KeyStyle = "\x1b[1;97m";   // bold white
    private const string HintStyle = "\x1b[90m";    // grey

    private const string CompactLegend =
        "  # covered   ! flagged   @ mine   X exploded";

    /// <summary>
    /// What the numbers mean, in words, on a single line under the state list.
    /// </summary>
    private const string MineCountNote =
        "  Revealed number counts surrounding mines";

    /// <summary>
    /// Appends the footer. While playing it shows the movement and action keys
    /// on one line and the restart/quit commands on a separate line; after a
    /// win or a loss the keys are replaced by a bright result banner.
    /// </summary>
    private void AppendFooter(List<string> lines, IBoardView board, int width, bool wrap, bool? flagMode = null)
    {
        if (flagMode is { } flagging)
        {
            string label = $"  [ Flag mode: {(flagging ? "ON" : "OFF")} ]";
            string style = flagging ? "\x1b[1;97;48;5;166m" : "\x1b[1;97;48;5;240m";
            lines.Add(Fit(_color ? $"{style}{label}{Reset}" : label, width));
        }

        if (board.Status != GameStatus.Playing)
        {
            lines.Add(Banner(board.Status, width));
            AppendHints(lines, Commands, width, wrap: false);
            return;
        }

        AppendHints(lines, ControlHints, width, wrap);
        AppendHints(lines, Commands, width, wrap);
    }

    /// <summary>
    /// Lays out one group of key hints. Colour escapes do not count towards the
    /// width, so a styled key wraps exactly like its plain text.
    /// </summary>
    private void AppendHints(
        List<string> lines,
        IReadOnlyList<(string Key, string Action)> hints,
        int width,
        bool wrap)
    {
        const int Indent = 2;
        const int Gap = 3;

        var line = new StringBuilder(Indent);
        line.Append(' ', Indent);
        int visible = Indent;

        foreach ((string key, string action) in hints)
        {
            int itemVisible = key.Length + 1 + action.Length;
            int gap = visible > Indent ? Gap : 0;

            if (wrap && visible > Indent && visible + gap + itemVisible > width)
            {
                lines.Add(Fit(line.ToString(), width));
                line.Clear().Append(' ', Indent);
                visible = Indent;
                gap = 0;
            }

            if (gap > 0)
            {
                line.Append(' ', gap);
                visible += gap;
            }

            if (_color)
            {
                line.Append(KeyStyle).Append(key).Append(Reset)
                    .Append(' ')
                    .Append(HintStyle).Append(action).Append(Reset);
            }
            else
            {
                line.Append(key).Append(' ').Append(action);
            }

            visible += itemVisible;
        }

        lines.Add(Fit(line.ToString(), width));
    }

    /// <summary>
    /// The result message that replaces the controls after a round. In colour
    /// mode it fills the available width with a solid green or red bar so the
    /// result reads at a glance; plain mode keeps the same text on one line.
    /// </summary>
    private string Banner(GameStatus status, int width)
    {
        string message = status == GameStatus.Won
            ? "*** YOU WON! :-) ***"
            : "*** KABOOM! :-( ***";

        if (!_color || width <= 2)
        {
            return Fit("  " + message, width);
        }

        // Explicit 256-colour codes keep the contrast predictable across
        // terminal themes: black on a pure green bar for a win, white on red
        // for a loss.
        string style = status == GameStatus.Won
            ? "1;38;5;16;48;5;46"   // bold black on #00ff00
            : "1;97;41";            // bold white on red

        int inner = width - 2;
        string body = " " + message + " ";
        if (body.Length > inner)
        {
            body = body[..inner];
        }

        int left = (inner - body.Length) / 2;
        string padded = new string(' ', left) + body + new string(' ', inner - left - body.Length);
        return $"\x1b[{style}m  {padded}{Reset}";
    }

    /// <summary>
    /// Legend rows for the art tiles. Covered, flagged, intact-mine and
    /// exploded-mine tiles are painted the way the board paints them, so the
    /// legend shows real coloured tiles rather than bare ASCII art.
    /// </summary>
    private IReadOnlyList<string> ArtLegend()
    {
        string[] flags = Art(CellState.Flagged)!;

        return new[]
        {
            LegendRow(
                LegendTileRow(CellState.Covered, CoveredArt, 0),
                LegendTileRow(CellState.Flagged, flags, 0),
                LegendTileRow(CellState.Mine, MineArt, 0),
                LegendTileRow(CellState.ExplodedMine, ExplodedMineArt, 0)),
            LegendRow(
                LegendTileRow(CellState.Covered, CoveredArt, 1),
                LegendTileRow(CellState.Flagged, flags, 1),
                LegendTileRow(CellState.Mine, MineArt, 1),
                LegendTileRow(CellState.ExplodedMine, ExplodedMineArt, 1)),
            LegendRow(
                LegendTileRow(CellState.Covered, CoveredArt, 2),
                LegendTileRow(CellState.Flagged, flags, 2),
                LegendTileRow(CellState.Mine, MineArt, 2),
                LegendTileRow(CellState.ExplodedMine, ExplodedMineArt, 2)),
            LegendRow("covered", "flagged", "mine", "exploded"),
        };
    }

    /// <summary>
    /// One row of a painted legend tile. In colour mode a dot becomes a blank on
    /// the tile background, exactly like a cell on the board.
    /// </summary>
    private string LegendTileRow(CellState state, string[] art, int row)
    {
        if (!_color)
        {
            return art[row];
        }

        string blank = ArtStyle(state, 0, 0)!;
        var line = new StringBuilder(art[row].Length * 20);

        foreach (char ch in art[row])
        {
            line.Append('\u001b').Append('[')
                .Append(ch == '.' ? blank : ArtStyle(state, 0, 0))
                .Append('m')
                .Append(ch == '.' ? ' ' : ch);
        }

        return line.Append(Reset).ToString();
    }

    /// <summary>
    /// Lays out four legend entries so each tile sits directly above its name.
    /// The names are wider than the 3x3 tiles, so every column is 10 characters
    /// wide; the whole line is exactly 40 columns at most. Padding ignores
    /// colour escapes so a painted tile lines up like a plain one.
    /// </summary>
    private static string LegendRow(string a, string b, string c, string d) =>
        "  " + PadVisible(a, 10) + PadVisible(b, 10) + PadVisible(c, 10) + d;

    private static string PadVisible(string text, int width)
    {
        int visible = VisibleLength(text);
        return visible >= width ? text : text + new string(' ', width - visible);
    }

    /// <summary>
    /// Appends the legend. The compact state line wraps in the side panel and is
    /// clipped in the fixed-width stacked layout; the art legend is already
    /// split into fixed rows and only needs clipping. In the side panel a blank
    /// line separates the state list from the one-line explanation of the
    /// numbers; the stacked layout keeps them together to save rows.
    /// </summary>
    private void AppendLegend(List<string> lines, BoardMetrics metrics, int width, bool wrap)
    {
        if (UseArt(metrics))
        {
            foreach (string line in ArtLegend())
            {
                lines.Add(Fit(line, width));
            }
        }
        else if (wrap)
        {
            AppendWrapped(lines, CompactLegend, width);
        }
        else
        {
            lines.Add(Fit(CompactLegend, width));
        }

        if (wrap)
        {
            lines.Add(string.Empty);
        }

        AppendNote(lines, width);
    }

    /// <summary>
    /// Adds the one-line explanation of the numbers, wrapped at the panel edge
    /// with the same two-space indent as the rest of the legend.
    /// </summary>
    private static void AppendNote(List<string> lines, int width)
    {
        const int Indent = 2;
        string text = MineCountNote.Trim();

        if (width <= Indent)
        {
            lines.Add(Fit(text, width));
            return;
        }

        foreach (string part in WrapLongItem(text, width - Indent))
        {
            lines.Add(Fit(new string(' ', Indent) + part, width));
        }
    }

    /// <summary>
    /// Appends the round timer below the legend. Compact cells get one line of
    /// regular digits; art cells get a five-row font so the clock matches the
    /// scale of the tiles.
    /// </summary>
    private void AppendTimer(List<string> lines, BoardMetrics metrics, int width, long elapsedSeconds)
    {
        string digits = Math.Max(0, elapsedSeconds)
            .ToString(CultureInfo.InvariantCulture)
            .PadLeft(3, '0');

        string label = _color ? $"\x1b[38;5;34m  TIME{Reset}" : "  TIME";

        if (!UseArt(metrics))
        {
            string line = _color
                ? $"{label} \x1b[38;5;46m{digits}{Reset}"
                : $"{label} {digits}";
            lines.Add(Fit(line, width));
            return;
        }

        lines.Add(Fit(label, width));

        for (int row = 0; row < 5; row++)
        {
            var line = new StringBuilder("  ");
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0)
                {
                    line.Append("  ");
                }

                line.Append(ClockDigits[digits[i] - '0'][row]);
            }

            string text = line.ToString();
            lines.Add(Fit(_color ? $"\x1b[38;5;46m{text}{Reset}" : text, width));
        }
    }

    /// <summary>
    /// Renders one terminal row of one cell, always exactly
    /// <see cref="BoardMetrics.CellWidth"/> visible columns wide.
    /// </summary>
    private string RenderCellRow(
        CellState state,
        int adjacentMines,
        bool isCursor,
        int subRow,
        int cellX,
        int cellY,
        BoardMetrics metrics)
    {
        if (Art(state) is { } art && UseArt(metrics))
        {
            return RenderArtRow(state, art, subRow, isCursor, cellX, cellY, metrics);
        }

        bool centerRow = subRow == metrics.CenterRow;
        char glyph = centerRow ? Glyph(state, adjacentMines) : ' ';

        if (!_color)
        {
            if (!isCursor)
            {
                return centerRow ? CellText(glyph, metrics) : BlankCell(metrics);
            }

            // No reverse video in plain mode, so outline the whole padded cell.
            if (metrics.CellWidth == 2)
            {
                return centerRow ? $">{glyph}" : "><";
            }

            var chars = new char[metrics.CellWidth];
            Array.Fill(chars, ' ');
            chars[0] = '>';
            chars[^1] = '<';
            if (centerRow)
            {
                chars[metrics.CenterColumn] = glyph;
            }

            return new string(chars);
        }

        if (!isCursor && !centerRow)
        {
            // Nothing visible on the padded rows of a non-cursor cell.
            return BlankCell(metrics);
        }

        string visible = centerRow ? CellText(glyph, metrics) : BlankCell(metrics);
        string style = Style(state, adjacentMines, isCursor);
        return $"\x1b[{style}m{visible}{Reset}";
    }

    /// <summary>
    /// Art for states that fill a whole block, or null when the state only
    /// needs the single-glyph rendering used by the compact 2x1 cell.
    /// </summary>
    private static string[]? Art(CellState state) => state switch
    {
        CellState.Covered => CoveredArt,
        CellState.Flagged => FlagArt,
        CellState.Mine => MineArt,
        CellState.ExplodedMine => ExplodedMineArt,
        _ => null,
    };

    /// <summary>True when the cell block is big enough to show state art.</summary>
    private static bool UseArt(BoardMetrics metrics) =>
        BoardMetrics.UsesArt(metrics.CellWidth, metrics.CellHeight);

    /// <summary>
    /// Renders one terminal row of a cell that has art. The art is centred in
    /// the block; any remaining rows and columns stay blank.
    /// </summary>
    private string RenderArtRow(
        CellState state,
        string[] art,
        int subRow,
        bool isCursor,
        int cellX,
        int cellY,
        BoardMetrics metrics)
    {
        int top = (metrics.CellHeight - art.Length) / 2;
        int left = (metrics.CellWidth - art[0].Length) / 2;

        var chars = new char[metrics.CellWidth];
        var styles = new string?[metrics.CellWidth];
        Array.Fill(chars, ' ');

        // The state background fills the whole cell, including the blank dots
        // in the art, so the block reads as one coloured tile.
        string? blankStyle = ArtStyle(state, cellX, cellY);
        if (blankStyle is not null)
        {
            Array.Fill(styles, blankStyle);
        }

        int artRow = subRow - top;
        if (artRow >= 0 && artRow < art.Length)
        {
            string line = art[artRow];
            for (int i = 0; i < line.Length; i++)
            {
                int column = left + i;
                if (line[i] == '.' || column < 0 || column >= chars.Length)
                {
                    continue;
                }

                chars[column] = line[i];
                styles[column] = ArtStyle(state, cellX, cellY);
            }
        }

        if (!_color)
        {
            // Plain mode has no reverse video and no spare column for an
            // outline, so mark the cursor on the cell's left edge instead of
            // erasing the art.
            if (isCursor)
            {
                chars[0] = '>';
            }

            return new string(chars);
        }

        return Emit(chars, styles, isCursor);
    }

    /// <summary>
    /// Background colour that identifies the state. Revealed cells keep the
    /// terminal's own background.
    /// </summary>
    private static string? ArtBackground(CellState state, int cellX, int cellY) => state switch
    {
        // Alternating the two shades by board position keeps each covered cell
        // visible as its own tile. Every other state uses one flat colour.
        CellState.Covered => (cellX + cellY) % 2 == 0 ? CoveredShadeEven : CoveredShadeOdd,
        CellState.Flagged => (cellX + cellY) % 2 == 0 ? FlagShadeEven : FlagShadeOdd,
        CellState.Mine => "48;5;58",       // dark olive
        CellState.ExplodedMine => "41",       // bright red, like the explosion
        _ => null,
    };

    /// <summary>
    /// Foreground colour for an art character or for the blank fill of a cell.
    /// The blank foreground matters when the cursor reverses the block.
    /// </summary>
    private static string ArtForeground(CellState state) => state switch
    {
        CellState.Covered => CoveredForeground,             // muted grey hash
        CellState.Flagged => FlagForeground,                // pale red hash
        CellState.Mine => "97",                            // white body on olive
        CellState.ExplodedMine => "97",                      // white burst on red
        _ => "37",
    };

    /// <summary>Complete SGR style for an art character or blank fill.</summary>
    private static string? ArtStyle(CellState state, int cellX, int cellY)
    {
        string? background = ArtBackground(state, cellX, cellY);
        return background is null
            ? null
            : $"{ArtForeground(state)};{background}";
    }

    /// <summary>
    /// Writes the row in as few colour spans as possible. With the cursor
    /// active every span also reverses, so the whole block is highlighted.
    /// </summary>
    private static string Emit(char[] chars, string?[] styles, bool isCursor)
    {
        var output = new StringBuilder(chars.Length + 16);
        int i = 0;

        while (i < chars.Length)
        {
            string? style = EffectiveStyle(styles[i], isCursor);
            int end = i + 1;
            while (end < chars.Length && EffectiveStyle(styles[end], isCursor) == style)
            {
                end++;
            }

            string run = new string(chars, i, end - i);
            if (style is null)
            {
                output.Append(run);
            }
            else
            {
                output.Append("\x1b[").Append(style).Append('m').Append(run).Append(Reset);
            }

            i = end;
        }

        return output.ToString();
    }

    private static string? EffectiveStyle(string? style, bool isCursor) =>
        !isCursor ? style : style is null ? "7" : $"7;{style}";

    private static char Glyph(CellState state, int adjacentMines) => state switch
    {
        CellState.Covered => '#',
        CellState.Flagged => '!',
        CellState.Mine => '@',
        CellState.ExplodedMine => 'X',
        CellState.Revealed => adjacentMines <= 0 ? ' ' : (char)('0' + Math.Min(adjacentMines, 9)),
        _ => '?',
    };

    private static string CellText(char glyph, BoardMetrics metrics)
    {
        int right = metrics.CellWidth - metrics.CenterColumn - 1;
        return new string(' ', metrics.CenterColumn) + glyph + new string(' ', right);
    }

    private static string BlankCell(BoardMetrics metrics) => new(' ', metrics.CellWidth);

    private static string Style(CellState state, int adjacentMines, bool isCursor)
    {
        // A revealed cell is highlighted with a solid yellow background rather
        // than reverse video: reversing would make the background take on the
        // digit's colour, which changes from cell to cell. The digit is forced
        // to black so it reads on the bright highlight.
        if (isCursor && state == CellState.Revealed)
        {
            return "38;5;16;48;5;220";
        }

        var codes = new List<string>(3);
        if (isCursor)
        {
            codes.Add("7"); // reverse video, applied to the whole cell block
        }

        switch (state)
        {
            case CellState.Covered:
                codes.Add("90");
                break;
            case CellState.Flagged:
                codes.Add("91");
                break;
            case CellState.Mine:
                codes.Add("93");
                break;
            case CellState.ExplodedMine:
                codes.Add("97");
                codes.Add("41");
                break;
            case CellState.Revealed:
                codes.Add(NumberColor(adjacentMines));
                break;
        }

        return string.Join(';', codes);
    }

    private static string NumberColor(int adjacentMines) => Math.Clamp(adjacentMines, 1, 8) switch
    {
        1 => "94",
        2 => "92",
        3 => "91",
        4 => "95",
        5 => "93",
        6 => "96",
        7 => "97",
        _ => "90",
    };

    /// <summary>
    /// Clips text to a number of visible columns. Colour escapes do not count
    /// towards the width, and a clipped coloured run is closed with a reset so
    /// the cut cannot leak colour into the rest of the line.
    /// </summary>
    private static string Fit(string text, int columns)
    {
        if (columns <= 0)
        {
            return string.Empty;
        }

        if (VisibleLength(text) <= columns)
        {
            return text;
        }

        var fitted = new StringBuilder(text.Length);
        bool styled = false;
        int visible = 0;

        for (int i = 0; i < text.Length && visible < columns; i++)
        {
            if (TrySkipEscape(text, i, out int next))
            {
                fitted.Append(text, i, next - i);
                styled = true;
                i = next - 1;
                continue;
            }

            fitted.Append(text[i]);
            visible++;
        }

        return styled ? fitted.Append(Reset).ToString() : fitted.ToString();
    }

    /// <summary>
    /// Visible columns in text that may contain SGR escapes.
    /// </summary>
    private static int VisibleLength(string text)
    {
        int visible = 0;

        for (int i = 0; i < text.Length; i++)
        {
            if (TrySkipEscape(text, i, out int next))
            {
                i = next - 1;
                continue;
            }

            visible++;
        }

        return visible;
    }

    /// <summary>
    /// Recognises one SGR escape and reports the index just past it.
    /// </summary>
    private static bool TrySkipEscape(string text, int start, out int next)
    {
        next = start;

        if (text[start] != '\u001b' || start + 1 >= text.Length || text[start + 1] != '[')
        {
            return false;
        }

        int end = text.IndexOf('m', start + 2);
        if (end < 0)
        {
            return false;
        }

        next = end + 1;
        return true;
    }
}
