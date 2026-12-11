namespace Minesweeper.Model;

/// <summary>
/// What the presentation needs to know about a cell. Anything beyond this
/// (mine placement, recursion, win/lose) is business logic and lives elsewhere.
/// </summary>
public enum CellState
{
    /// <summary>Still covered; the user knows nothing about it.</summary>
    Covered,

    /// <summary>Covered, and marked by the user as a suspected mine.</summary>
    Flagged,

    /// <summary>Uncovered and free of a mine; show the adjacent mine count.</summary>
    Revealed,

    /// <summary>A mine that was uncovered and exploded.</summary>
    BlownMine,
}
