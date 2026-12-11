namespace Minesweeper.Model;

/// <summary>
/// Plain state container for a rectangular field.
///
/// It deliberately contains no rules: nothing here decides what a reveal, a
/// flag toggle or a game-over means, and it does not place mines. It stores
/// what the presentation draws, plus the configured mine count for display.
/// </summary>
public sealed class Board
{
    private readonly CellState[] _states;
    private readonly int[] _adjacentMines;

    public Board(int width, int height, int mineCount = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        if (mineCount < 0 || mineCount >= width * height)
        {
            throw new ArgumentOutOfRangeException(
                nameof(mineCount),
                $"{mineCount} mines do not fit a {width}x{height} board.");
        }

        Width = width;
        Height = height;
        MineCount = mineCount;
        _states = new CellState[width * height];
        _adjacentMines = new int[width * height];
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>
    /// How many mines the game will place. Stored for display only for now;
    /// placement is the rules layer's job.
    /// </summary>
    public int MineCount { get; }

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
