using System.Diagnostics;
using System.Text;

namespace Minesweeper.Presentation;

/// <summary>
/// Puts the terminal into the mode the UI needs — no echo, no line buffering,
/// short reads, mouse reporting, alternate screen — and restores it afterwards.
/// Linux/macOS only; it relies on <c>stty</c>.
/// </summary>
public sealed class TerminalSession : IDisposable
{
    private string? _savedState;
    private bool _active;

    public void Enter()
    {
        if (!RunStty("-g", out string saved) || string.IsNullOrWhiteSpace(saved))
        {
            throw new InvalidOperationException(
                "Cannot configure the terminal. Run this inside a normal interactive terminal.");
        }

        _savedState = saved.Trim();
        _active = true; // restore on the way out even if the next step fails

        // .NET (re)applies its own read settings on the first read, so VMIN/VTIME
        // cannot be relied on. Input is therefore read on a background thread;
        // see TerminalInput.
        if (!RunStty("-icanon -echo -ixon", out _))
        {
            throw new InvalidOperationException("Cannot switch the terminal into raw mode.");
        }

        var sequence = new StringBuilder();
        sequence.Append("\x1b[?1049h"); // alternate screen buffer
        sequence.Append("\x1b[?25l");   // hide the hardware cursor
        sequence.Append("\x1b[?1003h"); // report all mouse motion
        sequence.Append("\x1b[?1006h"); // SGR mouse encoding
        sequence.Append("\x1b[2J\x1b[H");
        Console.Out.Write(sequence.ToString());
        Console.Out.Flush();
    }

    public void Dispose()
    {
        if (!_active)
        {
            return;
        }

        _active = false;

        try
        {
            Console.Out.Write("\x1b[?1003l\x1b[?1006l\x1b[0m\x1b[?25h\x1b[?1049l");
            Console.Out.Flush();
        }
        catch (IOException)
        {
            // The terminal may already be gone; nothing to restore visually.
        }

        RunStty(_savedState ?? "sane", out _);
    }

    private static bool RunStty(string arguments, out string output)
    {
        output = string.Empty;

        try
        {
            var startInfo = new ProcessStartInfo("stty")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };

            foreach (string argument in arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                startInfo.ArgumentList.Add(argument);
            }

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return false;
            }

            output = process.StandardOutput.ReadToEnd();
            return process.WaitForExit(2_000) && process.ExitCode == 0;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}
