using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Provisioning.Events;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Domain.Services.Events;
using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Services;

/// <summary>
/// Represents a service instance owned by a client.
/// Links a <see cref="ClientId"/> to a product and tracks provisioning state.
/// Stored in the <c>ClientServices</c> table.
/// </summary>
public sealed class ClientService : BaseEntity, IAggregateRoot
{
    /// <summary>The longest source service id the <see cref="ExternalId"/> column holds, in characters.</summary>
    public const int MaxExternalIdLength = 100;

    /// <summary>Backing list for the configurable options the service runs with.</summary>
    private readonly List<ServiceOption> _options = [];

    /// <summary>Gets the FK to the owning client.</summary>
    public int ClientId { get; private set; }

    /// <summary>
    /// Gets the configurable options the service runs with, as its order sold them. Their recurring amounts are already
    /// part of <see cref="RecurringAmount"/>.
    /// </summary>
    public IReadOnlyList<ServiceOption> Options => _options.AsReadOnly();

    /// <summary>Gets the FK to the ordered product.</summary>
    public int ProductId { get; private set; }

    /// <summary>Gets the selected billing cycle.</summary>
    public BillingCycle BillingCycle { get; private set; }

    /// <summary>Gets the current lifecycle status.</summary>
    public ServiceStatus Status { get; private set; }

    /// <summary>Gets the external provisioning reference (e.g., hosting account name).</summary>
    public string? ProvisioningRef { get; private set; }

    /// <summary>Gets the UTC timestamp when the service was ordered.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Gets the UTC timestamp of the next renewal date, if active.</summary>
    public DateTimeOffset? NextRenewalAt { get; private set; }

    /// <summary>Gets where the service is in its free trial, or <see langword="null"/> when it is not a trial.</summary>
    public TrialStatus? TrialStatus { get; private set; }

    /// <summary>Gets how many days the trial lasts once its countdown starts, or 0 when the service is not a trial.</summary>
    public int TrialDays { get; private set; }

    /// <summary>
    /// Gets the UTC moment the trial ends, or <see langword="null"/> when it is not a trial or its countdown has not started:
    /// the days count from the activation of the service, so a hosting trial the client has not set up yet has no end.
    /// </summary>
    public DateTimeOffset? TrialEndsAt { get; private set; }

    /// <summary>Gets whether the trial turns into a paid service at its end.</summary>
    public bool TrialAutoConvert { get; private set; }

    /// <summary>Gets how many days the first invoice of a converted trial may stay unpaid.</summary>
    public int TrialGracePeriodDays { get; private set; }

    /// <summary>Gets the UTC moment a converted trial's first invoice must be paid by, or <see langword="null"/> until the trial is converted. It is never cleared afterwards.</summary>
    public DateTimeOffset? TrialPaymentDueAt { get; private set; }

    /// <summary>Gets whether the trial is running: <see cref="Enums.TrialStatus.Active"/> or <see cref="Enums.TrialStatus.AwaitingPayment"/>.</summary>
    public bool IsTrialRunning => TrialStatus is Enums.TrialStatus.Active or Enums.TrialStatus.AwaitingPayment;

    /// <summary>Gets the days before the trial end reminders go out on, comma separated and descending (for example <c>3,1</c>), or <see langword="null"/> when it is not a trial.</summary>
    public string? TrialReminderDays { get; private set; }

    /// <summary>Gets the linked domain name.</summary>
    public string? Domain { get; private set; }

    /// <summary>
    /// Gets the id of the location the service's virtual server is created in, as the platform's location catalogue lists it, or
    /// <see langword="null"/> for the platform's default. Taken from the order line, which resolved it against the product.
    /// </summary>
    public string? LocationId { get; private set; }

    /// <summary>
    /// Gets the canonical SSH public key the service's virtual server is created with, or <see langword="null"/> for none. Taken
    /// from the order line, which checked it against the product's platform. A public key is not a secret.
    /// </summary>
    public string? SshPublicKey { get; private set; }

    /// <summary>
    /// Gets whether the service's virtual server has no root password at all and is reached only with the SSH key it was created
    /// with. Set once the platform says so (see <see cref="MarkSshKeyOnly"/>); while it is set the service holds no password and
    /// none is ever stored, shown or reset for it.
    /// </summary>
    public bool SshKeyOnly { get; private set; }

    /// <summary>
    /// Gets whether a create this service sent may have made the panel account under its current <see cref="Username"/> and
    /// <see cref="Domain"/> on its server, so a retry that finds that account may take it as the service's own. Without it an account
    /// that is already there belongs to somebody else, whatever domain it reports.
    /// </summary>
    public bool AccountCreateSent { get; private set; }

    /// <summary>
    /// Gets the IP address or host name a licence service is bound to, as <c>LicenceBinding.TryParse</c> normalised it, or
    /// <see langword="null"/> when the service is not a licence. Taken from the order line and changed by a rebind.
    /// </summary>
    public string? LicenceBinding { get; private set; }

    /// <summary>
    /// Gets the host's stable reference for the licence: stored before the vendor is first called and sent unchanged on every
    /// retry, so the plugin can tell its own earlier attempt from a licence somebody else holds. Not a secret.
    /// </summary>
    public string? LicenceReference { get; private set; }

    /// <summary>
    /// Gets the error code of the last provisioning attempt that failed for a reason a retry cannot cure (see
    /// <see cref="MarkProvisioningFailed"/>), or <see langword="null"/> when the service never failed that way or has been provisioned
    /// since. A service that holds one needs staff: the automatic retry leaves it alone, and only a staff provision attempt tries it again.
    /// </summary>
    public string? ProvisioningFailureCode { get; private set; }

    /// <summary>Gets the dedicated IP address.</summary>
    public string? DedicatedIp { get; private set; }

    /// <summary>Gets the hosting account username.</summary>
    public string? Username { get; private set; }

    /// <summary>Gets the hosting account password.</summary>
    public string? Password { get; private set; }

    /// <summary>Gets the quantity ordered.</summary>
    public int Quantity { get; private set; } = 1;

    /// <summary>Gets the first payment amount.</summary>
    public decimal FirstPaymentAmount { get; private set; }

    /// <summary>Gets the recurring charge amount.</summary>
    public decimal RecurringAmount { get; private set; }

    /// <summary>
    /// Gets the id of the invoice the first payment is charged on, or <see langword="null"/> when
    /// the service was ordered without one. Index only, no FK: the invoice belongs to Billing.
    /// </summary>
    public int? FirstInvoiceId { get; private set; }

    /// <summary>
    /// Gets the id of the order line this service was created for, or <see langword="null"/> when it was not
    /// ordered through an order (created by an administrator, ordered before lines were linked, imported).
    /// It is what lets a retry of the line find the service its first attempt created instead of creating a
    /// second one that would be provisioned and billed twice; at most one service exists per line. Index only,
    /// no FK: the order line belongs to Orders.
    /// </summary>
    public int? OrderItemId { get; private set; }

    /// <summary>
    /// Gets whether the client must pay the first invoice before the service may be set up: true
    /// when the first payment is not free and the service names the invoice it is charged on.
    /// A service without <see cref="FirstInvoiceId"/> (created by an administrator, or ordered
    /// before services recorded their first invoice) has no invoice to check, so it keeps the
    /// earlier behaviour and may be set up; refusing it would lock those services out for good.
    /// </summary>
    public bool RequiresPaidFirstInvoice => FirstPaymentAmount > 0m && FirstInvoiceId is not null;

    /// <summary>Gets the payment method for this service.</summary>
    public string? PaymentMethod { get; private set; }

    /// <summary>Gets the applied promotion code.</summary>
    public string? PromotionCode { get; private set; }

    /// <summary>
    /// Gets the service's own id in the system it was imported from, used to recognise it on a retried
    /// import; <see langword="null"/> for a service created here or imported before the source sent ids.
    /// </summary>
    public string? ExternalId { get; private set; }

    /// <summary>Gets the external subscription reference.</summary>
    public string? SubscriptionId { get; private set; }

    /// <summary>Gets the UTC timestamp when the service was suspended, or <see langword="null"/> if not suspended.</summary>
    public DateTimeOffset? SuspendedAt { get; private set; }

    /// <summary>Gets when the service was terminated.</summary>
    public DateTimeOffset? TerminatedAt { get; private set; }

    /// <summary>
    /// Gets when the platform removes the virtual server and its disk, for a platform that cancels the contract and deletes the server
    /// at the end of the paid term, or <see langword="null"/> when the server went with the termination. The service is terminated
    /// for billing from <see cref="TerminatedAt"/> either way. Once it is set the platform has the terminate, so the host never sends it again.
    /// </summary>
    public DateTimeOffset? PlatformRemovalScheduledAt { get; private set; }

    /// <summary>Gets whether auto-suspend is overridden.</summary>
    public bool OverrideAutoSuspend { get; private set; }

    /// <summary>Gets the date until which auto-suspend is blocked.</summary>
    public DateTimeOffset? SuspendUntil { get; private set; }

    /// <summary>Gets whether to auto-terminate at end of billing cycle.</summary>
    public bool AutoTerminateEndOfCycle { get; private set; }

    /// <summary>Gets the reason for auto-termination.</summary>
    public string? AutoTerminateReason { get; private set; }

    /// <summary>Gets the FK to the provisioning server, or null if not assigned.</summary>
    public int? ServerId { get; private set; }

    /// <summary>Gets the internal admin notes.</summary>
    public string? AdminNotes { get; private set; }

    /// <summary>
    /// Gets whether the billing runs look after the service: a renewal invoice is raised ahead of
    /// <see cref="NextRenewalAt"/>, an overdue one suspends it, and a long suspension terminates it.
    /// <see langword="false"/> means staff bill the service by hand, so none of those runs touch it.
    /// </summary>
    public bool AutoRenew { get; private set; } = true;

    /// <summary>
    /// Gets whether the service is one purchase of a product sold once: it has no renewal date and no recurring amount, so
    /// no billing run ever charges it again.
    /// </summary>
    public bool IsOneTime { get; private set; }

    /// <summary>Gets why the service is suspended, or <see langword="null"/> when it is not (or the reason predates this column).</summary>
    public SuspensionSource? SuspensionSource { get; private set; }

    /// <summary>
    /// Gets how many SSH keys were ever added to the service. Not a count to read: it moves on every add so the add saves
    /// over this row, whose xmin concurrency token then serialises two adds of one service, which keeps the per-service key limit
    /// exact (the count and the insert are otherwise two statements another add could fall between).
    /// </summary>
    public long SshKeyRevision { get; private set; }

    /// <summary>
    /// Gets how many websites and databases were ever recorded for the service. Not a count to read: it moves on every
    /// change so the change saves over this row, whose xmin concurrency token then serialises two changes of one service,
    /// which keeps <see cref="HostingResourceLimits"/> exact (the count and the insert are otherwise two statements another
    /// change could fall between).
    /// </summary>
    public long HostingResourceRevision { get; private set; }

    /// <summary>
    /// Gets whether the service holds a hosting account on its panel: it has a provisioning reference
    /// and is not terminated. A terminated service keeps the reference for the record, but its account
    /// is gone and the same reference may later belong to another service, so the reference alone does
    /// not say an account exists. A suspended service still holds its account.
    /// </summary>
    public bool HoldsHostingAccount => ProvisioningRef is not null && Status is not ServiceStatus.Terminated;

    /// <summary>Gets whether <see cref="Suspend"/> accepts the service: only an Active one can be suspended.</summary>
    public bool CanSuspend => Status is ServiceStatus.Active;

    /// <summary>Gets whether <see cref="Unsuspend"/> accepts the service: only a Suspended one can be unsuspended.</summary>
    public bool CanUnsuspend => Status is ServiceStatus.Suspended;

    /// <summary>Gets whether <see cref="Terminate"/> accepts the service: any one not terminated already.</summary>
    public bool CanTerminate => Status is not ServiceStatus.Terminated;

    /// <summary>
    /// Gets the statuses staff may pick for the service: the current one (a no-op) and every status
    /// <see cref="StatusChangeRefusal"/> accepts. The one source of the status table, so a screen offers
    /// exactly the moves the domain allows.
    /// </summary>
    public IReadOnlyList<ServiceStatus> AllowedStatuses =>
        Enum.GetValues<ServiceStatus>().Where(target => StatusChangeRefusal(target) is null).ToList();

    /// <summary>
    /// Says why staff may not move the service to <paramref name="target"/>. Asking for the current status
    /// is a no-op and always allowed; otherwise Active and Suspended swap through
    /// <see cref="Suspend"/> and <see cref="Unsuspend"/>, and Pending, Active or Suspended end through
    /// <see cref="Terminate"/>. Nothing reaches Pending, a Pending service leaves it only by being
    /// activated or terminated, and nothing leaves Terminated.
    /// </summary>
    /// <param name="target">The status asked for.</param>
    /// <returns>
    /// <see langword="null"/> when the move is allowed, otherwise the code of the reason:
    /// <see cref="ServicesErrors.ServiceTerminatedStatusLocked"/>, <see cref="ServicesErrors.ServiceStatusPendingUnreachable"/>
    /// or <see cref="ServicesErrors.ServicePendingNotActivated"/>.
    /// </returns>
    public string? StatusChangeRefusal(ServiceStatus target)
    {
        if (target == Status)
        {
            return null;
        }

        if (Status is ServiceStatus.Terminated)
        {
            return ServicesErrors.ServiceTerminatedStatusLocked;
        }

        return target switch
        {
            ServiceStatus.Active => CanUnsuspend ? null : ServicesErrors.ServicePendingNotActivated,
            ServiceStatus.Suspended => CanSuspend ? null : ServicesErrors.ServicePendingNotActivated,
            ServiceStatus.Terminated => null,
            _ => ServicesErrors.ServiceStatusPendingUnreachable,
        };
    }

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private ClientService() { }

    /// <summary>
    /// Creates a new pending client service and raises <see cref="ClientServiceCreatedEvent"/>.
    /// </summary>
    /// <param name="clientId">FK to the client placing the order.</param>
    /// <param name="productId">FK to the product being ordered.</param>
    /// <param name="billingCycle">The billing cycle.</param>
    /// <param name="now">The current moment (UTC), read by the caller; stamped on the domain event.</param>
    /// <returns>A new pending <see cref="ClientService"/>.</returns>
    public static ClientService Create(int clientId, int productId, BillingCycle billingCycle, DateTimeOffset now)
    {
        var svc = new ClientService
        {
            ClientId = clientId,
            ProductId = productId,
            BillingCycle = billingCycle,
            Status = ServiceStatus.Pending,
        };
        svc.AddDomainEvent(() => new ClientServiceCreatedEvent(svc.Id, clientId, productId, now));
        return svc;
    }

    /// <summary>
    /// Creates a pending service from an order line, with the amounts and payment method the
    /// order agreed, and raises <see cref="ClientServiceCreatedEvent"/>.
    /// </summary>
    /// <param name="clientId">FK to the client placing the order.</param>
    /// <param name="productId">FK to the product being ordered.</param>
    /// <param name="billingCycle">The billing cycle.</param>
    /// <param name="domain">Domain name bought alongside the hosting, or <see langword="null"/>.</param>
    /// <param name="firstPaymentAmount">One-time amount charged on the first invoice.</param>
    /// <param name="recurringAmount">Amount charged on each renewal invoice.</param>
    /// <param name="paymentMethod">Payment method the order was placed with, or <see langword="null"/>.</param>
    /// <param name="firstInvoiceId">The invoice the first payment is charged on, or <see langword="null"/> when there is none yet.</param>
    /// <param name="now">The current moment (UTC), read by the caller; stamped on the domain event.</param>
    /// <param name="orderItemId">The order line the service is created for, or <see langword="null"/> when it is not ordered through a line.</param>
    /// <param name="trial">The trial rules of the product when the service is ordered as a free trial, or <see langword="null"/> for an ordinary service.</param>
    /// <param name="options">
    /// The configurable options the order line sold, whose recurring amounts <paramref name="recurringAmount"/> already
    /// includes; <see langword="null"/> or empty for none.
    /// </param>
    /// <param name="locationId">The location the order line resolved for the virtual server, or <see langword="null"/> for the platform's default.</param>
    /// <param name="sshPublicKey">The canonical SSH public key the order line carries for the virtual server, or <see langword="null"/> for none.</param>
    /// <param name="isOneTime">Whether the product is bought once: what is paid first is all that is ever charged, so the service does not renew.</param>
    /// <returns>A new pending <see cref="ClientService"/>.</returns>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ProductsErrors.ProductOptionAnswerInvalid"/> when the options' recurring amounts add up to
    /// more than <paramref name="recurringAmount"/>, or an option group appears twice.
    /// </exception>
    public static ClientService CreateOrdered(
        int clientId, int productId, BillingCycle billingCycle, string? domain,
        decimal firstPaymentAmount, decimal recurringAmount, string? paymentMethod, int? firstInvoiceId, DateTimeOffset now,
        int? orderItemId = null, ProductTrial? trial = null, IReadOnlyList<ServiceOptionTerms>? options = null,
        string? locationId = null, string? sshPublicKey = null, bool isOneTime = false)
    {
        var terms = options ?? [];
        if (terms.Sum(o => o.RecurringAmount) > recurringAmount
            || terms.Select(o => o.ProductOptionGroupId).Distinct().Count() != terms.Count)
        {
            throw new DomainRuleException(
                ProductsErrors.ProductOptionAnswerInvalid,
                "The service's options do not fit its recurring amount, or answer one group twice.");
        }

        var svc = Create(clientId, productId, billingCycle, now);
        svc.Domain = domain;
        svc.LocationId = string.IsNullOrWhiteSpace(locationId) ? null : locationId;
        svc.SshPublicKey = string.IsNullOrWhiteSpace(sshPublicKey) ? null : sshPublicKey;
        svc.FirstInvoiceId = firstInvoiceId;
        svc.OrderItemId = orderItemId;
        svc.FirstPaymentAmount = firstPaymentAmount;
        svc.RecurringAmount = recurringAmount;
        svc.PaymentMethod = paymentMethod;
        svc._options.AddRange(terms.Select(ServiceOption.Create));

        // What was paid is the first payment; nothing is ever charged again.
        if (isOneTime)
        {
            svc.IsOneTime = true;
            svc.AutoRenew = false;
            svc.RecurringAmount = 0m;
        }

        if (trial is not null)
        {
            svc.StartTrial(trial);
        }

        return svc;
    }

    /// <summary>
    /// Makes the service a free trial under the product's rules: the trial is Active, but its countdown starts only when the
    /// service is activated (<see cref="StartBilling"/>), so the days cannot run out before a hosting account exists; the
    /// rules are copied so later edits of the product do not change it.
    /// </summary>
    /// <param name="rules">The trial rules of the product.</param>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ServicesErrors.ServiceNotPending"/> when the service is not Pending or already is a trial:
    /// a trial can only be started on the service as <see cref="CreateOrdered"/> leaves it.
    /// </exception>
    public void StartTrial(ProductTrial rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        if (Status is not ServiceStatus.Pending || TrialStatus is not null)
        {
            throw new DomainRuleException(
                ServicesErrors.ServiceNotPending,
                "A trial can only be started on a Pending service that is not a trial yet.");
        }

        TrialStatus = Enums.TrialStatus.Active;
        TrialDays = rules.Days;
        TrialAutoConvert = rules.AutoConvert;
        TrialGracePeriodDays = rules.GracePeriodDays;
        TrialReminderDays = ProductTrial.FormatReminderDays(rules.ReminderDays);
    }

    /// <summary>
    /// Reads how many whole days of the free trial are left at <paramref name="now"/>: the time to
    /// <see cref="TrialEndsAt"/> rounded up, so a trial that ends later today has 1 day left, and 0
    /// once the end has passed, never a negative number.
    /// </summary>
    /// <param name="now">The moment to count from (UTC), read by the caller.</param>
    /// <returns>
    /// The days left, or <see langword="null"/> when the service is not a trial or its trial is not
    /// <see cref="Enums.TrialStatus.Active"/> (it is also null once the trial is awaiting payment, converted or terminated).
    /// </returns>
    public int? TrialDaysLeft(DateTimeOffset now)
    {
        if (TrialStatus != Enums.TrialStatus.Active || TrialEndsAt is not { } endsAt)
        {
            return null;
        }

        var remaining = endsAt - now;

        return remaining <= TimeSpan.Zero ? 0 : (int)Math.Ceiling(remaining.TotalDays);
    }

    /// <summary>
    /// Converts the running trial into a paid service awaiting its first payment: the paid period starts at
    /// the earlier of the trial end and <paramref name="now"/> (an early upgrade starts it now), and the first
    /// invoice is due the grace days later (from <paramref name="now"/> when that is already past), never before the
    /// original trial end. No event is raised: <see cref="AnnounceTrialConversion"/> mails the client once the
    /// invoice exists.
    /// </summary>
    /// <param name="now">The current moment (UTC), read by the caller.</param>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ServicesErrors.ServiceNotInTrial"/> unless the trial is Active, and with
    /// <see cref="ServicesErrors.ServiceNotActive"/> unless the service is Active.
    /// </exception>
    public void BeginTrialConversion(DateTimeOffset now)
    {
        if (TrialStatus != Enums.TrialStatus.Active)
        {
            throw new DomainRuleException(ServicesErrors.ServiceNotInTrial, "The service is not in a running free trial.");
        }

        // The countdown starts with activation, so a trial still waiting for it is refused as not active.
        if (Status is not ServiceStatus.Active || TrialEndsAt is not { } endsAt)
        {
            throw new DomainRuleException(
                ServicesErrors.ServiceNotActive, $"Cannot convert the trial of a service with status {Status}.");
        }

        var start = endsAt < now ? endsAt : now;
        var due = start.AddDays(TrialGracePeriodDays);
        if (due < now)
        {
            due = now.AddDays(TrialGracePeriodDays);
        }

        // An early upgrade keeps every day of the trial the client was promised: the payment is never due before the
        // original end, so a short grace cannot terminate a trial that still had days left.
        if (due < endsAt)
        {
            due = endsAt;
        }

        TrialEndsAt = start;
        NextRenewalAt = start;
        TrialPaymentDueAt = due;
        TrialStatus = Enums.TrialStatus.AwaitingPayment;
    }

    /// <summary>
    /// Announces a converted trial with <see cref="TrialConvertedEvent"/>, which mails the client. Called once the
    /// invoice of the first paid period exists, so the mail never asks for an invoice Billing refused to raise.
    /// </summary>
    /// <param name="now">The current moment (UTC), read by the caller.</param>
    /// <returns>
    /// <see langword="true"/> when the event was raised; <see langword="false"/> (and nothing happens) unless the trial
    /// is awaiting payment or already converted to paid (an invoice covered by credit completes it at once).
    /// </returns>
    public bool AnnounceTrialConversion(DateTimeOffset now)
    {
        if (TrialStatus is not (Enums.TrialStatus.AwaitingPayment or Enums.TrialStatus.ConvertedToPaid)
            || TrialEndsAt is not { } start || TrialPaymentDueAt is not { } due)
        {
            return false;
        }

        AddDomainEvent(new TrialConvertedEvent(Id, ClientId, start, due, now));
        return true;
    }

    /// <summary>Marks a converted trial as paid: <see cref="Enums.TrialStatus.AwaitingPayment"/> becomes <see cref="Enums.TrialStatus.ConvertedToPaid"/>.</summary>
    /// <returns><see langword="true"/> when the status changed; <see langword="false"/> (and nothing happens) in any other state.</returns>
    public bool CompleteTrialConversion()
    {
        if (TrialStatus != Enums.TrialStatus.AwaitingPayment)
        {
            return false;
        }

        TrialStatus = Enums.TrialStatus.ConvertedToPaid;
        return true;
    }

    /// <summary>
    /// Finds the reminder due now: the smallest reminder day that is not below the days left, so a day
    /// that was missed is not sent late once a smaller one is due.
    /// </summary>
    /// <param name="now">The current moment (UTC), read by the caller.</param>
    /// <returns>The reminder day, or <see langword="null"/> when the trial is not Active, has ended, or no reminder day applies yet.</returns>
    public int? DueTrialReminder(DateTimeOffset now)
    {
        if (Status is not ServiceStatus.Active || TrialStatus != Enums.TrialStatus.Active
            || TrialEndsAt is not { } endsAt || endsAt <= now)
        {
            return null;
        }

        var daysLeft = TrialDaysLeft(now) ?? 0;
        int? due = null;
        foreach (var day in ProductTrial.ParseReminderDays(TrialReminderDays))
        {
            if (day >= daysLeft && (due is null || day < due))
            {
                due = day;
            }
        }

        return due;
    }

    /// <summary>
    /// Creates a service in the state another billing system already has it in, raising no domain
    /// event: the client was welcomed and the hosting account set up, suspended or removed there,
    /// so neither the welcome mail nor a panel call may follow from the import.
    /// </summary>
    /// <param name="import">The imported service's state.</param>
    /// <returns>The imported <see cref="ClientService"/>, not yet saved.</returns>
    public static ClientService Import(ServiceImport import)
    {
        ArgumentNullException.ThrowIfNull(import);

        var svc = new ClientService
        {
            ClientId = import.ClientId,
            ProductId = import.ProductId,
            BillingCycle = import.BillingCycle,
            Status = import.Status,
            CreatedAt = import.RegisteredAt,
            ExternalId = string.IsNullOrWhiteSpace(import.ExternalId) ? null : import.ExternalId,
            LocationId = string.IsNullOrWhiteSpace(import.LocationId) ? null : import.LocationId,
        };

        // A pending service has not started a billing period yet, as with Activate.
        if (import.Status is not ServiceStatus.Pending)
        {
            svc.NextRenewalAt = RenewalPeriod.EndOf(import.RegisteredAt, import.BillingCycle, import.RegisteredAt.Day);
        }

        if (import.Status is ServiceStatus.Suspended)
        {
            svc.SuspendedAt = import.StatusChangedAt;
            svc.SuspensionSource = import.SuspensionSource;
        }
        else if (import.Status is ServiceStatus.Terminated)
        {
            svc.TerminatedAt = import.StatusChangedAt;
        }

        svc.RecordHostingAccount(import.HostingAccount);
        return svc;
    }

    /// <summary>Moves the creation date to the moment the service was really ordered, for services seeded from history.</summary>
    /// <param name="createdAt">The moment the service was ordered (UTC).</param>
    public void Backdate(DateTimeOffset createdAt) => CreatedAt = createdAt;

    /// <summary>
    /// Marks the service as active after successful provisioning.
    /// Sets the provisioning reference and calculates the first renewal date.
    /// </summary>
    /// <param name="provisioningRef">External reference from the provisioning provider.</param>
    /// <param name="billingAnchor">The moment the billing period starts from (UTC): the activation moment for a provisioned service, or the registration date of an imported one.</param>
    /// <param name="now">The current moment (UTC), read by the caller; stamped on the domain event.</param>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ServicesErrors.ServiceNotPending"/> when the service is not in Pending status.
    /// </exception>
    public void Activate(string provisioningRef, DateTimeOffset billingAnchor, DateTimeOffset now)
    {
        StartBilling(billingAnchor);
        ProvisioningRef = provisioningRef;

        AddDomainEvent(new ServiceProvisionedEvent(Id, ClientId, provisioningRef, now));
    }

    /// <summary>
    /// Activates a pending service of a digital product, which has no hosting account to provision: it turns
    /// Active and its first billing period starts, the same as <see cref="Activate"/>, but it gets no
    /// provisioning reference and no server, and raises no <see cref="ServiceProvisionedEvent"/>.
    /// </summary>
    /// <remarks>
    /// The provisioning event would send the client the hosting account mail, and nothing was set up on a
    /// panel. What a digital product delivers is told to fulfilment plugins by its paid invoice, not by
    /// this activation. The caller decides the product is digital; the service does not hold that fact.
    /// </remarks>
    /// <param name="billingAnchor">The moment the billing period starts from (UTC): the activation moment.</param>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ServicesErrors.ServiceNotPending"/> when the service is not in Pending status.
    /// </exception>
    public void ActivateDigital(DateTimeOffset billingAnchor)
    {
        StartBilling(billingAnchor);
    }

    /// <summary>
    /// The half of activation every pending service shares, provisioned or digital: refuses anything but
    /// Pending, turns the service Active and starts its first billing period from the anchor.
    /// </summary>
    /// <param name="billingAnchor">The moment the billing period starts from (UTC).</param>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ServicesErrors.ServiceNotPending"/> when the service is not in Pending status.
    /// </exception>
    private void StartBilling(DateTimeOffset billingAnchor)
    {
        if (Status is not ServiceStatus.Pending)
        {
            throw new DomainRuleException(
                ServicesErrors.ServiceNotPending,
                $"Cannot activate a service with status {Status}. Only Pending services can be activated.");
        }

        Status = ServiceStatus.Active;
        ProvisioningFailureCode = null;

        // A running trial is not billed for a period: its countdown starts now, with the activation, and the first renewal
        // is the end of the trial, which overrides a NextRenewalAt staff set earlier.
        if (TrialStatus is Enums.TrialStatus.Active)
        {
            TrialEndsAt = billingAnchor.AddDays(TrialDays);
            NextRenewalAt = TrialEndsAt;
            return;
        }

        // A service bought once has no period and so no renewal date.
        if (IsOneTime)
        {
            return;
        }

        // A renewal date already later than the first period's end (staff set it while the
        // service was pending) is kept, the same rule as ExtendRenewalTo.
        ExtendRenewalTo(RenewalPeriod.EndOf(billingAnchor, BillingCycle, billingAnchor.Day));
    }

    /// <summary>
    /// Records the server the account was provisioned on and activates the service, as one
    /// transition.
    /// </summary>
    /// <remarks>
    /// <see cref="ServerId"/> and activation change together. Every later operation on a live
    /// service, suspend, unsuspend, terminate, control-panel single sign-on, resolves its
    /// provisioning provider from <see cref="ServerId"/> and gives up silently when it is null,
    /// so a service that reached <see cref="ServiceStatus.Active"/> without a server can never be
    /// acted on again. Activating and assigning through two separate calls is what let that
    /// happen, which is why this is one method rather than a public setter.
    /// </remarks>
    /// <param name="serverId">Identifier of the server the hosting account now lives on.</param>
    /// <param name="provisioningRef">External reference from the provisioning provider.</param>
    /// <param name="billingAnchor">The moment the billing period starts from (UTC), passed on to <see cref="Activate"/>.</param>
    /// <param name="now">The current moment (UTC), read by the caller; stamped on the domain event.</param>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ServicesErrors.ServiceNotPending"/> when the service is not in Pending status.
    /// </exception>
    public void ActivateOn(int serverId, string provisioningRef, DateTimeOffset billingAnchor, DateTimeOffset now)
    {
        // Activate first: it is the guarded half, and a refused activation must leave the
        // server assignment untouched.
        Activate(provisioningRef, billingAnchor, now);
        ServerId = serverId;
    }

    /// <summary>
    /// Pins a pending service to the server it is about to be provisioned on. The caller saves the service before it calls the
    /// server's vendor or panel, so a retry after a lost answer goes back to the very same server (where the first attempt may have
    /// created the account, server or licence) instead of selecting another one and creating a second.
    /// </summary>
    /// <param name="serverId">The selected server.</param>
    /// <exception cref="DomainRuleException">Thrown when the service is not in Pending status.</exception>
    public void PinServer(int serverId)
    {
        if (Status is not ServiceStatus.Pending)
        {
            throw new DomainRuleException(
                ServicesErrors.ServiceNotPending,
                $"Cannot pin a server on a service with status {Status}. Only Pending services can be pinned.");
        }

        // An account an earlier create may have made lives on the earlier server, so it proves nothing on this one.
        if (ServerId != serverId)
        {
            AccountCreateSent = false;
        }

        ServerId = serverId;
    }

    /// <summary>
    /// Records whether a create sent for the service's stored username, domain and server may have made the account; see
    /// <see cref="AccountCreateSent"/>. Changing any of the three forgets it.
    /// </summary>
    /// <param name="sent"><see langword="true"/> once such a create is about to go out or was accepted; <see langword="false"/> when the panel said it made none.</param>
    /// <exception cref="DomainRuleException">Thrown when the service is not in Pending status.</exception>
    public void RecordAccountCreateSent(bool sent)
    {
        if (Status is not ServiceStatus.Pending)
        {
            throw new DomainRuleException(
                ServicesErrors.ServiceNotPending,
                $"Cannot record an account create on a service with status {Status}. Only Pending services are created.");
        }

        AccountCreateSent = sent;
    }

    /// <summary>Longest a recorded provisioning failure code may be.</summary>
    public const int ProvisioningFailureCodeMaxLength = 100;

    /// <summary>
    /// Records that provisioning the pending service failed for a reason only staff can cure (a refusal, a conflict, a missing
    /// product setting), so the automatic retry stops trying it. It stays Pending; a staff attempt may still provision it.
    /// </summary>
    /// <param name="errorCode">The failure's error code.</param>
    /// <exception cref="ArgumentException">The code is blank or longer than <see cref="ProvisioningFailureCodeMaxLength"/>.</exception>
    public void MarkProvisioningFailed(string errorCode)
    {
        if (string.IsNullOrWhiteSpace(errorCode) || errorCode.Length > ProvisioningFailureCodeMaxLength)
        {
            throw new ArgumentException("A failure code is not blank and not longer than the column.", nameof(errorCode));
        }

        ProvisioningFailureCode = errorCode;
    }

    /// <summary>
    /// Clears the recorded provisioning failure, for an attempt that failed for a reason a retry may cure, so the automatic retry
    /// takes the service up again.
    /// </summary>
    public void ClearProvisioningFailure() => ProvisioningFailureCode = null;

    /// <summary>
    /// Records the hosting account details a pending service will be provisioned with. Domain,
    /// username and password change together, because the panel account is created from all three.
    /// </summary>
    /// <param name="domain">The account's primary domain.</param>
    /// <param name="username">The account's username on the panel.</param>
    /// <param name="password">
    /// The account's password on the panel, or <see langword="null"/> for none. It is dropped while <see cref="SshKeyOnly"/> is
    /// set: a server that has no root password never has one stored.
    /// </param>
    /// <exception cref="DomainRuleException">Thrown when the service is not in Pending status.</exception>
    public void AssignHostingAccount(string domain, string username, string? password)
    {
        if (Status is not ServiceStatus.Pending)
        {
            throw new DomainRuleException(
                ServicesErrors.ServiceNotPending,
                $"Cannot set up a service with status {Status}. Only Pending services can be set up.");
        }

        // The earlier create was for another account: finding one under the new details proves nothing about it.
        if (!string.Equals(Domain, domain, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Username, username, StringComparison.OrdinalIgnoreCase))
        {
            AccountCreateSent = false;
        }

        Domain = domain;
        Username = username;
        Password = SshKeyOnly ? null : password;
    }

    /// <summary>
    /// Records that the platform gave the service's virtual server no root password: root logs in only with the SSH key of the
    /// create. Any password the service holds is dropped, and none is stored afterwards, so the host can neither show nor offer a
    /// reset of a password that does not exist.
    /// </summary>
    public void MarkSshKeyOnly()
    {
        SshKeyOnly = true;
        Password = null;
    }

    /// <summary>
    /// Records that the service's virtual server has a root password again, after a rebuild the platform answered with one. The
    /// host still stores no root password for it: the one the rebuild set is shown to the client once.
    /// </summary>
    public void ClearSshKeyOnly()
    {
        SshKeyOnly = false;
    }

    /// <summary>
    /// Suspends the service and raises <see cref="ClientServiceSuspendedEvent"/>
    /// and <see cref="ServiceSuspendedEvent"/>.
    /// </summary>
    /// <param name="now">The current moment (UTC), read by the caller; becomes <see cref="SuspendedAt"/> and is stamped on the domain events.</param>
    /// <param name="reason">
    /// Human-readable reason for the suspension, or <see langword="null"/> when none is given.
    /// </param>
    /// <param name="hostingAlreadyUpdated">
    /// The caller has already suspended the hosting account itself (and answered its failure), so
    /// <see cref="ServiceSuspendedEvent"/>, the request for the panel to do it, is not raised
    /// and the account is not suspended a second time.
    /// </param>
    /// <param name="source">Why it is suspended; decides whether a later payment may lift it.</param>
    /// <exception cref="DomainRuleException">Thrown when the service is not in Active status.</exception>
    public void Suspend(
        DateTimeOffset now,
        string? reason = null,
        bool hostingAlreadyUpdated = false,
        SuspensionSource source = Enums.SuspensionSource.Manual)
    {
        if (!CanSuspend)
        {
            throw new DomainRuleException(
                ServicesErrors.ServiceNotActive,
                $"Cannot suspend a service with status {Status}. Only Active services can be suspended.");
        }

        Status = ServiceStatus.Suspended;
        SuspendedAt = now;
        SuspensionSource = source;
        AddDomainEvent(new ClientServiceSuspendedEvent(Id, ClientId, now));
        if (!hostingAlreadyUpdated)
        {
            AddDomainEvent(new ServiceSuspendedEvent(Id, ClientId, reason, now));
        }
    }

    /// <summary>
    /// Terminates the service and raises <see cref="ClientServiceTerminatedEvent"/>
    /// and <see cref="ServiceTerminatedEvent"/>. A running free trial is marked terminated and raises
    /// <see cref="TrialEndedEvent"/> with the earlier of its end and <paramref name="now"/> as the end date.
    /// </summary>
    /// <param name="now">The current moment (UTC), read by the caller; becomes <see cref="TerminatedAt"/> and is stamped on the domain events.</param>
    /// <param name="reason">
    /// Human-readable reason for the termination, or <see langword="null"/> when none is given.
    /// </param>
    /// <param name="hostingAlreadyUpdated">
    /// The caller has already terminated the hosting account itself, so
    /// <see cref="ServiceTerminatedEvent"/> is not raised and the account is not terminated twice.
    /// </param>
    /// <param name="platformRemovalScheduledAt">
    /// When the platform removes the virtual server it kept after the terminate, or <see langword="null"/> when it is gone;
    /// becomes <see cref="PlatformRemovalScheduledAt"/>.
    /// </param>
    /// <exception cref="DomainRuleException">Thrown when the service is already terminated.</exception>
    public void Terminate(
        DateTimeOffset now, string? reason = null, bool hostingAlreadyUpdated = false, DateTimeOffset? platformRemovalScheduledAt = null)
    {
        if (!CanTerminate)
        {
            throw new DomainRuleException(ServicesErrors.ServiceTerminateNotAllowed, "Service is already terminated.");
        }

        Status = ServiceStatus.Terminated;
        TerminatedAt = now;
        PlatformRemovalScheduledAt = platformRemovalScheduledAt;
        AddDomainEvent(new ClientServiceTerminatedEvent(Id, ClientId, now));
        if (IsTrialRunning)
        {
            // An early termination ends the trial now, so the mail never names an end still to come.
            var endedAt = TrialEndsAt is { } endsAt && endsAt < now ? endsAt : now;
            TrialStatus = Enums.TrialStatus.Terminated;
            AddDomainEvent(new TrialEndedEvent(Id, ClientId, endedAt, now));
        }

        if (!hostingAlreadyUpdated)
        {
            AddDomainEvent(new ServiceTerminatedEvent(Id, ClientId, reason, now));
        }
    }

    /// <summary>
    /// Re-activates a previously suspended service, restoring it to active status.
    /// </summary>
    /// <param name="now">The current moment (UTC), read by the caller; stamped on the domain event.</param>
    /// <param name="hostingAlreadyUpdated">
    /// The caller has already unsuspended the hosting account itself, so
    /// <see cref="Provisioning.Events.ServiceUnsuspendedEvent"/> is not raised and the account is not
    /// unsuspended twice.
    /// </param>
    /// <exception cref="DomainRuleException">Thrown when the service is not in Suspended status.</exception>
    public void Unsuspend(DateTimeOffset now, bool hostingAlreadyUpdated = false)
    {
        if (!CanUnsuspend)
        {
            throw new DomainRuleException(
                ServicesErrors.ServiceNotSuspended,
                $"Cannot unsuspend a service with status {Status}. Only Suspended services can be unsuspended.");
        }

        Status = ServiceStatus.Active;
        SuspendedAt = null;
        SuspensionSource = null;
        AddDomainEvent(new ClientServiceUnsuspendedEvent(Id, ClientId, now));
        if (!hostingAlreadyUpdated)
        {
            AddDomainEvent(new Provisioning.Events.ServiceUnsuspendedEvent(Id, ClientId, now));
        }
    }

    /// <summary>
    /// Records that the period ending at <paramref name="periodEnd"/> is paid: the renewal date
    /// becomes the later of its current value and <paramref name="periodEnd"/>. Never moves a date
    /// back, so a replayed payment or a date staff already pushed further is left alone.
    /// </summary>
    /// <param name="periodEnd">End of the paid period.</param>
    public void ExtendRenewalTo(DateTimeOffset periodEnd)
    {
        if (NextRenewalAt is null || periodEnd > NextRenewalAt)
        {
            NextRenewalAt = periodEnd;
        }
    }

    /// <summary>
    /// Replaces what the service is billed: cycle, quantity, both amounts, the next renewal date and the
    /// payment references, as one change. While a free trial is running (<see cref="IsTrialRunning"/>) the next
    /// renewal date stays as it is: the trial's end and its conversion invoice are found by it.
    /// </summary>
    /// <param name="terms">The new billing terms.</param>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ServicesErrors.ServiceTrialDueDateFixed"/> when the trial is running and the terms name another
    /// next renewal date (another UTC day; see <see cref="MayTakeNextRenewalAt"/>).
    /// Thrown with <see cref="ServicesErrors.ServiceOneTimeNeverRenews"/> when the service was bought once and the terms carry
    /// a recurring amount or a renewal date.
    /// </exception>
    public void ChangeBillingTerms(ServiceBillingTerms terms)
    {
        ArgumentNullException.ThrowIfNull(terms);
        if (!MayTakeNextRenewalAt(terms.NextRenewalAt))
        {
            throw new DomainRuleException(
                ServicesErrors.ServiceTrialDueDateFixed, "The next due date of a service in a running free trial cannot be changed.");
        }

        if (IsOneTime && (terms.RecurringAmount != 0m || terms.NextRenewalAt is not null))
        {
            throw OneTimeNeverRenews();
        }

        BillingCycle = terms.BillingCycle;
        Quantity = terms.Quantity;
        FirstPaymentAmount = terms.FirstPaymentAmount;
        RecurringAmount = terms.RecurringAmount;

        // A running trial keeps its exact due date (a time of day as well): the form sends the same date back without it.
        if (!IsTrialRunning)
        {
            NextRenewalAt = terms.NextRenewalAt;
        }

        PaymentMethod = terms.PaymentMethod;
        PromotionCode = terms.PromotionCode;
        SubscriptionId = terms.SubscriptionId;
    }

    /// <summary>
    /// Whether the billing terms may carry <paramref name="nextRenewalAt"/>: always, unless a free trial is running, whose
    /// due date is fixed (its conversion invoice is found by it). A running trial accepts the same UTC date, since the
    /// staff form sends the date without the time of day.
    /// </summary>
    /// <param name="nextRenewalAt">The next renewal date the terms carry.</param>
    /// <returns><see langword="true"/> when <see cref="ChangeBillingTerms"/> accepts the date.</returns>
    public bool MayTakeNextRenewalAt(DateTimeOffset? nextRenewalAt) =>
        !IsTrialRunning || nextRenewalAt?.UtcDateTime.Date == NextRenewalAt?.UtcDateTime.Date;

    /// <summary>Moves the service to another product of the catalogue.</summary>
    /// <param name="productId">FK to the product the service is now of.</param>
    public void ChangeProduct(int productId) => ProductId = productId;

    /// <summary>Refuses switching automatic billing on for a service bought once.</summary>
    /// <param name="autoRenew">Whether automatic billing is to be on.</param>
    /// <exception cref="DomainRuleException">Thrown with <see cref="ServicesErrors.ServiceOneTimeNeverRenews"/>.</exception>
    private void RefuseRenewalOfOneTime(bool autoRenew)
    {
        if (IsOneTime && autoRenew)
        {
            throw OneTimeNeverRenews();
        }
    }

    /// <summary>The refusal of anything that would make a service bought once renew.</summary>
    /// <returns>The exception to throw.</returns>
    private static DomainRuleException OneTimeNeverRenews() =>
        new(ServicesErrors.ServiceOneTimeNeverRenews, "A service bought once never renews.");

    /// <summary>
    /// Moves an active service to another plan and bills it at the new plan's price from the next renewal on.
    /// The cycle, the renewal date and the hosting account stay as they are: the prorated difference for the rest of
    /// the current cycle is settled separately (<see cref="ServicePlanChangeProration"/>).
    /// </summary>
    /// <remarks>
    /// The options the service runs with are replaced by <paramref name="options"/>: the ones the new plan offers too,
    /// re-priced at its prices (<see cref="ServiceOptionCarryOver"/>); the others are dropped.
    /// </remarks>
    /// <param name="productId">FK to the product the service moves to.</param>
    /// <param name="recurringAmount">
    /// The new plan's price per cycle plus the carried options' amounts, in the client's billing currency; never negative.
    /// </param>
    /// <param name="options">The options carried over to the new plan, whose amounts <paramref name="recurringAmount"/> includes; empty for none.</param>
    /// <exception cref="DomainRuleException">
    /// The service is not Active, or (<see cref="ProductsErrors.ProductOptionAnswerInvalid"/>) the options add up to more
    /// than <paramref name="recurringAmount"/> or answer one group twice.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="recurringAmount"/> is negative.</exception>
    public void ChangePlan(int productId, decimal recurringAmount, IReadOnlyList<ServiceOptionTerms> options)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recurringAmount);
        ArgumentNullException.ThrowIfNull(options);
        if (Status is not ServiceStatus.Active)
        {
            throw new DomainRuleException(
                ServicesErrors.ServicePlanChangeNotActive, $"Cannot change the plan of a service with status {Status}.");
        }

        if (options.Sum(o => o.RecurringAmount) > recurringAmount
            || options.Select(o => o.ProductOptionGroupId).Distinct().Count() != options.Count)
        {
            throw new DomainRuleException(
                ProductsErrors.ProductOptionAnswerInvalid,
                "The carried options do not fit the new recurring amount, or answer one group twice.");
        }

        ProductId = productId;
        RecurringAmount = recurringAmount;
        _options.Clear();
        _options.AddRange(options.Select(ServiceOption.Create));
    }

    /// <summary>
    /// Records the hosting account the service lives on as staff see it on the panel: server, domain,
    /// panel reference, dedicated address and credentials. Unlike <see cref="AssignHostingAccount"/>,
    /// which prepares a pending service for provisioning, this corrects the record of an account in
    /// any status and creates nothing on the panel.
    /// </summary>
    /// <param name="account">The hosting account details.</param>
    public void RecordHostingAccount(ServiceHostingAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);

        ServerId = account.ServerId;
        Domain = account.Domain;
        ProvisioningRef = account.ProvisioningRef;
        DedicatedIp = account.DedicatedIp;
        Username = account.Username;
        Password = SshKeyOnly ? null : account.Password;
    }

    /// <summary>
    /// Records the IP address the panel reports for the service's hosting account. It writes the same address staff can
    /// correct by hand in <see cref="RecordHostingAccount"/>, and nothing else of the account.
    /// </summary>
    /// <param name="ipAddress">The address, in text form, as it is to be shown.</param>
    public void RecordAssignedIp(string? ipAddress)
    {
        DedicatedIp = ipAddress;
    }

    /// <summary>Longest a licence binding may be: a host name's limit, which is longer than any address.</summary>
    public const int LicenceBindingMaxLength = 253;

    /// <summary>Longest the host's licence reference may be.</summary>
    public const int LicenceReferenceMaxLength = 64;

    /// <summary>
    /// Stores the address a licence service is bound to, already normalised by the caller with the shared validator. Set when the
    /// service is ordered and again after the vendor accepted a rebind.
    /// </summary>
    /// <param name="binding">The normalised IP address or host name.</param>
    /// <exception cref="ArgumentException">The binding is blank or longer than <see cref="LicenceBindingMaxLength"/>.</exception>
    public void RecordLicenceBinding(string binding)
    {
        if (string.IsNullOrWhiteSpace(binding) || binding.Length > LicenceBindingMaxLength)
        {
            throw new ArgumentException("A licence binding is not blank and not longer than a host name.", nameof(binding));
        }

        LicenceBinding = binding;
    }

    /// <summary>
    /// Returns the licence's stable reference, creating and keeping it on the first call. The caller saves the service before it calls the
    /// vendor, so every retry sends the very same reference.
    /// </summary>
    /// <returns>The reference: an opaque, non-secret token the vendor may store as a note.</returns>
    public string EnsureLicenceReference()
    {
        LicenceReference ??= $"hp-{Id}-{Guid.NewGuid():N}";
        return LicenceReference;
    }

    /// <summary>Stores the vendor's reference for the licence after a rebind answered a new one.</summary>
    /// <param name="provisioningRef">The reference the vendor answered.</param>
    public void RecordLicenceProvisioningRef(string provisioningRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provisioningRef);
        ProvisioningRef = provisioningRef;
    }

    /// <summary>
    /// Switches the automatic billing of the service on or off without touching the rest of its automation
    /// settings (the suspension hold and the end-of-cycle termination).
    /// </summary>
    /// <param name="value">Whether the billing runs look after the service; see <see cref="AutoRenew"/>.</param>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ServicesErrors.ServiceOneTimeNeverRenews"/> when it is switched on for a service bought once.
    /// </exception>
    public void SetAutoRenew(bool value)
    {
        RefuseRenewalOfOneTime(value);
        AutoRenew = value;
    }

    /// <summary>
    /// Sets how the billing runs treat the service: whether they look after it at all, whether the
    /// overdue suspension is held off (and until when), and whether the service ends with its current
    /// cycle (and why).
    /// </summary>
    /// <param name="autoRenew">Whether the billing runs look after the service; see <see cref="AutoRenew"/>.</param>
    /// <param name="overrideAutoSuspend">Whether the overdue suspension is held off.</param>
    /// <param name="suspendUntil">Date the hold lasts until, or <see langword="null"/> for no end; only with <paramref name="overrideAutoSuspend"/>.</param>
    /// <param name="autoTerminateEndOfCycle">Whether the service is terminated when its current cycle ends.</param>
    /// <param name="autoTerminateReason">Why it ends, or <see langword="null"/>; only with <paramref name="autoTerminateEndOfCycle"/>.</param>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ServicesErrors.ServiceAutomationInconsistent"/> when a hold date is given
    /// without the hold, or a termination reason without the termination.
    /// </exception>
    public void ConfigureAutomation(
        bool autoRenew, bool overrideAutoSuspend, DateTimeOffset? suspendUntil, bool autoTerminateEndOfCycle, string? autoTerminateReason)
    {
        RefuseRenewalOfOneTime(autoRenew);

        if ((!overrideAutoSuspend && suspendUntil is not null) || (!autoTerminateEndOfCycle && autoTerminateReason is not null))
        {
            throw new DomainRuleException(
                ServicesErrors.ServiceAutomationInconsistent,
                "A hold date needs the suspension hold, and a termination reason needs the end-of-cycle termination.");
        }

        AutoRenew = autoRenew;
        OverrideAutoSuspend = overrideAutoSuspend;
        SuspendUntil = suspendUntil;
        AutoTerminateEndOfCycle = autoTerminateEndOfCycle;
        AutoTerminateReason = autoTerminateReason;
    }

    /// <summary>Replaces the internal notes staff keep on the service.</summary>
    /// <param name="notes">The notes, or <see langword="null"/> to clear them.</param>
    public void UpdateAdminNotes(string? notes) => AdminNotes = notes;

    /// <summary>
    /// Records that an SSH key is being added, in the same save as the key. Two adds of one service then both write this
    /// row, and the second save fails with a concurrency conflict instead of passing the key limit unseen.
    /// </summary>
    public void RecordSshKeyAdded()
    {
        SshKeyRevision++;
    }

    /// <summary>
    /// Records that a website or database is being added or removed, in the same save as the resource. Two changes of one
    /// service then both write this row, and the second save fails with a concurrency conflict instead of passing the
    /// per-service limit unseen.
    /// </summary>
    public void RecordHostingResourceChanged()
    {
        HostingResourceRevision++;
    }

    /// <summary>
    /// Corrects the recorded termination date of a terminated service, for a termination that really
    /// happened on another day than the one it was recorded on.
    /// </summary>
    /// <param name="terminatedAt">The moment the service really ended (UTC).</param>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ServicesErrors.ServiceNotTerminated"/> when the service is not terminated.
    /// </exception>
    public void CorrectTerminationDate(DateTimeOffset terminatedAt)
    {
        if (Status is not ServiceStatus.Terminated)
        {
            throw new DomainRuleException(
                ServicesErrors.ServiceNotTerminated,
                $"Cannot correct the termination date of a service with status {Status}. Only Terminated services have one.");
        }

        TerminatedAt = terminatedAt;
    }
}
