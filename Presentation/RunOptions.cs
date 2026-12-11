namespace Minesweeper.Presentation;

/// <summary>Command-line options for the presentation prototype.</summary>
public sealed class RunOptions
{
    public const string HelpText = """
        CLI Minesweeper (presentation prototype)

        Usage: minesweeper [options]

          --width N      board width in cells (default 9)
          --height N     board height in cells (default 9)
          --demo         seed sample cells and wire throwaway demo hooks
          --no-color     plain output (also honours the NO_COLOR variable)
          --dump         print a single frame and exit
          -h, --help     show this help

        Keys   arrows or hjkl to move, Enter/Space to reveal, F to flag, Q/Esc to quit
        Mouse  left click reveals, right click flags, moving the mouse moves the cursor
        Cells  # covered   ! flagged   * blown mine   1-8 mines nearby (blank = zero)
        """;

    public int Width { get; private init; } = 9;

    public int Height { get; private init; } = 9;

    public bool Demo { get; private init; }

    public bool NoColor { get; private init; } = Environment.GetEnvironmentVariable("NO_COLOR") is not null;

    public bool Dump { get; private init; }

    public bool ShowHelp { get; private init; }

    public static RunOptions Parse(string[] args)
    {
        int width = 9;
        int height = 9;
        bool demo = false;
        bool noColor = Environment.GetEnvironmentVariable("NO_COLOR") is not null;
        bool dump = false;
        bool help = false;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--width":
                    width = NextInt(args, ref i, "--width");
                    break;
                case "--height":
                    height = NextInt(args, ref i, "--height");
                    break;
                case "--demo":
                    demo = true;
                    break;
                case "--no-color":
                    noColor = true;
                    break;
                case "--dump":
                    dump = true;
                    break;
                case "-h" or "--help":
                    help = true;
                    break;
                default:
                    throw new ArgumentException($"Unknown option '{args[i]}'.");
            }
        }

        return new RunOptions
        {
            Width = width,
            Height = height,
            Demo = demo,
            NoColor = noColor,
            Dump = dump,
            ShowHelp = help,
        };
    }

    private static int NextInt(string[] args, ref int index, string name)
    {
        if (index + 1 >= args.Length
            || !int.TryParse(args[index + 1], out int value)
            || value <= 0)
        {
            throw new ArgumentException($"{name} expects a positive integer.");
        }

        index++;
        return value;
    }
}
