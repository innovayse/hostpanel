using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Domain.Settings;

/// <summary>
/// The shape of the <c>portal.contact.channels</c> setting: the operator's list of ways to reach them
/// (a chat, a phone number, a booking page), drawn by the storefront as floating actions, contact
/// page tiles and footer links.
/// </summary>
/// <remarks>
/// <para>
/// The host knows no service by name. An entry is a label, an icon from the closed set in
/// <see cref="Icons"/>, an address and an optional hint, and the operator writes whatever address the
/// service gives them, with any prefilled text already inside it. The address is the only thing that
/// reaches a visitor as a link, so it is the one thing checked hard: <c>https</c>, <c>mailto</c> or
/// <c>tel</c>, never <c>javascript:</c>, <c>data:</c> or plain <c>http</c>.
/// </para>
/// <para>
/// The stored value is a compact JSON array. <see cref="TryNormalize"/> parses it strictly (an unknown
/// property, a duplicate property or a wrong type is refused rather than dropped), trims the texts and
/// writes it back in one canonical spelling, so what is stored is always something the storefront can
/// parse without defending against it. The admin panel and the storefront keep a hand-written copy of
/// these limits and of the icon set.
/// </para>
/// </remarks>
public static class ContactChannelList
{
    /// <summary>The most entries the list holds.</summary>
    public const int MaxEntries = 10;

    /// <summary>The longest label, the visible name of the channel.</summary>
    public const int MaxLabelLength = 60;

    /// <summary>The longest address.</summary>
    public const int MaxUrlLength = 500;

    /// <summary>The longest hint, the short line shown on hover and read out by assistive technology.</summary>
    public const int MaxHintLength = 200;

    /// <summary>The icon names an entry may use: generic symbols, never a brand mark.</summary>
    public static readonly IReadOnlySet<string> Icons = new HashSet<string>(StringComparer.Ordinal)
    {
        "chat", "phone", "mail", "message", "send", "globe", "map-pin", "calendar",
    };

    /// <summary>A <c>mailto:</c> address: one mailbox, then an optional query such as a subject.</summary>
    private static readonly Regex MailtoAddress =
        new("^mailto:[^\\s@/?#]+@[^\\s@/?#]+\\.[^\\s@/?#]+(\\?\\S*)?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>A <c>tel:</c> address: an optional plus, then digits with the usual separators.</summary>
    private static readonly Regex TelAddress =
        new("^tel:\\+?[0-9][0-9().\\-]{2,29}$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>The one sentence of every refusal that is about the list as a whole; per-entry refusals name the entry.</summary>
    private const string Expected =
        "a JSON array of at most 10 entries, each {\"label\", \"icon\", \"url\"} with an optional \"hint\"";

    /// <summary>How the canonical form is written: compact, with non-ASCII text kept readable.</summary>
    /// <remarks>
    /// The relaxed escaping only matters for the size of the stored text. The value is data that is parsed
    /// and then rendered as text and as a link target; it is never placed into markup as it is.
    /// </remarks>
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Checks a stored or submitted list and produces the canonical text to store.</summary>
    /// <param name="value">The trimmed, non-empty text of the setting.</param>
    /// <param name="canonical">The canonical JSON text when the list is valid; empty otherwise.</param>
    /// <param name="error">A complete sentence saying what is wrong when the list is invalid; empty otherwise.</param>
    /// <returns><c>true</c> when the list is valid.</returns>
    public static bool TryNormalize(string value, out string canonical, out string error)
    {
        ArgumentNullException.ThrowIfNull(value);
        canonical = string.Empty;

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(value, new JsonDocumentOptions { MaxDepth = 4 });
        }
        catch (JsonException)
        {
            error = $"The value is not valid JSON. Expected {Expected}.";
            return false;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                error = $"The value is not a list. Expected {Expected}.";
                return false;
            }

            var count = document.RootElement.GetArrayLength();
            if (count > MaxEntries)
            {
                error = $"The list has {count} entries; at most {MaxEntries} are allowed.";
                return false;
            }

            var entries = new List<Entry>(count);
            var position = 0;
            foreach (var element in document.RootElement.EnumerateArray())
            {
                position++;
                if (!TryReadEntry(element, position, out var entry, out error))
                {
                    return false;
                }

                entries.Add(entry);
            }

            canonical = Write(entries);
            error = string.Empty;
            return true;
        }
    }

    /// <summary>Reads and checks one entry.</summary>
    /// <param name="element">The entry's JSON.</param>
    /// <param name="position">The entry's 1-based position, named in a refusal.</param>
    /// <param name="entry">The checked entry.</param>
    /// <param name="error">What is wrong, as a complete sentence; empty when the entry is valid.</param>
    /// <returns><c>true</c> when the entry is valid.</returns>
    private static bool TryReadEntry(JsonElement element, int position, out Entry entry, out string error)
    {
        entry = default;
        if (element.ValueKind != JsonValueKind.Object)
        {
            error = $"Entry {position} is not an object. Expected {Expected}.";
            return false;
        }

        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (property.Name is not ("label" or "icon" or "url" or "hint"))
            {
                error = $"Entry {position} has an unknown property '{property.Name}'. Expected {Expected}.";
                return false;
            }

            if (property.Value.ValueKind != JsonValueKind.String)
            {
                error = $"Entry {position}: '{property.Name}' must be text.";
                return false;
            }

            if (!fields.TryAdd(property.Name, (property.Value.GetString() ?? string.Empty).Trim()))
            {
                error = $"Entry {position} repeats the property '{property.Name}'.";
                return false;
            }
        }

        var label = fields.GetValueOrDefault("label", string.Empty);
        var icon = fields.GetValueOrDefault("icon", string.Empty).ToLowerInvariant();
        var url = fields.GetValueOrDefault("url", string.Empty);
        var hint = fields.GetValueOrDefault("hint", string.Empty);

        if (!TextIsAllowed(label, MaxLabelLength, required: true, out error, position, "label")
            || !TextIsAllowed(hint, MaxHintLength, required: false, out error, position, "hint"))
        {
            return false;
        }

        if (!Icons.Contains(icon))
        {
            error = $"Entry {position}: the icon must be one of {string.Join(", ", Icons.Order(StringComparer.Ordinal))}.";
            return false;
        }

        if (!TextIsAllowed(url, MaxUrlLength, required: true, out error, position, "url"))
        {
            return false;
        }

        if (!IsAllowedAddress(url))
        {
            error = $"Entry {position}: the url must be an https:// address, a mailto: address or a tel: number.";
            return false;
        }

        entry = new Entry(label, icon, url, hint);
        error = string.Empty;
        return true;
    }

    /// <summary>Checks the length and the characters of one text of an entry.</summary>
    /// <param name="text">The trimmed text.</param>
    /// <param name="maxLength">The longest the text may be.</param>
    /// <param name="required">Whether an empty text is refused.</param>
    /// <param name="error">What is wrong, as a complete sentence; empty when the text is fine.</param>
    /// <param name="position">The entry's 1-based position.</param>
    /// <param name="name">The property's name.</param>
    /// <returns><c>true</c> when the text is fine.</returns>
    private static bool TextIsAllowed(string text, int maxLength, bool required, out string error, int position, string name)
    {
        error = string.Empty;
        if (text.Length == 0 && required)
        {
            error = $"Entry {position}: the {name} is required.";
            return false;
        }

        if (text.Length > maxLength)
        {
            error = $"Entry {position}: the {name} accepts at most {maxLength} characters.";
            return false;
        }

        if (text.Any(char.IsControl))
        {
            error = $"Entry {position}: the {name} must not contain control characters.";
            return false;
        }

        return true;
    }

    /// <summary>Whether an address is one the storefront may render as a link: https, mailto or tel.</summary>
    /// <param name="url">The trimmed address, already free of control characters.</param>
    /// <returns><c>true</c> for an acceptable address.</returns>
    private static bool IsAllowedAddress(string url)
    {
        if (url.Any(char.IsWhiteSpace))
        {
            return false;
        }

        if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            // The part between "https://" and the first / ? or # is where the host lives. It must exist and must carry
            // no credentials or backslash: "https://good.example@evil.example" reads as the first host and goes to the
            // second, and browsers treat a backslash as a slash.
            var rest = url["https://".Length..];
            var end = rest.IndexOfAny(['/', '?', '#']);
            var authority = end < 0 ? rest : rest[..end];
            return authority.Length > 0
                && !authority.Contains('@')
                && !authority.Contains('\\')
                && Uri.TryCreate(url, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps
                && uri.Host.Length > 0;
        }

        return MailtoAddress.IsMatch(url) || TelAddress.IsMatch(url);
    }

    /// <summary>Writes the entries as the canonical compact JSON array.</summary>
    /// <param name="entries">The checked entries, in order.</param>
    /// <returns>The JSON text.</returns>
    private static string Write(List<Entry> entries)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartArray();
            foreach (var entry in entries)
            {
                writer.WriteStartObject();
                writer.WriteString("label", entry.Label);
                writer.WriteString("icon", entry.Icon);
                writer.WriteString("url", entry.Url);
                if (entry.Hint.Length > 0)
                {
                    writer.WriteString("hint", entry.Hint);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>One checked entry.</summary>
    /// <param name="Label">The visible name.</param>
    /// <param name="Icon">The icon name from <see cref="Icons"/>.</param>
    /// <param name="Url">The address.</param>
    /// <param name="Hint">The optional hint; empty when none.</param>
    private readonly record struct Entry(string Label, string Icon, string Url, string Hint);
}
