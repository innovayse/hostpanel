using System.Text;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Provisioning;

/// <summary>Request to issue the licence of one service from the vendor's reseller account.</summary>
/// <param name="ServiceId">Internal service identifier.</param>
/// <param name="ProductId">The vendor's product to issue.</param>
/// <param name="Binding">The normalised IP address or host name to bind the licence to.</param>
/// <param name="Reference">The host's stable reference for the service, unchanged across retries.</param>
/// <param name="ClientId">Internal client identifier.</param>
/// <param name="ClientEmail">The client's email address, or <see langword="null"/> when none is held.</param>
/// <param name="ClientName">The client's display name.</param>
public sealed record LicenceIssueOrder(
    int ServiceId,
    string ProductId,
    string Binding,
    string Reference,
    int ClientId,
    [property: SecretMember] string? ClientEmail,
    [property: SecretMember] string ClientName)
{
    /// <summary>Prints the record without the client's personal details; see <see cref="SecretMembers"/>.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns><see langword="true"/> when at least one member was written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        return SecretMembers.Print(this, builder);
    }
}
