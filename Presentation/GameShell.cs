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
    private readonly BoardMetrics _requestedMetrics;
    private readonly bool _forceStacked;
    private IBoardView _board;
    private IBoardHooks _hooks;
    private TerminalInput? _input;

    // The cell size actually drawn: the requested one when it fits, otherwise
    // the largest one that does. Hit-testing must use exactly this geometry.
    private BoardMetrics _metrics;
    private BoardMetrics? _fitted;

    private int _cursorX;
    private int _cursorY;
    private bool _quit;
    private volatile bool _cancelled;
    private (int Columns, int Rows) _lastSize = (-1, -1);

    // Round clock, owned here so the rules and the renderer stay clock-free.
    // -1 means "not started" or "not stopped yet"; the string is never shown.
    private long _timerStartedAt = -1;
    private long _timerStoppedAt = -1;
    private long _secondsShown;

    /// <param name="createBoard">
    /// Builds one round: the board to draw and the hooks that act on it. It is
    /// called once now and once for every restart, so a restart can rebuild a
    /// game with the same setup.
    /// </param>
    /// <param name="metrics">The cell size requested on the command line.</param>
    /// <param name="forceStacked">
    /// Keep the messages above and below the field even when a side panel fits.
    /// </param>
    public GameShell(
        Func<(IBoardView Board, IBoardHooks Hooks)> createBoard,
        BoardRenderer renderer,
        BoardMetrics metrics,
        bool forceStacked = false)
    {
        _createBoard = createBoard;
        _renderer = renderer;
        _requestedMetrics = metrics;
        _forceStacked = forceStacked;
        _metrics = metrics;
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
                    Refit(size);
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

                // Redraw once a second so the clock advances even when no
                // input arrives.
                SyncTimer();
                if (ElapsedSeconds() != _secondsShown)
                {
                    dirty = true;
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
                if (_metrics.HitTest(pointer.Column, pointer.Row, _board.Width, _board.Height) is not { } cell)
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
        _timerStartedAt = -1;
        _timerStoppedAt = -1;
        return true;
    }

    private void CenterCursor()
    {
        _cursorX = _board.Width / 2;
        _cursorY = _board.Height / 2;
    }

    private void Render()
    {
        SyncTimer();
        long elapsedSeconds = ElapsedSeconds();
        _secondsShown = elapsedSeconds;

        (int Columns, int Rows) size = WindowSize();
        _lastSize = size;
        Refit(size);

        IReadOnlyList<string> lines = _renderer.Render(
            _board, _cursorX, _cursorY, size.Columns, _metrics, ShrinkNote(), elapsedSeconds);

        if (_fitted is null)
        {
            // Even the compact 2x1 cell does not fit, in either layout.
            int neededColumns = BoardMetrics.Compact.FrameWidth(_board.Width);
            int neededRows = BoardMetrics.Compact.TotalHeight(_board.Height);

            Console.Out.Write(
                $"\x1b[H\x1b[0J\x1b[93mTerminal too small\x1b[0m  " +
                $"need {neededColumns}x{neededRows}, have {size.Columns}x{size.Rows}\n" +
                "The board does not fit even with 2x1 cells.\n" +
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

    /// <summary>
    /// Chooses the cell size to draw. A larger block is a preference, so the
    /// largest one that fits wins; hit-testing uses the same geometry.
    /// </summary>
    private void Refit((int Columns, int Rows) size)
    {
        _fitted = BoardMetrics.Fit(
            _requestedMetrics, _board.Width, _board.Height, size.Columns, size.Rows,
            stacked: _forceStacked);

        if (_fitted is { } fitted)
        {
            _metrics = fitted;
        }
    }

    /// <summary>Explains a reduced cell size in the status line, or null.</summary>
    private string? ShrinkNote()
    {
        if (_fitted is not { } fitted
            || (fitted.CellWidth == _requestedMetrics.CellWidth
                && fitted.CellHeight == _requestedMetrics.CellHeight))
        {
            return null;
        }

        string requested = $"{_requestedMetrics.CellWidth}x{_requestedMetrics.CellHeight}";
        int neededRows = _board.Height * _requestedMetrics.CellHeight
            + BoardMetrics.FrameBorderRows
            + (fitted.SidePanel
                ? 0
                : BoardMetrics.StackedChromeRowsFor(
                    _requestedMetrics.CellWidth, _requestedMetrics.CellHeight));
        int neededColumns;

        if (fitted.SidePanel)
        {
            neededColumns = _requestedMetrics.FrameWidth(_board.Width)
                + BoardMetrics.PanelGap + BoardMetrics.MinimumPanelWidth;
        }
        else
        {
            neededColumns = _requestedMetrics.FrameWidth(_board.Width);
        }

        string need = neededRows > _lastSize.Rows
            ? $"needs {neededRows} rows"
            : $"needs {neededColumns} columns";

        return $"cells {fitted.CellWidth}x{fitted.CellHeight} ({requested} {need})";
    }

    /// <summary>
    /// Starts the clock on the first reveal and freezes it when the round ends,
    /// so later redraws keep showing the finishing time.
    /// </summary>
    private void SyncTimer()
    {
        long now = Environment.TickCount64;

        if (_timerStartedAt < 0 && _board.HasStarted)
        {
            _timerStartedAt = now;
        }

        if (_timerStartedAt >= 0 && _timerStoppedAt < 0 && _board.Status != GameStatus.Playing)
        {
            _timerStoppedAt = now;
        }
    }

    /// <summary>Whole seconds on the round clock, from zero until a win or loss.</summary>
    private long ElapsedSeconds()
    {
        if (_timerStartedAt < 0)
        {
            return 0;
        }

        long end = _timerStoppedAt >= 0 ? _timerStoppedAt : Environment.TickCount64;
        return Math.Max(0, (end - _timerStartedAt) / 1000);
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
