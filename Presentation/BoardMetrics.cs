namespace Minesweeper.Presentation;

/// <summary>Where the title and status messages are drawn.</summary>
public enum BoardLayout
{
    /// <summary>Title above the field, status and messages below it.</summary>
    Stacked,

    /// <summary>Field on the left, title and messages in a panel to its right.</summary>
    Side,
}

/// <summary>
/// Geometry shared by the renderer and by mouse hit-testing, so that a click
/// lands on the same cell the user sees highlighted.
///
/// A cell is <see cref="CellWidth"/> terminal columns wide and
/// <see cref="CellHeight"/> terminal rows tall. The default request is the
/// 3x3 art tile; <see cref="Compact"/> is the original 2x1 single-line cell.
///
/// The field itself is always:
///
///   top border
///   h rows of cells, each <see cref="CellHeight"/> terminal rows
///   bottom border
///
/// In <see cref="BoardLayout.Side"/> the frame starts at row 0 and the panel
/// occupies the columns to its right. In <see cref="BoardLayout.Stacked"/> the
/// frame starts at row 3, with a blank row, the title and another blank row
/// above it, and the message rows below it. The message block is taller when
/// the art legend is used.
/// </summary>
public sealed class BoardMetrics
{
    /// <summary>The default cell request: the 3x3 block with per-state art.</summary>
    public static BoardMetrics Standard { get; } = new(3, 3);

    /// <summary>The original single-line cell: two columns wide, one row tall.</summary>
    public static BoardMetrics Compact { get; } = new(2, 1);

    /// <summary>Blank columns in front of the frame's left border.</summary>
    public const int LeftMargin = 2;

    /// <summary>Blank columns between the field and the side panel.</summary>
    public const int PanelGap = 2;

    /// <summary>Narrowest side panel that still fits the art legend and wrapped messages.</summary>
    public const int MinimumPanelWidth = 37;

    // Stacked layout: blank, title, blank above the frame, then blank, status,
    // legend (state list, a blank line and a mine-count note that wraps on a
    // narrow terminal), timer and a two-line footer below it. The art legend
    // adds three rows over the compact state line and the art timer adds five.
    public const int BaseStackedChromeRows = 12;

    /// <summary>Extra rows the art legend needs over the compact state line.</summary>
    private const int ArtLegendExtraRows = 3;

    /// <summary>Extra rows the five-row art timer needs over its label line.</summary>
    private const int ArtTimerExtraRows = 5;

    /// <summary>Cell width and height at which state art and the art legend are used.</summary>
    public const int ArtCellSize = 3;
    /// <summary>Top and bottom border rows of the field.</summary>
    public const int FrameBorderRows = 2;

    // A side panel at the minimum width needs fourteen rows once the title,
    // status, legend, blank line, timer and wrapped footer are counted. Shorter
    // terminals get the stacked layout instead.
    private const int MinimumSideRows = 14;

    // With art tiles the panel carries the taller art legend and a six-line
    // timer, so a short field needs more rows than MinimumSideRows to avoid
    // spilling past the window. Below this the cells are capped below the art
    // threshold.
    private const int MinimumSideArtRows = 21;

    public BoardMetrics(int cellWidth, int cellHeight, BoardLayout layout = BoardLayout.Stacked)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cellWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(cellHeight, 1);
        CellWidth = cellWidth;
        CellHeight = cellHeight;
        Layout = layout;
    }

    public int CellWidth { get; }

    public int CellHeight { get; }

    public BoardLayout Layout { get; }

    public bool SidePanel => Layout == BoardLayout.Side;

    /// <summary>Column inside a cell where the state glyph is drawn.</summary>
    public int CenterColumn => (CellWidth - 1) / 2;

    /// <summary>Row inside a cell where the state glyph is drawn.</summary>
    public int CenterRow => (CellHeight - 1) / 2;

    /// <summary>Column of the frame's left border.</summary>
    public int BorderColumn => LeftMargin;

    /// <summary>Column where the first cell starts.</summary>
    public int CellsColumn => BorderColumn + 1;

    /// <summary>Row of the frame's top border.</summary>
    public int BorderRow => SidePanel ? 0 : 3;

    /// <summary>Row where the first cell row starts.</summary>
    public int CellsRow => BorderRow + 1;

    /// <summary>Columns needed to draw the frame for a board this wide.</summary>
    public int FrameWidth(int boardWidth) =>
        LeftMargin + 1 + boardWidth * CellWidth + 1;

    /// <summary>Rows from the top border to the bottom border, inclusive.</summary>
    public int FrameHeight(int boardHeight) =>
        boardHeight * CellHeight + FrameBorderRows;

    /// <summary>True when cells are large enough for the per-state art.</summary>
    public static bool UsesArt(int cellWidth, int cellHeight) =>
        cellWidth >= ArtCellSize && cellHeight >= ArtCellSize;

    /// <summary>Message rows used below the frame by the stacked layout.</summary>
    public static int StackedChromeRowsFor(int cellWidth, int cellHeight) =>
        BaseStackedChromeRows
        + (UsesArt(cellWidth, cellHeight) ? ArtLegendExtraRows + ArtTimerExtraRows : 0);

    /// <summary>Rows needed for the frame plus the stacked message lines.</summary>
    public int TotalHeight(int boardHeight) =>
        SidePanel
            ? FrameHeight(boardHeight)
            : FrameHeight(boardHeight) + StackedChromeRowsFor(CellWidth, CellHeight);

    /// <summary>Column where the side panel starts.</summary>
    public int PanelColumn(int boardWidth) => FrameWidth(boardWidth) + PanelGap;

    /// <summary>Columns available to the side panel.</summary>
    public int PanelWidth(int columns, int boardWidth) =>
        columns - PanelColumn(boardWidth);

    /// <summary>
    /// Chooses the layout and the largest cell block no larger than
    /// <paramref name="requested"/> that fits <paramref name="columns"/> x
    /// <paramref name="rows"/>. Returns null when even a 2x1 cell does not
    /// fit.
    ///
    /// The side panel is preferred because it costs only two rows, and the
    /// stacked layout is the fallback for terminals too narrow for a panel.
    /// Set <paramref name="stacked"/> to force the stacked layout even when a
    /// panel would fit.
    /// </summary>
    public static BoardMetrics? Fit(
        BoardMetrics requested,
        int boardWidth,
        int boardHeight,
        int columns,
        int rows,
        bool stacked = false) =>
        stacked
            ? FitStacked(requested, boardWidth, boardHeight, columns, rows)
            : FitSide(requested, boardWidth, boardHeight, columns, rows)
                ?? FitStacked(requested, boardWidth, boardHeight, columns, rows);

    private static BoardMetrics? FitSide(
        BoardMetrics requested,
        int boardWidth,
        int boardHeight,
        int columns,
        int rows)
    {
        if (rows < MinimumSideRows)
        {
            return null;
        }

        int availableRows = rows - 2;
        int availableColumns =
            columns - LeftMargin - 2 - PanelGap - MinimumPanelWidth;

        // A cell needs at least one row and two columns (glyph plus padding).
        if (availableRows < boardHeight || availableColumns < boardWidth * 2)
        {
            return null;
        }

        int cellHeight = Math.Min(requested.CellHeight, availableRows / boardHeight);
        int cellWidth = Math.Min(requested.CellWidth, availableColumns / boardWidth);

        // The art legend and art timer make the panel taller than a short
        // field, so cap the cells below the art threshold rather than let the
        // extra rows spill past the window.
        if (UsesArt(cellWidth, cellHeight) && rows < MinimumSideArtRows)
        {
            cellHeight = Math.Min(cellHeight, ArtCellSize - 1);
        }

        return new BoardMetrics(cellWidth, cellHeight, BoardLayout.Side);
    }

    private static BoardMetrics? FitStacked(
        BoardMetrics requested,
        int boardWidth,
        int boardHeight,
        int columns,
        int rows)
    {
        int availableColumns = columns - LeftMargin - 2;
        if (availableColumns < boardWidth * 2)
        {
            return null;
        }

        int cellWidth = Math.Min(requested.CellWidth, availableColumns / boardWidth);

        BoardMetrics? Candidate(int chromeRows)
        {
            int availableRows = rows - chromeRows - 2;
            if (availableRows < boardHeight)
            {
                return null;
            }

            int cellHeight = Math.Min(requested.CellHeight, availableRows / boardHeight);
            return new BoardMetrics(cellWidth, cellHeight);
        }

        BoardMetrics? compact = Candidate(BaseStackedChromeRows);
        if (compact is null)
        {
            return null;
        }

        // The art legend is wider than the compact one, so a narrow stacked
        // terminal caps the cells below the art threshold instead of clipping
        // the legend names.
        if (columns < MinimumPanelWidth)
        {
            return new BoardMetrics(compact.CellWidth, Math.Min(compact.CellHeight, ArtCellSize - 1));
        }

        if (!UsesArt(compact.CellWidth, compact.CellHeight))
        {
            return compact;
        }

        // Art cells also need the taller art legend. If that no longer fits,
        // cap the height below the art threshold and keep the compact legend
        // instead of overflowing the frame.
        BoardMetrics? art = Candidate(
            StackedChromeRowsFor(compact.CellWidth, compact.CellHeight));
        if (art is { } candidate && UsesArt(candidate.CellWidth, candidate.CellHeight))
        {
            return candidate;
        }

        return new BoardMetrics(compact.CellWidth, Math.Min(compact.CellHeight, ArtCellSize - 1));
    }

    /// <summary>
    /// Maps 1-based terminal coordinates to a cell, or returns null when the
    /// point is outside the field. Any point inside a cell selects that cell.
    /// </summary>
    public (int X, int Y)? HitTest(int terminalColumn, int terminalRow, int boardWidth, int boardHeight)
    {
        int column = terminalColumn - 1 - CellsColumn;
        int row = terminalRow - 1 - CellsRow;

        if (column < 0 || row < 0)
        {
            return null;
        }

        int x = column / CellWidth;
        int y = row / CellHeight;

        return x < boardWidth && y < boardHeight ? (x, y) : null;
    }
}
