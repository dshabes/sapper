using Minesweeper.Model;
using Minesweeper.Presentation;

try
{
    RunOptions options = RunOptions.Parse(args);

    if (options.ShowHelp)
    {
        Console.WriteLine(RunOptions.HelpText);
        return;
    }

    if (options.Width > 100 || options.Height > 100)
    {
        throw new ArgumentException("Boards larger than 100x100 are not supported.");
    }

    var board = new Board(options.Width, options.Height);
    if (options.Demo)
    {
        DemoHooks.Seed(board);
    }

    if (options.Dump)
    {
        // No ANSI in the dump so it is readable in a file or a pipe.
        var dumpRenderer = new BoardRenderer(color: false);
        IReadOnlyList<string> lines = dumpRenderer.Render(board, board.Width / 2, board.Height / 2, columns: 120);
        Console.WriteLine(string.Join('\n', lines));
        return;
    }

    if (Console.IsOutputRedirected)
    {
        Console.Error.WriteLine("This UI draws to a terminal. Use --dump for one frame, or --help.");
        Environment.ExitCode = 1;
        return;
    }

    IBoardHooks hooks = options.Demo ? new DemoHooks(board) : new NoOpHooks();
    var renderer = new BoardRenderer(color: !options.NoColor);
    new GameShell(board, hooks, renderer).Run();
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine(ex.Message);
    Console.Error.WriteLine("Try --help.");
    Environment.ExitCode = 2;
}
