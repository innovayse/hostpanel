using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Services;

/// <summary>
/// Represents a client's request to cancel one of their services.
/// Linked to a <see cref="ClientService"/> via <see cref="ServiceId"/>.
/// Stored in the <c>CancellationRequests</c> table.
/// </summary>
public sealed class CancellationRequest : BaseEntity
{
    /// <summary>Gets the FK to the service being cancelled.</summary>
    public int ServiceId { get; private set; }

    /// <summary>Gets when the cancellation should take effect.</summary>
    public CancellationType Type { get; private set; }

    /// <summary>Gets the optional reason supplied by the client (max 2000 chars).</summary>
    public string? Reason { get; private set; }

    /// <summary>Gets the current lifecycle status of this request.</summary>
    public CancellationStatus Status { get; private set; }

    /// <summary>
    /// Gets whether this request itself switched the service's end-of-cycle termination on. It is <see langword="false"/> when staff
    /// had already set that termination, so withdrawing the request leaves staff's setting alone.
    /// </summary>
    public bool SetAutoTerminate { get; private set; }

    /// <summary>Gets the UTC timestamp when the request was submitted.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private CancellationRequest() { }

    /// <summary>
    /// Creates a new open cancellation request.
    /// </summary>
    /// <param name="serviceId">FK to the service being cancelled.</param>
    /// <param name="type">When the cancellation should take effect.</param>
    /// <param name="reason">Optional client-supplied reason (max 2000 chars).</param>
    /// <param name="setAutoTerminate">Whether the request itself switched the service's end-of-cycle termination on.</param>
    /// <returns>A new open <see cref="CancellationRequest"/>.</returns>
    public static CancellationRequest Create(int serviceId, CancellationType type, string? reason, bool setAutoTerminate = false)
    {
        return new CancellationRequest
        {
            ServiceId = serviceId,
            Type = type,
            Reason = reason,
            SetAutoTerminate = setAutoTerminate,
            Status = CancellationStatus.Open,
        };
    }

    /// <summary>Moves the request to the moment it was really made, for requests seeded from history.</summary>
    /// <param name="createdAt">The moment the request was made (UTC).</param>
    public void Backdate(DateTimeOffset createdAt) => CreatedAt = createdAt;

    /// <summary>
    /// Closes this cancellation request, marking it as processed.
    /// </summary>
    public void Close()
    {
        Status = CancellationStatus.Closed;
    }

    /// <summary>Marks this request as withdrawn: taken back by the client or by staff before it took effect. The row is kept.</summary>
    public void Withdraw()
    {
        Status = CancellationStatus.Withdrawn;
    }
}
