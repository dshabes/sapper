using Sapper.Model;

namespace Sapper.Rules;

/// <summary>
/// The Sapper rules: deferred mine placement with a safe first click,
/// iterative flood-fill reveals, flags, and win/loss detection.
///
/// It implements <see cref="IBoardView"/> directly, so the presentation renders
/// this object and there is no second copy of the state to keep in sync. It has
/// no console or presentation dependencies, so a seeded <see cref="Random"/>
/// makes it deterministic and testable.
/// </summary>
public sealed class Game : IBoardView
{
    private readonly bool[] _mines;
    private readonly bool[] _revealed;
    private readonly bool[] _flagged;
    private readonly int[] _adjacent;
    private readonly Random _random;

    private bool _placed;
    private int _revealedSafe;
    private int _flagsUsed;
    private int _exploded = -1;

    public Game(int width, int height, int mineCount, Random random)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentNullException.ThrowIfNull(random);

        if (mineCount < 0 || mineCount >= width * height)
        {
            throw new ArgumentOutOfRangeException(
                nameof(mineCount),
                $"{mineCount} mines do not fit a {width}x{height} board.");
        }

        Width = width;
        Height = height;
        MineCount = mineCount;
        _random = random;

        int cells = width * height;
        _mines = new bool[cells];
        _revealed = new bool[cells];
        _flagged = new bool[cells];
        _adjacent = new int[cells];
    }

    public int Width { get; }

    public int Height { get; }

    public int MineCount { get; }

    public int FlagsUsed => _flagsUsed;

    public GameStatus Status { get; private set; } = GameStatus.Playing;

    /// <summary>True once the first successful reveal has placed the mines.</summary>
    public bool HasStarted => _placed;

    public CellState GetState(int x, int y)
    {
        int index = Index(x, y);

        // After the round ends every mine is visible. On a loss the one that
        // was stepped on is distinguished from the rest; on a win all mines
        // simply show their revealed art. Mines win over flags here, so the
        // whole minefield is visible once the game is over.
        if (Status is GameStatus.Won or GameStatus.Lost && _mines[index])
        {
            return Status == GameStatus.Lost && index == _exploded
                ? CellState.ExplodedMine
                : CellState.Mine;
        }

        if (_flagged[index])
        {
            return CellState.Flagged;
        }

        return _revealed[index] ? CellState.Revealed : CellState.Covered;
    }

    public int GetAdjacentMines(int x, int y) => _adjacent[Index(x, y)];

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    /// <summary>
    /// Uncovers a cell, placing the mines first if this is the first reveal. On
    /// a revealed number whose adjacent flags match it, the covered neighbours
    /// are opened instead (chording). A wrong flag can therefore uncover a mine.
    /// </summary>
    public void Reveal(int x, int y)
    {
        if (Status != GameStatus.Playing)
        {
            return;
        }

        int index = Index(x, y);
        if (_flagged[index])
        {
            return;
        }

        if (_revealed[index])
        {
            OpenAround(x, y);
            return;
        }

        if (!_placed)
        {
            PlaceMines(index);
        }

        if (_mines[index])
        {
            _exploded = index;
            Status = GameStatus.Lost;
            return;
        }

        FloodReveal(index);

        if (_revealedSafe == _mines.Length - MineCount)
        {
            Status = GameStatus.Won;
        }
    }

    /// <summary>
    /// Opens every covered neighbour of a revealed number when the adjacent
    /// flags match that number.
    /// </summary>
    private void OpenAround(int x, int y)
    {
        int index = Index(x, y);
        if (_adjacent[index] == 0)
        {
            return;
        }

        if (CountAdjacentFlags(x, y) != _adjacent[index])
        {
            return;
        }

        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = x + dx;
                int ny = y + dy;
                if ((dx == 0 && dy == 0) || !InBounds(nx, ny))
                {
                    continue;
                }

                int neighbour = ny * Width + nx;
                if (!_revealed[neighbour] && !_flagged[neighbour])
                {
                    Reveal(nx, ny);

                    // A mine ends the round; the remaining neighbours are no-ops.
                    if (Status != GameStatus.Playing)
                    {
                        return;
                    }
                }
            }
        }
    }

    /// <summary>Toggles a flag on a covered cell. Flags are unlimited.</summary>
    public void ToggleFlag(int x, int y)
    {
        if (Status != GameStatus.Playing)
        {
            return;
        }

        int index = Index(x, y);
        if (_revealed[index])
        {
            return;
        }

        _flagged[index] = !_flagged[index];
        _flagsUsed += _flagged[index] ? 1 : -1;
    }

    /// <summary>
    /// Places the mines on the first reveal, keeping the clicked cell and its
    /// neighbours clear when the board has room. On tight boards the safe zone
    /// shrinks to just the clicked cell; the configuration guarantees that this
    /// still leaves room for every mine.
    /// </summary>
    private void PlaceMines(int firstIndex)
    {
        var forbidden = new bool[_mines.Length];
        forbidden[firstIndex] = true;

        int firstX = firstIndex % Width;
        int firstY = firstIndex / Width;

        if (FullSafeZoneFits(firstX, firstY))
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = firstX + dx;
                    int ny = firstY + dy;
                    if (InBounds(nx, ny))
                    {
                        forbidden[ny * Width + nx] = true;
                    }
                }
            }
        }

        var candidates = new List<int>(_mines.Length);
        for (int i = 0; i < forbidden.Length; i++)
        {
            if (!forbidden[i])
            {
                candidates.Add(i);
            }
        }

        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        for (int i = 0; i < MineCount; i++)
        {
            _mines[candidates[i]] = true;
        }

        for (int i = 0; i < _mines.Length; i++)
        {
            if (!_mines[i])
            {
                _adjacent[i] = CountAdjacentMines(i);
            }
        }

        _placed = true;
    }

    private bool FullSafeZoneFits(int x, int y)
    {
        int zone = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (InBounds(x + dx, y + dy))
                {
                    zone++;
                }
            }
        }

        return _mines.Length - zone >= MineCount;
    }

    /// <summary>
    /// Opens the start cell and, for every cell with zero adjacent mines, its
    /// neighbours too. Iterative so a large empty board cannot overflow the
    /// stack. Flagged cells are left alone.
    /// </summary>
    private void FloodReveal(int start)
    {
        var pending = new Stack<int>();
        pending.Push(start);

        while (pending.Count > 0)
        {
            int index = pending.Pop();
            if (_revealed[index] || _flagged[index] || _mines[index])
            {
                continue;
            }

            _revealed[index] = true;
            _revealedSafe++;

            if (_adjacent[index] != 0)
            {
                continue;
            }

            int x = index % Width;
            int y = index / Width;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx;
                    int ny = y + dy;
                    if ((dx != 0 || dy != 0) && InBounds(nx, ny))
                    {
                        int neighbour = ny * Width + nx;
                        if (!_revealed[neighbour] && !_flagged[neighbour])
                        {
                            pending.Push(neighbour);
                        }
                    }
                }
            }
        }
    }

    private int CountAdjacentFlags(int x, int y)
    {
        int count = 0;

        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0) && InBounds(x + dx, y + dy) && _flagged[(y + dy) * Width + x + dx])
                {
                    count++;
                }
            }
        }

        return count;
    }

    private int CountAdjacentMines(int index)
    {
        int count = 0;
        int x = index % Width;
        int y = index / Width;

        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0) && InBounds(x + dx, y + dy) && _mines[(y + dy) * Width + x + dx])
                {
                    count++;
                }
            }
        }

        return count;
    }

    private int Index(int x, int y)
    {
        if (!InBounds(x, y))
        {
            throw new ArgumentOutOfRangeException(nameof(x), $"({x},{y}) is outside the {Width}x{Height} board.");
        }

        return y * Width + x;
    }
}
