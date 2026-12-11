using System.Text.Json;
using System.Text.Json.Serialization;

namespace Minesweeper.Configuration;

/// <summary>
/// Named board presets read from a small JSON file:
///
/// <code>
/// {
///   "beginner":     { "width": 9,  "height": 9,  "mines": 10 },
///   "intermediate": { "width": 16, "height": 16, "mines": 40 },
///   "expert":       { "width": 30, "height": 16, "mines": 99 }
/// }
/// </code>
///
/// Lookup order for the default file: <c>./minesweeper.json</c>, then
/// <c>$XDG_CONFIG_HOME/minesweeper/minesweeper.json</c> (or
/// <c>~/.config/minesweeper/minesweeper.json</c>).
/// </summary>
public sealed class ConfigurationStore
{
    public const string FileName = "minesweeper.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, BoardPreset> _presets;

    private ConfigurationStore(string path, Dictionary<string, BoardPreset> presets)
    {
        Path = path;
        _presets = presets;
    }

    /// <summary>The file the presets were read from.</summary>
    public string Path { get; }

    /// <summary>Presets by name; lookup is case-insensitive.</summary>
    public IReadOnlyDictionary<string, BoardPreset> Presets => _presets;

    public static string DefaultPath()
    {
        string local = System.IO.Path.Combine(Environment.CurrentDirectory, FileName);
        if (File.Exists(local))
        {
            return local;
        }

        string configHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } directory
            ? directory
            : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");

        return System.IO.Path.Combine(configHome, "minesweeper", FileName);
    }

    public static ConfigurationStore Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new ConfigurationException($"Configuration file not found: {path}");
        }

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (IOException ex)
        {
            throw new ConfigurationException($"Cannot read {path}: {ex.Message}");
        }

        Dictionary<string, PresetDto>? raw;
        try
        {
            raw = JsonSerializer.Deserialize<Dictionary<string, PresetDto>>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new ConfigurationException($"{path} is not valid JSON: {ex.Message}");
        }

        if (raw is null)
        {
            throw new ConfigurationException($"{path} must be a JSON object of named configurations.");
        }

        var presets = new Dictionary<string, BoardPreset>(StringComparer.OrdinalIgnoreCase);
        foreach ((string name, PresetDto dto) in raw)
        {
            if (dto.Width is not { } width || dto.Height is not { } height || dto.Mines is not { } mines)
            {
                throw new ConfigurationException(
                    $"Configuration '{name}' in {path} needs integer 'width', 'height' and 'mines'.");
            }

            if (width < 1 || height < 1)
            {
                throw new ConfigurationException(
                    $"Configuration '{name}' in {path} has an invalid size of {width}x{height}.");
            }

            if (mines < 0 || mines >= width * height)
            {
                throw new ConfigurationException(
                    $"Configuration '{name}' in {path} has {mines} mines, which does not fit a {width}x{height} board.");
            }

            presets[name] = new BoardPreset(width, height, mines);
        }

        return new ConfigurationStore(path, presets);
    }

    private sealed class PresetDto
    {
        [JsonPropertyName("width")]
        public int? Width { get; set; }

        [JsonPropertyName("height")]
        public int? Height { get; set; }

        [JsonPropertyName("mines")]
        public int? Mines { get; set; }
    }
}
