using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Domain.Services;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Services.Commands.UpdateServiceBillingTerms;

/// <summary>
/// Handles <see cref="UpdateServiceBillingTermsCommand"/>: moves the service to the named product when it
/// changed and replaces its billing terms.
/// </summary>
public sealed class UpdateServiceBillingTermsHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Wolverine bus, used to ask the Products module whether a newly named product exists.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">Wolverine bus, used to ask the Products module whether a newly named product exists.</param>
    public UpdateServiceBillingTermsHandler(IHostpanelDbContext context, IMessageBus bus)
    {
        _context = context;
        _bus = bus;
    }

    /// <summary>Applies the billing terms to the service.</summary>
    /// <param name="cmd">The new billing terms.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or <c>SERVICE_NOT_FOUND</c> when the id names no service, or <c>PRODUCT_NOT_FOUND</c>
    /// when the service is moved to a product that does not exist, or <c>SERVICE_TRIAL_DUE_DATE_FIXED</c> when its free
    /// trial is running and a next renewal date on another day is given, or <c>SERVICE_ONE_TIME_NEVER_RENEWS</c> when the
    /// change would make a service bought once renew, or a renewing one a single purchase (nothing is saved).
    /// </returns>
    public async Task<Result> HandleAsync(UpdateServiceBillingTermsCommand cmd, CancellationToken ct)
    {
        var service = await _context.ClientServices.FirstOrDefaultAsync(s => s.Id == cmd.ServiceId, ct);
        if (service is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        // Only a change of product is checked: the current product may since have been removed from
        // the catalogue, and that must not block saving the rest of the terms.
        if (cmd.ProductId != service.ProductId)
        {
            var found = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(new GetProductsByIdsQuery([cmd.ProductId]), ct);
            var product = found.Value?.FirstOrDefault();
            if (product is null)
            {
                return Result.FailureCode(HostpanelErrorCodes.PRODUCT_NOT_FOUND);
            }

            // A service stays what it was bought as: a purchase made once, or a subscription.
            if (product.IsOneTime != service.IsOneTime)
            {
                return Result.FailureCode(HostpanelErrorCodes.SERVICE_ONE_TIME_NEVER_RENEWS);
            }

            service.ChangeProduct(cmd.ProductId);
        }

        // A running trial keeps its due date: its conversion invoice is found by it. The same day is accepted, since the
        // form sends the date without the time of day.
        if (!service.MayTakeNextRenewalAt(cmd.NextRenewalAt))
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_TRIAL_DUE_DATE_FIXED);
        }

        service.ChangeBillingTerms(new ServiceBillingTerms(
            cmd.BillingCycle,
            cmd.Quantity,
            cmd.FirstPaymentAmount,
            cmd.RecurringAmount,
            cmd.NextRenewalAt,
            cmd.PaymentMethod,
            cmd.PromotionCode,
            cmd.SubscriptionId));

        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
