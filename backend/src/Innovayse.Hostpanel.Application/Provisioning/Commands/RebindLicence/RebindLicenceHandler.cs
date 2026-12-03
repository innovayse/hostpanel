using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RebindLicence;

/// <summary>Handles <see cref="RebindLicenceCommand"/>.</summary>
public sealed class RebindLicenceHandler
{
    /// <summary>Reads and moves licences.</summary>
    private readonly LicenceOperations _licences;

    /// <summary>Initializes a new instance of the <see cref="RebindLicenceHandler"/> class.</summary>
    /// <param name="licences">Reads and moves licences.</param>
    public RebindLicenceHandler(LicenceOperations licences)
    {
        _licences = licences;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The service and the new address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence as it is bound now, or the code of the refusal.</returns>
    public async Task<Result<LicenceDto>> HandleAsync(RebindLicenceCommand cmd, CancellationToken ct)
    {
        return await _licences.RebindAsync(cmd.ServiceId, cmd.Binding, ct);
    }
}
