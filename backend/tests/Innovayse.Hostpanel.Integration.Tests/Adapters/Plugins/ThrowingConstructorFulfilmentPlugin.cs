using Hostpanel.Sdk.Plugins.Fulfilment;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;

/// <summary>A fulfilment plugin whose constructor fails, so a test sees that a caller never built it.</summary>
internal sealed class ThrowingConstructorFulfilmentPlugin : IFulfilmentPlugin
{
    /// <summary>Always fails.</summary>
    /// <param name="configuration">The plugin's own configuration; unused.</param>
    public ThrowingConstructorFulfilmentPlugin(IConfiguration configuration) =>
        throw new InvalidOperationException("This plugin cannot be built.");

    /// <inheritdoc/>
    public Task OnInvoicePaidAsync(InvoicePaidContext context, CancellationToken ct) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task<RefundAdvice> AdviseRefundAsync(RefundAdviceContext context, CancellationToken ct) =>
        Task.FromResult(new RefundAdvice(context.RequestedAmount, null));

    /// <inheritdoc/>
    public Task OnInvoiceRefundedAsync(InvoiceRefundedContext context, CancellationToken ct) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task OnSubscriptionLapsedAsync(SubscriptionLapsedContext context, CancellationToken ct) => Task.CompletedTask;
}
