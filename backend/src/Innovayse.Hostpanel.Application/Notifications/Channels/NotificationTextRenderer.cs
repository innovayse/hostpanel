using System.Globalization;
using System.Resources;
using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Resources;

namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>
/// Writes the short text of a notification in a given language from <see cref="NotificationTexts"/>: the text of the
/// kind with the event's values put in. The result is plain text that keeps the SDK's rules (no control character but a
/// line feed, at most <see cref="NotificationMessage.MaxTextLength"/> characters), whatever a visitor typed.
/// </summary>
public static class NotificationTextRenderer
{
    /// <summary>The resources, read per call in the language asked for.</summary>
    private static readonly ResourceManager Texts = new(typeof(NotificationTexts));

    /// <summary>Renders the text of a kind.</summary>
    /// <param name="kind">The kind, the resource name.</param>
    /// <param name="locale">The language; one of <see cref="NotificationChannelCatalogue.Locales"/>.</param>
    /// <param name="values">The values the text puts in, in order.</param>
    /// <returns>The plain text.</returns>
    /// <exception cref="InvalidOperationException">The kind has no text.</exception>
    public static string Render(string kind, string locale, params string[] values)
    {
        ArgumentNullException.ThrowIfNull(kind);
        ArgumentNullException.ThrowIfNull(values);

        var culture = CultureInfo.GetCultureInfo(locale);
        var format = Texts.GetString(kind, culture)
            ?? throw new InvalidOperationException($"The notification kind '{kind}' has no text.");
        var text = string.Format(culture, format, values.Select(Clean).ToArray<object>());
        return Fit(text);
    }

    /// <summary>Makes a value safe for plain text: line breaks become line feeds, other control characters spaces.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The cleaned value.</returns>
    private static string Clean(string value)
    {
        var normalised = value.ReplaceLineEndings("\n");
        return string.Create(normalised.Length, normalised, static (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                var c = source[i];
                span[i] = char.IsControl(c) && c != '\n' ? ' ' : c;
            }
        });
    }

    /// <summary>Cuts a text to the SDK's limit, ending with an ellipsis when cut.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, at most <see cref="NotificationMessage.MaxTextLength"/> characters.</returns>
    private static string Fit(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length <= NotificationMessage.MaxTextLength
            ? trimmed
            : string.Concat(trimmed.AsSpan(0, NotificationMessage.MaxTextLength - 1), "…");
    }
}
