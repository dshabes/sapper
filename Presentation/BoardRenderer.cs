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
/// centred in the block, so a pennant flag stays recognisable instead of
/// shrinking to a single thin `!`.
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
        var lines = new List<string>(metrics.FrameHeight(board.Height))
        {
            string.Empty,
            Title(board, columns),
            string.Empty,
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
                lines.Add(row.ToString());
            }
        }

        lines.Add(Border(board.Width, metrics));
        lines.Add(string.Empty);
        lines.Add(Fit(Status(board, cursorX, cursorY, note), columns));
        lines.Add(Fit(UseArt(metrics)
                ? "  # covered   |## flagged   X exploded   * mine   1-8 nearby"
                : "  # covered   ! flagged   X exploded   * mine   1-8 nearby",
            columns));
        lines.Add(string.Empty);
        lines.Add(Fit(Footer(board), columns));

        return lines;
    }

    private string Title(IBoardView board, int columns)
    {
        string mines = board.MineCount == 1 ? "1 mine" : $"{board.MineCount} mines";
        string plain = $"MINESWEEPER   {board.Width}x{board.Height}, {mines}";

        // The title has no left margin, so it must not wrap on a narrow
        // terminal; wrapping would shift the whole frame and break the mouse.
        if (!_color || plain.Length > columns)
        {
            return Fit(plain, columns);
        }

        string setup = $"{board.Width}x{board.Height}, {mines}";
        return $"\x1b[1;96mMINESWEEPER{Reset} \x1b[90m{setup}{Reset}";
    }

    private static string Border(int width, BoardMetrics metrics) =>
        "  +" + new string('-', width * metrics.CellWidth) + "+";

    private static string Status(IBoardView board, int cursorX, int cursorY, string? note)
    {
        string status = $"  ({cursorX},{cursorY})   mines {board.MineCount}   flags {board.FlagsUsed}";
        return note is null ? status : $"{status}   {note}";
    }

    private static string Footer(IBoardView board) => board.Status switch
    {
        GameStatus.Won => "  You cleared the field!   R restart   Q quit",
        GameStatus.Lost => "  Boom! You hit a mine.   R restart   Q quit",
        _ => "  Arrows move   Enter reveal   F flag   C chord   R restart   Q quit",
    };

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
            return RenderArtRow(art, subRow, isCursor, metrics);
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
        CellState.Flagged => FlagArt,
        _ => null,
    };

    /// <summary>True when the cell block is big enough to show state art.</summary>
    private static bool UseArt(BoardMetrics metrics) =>
        metrics.CellWidth >= 3 && metrics.CellHeight >= 3;

    /// <summary>
    /// Renders one terminal row of a cell that has art. The art is centred in
    /// the block; any remaining rows and columns stay blank.
    /// </summary>
    private string RenderArtRow(string[] art, int subRow, bool isCursor, BoardMetrics metrics)
    {
        int top = (metrics.CellHeight - art.Length) / 2;
        int left = (metrics.CellWidth - art[0].Length) / 2;

        var chars = new char[metrics.CellWidth];
        var styles = new string?[metrics.CellWidth];
        Array.Fill(chars, ' ');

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
                styles[column] = ArtStyle(line[i]);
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

    /// <summary>Grey for the pole, red for the pennant.</summary>
    private static string ArtStyle(char c) => c == '|' ? "90" : "91";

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
