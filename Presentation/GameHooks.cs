using Minesweeper.Rules;

namespace Minesweeper.Presentation;

/// <summary>Routes the shell's user actions to the rules object.</summary>
public sealed class GameHooks(Game game) : IBoardHooks
{
    public void OnReveal(int x, int y) => game.Reveal(x, y);

    public void OnFlagToggle(int x, int y) => game.ToggleFlag(x, y);

    public void OnChord(int x, int y) => game.Chord(x, y);
}
