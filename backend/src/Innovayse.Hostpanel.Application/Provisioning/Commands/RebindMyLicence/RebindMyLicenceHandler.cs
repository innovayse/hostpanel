using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RebindMyLicence;

/// <summary>Handles <see cref="RebindMyLicenceCommand"/>.</summary>
public sealed class RebindMyLicenceHandler
{
    /// <summary>Refuses a service the caller does not own.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Reads and moves licences.</summary>
    private readonly LicenceOperations _licences;

    /// <summary>Initializes a new instance of the <see cref="RebindMyLicenceHandler"/> class.</summary>
    /// <param name="ownership">Refuses a service the caller does not own.</param>
    /// <param name="licences">Reads and moves licences.</param>
    public RebindMyLicenceHandler(IServiceOwnership ownership, LicenceOperations licences)
    {
        _ownership = ownership;
        _licences = licences;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The service and the new address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence as it is bound now, or the code of the refusal.</returns>
    public async Task<Result<LicenceDto>> HandleAsync(RebindMyLicenceCommand cmd, CancellationToken ct)
    {
        var ownership = await _ownership.RequireOwnedByCallerAsync(cmd.ServiceId, ct);
        if (ownership.IsFailure)
        {
            return Result<LicenceDto>.FailureCode(ownership.ErrorCode!);
        }

        return await _licences.RebindAsync(cmd.ServiceId, cmd.Binding, ct);
    }
}
