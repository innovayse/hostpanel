using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;
using Innovayse.Hostpanel.Application.Notifications.Rendering;
using Innovayse.Hostpanel.Application.Notifications.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Notifications;

/// <summary>
/// The seeded pending-refund emails exist in every language and print the refund's values with nothing left unfilled; the
/// claim link shows only when there is one, and the Russian and Armenian versions are really translated.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PendingGatewayRefundTemplatesSeederTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The claim link every rendering with a link uses.</summary>
    private const string ClaimUrl = "https://pay.example.com/claim/abc";

    /// <summary>Renders the stored template of a language: its subject followed by its body.</summary>
    /// <param name="slug">The template slug.</param>
    /// <param name="language">The language version.</param>
    /// <param name="withClaimUrl">Whether the refund carries a claim link.</param>
    /// <returns>The rendered mail.</returns>
    private async Task<string> RenderAsync(string slug, string language, bool withClaimUrl)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        await PendingGatewayRefundTemplatesSeeder.EnsureSeededAsync(context, CancellationToken.None);
        var renderer = new TemplateRenderer(new FakeEmailBrandingProvider());
        var template = await context.EmailTemplates.AsNoTracking()
            .FirstAsync(t => t.Slug == slug && t.Language == language, CancellationToken.None);
        var refund = new PendingRefundTemplateData(
            7, 4.25m, "USD", withClaimUrl, withClaimUrl ? ClaimUrl : string.Empty, "https://portal.example/client/invoices/7");
        EmailTemplateModel model = slug == PendingGatewayRefundTemplatesSeeder.CreatedSlug
            ? new PendingGatewayRefundCreatedTemplateModel(refund)
            : slug == PendingGatewayRefundTemplatesSeeder.CompletedSlug
                ? new PendingGatewayRefundCompletedTemplateModel(refund)
                : new PendingGatewayRefundFailedTemplateModel(refund);
        var subject = await renderer.RenderTextAsync(template.Subject, model, CancellationToken.None);
        var body = await renderer.RenderHtmlAsync(template.Body, model, CancellationToken.None);
        return $"{subject}\n{body}";
    }

    /// <summary>Every template prints the amount, the currency, the invoice and its link in every language, with nothing left unfilled.</summary>
    /// <param name="slug">The template under test.</param>
    /// <param name="language">The language under test.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("pending-gateway-refund-created", "en")]
    [InlineData("pending-gateway-refund-created", "ru")]
    [InlineData("pending-gateway-refund-created", "hy")]
    [InlineData("pending-gateway-refund-created", "de")]
    [InlineData("pending-gateway-refund-created", "es")]
    [InlineData("pending-gateway-refund-completed", "en")]
    [InlineData("pending-gateway-refund-completed", "ru")]
    [InlineData("pending-gateway-refund-completed", "hy")]
    [InlineData("pending-gateway-refund-completed", "de")]
    [InlineData("pending-gateway-refund-completed", "es")]
    [InlineData("pending-gateway-refund-failed", "en")]
    [InlineData("pending-gateway-refund-failed", "ru")]
    [InlineData("pending-gateway-refund-failed", "hy")]
    [InlineData("pending-gateway-refund-failed", "de")]
    [InlineData("pending-gateway-refund-failed", "es")]
    public async Task PrintsTheRefundAndTheInvoiceLink(string slug, string language)
    {
        var text = await RenderAsync(slug, language, withClaimUrl: true);

        text.Should().Contain("4.25").And.Contain("USD").And.Contain("7").And.Contain("https://portal.example/client/invoices/7");
        text.Should().NotContain("{{").And.NotContain("{%");
    }

    /// <summary>The created mail shows the claim link when there is one and leaves it out when there is none.</summary>
    /// <param name="language">The language under test.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    [InlineData("hy")]
    [InlineData("de")]
    [InlineData("es")]
    public async Task CreatedMail_ShowsTheClaimLinkOnlyWhenThereIsOne(string language)
    {
        (await RenderAsync(PendingGatewayRefundTemplatesSeeder.CreatedSlug, language, withClaimUrl: true)).Should().Contain(ClaimUrl);
        (await RenderAsync(PendingGatewayRefundTemplatesSeeder.CreatedSlug, language, withClaimUrl: false)).Should().NotContain("claim/abc");
    }

    /// <summary>The Russian and Armenian versions are written in their own scripts.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task TheTranslationsAreReallyTranslated()
    {
        (await RenderAsync(PendingGatewayRefundTemplatesSeeder.FailedSlug, "ru", withClaimUrl: false)).Should().MatchRegex("[Ѐ-ӿ]");
        (await RenderAsync(PendingGatewayRefundTemplatesSeeder.FailedSlug, "hy", withClaimUrl: false)).Should().MatchRegex("[԰-֏]");
    }
}
