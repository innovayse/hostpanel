using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Domain.Domains.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Shared.Constants;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Domains;

/// <summary>
/// Integration tests for the client-facing <c>SaveMyDomainRoleContacts</c> use case:
/// <c>PUT /api/me/domains/{id}/contacts</c>.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class SaveMyDomainRoleContactsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The owner saves all three contacts and reads them back, the phone numbers in E.164 form.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SaveRoleContacts_StoresThePhoneInE164AndReadsBackAsync()
    {
        var (_, owner, domainId, _) = await DomainsTestSeeds.SeedOwnerWithDomainAsync(factory, "save-role-contacts");

        var response = await owner.PutAsJsonAsync(Route(domainId), Body("Ada", "Grace", "Alan", "+374 10 123456"));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var saved = await owner.GetFromJsonAsync<JsonElement>(Route(domainId));
        ContactPersonTestBodies.Read(saved.GetProperty("administrative"))
            .Should().Be(("Ada", "Tester", "+37410123456", "ada@example.com"));
        ContactPersonTestBodies.Read(saved.GetProperty("technical"))
            .Should().Be(("Grace", "Tester", "+37410123456", "grace@example.com"));
        ContactPersonTestBodies.Read(saved.GetProperty("financial"))
            .Should().Be(("Alan", "Tester", "+37410123456", "alan@example.com"));
    }

    /// <summary>
    /// What each contact agreed to is kept per contact and answered with the date; a body that says nothing agrees to nothing, and
    /// so withdraws an earlier consent.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SaveRoleContacts_KeepsWhatEachContactAgreedToAsync()
    {
        var (_, owner, domainId, _) = await DomainsTestSeeds.SeedOwnerWithDomainAsync(factory, "consent-role-contacts");
        var silent = ContactPersonTestBodies.Person("Alan");

        (await owner.PutAsJsonAsync(Route(domainId), new
        {
            administrative = new
            {
                firstName = "Ada", lastName = "Tester", phone = "+37410123456", email = "ada@example.com", shareWithRegistry = true,
            },
            technical = new
            {
                firstName = "Grace", lastName = "Tester", phone = "+37410123456", email = "grace@example.com", publishInWhois = true,
            },
            financial = silent,
        })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var agreed = await owner.GetFromJsonAsync<JsonElement>(Route(domainId));
        (await owner.PutAsJsonAsync(Route(domainId), Body("Ada", "Grace", "Alan"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var withdrawn = await owner.GetFromJsonAsync<JsonElement>(Route(domainId));

        Consent(agreed, "administrative").Should().Be((true, true, false));
        Consent(agreed, "technical").Should().Be((false, false, true));
        Consent(agreed, "financial").Should().Be((false, false, false));
        Consent(withdrawn, "administrative").Should().Be((false, false, false));
        Consent(withdrawn, "technical").Should().Be((false, false, false));
    }

    /// <summary>A second save replaces the holders, keeping one row per role.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SaveRoleContacts_ASecondSaveReplacesTheHoldersAsync()
    {
        var (_, owner, domainId, _) = await DomainsTestSeeds.SeedOwnerWithDomainAsync(factory, "resave-role-contacts");
        (await owner.PutAsJsonAsync(Route(domainId), Body("Ada", "Grace", "Alan"))).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var response = await owner.PutAsJsonAsync(Route(domainId), Body("Edsger", "Barbara", "Donald"));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.DomainRoleContacts.AsNoTracking().Where(c => c.DomainId == domainId).ToListAsync();
        rows.Select(c => (c.Role, c.FirstName)).Should().BeEquivalentTo(
        [
            (DomainContactRole.Administrative, "Edsger"),
            (DomainContactRole.Technical, "Barbara"),
            (DomainContactRole.Financial, "Donald"),
        ]);
    }

    /// <summary>The save leaves one activity log line that names the domain and no person.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SaveRoleContacts_RecordsAnActivityLogLineWithoutPersonalDataAsync()
    {
        var (_, owner, domainId, _) = await DomainsTestSeeds.SeedOwnerWithDomainAsync(factory, "log-role-contacts");

        (await owner.PutAsJsonAsync(Route(domainId), Body("Ada", "Grace", "Alan"))).StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var domain = await db.Domains.AsNoTracking().SingleAsync(d => d.Id == domainId);
        var lines = await db.ActivityLogs.AsNoTracking()
            .Where(l => l.ClientId == domain.ClientId && l.Description.StartsWith("Saved Domain Contacts"))
            .Select(l => l.Description)
            .ToListAsync();
        lines.Should().ContainSingle().Which.Should().Be($"Saved Domain Contacts - Domain ID: {domainId}, Domain: {domain.Name}");
    }

    /// <summary>A stranger gets 404 on the read and on the save, and nothing is written.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SaveRoleContacts_RefusesAStrangerAndWritesNothingAsync()
    {
        var (_, _, domainId, stranger) = await DomainsTestSeeds.SeedOwnerWithDomainAsync(factory, "stranger-role-contacts");

        var save = await stranger.PutAsJsonAsync(Route(domainId), Body("Ada", "Grace", "Alan"));
        var read = await stranger.GetAsync(Route(domainId));

        save.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await DomainsTestSeeds.ReadErrorCodeAsync(save)).Should().Be(DomainsTestSeeds.DomainNotFoundCode);
        read.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await DomainsTestSeeds.ReadErrorCodeAsync(read)).Should().Be(DomainsTestSeeds.DomainNotFoundCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.DomainRoleContacts.AnyAsync(c => c.DomainId == domainId)).Should().BeFalse();
    }

    /// <summary>An unauthenticated caller is refused with 401.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SaveRoleContacts_WithoutToken_Returns401Async()
    {
        var response = await factory.CreateClient()
            .PutAsJsonAsync(Route(DomainsTestSeeds.UnknownId), Body("Ada", "Grace", "Alan"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>A non-positive id is refused by the validator with 400 <c>VALIDATION_ERROR</c>.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SaveRoleContacts_WithNonPositiveId_Returns400ValidationErrorAsync()
    {
        var (owner, _) = await DomainsTestSeeds.RegisterOwnerAsync(factory, "role-contacts-zero-id");

        var response = await owner.PutAsJsonAsync(Route(0), Body("Ada", "Grace", "Alan"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await DomainsTestSeeds.ReadErrorCodeAsync(response)).Should().Be(SharedErrorCodes.ValidationError);
    }

    /// <summary>A body without one of the contacts, or with a contact missing a detail, is refused naming the field.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SaveRoleContacts_WithAMissingContactOrDetail_NamesTheFieldAsync()
    {
        var (_, owner, domainId, _) = await DomainsTestSeeds.SeedOwnerWithDomainAsync(factory, "invalid-role-contacts");
        var person = ContactPersonTestBodies.Person("Ada");

        var noContact = await owner.PutAsJsonAsync(Route(domainId), new { administrative = person, technical = person });
        var noDetail = await owner.PutAsJsonAsync(Route(domainId), new
        {
            administrative = person,
            technical = new { firstName = "Grace", phone = "+37410123456", email = "grace@example.com" },
            financial = person,
        });

        noContact.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ContactPersonTestBodies.ErrorFieldsAsync(noContact)).Should().Contain("financial");
        noDetail.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ContactPersonTestBodies.ErrorFieldsAsync(noDetail)).Should().Contain("technical.lastname");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.DomainRoleContacts.AnyAsync(c => c.DomainId == domainId)).Should().BeFalse();
    }

    /// <summary>
    /// Two saves that loaded the same contact cannot both win: the later one fails as a concurrency conflict and the first
    /// one's holder stays.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SaveRoleContacts_ASaveOverAStaleContactIsAConflictAsync()
    {
        var (_, owner, domainId, _) = await DomainsTestSeeds.SeedOwnerWithDomainAsync(factory, "race-role-contacts");
        (await owner.PutAsJsonAsync(Route(domainId), Body("Ada", "Grace", "Alan"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var firstScope = factory.Services.CreateScope();
        using var secondScope = factory.Services.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var second = secondScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var firstDomain = await first.Domains.Include(d => d.RoleContacts).SingleAsync(d => d.Id == domainId);
        var secondDomain = await second.Domains.Include(d => d.RoleContacts).SingleAsync(d => d.Id == domainId);
        firstDomain.SetRoleContact(
            DomainContactRole.Administrative, new ContactPerson("Edsger", "Tester", "+37410123456", "edsger@example.com"));
        secondDomain.SetRoleContact(
            DomainContactRole.Administrative, new ContactPerson("Barbara", "Tester", "+37410123456", "barbara@example.com"));
        await first.SaveChangesAsync();

        var save = () => second.SaveChangesAsync();

        await save.Should().ThrowAsync<ConcurrencyConflictException>();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.DomainRoleContacts.AsNoTracking()
            .SingleAsync(c => c.DomainId == domainId && c.Role == DomainContactRole.Administrative);
        stored.FirstName.Should().Be("Edsger");
    }

    /// <summary>A user of the account who may only view its domains cannot save contacts, and nothing is written.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SaveRoleContacts_ByAUserWithoutManageDomainSettings_Returns403Async()
    {
        var admin = await DomainsTestSeeds.AdminClientAsync(factory);
        var (_, ownerClientId) = await DomainsTestSeeds.RegisterOwnerAsync(factory, "denied-role-contacts-owner");
        var domainId = await DomainsTestSeeds.RegisterDomainAsync(admin, ownerClientId);
        var user = await ClientsTestSeeds.LinkedToAsync(
            factory, "denied-role-contacts", ownerClientId, ClientPermission.ViewDomains);

        var response = await user.PutAsJsonAsync(Route(domainId), Body("Ada", "Grace", "Alan"));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await ClientsTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.CLIENT_PERMISSION_DENIED);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.DomainRoleContacts.AnyAsync(c => c.DomainId == domainId)).Should().BeFalse();
    }

    /// <summary>Reads what a contact agreed to out of an answer.</summary>
    /// <param name="contacts">The three contacts.</param>
    /// <param name="role">The property of the role.</param>
    /// <returns>Whether the details may be shared, whether that is dated, and whether they may be published.</returns>
    private static (bool Shared, bool Dated, bool Published) Consent(JsonElement contacts, string role)
    {
        var contact = contacts.GetProperty(role);
        return (
            contact.GetProperty("shareWithRegistry").GetBoolean(),
            contact.GetProperty("shareConsentAt").ValueKind != JsonValueKind.Null,
            contact.GetProperty("publishInWhois").GetBoolean());
    }

    /// <summary>The route of a domain's contacts.</summary>
    /// <param name="domainId">The domain.</param>
    /// <returns>The address.</returns>
    private static string Route(int domainId) => $"/api/me/domains/{domainId}/contacts";

    /// <summary>A complete request body.</summary>
    /// <param name="administrative">First name of the administrative contact.</param>
    /// <param name="technical">First name of the technical contact.</param>
    /// <param name="financial">First name of the financial contact.</param>
    /// <param name="phone">The phone number all three are sent with.</param>
    /// <returns>The body.</returns>
    private static object Body(string administrative, string technical, string financial, string phone = "+37410123456") => new
    {
        administrative = ContactPersonTestBodies.Person(administrative, phone),
        technical = ContactPersonTestBodies.Person(technical, phone),
        financial = ContactPersonTestBodies.Person(financial, phone),
    };
}
