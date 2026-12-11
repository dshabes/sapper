using Minesweeper.Model;

namespace Minesweeper.Presentation;

/// <summary>
/// Throwaway wiring used only with <c>--demo</c> so every cell state can be
/// seen before the real rules exist. This is NOT the game: reveals just stamp
/// a pseudo-random number, flags just toggle. Delete it once the controller
/// lands.
/// </summary>
public sealed class DemoHooks(Board board) : IBoardHooks
{
    /// <summary>Puts one of each state on the board so the renderer can be eyeballed.</summary>
    public static void Seed(Board board)
    {
        Put(board, 0, 0, CellState.Flagged);
        Put(board, 2, 2, CellState.Revealed, adjacent: 3);
        Put(board, 5, 1, CellState.Revealed, adjacent: 0);
        Put(board, board.Width - 1, board.Height - 1, CellState.BlownMine);

        static void Put(Board board, int x, int y, CellState state, int adjacent = 0)
        {
            if (!board.InBounds(x, y))
            {
                return;
            }

            board.SetState(x, y, state);
            board.SetAdjacentMines(x, y, adjacent);
        }
    }

    public void OnReveal(int x, int y)
    {
        if (board.GetState(x, y) != CellState.Covered)
        {
            return;
        }

        board.SetState(x, y, CellState.Revealed);
        board.SetAdjacentMines(x, y, (x * 3 + y * 5) % 9);
    }

    public void OnFlagToggle(int x, int y)
    {
        CellState? next = board.GetState(x, y) switch
        {
            CellState.Covered => CellState.Flagged,
            CellState.Flagged => CellState.Covered,
            _ => null,
        };

        if (next is { } state)
        {
            board.SetState(x, y, state);
        }
    }
}

/// <summary>Every hook is a no-op: the shell renders and reports, nothing acts.</summary>
public sealed class NoOpHooks : IBoardHooks
{
}
