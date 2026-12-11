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
