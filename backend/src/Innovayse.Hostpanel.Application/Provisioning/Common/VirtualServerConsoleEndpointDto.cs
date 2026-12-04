using System.Text;
using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// The endpoint form of a console: a host, a port and a password to connect with a client of the user's own (a VNC viewer, a
/// terminal). Whoever holds the password controls the server, so it is a credential: answered once, never stored or logged.
/// </summary>
/// <param name="Protocol">How the console is reached.</param>
/// <param name="Host">The host name or IP address to connect to, already checked by the host.</param>
/// <param name="Port">The TCP port, from 1 to 65535.</param>
/// <param name="Password">The password the console asks for, or <see langword="null"/> when it asks for none.</param>
public sealed record VirtualServerConsoleEndpointDto(
    VirtualServerConsoleProtocol Protocol, string Host, int Port, [property: SecretMember] string? Password)
{
    /// <summary>Prints the record without its secret members; see <see cref="SecretMembers"/>.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns><see langword="true"/> when at least one member was written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        return SecretMembers.Print(this, builder);
    }
}
