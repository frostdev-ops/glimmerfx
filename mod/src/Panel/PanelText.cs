// SPDX-License-Identifier: MIT
// What the panel says, in the player's language. As in More Spells: i18n/en.json has the English lines, fr.json and de.json have per key the
// English they were made from ("en") and the translation ("text"). A translation whose English has changed since is not used.
using System.Globalization;
using System.Text.Json;
using Kiln;

namespace GlimmerFX;

internal sealed class PanelText
{
    internal sealed record Entry(string En, string Text);

    internal static readonly IReadOnlyDictionary<string, string> English = Read<string>("en");
    private readonly IReadOnlyDictionary<string, Entry> _own;

    private PanelText(string language) => (Language, _own) = (language, language == "en" ? new Dictionary<string, Entry>() : Read<Entry>(language));

    internal static PanelText En { get; } = new("en");
    internal static PanelText Fr { get; } = new("fr");
    internal static PanelText De { get; } = new("de");

    internal string Language { get; }
    internal IReadOnlyDictionary<string, Entry> Table => _own;

    /// <summary>The texts for a game language: <c>fr-fr</c>, <c>de-de</c>; English for every other one.</summary>
    internal static PanelText For(string? gameLanguage) => (gameLanguage ?? "").Split('-', '_')[0].Trim().ToLowerInvariant() switch { "fr" => Fr, "de" => De, _ => En };

    internal static UiText Ui(string key) => UiText.Of(("en", En[key]), ("fr", Fr[key]), ("de", De[key]));

    /// <summary>A line of the panel. The key itself when nobody wrote it, which the tests catch.</summary>
    internal string this[string key] => English.TryGetValue(key, out var en) ? _own.TryGetValue(key, out var own) && own.En == en ? own.Text : en : key;

    internal string this[string key, params object[] with] => string.Format(CultureInfo.InvariantCulture, this[key], with);

    /// <summary>Words that come from the catalog, where they are English: translated under <paramref name="key"/> as long as they are still the
    /// same, and English when not.</summary>
    internal string Of(string key, string english) => _own.TryGetValue(key, out var own) && own.En == english ? own.Text : english;

    internal string About(FxInfo info) => Of("about/" + info.Name, info.About);
    internal string Why(string why) => Of("why/" + why, why);

    /// <summary>A tag, a colour or a place by its name. What another mod brought along is shown as it is written.</summary>
    internal string Name(string kind, string word) => English.ContainsKey($"{kind}/{word}") ? this[$"{kind}/{word}"] : word;

    /// <summary>1.5, or 1,5 where people write it so.</summary>
    internal string Number(float value)
    {
        var text = value.ToString("0.##", CultureInfo.InvariantCulture);
        return Language == "en" ? text : text.Replace('.', ',');
    }

    private static Dictionary<string, T> Read<T>(string language)
    {
        using var stream = typeof(PanelText).Assembly.GetManifestResourceStream($"i18n/{language}.json");
        return stream is null ? [] : JsonSerializer.Deserialize<Dictionary<string, T>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
    }
}
