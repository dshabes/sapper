using System.Text;
using Minesweeper.Model;

namespace Minesweeper.Presentation;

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
///   X  the mine that exploded     *  other mines, shown after a loss
///   1-8  mines in the neighbouring cells
///   (blank)  uncovered with zero neighbouring mines
///
/// States may also provide art for blocks of at least 3x3. The art is
/// centred in the block, and each state gets its own background colour, so a
/// covered tile, a flag, an intact mine and the exploded mine stay distinct
/// even when they sit next to each other.
/// </summary>
public sealed class BoardRenderer
{
    private const string Reset = "\x1b[0m";

    /// <summary>
    /// Flag art for cells of at least 3x3: a grey pole with a red pennant.
    ///
    ///   |##
    ///   |#.
    ///   |..
    ///
    /// A dot is a blank. Keeping the pole at the left edge stops adjacent
    /// flags from merging into one solid band.
    /// </summary>
    private static readonly string[] FlagArt = { "|##", "|#.", "|.." };

    /// <summary>
    /// Covered-cell art: a 2x2 tile in the top-left of the block. Leaving the
    /// right column and bottom row blank keeps the tile glyphs from merging
    /// into one solid block even though the field has no separator columns.
    ///
    ///   ##.
    ///   ##.
    ///   ...
    /// </summary>
    private static readonly string[] CoveredArt = { "##.", "##.", "..." };

    /// <summary>
    /// Revealed-mine art: a round body with four spikes.
    ///
    ///   .*.
    ///   *@*
    ///   .*.
    /// </summary>
    private static readonly string[] MineArt = { ".*.", "*@*", ".*." };

    /// <summary>
    /// Exploded-mine art: the same silhouette as an intact mine, with an X
    /// body. The whole block gets a red background so the explosion stands
    /// out from the other revealed mines.
    ///
    ///   .*.
    ///   *X*
    ///   .*.
    /// </summary>
    private static readonly string[] BlownMineArt = { ".*.", "*X*", ".*." };

    private readonly bool _color;

    public BoardRenderer(bool color) => _color = color;

    /// <param name="note">
    /// Optional status suffix, used to explain an automatically reduced cell
    /// size when the requested one does not fit the terminal.
    /// </param>
    public IReadOnlyList<string> Render(
        IBoardView board,
        int cursorX,
        int cursorY,
        int columns,
        BoardMetrics metrics,
        string? note = null)
    {
        IReadOnlyList<string> frame = RenderFrame(board, cursorX, cursorY, metrics);

        return metrics.SidePanel
            ? RenderSide(board, cursorX, cursorY, columns, metrics, note, frame)
            : RenderStacked(board, cursorX, cursorY, columns, metrics, note, frame);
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
        IReadOnlyList<string> frame)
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
        lines.Add(string.Empty);
        lines.Add(Fit(Footer(board), columns));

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
        IReadOnlyList<string> frame)
    {
        int panelWidth = metrics.PanelWidth(columns, board.Width);
        List<string> top = SidePanelTop(board, cursorX, cursorY, note, metrics, panelWidth);

        var bottom = new List<string>();
        AppendWrapped(bottom, Footer(board), panelWidth);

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
        int panelWidth)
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
    /// "X exploded" does not split across lines when a message wraps.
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
        return $"MINESWEEPER   {board.Width}x{board.Height}, {mines}";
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
        return $"\x1b[1;96mMINESWEEPER{Reset} \x1b[90m{setup}{Reset}";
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

    private static string Footer(IBoardView board) => board.Status switch
    {
        GameStatus.Won => "  You cleared the field!   R restart   Q quit",
        GameStatus.Lost => "  Boom! You hit a mine.   R restart   Q quit",
        _ => "  Arrows move   Enter reveal   F flag   C chord   R restart   Q quit",
    };

    private const string CompactLegend =
        "  # covered   ! flagged   X exploded   * mine   1-8 = adjacent mines";

    private static readonly string[] ArtLegend =
    {
        LegendRow(CoveredArt[0], FlagArt[0], MineArt[0], BlownMineArt[0]),
        LegendRow(CoveredArt[1], FlagArt[1], MineArt[1], BlownMineArt[1]),
        LegendRow(CoveredArt[2], FlagArt[2], MineArt[2], BlownMineArt[2]),
        LegendRow("covered", "flagged", "mine", "blown"),
        "  1-8 = adjacent mines",
    };

    /// <summary>
    /// Lays out four legend entries so each tile sits directly above its name.
    /// The names are wider than the 3x3 tiles, so the columns are 8, 8 and 7
    /// characters wide; the whole line is exactly 30 columns at most.
    /// </summary>
    private static string LegendRow(string a, string b, string c, string d) =>
        "  " + a.PadRight(8) + b.PadRight(8) + c.PadRight(7) + d;

    /// <summary>
    /// Appends the legend. The compact one wraps in the side panel and is
    /// clipped in the fixed-width stacked layout; the art legend is already
    /// split into fixed rows and only needs clipping.
    /// </summary>
    private static void AppendLegend(List<string> lines, BoardMetrics metrics, int width, bool wrap)
    {
        if (UseArt(metrics))
        {
            foreach (string line in ArtLegend)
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
        BoardMetrics metrics)
    {
        if (Art(state) is { } art && UseArt(metrics))
        {
            return RenderArtRow(state, art, subRow, isCursor, metrics);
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
    /// needs the single-glyph rendering used by the default 2x1 cell.
    /// </summary>
    private static string[]? Art(CellState state) => state switch
    {
        CellState.Covered => CoveredArt,
        CellState.Flagged => FlagArt,
        CellState.Mine => MineArt,
        CellState.BlownMine => BlownMineArt,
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
        BoardMetrics metrics)
    {
        int top = (metrics.CellHeight - art.Length) / 2;
        int left = (metrics.CellWidth - art[0].Length) / 2;

        var chars = new char[metrics.CellWidth];
        var styles = new string?[metrics.CellWidth];
        Array.Fill(chars, ' ');

        // The state background fills the whole cell, including the blank dots
        // in the art, so the block reads as one coloured tile.
        string? blankStyle = ArtStyle(state, glyph: null);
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
                styles[column] = ArtStyle(state, line[i]);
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
    private static string? ArtBackground(CellState state) => state switch
    {
        CellState.Covered => "48;5;236",   // very dark grey
        CellState.Flagged => "48;5;52",    // dark maroon
        CellState.Mine => "48;5;58",       // dark olive
        CellState.BlownMine => "41",       // bright red, like the explosion
        _ => null,
    };

    /// <summary>
    /// Foreground colour for an art character, or for the blank fill of a cell
    /// (glyph is null). The blank foreground matters when the cursor reverses
    /// the block.
    /// </summary>
    private static string ArtForeground(CellState state, char? glyph) => state switch
    {
        CellState.Covered => "37",                        // light grey tile
        CellState.Flagged => glyph switch
        {
            '|' => "37",                                  // grey pole
            '#' => "91",                                  // red pennant
            _ => "97",
        },
        CellState.Mine => glyph switch
        {
            '*' => "93",                                  // yellow spikes
            _ => "97",                                    // white body
        },
        CellState.BlownMine => "97",                      // white burst on red
        _ => "37",
    };

    /// <summary>Complete SGR style for an art character or blank fill.</summary>
    private static string? ArtStyle(CellState state, char? glyph)
    {
        string? background = ArtBackground(state);
        return background is null
            ? null
            : $"{ArtForeground(state, glyph)};{background}";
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
        CellState.Mine => '*',
        CellState.BlownMine => 'X',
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
        // A revealed cell is highlighted with a blue background rather than
        // reverse video: reversing would make the background take on the
        // digit's colour, which changes from cell to cell.
        if (isCursor && state == CellState.Revealed)
        {
            return "97;44";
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
            case CellState.BlownMine:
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

    private static string Fit(string text, int columns) =>
        columns <= 0 || text.Length <= columns ? text : text[..columns];
}
