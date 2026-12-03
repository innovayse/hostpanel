using Hostpanel.Sdk.Plugins.Accounting;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// An <see cref="IAccountingSyncPlugin"/> a test drives entirely: it records every event it is handed, in the order the
/// calls came, and answers or throws as the test set it up. A stub standing in for a third-party ledger plugin.
/// </summary>
public sealed class StubAccountingSyncPlugin : IAccountingSyncPlugin
{
    /// <summary>The events received, in order.</summary>
    private readonly List<BillingDocumentEvent> _events = [];

    /// <summary>Gets the events received so far, in order, including those whose call then threw.</summary>
    public IReadOnlyList<BillingDocumentEvent> Events => _events;

    /// <summary>Gets or sets what every call does after it was recorded: throw, or return. Unset, a call returns at once.</summary>
    public Func<BillingDocumentEvent, CancellationToken, Task>? Behaviour { get; set; }

    /// <inheritdoc/>
    public Task OnBillingDocumentEventAsync(BillingDocumentEvent billingEvent, CancellationToken ct)
    {
        _events.Add(billingEvent);
        return Behaviour?.Invoke(billingEvent, ct) ?? Task.CompletedTask;
    }
}
