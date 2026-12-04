using System.Text.Encodings.Web;
using System.Text.Json;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Products;

/// <summary>
/// The choices an operator stores on a product for the panel that provisions it, keyed by the names the panel's plugin
/// documents (for example a template, an image or resource limits). The host never reads a key or a value: they are handed to
/// the plugin unchanged with every create, so a product maps onto the panel without a global plugin setting. Not secrets,
/// stored in clear and shown to staff. A blank value is no value and is left out.
/// </summary>
public sealed class ProductPanelOptions : ValueObject
{
    /// <summary>The most options a product holds.</summary>
    public const int MaxCount = 50;

    /// <summary>The longest key, in characters.</summary>
    public const int MaxKeyLength = 64;

    /// <summary>The longest value, in characters.</summary>
    public const int MaxValueLength = 500;

    /// <summary>The longest stored form (the JSON text), in characters; the column is sized from it.</summary>
    public const int MaxSerializedLength = 8000;

    /// <summary>The JSON writer's settings: text is kept readable instead of escaped.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The options by key, in key order so the same options always serialise to the same text.</summary>
    private readonly SortedDictionary<string, string> _values;

    /// <summary>Initializes a new instance of the <see cref="ProductPanelOptions"/> class.</summary>
    /// <param name="values">The checked options by key.</param>
    private ProductPanelOptions(SortedDictionary<string, string> values)
    {
        _values = values;
    }

    /// <summary>Gets the option set that holds nothing.</summary>
    public static ProductPanelOptions Empty { get; } = new(new SortedDictionary<string, string>(StringComparer.Ordinal));

    /// <summary>Gets the options by key.</summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    /// <summary>Gets a value indicating whether no option is held.</summary>
    public bool IsEmpty => _values.Count == 0;

    /// <summary>
    /// Builds the option set an operator saved. A key is 1 to <see cref="MaxKeyLength"/> ASCII letters, digits, dots, dashes,
    /// colons or underscores starting with a letter or digit; a value has no control character and at most
    /// <see cref="MaxValueLength"/> characters; blank values are dropped.
    /// </summary>
    /// <param name="values">The options by key, or <see langword="null"/> for none.</param>
    /// <returns>The option set.</returns>
    /// <exception cref="DomainRuleException">Thrown with <see cref="ProductsErrors.ProductPanelOptionsInvalid"/> for a key or value outside the rules, or too many.</exception>
    public static ProductPanelOptions From(IReadOnlyDictionary<string, string>? values)
    {
        var kept = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in values ?? new Dictionary<string, string>())
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            var trimmed = value.Trim();
            if (!IsKey(key) || trimmed.Length > MaxValueLength || trimmed.Any(char.IsControl))
            {
                throw Invalid();
            }

            kept[key] = trimmed;
        }

        var options = new ProductPanelOptions(kept);
        if (kept.Count > MaxCount || options.Serialize()?.Length > MaxSerializedLength)
        {
            throw Invalid();
        }

        return options;
    }

    /// <summary>Reads the option set back from its stored form.</summary>
    /// <param name="json">The stored JSON text, or <see langword="null"/> for none.</param>
    /// <returns>The option set; empty when nothing is stored.</returns>
    public static ProductPanelOptions Parse(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return Empty;
        }

        return new ProductPanelOptions(new SortedDictionary<string, string>(
            JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOptions) ?? [], StringComparer.Ordinal));
    }

    /// <summary>Writes the option set in the form it is stored in.</summary>
    /// <returns>A JSON object of the options by key, or <see langword="null"/> when none is held.</returns>
    public string? Serialize()
    {
        return IsEmpty ? null : JsonSerializer.Serialize(_values, JsonOptions);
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

    /// <summary>Whether a text is a well formed option key.</summary>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    private static bool IsKey(string? key)
    {
        return !string.IsNullOrEmpty(key)
            && key.Length <= MaxKeyLength
            && char.IsAsciiLetterOrDigit(key[0])
            && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or ':' or '-');
    }

    /// <summary>Builds the refusal for options outside the rules.</summary>
    /// <returns>The exception.</returns>
    private static DomainRuleException Invalid()
    {
        return new DomainRuleException(
            ProductsErrors.ProductPanelOptionsInvalid,
            $"Panel options take at most {MaxCount} keys of 1 to {MaxKeyLength} letters, digits, '.', '_', ':' or '-', and values of at most {MaxValueLength} characters with no control character.");
    }
}
