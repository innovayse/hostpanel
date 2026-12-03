using Innovayse.Hostpanel.Application.Auth.Common;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>Reads the operator's external sign-in switches, which the Settings tables own.</summary>
public interface IExternalSignInSettings
{
    /// <summary>Reads the switches as they are stored now.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The policy; a switch with no stored row is off.</returns>
    public Task<ExternalSignInPolicy> ReadAsync(CancellationToken ct);
}
