using Sapper.Model;
using Sapper.Rules;
using Xunit;

namespace Sapper.Tests;

public sealed class GameTests
{
    // On a 2x2 board with three mines the first reveal is always safe and
    // leaves exactly one safe cell, so the round can be finished in tests.
    [Fact]
    public void Win_TurnsEveryMineFaceUpAsIntactMine()
    {
        var game = new Game(2, 2, 3, new Random(1));
        game.Reveal(1, 1);

        Assert.Equal(GameStatus.Won, game.Status);
        Assert.Equal(3, CountCells(game, CellState.Mine));
        Assert.Equal(0, CountCells(game, CellState.ExplodedMine));
    }

    [Fact]
    public void Loss_MarksOneExplodedMineAndTheRestIntact()
    {
        var game = new Game(4, 4, 10, new Random(1));
        game.Reveal(0, 0);

        while (game.Status == GameStatus.Playing)
        {
            (int x, int y) = FindCovered(game);
            game.Reveal(x, y);
        }

        Assert.Equal(GameStatus.Lost, game.Status);
        Assert.Equal(1, CountCells(game, CellState.ExplodedMine));
        Assert.Equal(9, CountCells(game, CellState.Mine));
    }

    [Fact]
    public void Restart_WithSameSeed_ReproducesTheLayout()
    {
        var first = new Game(5, 5, 4, new Random(7));
        var second = new Game(5, 5, 4, new Random(7));
        first.Reveal(2, 2);
        second.Reveal(2, 2);

        for (int y = 0; y < 5; y++)
        {
            for (int x = 0; x < 5; x++)
            {
                Assert.Equal(first.GetAdjacentMines(x, y), second.GetAdjacentMines(x, y));
                Assert.Equal(first.GetState(x, y), second.GetState(x, y));
            }
        }
    }

    [Fact]
    public void Reveal_OnRevealedNumberWithWrongFlagCount_DoesNothing()
    {
        var game = new Game(5, 5, 4, new Random(7));
        game.Reveal(2, 2);
        (int x, int y) = FindNumberWithCoveredNeighbour(game);
        var before = Snapshot(game);

        game.Reveal(x, y);

        Assert.Equal(before, Snapshot(game));
    }

    [Fact]
    public void Reveal_OnRevealedNumberWithMatchingFlags_OpensItsNeighbours()
    {
        var game = new Game(5, 5, 4, new Random(7));
        game.Reveal(2, 2);
        (int x, int y) = FindNumberWithCoveredNeighbour(game);
        int needed = game.GetAdjacentMines(x, y);

        foreach ((int nx, int ny) in CoveredNeighbours(game, x, y).Take(needed))
        {
            game.ToggleFlag(nx, ny);
        }

        game.Reveal(x, y);

        Assert.True(game.Status != GameStatus.Playing || CoveredNeighbours(game, x, y).Count == 0);
    }

    private static (int X, int Y) FindNumberWithCoveredNeighbour(IBoardView board)
    {
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                if (board.GetState(x, y) == CellState.Revealed
                    && board.GetAdjacentMines(x, y) > 0
                    && CoveredNeighbours(board, x, y).Count > 0)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("No revealed number with a covered neighbour.");
    }

    private static List<(int X, int Y)> CoveredNeighbours(IBoardView board, int x, int y)
    {
        var result = new List<(int X, int Y)>();
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = x + dx;
                int ny = y + dy;
                if ((dx != 0 || dy != 0) && nx >= 0 && ny >= 0 && nx < board.Width && ny < board.Height
                    && board.GetState(nx, ny) == CellState.Covered)
                {
                    result.Add((nx, ny));
                }
            }
        }

        return result;
    }

    private static string Snapshot(IBoardView board)
    {
        var cells = new System.Text.StringBuilder();
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                cells.Append((int)board.GetState(x, y)).Append(',');
            }
        }

        return $"{board.Status}:{cells}";
    }

    private static int CountCells(IBoardView board, CellState state)
    {
        int count = 0;
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                if (board.GetState(x, y) == state)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static (int X, int Y) FindCovered(IBoardView board)
    {
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                if (board.GetState(x, y) == CellState.Covered)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("No covered cell left.");
    }
}
