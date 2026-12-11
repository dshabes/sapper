using System.Text;
using Minesweeper.Model;

namespace Minesweeper.Presentation;

/// <summary>
/// Owns the interactive loop: reads events, moves the cursor, invokes the
/// <see cref="IBoardHooks"/>, and redraws. It never applies game rules itself.
/// Restarts ask the supplied factory for a fresh board and hooks, so the shell
/// stays unaware of whether it is driving a game or the renderer preview.
/// </summary>
public sealed class GameShell
{
    private readonly Func<(IBoardView Board, IBoardHooks Hooks)> _createBoard;
    private readonly BoardRenderer _renderer;
    private IBoardView _board;
    private IBoardHooks _hooks;
    private TerminalInput? _input;

    private int _cursorX;
    private int _cursorY;
    private bool _quit;
    private volatile bool _cancelled;
    private (int Columns, int Rows) _lastSize = (-1, -1);

    /// <param name="createBoard">
    /// Builds one round: the board to draw and the hooks that act on it. It is
    /// called once now and once for every restart, so a restart can rebuild a
    /// game with the same setup.
    /// </param>
    public GameShell(Func<(IBoardView Board, IBoardHooks Hooks)> createBoard, BoardRenderer renderer)
    {
        _createBoard = createBoard;
        _renderer = renderer;
        (_board, _hooks) = createBoard();
        CenterCursor();
    }

    public void Run()
    {
        using var session = new TerminalSession();
        session.Enter();

        // Start reading only after the tty is in raw mode, so the first read
        // cannot reconfigure it ahead of us.
        _input = new TerminalInput();

        ConsoleCancelEventHandler onCancel = (_, e) =>
        {
            e.Cancel = true;
            _cancelled = true;
        };

        Console.CancelKeyPress += onCancel;

        try
        {
            Render();

            while (!_quit && !_cancelled)
            {
                (int Columns, int Rows) size = WindowSize();
                bool dirty = false;

                if (size != _lastSize)
                {
                    _lastSize = size;
                    dirty = true;
                }

                foreach (InputEvent input in _input!.Poll())
                {
                    dirty |= Handle(input);
                    if (_quit)
                    {
                        break;
                    }
                }

                if (dirty && !_quit)
                {
                    Render();
                }
            }
        }
        finally
        {
            Console.CancelKeyPress -= onCancel;
            _hooks.OnQuit();
        }
    }

    private bool Handle(InputEvent input)
    {
        switch (input)
        {
            case MoveCursorEvent move:
                return MoveTo(_cursorX + move.Dx, _cursorY + move.Dy);

            case PointerEvent pointer:
            {
                if (_renderer.Metrics.HitTest(pointer.Column, pointer.Row, _board.Width, _board.Height) is not { } cell)
                {
                    return false;
                }

                bool moved = MoveTo(cell.X, cell.Y);

                switch (pointer.Action)
                {
                    case PointerAction.Hover:
                        return moved;
                    case PointerAction.Reveal:
                        _hooks.OnReveal(cell.X, cell.Y);
                        return true;
                    case PointerAction.Flag:
                        _hooks.OnFlagToggle(cell.X, cell.Y);
                        return true;
                    case PointerAction.Chord:
                        _hooks.OnChord(cell.X, cell.Y);
                        return true;
                    default:
                        return moved;
                }
            }

            case RevealEvent:
                _hooks.OnReveal(_cursorX, _cursorY);
                return true;

            case FlagEvent:
                _hooks.OnFlagToggle(_cursorX, _cursorY);
                return true;

            case ChordEvent:
                _hooks.OnChord(_cursorX, _cursorY);
                return true;

            case RestartEvent:
                return Restart();

            case QuitEvent:
                _quit = true;
                return false;

            default:
                return false;
        }
    }

    private bool MoveTo(int x, int y)
    {
        int clampedX = Math.Clamp(x, 0, _board.Width - 1);
        int clampedY = Math.Clamp(y, 0, _board.Height - 1);
        if (clampedX == _cursorX && clampedY == _cursorY)
        {
            return false;
        }

        _cursorX = clampedX;
        _cursorY = clampedY;
        _hooks.OnCursorMoved(_cursorX, _cursorY);
        return true;
    }

    private bool Restart()
    {
        (_board, _hooks) = _createBoard();
        CenterCursor();
        return true;
    }

    private void CenterCursor()
    {
        _cursorX = _board.Width / 2;
        _cursorY = _board.Height / 2;
    }

    private void Render()
    {
        (int Columns, int Rows) size = WindowSize();
        _lastSize = size;

        IReadOnlyList<string> lines = _renderer.Render(_board, _cursorX, _cursorY, size.Columns);
        int neededColumns = _renderer.Metrics.FrameWidth(_board.Width);

        if (size.Columns < neededColumns || size.Rows < lines.Count)
        {
            Console.Out.Write(
                $"\x1b[H\x1b[0J\x1b[93mTerminal too small\x1b[0m  " +
                $"need {neededColumns}x{lines.Count}, have {size.Columns}x{size.Rows}\n" +
                "Resize the window, or press Q to quit.\n");
            Console.Out.Flush();
            return;
        }

        var frame = new StringBuilder();
        frame.Append("\x1b[H");

        for (int i = 0; i < lines.Count; i++)
        {
            frame.Append(lines[i]).Append("\x1b[K");
            if (i < lines.Count - 1)
            {
                frame.Append('\n');
            }
        }

        frame.Append("\x1b[0J");
        Console.Out.Write(frame.ToString());
        Console.Out.Flush();
    }

    private static (int Columns, int Rows) WindowSize()
    {
        try
        {
            return (Console.WindowWidth, Console.WindowHeight);
        }
        catch (IOException)
        {
            return (80, 24);
        }
    }
}
