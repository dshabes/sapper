using Sapper.Configuration;

namespace Sapper.Web;

/// <summary>
/// The game options the page reads from its query string. The names match the
/// console flags, for example <c>?width=16&amp;height=16&amp;mines=40</c>,
/// <c>?config=expert</c> or <c>?seed=7</c>. Unknown parameters are ignored, and
/// a repeated parameter uses its last value, as the console does for flags.
/// </summary>
public sealed record GameRequest(int? Width, int? Height, int? Mines, string? Config, int? Seed)
{
    public static GameRequest FromUri(string uri)
    {
        Dictionary<string, string> query = ParseQuery(new Uri(uri).Query);

        return new GameRequest(
            Width: Integer(query, "width", minimum: 1),
            Height: Integer(query, "height", minimum: 1),
            Mines: Integer(query, "mines", minimum: 0),
            Config: query.TryGetValue("config", out string? config) ? config : null,
            Seed: Integer(query, "seed", minimum: null));
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (string pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int equals = pair.IndexOf('=');
            string name = Unescape(equals < 0 ? pair : pair[..equals]);
            values[name] = equals < 0 ? string.Empty : Unescape(pair[(equals + 1)..]);
        }

        return values;
    }

    private static string Unescape(string text) => Uri.UnescapeDataString(text.Replace('+', ' '));

    private static int? Integer(IReadOnlyDictionary<string, string> query, string name, int? minimum)
    {
        if (!query.TryGetValue(name, out string? raw))
        {
            return null;
        }

        if (!int.TryParse(raw, out int value))
        {
            throw new ConfigurationException($"{name} expects a whole number (got '{raw}').");
        }

        if (minimum is { } floor && value < floor)
        {
            throw new ConfigurationException($"{name} expects a number of at least {floor} (got {value}).");
        }

        return value;
    }
}
