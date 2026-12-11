namespace Minesweeper.Presentation;

/// <summary>
/// Geometry shared by the renderer and by mouse hit-testing, so that a click
/// lands on the same cell the user sees highlighted.
///
/// Layout (all zero-based):
///
///   row 0            blank
///   row 1            title
///   row 2            blank
///   row 3            top border
///   row 4 .. 4+h-1   cells
///   row 4+h          bottom border
///   rows below       status lines
///
/// A cell is always <see cref="CellWidth"/> terminal columns wide.
/// </summary>
public static class BoardMetrics
{
    public const int CellWidth = 2;

    /// <summary>Blank columns in front of the frame's left border.</summary>
    public const int LeftMargin = 2;

    /// <summary>Column of the frame's left border.</summary>
    public const int BorderColumn = LeftMargin;

    /// <summary>Column where the first cell starts.</summary>
    public const int CellsColumn = BorderColumn + 1;

    /// <summary>Row where the first cell row starts.</summary>
    public const int CellsRow = 4;

    /// <summary>Columns needed to draw the frame for a board this wide.</summary>
    public static int FrameWidth(int boardWidth) => LeftMargin + 1 + boardWidth * CellWidth + 1;

    /// <summary>
    /// Maps 1-based terminal coordinates to a cell, or returns null when the
    /// point is outside the field.
    /// </summary>
    public static (int X, int Y)? HitTest(int terminalColumn, int terminalRow, int boardWidth, int boardHeight)
    {
        int column = terminalColumn - 1;
        int row = terminalRow - 1;

        if (column < CellsColumn || row < CellsRow)
        {
            return null;
        }

        int x = (column - CellsColumn) / CellWidth;
        int y = row - CellsRow;

        return x < boardWidth && y < boardHeight ? (x, y) : null;
    }
}
