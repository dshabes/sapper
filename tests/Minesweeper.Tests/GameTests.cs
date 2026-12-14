using Minesweeper.Model;
using Minesweeper.Rules;
using Xunit;

namespace Minesweeper.Tests;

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
        Assert.Equal(0, CountCells(game, CellState.BlownMine));
    }

    [Fact]
    public void Loss_MarksOneBlownMineAndTheRestIntact()
    {
        var game = new Game(4, 4, 10, new Random(1));
        game.Reveal(0, 0);

        while (game.Status == GameStatus.Playing)
        {
            (int x, int y) = FindCovered(game);
            game.Reveal(x, y);
        }

        Assert.Equal(GameStatus.Lost, game.Status);
        Assert.Equal(1, CountCells(game, CellState.BlownMine));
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
