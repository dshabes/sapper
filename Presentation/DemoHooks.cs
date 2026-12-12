using Minesweeper.Model;

namespace Minesweeper.Presentation;

/// <summary>
/// Renderer preview used only with <c>--demo</c>. It is NOT the game: reveals
/// just stamp a number and flags just toggle, so every cell state can be
/// inspected without playing. The real rules live in <c>Rules/Game.cs</c>.
/// </summary>
public sealed class DemoHooks(Board board) : IBoardHooks
{
    /// <summary>Puts one of each state on the board so the renderer can be eyeballed.</summary>
    public static void Seed(Board board)
    {
        Put(board, 0, 0, CellState.Flagged);
        Put(board, 2, 2, CellState.Revealed, adjacent: 3);
        Put(board, 5, 1, CellState.Revealed, adjacent: 0);
        Put(board, board.Width - 3, board.Height - 3, CellState.Mine);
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
