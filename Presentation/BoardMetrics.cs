namespace Minesweeper.Presentation;

/// <summary>
/// Geometry shared by the renderer and by mouse hit-testing, so that a click
/// lands on the same cell the user sees highlighted.
///
/// Layout (all zero-based):
///
///   row 0                  blank
///   row 1                  title
///   row 2                  blank
///   row 3                  top border
///   row 4 .. 4+h*ch-1      cells, <see cref="CellHeight"/> terminal rows each
///   row 4+h*ch             bottom border
///   rows below             status lines
///
/// A cell is <see cref="CellWidth"/> terminal columns wide and
/// <see cref="CellHeight"/> terminal rows tall. The default is 2x1.
/// </summary>
public sealed class BoardMetrics
{
    /// <summary>The original single-line cell: two columns wide, one row tall.</summary>
    public static BoardMetrics Default { get; } = new(2, 1);

    /// <summary>Blank columns in front of the frame's left border.</summary>
    public const int LeftMargin = 2;

    /// <summary>Column of the frame's left border.</summary>
    public const int BorderColumn = LeftMargin;

    /// <summary>Column where the first cell starts.</summary>
    public const int CellsColumn = BorderColumn + 1;

    /// <summary>Row where the first cell row starts.</summary>
    public const int CellsRow = 4;

    /// <summary>Rows above the cells: blank, title, blank, top border.</summary>
    public const int HeaderRows = 4;

    /// <summary>Rows below the cells: bottom border, blank, status, legend, blank, footer.</summary>
    public const int FooterRows = 6;

    public BoardMetrics(int cellWidth, int cellHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cellWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(cellHeight, 1);
        CellWidth = cellWidth;
        CellHeight = cellHeight;
    }

    public int CellWidth { get; }

    public int CellHeight { get; }

    /// <summary>Column inside a cell where the state glyph is drawn.</summary>
    public int CenterColumn => (CellWidth - 1) / 2;

    /// <summary>Row inside a cell where the state glyph is drawn.</summary>
    public int CenterRow => (CellHeight - 1) / 2;

    /// <summary>Columns needed to draw the frame for a board this wide.</summary>
    public int FrameWidth(int boardWidth) =>
        LeftMargin + 1 + boardWidth * CellWidth + 1;

    /// <summary>Rows needed to draw the whole frame for a board this tall.</summary>
    public int FrameHeight(int boardHeight) =>
        HeaderRows + boardHeight * CellHeight + FooterRows;

    /// <summary>
    /// Largest cell block no larger than <paramref name="requested"/> that fits
    /// a whole frame in <paramref name="columns"/> x <paramref name="rows"/>.
    /// Returns null when even a 2x1 cell does not fit.
    ///
    /// Larger cells are a presentation preference, not a rule, so a terminal
    /// that cannot show 3x3 cells still gets a playable board at 3x2, 3x1 or
    /// the default 2x1 rather than only a "terminal too small" warning.
    /// </summary>
    public static BoardMetrics? Fit(
        BoardMetrics requested,
        int boardWidth,
        int boardHeight,
        int columns,
        int rows)
    {
        int availableRows = rows - HeaderRows - FooterRows;
        int availableColumns = columns - LeftMargin - 2;

        // A cell needs at least one row and two columns (glyph plus padding).
        if (availableRows < boardHeight || availableColumns < boardWidth * 2)
        {
            return null;
        }

        int cellHeight = Math.Min(requested.CellHeight, availableRows / boardHeight);
        int cellWidth = Math.Min(requested.CellWidth, availableColumns / boardWidth);
        return new BoardMetrics(cellWidth, cellHeight);
    }

    /// <summary>
    /// Maps 1-based terminal coordinates to a cell, or returns null when the
    /// point is outside the field. Any point inside a cell selects that cell.
    /// </summary>
    public (int X, int Y)? HitTest(int terminalColumn, int terminalRow, int boardWidth, int boardHeight)
    {
        int column = terminalColumn - 1;
        int row = terminalRow - 1;

        if (column < CellsColumn || row < CellsRow)
        {
            return null;
        }

        int x = (column - CellsColumn) / CellWidth;
        int y = (row - CellsRow) / CellHeight;

        return x < boardWidth && y < boardHeight ? (x, y) : null;
    }
}
