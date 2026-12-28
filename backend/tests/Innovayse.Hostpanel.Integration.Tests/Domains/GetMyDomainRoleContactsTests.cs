using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Shared.Constants;

namespace Innovayse.Hostpanel.Integration.Tests.Domains;

/// <summary>
/// Integration tests for the client-facing <c>GetMyDomainRoleContacts</c> use case:
/// <c>GET /api/me/domains/{id}/contacts</c>. The admin equivalent is <c>GetDomainRoleContacts</c>.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class GetMyDomainRoleContactsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Before the first save the owner reads three nulls, and a stranger reads nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetRoleContacts_BeforeTheFirstSave_AnswersNullsToTheOwnerOnlyAsync()
    {
        var (_, owner, domainId, stranger) = await DomainsTestSeeds.SeedOwnerWithDomainAsync(factory, "get-my-role-contacts");

        var owners = await owner.GetAsync($"/api/me/domains/{domainId}/contacts");
        var strangers = await stranger.GetAsync($"/api/me/domains/{domainId}/contacts");

        owners.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await owners.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("administrative").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("technical").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("financial").ValueKind.Should().Be(JsonValueKind.Null);
        strangers.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await DomainsTestSeeds.ReadErrorCodeAsync(strangers)).Should().Be(DomainsTestSeeds.DomainNotFoundCode);
    }

    /// <summary>An unauthenticated caller is refused with 401.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetRoleContacts_WithoutToken_Returns401Async()
    {
        var response = await factory.CreateClient().GetAsync($"/api/me/domains/{DomainsTestSeeds.UnknownId}/contacts");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>A non-positive id is refused by the validator with 400 <c>VALIDATION_ERROR</c>.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetRoleContacts_WithNonPositiveId_Returns400ValidationErrorAsync()
    {
        var (owner, _) = await DomainsTestSeeds.RegisterOwnerAsync(factory, "get-my-role-contacts-zero");

        var response = await owner.GetAsync("/api/me/domains/0/contacts");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await DomainsTestSeeds.ReadErrorCodeAsync(response)).Should().Be(SharedErrorCodes.ValidationError);
    }
}
