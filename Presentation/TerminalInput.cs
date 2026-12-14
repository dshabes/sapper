using System.Text;

namespace Minesweeper.Presentation;

/// <summary>
/// Turns terminal bytes into <see cref="InputEvent"/>s.
///
/// A background thread does the blocking read and the main thread drains a
/// small queue. That keeps input independent of .NET's console stream (see
/// <see cref="OpenTerminal"/>) and lets the caller stay responsive while idle.
///
/// Supported: plain keys, ANSI arrow keys, and SGR mouse reports
/// (<c>ESC [ &lt; b ; x ; y M/m</c>).
/// </summary>
public sealed class TerminalInput
{
    private const byte Escape = 0x1b;

    /// <summary>How quiet the stream must be before a lone ESC counts as Escape.</summary>
    private const int EscapeQuietMs = 60;

    /// <summary>Wake-up interval, so the caller can notice resize/quit promptly.</summary>
    private const int PollMs = 30;

    private readonly object _gate = new();
    private readonly Queue<byte> _pending = new();
    private readonly List<byte> _buffer = new();
    private readonly Stream _input = OpenTerminal();

    private long _lastByteAt;
    private bool _eof;

    /// <summary>
    /// Opens the terminal for reading without going through <see cref="Console"/>:
    /// .NET's console input stream re-applies the tty state it captured at
    /// startup on its first read, which would silently undo our raw mode and
    /// wedge the read.
    /// </summary>
    private static Stream OpenTerminal()
    {
        try
        {
            return new FileStream("/dev/tty", FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Console.OpenStandardInput();
        }
    }

    public TerminalInput()
    {
        var reader = new Thread(ReadLoop)
        {
            IsBackground = true,
            Name = "terminal-input",
        };
        reader.Start();
    }

    /// <summary>Waits briefly, then returns every event that is complete.</summary>
    public IReadOnlyList<InputEvent> Poll()
    {
        WaitForData(PollMs);

        var events = new List<InputEvent>();
        bool eof;

        lock (_gate)
        {
            while (_pending.Count > 0)
            {
                _buffer.Add(_pending.Dequeue());
            }

            eof = _eof;
        }

        while (TryTake(out InputEvent? input))
        {
            if (input is not null)
            {
                events.Add(input);
            }
        }

        if (eof)
        {
            _buffer.Clear();
            events.Add(new QuitEvent());
            return events;
        }

        // A lone ESC that has gone quiet is the Escape key, not the start of a
        // sequence. Arrow keys arrive as ESC [ x within a few milliseconds.
        if (_buffer.Count == 1 && _buffer[0] == Escape && IsQuiet(EscapeQuietMs))
        {
            _buffer.Clear();
            events.Add(new QuitEvent());
        }

        return events;
    }

    private void ReadLoop()
    {
        try
        {
            while (true)
            {
                int read = _input.ReadByte();
                if (read < 0)
                {
                    break;
                }

                lock (_gate)
                {
                    _pending.Enqueue((byte)read);
                    _lastByteAt = Environment.TickCount64;
                    Monitor.Pulse(_gate);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Terminal closed or stream torn down: fall through to EOF.
        }
        finally
        {
            lock (_gate)
            {
                _eof = true;
                Monitor.Pulse(_gate);
            }
        }
    }

    private void WaitForData(int timeoutMs)
    {
        lock (_gate)
        {
            if (_pending.Count == 0 && !_eof)
            {
                Monitor.Wait(_gate, timeoutMs);
            }
        }
    }

    private bool IsQuiet(int milliseconds) =>
        Environment.TickCount64 - _lastByteAt >= milliseconds;

    private bool TryTake(out InputEvent? input)
    {
        input = null;

        if (_buffer.Count == 0)
        {
            return false;
        }

        byte first = _buffer[0];
        if (first != Escape)
        {
            _buffer.RemoveAt(0);
            input = FromPrintable((char)first);
            return true;
        }

        if (_buffer.Count < 2)
        {
            return false;
        }

        byte second = _buffer[1];

        if (second == (byte)'[')
        {
            int finalIndex = -1;
            for (int i = 2; i < _buffer.Count; i++)
            {
                if (_buffer[i] is >= 0x40 and <= 0x7e)
                {
                    finalIndex = i;
                    break;
                }
            }

            if (finalIndex < 0)
            {
                return false;
            }

            string parameters = Encoding.ASCII.GetString(_buffer.GetRange(2, finalIndex - 2).ToArray());
            char final = (char)_buffer[finalIndex];
            _buffer.RemoveRange(0, finalIndex + 1);
            input = FromControlSequence(parameters, final);
            return true;
        }

        if (second == (byte)'O')
        {
            if (_buffer.Count < 3)
            {
                return false;
            }

            char code = (char)_buffer[2];
            _buffer.RemoveRange(0, 3);
            input = FromArrow(code);
            return true;
        }

        // ESC followed by something that does not start a sequence: treat the
        // ESC as Escape and let the following byte be handled on its own.
        _buffer.RemoveAt(0);
        input = new QuitEvent();
        return true;
    }

    private static InputEvent? FromPrintable(char c) => c switch
    {
        'q' or 'Q' => new QuitEvent(),
        'f' or 'F' => new FlagEvent(),
        'c' or 'C' => new ChordEvent(),
        'r' or 'R' => new RestartEvent(),
        ' ' or '\r' or '\n' => new RevealEvent(),
        'h' or 'a' or 'A' => new MoveCursorEvent(-1, 0),
        'l' or 'd' or 'D' => new MoveCursorEvent(1, 0),
        'k' or 'w' or 'W' => new MoveCursorEvent(0, -1),
        'j' or 's' or 'S' => new MoveCursorEvent(0, 1),
        _ => null,
    };

    private static InputEvent? FromControlSequence(string parameters, char final)
    {
        if (parameters.Length == 0)
        {
            return FromArrow(final);
        }

        if (parameters[0] == '<' && final is 'M' or 'm')
        {
            return FromSgrMouse(parameters[1..], isPress: final == 'M');
        }

        return null;
    }

    private static InputEvent? FromArrow(char code) => code switch
    {
        'A' => new MoveCursorEvent(0, -1),
        'B' => new MoveCursorEvent(0, 1),
        'C' => new MoveCursorEvent(1, 0),
        'D' => new MoveCursorEvent(-1, 0),
        _ => null,
    };

    private static InputEvent? FromSgrMouse(string body, bool isPress)
    {
        string[] parts = body.Split(';');
        if (parts.Length != 3
            || !int.TryParse(parts[0], out int code)
            || !int.TryParse(parts[1], out int column)
            || !int.TryParse(parts[2], out int row))
        {
            return null;
        }

        if (!isPress)
        {
            return null; // releases carry no new intent
        }

        if ((code & 64) != 0)
        {
            return null; // wheel
        }

        if ((code & 32) != 0)
        {
            return new PointerEvent(column, row, PointerAction.Hover);
        }

        return (code & 3) switch
        {
            0 => new PointerEvent(column, row, PointerAction.Reveal),
            1 => new PointerEvent(column, row, PointerAction.Chord),
            2 => new PointerEvent(column, row, PointerAction.Flag),
            _ => null,
        };
    }
}
