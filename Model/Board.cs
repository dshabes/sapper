namespace Minesweeper.Model;

/// <summary>
/// Plain state container for a rectangular field, used by the presentation
/// when there is no rules object behind it (the <c>--demo</c> preview).
///
/// It deliberately contains no rules: nothing here decides what a reveal, a
/// flag toggle or a game-over means, and it does not place mines. The real
/// game is <c>Rules/Game</c>, which implements <see cref="IBoardView"/> too.
/// </summary>
public sealed class Board : IBoardView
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

    /// <summary>The demo has no rules, so it never wins or loses.</summary>
    public GameStatus Status => GameStatus.Playing;

    /// <summary>The preview has no deferred start, so its clock runs on show.</summary>
    public bool HasStarted => true;

    /// <summary>Counts flagged cells; there is no separate counter yet.</summary>
    public int FlagsUsed
    {
        get
        {
            int count = 0;
            foreach (CellState state in _states)
            {
                if (state == CellState.Flagged)
                {
                    count++;
                }
            }

            return count;
        }
    }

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
