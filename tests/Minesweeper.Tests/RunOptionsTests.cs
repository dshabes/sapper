using Minesweeper.Presentation;
using Xunit;

namespace Minesweeper.Tests;

public sealed class RunOptionsTests
{
    [Fact]
    public void Stacked_IsParsed()
    {
        Assert.True(RunOptions.Parse(["--stacked"]).Stacked);
        Assert.False(RunOptions.Parse([]).Stacked);
    }

    [Fact]
    public void Dump_IsParsed()
    {
        Assert.True(RunOptions.Parse(["--dump"]).Dump);
    }

    [Fact]
    public void Demo_IsNoLongerAnOption()
    {
        Assert.Throws<ArgumentException>(() => RunOptions.Parse(["--demo"]));
    }

    [Fact]
    public void LastCellSizeWins()
    {
        RunOptions options = RunOptions.Parse(["--cell", "5x3", "--compact"]);
        Assert.Equal(2, options.CellWidth);
        Assert.Equal(1, options.CellHeight);
    }
}
