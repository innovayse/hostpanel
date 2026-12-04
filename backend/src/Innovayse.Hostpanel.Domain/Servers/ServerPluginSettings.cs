using System.Text.Encodings.Web;
using System.Text.Json;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Servers;

/// <summary>
/// The values an operator saved for one server in the per-server fields the server's plugin declares, keyed by the
/// setting keys of the plugin's manifest. The domain never reads a key or a value: what a field means is the plugin's
/// business, and which keys are allowed is checked against the plugin's schema before a value reaches here. A blank value
/// is no value and is left out. The whole set is stored encrypted, because some values are secrets.
/// </summary>
public sealed class ServerPluginSettings : ValueObject
{
    /// <summary>
    /// The longest stored form (the JSON text), in characters. The column that holds it is sized from this figure, so a set
    /// of values that fits here always fits the column once it is encrypted.
    /// </summary>
    public const int MaxSerializedLength = 4000;

    /// <summary>The JSON writer's settings: text is kept readable instead of escaped, which keeps the stored form short.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The values by key, in key order so the same values always serialise to the same text.</summary>
    private readonly SortedDictionary<string, string> _values;

    /// <summary>Initializes a new instance of the <see cref="ServerPluginSettings"/> class.</summary>
    /// <param name="values">The values by key, already free of blank ones.</param>
    private ServerPluginSettings(SortedDictionary<string, string> values)
    {
        _values = values;
    }

    /// <summary>Gets the value set that holds nothing.</summary>
    public static ServerPluginSettings Empty { get; } = new(new SortedDictionary<string, string>(StringComparer.Ordinal));

    /// <summary>Gets the values by key.</summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    /// <summary>Gets a value indicating whether no value is held.</summary>
    public bool IsEmpty => _values.Count == 0;

    /// <summary>Reads the value set back from its stored form.</summary>
    /// <param name="json">The stored JSON text, or <see langword="null"/> for none.</param>
    /// <returns>The value set; empty when nothing is stored.</returns>
    public static ServerPluginSettings Parse(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return Empty;
        }

        return new ServerPluginSettings(
            new SortedDictionary<string, string>(
                JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOptions) ?? [],
                StringComparer.Ordinal));
    }

    /// <summary>
    /// Applies an operator's save: a filled value replaces the stored one, a blank value leaves the stored one as it is
    /// (the admin form never holds a stored secret, so an empty field must not wipe it), and a key in
    /// <paramref name="clears"/> removes the stored value. A key both set and cleared is set.
    /// </summary>
    /// <param name="changes">The values the form sent by key, or <see langword="null"/> for none.</param>
    /// <param name="clears">The keys whose stored value the operator removed, or <see langword="null"/> for none.</param>
    /// <returns>The new value set.</returns>
    /// <exception cref="DomainRuleException">Thrown when the stored form would be longer than <see cref="MaxSerializedLength"/>.</exception>
    public ServerPluginSettings Apply(IReadOnlyDictionary<string, string>? changes, IReadOnlyCollection<string>? clears)
    {
        return TryApply(changes, clears)
            ?? throw new DomainRuleException(
                ServerErrors.PluginSettingsTooLong,
                $"The plugin settings of a server take at most {MaxSerializedLength} characters once stored.");
    }

    /// <summary>
    /// Applies an operator's save as <see cref="Apply"/> does, but answers <see langword="null"/> instead of throwing when the
    /// stored form would be longer than <see cref="MaxSerializedLength"/>, so a caller can check a save before it applies it.
    /// </summary>
    /// <param name="changes">The values the form sent by key, or <see langword="null"/> for none.</param>
    /// <param name="clears">The keys whose stored value the operator removed, or <see langword="null"/> for none.</param>
    /// <returns>The new value set, or <see langword="null"/> when its stored form would be too long.</returns>
    public ServerPluginSettings? TryApply(IReadOnlyDictionary<string, string>? changes, IReadOnlyCollection<string>? clears)
    {
        var next = new SortedDictionary<string, string>(_values, StringComparer.Ordinal);
        foreach (var key in clears ?? [])
        {
            next.Remove(key);
        }

        foreach (var (key, value) in changes ?? new Dictionary<string, string>())
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                next[key] = value.Trim();
            }
        }

        var candidate = new ServerPluginSettings(next);
        return candidate.Serialize()?.Length > MaxSerializedLength ? null : candidate;
    }

    /// <summary>Keeps only the values whose key is still declared, so a key a plugin dropped is not carried forever.</summary>
    /// <param name="keys">The keys the plugin declares.</param>
    /// <returns>The value set without the other keys.</returns>
    public ServerPluginSettings Only(IReadOnlyCollection<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);

        var kept = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in _values)
        {
            if (keys.Contains(key))
            {
                kept[key] = value;
            }
        }

        return new ServerPluginSettings(kept);
    }

    /// <summary>Writes the value set in the form it is stored in.</summary>
    /// <returns>A JSON object of the values by key, or <see langword="null"/> when none is held.</returns>
    public string? Serialize()
    {
        return IsEmpty ? null : JsonSerializer.Serialize(_values, JsonOptions);
    }

    /// <summary>Prints the keys only: any value may be a secret.</summary>
    /// <returns>The masked form.</returns>
    public override string ToString()
    {
        return $"ServerPluginSettings {{ Keys = {string.Join(", ", _values.Keys)} }}";
    }

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        foreach (var (key, value) in _values)
        {
            yield return key;
            yield return value;
        }
    }
}
