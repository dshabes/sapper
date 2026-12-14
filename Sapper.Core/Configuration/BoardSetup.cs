namespace Sapper.Configuration;

/// <summary>
/// Combines a named preset with explicit sizes and checks the result. Shared by
/// every front end so they accept and reject the same boards.
/// </summary>
public static class BoardSetup
{
    public const int DefaultWidth = 9;
    public const int DefaultHeight = 9;
    public const int DefaultMines = 10;

    /// <summary>
    /// Explicit values override the preset, and the preset overrides the
    /// built-in beginner board.
    /// </summary>
    public static (int Width, int Height, int Mines) Resolve(
        BoardPreset? preset,
        int? width,
        int? height,
        int? mines)
    {
        int finalWidth = width ?? preset?.Width ?? DefaultWidth;
        int finalHeight = height ?? preset?.Height ?? DefaultHeight;
        int finalMines = mines ?? preset?.Mines ?? DefaultMines;

        if (finalWidth is < 1 or > 100 || finalHeight is < 1 or > 100)
        {
            throw new ConfigurationException(
                $"Board width and height must be between 1 and 100 (got {finalWidth}x{finalHeight}).");
        }

        if (finalMines < 0 || finalMines >= finalWidth * finalHeight)
        {
            throw new ConfigurationException(
                $"Mines must be between 0 and {finalWidth * finalHeight - 1} for a {finalWidth}x{finalHeight} board (got {finalMines}).");
        }

        return (finalWidth, finalHeight, finalMines);
    }
}
