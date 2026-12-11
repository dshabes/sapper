namespace Minesweeper.Presentation;

/// <summary>
/// The seams where the game rules will plug in. The shell only reports what the
/// user did; it never changes the board itself. Every member defaults to a
/// no-op, so a prototype can wire up nothing and still run.
/// </summary>
public interface IBoardHooks
{
    /// <summary>Enter/Space, or a left click on the cell.</summary>
    void OnReveal(int x, int y)
    {
    }

    /// <summary>F, or a right click on the cell.</summary>
    void OnFlagToggle(int x, int y)
    {
    }

    /// <summary>C, or a middle click on the cell.</summary>
    void OnChord(int x, int y)
    {
    }

    /// <summary>The cursor moved; useful for status text, sounds, etc.</summary>
    void OnCursorMoved(int x, int y)
    {
    }

    /// <summary>The user asked to leave. Flush state or save progress here.</summary>
    void OnQuit()
    {
    }
}
