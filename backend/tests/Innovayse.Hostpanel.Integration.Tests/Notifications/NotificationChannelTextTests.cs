using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Notifications.Channels;

namespace Innovayse.Hostpanel.Integration.Tests.Notifications;

/// <summary>
/// The texts and ids the notification channel outbox writes: every staff kind has a text in every language, a visitor's
/// control characters never reach a channel, and the message id is stable and fits the SDK's rules.
/// </summary>
public sealed class NotificationChannelTextTests
{
    /// <summary>Every staff kind and the test kind render in every language, as SDK-valid text.</summary>
    [Fact]
    public void Render_EveryKindAndLocale_IsValidText()
    {
        foreach (var locale in NotificationChannelCatalogue.Locales)
        {
            foreach (var kind in NotificationChannelCatalogue.StaffKinds.Append(NotificationEventKinds.ChannelTest))
            {
                var text = NotificationTextRenderer.Render(kind, locale, "42", "Subject", "Body");

                NotificationMessage.IsValidText(text).Should().BeTrue($"{kind} in {locale}");
                text.Should().NotBe(kind, $"{kind} in {locale} must have a sentence, not its key");
            }
        }
    }

    /// <summary>A language other than English gets its own sentence.</summary>
    [Fact]
    public void Render_Armenian_IsNotEnglish()
    {
        NotificationTextRenderer.Render(NotificationEventKinds.InvoicePaid, "hy", "42")
            .Should().NotBe(NotificationTextRenderer.Render(NotificationEventKinds.InvoicePaid, "en", "42"));
    }

    /// <summary>Carriage returns and other control characters a visitor typed are cleaned out; line feeds stay.</summary>
    [Fact]
    public void Render_ContactMessage_CleansControlCharacters()
    {
        var text = NotificationTextRenderer.Render(
            NotificationEventKinds.ContactMessage, "en", "Jane\u0007", "jane@example.com", "line one\r\nline two\u0000");

        text.Should().NotContain("\r").And.NotContain("\u0007").And.NotContain("\u0000");
        text.Should().Contain("line one\nline two");
        NotificationMessage.IsValidText(text).Should().BeTrue();
    }

    /// <summary>A very long message is cut to the SDK limit.</summary>
    [Fact]
    public void Render_LongMessage_IsCutToLimit()
    {
        var text = NotificationTextRenderer.Render(
            NotificationEventKinds.ContactMessage, "en", "Jane", "jane@example.com", new string('x', 5000));

        text.Length.Should().Be(NotificationMessage.MaxTextLength);
    }

    /// <summary>The message id is the same for the same event, differs between events and is a valid SDK event id.</summary>
    [Fact]
    public void EventIdFor_IsStableDistinctAndValid()
    {
        var first = NotificationOutbox.EventIdFor(NotificationEventKinds.InvoicePaid, "42");
        var again = NotificationOutbox.EventIdFor(NotificationEventKinds.InvoicePaid, "42");
        var other = NotificationOutbox.EventIdFor(NotificationEventKinds.InvoicePaid, "43");

        first.Should().Be(again);
        first.Should().NotBe(other);
        first.Should().StartWith("invoice.paid:");
        NotificationMessage.IsValidEventId(first).Should().BeTrue();
    }

    /// <summary>Every staff kind is a kind of the SDK catalogue, and every language is a valid SDK locale.</summary>
    [Fact]
    public void Catalogue_MatchesSdk()
    {
        NotificationChannelCatalogue.StaffKinds.Should().OnlyContain(kind => NotificationEventKinds.All.Contains(kind));
        NotificationChannelCatalogue.Locales.Should().OnlyContain(locale => NotificationMessage.IsValidLocale(locale));
    }

    /// <summary>Every client kind has a client sentence in every language, distinct from the staff one.</summary>
    [Fact]
    public void Render_EveryClientKindAndLocale_IsValidText()
    {
        foreach (var locale in NotificationChannelCatalogue.Locales)
        {
            foreach (var kind in NotificationChannelCatalogue.ClientKinds)
            {
                var key = NotificationChannelCatalogue.ClientTextKey(kind);
                var text = NotificationTextRenderer.Render(key, locale, "42");

                NotificationMessage.IsValidText(text).Should().BeTrue($"{key} in {locale}");
                text.Should().NotBe(key);
            }
        }

        NotificationChannelCatalogue.ClientKinds.Should().OnlyContain(kind => NotificationEventKinds.All.Contains(kind));
    }

    /// <summary>The client message of an event never shares the staff message's id, and differs per client.</summary>
    [Fact]
    public void ClientEventIdFor_IsDistinctFromStaffAndPerClient()
    {
        var staff = NotificationOutbox.EventIdFor(NotificationEventKinds.InvoicePaid, "42");
        var client = NotificationOutbox.ClientEventIdFor(NotificationEventKinds.InvoicePaid, 7, "42");
        var otherClient = NotificationOutbox.ClientEventIdFor(NotificationEventKinds.InvoicePaid, 8, "42");

        client.Should().NotBe(staff).And.NotBe(otherClient);
        client.Should().Be(NotificationOutbox.ClientEventIdFor(NotificationEventKinds.InvoicePaid, 7, "42"));
        NotificationMessage.IsValidEventId(client).Should().BeTrue();
    }
}
