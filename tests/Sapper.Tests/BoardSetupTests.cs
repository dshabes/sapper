using Sapper.Configuration;
using Xunit;

namespace Sapper.Tests;

public sealed class BoardSetupTests
{
    [Fact]
    public void NoInput_UsesTheBeginnerBoard()
    {
        Assert.Equal((9, 9, 10), BoardSetup.Resolve(null, null, null, null));
    }

    [Fact]
    public void Preset_OverridesDefaults_AndExplicitSizesOverridePreset()
    {
        var preset = new BoardPreset(16, 16, 40);

        Assert.Equal((16, 16, 40), BoardSetup.Resolve(preset, null, null, null));
        Assert.Equal((16, 10, 40), BoardSetup.Resolve(preset, null, 10, null));
    }

    [Fact]
    public void MinesThatDoNotFit_AreRejected()
    {
        ConfigurationException ex = Assert.Throws<ConfigurationException>(
            () => BoardSetup.Resolve(null, 3, 3, 9));

        Assert.Contains("between 0 and 8", ex.Message);
    }

    [Fact]
    public void SizeOutsideOneToOneHundred_IsRejected()
    {
        Assert.Throws<ConfigurationException>(() => BoardSetup.Resolve(null, 101, 9, 10));
        Assert.Throws<ConfigurationException>(() => BoardSetup.Resolve(null, 0, 9, 10));
    }

    [Fact]
    public void ConfigurationParse_ReadsPresetsFromText()
    {
        ConfigurationStore store = ConfigurationStore.Parse(
            """{ "expert": { "width": 30, "height": 16, "mines": 99 } }""", "memory");

        Assert.Equal(new BoardPreset(30, 16, 99), store.Presets["EXPERT"]);
    }

    [Fact]
    public void ConfigurationParse_NamesTheSourceInErrors()
    {
        ConfigurationException ex = Assert.Throws<ConfigurationException>(
            () => ConfigurationStore.Parse("""{ "bad": { "width": 2, "height": 2, "mines": 4 } }""", "memory"));

        Assert.Contains("memory", ex.Message);
    }
}
