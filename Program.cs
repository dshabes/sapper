using Minesweeper.Configuration;
using Minesweeper.Model;
using Minesweeper.Presentation;
using Minesweeper.Rules;

try
{
    RunOptions options = RunOptions.Parse(args);

    if (options.ShowHelp)
    {
        Console.WriteLine(RunOptions.HelpText);
        return;
    }

    if (options.ListConfigs)
    {
        ListConfigurations(options.ConfigFile);
        return;
    }

    (int width, int height, int mines) = ResolveSetup(options);
    var metrics = new BoardMetrics(
        options.CellWidth ?? BoardMetrics.Standard.CellWidth,
        options.CellHeight ?? BoardMetrics.Standard.CellHeight);

    if (options.Dump)
    {
        (IBoardView board, _) = CreateBoard();

        // No ANSI in the dump so it is readable in a file or a pipe. Pretend
        // the terminal is 120x40 so the dump shows the normal side-panel
        // layout and any automatic cell-size reduction.
        var dumpRenderer = new BoardRenderer(color: false);
        BoardMetrics dumpMetrics =
            BoardMetrics.Fit(
                metrics, board.Width, board.Height, columns: 120, rows: 40,
                stacked: options.Stacked)
            ?? metrics;
        IReadOnlyList<string> lines = dumpRenderer.Render(
            board, board.Width / 2, board.Height / 2, columns: 120, dumpMetrics);
        Console.WriteLine(string.Join('\n', lines));
        return;
    }

    if (Console.IsOutputRedirected)
    {
        Console.Error.WriteLine("This UI draws to a terminal. Use --dump for one frame, or --help.");
        Environment.ExitCode = 1;
        return;
    }

    var renderer = new BoardRenderer(color: !options.NoColor);
    new GameShell(CreateBoard, renderer, metrics, options.Stacked).Run();

    (IBoardView Board, IBoardHooks Hooks) CreateBoard()
    {
        if (options.Demo)
        {
            var demo = new Board(width, height, mines);
            DemoHooks.Seed(demo);
            return (demo, new DemoHooks(demo));
        }

        // Re-applying the seed on restart reproduces the layout for the same
        // first click; without a seed every restart gets a fresh layout.
        Random random = options.Seed is { } seed ? new Random(seed) : Random.Shared;
        var game = new Game(width, height, mines, random);
        return (game, new GameHooks(game));
    }
}
catch (ConfigurationException ex)
{
    Console.Error.WriteLine(ex.Message);
    Environment.ExitCode = 2;
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine(ex.Message);
    Console.Error.WriteLine("Try --help.");
    Environment.ExitCode = 2;
}

static void ListConfigurations(string? configFile)
{
    string path = configFile ?? ConfigurationStore.DefaultPath();
    if (!File.Exists(path))
    {
        Console.WriteLine($"No configuration file found at {path}.");
        Console.WriteLine("""Create one with entries like "beginner": { "width": 9, "height": 9, "mines": 10 }.""");
        return;
    }

    ConfigurationStore store = ConfigurationStore.Load(path);
    if (store.Presets.Count == 0)
    {
        Console.WriteLine($"{path} defines no configurations.");
        return;
    }

    Console.WriteLine($"{path}:");
    foreach ((string name, BoardPreset preset) in store.Presets.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
    {
        Console.WriteLine($"  {name,-16} {preset.Width}x{preset.Height}, {preset.Mines} mines");
    }
}

static (int Width, int Height, int Mines) ResolveSetup(RunOptions options)
{
    int width = 9;
    int height = 9;
    int mines = 10;

    if (options.ConfigName is { } name)
    {
        string path = options.ConfigFile ?? ConfigurationStore.DefaultPath();
        ConfigurationStore store = ConfigurationStore.Load(path);

        if (!store.Presets.TryGetValue(name, out BoardPreset? preset))
        {
            string available = store.Presets.Count == 0
                ? "none defined"
                : string.Join(", ", store.Presets.Keys.Order(StringComparer.OrdinalIgnoreCase));
            throw new ConfigurationException($"No configuration '{name}' in {path} (available: {available}).");
        }

        (width, height, mines) = (preset.Width, preset.Height, preset.Mines);
    }
    else if (options.ConfigFile is { } configFile && !File.Exists(configFile))
    {
        throw new ConfigurationException($"Configuration file not found: {configFile}");
    }

    width = options.Width ?? width;
    height = options.Height ?? height;
    mines = options.Mines ?? mines;

    if (width is < 1 or > 100 || height is < 1 or > 100)
    {
        throw new ConfigurationException($"Board width and height must be between 1 and 100 (got {width}x{height}).");
    }

    if (mines < 0 || mines >= width * height)
    {
        throw new ConfigurationException(
            $"Mines must be between 0 and {width * height - 1} for a {width}x{height} board (got {mines}).");
    }

    return (width, height, mines);
}
