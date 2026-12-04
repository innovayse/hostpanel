using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Orders.Enums;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Orders;

/// <summary>
/// Represents a single line item within an <see cref="Order"/>.
/// Snapshots the product name and price at order time so price changes
/// after ordering do not affect existing orders.
/// </summary>
public sealed class OrderItem : BaseEntity
{
    /// <summary>Longest error code the fulfilment error code column holds.</summary>
    public const int FulfilmentErrorCodeMaxLength = 100;

    /// <summary>Backing list for the configurable options chosen on the line.</summary>
    private readonly List<OrderItemOption> _options = [];

    /// <summary>Gets the FK to the parent order.</summary>
    public int OrderId { get; private set; }

    /// <summary>Gets the FK to the ordered product.</summary>
    public int ProductId { get; private set; }

    /// <summary>Gets the product name snapshot at order time.</summary>
    public string ProductName { get; private set; } = string.Empty;

    /// <summary>Gets the selected billing cycle.</summary>
    public BillingCycle BillingCycle { get; private set; }

    /// <summary>Gets the optional domain name for hosting products.</summary>
    public string? Domain { get; private set; }

    /// <summary>Gets the optional hostname for VPS/server products.</summary>
    public string? Hostname { get; private set; }

    /// <summary>
    /// Gets the id of the location the line's virtual server is created in, as the platform's location catalogue lists it, or
    /// <see langword="null"/> for the platform's default. Resolved against the product's allowed set when the order is placed.
    /// </summary>
    public string? LocationId { get; private set; }

    /// <summary>
    /// Gets the IP address or host name a licence line is bound to, normalised by the shared validator when the order is placed, or
    /// <see langword="null"/> for any other line.
    /// </summary>
    public string? LicenceBinding { get; private set; }

    /// <summary>
    /// Gets the canonical SSH public key (see <see cref="Ssh.SshPublicKey.Canonical"/>) the line's virtual server is created with, or
    /// <see langword="null"/> for none. A public key is not a secret. Checked against the product's platform when the order is placed.
    /// </summary>
    public string? SshPublicKey { get; private set; }

    /// <summary>Gets the domain action this line performs. Null for hosting items.</summary>
    public DomainAction? DomainAction { get; private set; }

    /// <summary>Gets the EPP/authorization code for domain transfers. Null for registrations.</summary>
    public string? EppCode { get; private set; }

    /// <summary>Gets the domain registration or transfer period in years. Null for hosting items.</summary>
    public int? Years { get; private set; }

    /// <summary>
    /// Gets the stored form of <see cref="ExtendedAttributes"/>, a JSON object, or <see langword="null"/> when the line carries
    /// none. The column is encrypted (see <c>ProtectedColumns</c>), because the values can be personal data.
    /// </summary>
    public string? ExtendedAttributesJson { get; private set; }

    /// <summary>
    /// Gets the extra values the registry asks for, taken at checkout and handed to the registrar plugin when the line registers
    /// or transfers the domain. Empty for every other line.
    /// </summary>
    public DomainExtendedAttributes ExtendedAttributes => DomainExtendedAttributes.Parse(ExtendedAttributesJson);

    /// <summary>Gets the first payment amount snapshot at order time.</summary>
    public decimal FirstPaymentAmount { get; private set; }

    /// <summary>Gets the recurring charge amount snapshot at order time.</summary>
    public decimal RecurringAmount { get; private set; }

    /// <summary>
    /// Gets the configurable options chosen on the line, in the order they were chosen. Their amounts are already part
    /// of <see cref="FirstPaymentAmount"/> and <see cref="RecurringAmount"/>.
    /// </summary>
    public IReadOnlyList<OrderItemOption> Options => _options.AsReadOnly();

    /// <summary>Gets the current lifecycle status of this item.</summary>
    public OrderItemStatus Status { get; private set; }

    /// <summary>Gets where fulfilling this line stands: what its acceptance or the last retry made of it.</summary>
    public OrderItemFulfilmentState FulfilmentState { get; private set; }

    /// <summary>
    /// Gets the code the last failed attempt ended with, or <see langword="null"/> when the line did not
    /// fail or the refusing use case gave none. Cleared when a later attempt succeeds.
    /// </summary>
    public string? FulfilmentErrorCode { get; private set; }

    /// <summary>Gets how many times fulfilling this line has been attempted, the first run included.</summary>
    public int FulfilmentAttempts { get; private set; }

    /// <summary>
    /// Gets when the last attempt started or ended, or when the line's refund began, or <see langword="null"/> before the
    /// first attempt. A claim's lease and a running refund's lease both count from it.
    /// </summary>
    public DateTimeOffset? LastFulfilmentAttemptAt { get; private set; }

    /// <summary>Gets whether the line failed and no money was given back for it, so staff may retry it.</summary>
    public bool IsFailed => FulfilmentState is OrderItemFulfilmentState.Failed;

    /// <summary>
    /// Gets whether the line still keeps its order from being complete: it failed, a retry is running it, or its
    /// refund is under way or only partly done. Refunded, fulfilled and never-run lines do not.
    /// </summary>
    public bool KeepsOrderIncomplete => FulfilmentState is OrderItemFulfilmentState.Failed
        or OrderItemFulfilmentState.InProgress
        or OrderItemFulfilmentState.Refunding
        or OrderItemFulfilmentState.PartiallyRefunded;

    /// <summary>Gets whether a refund of the line is under way, so only its settlement may change the line.</summary>
    public bool IsBeingRefunded => FulfilmentState is OrderItemFulfilmentState.Refunding;

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private OrderItem() { }

    /// <summary>
    /// Tells whether a line can be closed as refunded by hand: a failed line whose cost staff gave back themselves, one
    /// whose refund stopped part way (<see cref="OrderItemFulfilmentState.PartiallyRefunded"/>), and one whose refund is
    /// stuck (<see cref="OrderItemFulfilmentState.Refunding"/> for longer than the lease). A refund still inside its lease may
    /// be giving the money back right now, so closing it by hand could have the cost refunded twice.
    /// </summary>
    /// <param name="state">The line's fulfilment state.</param>
    /// <param name="lastAttemptAt">When the line's refund began (its last stamp), or <see langword="null"/>.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="lease">How long a running refund is respected; the same lease a retry's claim has.</param>
    /// <returns><see langword="true"/> for a failed or partly refunded line, and a refunding one past its lease.</returns>
    public static bool IsClosableByHand(OrderItemFulfilmentState state, DateTimeOffset? lastAttemptAt, DateTimeOffset now, TimeSpan lease)
    {
        return state switch
        {
            OrderItemFulfilmentState.Failed or OrderItemFulfilmentState.PartiallyRefunded => true,
            OrderItemFulfilmentState.Refunding => !IsRefundRunning(state, lastAttemptAt, now, lease),
            _ => false,
        };
    }

    /// <summary>
    /// Tells whether a line's refund may still be running: it is refunding and began less than the lease ago. A line with no
    /// stamp has no refund start to count from, so it is taken as stuck.
    /// </summary>
    /// <param name="state">The line's fulfilment state.</param>
    /// <param name="lastAttemptAt">When the line's refund began, or <see langword="null"/>.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="lease">How long a running refund is respected.</param>
    /// <returns><see langword="true"/> when the refund is inside its lease.</returns>
    public static bool IsRefundRunning(OrderItemFulfilmentState state, DateTimeOffset? lastAttemptAt, DateTimeOffset now, TimeSpan lease)
    {
        return state is OrderItemFulfilmentState.Refunding
            && lastAttemptAt is { } startedAt
            && startedAt + lease > now;
    }

    /// <summary>Tells whether staff can close this line as refunded by hand now: see <see cref="IsClosableByHand"/>.</summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="lease">How long a running refund is respected.</param>
    /// <returns><see langword="true"/> when the line may be closed by hand.</returns>
    internal bool CanCloseRefund(DateTimeOffset now, TimeSpan lease)
    {
        return IsClosableByHand(FulfilmentState, LastFulfilmentAttemptAt, now, lease);
    }

    /// <summary>Tells whether this line's refund may still be running: see <see cref="IsRefundRunning"/>.</summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="lease">How long a running refund is respected.</param>
    /// <returns><see langword="true"/> when the refund is inside its lease.</returns>
    internal bool HasRunningRefund(DateTimeOffset now, TimeSpan lease)
    {
        return IsRefundRunning(FulfilmentState, LastFulfilmentAttemptAt, now, lease);
    }

    /// <summary>
    /// Creates a new pending order item with snapshotted product data and optional domain registration fields.
    /// </summary>
    /// <param name="productId">FK to the product.</param>
    /// <param name="productName">Product name at order time.</param>
    /// <param name="billingCycle">The billing cycle.</param>
    /// <param name="firstPaymentAmount">First payment amount.</param>
    /// <param name="recurringAmount">Recurring charge amount.</param>
    /// <param name="domain">Optional domain name.</param>
    /// <param name="hostname">Optional hostname.</param>
    /// <param name="domainAction">The domain action. Null for hosting.</param>
    /// <param name="eppCode">EPP authorization code for transfers.</param>
    /// <param name="years">Registration period in years for domain items.</param>
    /// <param name="extendedAttributes">The registry's extra values for a domain registration or transfer; <see langword="null"/> for none.</param>
    /// <param name="options">
    /// The configurable options chosen on a product line, priced; <see langword="null"/> or empty for none. Their
    /// recurring amounts are added to both amounts and their setup amounts to the first payment, so
    /// <paramref name="firstPaymentAmount"/> and <paramref name="recurringAmount"/> are the product's alone.
    /// </param>
    /// <param name="locationId">The location the line's virtual server is created in; <see langword="null"/> for the platform's default.</param>
    /// <param name="licenceBinding">The IP address or host name a licence line's licence is bound to, already normalised; <see langword="null"/> for none.</param>
    /// <param name="sshPublicKey">The SSH public key the line's virtual server is created with, kept in its canonical form; <see langword="null"/> for none.</param>
    /// <returns>A new pending <see cref="OrderItem"/>.</returns>
    /// <exception cref="DomainRuleException">Options, a location or an SSH key were given on a domain line, or the key is not a valid public key.</exception>
    internal static OrderItem Create(
        int productId,
        string productName,
        BillingCycle billingCycle,
        decimal firstPaymentAmount,
        decimal recurringAmount,
        string? domain,
        string? hostname,
        DomainAction? domainAction = null,
        string? eppCode = null,
        int? years = null,
        DomainExtendedAttributes? extendedAttributes = null,
        IReadOnlyList<OrderOptionLine>? options = null,
        string? locationId = null,
        string? licenceBinding = null,
        string? sshPublicKey = null)
    {
        var chosen = options ?? [];
        if (domainAction is not null && chosen.Count > 0)
        {
            throw new DomainRuleException(
                ProductsErrors.ProductOptionAnswerInvalid, "A domain line carries no product options.");
        }

        var location = string.IsNullOrWhiteSpace(locationId) ? null : locationId;
        if (domainAction is not null && location is not null)
        {
            throw new DomainRuleException(ProductsErrors.ProductLocationInvalid, "A domain line has no server location.");
        }

        if (location?.Length > Product.LocationIdMaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(locationId), "The location id is longer than a line keeps.");
        }

        var key = CanonicalSshKey(sshPublicKey);
        if (domainAction is not null && key is not null)
        {
            throw new DomainRuleException(ProductsErrors.ProductSshKeyInvalid, "A domain line has no server SSH key.");
        }

        var item = new OrderItem
        {
            ProductId = productId,
            ProductName = productName,
            BillingCycle = billingCycle,
            FirstPaymentAmount = firstPaymentAmount + chosen.Sum(o => o.Charge.Recurring + o.Charge.Setup),
            RecurringAmount = recurringAmount + chosen.Sum(o => o.Charge.Recurring),
            Domain = domain,
            Hostname = hostname,
            LocationId = location,
            LicenceBinding = string.IsNullOrWhiteSpace(licenceBinding) ? null : licenceBinding,
            SshPublicKey = key,
            DomainAction = domainAction,
            EppCode = eppCode,
            Years = years,
            ExtendedAttributesJson = extendedAttributes?.Serialize(),
            Status = OrderItemStatus.Pending,
        };
        item._options.AddRange(chosen.Select(o => OrderItemOption.Create(o.Choice, o.Charge)));
        return item;
    }

    /// <summary>Reduces a pasted SSH public key to its canonical line, so only a valid key is ever kept.</summary>
    /// <param name="input">The key as given, or <see langword="null"/> or blank for none.</param>
    /// <returns>The canonical line, or <see langword="null"/> when none was given.</returns>
    /// <exception cref="DomainRuleException">The input is not a valid public key, or is a private key.</exception>
    private static string? CanonicalSshKey(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        return Ssh.SshPublicKey.TryParse(input, out var parsed, out _) && parsed is not null
            ? parsed.Canonical
            : throw new DomainRuleException(ProductsErrors.ProductSshKeyInvalid, "The SSH public key is not a valid public key.");
    }

    /// <summary>Marks this item as fulfilled.</summary>
    internal void MarkActive() => Status = OrderItemStatus.Active;

    /// <summary>
    /// Tells whether a retry may claim this line now: it failed, or a retry claimed it so long ago that
    /// the claim is taken for a run that died before recording its outcome.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="lease">
    /// How long a retry's claim is respected. A retry runs one registrar or provisioning call, so a claim older than
    /// this belongs to a run that died, and the line may be claimed again.
    /// </param>
    /// <returns><see langword="true"/> when the line may be claimed for a retry.</returns>
    internal bool CanBeRetried(DateTimeOffset now, TimeSpan lease)
    {
        return CanBeRetried(FulfilmentState, LastFulfilmentAttemptAt, now, lease);
    }

    /// <summary>The retry rule of a line over its values alone; see <see cref="CanBeRetried(DateTimeOffset, TimeSpan)"/>.</summary>
    /// <param name="state">The line's fulfilment state.</param>
    /// <param name="lastAttemptAt">When the line's attempt was claimed or its action last started.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="lease">How long a claim is respected.</param>
    /// <returns><see langword="true"/> when the line may be claimed for a retry.</returns>
    internal static bool CanBeRetried(OrderItemFulfilmentState state, DateTimeOffset? lastAttemptAt, DateTimeOffset now, TimeSpan lease)
    {
        return state switch
        {
            OrderItemFulfilmentState.Failed => true,
            OrderItemFulfilmentState.InProgress => lastAttemptAt is { } startedAt && startedAt + lease <= now,
            _ => false,
        };
    }

    /// <summary>
    /// Stamps the moment the claiming attempt starts the line's action, so the claim's lease counts from there and not from
    /// the claim of the whole order.
    /// </summary>
    /// <param name="attempt">The attempt number the run was given when its claim was saved.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">Thrown when the attempt no longer holds the line: it was refunded, or a newer attempt took it over.</exception>
    internal void StampAction(int attempt, DateTimeOffset now)
    {
        EnsureOutcomeCanBeRecorded(attempt);
        LastFulfilmentAttemptAt = now;
    }

    /// <summary>
    /// Claims the line for an attempt, a retry's or a run over the whole order: it is in progress and the attempt is
    /// counted before any work starts, so the attempt's number is the one its outcome must carry.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    internal void BeginAttempt(DateTimeOffset now)
    {
        FulfilmentState = OrderItemFulfilmentState.InProgress;
        FulfilmentAttempts++;
        LastFulfilmentAttemptAt = now;
    }

    /// <summary>
    /// Tells whether a run over the whole order claims this line: it never ran, or its last attempt failed. A line a
    /// claim already holds (in progress), a fulfilled one and one given back are left as they are.
    /// </summary>
    /// <returns><see langword="true"/> when the line is pending or failed.</returns>
    internal bool IsUnclaimed()
    {
        return FulfilmentState is OrderItemFulfilmentState.Pending or OrderItemFulfilmentState.Failed;
    }

    /// <summary>
    /// Tells whether an outcome belongs to the attempt that holds the line now: the line is in progress, and the attempt
    /// is the one counted when the line was claimed. An attempt whose claim ran out and was taken over by a newer one
    /// carries a smaller number, so its late outcome does not match.
    /// </summary>
    /// <param name="attempt">The attempt number the run was given when its claim was saved.</param>
    /// <returns><see langword="true"/> when the outcome may be recorded.</returns>
    internal bool HoldsAttempt(int attempt)
    {
        return FulfilmentState is OrderItemFulfilmentState.InProgress && attempt == FulfilmentAttempts;
    }

    /// <summary>Records that the attempt fulfilled the line.</summary>
    /// <param name="attempt">The attempt number the run was given when its claim was saved.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">Thrown when the attempt no longer holds the line: it was refunded, or a newer attempt took it over.</exception>
    internal void RecordFulfilled(int attempt, DateTimeOffset now)
    {
        EnsureOutcomeCanBeRecorded(attempt);
        FulfilmentState = OrderItemFulfilmentState.Fulfilled;
        FulfilmentErrorCode = null;
        LastFulfilmentAttemptAt = now;
    }

    /// <summary>Records that the attempt failed the line.</summary>
    /// <param name="attempt">The attempt number the run was given when its claim was saved.</param>
    /// <param name="errorCode">The refusing use case's code, or <see langword="null"/> when it gave none.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">Thrown when the attempt no longer holds the line: it was refunded, or a newer attempt took it over.</exception>
    internal void RecordFailed(int attempt, string? errorCode, DateTimeOffset now)
    {
        EnsureOutcomeCanBeRecorded(attempt);
        FulfilmentState = OrderItemFulfilmentState.Failed;
        FulfilmentErrorCode = errorCode is null ? null : Truncate(errorCode);
        LastFulfilmentAttemptAt = now;
    }

    /// <summary>
    /// Tells whether the line may start being refunded: it failed, or it is in progress under
    /// <paramref name="heldAttempt"/>, the run that failed it but could not record that.
    /// </summary>
    /// <param name="heldAttempt">The attempt of the run that still holds the line, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when a refund may claim the line.</returns>
    internal bool CanBeginRefund(int? heldAttempt)
    {
        return FulfilmentState is OrderItemFulfilmentState.Failed
            || (heldAttempt is { } attempt && HoldsAttempt(attempt));
    }

    /// <summary>
    /// Claims a failed line for its refund: no retry can take it while the money goes back, so what is refunded is
    /// never also delivered. A line still in progress under <paramref name="heldAttempt"/> is claimed too, keeping the
    /// failure's code, because the run that holds it failed it and could only not record that. The refund's start is
    /// stamped, so staff can close the line by hand only once the refund has been stuck for longer than the lease.
    /// </summary>
    /// <param name="now">The moment the refund begins (UTC).</param>
    /// <param name="heldAttempt">The attempt of the run that still holds the line, or <see langword="null"/>.</param>
    /// <param name="errorCode">The code of the unrecorded failure; kept only when the line is claimed from in progress.</param>
    /// <exception cref="DomainRuleException">Thrown when the line may not start being refunded.</exception>
    internal void BeginRefund(DateTimeOffset now, int? heldAttempt = null, string? errorCode = null)
    {
        if (!CanBeginRefund(heldAttempt))
        {
            throw new DomainRuleException(
                OrdersErrors.OrderLineNotRefundable,
                $"Order line {Id} is {FulfilmentState}; only a failed line, or one its own run failed, can start being refunded.");
        }

        if (FulfilmentState is OrderItemFulfilmentState.InProgress)
        {
            FulfilmentErrorCode = errorCode is null ? null : Truncate(errorCode);
        }

        FulfilmentState = OrderItemFulfilmentState.Refunding;
        LastFulfilmentAttemptAt = now;
    }

    /// <summary>Closes a line whose refund was completed, so no retry can fulfil what was refunded.</summary>
    /// <exception cref="DomainRuleException">Thrown when the line is not being refunded.</exception>
    internal void RecordRefunded()
    {
        EnsureRefunding();
        FulfilmentState = OrderItemFulfilmentState.Refunded;
    }

    /// <summary>
    /// Settles a refund that did not complete: a refund that returned nothing puts the line back to
    /// <see cref="OrderItemFulfilmentState.Failed"/>, one that returned only part of the cost leaves it
    /// <see cref="OrderItemFulfilmentState.PartiallyRefunded"/> for staff to finish by hand.
    /// </summary>
    /// <param name="partlyRefunded">Whether some of the cost was already given back.</param>
    /// <exception cref="DomainRuleException">Thrown when the line is not being refunded.</exception>
    internal void ReleaseRefund(bool partlyRefunded)
    {
        EnsureRefunding();
        FulfilmentState = partlyRefunded ? OrderItemFulfilmentState.PartiallyRefunded : OrderItemFulfilmentState.Failed;
    }

    /// <summary>
    /// Closes a line whose cost staff gave back by hand (it failed, its refund is stuck, or it stopped part way), so the
    /// line is refunded for good and no longer keeps its order incomplete.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="lease">How long a running refund is respected.</param>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="OrdersErrors.OrderLineRefundInProgress"/> when the line's refund may still be running, and with
    /// <see cref="OrdersErrors.OrderLineNotRefundable"/> when the line is in a state that cannot be closed by hand.
    /// </exception>
    internal void CloseRefund(DateTimeOffset now, TimeSpan lease)
    {
        if (HasRunningRefund(now, lease))
        {
            throw new DomainRuleException(
                OrdersErrors.OrderLineRefundInProgress,
                $"Order line {Id} began its refund less than {lease} ago; it may still be giving the money back.");
        }

        if (!CanCloseRefund(now, lease))
        {
            throw new DomainRuleException(
                OrdersErrors.OrderLineNotRefundable,
                $"Order line {Id} is {FulfilmentState}; only a failed, refunding or partly refunded line can be closed as refunded.");
        }

        FulfilmentState = OrderItemFulfilmentState.Refunded;
    }

    /// <summary>
    /// Marks a line of an order imported or seeded from history as fulfilled: its source delivered it long ago, so
    /// it is one finished attempt.
    /// </summary>
    /// <param name="now">The moment the history says it was fulfilled (UTC).</param>
    internal void MarkFulfilledFromHistory(DateTimeOffset now)
    {
        FulfilmentState = OrderItemFulfilmentState.Fulfilled;
        FulfilmentAttempts = 1;
        LastFulfilmentAttemptAt = now;
    }

    /// <summary>Refuses a settlement of a refund that was never begun.</summary>
    /// <exception cref="DomainRuleException">Thrown when the line is not being refunded.</exception>
    private void EnsureRefunding()
    {
        if (FulfilmentState is not OrderItemFulfilmentState.Refunding)
        {
            throw new DomainRuleException(
                OrdersErrors.OrderLineNotRefundable,
                $"Order line {Id} is {FulfilmentState}; only a line being refunded can be settled.");
        }
    }

    /// <summary>
    /// Refuses an outcome that is not the holding attempt's: a late outcome of an attempt whose claim ran out and was
    /// taken over, or one the refund overtook, must not overwrite what the newer attempt or the refund made of the line.
    /// </summary>
    /// <param name="attempt">The attempt number the outcome belongs to.</param>
    /// <exception cref="DomainRuleException">Thrown when the line is not in progress under that attempt.</exception>
    private void EnsureOutcomeCanBeRecorded(int attempt)
    {
        if (!HoldsAttempt(attempt))
        {
            throw new DomainRuleException(
                OrdersErrors.OrderLineChanged,
                $"Order line {Id} is {FulfilmentState} at attempt {FulfilmentAttempts}; the outcome of attempt {attempt} cannot be recorded on it.");
        }
    }

    /// <summary>Cuts a code to the width its column holds, so an odd code can never fail the save that records it.</summary>
    /// <param name="errorCode">The code to store.</param>
    /// <returns>The code, at most <see cref="FulfilmentErrorCodeMaxLength"/> characters long.</returns>
    private static string Truncate(string errorCode)
    {
        return errorCode.Length <= FulfilmentErrorCodeMaxLength ? errorCode : errorCode[..FulfilmentErrorCodeMaxLength];
    }

    /// <summary>Marks this item as cancelled.</summary>
    internal void MarkCancelled() => Status = OrderItemStatus.Cancelled;
}
