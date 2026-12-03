using System.Text.Json;
using Innovayse.Hostpanel.Domain.Settings;

namespace Innovayse.Hostpanel.Domain.Tests.Settings;

/// <summary>
/// Tests for <see cref="ContactChannelList"/>: which lists the contact channels setting accepts, the one spelling it
/// stores them in, and that nothing but https, mailto and tel ever becomes a link.
/// </summary>
public class ContactChannelListTests
{
    /// <summary>A valid list is accepted and written back compactly, in the entry order, with the texts trimmed.</summary>
    [Fact]
    public void TryNormalize_ValidList_IsStoredCompactAndTrimmed()
    {
        const string input = """
            [
              { "label": "  Chat with us ", "icon": "chat", "url": " https://chat.example.com/acme?text=Hello%20there ", "hint": "Replies within an hour" },
              { "label": "Call", "icon": "PHONE", "url": "tel:+15550100200" }
            ]
            """;

        var ok = ContactChannelList.TryNormalize(input, out var canonical, out var error);

        Assert.True(ok, error);
        Assert.Equal(
            "[{\"label\":\"Chat with us\",\"icon\":\"chat\",\"url\":\"https://chat.example.com/acme?text=Hello%20there\",\"hint\":\"Replies within an hour\"},"
            + "{\"label\":\"Call\",\"icon\":\"phone\",\"url\":\"tel:+15550100200\"}]",
            canonical);
    }

    /// <summary>The stored form of a list is itself valid and does not change when it is checked again.</summary>
    [Fact]
    public void TryNormalize_IsIdempotent()
    {
        Assert.True(ContactChannelList.TryNormalize(
            "[{\"label\":\"Почта\",\"icon\":\"mail\",\"url\":\"mailto:hi@example.com?subject=Hi\"}]", out var first, out _));

        Assert.True(ContactChannelList.TryNormalize(first, out var second, out _));
        Assert.Equal(first, second);
        Assert.Contains("Почта", first);
    }

    /// <summary>An empty list is a list: it stores as <c>[]</c>.</summary>
    [Fact]
    public void TryNormalize_EmptyArray_IsAccepted()
    {
        Assert.True(ContactChannelList.TryNormalize("[]", out var canonical, out _));
        Assert.Equal("[]", canonical);
    }

    /// <summary>The three schemes a link may use are accepted.</summary>
    /// <param name="url">An address of an allowed kind.</param>
    [Theory]
    [InlineData("https://example.com")]
    [InlineData("https://example.com/path?x=1&y=2#frag")]
    [InlineData("HTTPS://Example.com/")]
    [InlineData("mailto:support@example.com")]
    [InlineData("mailto:support@example.com?subject=Hello")]
    [InlineData("tel:+15550100200")]
    [InlineData("tel:555-010-0200")]
    public void TryNormalize_AllowedAddress_IsAccepted(string url)
    {
        Assert.True(ContactChannelList.TryNormalize(Single(url), out _, out var error), error);
    }

    /// <summary>Anything that is not https, mailto or tel is refused, including every script-bearing scheme.</summary>
    /// <param name="url">An address of a refused kind.</param>
    [Theory]
    [InlineData("http://example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("JaVaScRiPt:alert(1)")]
    [InlineData("data:text/html;base64,PHNjcmlwdD4=")]
    [InlineData("vbscript:msgbox(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://example.com/file")]
    [InlineData("//example.com")]
    [InlineData("/relative/path")]
    [InlineData("example.com")]
    [InlineData("https://")]
    [InlineData("https:///nohost")]
    [InlineData("https://good.example@evil.example/")]
    [InlineData("https://exa mple.com")]
    [InlineData("https://example.com/a b")]
    [InlineData("mailto:not-an-address")]
    [InlineData("mailto:")]
    [InlineData("tel:")]
    [InlineData("tel:abc")]
    [InlineData("tel:+1555;ext=1")]
    [InlineData("tel:+1 555")]
    [InlineData("https://evil.example\\@good.example/")]
    [InlineData("tel:javascript:alert(1)")]
    public void TryNormalize_DisallowedAddress_IsRefused(string url)
    {
        Assert.False(ContactChannelList.TryNormalize(Single(url), out var canonical, out var error));
        Assert.Equal(string.Empty, canonical);
        Assert.Contains("url", error);
    }

    /// <summary>An address with a control character (a newline smuggled into a header or a log) is refused.</summary>
    [Fact]
    public void TryNormalize_ControlCharacterInAnAddress_IsRefused()
    {
        Assert.False(ContactChannelList.TryNormalize(Single("https://example.com/a\nb"), out _, out _));
        Assert.False(ContactChannelList.TryNormalize(Single("https://example.com/a\u0000b"), out _, out _));
    }

    /// <summary>The icon must come from the closed set.</summary>
    /// <param name="icon">An icon name that is not offered.</param>
    [Theory]
    [InlineData("brand-logo")]
    [InlineData("logo")]
    [InlineData("")]
    [InlineData("../../etc")]
    [InlineData("<script>")]
    public void TryNormalize_UnknownIcon_IsRefused(string icon)
    {
        var json = $"[{{\"label\":\"X\",\"icon\":{JsonSerializer.Serialize(icon)},\"url\":\"https://example.com\"}}]";

        Assert.False(ContactChannelList.TryNormalize(json, out _, out var error));
        Assert.Contains("icon", error);
    }

    /// <summary>Every icon of the set is accepted.</summary>
    [Fact]
    public void TryNormalize_EveryIconOfTheSet_IsAccepted()
    {
        Assert.Equal(
            ["calendar", "chat", "globe", "mail", "map-pin", "message", "phone", "send"],
            ContactChannelList.Icons.Order(StringComparer.Ordinal).ToArray());
        foreach (var icon in ContactChannelList.Icons)
        {
            var json = $"[{{\"label\":\"X\",\"icon\":\"{icon}\",\"url\":\"https://example.com\"}}]";
            Assert.True(ContactChannelList.TryNormalize(json, out _, out var error), error);
        }
    }

    /// <summary>The limits on the texts and on the count hold exactly at their edge.</summary>
    [Fact]
    public void TryNormalize_Limits_AreInclusive()
    {
        var atLimit = Entry(
            new string('l', ContactChannelList.MaxLabelLength),
            "https://example.com/" + new string('p', ContactChannelList.MaxUrlLength - "https://example.com/".Length),
            new string('h', ContactChannelList.MaxHintLength));
        var list = "[" + string.Join(",", Enumerable.Repeat(atLimit, ContactChannelList.MaxEntries)) + "]";

        Assert.True(ContactChannelList.TryNormalize(list, out var canonical, out var error), error);
        Assert.True(canonical.Length < 12000, "the longest list must fit the long setting limit");
    }

    /// <summary>One character past a limit is refused, and the refusal names the entry and the text.</summary>
    [Fact]
    public void TryNormalize_PastALimit_IsRefused()
    {
        Assert.False(ContactChannelList.TryNormalize(
            "[" + Entry(new string('l', ContactChannelList.MaxLabelLength + 1), "https://example.com", "") + "]", out _, out var label));
        Assert.Contains("Entry 1", label);
        Assert.Contains("label", label);

        Assert.False(ContactChannelList.TryNormalize(
            "[" + Entry("X", "https://example.com/" + new string('p', ContactChannelList.MaxUrlLength), "") + "]", out _, out var url));
        Assert.Contains("url", url);

        Assert.False(ContactChannelList.TryNormalize(
            "[" + Entry("X", "https://example.com", new string('h', ContactChannelList.MaxHintLength + 1)) + "]", out _, out var hint));
        Assert.Contains("hint", hint);

        var tooMany = "[" + string.Join(",", Enumerable.Repeat(Entry("X", "https://example.com", ""), ContactChannelList.MaxEntries + 1)) + "]";
        Assert.False(ContactChannelList.TryNormalize(tooMany, out _, out var count));
        Assert.Contains("at most 10", count);
    }

    /// <summary>A label is required; a blank one is refused.</summary>
    /// <param name="label">An empty or blank label.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void TryNormalize_BlankLabel_IsRefused(string label)
    {
        Assert.False(ContactChannelList.TryNormalize("[" + Entry(label, "https://example.com", "") + "]", out _, out var error));
        Assert.Contains("label", error);
    }

    /// <summary>A value that is not a list of objects of known text properties is refused rather than partly kept.</summary>
    /// <param name="json">A malformed or wrongly shaped value.</param>
    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("\"text\"")]
    [InlineData("[1]")]
    [InlineData("[null]")]
    [InlineData("[[]]")]
    [InlineData("[{\"label\":\"X\",\"icon\":\"chat\"}]")]
    [InlineData("[{\"label\":\"X\",\"icon\":\"chat\",\"url\":\"https://example.com\",\"extra\":\"y\"}]")]
    [InlineData("[{\"label\":1,\"icon\":\"chat\",\"url\":\"https://example.com\"}]")]
    [InlineData("[{\"label\":\"X\",\"label\":\"Y\",\"icon\":\"chat\",\"url\":\"https://example.com\"}]")]
    [InlineData("[{\"label\":\"X\",\"icon\":\"chat\",\"url\":null}]")]
    public void TryNormalize_WrongShape_IsRefused(string json)
    {
        Assert.False(ContactChannelList.TryNormalize(json, out var canonical, out var error));
        Assert.Equal(string.Empty, canonical);
        Assert.NotEqual(string.Empty, error);
    }

    /// <summary>A list nested deeper than an entry needs is refused before it is walked.</summary>
    [Fact]
    public void TryNormalize_DeepNesting_IsRefused()
    {
        Assert.False(ContactChannelList.TryNormalize(new string('[', 100) + new string(']', 100), out _, out _));
    }

    /// <summary>Text that needs escaping in JSON survives the round trip unchanged.</summary>
    [Fact]
    public void TryNormalize_QuotesAndBackslashesInText_RoundTrip()
    {
        var json = "[{\"label\":\"Sales \\\"EU\\\" \\\\ team\",\"icon\":\"chat\",\"url\":\"https://example.com\"}]";

        Assert.True(ContactChannelList.TryNormalize(json, out var canonical, out var error), error);
        using var document = JsonDocument.Parse(canonical);
        Assert.Equal("Sales \"EU\" \\ team", document.RootElement[0].GetProperty("label").GetString());
    }

    /// <summary>Builds a one-entry list around an address.</summary>
    /// <param name="url">The address.</param>
    /// <returns>The JSON text of a list holding one chat entry.</returns>
    private static string Single(string url) => "[" + Entry("Label", url, "") + "]";

    /// <summary>Builds the JSON of one entry; an empty hint is left out.</summary>
    /// <param name="label">The label.</param>
    /// <param name="url">The address.</param>
    /// <param name="hint">The hint; empty leaves the property out.</param>
    /// <returns>The JSON text of the entry.</returns>
    private static string Entry(string label, string url, string hint) =>
        $"{{\"label\":{JsonSerializer.Serialize(label)},\"icon\":\"chat\",\"url\":{JsonSerializer.Serialize(url)}"
        + (hint.Length > 0 ? $",\"hint\":{JsonSerializer.Serialize(hint)}" : string.Empty) + "}";
}
