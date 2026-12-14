namespace Minesweeper.Model;

/// <summary>
/// What the presentation needs to draw a board. This is the seam the rules
/// implement; the renderer and shell depend only on this, never on the rules
/// type, and the rules never copy state into a second object.
/// </summary>
public interface IBoardView
{
    int Width { get; }

    int Height { get; }

    /// <summary>Mines configured for this game.</summary>
    int MineCount { get; }

    /// <summary>Cells currently flagged by the user.</summary>
    int FlagsUsed { get; }

    GameStatus Status { get; }

    /// <summary>
    /// True once the round has really begun. The game sets this on the first
    /// reveal, which is the point the round timer starts; a preview board with
    /// no rules reports true so its clock runs too.
    /// </summary>
    bool HasStarted { get; }

    CellState GetState(int x, int y);

    /// <summary>
    /// Number of mines adjacent to a cell. Only meaningful when the cell is
    /// <see cref="CellState.Revealed"/>.
    /// </summary>
    int GetAdjacentMines(int x, int y);
}
