namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>The names to check against the rules of a server's control panel.</summary>
/// <param name="Module">The control panel module of the server the account lives on or is to live on.</param>
/// <param name="Username">The username, or <see langword="null"/> when it is not being saved.</param>
/// <param name="Domain">The primary domain, or <see langword="null"/> when it is not being saved.</param>
/// <param name="IsNewAccount">
/// <see langword="true"/> for an account the panel is still to create, which gets the panel's full rules; <see langword="false"/>
/// for one that already exists, which gets the looser rule that the name only has to be one the panel can be asked about.
/// </param>
public sealed record PanelAccountNamesToCheck(string Module, string? Username, string? Domain, bool IsNewAccount);
