namespace Minesweeper.Presentation;

/// <summary>Command-line options for the presentation prototype.</summary>
public sealed class RunOptions
{
    public const string HelpText = """
        CLI Minesweeper

        Usage: minesweeper [options]

          --width N        board width in cells (default 9, or the preset's)
          --height N       board height in cells (default 9, or the preset's)
          --mines N        number of mines (default 10, or the preset's)
          --cell WxH       cell size in terminal characters (default 3x3, W 2-9 H 1-9)
          --compact        use the original 2x1 single-line cells (same as --cell 2x1)
          --stacked        keep the messages above and below the field even when
                           a side panel would fit
          --config NAME    use a named configuration from the config file
          --config-file P  read configurations from file P
          --list-configs   list the named configurations and exit
          --seed N         use a fixed random seed (reproducible for the same first click)
          --demo           preview the renderer with sample cells and no rules
          --no-color       plain output (also honours the NO_COLOR variable)
          --dump           print a single frame and exit
          -h, --help       show this help

        Explicit --width/--height/--mines override the named configuration.

        Cells are reduced automatically when the terminal cannot fit the
        requested --cell size; the status line shows the size actually used.
        The last of --cell and --compact wins when both are given.
        The field sits on the left with the messages to its right; narrow
        terminals fall back to messages above and below the field, and
        --stacked forces that layout even when the side panel would fit. The key
        hints and the restart/quit commands share the bottom, on separate lines;
        a win or loss replaces the hints with a bright result banner.

        Keys   arrows, hjkl or WASD move, Enter/Space reveal, F flag, C open around,
               R restart, Q/Esc quit
               Open around reveals the covered neighbours of a number when the
               adjacent flags match that number.
        Mouse  left click reveals, right click flags, middle click opens around,
               moving the mouse moves the cursor
        Cells  # covered   ! flagged   @ mine   X exploded   (blank = zero)
               Revealed number counts surrounding mines.
               At 3x3 or larger covered cells are hashes on alternating green
               tiles and flags are ! on alternating orange tiles.
        Timer  under the legend; starts on the first reveal and stops on a win
               or loss. Compact cells use regular digits, 3x3 or larger cells
               use green five-row ASCII digits.
        """;

    /// <summary>Board width, or null to use the preset / default.</summary>
    public int? Width { get; private init; }

    /// <summary>Board height, or null to use the preset / default.</summary>
    public int? Height { get; private init; }

    /// <summary>Mine count, or null to use the preset / default.</summary>
    public int? Mines { get; private init; }

    /// <summary>Cell width in terminal columns, or null for the default 3.</summary>
    public int? CellWidth { get; private init; }

    /// <summary>Cell height in terminal rows, or null for the default 3.</summary>
    public int? CellHeight { get; private init; }

    /// <summary>Name of a preset in the configuration file.</summary>
    public string? ConfigName { get; private init; }

    /// <summary>Explicit configuration file path; null means the default lookup.</summary>
    public string? ConfigFile { get; private init; }

    public bool ListConfigs { get; private init; }

    /// <summary>Random seed, or null for a fresh layout on every run.</summary>
    public int? Seed { get; private init; }

    public bool Demo { get; private init; }

    public bool NoColor { get; private init; } = Environment.GetEnvironmentVariable("NO_COLOR") is not null;

    /// <summary>Force the stacked layout even when a side panel would fit.</summary>
    public bool Stacked { get; private init; }

    public bool Dump { get; private init; }

    public bool ShowHelp { get; private init; }

    public static RunOptions Parse(string[] args)
    {
        int? width = null;
        int? height = null;
        int? mines = null;
        int? cellWidth = null;
        int? cellHeight = null;
        string? configName = null;
        string? configFile = null;
        bool listConfigs = false;
        int? seed = null;
        bool demo = false;
        bool noColor = Environment.GetEnvironmentVariable("NO_COLOR") is not null;
        bool stacked = false;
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
                case "--mines":
                    mines = NextInt(args, ref i, "--mines", minimum: 0);
                    break;
                case "--cell":
                    (cellWidth, cellHeight) = NextCellSize(args, ref i, "--cell");
                    break;
                case "--compact":
                    cellWidth = BoardMetrics.Compact.CellWidth;
                    cellHeight = BoardMetrics.Compact.CellHeight;
                    break;
                case "--config":
                    configName = NextValue(args, ref i, "--config");
                    break;
                case "--config-file":
                    configFile = NextValue(args, ref i, "--config-file");
                    break;
                case "--list-configs":
                    listConfigs = true;
                    break;
                case "--seed":
                    seed = NextInteger(args, ref i, "--seed");
                    break;
                case "--demo":
                    demo = true;
                    break;
                case "--stacked":
                    stacked = true;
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
            Mines = mines,
            CellWidth = cellWidth,
            CellHeight = cellHeight,
            ConfigName = configName,
            ConfigFile = configFile,
            ListConfigs = listConfigs,
            Seed = seed,
            Demo = demo,
            NoColor = noColor,
            Stacked = stacked,
            Dump = dump,
            ShowHelp = help,
        };
    }

    private static string NextValue(string[] args, ref int index, string name)
    {
        if (index + 1 >= args.Length)
        {
            throw new ArgumentException($"{name} expects a value.");
        }

        index++;
        return args[index];
    }

    private static int NextInt(string[] args, ref int index, string name, int minimum = 1)
    {
        string raw = NextValue(args, ref index, name);
        return int.TryParse(raw, out int value) && value >= minimum
            ? value
            : throw new ArgumentException($"{name} expects an integer of at least {minimum}.");
    }

    private static int NextInteger(string[] args, ref int index, string name)
    {
        string raw = NextValue(args, ref index, name);
        return int.TryParse(raw, out int value)
            ? value
            : throw new ArgumentException($"{name} expects an integer.");
    }

    private static (int Width, int Height) NextCellSize(string[] args, ref int index, string name)
    {
        string raw = NextValue(args, ref index, name);
        string[] parts = raw.Split('x', 'X');

        if (parts.Length != 2
            || !int.TryParse(parts[0], out int width)
            || !int.TryParse(parts[1], out int height)
            || width is < 2 or > 9
            || height is < 1 or > 9)
        {
            throw new ArgumentException(
                $"{name} expects WxH with width 2-9 and height 1-9 (for example 3x3).");
        }

        return (width, height);
    }
}
