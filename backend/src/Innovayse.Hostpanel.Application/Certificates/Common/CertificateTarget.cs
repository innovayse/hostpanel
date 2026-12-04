using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Domain.Certificates;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>The certificate of a service, tracked for change, and the authority account it is ordered on.</summary>
/// <param name="Service">The client service, as the Services module reports it.</param>
/// <param name="Order">The certificate, tracked.</param>
/// <param name="Server">The authority account.</param>
public sealed record CertificateTarget(ServiceBriefDto Service, CertificateOrder Order, ServerConnectionDto Server)
{
    /// <summary>Gets whether the authority account's plugin can revoke an issued certificate, so staff are offered revoke.</summary>
    public bool CanRevoke { get; init; }
}
