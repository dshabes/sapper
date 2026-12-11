using System.Text;
using Minesweeper.Model;

namespace Minesweeper.Presentation;

/// <summary>
/// Turns a board plus a cursor position into lines of text. Pure: no console
/// access, so it can be unit-tested or dumped to a file.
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

    public BoardRenderer(bool color) => _color = color;

    public IReadOnlyList<string> Render(IBoardView board, int cursorX, int cursorY, int columns)
    {
        var lines = new List<string>(board.Height + 9)
        {
            string.Empty,
            Title(board),
            string.Empty,
            Border(board.Width),
        };

        for (int y = 0; y < board.Height; y++)
        {
            var row = new StringBuilder();
            row.Append(' ', BoardMetrics.LeftMargin).Append('|');

            for (int x = 0; x < board.Width; x++)
            {
                row.Append(RenderCell(
                    board.GetState(x, y),
                    board.GetAdjacentMines(x, y),
                    isCursor: x == cursorX && y == cursorY));
            }

            row.Append('|');
            lines.Add(row.ToString());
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

    private static string Border(int width) =>
        "  +" + new string('-', width * BoardMetrics.CellWidth) + "+";

    private static string Footer(IBoardView board) => board.Status switch
    {
        GameStatus.Won => "  You cleared the field!   R restart   Q quit",
        GameStatus.Lost => "  Boom! You hit a mine.   R restart   Q quit",
        _ => "  Arrows move   Enter reveal   F flag   C chord   R restart   Q quit",
    };

    private string RenderCell(CellState state, int adjacentMines, bool isCursor)
    {
        char glyph = state switch
        {
            CellState.Covered => '#',
            CellState.Flagged => '!',
            CellState.Mine => '*',
            CellState.BlownMine => 'X',
            CellState.Revealed => adjacentMines <= 0 ? ' ' : (char)('0' + Math.Min(adjacentMines, 9)),
            _ => '?',
        };

        if (!_color)
        {
            // Without ANSI there is no reverse video, so mark the cursor with '>'.
            return isCursor ? $">{glyph}" : $"{glyph} ";
        }

        var codes = new List<string>(3);
        if (isCursor)
        {
            codes.Add("7"); // reverse video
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

        return $"\x1b[{string.Join(';', codes)}m{glyph} {Reset}";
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
