using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Queries.GetMyNotificationConsents;

/// <summary>Handles <see cref="GetMyNotificationConsentsQuery"/> for the caller's own client record.</summary>
public sealed class GetMyNotificationConsentsHandler
{
    /// <summary>Resolves the caller's client record.</summary>
    private readonly IClientAccess _access;

    /// <summary>Reads the consents.</summary>
    private readonly MyNotificationConsentReader _reader;

    /// <summary>Initializes a new instance of the <see cref="GetMyNotificationConsentsHandler"/> class.</summary>
    /// <param name="access">Resolves the caller's client record.</param>
    /// <param name="reader">Reads the consents.</param>
    public GetMyNotificationConsentsHandler(IClientAccess access, MyNotificationConsentReader reader)
    {
        _access = access;
        _reader = reader;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One entry per kind of address, or the access failure.</returns>
    public async Task<Result<IReadOnlyList<MyNotificationConsentDto>>> HandleAsync(GetMyNotificationConsentsQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var clientId = await _access.RequireClientIdAsync(ct);
        if (clientId.IsFailure)
        {
            return Result<IReadOnlyList<MyNotificationConsentDto>>.FailureCode(clientId.ErrorCode!);
        }

        return Result<IReadOnlyList<MyNotificationConsentDto>>.Success(await _reader.ReadAsync(clientId.Value, ct));
    }
}
