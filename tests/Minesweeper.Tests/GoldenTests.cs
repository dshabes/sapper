using Minesweeper.Model;
using Minesweeper.Presentation;
using Xunit;

namespace Minesweeper.Tests;

/// <summary>
/// Pins the README layout sample. The board is hand-built so every state is
/// visible at once; if the renderer changes, update the README block to match.
/// </summary>
public sealed class GoldenTests
{
    [Fact]
    public void ReadmeLayoutSample_MatchesRenderer()
    {
        var board = new Board(6, 6, 5);
        board.SetState(0, 0, CellState.Flagged);
        board.SetState(2, 2, CellState.Revealed);
        board.SetAdjacentMines(2, 2, 3);
        board.SetState(5, 1, CellState.Revealed);
        board.SetState(3, 3, CellState.Mine);
        board.SetState(5, 5, CellState.BlownMine);

        BoardMetrics metrics = BoardMetrics.Fit(BoardMetrics.Standard, 6, 6, 120, 40)!;
        IReadOnlyList<string> lines = new BoardRenderer(color: false)
            .Render(board, 3, 3, 120, metrics);

        string[] expected =
        {
            "  +------------------+  MINESWEEPER   6x6, 5 mines",
            "  |                  |",
            "  | !  #  #  #  #  # |  (3,3)   mines 5   flags 1",
            "  |                  |",
            "  |                  |    ...       ...       ...       .*.",
            "  | #  #  #  #  #    |    .#.       .!.       .@.       *X*",
            "  |                  |    ...       ...       ...       .*.",
            "  |                  |    covered   flagged   mine      exploded",
            "  | #  #  3  #  #  # |",
            "  |                  |    Revealed number counts surrounding mines",
            "  |         >        |",
            "  | #  #  # >@  #  # |    TIME",
            "  |         >        |    ###  ###  ###",
            "  |                  |    # #  # #  # #",
            "  | #  #  #  #  #  # |    # #  # #  # #",
            "  |                  |    # #  # #  # #",
            "  |                * |    ###  ###  ###",
            "  | #  #  #  #  # *X*|",
            "  |                * |    ↑↓←→ move   Enter reveal   F flag   C open around",
            "  +------------------+    R restart   Q/Esc quit",
        };

        Assert.Equal(expected, lines.Select(line => line.TrimEnd()));
    }
}
