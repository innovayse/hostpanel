using System.Net;
using System.Net.Http.Json;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Clients;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Clients;

/// <summary>Listing, resending and cancelling unaccepted invitations, on the portal and the staff routes.</summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ClientInvitationsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The owner sees the pending invitation, without any token.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ListShowsThePendingInvitationWithoutItsToken()
    {
        var (owner, clientId, _) = await ClientsTestSeeds.RegisterClientAsync(factory, "invitations-list");
        var email = NewAddress();
        var token = await ClientsTestSeeds.SeedInvitationAsync(factory, clientId, email);

        var response = await owner.GetAsync("/api/me/users/invitations");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain(email).And.NotContain(token).And.NotContain("token");
    }

    /// <summary>Resending replaces the token, so the earlier link is refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ResendReplacesTheToken()
    {
        var (owner, clientId, _) = await ClientsTestSeeds.RegisterClientAsync(factory, "invitations-resend");
        var token = await ClientsTestSeeds.SeedInvitationAsync(factory, clientId, NewAddress());
        var id = await IdOfAsync(token);

        var response = await owner.PostAsync($"/api/me/users/invitations/{id}/resend", null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await FindAsync(id))!.Token.Should().NotBe(token);
    }

    /// <summary>A cancelled link is refused and the address can be invited again at once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CancelRefusesTheLinkAndFreesTheAddress()
    {
        var (owner, clientId, _) = await ClientsTestSeeds.RegisterClientAsync(factory, "invitations-cancel");
        var email = NewAddress();
        var token = await ClientsTestSeeds.SeedInvitationAsync(factory, clientId, email);

        var cancelled = await owner.DeleteAsync($"/api/me/users/invitations/{await IdOfAsync(token)}");
        var (invitee, _, _) = await ClientsTestSeeds.RegisterClientAsync(factory, "invitations-cancel-invitee");
        var accepted = await invitee.PostAsJsonAsync("/api/auth/accept-invite", new { token });
        var again = await owner.PostAsJsonAsync("/api/me/users/invite", new
        {
            email,
            firstName = "Invitee",
            lastName = "Person",
            permissionMode = "All",
            permissions = Array.Empty<string>(),
        });

        cancelled.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ClientsTestSeeds.AssertCodeAsync(accepted, HostpanelErrorCodes.INVITATION_NOT_FOUND);
        again.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    /// <summary>Another account's invitation is neither listed, resent nor cancelled.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AnotherAccountsInvitationAnswersNotFound()
    {
        var (_, victimId, _) = await ClientsTestSeeds.RegisterClientAsync(factory, "invitations-victim");
        var (stranger, _, _) = await ClientsTestSeeds.RegisterClientAsync(factory, "invitations-stranger");
        var email = NewAddress();
        var token = await ClientsTestSeeds.SeedInvitationAsync(factory, victimId, email);
        var id = await IdOfAsync(token);

        var listed = await stranger.GetStringAsync("/api/me/users/invitations");
        var resent = await stranger.PostAsync($"/api/me/users/invitations/{id}/resend", null);
        var cancelled = await stranger.DeleteAsync($"/api/me/users/invitations/{id}");

        listed.Should().NotContain(email);
        resent.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await ClientsTestSeeds.AssertCodeAsync(resent, HostpanelErrorCodes.INVITATION_NOT_FOUND);
        cancelled.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await ClientsTestSeeds.AssertCodeAsync(cancelled, HostpanelErrorCodes.INVITATION_NOT_FOUND);
        (await FindAsync(id))!.Token.Should().Be(token);
    }

    /// <summary>Staff list and cancel a client's invitation, and only under that client's id.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task StaffManageAClientsInvitations()
    {
        var (clientId, _) = await ClientsTestSeeds.SeedClientAsync(factory, firstName: "Staff", lastName: "Managed");
        var (otherId, _) = await ClientsTestSeeds.SeedClientAsync(factory, firstName: "Other", lastName: "Account");
        var token = await ClientsTestSeeds.SeedInvitationAsync(factory, clientId, NewAddress());
        var id = await IdOfAsync(token);
        var admin = await ClientsTestSeeds.AdminClientAsync(factory);

        var listed = await admin.GetFromJsonAsync<List<PendingInvitationDto>>($"/api/clients/{clientId}/users/invitations");
        var wrongClient = await admin.DeleteAsync($"/api/clients/{otherId}/users/invitations/{id}");
        var cancelled = await admin.DeleteAsync($"/api/clients/{clientId}/users/invitations/{id}");

        listed.Should().ContainSingle(i => i.Id == id && !i.IsExpired);
        wrongClient.StatusCode.Should().Be(HttpStatusCode.NotFound);
        cancelled.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await FindAsync(id)).Should().BeNull();
    }

    /// <summary>An address nobody else uses.</summary>
    /// <returns>The address.</returns>
    private static string NewAddress() => $"invitee-{Guid.NewGuid():N}@example.test";

    /// <summary>Reads the id of the invitation holding a token.</summary>
    /// <param name="token">The acceptance token.</param>
    /// <returns>The invitation's id.</returns>
    private async Task<int> IdOfAsync(string token)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return await db.Invitations.Where(i => i.Token == token).Select(i => i.Id).SingleAsync();
    }

    /// <summary>Reads an invitation as stored.</summary>
    /// <param name="id">The invitation's id.</param>
    /// <returns>The invitation, or <see langword="null"/> when it is gone.</returns>
    private async Task<Invitation?> FindAsync(int id)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return await db.Invitations.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id);
    }
}
