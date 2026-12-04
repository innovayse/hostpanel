using Innovayse.Hostpanel.Domain.Clients;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Reads the clients that billing documents name, so the Billing module does not read the clients table itself.
/// </summary>
public interface IBillingClientReader
{
    /// <summary>Reads clients without tracking.</summary>
    /// <param name="clientIds">The clients to read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The clients that exist; an id that names none is absent from the list.</returns>
    public Task<IReadOnlyList<Client>> FindAsync(IReadOnlyCollection<int> clientIds, CancellationToken ct);
}
