namespace Minesweeper.Model;

/// <summary>
/// Plain state container for a rectangular field.
///
/// It deliberately contains no rules: nothing here decides what a reveal, a
/// flag toggle or a game-over means, and it knows nothing about mines being
/// placed. It just stores what the presentation draws.
/// </summary>
public sealed class Board
{
    private readonly CellState[] _states;
    private readonly int[] _adjacentMines;

    public Board(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Width = width;
        Height = height;
        _states = new CellState[width * height];
        _adjacentMines = new int[width * height];
    }

    public int Width { get; }

    public int Height { get; }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public CellState GetState(int x, int y) => _states[Index(x, y)];

    public int GetAdjacentMines(int x, int y) => _adjacentMines[Index(x, y)];

    public void SetState(int x, int y, CellState state) => _states[Index(x, y)] = state;

    public void SetAdjacentMines(int x, int y, int count) => _adjacentMines[Index(x, y)] = count;

    private int Index(int x, int y)
    {
        if (!InBounds(x, y))
        {
            throw new ArgumentOutOfRangeException(nameof(x), $"({x},{y}) is outside the {Width}x{Height} board.");
        }

        return y * Width + x;
    }
}
