namespace Minesweeper.Configuration;

/// <summary>
/// A named board setup: everything a new game needs, minus the rules that are
/// not implemented yet.
/// </summary>
public sealed record BoardPreset(int Width, int Height, int Mines);

/// <summary>
/// Invalid or missing configuration. The message is written for the user, so
/// the CLI prints it as-is and exits with a usage error.
/// </summary>
public sealed class ConfigurationException(string message) : Exception(message);
