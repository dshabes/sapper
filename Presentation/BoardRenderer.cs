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
/// </summary>
public sealed class BoardRenderer
{
    private const string Reset = "\x1b[0m";

    private readonly bool _color;
    private readonly BoardMetrics _metrics;

    public BoardRenderer(bool color, BoardMetrics? metrics = null)
    {
        _color = color;
        _metrics = metrics ?? BoardMetrics.Default;
    }

    /// <summary>Cell geometry shared with mouse hit-testing.</summary>
    public BoardMetrics Metrics => _metrics;

    public IReadOnlyList<string> Render(IBoardView board, int cursorX, int cursorY, int columns)
    {
        var lines = new List<string>(board.Height * _metrics.CellHeight + 10)
        {
            string.Empty,
            Title(board),
            string.Empty,
            Border(board.Width),
        };

        for (int y = 0; y < board.Height; y++)
        {
            for (int subRow = 0; subRow < _metrics.CellHeight; subRow++)
            {
                var row = new StringBuilder();
                row.Append(' ', BoardMetrics.LeftMargin).Append('|');

                for (int x = 0; x < board.Width; x++)
                {
                    row.Append(RenderCellRow(
                        board.GetState(x, y),
                        board.GetAdjacentMines(x, y),
                        isCursor: x == cursorX && y == cursorY,
                        subRow));
                }

                row.Append('|');
                lines.Add(row.ToString());
            }
        }

        lines.Add(Border(board.Width));
        lines.Add(string.Empty);
        lines.Add(Fit($"  ({cursorX},{cursorY})   mines {board.MineCount}   flags {board.FlagsUsed}", columns));
        lines.Add(Fit("  # covered   ! flagged   X exploded   * mine   1-8 nearby", columns));
        lines.Add(string.Empty);
        lines.Add(Fit(Footer(board), columns));

        return lines;
    }

    private string Title(IBoardView board)
    {
        string mines = board.MineCount == 1 ? "1 mine" : $"{board.MineCount} mines";
        string setup = $"{board.Width}x{board.Height}, {mines}";

        return _color
            ? $"\x1b[1;96mMINESWEEPER{Reset} \x1b[90m{setup}{Reset}"
            : $"MINESWEEPER   {setup}";
    }

    private string Border(int width) =>
        "  +" + new string('-', width * _metrics.CellWidth) + "+";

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
    private string RenderCellRow(CellState state, int adjacentMines, bool isCursor, int subRow)
    {
        bool centerRow = subRow == _metrics.CenterRow;
        char glyph = centerRow ? Glyph(state, adjacentMines) : ' ';

        if (!_color)
        {
            if (!isCursor)
            {
                return centerRow ? CellText(glyph) : BlankCell();
            }

            // No reverse video in plain mode, so outline the whole padded cell.
            if (_metrics.CellWidth == 2)
            {
                return centerRow ? $">{glyph}" : "><";
            }

            var chars = new char[_metrics.CellWidth];
            Array.Fill(chars, ' ');
            chars[0] = '>';
            chars[^1] = '<';
            if (centerRow)
            {
                chars[_metrics.CenterColumn] = glyph;
            }

            return new string(chars);
        }

        if (!isCursor && !centerRow)
        {
            // Nothing visible on the padded rows of a non-cursor cell.
            return BlankCell();
        }

        string visible = centerRow ? CellText(glyph) : BlankCell();
        string style = Style(state, adjacentMines, isCursor);
        return $"\x1b[{style}m{visible}{Reset}";
    }

    private static char Glyph(CellState state, int adjacentMines) => state switch
    {
        CellState.Covered => '#',
        CellState.Flagged => '!',
        CellState.Mine => '*',
        CellState.BlownMine => 'X',
        CellState.Revealed => adjacentMines <= 0 ? ' ' : (char)('0' + Math.Min(adjacentMines, 9)),
        _ => '?',
    };

    private string CellText(char glyph)
    {
        int right = _metrics.CellWidth - _metrics.CenterColumn - 1;
        return new string(' ', _metrics.CenterColumn) + glyph + new string(' ', right);
    }

    private string BlankCell() => new(' ', _metrics.CellWidth);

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
