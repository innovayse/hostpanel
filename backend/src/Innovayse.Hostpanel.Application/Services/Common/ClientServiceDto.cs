using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services.Enums;

namespace Innovayse.Hostpanel.Application.Services.Common;

/// <summary>Represents a client service in list responses.</summary>
/// <param name="Id">Primary key.</param>
/// <param name="ProductId">FK to the ordered product.</param>
/// <param name="ProductName">Name of the ordered product; every service has one, since its product cannot be deleted.</param>
/// <param name="Sku">The ordered product's SKU, or <see langword="null"/> when the product has none.</param>
/// <param name="IsDigital">Whether the product is a digital one, delivered by fulfilment plugins: it has nothing to set up on a server, so the client area never asks for setup.</param>
/// <param name="BillingCycle">The billing cycle.</param>
/// <param name="Status">Current lifecycle status.</param>
/// <param name="NextRenewalAt">Next renewal date, or <see langword="null"/> if not yet active.</param>
/// <param name="Domain">Linked domain name.</param>
/// <param name="Username">Hosting account username.</param>
/// <param name="Price">Recurring charge amount; for a service bought once, what was paid.</param>
/// <param name="FirstPaymentAmount">Amount charged on the first invoice.</param>
/// <param name="PaymentMethod">Payment method used, or <see langword="null"/> if not set.</param>
/// <param name="Server">The assigned server, or <see langword="null"/> if none is assigned.</param>
/// <param name="CreatedAt">When the service was ordered, shown as its registration date.</param>
/// <param name="SuspensionSource">Why the service is suspended, or <see langword="null"/> when it is not.</param>
/// <param name="Usage">The latest disk and bandwidth figures the server reported, or <see langword="null"/> when it reported none.</param>
/// <param name="TrialStatus">Where the service is in its free trial, or <see langword="null"/> when it is not a trial.</param>
/// <param name="TrialEndsAt">When the free trial ends, or <see langword="null"/> when it is not a trial.</param>
/// <param name="TrialDaysLeft">Whole days left of an active trial, rounded up and never negative; <see langword="null"/> unless the trial is active.</param>
/// <param name="LocationId">
/// The id of the location the virtual server is (or will be) created in, as the platform's location catalogue lists it, or
/// <see langword="null"/> for none or the platform's default. A screen shows the name the product's location list gives it.
/// </param>
/// <param name="LicenceBinding">
/// The IP address or host name the service's licence is bound to, or <see langword="null"/> when the service is not a licence. Known
/// from the order, so a screen shows it before the vendor has issued the licence.
/// </param>
/// <param name="MayReinstall">Whether the client may reinstall the service's account: its product allows it and the service is active.</param>
/// <param name="ProductType">
/// The type of the ordered product, so a screen shows only the panels that kind of service has (the certificate panel for an
/// <see cref="Innovayse.Hostpanel.Domain.Products.Enums.ProductType.Ssl"/> service) and asks no endpoint the service cannot answer.
/// </param>
/// <param name="EndsAtPeriodEnd">
/// Whether the service ends at the end of its paid period instead of renewing: it is set to terminate at the end of its cycle or a
/// cancellation request is open, the rule billing uses, so a screen shows the end date and offers no cancellation or plan change.
/// </param>
/// <param name="EndsAt">When the service ends: its next renewal date while <paramref name="EndsAtPeriodEnd"/> holds, otherwise <see langword="null"/>.</param>
/// <param name="IsOneTime">Whether the service is one purchase that never renews, so it has no billing cycle to show.</param>
/// <param name="IsPluginOffer">
/// Whether the service is one of a plugin's offers rather than hosting, so a screen shows its billing only: no usage, server,
/// certificate, password, SSH, plan change or cancellation.
/// </param>
/// <param name="TerminatedAt">When the service ended; <see langword="null"/> while it has not. <paramref name="NextRenewalAt"/> keeps the last date of an ended service, so a screen shows this one instead.</param>
public sealed record ClientServiceDto(
    int Id,
    int ProductId,
    string ProductName,
    string? Sku,
    bool IsDigital,
    BillingCycle BillingCycle,
    ServiceStatus Status,
    DateTimeOffset? NextRenewalAt,
    string? Domain,
    string? Username,
    decimal Price,
    decimal FirstPaymentAmount,
    string? PaymentMethod,
    ServiceServerDto? Server,
    DateTimeOffset CreatedAt,
    SuspensionSource? SuspensionSource,
    ServiceUsageDto? Usage,
    TrialStatus? TrialStatus,
    DateTimeOffset? TrialEndsAt,
    int? TrialDaysLeft,
    string? LocationId = null,
    string? LicenceBinding = null,
    bool MayReinstall = false,
    ProductType ProductType = ProductType.Other,
    bool EndsAtPeriodEnd = false,
    DateTimeOffset? EndsAt = null,
    DateTimeOffset? TerminatedAt = null,
    bool IsOneTime = false,
    bool IsPluginOffer = false);
