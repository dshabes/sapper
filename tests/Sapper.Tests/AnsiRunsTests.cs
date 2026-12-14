using Sapper.Presentation;
using Xunit;

namespace Sapper.Tests;

public sealed class AnsiRunsTests
{
    [Fact]
    public void PlainText_IsOneRunWithDefaultColours()
    {
        IReadOnlyList<AnsiRuns.Run> runs = AnsiRuns.Parse("abc");

        AnsiRuns.Run run = Assert.Single(runs);
        Assert.Equal(0, run.Column);
        Assert.Equal("abc", run.Text);
        Assert.Equal(AnsiRuns.DefaultForeground, run.Foreground);
        Assert.Equal(AnsiRuns.DefaultBackground, run.Background);
        Assert.False(run.Bold);
    }

    [Fact]
    public void ColourChange_SplitsRunsAtVisibleColumns()
    {
        IReadOnlyList<AnsiRuns.Run> runs = AnsiRuns.Parse("\x1b[31mA\x1b[0mBC");

        Assert.Equal(2, runs.Count);
        Assert.Equal(0, runs[0].Column);
        Assert.Equal("A", runs[0].Text);
        Assert.Equal("#cd0000", runs[0].Foreground);
        Assert.Equal(1, runs[1].Column);
        Assert.Equal("BC", runs[1].Text);
        Assert.Equal(AnsiRuns.DefaultForeground, runs[1].Foreground);
    }

    [Fact]
    public void Reverse_SwapsForegroundAndBackground()
    {
        AnsiRuns.Run run = Assert.Single(AnsiRuns.Parse("\x1b[7;31mA"));

        Assert.Equal(AnsiRuns.DefaultBackground, run.Foreground);
        Assert.Equal("#cd0000", run.Background);
    }

    [Fact]
    public void Palette256_ResolvesCubeAndGreyscaleEntries()
    {
        AnsiRuns.Run run = Assert.Single(AnsiRuns.Parse("\x1b[38;5;16;48;5;220mX"));

        Assert.Equal("#000000", run.Foreground);
        Assert.Equal("#ffd700", run.Background);
        Assert.Equal("#080808", AnsiRuns.Palette(232));
    }

    [Fact]
    public void BoldAndResetAreTracked()
    {
        IReadOnlyList<AnsiRuns.Run> runs = AnsiRuns.Parse("\x1b[1;96mA\x1b[0mB");

        Assert.True(runs[0].Bold);
        Assert.Equal("#00ffff", runs[0].Foreground);
        Assert.False(runs[1].Bold);
    }

    [Fact]
    public void RenderedBoardLine_HasTheSameVisibleWidth()
    {
        var renderer = new BoardRenderer(color: true);
        var game = new Sapper.Rules.Game(9, 9, 10, new Random(1));
        var metrics = new BoardMetrics(3, 3, BoardLayout.Side);

        IReadOnlyList<string> lines = renderer.Render(game, 4, 4, columns: 100, metrics);

        foreach (string line in lines)
        {
            int visible = AnsiRuns.Parse(line).Sum(run => run.Text.Length);
            Assert.Equal(VisibleWidth(line), visible);
        }
    }

    private static int VisibleWidth(string line)
    {
        int width = 0;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '\u001b')
            {
                i = line.IndexOf('m', i);
                continue;
            }

            width++;
        }

        return width;
    }
}
