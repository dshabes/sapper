using Minesweeper.Model;
using Minesweeper.Presentation;
using Xunit;

namespace Minesweeper.Tests;

public sealed class RendererTests
{
    private const int WideColumns = 120;
    private const int TallRows = 60;

    [Fact]
    public void PlainOutput_ContainsNoEscapeSequences()
    {
        var board = new Board(4, 4, 2);
        board.SetState(0, 0, CellState.Flagged);
        board.SetState(1, 1, CellState.Revealed);
        board.SetAdjacentMines(1, 1, 2);
        board.SetState(3, 3, CellState.Mine);

        IReadOnlyList<string> lines = new BoardRenderer(color: false)
            .Render(board, 0, 0, WideColumns, BoardMetrics.Standard, elapsedSeconds: 12);

        Assert.All(lines, line => Assert.DoesNotContain('\u001b', line));
    }

    [Fact]
    public void CompactLegend_ListsMineBeforeExploded()
    {
        var board = new Board(4, 4, 2);

        IReadOnlyList<string> lines = new BoardRenderer(color: false)
            .Render(board, 0, 0, WideColumns, BoardMetrics.Compact, note: null);

        string legend = lines.Single(line => line.Contains("covered"));
        Assert.True(legend.IndexOf("@ mine", StringComparison.Ordinal)
            < legend.IndexOf("X exploded", StringComparison.Ordinal));
    }

    [Fact]
    public void StackedArtLegend_HasNoBlankLineBeforeNumberNote()
    {
        var board = new Board(6, 6, 5);
        BoardMetrics stacked = BoardMetrics.Fit(
            BoardMetrics.Standard, 6, 6, WideColumns, TallRows, stacked: true)!;

        IReadOnlyList<string> lines = new BoardRenderer(color: false)
            .Render(board, 0, 0, WideColumns, stacked);

        int legend = IndexOfLine(lines, "covered   flagged");
        Assert.Contains("Revealed number counts", lines[legend + 1]);
    }

    [Fact]
    public void SidePanel_HasBlankLineBeforeTimer()
    {
        var board = new Board(6, 6, 5);
        BoardMetrics side = BoardMetrics.Fit(BoardMetrics.Standard, 6, 6, WideColumns, TallRows)!;
        Assert.True(side.SidePanel);

        IReadOnlyList<string> lines = new BoardRenderer(color: false)
            .Render(board, 0, 0, WideColumns, side);

        int timer = IndexOfLine(lines, "TIME");
        int panel = side.PanelColumn(board.Width);
        string above = lines[timer - 1];
        string aboveText = above.Length > panel ? above[panel..].Trim() : string.Empty;
        Assert.Equal(string.Empty, aboveText);
    }

    [Fact]
    public void Stacked_IsForcedWhenPanelWouldFit()
    {
        BoardMetrics? side = BoardMetrics.Fit(BoardMetrics.Standard, 6, 6, WideColumns, TallRows);
        BoardMetrics? forced = BoardMetrics.Fit(
            BoardMetrics.Standard, 6, 6, WideColumns, TallRows, stacked: true);

        Assert.True(side!.SidePanel);
        Assert.False(forced!.SidePanel);
    }

    [Fact]
    public void ArtLegend_ColumnsAreTenWide()
    {
        var board = new Board(6, 6, 5);
        BoardMetrics stacked = BoardMetrics.Fit(
            BoardMetrics.Standard, 6, 6, WideColumns, TallRows, stacked: true)!;

        IReadOnlyList<string> lines = new BoardRenderer(color: false)
            .Render(board, 0, 0, WideColumns, stacked);

        string names = lines[IndexOfLine(lines, "covered   flagged")];
        Assert.Equal(2 + 10 + 10 + 10, names.IndexOf("exploded", StringComparison.Ordinal));
    }

    private static int IndexOfLine(IReadOnlyList<string> lines, string text)
    {
        int index = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].Contains(text, StringComparison.Ordinal))
            {
                index = i;
                break;
            }
        }

        Assert.True(index >= 0, $"No line contains '{text}'.");
        return index;
    }
}
