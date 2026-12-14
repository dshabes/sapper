using System.Text;

namespace Sapper.Presentation;

/// <summary>
/// Splits one line of SGR-coloured text, as <see cref="BoardRenderer"/> writes
/// it, into runs of equal style. A front end that is not a terminal (such as
/// the browser build) paints the runs itself.
///
/// Only the SGR codes the renderer uses are understood: reset, bold, reverse,
/// the 8/16 colours and the 256-colour palette. Colours are resolved to hex,
/// with reverse video applied, so the caller needs no terminal knowledge.
/// </summary>
public static class AnsiRuns
{
    /// <summary>Text colour where no colour is set, matching a dark terminal.</summary>
    public const string DefaultForeground = "#cccccc";

    /// <summary>Background where no colour is set, matching a dark terminal.</summary>
    public const string DefaultBackground = "#1e1e1e";

    private const char Escape = '\u001b';

    /// <summary>The standard xterm 16-colour palette.</summary>
    private static readonly string[] Ansi16 =
    {
        "#000000", "#cd0000", "#00cd00", "#cdcd00", "#0000ee", "#cd00cd", "#00cdcd", "#e5e5e5",
        "#7f7f7f", "#ff0000", "#00ff00", "#ffff00", "#5c5cff", "#ff00ff", "#00ffff", "#ffffff",
    };

    /// <summary>A run of visible text that shares one style.</summary>
    /// <param name="Column">Zero-based visible column where the run starts.</param>
    /// <param name="Text">The visible characters.</param>
    /// <param name="Foreground">Resolved text colour, as #rrggbb.</param>
    /// <param name="Background">Resolved background colour, as #rrggbb.</param>
    /// <param name="Bold">True when the text is bold.</param>
    public sealed record Run(int Column, string Text, string Foreground, string Background, bool Bold);

    public static IReadOnlyList<Run> Parse(string line)
    {
        var runs = new List<Run>();
        var text = new StringBuilder();
        int runStart = 0;

        string? foreground = null;
        string? background = null;
        bool bold = false;
        bool reverse = false;

        int i = 0;
        while (i < line.Length)
        {
            if (line[i] == Escape && i + 1 < line.Length && line[i + 1] == '[')
            {
                int end = line.IndexOf('m', i + 2);
                if (end >= 0)
                {
                    Flush();
                    ApplyParameters(line[(i + 2)..end]);
                    i = end + 1;
                    continue;
                }
            }

            text.Append(line[i]);
            i++;
        }

        Flush();
        return runs;

        void Flush()
        {
            if (text.Length == 0)
            {
                return;
            }

            string fg = foreground ?? DefaultForeground;
            string bg = background ?? DefaultBackground;
            if (reverse)
            {
                (fg, bg) = (bg, fg);
            }

            runs.Add(new Run(runStart, text.ToString(), fg, bg, bold));
            runStart += text.Length;
            text.Clear();
        }

        void ApplyParameters(string body)
        {
            string[] parts = body.Length == 0 ? ["0"] : body.Split(';');

            for (int p = 0; p < parts.Length; p++)
            {
                if (!int.TryParse(parts[p], out int code))
                {
                    continue;
                }

                switch (code)
                {
                    case 0:
                        foreground = null;
                        background = null;
                        bold = false;
                        reverse = false;
                        break;
                    case 1:
                        bold = true;
                        break;
                    case 22:
                        bold = false;
                        break;
                    case 7:
                        reverse = true;
                        break;
                    case 27:
                        reverse = false;
                        break;
                    case 39:
                        foreground = null;
                        break;
                    case 49:
                        background = null;
                        break;
                    case >= 30 and <= 37:
                        foreground = Palette(code - 30);
                        break;
                    case >= 40 and <= 47:
                        background = Palette(code - 40);
                        break;
                    case >= 90 and <= 97:
                        foreground = Palette(code - 90 + 8);
                        break;
                    case >= 100 and <= 107:
                        background = Palette(code - 100 + 8);
                        break;
                    case 38 or 48 when p + 2 < parts.Length
                        && parts[p + 1] == "5"
                        && int.TryParse(parts[p + 2], out int index):
                        if (code == 38)
                        {
                            foreground = Palette(index);
                        }
                        else
                        {
                            background = Palette(index);
                        }

                        p += 2;
                        break;
                }
            }
        }
    }

    /// <summary>Hex colour for an entry in the 256-colour palette.</summary>
    public static string Palette(int index)
    {
        index = Math.Clamp(index, 0, 255);

        if (index < 16)
        {
            return Ansi16[index];
        }

        if (index < 232)
        {
            int n = index - 16;
            return Hex(CubeLevel(n / 36), CubeLevel(n / 6 % 6), CubeLevel(n % 6));
        }

        int grey = 8 + (index - 232) * 10;
        return Hex(grey, grey, grey);
    }

    private static int CubeLevel(int step) => step == 0 ? 0 : 55 + step * 40;

    private static string Hex(int red, int green, int blue) => $"#{red:x2}{green:x2}{blue:x2}";
}
