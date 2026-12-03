namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// What a control panel accepts as an account username and primary domain, asked where staff enter one so a name the
/// panel would refuse fails when it is saved and not when the service is provisioned.
/// </summary>
/// <remarks>
/// The panel that serves the server's module answers through its plugin. A module whose panel has no rules to ask accepts
/// every name, so a rule never blocks a panel the host knows nothing about; the provisioning call still refuses a name
/// the panel will not take.
/// </remarks>
public interface IPanelAccountRules
{
    /// <summary>Checks an account username and primary domain against the rules of the server's panel.</summary>
    /// <param name="names">The module, the names and whether the account is new.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="null"/> when the panel accepts both names or has no rules to ask; otherwise <c>PANEL_USERNAME_INVALID</c>
    /// or <c>PANEL_DOMAIN_INVALID</c>.
    /// </returns>
    public Task<string?> RefusalAsync(PanelAccountNamesToCheck names, CancellationToken ct);
}

/// <summary>The names to check against the rules of a server's control panel.</summary>
/// <param name="Module">The control panel module of the server the account lives on or is to live on.</param>
/// <param name="Username">The username, or <see langword="null"/> when it is not being saved.</param>
/// <param name="Domain">The primary domain, or <see langword="null"/> when it is not being saved.</param>
/// <param name="IsNewAccount">
/// <see langword="true"/> for an account the panel is still to create, which gets the panel's full rules; <see langword="false"/>
/// for one that already exists, which gets the looser rule that the name only has to be one the panel can be asked about.
/// </param>
public sealed record PanelAccountNamesToCheck(string Module, string? Username, string? Domain, bool IsNewAccount);
