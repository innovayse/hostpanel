using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Shared.Constants;

namespace Innovayse.Hostpanel.Integration.Tests.Domains;

/// <summary>Integration tests for the staff <c>GetDomainRoleContacts</c> use case: <c>GET /api/domains/{id}/contacts</c>.</summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class GetDomainRoleContactsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Staff read nulls before the client saves the contacts, and the saved people afterwards.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetRoleContacts_ShowsStaffWhatTheClientSavedAsync()
    {
        var (admin, owner, domainId, _) = await DomainsTestSeeds.SeedOwnerWithDomainAsync(factory, "staff-role-contacts");
        var before = await admin.GetFromJsonAsync<JsonElement>($"/api/domains/{domainId}/contacts");

        var saved = await owner.PutAsJsonAsync($"/api/me/domains/{domainId}/contacts", new
        {
            administrative = ContactPersonTestBodies.Person("Ada"),
            technical = ContactPersonTestBodies.Person("Grace"),
            financial = ContactPersonTestBodies.Person("Alan"),
        });
        saved.StatusCode.Should().Be(HttpStatusCode.NoContent, await saved.Content.ReadAsStringAsync());
        var after = await admin.GetFromJsonAsync<JsonElement>($"/api/domains/{domainId}/contacts");

        before.GetProperty("administrative").ValueKind.Should().Be(JsonValueKind.Null);
        before.GetProperty("technical").ValueKind.Should().Be(JsonValueKind.Null);
        before.GetProperty("financial").ValueKind.Should().Be(JsonValueKind.Null);
        after.GetProperty("administrative").GetProperty("firstName").GetString().Should().Be("Ada");
        after.GetProperty("technical").GetProperty("firstName").GetString().Should().Be("Grace");
        after.GetProperty("financial").GetProperty("firstName").GetString().Should().Be("Alan");
    }

    /// <summary>An id that names no domain answers 404 with <c>DOMAIN_NOT_FOUND</c>.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetRoleContacts_ForAnUnknownDomain_Returns404Async()
    {
        var admin = await DomainsTestSeeds.AdminClientAsync(factory);

        var response = await admin.GetAsync($"/api/domains/{DomainsTestSeeds.UnknownId}/contacts");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await DomainsTestSeeds.ReadErrorCodeAsync(response)).Should().Be(DomainsTestSeeds.DomainNotFoundCode);
    }

    /// <summary>A non-positive id is refused by the validator with 400 <c>VALIDATION_ERROR</c>.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetRoleContacts_WithNonPositiveId_Returns400ValidationErrorAsync()
    {
        var admin = await DomainsTestSeeds.AdminClientAsync(factory);

        var response = await admin.GetAsync("/api/domains/0/contacts");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await DomainsTestSeeds.ReadErrorCodeAsync(response)).Should().Be(SharedErrorCodes.ValidationError);
    }

    /// <summary>An unauthenticated caller is refused with 401.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetRoleContacts_WithoutToken_Returns401Async()
    {
        var response = await factory.CreateClient().GetAsync($"/api/domains/{DomainsTestSeeds.UnknownId}/contacts");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>A client, even the domain's owner, is refused the staff route with 403.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task GetRoleContacts_AsAClient_Returns403Async()
    {
        var (_, owner, domainId, _) = await DomainsTestSeeds.SeedOwnerWithDomainAsync(factory, "staff-role-contacts-client");

        var response = await owner.GetAsync($"/api/domains/{domainId}/contacts");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
