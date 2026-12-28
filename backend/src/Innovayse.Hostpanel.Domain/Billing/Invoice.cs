using System.Linq.Expressions;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing;

/// <summary>
/// An invoice issued to a client for services or products.
/// Owns a collection of <see cref="InvoiceItem"/> line items and <see cref="InvoiceTransaction"/> records.
/// Stored in the <c>Invoices</c> table.
/// </summary>
public sealed class Invoice : BaseEntity, IAggregateRoot
{
    /// <summary>The description of the one line of a credit top-up invoice.</summary>
    public const string TopUpDescription = "Account credit top-up";

    /// <summary>The reason the client is given when a bank transfer wait lapses (<see cref="LapseBankTransfer"/>).</summary>
    public const string BankTransferLapsedNote = "The bank transfer was not confirmed in time, so the invoice is open for payment again.";

    /// <summary>Internal mutable list of line items.</summary>
    private readonly List<InvoiceItem> _items = [];

    /// <summary>Internal mutable list of transactions.</summary>
    private readonly List<InvoiceTransaction> _transactions = [];

    /// <summary>
    /// How long an unanswered refund claim blocks the next refund. Past it the claim counts as
    /// abandoned (the process died between the gateway call and the save), so the invoice is not
    /// locked forever; an operator checks the gateway before refunding it again.
    /// </summary>
    public static readonly TimeSpan RefundClaimLease = TimeSpan.FromMinutes(15);

    /// <summary>
    /// The statuses of an invoice that was paid and still holds at least part of that money: Paid,
    /// and PartiallyRefunded after a refund that did not reach the whole amount. The one list a query
    /// filters on (<c>PaidStatuses.Contains(i.Status)</c>) and <see cref="IsPaid"/> reads, so a report,
    /// a renewal sweep and the entity itself never disagree on which invoices count as paid.
    /// </summary>
    public static readonly InvoiceStatus[] PaidStatuses = [InvoiceStatus.Paid, InvoiceStatus.PartiallyRefunded];

    /// <summary>
    /// How long a started gateway session is considered "live" (matches the hosted gateway's own hosted-page session
    /// lifetime). A second hosted payment for the same invoice, or a switch to a bank transfer, inside this window is
    /// refused unless the existing session is already known to be Declined.
    /// </summary>
    public static readonly TimeSpan GatewaySessionWindow = TimeSpan.FromMinutes(20);

    /// <summary>Gets the FK to the owning client.</summary>
    public int ClientId { get; private set; }

    /// <summary>Gets the current lifecycle status.</summary>
    public InvoiceStatus Status { get; private set; }

    /// <summary>Gets the invoice issue date (UTC).</summary>
    public DateTimeOffset InvoiceDate { get; private set; }

    /// <summary>Gets the payment due date (UTC).</summary>
    public DateTimeOffset DueDate { get; private set; }

    /// <summary>Gets the UTC timestamp when the invoice was created.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// Gets when the invoice, its lines or its transactions last changed (UTC), to the microsecond. Stamped by the
    /// persistence layer on every save that touches the invoice, never by a domain method, and strictly later than the
    /// value it replaces, so its ticks serve as the document version an accounting plugin compares.
    /// </summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>
    /// Gets the UTC timestamp when payment was received; null if never paid. A historical fact: it
    /// stays when the invoice is refunded, so read <see cref="Status"/> to know whether it is paid now.
    /// </summary>
    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>
    /// Gets when the invoice was marked lapsed (UTC): it stayed overdue past its grace period, so the
    /// period it billed was never paid for. <see langword="null"/> while it has not lapsed. A historical
    /// fact like <see cref="PaidAt"/>: a lapsed invoice paid later keeps it, and <see cref="Status"/> says
    /// whether it is paid now.
    /// </summary>
    public DateTimeOffset? LapsedAt { get; private set; }

    /// <summary>
    /// Gets whether at least one line charges for a digital product (<see cref="InvoiceItem.IsDigital"/>).
    /// Stored rather than read from the lines, so the fulfilment path can tell from the invoice row alone
    /// whether plugins have anything to hear about; recomputed with the totals whenever a line changes.
    /// </summary>
    public bool HasDigitalItems { get; private set; }

    /// <summary>Gets the sum of all line item amounts before tax and credit.</summary>
    public decimal SubTotal { get; private set; }

    /// <summary>Gets the tax rate percentage applied to the invoice.</summary>
    public decimal TaxRate { get; private set; }

    /// <summary>
    /// Gets whether the reverse charge applies: the client is a business registered for VAT in another country, so the
    /// invoice carries no VAT and the client accounts for it. Fixed when the invoice is raised, with the rate.
    /// </summary>
    public bool ReverseCharge { get; private set; }

    /// <summary>
    /// Gets the client's VAT number as it stood when the reverse charge was applied, printed on the invoice;
    /// <see langword="null"/> when the reverse charge does not apply.
    /// </summary>
    public string? ClientVatNumber { get; private set; }

    /// <summary>Gets the computed tax amount (SubTotal × TaxRate / 100), rounded to the currency's minor unit.</summary>
    public decimal Tax { get; private set; }

    /// <summary>Gets the total credit applied to the invoice.</summary>
    public decimal Credit { get; private set; }

    /// <summary>Gets the final total (SubTotal + Tax − Credit).</summary>
    public decimal Total { get; private set; }

    /// <summary>
    /// ISO 4217 alpha code every amount on this invoice is in. Set at creation, never changed.
    /// </summary>
    /// <remarks>
    /// Inferring the currency from the client at payment time would let a change of the client's
    /// currency silently re-label every past invoice: $100 would become ֏100. The number and its
    /// currency travel together.
    /// </remarks>
    public string Currency { get; private set; } = string.Empty;

    /// <summary>Gets the payment gateway transaction reference; null until paid.</summary>
    public string? GatewayTransactionId { get; private set; }

    /// <summary>
    /// Gets the reference the stored gateway session's own payment settled the invoice under; null when the invoice was
    /// settled any other way (stored charge, manual payment, credit) or is not settled. Unlike
    /// <see cref="GatewayTransactionId"/>, which any payment path sets, it names the payment of the session that is read.
    /// </summary>
    public string? GatewaySessionPaymentReference { get; private set; }

    /// <summary>Gets the external system ID (e.g. source system invoice ID) used for migration deduplication.</summary>
    public string? ExternalId { get; private set; }

    /// <summary>Gets the payment plugin id that initiated the latest gateway payment session; null when none.</summary>
    public string? GatewayModule { get; private set; }

    /// <summary>Gets the gateway-side order id of the latest payment attempt; null when none.</summary>
    public string? GatewayOrderId { get; private set; }

    /// <summary>Gets the UTC timestamp when the latest gateway payment attempt started; null when none.</summary>
    public DateTimeOffset? GatewayStartedAt { get; private set; }

    /// <summary>Gets the UTC moment the reconciler last asked the gateway about the latest session; null when it has not yet.</summary>
    public DateTimeOffset? GatewayCheckedAt { get; private set; }

    /// <summary>Gets how many times the reconciler has asked the gateway about the latest session; it sets the back-off before the next ask.</summary>
    public int GatewayCheckCount { get; private set; }

    /// <summary>
    /// Gets the UTC moment the gateway gave a final answer that left the invoice unpaid (the session was
    /// declined or expired); null while the session is still open. A concluded session is not asked about again.
    /// </summary>
    public DateTimeOffset? GatewayConcludedAt { get; private set; }

    /// <summary>Gets the UTC moment staff were told the latest session stayed pending for an unusual time; null when they were not, so they are told once per session.</summary>
    public DateTimeOffset? GatewayStalledNotifiedAt { get; private set; }

    /// <summary>
    /// Gets the UTC moment staff were told the latest session reported a payment as paid with no
    /// reference to record it under; null when they were not, so they are told once per session. It is
    /// kept apart from <see cref="GatewayStalledNotifiedAt"/> because a session can stall and later report paid.
    /// </summary>
    public DateTimeOffset? GatewayUnreferencedNotifiedAt { get; private set; }

    /// <summary>
    /// Gets the UTC moment staff were told the gateway reported the latest session's payment as no longer paid after the
    /// invoice was settled through it (refunded, reversed or charged back at the gateway); null when they were not, so
    /// they are told once per session. Nothing on the invoice or the ledger changes with it: staff decide what the
    /// reversal means.
    /// </summary>
    public DateTimeOffset? GatewayReversalNotifiedAt { get; private set; }

    /// <summary>
    /// Gets why the gateway did not take the latest session's last attempt, as the payment plugin reported it in the
    /// gateway-neutral terms of <see cref="Enums.GatewayFailureReason"/>; null when the gateway gave no reason or the session
    /// has not failed. A new session starts without one.
    /// </summary>
    public GatewayFailureReason? GatewayFailureReason { get; private set; }

    /// <summary>
    /// Gets when the latest refund began (UTC), or null when none has or an unanswered one was
    /// released. Every refund writes it, so two refunds racing on the same invoice always change the
    /// same row and the later save fails the invoice's concurrency check; a refund that is still
    /// waiting for the gateway holds it as a claim (<see cref="IsRefundInFlight"/>).
    /// </summary>
    public DateTimeOffset? RefundStartedAt { get; private set; }

    /// <summary>
    /// Gets the stable id of the gateway refund that was claimed and not yet recorded, or null when none is pending. It is
    /// saved with the claim, before the gateway is called, and handed to the gateway as its idempotency key, so a retry of
    /// the same refund after a timeout or a crash (see <see cref="BeginGatewayRefund"/>) sends the same id and the
    /// gateway cannot refund twice. A recorded refund (<see cref="AddRefund"/>) ends the attempt and clears it.
    /// </summary>
    public Guid? PendingRefundId { get; private set; }

    /// <summary>Gets the amount, in the invoice currency, of the refund <see cref="PendingRefundId"/> belongs to; null when none is pending.</summary>
    public decimal? PendingRefundAmount { get; private set; }

    /// <summary>
    /// Gets the UTC moment the client chose to pay by manual bank transfer and the invoice began waiting for staff to
    /// confirm the money arrived; null when it is not waiting for one. It is what tells a bank transfer wait apart from
    /// any other <see cref="InvoiceStatus.PaymentPending"/> invoice, and every way out of the wait clears it.
    /// </summary>
    public DateTimeOffset? BankTransferRequestedAt { get; private set; }

    /// <summary>Gets optional notes for this invoice.</summary>
    public string? Notes { get; private set; }

    /// <summary>
    /// Gets the payment method of the invoice. While it is open: the one chosen for it, otherwise the gateway of the first
    /// partial payment; null while neither exists. The payment that settles it (<see cref="AddPayment"/>,
    /// <see cref="Settle"/>) records its own gateway over either, so a paid invoice names what it was paid through.
    /// </summary>
    public string? PaymentMethod { get; private set; }

    /// <summary>
    /// Gets whether the invoice is a credit top-up: one fixed line the client pays to put that amount on their credit balance.
    /// It is set when the invoice is created and never changes. It fulfils nothing, takes no tax and no credit, and its amount
    /// reaches the balance in the same save that marks it paid (<see cref="TopUpAmount"/>).
    /// </summary>
    public bool IsCreditTopUp { get; private set; }

    /// <summary>Gets the amount a paid credit top-up puts on the client's balance: the total of a top-up invoice, zero for any other.</summary>
    public decimal TopUpAmount => IsCreditTopUp ? Total : 0m;

    /// <summary>Gets the read-only view of invoice line items.</summary>
    public IReadOnlyList<InvoiceItem> Items => _items.AsReadOnly();

    /// <summary>Gets the read-only view of invoice transactions.</summary>
    public IReadOnlyList<InvoiceTransaction> Transactions => _transactions.AsReadOnly();

    /// <summary>
    /// Gets the filter form of <see cref="IsPayable"/> for queries, so a database read and an
    /// in-memory check can never disagree on which invoices are open for payment.
    /// </summary>
    public static Expression<Func<Invoice, bool>> PayableFilter =>
        i => i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.Overdue;

    /// <summary>
    /// Gets the filter for settled invoices that still hold a gateway session no payment was
    /// recorded through (<see cref="IsSettled"/> and not <see cref="WasPaidThrough"/> for the
    /// session's module): another path settled them while the session was open, so the session
    /// may still have taken money the ledger does not hold.
    /// </summary>
    public static Expression<Func<Invoice, bool>> SettledWithUnrecordedSessionFilter =>
        i => (PaidStatuses.Contains(i.Status) || i.Status == InvoiceStatus.Refunded)
            && i.GatewayModule != null
            && i.GatewayOrderId != null
            && !i.Transactions.Any(t => t.Type == InvoiceTransactionType.Payment && t.Gateway == i.GatewayModule);

    /// <summary>
    /// Gets the filter for the invoices a client may see: every invoice except a draft, which is
    /// work in progress on the staff side until it is issued. Every client-facing read and the
    /// ownership check apply this one filter, so a draft answers like an invoice that does not exist.
    /// </summary>
    public static Expression<Func<Invoice, bool>> ClientVisibleFilter =>
        i => i.Status != InvoiceStatus.Draft;

    /// <summary>Gets whether the invoice is open for payment: Unpaid or Overdue.</summary>
    public bool IsPayable => Status is InvoiceStatus.Unpaid or InvoiceStatus.Overdue;

    /// <summary>
    /// Gets the filter form of <see cref="IsBankTransferPending"/> for queries, so the admin list of transfers to confirm
    /// and the guard of the confirm and reject actions can never disagree on which invoices are waiting.
    /// </summary>
    public static Expression<Func<Invoice, bool>> BankTransferPendingFilter =>
        i => i.Status == InvoiceStatus.PaymentPending && i.BankTransferRequestedAt != null;

    /// <summary>
    /// Gets whether the client chose a manual bank transfer and staff have not yet confirmed or rejected it: the invoice is
    /// <see cref="InvoiceStatus.PaymentPending"/> and holds a <see cref="BankTransferRequestedAt"/>.
    /// </summary>
    public bool IsBankTransferPending => Status == InvoiceStatus.PaymentPending && BankTransferRequestedAt is not null;

    /// <summary>
    /// Gets the payment method to show for the invoice: <see cref="PaymentMethodNames.BankTransfer"/> while a transfer is
    /// awaited (<see cref="IsBankTransferPending"/>), otherwise the recorded <see cref="PaymentMethod"/>. Derived, never
    /// stored, so a rejected or lapsed transfer leaves no method behind.
    /// </summary>
    public string? DisplayedPaymentMethod => DisplayedPaymentMethodOf(Status, BankTransferRequestedAt, PaymentMethod);

    /// <summary>
    /// Gets the filter form of <see cref="DisplayedPaymentMethod"/> for queries, so a search finds an invoice by the method
    /// its row shows.
    /// </summary>
    public static Expression<Func<Invoice, string?>> DisplayedPaymentMethodSelector =>
        i => i.Status == InvoiceStatus.PaymentPending && i.BankTransferRequestedAt != null
            ? PaymentMethodNames.BankTransfer
            : i.PaymentMethod;

    /// <summary>
    /// Works out <see cref="DisplayedPaymentMethod"/> from the stored columns, for a list read that selects them without
    /// loading the invoice.
    /// </summary>
    /// <param name="status">The invoice status.</param>
    /// <param name="bankTransferRequestedAt">When the client chose a bank transfer, or <see langword="null"/>.</param>
    /// <param name="recordedMethod">The recorded payment method, or <see langword="null"/>.</param>
    /// <returns>The method to show, or <see langword="null"/> when there is none.</returns>
    public static string? DisplayedPaymentMethodOf(
        InvoiceStatus status, DateTimeOffset? bankTransferRequestedAt, string? recordedMethod) =>
        status == InvoiceStatus.PaymentPending && bankTransferRequestedAt is not null
            ? PaymentMethodNames.BankTransfer
            : recordedMethod;

    /// <summary>
    /// Whether the latest hosted-gateway session was started less than <see cref="GatewaySessionWindow"/> ago, so the payer
    /// may still be paying through it.
    /// </summary>
    /// <param name="now">The moment of the request (UTC).</param>
    /// <returns><see langword="true"/> when a session was started and its window has not passed.</returns>
    public bool IsInsideGatewaySessionWindow(DateTimeOffset now) =>
        GatewayStartedAt is { } startedAt && now - startedAt < GatewaySessionWindow;

    /// <summary>
    /// Gets the reference the payer writes on the bank transfer, built from the invoice number alone so the internal client
    /// id never reaches the payer; staff trace it back to the invoice, and through it to the client.
    /// </summary>
    public string BankTransferReference => $"INV-{Id}";

    /// <summary>
    /// Gets whether the invoice was paid and still holds at least part of that money: Paid or
    /// PartiallyRefunded (<see cref="PaidStatuses"/>). Only such an invoice can be refunded.
    /// </summary>
    public bool IsPaid => PaidStatuses.Contains(Status);

    /// <summary>Gets whether the invoice's money question is closed: Paid, PartiallyRefunded or Refunded.</summary>
    public bool IsSettled => IsPaid || Status == InvoiceStatus.Refunded;

    /// <summary>
    /// Gets whether <see cref="MarkLapsed"/> would mark the invoice now: it is Overdue and has not lapsed yet.
    /// A sweep asks this before marking, so an invoice is never reported lapsed twice.
    /// </summary>
    public bool CanLapse => Status == InvoiceStatus.Overdue && LapsedAt is null;

    /// <summary>
    /// Whether every digital renewal line on the invoice is past its product's grace period at
    /// <paramref name="now"/>: the invoice has at least one such line and each of them has stayed unpaid for
    /// more than the grace period its own <see cref="InvoiceItem.ProductSnapshot"/> recorded, counted from
    /// <see cref="DueDate"/>. A line is past grace only when <paramref name="now"/> is strictly after the end
    /// of its grace, the same strict comparison the overdue suspension makes.
    /// </summary>
    /// <remarks>
    /// Only digital renewal lines are judged. A hosting line, a digital line that is not a renewal and a
    /// line with no product snapshot neither count towards lapsing nor hold it back, so a mixed invoice
    /// lapses on its digital renewal lines alone and its hosting side is never touched. A digital renewal line
    /// whose snapshot has no grace period (written before it was kept) is not past grace, so it holds the
    /// invoice back rather than lapsing it on a guessed value.
    /// </remarks>
    /// <param name="now">The moment to judge at (UTC).</param>
    /// <returns><see langword="true"/> when there is a digital renewal line and all of them are past grace.</returns>
    public bool IsPastDigitalGrace(DateTimeOffset now)
    {
        var digitalRenewals = _items.Where(i => i.IsDigital && i.IsRenewal).ToList();
        return digitalRenewals.Count > 0
            && digitalRenewals.All(i => i.ProductSnapshot!.GracePeriodDays is { } days && DueDate.AddDays(days) < now);
    }

    /// <summary>
    /// Gets whether <see cref="Cancel"/> is allowed: Draft, Unpaid or Overdue, and no payment
    /// recorded yet. Money already taken would be stranded on a cancelled invoice, so a part-paid
    /// invoice is refunded or paid in full, never cancelled.
    /// </summary>
    public bool CanCancel =>
        Status is (InvoiceStatus.Draft or InvoiceStatus.Unpaid or InvoiceStatus.Overdue) && PaymentsRecorded == 0;

    /// <summary>
    /// Gets whether <see cref="MarkUnpaid"/> is allowed: Paid, and no payment recorded. Recorded
    /// payments are undone by deleting or refunding them, never by reopening the invoice.
    /// </summary>
    public bool CanMarkUnpaid => Status == InvoiceStatus.Paid && PaymentsRecorded == 0;

    /// <summary>Gets whether the invoice may be deleted: only a Draft or a Cancelled one, which took no money.</summary>
    public bool CanDelete => Status is InvoiceStatus.Draft or InvoiceStatus.Cancelled;

    /// <summary>
    /// Gets the sum of the payments recorded through <see cref="AddPayment"/> and <see cref="Settle"/>, less the payments a
    /// gateway took back since (<see cref="ReverseGatewayPayment"/>), so a reversed payment is owed again.
    /// </summary>
    public decimal PaymentsRecorded => SumOf(InvoiceTransactionType.Payment) - SumOf(InvoiceTransactionType.Reversal);

    /// <summary>Gets the sum of the refunds recorded through <see cref="AddRefund"/>.</summary>
    public decimal AmountRefunded => SumOf(InvoiceTransactionType.Refund);

    /// <summary>
    /// Gets how much money the invoice took: the recorded payments when there are any, otherwise
    /// the whole <see cref="Total"/> once settled, because <see cref="MarkPaid"/> (credit already
    /// booked) and <see cref="RecordPaidHistory"/> (imported history) close the invoice without a payment row. <see cref="Settle"/>
    /// records its payment row, so money it takes is always counted here.
    /// </summary>
    public decimal AmountPaid
    {
        get
        {
            var recorded = PaymentsRecorded;
            if (recorded > 0)
            {
                return recorded;
            }

            return IsSettled ? Total : 0m;
        }
    }

    /// <summary>
    /// Gets what is still owed: <see cref="Total"/> (already net of credit) less the recorded
    /// payments, never negative, while the invoice can still take money. A closed invoice (Paid,
    /// PartiallyRefunded, Refunded or Cancelled) owes nothing, whatever its transactions add up to: one closed without a
    /// payment row (credit, imported history) would otherwise show its whole total as owed.
    /// Every path that settles the invoice charges this, not the total, so a payment recorded
    /// earlier is never charged again.
    /// </summary>
    public decimal AmountDue => IsClosed ? 0m : Math.Max(0m, Total - PaymentsRecorded);

    /// <summary>Gets whether the invoice's money question is over and nothing more is owed: Paid, PartiallyRefunded, Refunded or Cancelled.</summary>
    private bool IsClosed => IsSettled || Status == InvoiceStatus.Cancelled;

    /// <summary>
    /// Gets what can still be refunded: <see cref="AmountPaid"/> less <see cref="AmountRefunded"/>
    /// while the invoice <see cref="IsPaid"/> (Paid or PartiallyRefunded), otherwise zero. Only such an
    /// invoice is refunded, and an imported Refunded invoice has no refund rows, so without the status
    /// rule it would offer its whole total again. This is the cap every refund is held to: what was
    /// paid less every earlier refund, so two partial refunds in a row can never return more than was paid.
    /// Credit already given back to the client's balance through a credit note (<see cref="CreditNotedAmount"/>) is held
    /// out too, so the same money cannot be refunded to the payer as well.
    /// </summary>
    public decimal RefundableAmount => IsPaid ? Math.Max(0m, AmountPaid - AmountRefunded - CreditNotedAmount) : 0m;

    /// <summary>
    /// Gets the sum of the credit notes issued against this invoice as account credit and not voided since. The credit already
    /// went to the client's balance, so it is held out of <see cref="RefundableAmount"/> and <see cref="CreditableAmount"/>:
    /// the same money is never given back twice. A credit note paid out as a gateway refund is not counted here, because
    /// the refund itself is already in <see cref="AmountRefunded"/>. Written on every such credit note, so the invoice row
    /// changes and two credit notes racing on one invoice cannot both pass the same cap.
    /// </summary>
    public decimal CreditNotedAmount { get; private set; }

    /// <summary>
    /// Gets what a credit note may still cover: the invoice's charge before credit (<see cref="SubTotal"/> plus <see cref="Tax"/>)
    /// less every refund, every credit note kept as account credit and a gateway refund that is claimed and not recorded yet
    /// (<see cref="PendingRefundAmount"/>), never negative. Zero unless the invoice
    /// <see cref="IsPaid"/>, and always zero for a credit top-up, which is credit already and is refunded by hand instead.
    /// A gateway refund handed off to a <see cref="PendingGatewayRefund"/> is a separate aggregate the invoice cannot see, so it
    /// is not counted here: <see cref="CreditableAmountLess"/> takes it into account and is the cap every credit note is held to.
    /// </summary>
    public decimal CreditableAmount =>
        IsPaid && !IsCreditTopUp
            ? Math.Max(0m, SubTotal + Tax - AmountRefunded - CreditNotedAmount - (PendingRefundAmount ?? 0m))
            : 0m;

    /// <summary>
    /// Gets what a credit note may still cover once the gateway refunds still waiting for their payout are held back:
    /// <see cref="CreditableAmount"/> less <paramref name="reservedByPendingRefunds"/>, never negative.
    /// </summary>
    /// <param name="reservedByPendingRefunds">The sum of the invoice's pending gateway refunds, in the invoice currency; not negative.</param>
    /// <returns>The amount still creditable.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="reservedByPendingRefunds"/> is negative.</exception>
    public decimal CreditableAmountLess(decimal reservedByPendingRefunds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(reservedByPendingRefunds);
        return Math.Max(0m, CreditableAmount - reservedByPendingRefunds);
    }

    /// <summary>
    /// Gets the credit the invoice holds beyond what it still needs: the amount <see cref="Total"/>
    /// has fallen below <see cref="PaymentsRecorded"/> after a line or the tax rate came down, never
    /// more than <see cref="Credit"/>. The caller returns it to the client's balance in the same save.
    /// </summary>
    public decimal ExcessCredit => Math.Min(Credit, Math.Max(0m, PaymentsRecorded - Total));

    /// <summary>
    /// Gets whether a payment was recorded on this invoice through one gateway: the test of whether
    /// that gateway took money here, since a stored session alone does not say so.
    /// </summary>
    /// <param name="gateway">The gateway or payment method name the payments were recorded under.</param>
    /// <returns><see langword="true"/> when at least one payment was recorded through it.</returns>
    public bool WasPaidThrough(string gateway) =>
        _transactions.Any(t => t.Type == InvoiceTransactionType.Payment && t.Gateway == gateway);

    /// <summary>
    /// Gets what one gateway can still give back: the payments recorded through it less the refunds
    /// already made through it, never more than <see cref="RefundableAmount"/>.
    /// </summary>
    /// <param name="gateway">The gateway or payment method name the payments were recorded under.</param>
    /// <returns>The amount still refundable through that gateway, never negative.</returns>
    public decimal RefundableThrough(string gateway)
    {
        var paid = NetPaidThrough(gateway);
        var refunded = _transactions.Where(t => t.Type == InvoiceTransactionType.Refund && t.Gateway == gateway).Sum(t => t.Amount);
        return Math.Min(RefundableAmount, Math.Max(0m, paid - refunded));
    }

    /// <summary>
    /// Gets whether a refund has claimed the invoice and is still waiting for its gateway: the claim
    /// in <see cref="RefundStartedAt"/> is younger than <see cref="RefundClaimLease"/> and no refund
    /// has been recorded since it began.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns><see langword="true"/> while another refund must wait.</returns>
    public bool IsRefundInFlight(DateTimeOffset now) =>
        RefundStartedAt is { } started
        && now - started < RefundClaimLease
        && !_transactions.Any(t => t.Type == InvoiceTransactionType.Refund && t.Date >= started);

    /// <summary>
    /// Gets whether the invoice already shows money going back through one gateway: it is refunded in full, a refund
    /// through that gateway is recorded, or a refund is still waiting for its gateway (<see cref="IsRefundInFlight"/>). A
    /// gateway that reports the payment as no longer paid is then no news, because the host's own refund explains it.
    /// </summary>
    /// <param name="gateway">The gateway or payment method name the payments were recorded under.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns><see langword="true"/> when a refund through that gateway is recorded or on its way.</returns>
    public bool ShowsRefundThrough(string gateway, DateTimeOffset now) =>
        Status == InvoiceStatus.Refunded
        || IsRefundInFlight(now)
        || _transactions.Any(t => t.Type == InvoiceTransactionType.Refund && t.Gateway == gateway);

    /// <summary>
    /// Gets whether the invoice was paid (<see cref="IsPaid"/>) and the money covers it. A partial
    /// refund since does not undo it: the payment covered the invoice, and a refund of one line (a
    /// domain the registrar refused) leaves the other lines paid for.
    /// </summary>
    public bool IsPaidInFull => IsPaid && AmountPaid >= Total;

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private Invoice() { }

    /// <summary>Creates a draft invoice (not yet sent to the client).</summary>
    /// <param name="clientId">FK to the client being invoiced.</param>
    /// <param name="dueDate">Payment due date (UTC).</param>
    /// <param name="currency">ISO 4217 alpha code the invoice bills in.</param>
    /// <param name="issuedAt">When the invoice is issued (UTC); becomes the invoice date and the creation event moment.</param>
    /// <returns>A new <see cref="Invoice"/> with <see cref="InvoiceStatus.Draft"/> status.</returns>
    /// <exception cref="ArgumentException">The currency is not a three-letter code.</exception>
    public static Invoice CreateDraft(int clientId, DateTimeOffset dueDate, string currency, DateTimeOffset issuedAt)
    {
        var invoice = new Invoice
        {
            ClientId = clientId,
            Currency = CurrencyCode.Normalise(currency),
            Status = InvoiceStatus.Draft,
            InvoiceDate = issuedAt,
            DueDate = dueDate,
        };
        // Built when the event is dispatched, not now: the id is assigned on save and the items,
        // so the total, are added after creation.
        invoice.AddDomainEvent(() => new InvoiceCreatedEvent(invoice.Id, clientId, invoice.Total, invoice.Currency) { OccurredAt = issuedAt });
        return invoice;
    }

    /// <summary>Creates an unpaid invoice.</summary>
    /// <param name="clientId">FK to the client being invoiced.</param>
    /// <param name="dueDate">Payment due date (UTC).</param>
    /// <param name="currency">ISO 4217 alpha code the invoice bills in.</param>
    /// <param name="issuedAt">When the invoice is issued (UTC); becomes the invoice date and the creation event moment.</param>
    /// <returns>A new <see cref="Invoice"/> with <see cref="InvoiceStatus.Unpaid"/> status.</returns>
    /// <exception cref="ArgumentException">The currency is not a three-letter code.</exception>
    public static Invoice Create(int clientId, DateTimeOffset dueDate, string currency, DateTimeOffset issuedAt)
    {
        // Same construction and the same InvoiceCreatedEvent as a draft; only the status differs.
        var invoice = CreateDraft(clientId, dueDate, currency, issuedAt);
        invoice.Status = InvoiceStatus.Unpaid;
        return invoice;
    }

    /// <summary>Creates a draft or unpaid invoice.</summary>
    /// <param name="clientId">FK to the client being invoiced.</param>
    /// <param name="dueDate">Payment due date (UTC).</param>
    /// <param name="currency">ISO 4217 alpha code the invoice bills in.</param>
    /// <param name="isDraft">When true, creates a Draft; otherwise creates an Unpaid invoice.</param>
    /// <param name="issuedAt">When the invoice is issued (UTC); becomes the invoice date and the creation event moment.</param>
    /// <returns>A new <see cref="Invoice"/>.</returns>
    /// <exception cref="ArgumentException">The currency is not a three-letter code.</exception>
    public static Invoice Create(int clientId, DateTimeOffset dueDate, string currency, bool isDraft, DateTimeOffset issuedAt) =>
        isDraft ? CreateDraft(clientId, dueDate, currency, issuedAt) : Create(clientId, dueDate, currency, issuedAt);

    /// <summary>Creates an unpaid invoice with one single-quantity line per billable item.</summary>
    /// <param name="clientId">FK to the client being invoiced.</param>
    /// <param name="dueDate">Payment due date (UTC).</param>
    /// <param name="currency">ISO 4217 alpha code the invoice bills in.</param>
    /// <param name="items">The billable items to charge, one line each at the item's amount.</param>
    /// <param name="issuedAt">When the invoice is issued (UTC); becomes the invoice date and the creation event moment.</param>
    /// <returns>A new <see cref="Invoice"/> with <see cref="InvoiceStatus.Unpaid"/> status and the lines added.</returns>
    /// <exception cref="ArgumentException">The currency is not a three-letter code.</exception>
    public static Invoice CreateForBillableItems(
        int clientId, DateTimeOffset dueDate, string currency, IEnumerable<BillableItem> items, DateTimeOffset issuedAt)
    {
        ArgumentNullException.ThrowIfNull(items);

        var invoice = Create(clientId, dueDate, currency, issuedAt);
        foreach (var item in items)
        {
            invoice.AddItem(item.Description, item.Amount, 1);
        }

        return invoice;
    }

    /// <summary>
    /// Creates the unpaid invoice a client pays to add funds to their credit balance: one line for the amount, no tax, flagged
    /// as a top-up so that paying it credits the balance and nothing else (no fulfilment, no renewal, no credit applied to it).
    /// </summary>
    /// <param name="clientId">FK to the client who adds funds.</param>
    /// <param name="amount">The amount to add, in <paramref name="currency"/>; greater than 0.</param>
    /// <param name="currency">ISO 4217 alpha code of the client's billing currency.</param>
    /// <param name="issuedAt">When the invoice is issued (UTC).</param>
    /// <param name="dueDate">Payment due date (UTC).</param>
    /// <returns>A new Unpaid top-up <see cref="Invoice"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> is not positive.</exception>
    /// <exception cref="ArgumentException">The currency is not a three-letter code.</exception>
    public static Invoice CreateCreditTopUp(
        int clientId, decimal amount, string currency, DateTimeOffset issuedAt, DateTimeOffset dueDate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        var invoice = Create(clientId, dueDate, currency, issuedAt);
        invoice.AddItem(TopUpDescription, CurrencyCode.RoundToMinorUnits(amount, invoice.Currency), 1);

        // After the line: the flag freezes the lines, and the factory is the only one allowed to write the one.
        invoice.IsCreditTopUp = true;
        return invoice;
    }

    /// <summary>Sets the external system ID for migration deduplication.</summary>
    /// <param name="externalId">Identifier of this invoice in the system it was imported from.</param>
    public void SetExternalId(string externalId) => ExternalId = externalId;

    /// <summary>
    /// Publishes a draft invoice, transitioning it to Unpaid status.
    /// </summary>
    /// <exception cref="DomainRuleException">Thrown when the invoice is not in Draft status.</exception>
    public void Publish()
    {
        if (Status != InvoiceStatus.Draft)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceNotDraft,
                $"Only Draft invoices can be published; current status is {Status}.");
        }

        Status = InvoiceStatus.Unpaid;
    }

    /// <summary>
    /// Adds a line item and recalculates totals.
    /// </summary>
    /// <param name="description">Human-readable charge description.</param>
    /// <param name="unitPrice">Price per unit.</param>
    /// <param name="quantity">Number of units.</param>
    /// <param name="clientServiceId">
    /// FK to the <c>ClientService</c> this line is charged for, or <see langword="null"/> when
    /// it is not one service's charge or the caller does not know which. Only a caller holding
    /// the service itself may pass it: see <see cref="InvoiceItem.ClientServiceId"/> for why
    /// inferring it from the description is not allowed.
    /// </param>
    /// <param name="productSnapshot">
    /// What the product this line charges for is at billing time, or <see langword="null"/> when the line
    /// is not a product's charge; see <see cref="InvoiceItem.ProductSnapshot"/>.
    /// </param>
    /// <param name="discountPercent">
    /// The discount in percent already taken off the list price to reach <paramref name="unitPrice"/>; see
    /// <see cref="InvoiceItem.DiscountPercent"/>. 0 when the price is not discounted.
    /// </param>
    /// <exception cref="DomainRuleException">Thrown when the invoice is no longer editable.</exception>
    public void AddItem(
        string description,
        decimal unitPrice,
        int quantity,
        int? clientServiceId = null,
        ProductSnapshot? productSnapshot = null,
        decimal discountPercent = 0m)
    {
        EnsureEditable();

        var item = InvoiceItem.Create(
            description, unitPrice, quantity, clientServiceId, productSnapshot, discountPercent);
        _items.Add(item);
        RecalculateTotals();
    }

    /// <summary>
    /// Links the product line of an order to the service the order created for it. An order's invoice is raised before
    /// its services exist, so its lines carry no service until fulfilment calls this. Idempotent: a service already
    /// linked on this invoice changes nothing, and a line already linked to another service is never taken over.
    /// </summary>
    /// <remarks>Works on a paid invoice too: it changes which service a line is shown on, never an amount.</remarks>
    /// <param name="productId">The product the service was ordered for; the line is the one whose snapshot names it.</param>
    /// <param name="serviceId">The service created for that line.</param>
    /// <returns><see langword="true"/> when a line was linked now; <see langword="false"/> when the service was already linked or no free line of the product exists.</returns>
    public bool AttributeProductLineToService(int productId, int serviceId)
    {
        if (_items.Any(i => i.ClientServiceId == serviceId))
        {
            return false;
        }

        var line = _items.FirstOrDefault(
            i => i.ClientServiceId is null && !i.IsRenewal && i.ProductSnapshot is { } snapshot && snapshot.ProductId == productId);
        if (line is null)
        {
            return false;
        }

        line.AttributeToService(serviceId);
        return true;
    }

    /// <summary>Adds a renewal line for one service and one period, and recalculates totals.</summary>
    /// <param name="description">Line description.</param>
    /// <param name="amount">Price of the period.</param>
    /// <param name="clientServiceId">The service renewed.</param>
    /// <param name="start">Period start.</param>
    /// <param name="end">Period end.</param>
    /// <param name="productSnapshot">
    /// What the renewed service's product is at billing time, so the renewal is fulfilled as what is sold
    /// now; <see langword="null"/> only when the caller has no product for the service.
    /// </param>
    /// <exception cref="DomainRuleException">The invoice is no longer editable.</exception>
    public void AddServiceRenewal(
        string description, decimal amount, int clientServiceId, DateTimeOffset start, DateTimeOffset end,
        ProductSnapshot? productSnapshot = null) =>
        AddRenewal(InvoiceItem.CreateRenewal(description, amount, clientServiceId, null, start, end, productSnapshot));

    /// <summary>Adds a renewal line for one domain and one period, and recalculates totals.</summary>
    /// <param name="description">Line description.</param>
    /// <param name="amount">Price of the period.</param>
    /// <param name="registeredDomainId">The domain renewed.</param>
    /// <param name="start">Period start (the current expiry).</param>
    /// <param name="end">Period end.</param>
    /// <exception cref="DomainRuleException">The invoice is no longer editable.</exception>
    public void AddDomainRenewal(string description, decimal amount, int registeredDomainId, DateTimeOffset start, DateTimeOffset end) =>
        AddRenewal(InvoiceItem.CreateRenewal(description, amount, null, registeredDomainId, start, end, null));

    /// <summary>Appends a renewal line under the same editability rule as <see cref="AddItem"/>.</summary>
    /// <param name="item">The renewal line.</param>
    /// <exception cref="DomainRuleException">The invoice is no longer editable.</exception>
    private void AddRenewal(InvoiceItem item)
    {
        EnsureEditable();

        _items.Add(item);
        RecalculateTotals();
    }

    /// <summary>
    /// Removes a line item by ID and recalculates totals. The applied credit may then be more than
    /// what is left to pay; the caller returns <see cref="ExcessCredit"/> to the client's balance
    /// in the same save.
    /// </summary>
    /// <param name="itemId">Id of the line item to remove.</param>
    /// <exception cref="DomainRuleException">
    /// The invoice is no longer editable, has no such line, or would charge less than the payments it already took.
    /// </exception>
    public void RemoveItem(int itemId)
    {
        EnsureEditable();

        var item = _items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new DomainRuleException(BillingErrors.InvoiceItemNotFound, $"Invoice item {itemId} not found.");
        EnsureChargeCoversPayments(SubTotal - item.Amount, TaxRate);
        _items.Remove(item);
        RecalculateTotals();
    }

    /// <summary>
    /// Lets a domain renewal line left claimed after an unknown registrar outcome be tried again, on a staff
    /// decision made after checking the registrar. Only the claim is cleared: the line stays unapplied and
    /// unpaid status is untouched, so the next renewal sweep renews the domain.
    /// </summary>
    /// <param name="itemId">Id of the renewal line whose claim is released.</param>
    /// <exception cref="DomainRuleException">
    /// <see cref="BillingErrors.InvoiceItemNotFound"/> when the invoice has no such line, or
    /// <see cref="BillingErrors.RenewalClaimNotHeld"/> when the line is not a domain renewal, is already applied, or is not claimed.
    /// </exception>
    public void ReleaseRenewalClaim(int itemId)
    {
        var item = _items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new DomainRuleException(BillingErrors.InvoiceItemNotFound, $"Invoice item {itemId} not found.");

        if (item.RegisteredDomainId is null || !item.IsRenewal || item.RenewalAppliedAt is not null || item.RenewalAttemptAt is null)
        {
            throw new DomainRuleException(
                BillingErrors.RenewalClaimNotHeld,
                $"Invoice item {itemId} is not a domain renewal line left claimed.");
        }

        item.ReleaseRenewalClaim();
    }

    /// <summary>
    /// Updates an existing line item and recalculates totals. A lower price may leave the applied
    /// credit above what is left to pay; the caller returns <see cref="ExcessCredit"/> to the
    /// client's balance in the same save.
    /// </summary>
    /// <param name="itemId">Id of the line item to change.</param>
    /// <param name="description">New line text.</param>
    /// <param name="unitPrice">New price of one unit, in the invoice currency.</param>
    /// <param name="quantity">New number of units.</param>
    /// <exception cref="DomainRuleException">
    /// The invoice is no longer editable, has no such line, or would charge less than the payments it already took.
    /// </exception>
    public void UpdateItem(int itemId, string description, decimal unitPrice, int quantity)
    {
        EnsureEditable();

        var item = _items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new DomainRuleException(BillingErrors.InvoiceItemNotFound, $"Invoice item {itemId} not found.");
        EnsureChargeCoversPayments(SubTotal - item.Amount + (unitPrice * quantity), TaxRate);
        item.Update(description, unitPrice, quantity);
        RecalculateTotals();
    }

    /// <summary>
    /// Records a payment against this invoice, full or partial. The invoice turns Paid only once
    /// the recorded payments cover <see cref="Total"/>; until then it stays open and takes further
    /// payments.
    /// </summary>
    /// <param name="date">When the payment was made.</param>
    /// <param name="gateway">Name of the payment gateway or method.</param>
    /// <param name="transactionId">Gateway reference of the payment.</param>
    /// <param name="amount">Amount paid, in the invoice currency.</param>
    /// <param name="fees">Gateway fees charged on the payment.</param>
    /// <param name="notes">Free-form note, or null.</param>
    /// <param name="source">Where the payment came from: <see cref="TransactionSource.Manual"/> (staff recorded it) or <see cref="TransactionSource.GatewayPayment"/>.</param>
    /// <returns>The client ledger row for this payment, to be saved with the invoice.</returns>
    /// <exception cref="DomainRuleException">
    /// The invoice is not open for payment, or <paramref name="amount"/> is more than <see cref="AmountDue"/>.
    /// A manual overpayment is refused rather than parked; money meant for the balance is added there
    /// directly. A gateway that took more than was due is not refused: its completion settles the
    /// invoice and credits the surplus to the client's balance.
    /// </exception>
    public Transaction AddPayment(
        DateTimeOffset date,
        string gateway,
        string transactionId,
        decimal amount,
        decimal fees,
        string? notes,
        TransactionSource source)
    {
        EnsurePayable();

        if (amount > AmountDue)
        {
            throw new DomainRuleException(
                BillingErrors.InvoicePaymentExceedsDue, $"Payment {amount} is more than the {AmountDue} still owed.");
        }

        var tx = InvoiceTransaction.Create(Id, date, gateway, transactionId, amount, InvoiceTransactionType.Payment, fees, notes);
        _transactions.Add(tx);
        PaymentMethod ??= gateway;
        if (PaymentsRecorded >= Total)
        {
            PaymentMethod = gateway;
            ApplyPaid(transactionId, date);
        }

        return Transaction.CreateInvoicePayment(this, date, gateway, transactionId, amount, fees, source);
    }

    /// <summary>
    /// Moves the invoice's creation and issue dates to an earlier moment, for invoices imported or
    /// seeded from history rather than raised now.
    /// </summary>
    /// <param name="createdAt">The moment the invoice was really raised (UTC).</param>
    public void Backdate(DateTimeOffset createdAt)
    {
        CreatedAt = createdAt;
        InvoiceDate = createdAt;
    }

    /// <summary>
    /// Carries over the tax and credit an invoice held in the billing system it is imported from,
    /// so the imported total is the one the client was billed rather than one recomputed here at
    /// <see cref="TaxRate"/>. The line items are added first; a later edit of the lines recomputes
    /// the tax from <see cref="TaxRate"/> as for any invoice. The lines are given the rate the imported tax amounts to,
    /// so a line never shows a tax amount at a rate of 0.
    /// </summary>
    /// <param name="tax">Tax the source charged, in the invoice currency.</param>
    /// <param name="credit">Account credit the source applied, in the invoice currency.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="tax"/> or <paramref name="credit"/> is negative.</exception>
    /// <exception cref="DomainRuleException">The invoice is not Draft or Unpaid, or already took a payment.</exception>
    public void ImportTotals(decimal tax, decimal credit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tax);
        ArgumentOutOfRangeException.ThrowIfNegative(credit);
        EnsureEditable();
        EnsureNoPayments();

        Tax = CurrencyCode.RoundToMinorUnits(tax, Currency);
        Credit = credit;
        Total = CurrencyCode.RoundToMinorUnits(SubTotal + Tax - Credit, Currency);

        // The source's tax is the truth, so the lines carry the rate it amounts to, not the rate the invoice was set to.
        // A tax many times the sub-total (a tax-only adjustment) would not fit the line's rate column, so the rate is
        // capped there; the tax amounts stay exact.
        var importedRate = SubTotal == 0m ? 0m : Math.Round(Tax * 100 / SubTotal, 2, MidpointRounding.AwayFromZero);
        ShareTaxOverLines(Math.Min(importedRate, InvoiceItem.MaxTaxRate));
    }

    /// <summary>
    /// Updates invoice options (issue date, due date, payment method, tax rate).
    /// </summary>
    /// <param name="invoiceDate">Issue date.</param>
    /// <param name="dueDate">Date payment is due.</param>
    /// <param name="paymentMethod">Gateway module chosen for the invoice; null or blank when none is.</param>
    /// <param name="taxRate">Tax percentage applied to the subtotal.</param>
    /// <remarks>
    /// A lower rate may leave the applied credit above what is left to pay; the caller returns
    /// <see cref="ExcessCredit"/> to the client's balance in the same save.
    /// </remarks>
    /// <exception cref="DomainRuleException">
    /// The tax rate changes on an invoice that is no longer editable, or would make it charge less
    /// than the payments it already took.
    /// </exception>
    public void UpdateOptions(DateTimeOffset invoiceDate, DateTimeOffset dueDate, string? paymentMethod, decimal taxRate)
    {
        // Dates and the method are bookkeeping and stay editable; the rate moves the total, so it
        // follows the same rule as the lines.
        if (taxRate != TaxRate)
        {
            ApplyTaxRate(taxRate);
        }

        InvoiceDate = invoiceDate;
        DueDate = dueDate;
        PaymentMethod = string.IsNullOrWhiteSpace(paymentMethod) ? null : paymentMethod;
        RecalculateTotals();
    }

    /// <summary>
    /// Fixes the tax percentage of the invoice and recomputes its totals. The new-invoice handlers call it once the lines are added,
    /// with the rate the client's country is due at that moment, so the rate stays on the invoice when the rules change later.
    /// </summary>
    /// <param name="taxRate">Tax percentage applied to the subtotal. A rate above zero ends the reverse charge on the invoice, which would otherwise state that no tax was charged on a taxed invoice.</param>
    /// <exception cref="DomainRuleException">
    /// The invoice is no longer editable, or the rate would make it charge less than the payments it already took.
    /// </exception>
    public void ApplyTaxRate(decimal taxRate)
    {
        EnsureEditable();
        EnsureChargeCoversPayments(SubTotal, taxRate);

        TaxRate = taxRate;
        if (taxRate > 0)
        {
            ReverseCharge = false;
            ClientVatNumber = null;
        }

        RecalculateTotals();
    }

    /// <summary>
    /// Fixes the tax percentage of an invoice whose lines were priced with the tax already in them: the lines' total is
    /// turned into the amount before tax at <paramref name="taxRate"/> (the one whose tax added back makes the total, when
    /// the currency's minor unit allows one), shared over the lines in proportion to their prices, then the rate is applied as by
    /// <see cref="ApplyTaxRate"/>. The invoice so charges what the prices said whatever the quantities are, to the single minor
    /// unit at most where no amount before tax gives that total. Called once the lines are added, like <see cref="ApplyTaxRate"/>.
    /// </summary>
    /// <param name="taxRate">The tax percentage the line prices include; above zero.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="taxRate"/> is not above zero.</exception>
    /// <exception cref="DomainRuleException">
    /// The invoice is no longer editable, or the rate would make it charge less than the payments it already took.
    /// </exception>
    public void ApplyTaxIncludedRate(decimal taxRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(taxRate);
        EnsureEditable();

        var listedTotal = _items.Sum(i => i.Amount);
        var netTotal = NetOf(CurrencyCode.RoundToMinorUnits(listedTotal, Currency), taxRate);
        var runningListed = 0m;
        var shared = 0m;
        foreach (var item in _items)
        {
            runningListed += item.Amount;
            var runningNet = listedTotal == 0m ? 0m : CurrencyCode.RoundToMinorUnits(netTotal * runningListed / listedTotal, Currency);
            item.ExcludeTax(runningNet - shared);
            shared = runningNet;
        }

        ApplyTaxRate(taxRate);
    }

    /// <summary>
    /// Raises the invoice under the reverse charge: no tax is added and the invoice records the client's VAT number, so
    /// it can state that the client accounts for the VAT. Like <see cref="ApplyTaxRate"/> it is called once the lines are
    /// added, and it fixes the answer for good, whatever happens later to the client's number.
    /// </summary>
    /// <param name="clientVatNumber">The client's VAT number, as it stands on the client; not blank.</param>
    /// <exception cref="ArgumentException"><paramref name="clientVatNumber"/> is blank.</exception>
    /// <exception cref="DomainRuleException">The invoice is no longer editable.</exception>
    public void ApplyReverseCharge(string clientVatNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientVatNumber);

        ApplyTaxRate(0m);
        ReverseCharge = true;
        ClientVatNumber = clientVatNumber.Trim();
    }

    /// <summary>
    /// Applies a credit amount to the invoice, reducing the total owed. Never more than
    /// <see cref="AmountDue"/>, so the total cannot drop below what was already paid.
    /// </summary>
    /// <param name="amount">Credit to apply, in the invoice currency.</param>
    /// <exception cref="ArgumentException"><paramref name="amount"/> is not positive.</exception>
    /// <exception cref="DomainRuleException">
    /// The invoice is not Draft, Unpaid or Overdue, or <paramref name="amount"/> is more than it still owes.
    /// </exception>
    public void ApplyCredit(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentException("Credit amount must be positive.", nameof(amount));
        }

        if (IsCreditTopUp)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceTopUpNoCredit, "Credit cannot be applied to a credit top-up invoice.");
        }

        if (Status is not (InvoiceStatus.Draft or InvoiceStatus.Unpaid or InvoiceStatus.Overdue))
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceNotEditable, $"Cannot apply credit to an invoice with status {Status}.");
        }

        if (amount > AmountDue)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceCreditExceedsDue, $"Credit {amount} is more than the {AmountDue} still owed.");
        }

        Credit += amount;
        RecalculateTotals();
    }

    /// <summary>
    /// Removes a credit amount from the invoice, never more than the credit it holds.
    /// </summary>
    /// <param name="amount">Credit to take back, in the invoice currency.</param>
    /// <returns>The credit actually removed, which the caller returns to the client's balance.</returns>
    /// <exception cref="ArgumentException"><paramref name="amount"/> is not positive.</exception>
    /// <exception cref="DomainRuleException">The invoice is not Draft, Unpaid or Overdue, the same rule as <see cref="ApplyCredit"/>.</exception>
    public decimal RemoveCredit(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentException("Amount must be positive.", nameof(amount));
        }

        if (Status is not (InvoiceStatus.Draft or InvoiceStatus.Unpaid or InvoiceStatus.Overdue))
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceNotEditable, $"Cannot remove credit from an invoice with status {Status}.");
        }

        var removed = Math.Min(amount, Credit);
        Credit -= removed;
        RecalculateTotals();
        return removed;
    }

    /// <summary>
    /// Updates or clears the invoice notes.
    /// </summary>
    /// <param name="notes">The new note, or null to clear it.</param>
    public void UpdateNotes(string? notes) => Notes = notes;

    /// <summary>
    /// Marks paid an invoice that owes nothing more (credit or the recorded payments already cover
    /// it), without a ledger row, and raises <see cref="PaymentReceivedEvent"/>. A stored gateway
    /// session is kept (see <see cref="Settle"/>). An invoice that still owes
    /// money is paid through <see cref="Settle"/>, which records the rest and shapes the ledger row,
    /// so a Paid invoice is always paid in full.
    /// </summary>
    /// <param name="gatewayTransactionId">Reference of the payment.</param>
    /// <param name="paidAt">When the payment was received (UTC).</param>
    /// <exception cref="DomainRuleException">The invoice is not Unpaid or Overdue, or <see cref="AmountDue"/> is not zero.</exception>
    public void MarkPaid(string gatewayTransactionId, DateTimeOffset paidAt)
    {
        EnsurePayable();

        if (AmountDue != 0)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceAmountStillDue, $"Invoice still owes {AmountDue}; settle it instead.");
        }

        ApplyPaid(gatewayTransactionId, paidAt);
    }

    /// <summary>
    /// Records an invoice that was paid before it reached this system (imported or seeded history):
    /// it turns Paid without a payment row or ledger row, because the money was taken and booked
    /// where the history comes from. <see cref="AmountPaid"/> then counts the whole
    /// <see cref="Total"/>, which only holds while no payment is recorded on it. Raises
    /// <see cref="PaymentReceivedEvent"/> like any payment.
    /// </summary>
    /// <param name="reference">Reference of the historical payment.</param>
    /// <param name="paidAt">When the history was recorded (UTC).</param>
    /// <exception cref="DomainRuleException">
    /// The invoice is not Unpaid or Overdue, or already took a payment here (it is settled instead).
    /// </exception>
    public void RecordPaidHistory(string reference, DateTimeOffset paidAt)
    {
        EnsurePayable();
        EnsureNoPayments();
        ApplyPaid(reference, paidAt);
    }

    /// <summary>
    /// Marks paid an open invoice whose recorded payments already cover it, under the reference of
    /// its latest payment, and raises <see cref="PaymentReceivedEvent"/>. A credit or a line or tax
    /// change can bring <see cref="AmountDue"/> to zero after a partial payment, and two payments
    /// saved at the same moment each see only themselves; nothing is owed then, so the invoice must
    /// not stay open, go overdue and suspend a client who has paid. Adds no payment and no ledger row.
    /// </summary>
    /// <param name="paidAt">When the invoice became covered (UTC).</param>
    /// <returns>
    /// <see langword="true"/> when the invoice was settled; <see langword="false"/> when it is not open,
    /// has no recorded payment, or still owes money.
    /// </returns>
    public bool SettleIfCovered(DateTimeOffset paidAt)
    {
        var lastPayment = _transactions.LastOrDefault(t => t.Type == InvoiceTransactionType.Payment);
        if (!IsPayable || lastPayment is null || AmountDue > 0)
        {
            return false;
        }

        ApplyPaid(lastPayment.TransactionId, paidAt);
        return true;
    }

    /// <summary>
    /// Settles the invoice with the money still due: marks it paid, raises
    /// <see cref="PaymentReceivedEvent"/> and returns the client ledger row for the amount taken,
    /// so "invoice is Paid" and "ledger row exists" are written in the same save. Every path that
    /// takes the remaining money in one go (gateway completion, a saved card, a bulk mark-paid)
    /// settles here.
    /// </summary>
    /// <param name="paymentMethod">Payment method or gateway name recorded on the ledger row.</param>
    /// <param name="reference">Reference of the payment.</param>
    /// <param name="paidAt">When the payment was received (UTC).</param>
    /// <param name="source">Where the payment came from: <see cref="TransactionSource.Manual"/> (staff settled it) or <see cref="TransactionSource.GatewayPayment"/> for money a gateway took.</param>
    /// <param name="throughGatewaySession">True only when the stored gateway session's own completion takes the payment; it is then remembered in <see cref="GatewaySessionPaymentReference"/>.</param>
    /// <remarks>
    /// A stored hosted-gateway session is kept whichever path settles the invoice. When the session
    /// took the money, refunds find that gateway through it; when another path paid first, a payment
    /// the session takes later is still matched by the gateway completion, which credits it to the
    /// client's balance instead of losing it. Which gateway took the money is read from the recorded
    /// payments (<see cref="WasPaidThrough"/>), never from the session alone.
    /// </remarks>
    /// <returns>The ledger row, or <see langword="null"/> when nothing was due (a zero total).</returns>
    /// <exception cref="DomainRuleException">The invoice is not Unpaid or Overdue.</exception>
    public Transaction? Settle(
        string paymentMethod,
        string reference,
        DateTimeOffset paidAt,
        TransactionSource source,
        bool throughGatewaySession = false)
    {
        EnsurePayable();

        var taken = AmountDue;
        if (taken <= 0)
        {
            ApplyPaid(reference, paidAt);
            RecordSessionPayment(reference, throughGatewaySession);
            return null;
        }

        // The invoice's own payment history must hold every amount it took, so that AmountPaid and
        // RefundableAmount stay right after a partial AddPayment followed by a settlement.
        _transactions.Add(InvoiceTransaction.Create(
            Id, paidAt, paymentMethod, reference, taken, InvoiceTransactionType.Payment, 0m, null));
        PaymentMethod = paymentMethod;
        ApplyPaid(reference, paidAt);
        RecordSessionPayment(reference, throughGatewaySession);
        return Transaction.CreateInvoicePayment(this, paidAt, paymentMethod, reference, taken, 0m, source);
    }

    /// <summary>
    /// Remembers the reference the stored gateway session's own payment settled the invoice under, so a later read of that
    /// session finds its payment and never another one taken through the same gateway.
    /// </summary>
    /// <param name="reference">Reference of the payment that settled the invoice.</param>
    /// <param name="throughGatewaySession">Whether the payment came through the stored gateway session's completion.</param>
    private void RecordSessionPayment(string reference, bool throughGatewaySession)
    {
        if (throughGatewaySession)
        {
            GatewaySessionPaymentReference = reference;
        }
    }

    /// <summary>
    /// Records that the client chose to pay by manual bank transfer: the invoice leaves Unpaid or Overdue for
    /// <see cref="InvoiceStatus.PaymentPending"/> and waits for staff to confirm the money arrived. Choosing it again while
    /// it already waits changes nothing, so a double click is harmless. The invoice is not payable while it waits, so no
    /// other payment can start beside the transfer.
    /// </summary>
    /// <param name="at">When the client chose it (UTC).</param>
    /// <returns>
    /// <see langword="true"/> when the invoice began waiting now and the caller should announce it;
    /// <see langword="false"/> when it was already waiting.
    /// </returns>
    /// <exception cref="DomainRuleException"><c>INVOICE_NOT_PAYABLE</c> when the invoice is neither Unpaid nor Overdue, <c>INVOICE_NOTHING_DUE</c> when it owes nothing.</exception>
    public bool RequestBankTransfer(DateTimeOffset at)
    {
        if (IsBankTransferPending)
        {
            return false;
        }

        EnsurePayable();
        if (AmountDue <= 0m)
        {
            throw new DomainRuleException(BillingErrors.InvoiceNothingDue, "Invoice owes nothing, so there is nothing to transfer.");
        }

        Status = InvoiceStatus.PaymentPending;
        BankTransferRequestedAt = at;
        AddDomainEvent(new BankTransferRequestedEvent(Id, ClientId, BankTransferReference) { OccurredAt = at });
        return true;
    }

    /// <summary>
    /// Confirms that the manual bank transfer arrived: the invoice returns to open for the length of this call and is settled
    /// through <see cref="Settle"/>, the one path every full payment takes, so the payment history, the ledger row,
    /// <see cref="PaymentReceivedEvent"/> and fulfilment behave exactly as for any other payment.
    /// </summary>
    /// <param name="paidAt">When staff confirmed the money (UTC).</param>
    /// <returns>The client ledger row for the amount taken, to be saved with the invoice; null when nothing was due.</returns>
    /// <exception cref="DomainRuleException">
    /// <c>INVOICE_BANK_TRANSFER_NOT_PENDING</c> when no bank transfer is waiting, which is also the answer to a second confirm.
    /// </exception>
    public Transaction? ConfirmBankTransfer(DateTimeOffset paidAt)
    {
        EnsureBankTransferPending();

        // Back to open first: Settle takes money only from an open invoice, and the wait ends with this call either way.
        ReturnFromBankTransfer(paidAt);

        // The confirmed transfer is the method even when nothing was due and Settle records no payment: the wait already showed it.
        PaymentMethod = PaymentMethodNames.BankTransfer;

        var ledgerRow = Settle(PaymentMethodNames.BankTransfer, BankTransferReference, paidAt, TransactionSource.Manual);
        AddDomainEvent(new BankTransferConfirmedEvent(Id, ClientId, BankTransferReference) { OccurredAt = paidAt });
        return ledgerRow;
    }

    /// <summary>
    /// Rejects the manual bank transfer: the money did not arrive. The invoice returns to open (<see cref="InvoiceStatus.Overdue"/>
    /// when its due date has passed, otherwise <see cref="InvoiceStatus.Unpaid"/>), so the client can pay again by any method,
    /// and the reason is announced for the client's mail.
    /// </summary>
    /// <param name="note">The reason staff give the client.</param>
    /// <param name="at">When staff rejected it (UTC).</param>
    /// <exception cref="DomainRuleException">
    /// <c>INVOICE_BANK_TRANSFER_NOT_PENDING</c> when no bank transfer is waiting.
    /// </exception>
    public void RejectBankTransfer(string note, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(note);

        EnsureBankTransferPending();

        ReturnFromBankTransfer(at);
        AddDomainEvent(new BankTransferRejectedEvent(Id, ClientId, BankTransferReference, note) { OccurredAt = at });
    }

    /// <summary>
    /// Ends a bank transfer wait that nobody answered in time: the invoice returns to open exactly as after a rejection, so
    /// the overdue and suspension flow runs again, and the client is told through the rejection mail with a fixed reason.
    /// </summary>
    /// <param name="at">When the wait lapsed (UTC).</param>
    /// <exception cref="DomainRuleException"><c>INVOICE_BANK_TRANSFER_NOT_PENDING</c> when no bank transfer is waiting.</exception>
    public void LapseBankTransfer(DateTimeOffset at)
    {
        EnsureBankTransferPending();

        ReturnFromBankTransfer(at);
        AddDomainEvent(new BankTransferRejectedEvent(Id, ClientId, BankTransferReference, BankTransferLapsedNote) { OccurredAt = at });
    }

    /// <summary>
    /// Ends a bank transfer wait because a hosted gateway session took the money first: the wait is dropped without an
    /// announcement and the invoice is open again, so the caller settles it with the gateway payment through <see cref="Settle"/>.
    /// </summary>
    /// <param name="at">When the gateway payment was seen (UTC).</param>
    /// <exception cref="DomainRuleException"><c>INVOICE_BANK_TRANSFER_NOT_PENDING</c> when no bank transfer is waiting.</exception>
    public void WithdrawBankTransfer(DateTimeOffset at)
    {
        EnsureBankTransferPending();

        ReturnFromBankTransfer(at);
    }

    /// <summary>
    /// Closes the bank transfer wait: the invoice is open again, Overdue when its due date has passed (the overdue notice was
    /// sent, or the overdue job sends it, so none is raised here) and Unpaid otherwise.
    /// </summary>
    /// <param name="at">When the wait ended (UTC).</param>
    private void ReturnFromBankTransfer(DateTimeOffset at)
    {
        Status = DueDate < at ? InvoiceStatus.Overdue : InvoiceStatus.Unpaid;
        BankTransferRequestedAt = null;
    }

    /// <summary>Clears the stored hosted-gateway session fields and the reconciliation bookkeeping of that session.</summary>
    private void ClearGatewaySession()
    {
        GatewaySessionPaymentReference = null;
        GatewayModule = null;
        GatewayOrderId = null;
        GatewayStartedAt = null;
        ResetGatewayChecks();
    }

    /// <summary>Forgets what the reconciler recorded about the previous session, so a new session starts with a clean back-off.</summary>
    private void ResetGatewayChecks()
    {
        GatewayCheckedAt = null;
        GatewayCheckCount = 0;
        GatewayConcludedAt = null;
        GatewayStalledNotifiedAt = null;
        GatewayUnreferencedNotifiedAt = null;
        GatewayReversalNotifiedAt = null;
        GatewayFailureReason = null;
    }

    /// <summary>
    /// Records that the reconciler asked the gateway about the latest session: when, one more ask for
    /// the back-off, and, when the gateway gave a final answer that left the invoice unpaid, that the
    /// session is concluded and is not asked about again.
    /// </summary>
    /// <param name="checkedAt">When the gateway was asked, UTC.</param>
    /// <param name="concluded">Whether the gateway's answer was final (declined or expired).</param>
    public void RecordGatewayCheck(DateTimeOffset checkedAt, bool concluded)
    {
        GatewayCheckedAt = checkedAt;
        GatewayCheckCount++;
        if (concluded)
        {
            GatewayConcludedAt = checkedAt;
        }
    }

    /// <summary>
    /// Records why the gateway did not take the latest session's last attempt, so the client can be told why. A null reason
    /// leaves a reason recorded earlier for the same session in place: a later answer without one does not mean the cause
    /// went away.
    /// </summary>
    /// <param name="reason">The reason the plugin reported, or null when it reported none.</param>
    public void RecordGatewayFailure(GatewayFailureReason? reason)
    {
        if (reason is { } known)
        {
            GatewayFailureReason = known;
        }
    }

    /// <summary>Records that staff were told the latest session stayed pending for an unusual time.</summary>
    /// <param name="notifiedAt">When staff were told, UTC.</param>
    public void MarkGatewayStalledNotified(DateTimeOffset notifiedAt)
    {
        GatewayStalledNotifiedAt = notifiedAt;
    }

    /// <summary>Records that staff were told the latest session reported a payment as paid with no reference to record it under.</summary>
    /// <param name="notifiedAt">When staff were told, UTC.</param>
    public void MarkGatewayUnreferencedNotified(DateTimeOffset notifiedAt)
    {
        GatewayUnreferencedNotifiedAt = notifiedAt;
    }

    /// <summary>Records that staff were told the latest session's payment was reported as no longer paid after the invoice was settled through it.</summary>
    /// <param name="notifiedAt">When staff were told, UTC.</param>
    public void MarkGatewayReversalNotified(DateTimeOffset notifiedAt)
    {
        GatewayReversalNotifiedAt = notifiedAt;
    }

    /// <summary>
    /// Records a new hosted-gateway payment attempt. Each attempt overwrites the previous
    /// session: the gateway rejects reused order numbers, so retries always re-register.
    /// </summary>
    /// <param name="module">The payment plugin id (e.g. "bank-gateway").</param>
    /// <param name="gatewayOrderId">The gateway-side order id returned at registration.</param>
    /// <param name="startedAt">When the attempt was registered with the gateway, UTC.</param>
    /// <exception cref="InvalidOperationException">Thrown when the invoice is not payable.</exception>
    public void SetGatewaySession(string module, string gatewayOrderId, DateTimeOffset startedAt)
    {
        if (!IsPayable)
        {
            throw new InvalidOperationException($"Cannot start a gateway payment for an invoice in status {Status}.");
        }

        GatewayModule = module;
        GatewayOrderId = gatewayOrderId;
        GatewayStartedAt = startedAt;
        ResetGatewayChecks();
    }

    /// <summary>
    /// Transitions the invoice from Unpaid to Overdue and raises <see cref="InvoiceOverdueEvent"/>.
    /// If already Overdue, this is a no-op.
    /// </summary>
    /// <param name="now">The current moment (UTC), stamped on the overdue event.</param>
    public void MarkOverdue(DateTimeOffset now)
    {
        if (Status == InvoiceStatus.Overdue)
        {
            return;
        }

        if (Status != InvoiceStatus.Unpaid)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceNotUnpaid,
                $"Only Unpaid invoices can be marked overdue; current status is {Status}.");
        }

        Status = InvoiceStatus.Overdue;
        AddDomainEvent(new InvoiceOverdueEvent(Id, ClientId) { OccurredAt = now });
    }

    /// <summary>
    /// Marks an overdue invoice lapsed: it stayed unpaid past its grace period, so the period it billed was
    /// never paid for. Sets <see cref="LapsedAt"/> and raises <see cref="SubscriptionLapsedEvent"/>. Marking an
    /// invoice that has already lapsed is a no-op, so a sweep that runs twice reports it once. The status stays
    /// Overdue: the debt is still owed and can still be paid.
    /// </summary>
    /// <param name="now">The current moment (UTC); becomes <see cref="LapsedAt"/> and is stamped on the event.</param>
    /// <exception cref="DomainRuleException">
    /// <see cref="BillingErrors.InvoiceNotOverdue"/> when the invoice has not lapsed yet and is not Overdue.
    /// </exception>
    public void MarkLapsed(DateTimeOffset now)
    {
        // Checked before the status: an invoice paid after it lapsed is no longer Overdue, and asking again
        // must still answer that it has lapsed rather than refuse a fact that stands.
        if (LapsedAt is not null)
        {
            return;
        }

        if (Status != InvoiceStatus.Overdue)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceNotOverdue,
                $"Only Overdue invoices can be marked lapsed; current status is {Status}.");
        }

        LapsedAt = now;
        AddDomainEvent(new SubscriptionLapsedEvent(Id, ClientId, HasDigitalItems) { OccurredAt = now });
    }

    /// <summary>
    /// Cancels the invoice so it will not be collected and raises <see cref="InvoiceCancelledEvent"/>. Applied credit stays
    /// on the invoice; the caller takes it back with <see cref="RemoveCredit"/> first so the client does not lose it.
    /// </summary>
    /// <param name="now">The moment the invoice is cancelled (UTC).</param>
    /// <exception cref="DomainRuleException">See <see cref="EnsureCancellable"/>.</exception>
    public void Cancel(DateTimeOffset now)
    {
        EnsureCancellable();
        Status = InvoiceStatus.Cancelled;

        // Deferred like the creation event: an invoice cancelled before its first save has no id yet.
        AddDomainEvent(() => new InvoiceCancelledEvent(Id, ClientId) { OccurredAt = now });
    }

    /// <summary>
    /// The code a cancel of this invoice is refused with, or <see langword="null"/> when it may be cancelled:
    /// only a draft, unpaid or overdue invoice that took no payment.
    /// </summary>
    public string? CancelRefusalCode =>
        Status is not (InvoiceStatus.Draft or InvoiceStatus.Unpaid or InvoiceStatus.Overdue)
            ? BillingErrors.InvoiceCancelNotAllowed
            : PaymentsRecorded > 0 ? BillingErrors.InvoiceHasPayments : null;

    /// <summary>
    /// Refuses a cancel that <see cref="CanCancel"/> does not allow, naming why. A caller that must
    /// return credit before cancelling asks here first, so the refusal comes before anything moves.
    /// </summary>
    /// <exception cref="DomainRuleException">
    /// <c>INVOICE_CANCEL_NOT_ALLOWED</c> when the invoice is paid, refunded or already cancelled;
    /// <c>INVOICE_HAS_PAYMENTS</c> when it is open but a payment is already recorded on it (<see cref="EnsureNoPayments"/>).
    /// </exception>
    public void EnsureCancellable()
    {
        if (CancelRefusalCode == BillingErrors.InvoiceCancelNotAllowed)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceCancelNotAllowed, $"Cannot cancel an invoice with status {Status}.");
        }

        EnsureNoPayments();
    }

    /// <summary>
    /// Reverses a paid invoice back to Unpaid status. Also clears any retained gateway
    /// session: a settled invoice keeps its
    /// <see cref="GatewayModule"/>/<see cref="GatewayOrderId"/>/<see cref="GatewayStartedAt"/>
    /// so refund/reconciliation code can find the paying gateway, but once an admin reverses
    /// that payment there is no longer a live payment to reconcile. Leaving the session behind
    /// would let the reconciler, which keeps asking about pending gateway sessions, see
    /// what still looks like an in-flight payment, re-query the gateway, and silently re-mark
    /// the invoice Paid again, undoing the reversal.
    /// </summary>
    /// <remarks>
    /// Only an invoice closed without payment rows (credit, imported history) can be reopened this
    /// way. Recorded payments would keep <see cref="AmountDue"/> at zero on a reopened invoice; they
    /// are undone by deleting the payment or refunding it, never here.
    /// </remarks>
    /// <exception cref="DomainRuleException">
    /// <c>INVOICE_NOT_PAID</c> when the invoice is not Paid; <c>INVOICE_HAS_PAYMENTS</c> when a payment is recorded on it.
    /// </exception>
    public void MarkUnpaid()
    {
        if (Status != InvoiceStatus.Paid)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceNotPaid,
                $"Only Paid invoices can be marked Unpaid; current status is {Status}.");
        }

        EnsureNoPayments();

        Status = InvoiceStatus.Unpaid;
        PaidAt = null;
        GatewayTransactionId = null;
        ClearGatewaySession();
    }

    /// <summary>
    /// Gets whether a payment taken through <paramref name="gateway"/> can be reversed on this invoice without a person
    /// deciding: the invoice is Paid (not refunded in part or whole), it is not a credit top-up (whose money already sits on
    /// the client's balance), no refund or credit note touched it and none is in flight, and the gateway still holds a net
    /// payment on it. Anything else is ambiguous (the host cannot tell its own refund from the gateway's reversal), so staff
    /// are told instead. A gateway refund handed off to a <see cref="PendingGatewayRefund"/> lives outside the invoice, so the
    /// caller says whether one is open; while it is, reversing as well could pay the same money out twice.
    /// </summary>
    /// <param name="gateway">The gateway (payment plugin id) the payment was taken through.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="hasPendingGatewayRefund">Whether a gateway refund of this invoice is still waiting for its payout.</param>
    /// <returns>
    /// <see langword="true"/> when a reversal of a session of the gateway is possible at all; whether one session's payment
    /// can be reversed is <see cref="CanReverseGatewayPayment(string, IReadOnlyCollection{string}, DateTimeOffset, bool)"/>.
    /// </returns>
    public bool CanReverseGatewayPayment(string gateway, DateTimeOffset now, bool hasPendingGatewayRefund) =>
        MayReverseGatewayPayment(now, hasPendingGatewayRefund) && NetPaidThrough(gateway) > 0m;

    /// <summary>
    /// Gets whether the payment one gateway session took can be reversed: the conditions of
    /// <see cref="CanReverseGatewayPayment(string, DateTimeOffset, bool)"/>, and the payments recorded under that session's
    /// references are still held net of their reversals. Payments other sessions of the same gateway took are not counted.
    /// </summary>
    /// <param name="gateway">The gateway (payment plugin id) the payment was taken through.</param>
    /// <param name="sessionReferences">
    /// The references the session's payments are recorded under: its gateway order id and the transaction id the gateway
    /// reported for it, as the status read that confirmed the reversal answered them.
    /// </param>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="hasPendingGatewayRefund">Whether a gateway refund of this invoice is still waiting for its payout.</param>
    /// <returns><see langword="true"/> when <see cref="ReverseGatewayPayment"/> may run for that session.</returns>
    public bool CanReverseGatewayPayment(
        string gateway, IReadOnlyCollection<string> sessionReferences, DateTimeOffset now, bool hasPendingGatewayRefund)
    {
        ArgumentNullException.ThrowIfNull(sessionReferences);
        return MayReverseGatewayPayment(now, hasPendingGatewayRefund) && NetPaidThrough(gateway, sessionReferences) > 0m;
    }

    /// <summary>
    /// Gets whether the payments one gateway session recorded on this invoice are still held net of their reversals; once
    /// the session's payment was reversed (or it never paid) nothing it reports can take money from the invoice.
    /// </summary>
    /// <param name="gateway">The gateway (payment plugin id) the session belongs to.</param>
    /// <param name="sessionReferences">The references the session's payments are recorded under.</param>
    /// <returns><see langword="true"/> when the session still holds a positive net payment on the invoice.</returns>
    public bool HoldsGatewaySessionPayment(string gateway, IReadOnlyCollection<string> sessionReferences)
    {
        ArgumentNullException.ThrowIfNull(sessionReferences);
        return NetPaidThrough(gateway, sessionReferences) > 0m;
    }

    /// <summary>
    /// Records that the gateway took back the payment one of its sessions made on this invoice (it failed after
    /// confirmation, or was charged back) and reopens the invoice: a <see cref="InvoiceTransactionType.Reversal"/> of what
    /// that session's payments still hold is added under the reference of that session's payment, the invoice turns Unpaid
    /// and owes that amount again, and the gateway session is cleared so neither the reconciler nor a repeated callback can
    /// settle or reverse the same session again. Payments other sessions took, through this gateway or another, stay paid.
    /// The caller must have confirmed the reversal with the plugin's own status read of that session; a callback alone is
    /// never enough.
    /// </summary>
    /// <param name="gateway">The gateway (payment plugin id) the payment was taken through.</param>
    /// <param name="sessionReferences">
    /// The references the reversed session's payments are recorded under: its gateway order id and the transaction id the
    /// gateway reported for it.
    /// </param>
    /// <param name="at">When the reversal was confirmed (UTC).</param>
    /// <param name="hasPendingGatewayRefund">Whether a gateway refund of this invoice is still waiting for its payout.</param>
    /// <returns>The client ledger row for the money taken back, to be saved with the invoice.</returns>
    /// <exception cref="DomainRuleException">
    /// <c>INVOICE_NOT_PAID</c> when <see cref="CanReverseGatewayPayment(string, IReadOnlyCollection{string}, DateTimeOffset, bool)"/>
    /// is false.
    /// </exception>
    public Transaction ReverseGatewayPayment(
        string gateway, IReadOnlyCollection<string> sessionReferences, DateTimeOffset at, bool hasPendingGatewayRefund)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gateway);
        if (!CanReverseGatewayPayment(gateway, sessionReferences, at, hasPendingGatewayRefund))
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceNotPaid,
                $"The payment through {gateway} cannot be reversed on invoice {Id} in status {Status}.");
        }

        var amount = NetPaidThrough(gateway, sessionReferences);
        var reference = _transactions
            .Last(t => IsSessionRow(t, InvoiceTransactionType.Payment, gateway, sessionReferences))
            .TransactionId;

        _transactions.Add(InvoiceTransaction.Create(
            Id, at, gateway, reference, amount, InvoiceTransactionType.Reversal, 0m, "Reversed by the gateway"));
        Status = InvoiceStatus.Unpaid;
        PaidAt = null;
        GatewayTransactionId = null;
        ClearGatewaySession();
        return Transaction.CreateInvoicePaymentReversal(this, at, gateway, reference, amount);
    }

    /// <summary>
    /// Gets whether nothing but the gateway's own payment stands in the way of a reversal: the invoice is plainly Paid, not a
    /// top-up, and no refund or credit note touched it or is in flight.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="hasPendingGatewayRefund">Whether a gateway refund of this invoice is still waiting for its payout.</param>
    /// <returns><see langword="true"/> when a reversal is not ruled out by the invoice itself.</returns>
    private bool MayReverseGatewayPayment(DateTimeOffset now, bool hasPendingGatewayRefund) =>
        !hasPendingGatewayRefund
        && Status == InvoiceStatus.Paid
        && !IsCreditTopUp
        && AmountRefunded == 0m
        && CreditNotedAmount == 0m
        && PendingRefundId is null
        && !IsRefundInFlight(now);

    /// <summary>Gets the payments recorded through one gateway less the reversals recorded against them, never negative.</summary>
    /// <param name="gateway">The gateway or payment method name the payments were recorded under.</param>
    /// <returns>The net amount the gateway still holds as paid on this invoice.</returns>
    private decimal NetPaidThrough(string gateway)
    {
        var paid = _transactions.Where(t => t.Type == InvoiceTransactionType.Payment && t.Gateway == gateway).Sum(t => t.Amount);
        var reversed = _transactions.Where(t => t.Type == InvoiceTransactionType.Reversal && t.Gateway == gateway).Sum(t => t.Amount);
        return Math.Max(0m, paid - reversed);
    }

    /// <summary>
    /// Gets the payments one gateway session recorded (lines under one of its references) less the reversals recorded under
    /// the same references, never negative.
    /// </summary>
    /// <param name="gateway">The gateway the payments were recorded under.</param>
    /// <param name="sessionReferences">The references the session's payments are recorded under.</param>
    /// <returns>The net amount the session still holds as paid on this invoice.</returns>
    private decimal NetPaidThrough(string gateway, IReadOnlyCollection<string> sessionReferences)
    {
        var paid = _transactions
            .Where(t => IsSessionRow(t, InvoiceTransactionType.Payment, gateway, sessionReferences))
            .Sum(t => t.Amount);
        var reversed = _transactions
            .Where(t => IsSessionRow(t, InvoiceTransactionType.Reversal, gateway, sessionReferences))
            .Sum(t => t.Amount);
        return Math.Max(0m, paid - reversed);
    }

    /// <summary>Whether a payment line is of one type, through one gateway, under one of a session's references.</summary>
    /// <param name="line">The payment line.</param>
    /// <param name="type">The line type wanted.</param>
    /// <param name="gateway">The gateway wanted.</param>
    /// <param name="sessionReferences">The session's references; a line with no reference never matches.</param>
    /// <returns><see langword="true"/> when the line belongs to the session.</returns>
    private static bool IsSessionRow(
        InvoiceTransaction line, InvoiceTransactionType type, string gateway, IReadOnlyCollection<string> sessionReferences) =>
        line.Type == type
        && line.Gateway == gateway
        && !string.IsNullOrWhiteSpace(line.TransactionId)
        && sessionReferences.Contains(line.TransactionId, StringComparer.Ordinal);

    /// <summary>
    /// Records a refund against this paid invoice, full or partial, never more than
    /// <see cref="RefundableAmount"/>. The invoice turns Refunded once the refunds cover everything
    /// it took; a refund that leaves part of the money turns it PartiallyRefunded, and a further
    /// refund of a PartiallyRefunded invoice is held to what is left.
    /// </summary>
    /// <param name="date">When the refund was made.</param>
    /// <param name="gateway">Name of the payment gateway or method.</param>
    /// <param name="transactionId">Gateway reference of the refund.</param>
    /// <param name="amount">Amount refunded, in the invoice currency.</param>
    /// <param name="fees">Gateway fees charged on the refund.</param>
    /// <param name="notes">Free-form note, or null.</param>
    /// <param name="addedToCredit">Whether the refund goes to the client's credit balance instead of back to the payer.</param>
    /// <param name="source">Where the refund came from: <see cref="TransactionSource.Manual"/> (no gateway money moved) or <see cref="TransactionSource.GatewayRefund"/>.</param>
    /// <param name="gatewayOrderId">The gateway-side order a gateway refund was paid back on, kept on the ledger row; <see langword="null"/> for any other refund.</param>
    /// <returns>The client ledger row for this refund, to be saved with the invoice.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> is not positive.</exception>
    /// <exception cref="DomainRuleException">
    /// The invoice is not Paid or PartiallyRefunded, the amount is more than can still be refunded,
    /// or another refund begun at a different moment is still in flight.
    /// </exception>
    public Transaction AddRefund(
        DateTimeOffset date, string gateway, string transactionId, decimal amount, decimal fees, string? notes, bool addedToCredit,
        TransactionSource source, string? gatewayOrderId = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        EnsureRefundable();

        if (amount > RefundableAmount)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceRefundExceedsPaid, $"Refund {amount} is more than the {RefundableAmount} still refundable.");
        }

        // A refund claimed through BeginRefund records its parts under the claim's own moment; any
        // other refund must wait until that one is answered.
        if (RefundStartedAt != date && IsRefundInFlight(date))
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceRefundConflict, "Another refund of this invoice is still waiting for its gateway.");
        }

        // Written on every refund, so the invoice row itself changes and a concurrent refund's save
        // fails the row's concurrency check instead of passing the same RefundableAmount twice.
        RefundStartedAt = date;

        // A recorded refund ends the attempt whose id the gateway was given.
        PendingRefundId = null;
        PendingRefundAmount = null;
        var tx = InvoiceTransaction.Create(Id, date, gateway, transactionId, amount, InvoiceTransactionType.Refund, fees, notes);
        _transactions.Add(tx);
        if (RefundableAmount == 0)
        {
            Refund();
        }
        else
        {
            Status = InvoiceStatus.PartiallyRefunded;
        }

        return Transaction.CreateInvoiceRefund(this, date, gateway, transactionId, amount, addedToCredit, source, gatewayOrderId);
    }

    /// <summary>
    /// Claims the invoice for a refund that must ask a gateway before it can be recorded. The caller
    /// saves the claim before the gateway call, so of two refunds racing on the same invoice only one
    /// gets to move money; the other fails the save or finds the claim held. The parts the gateway
    /// returns are then recorded with <see cref="AddRefund"/> under the same <paramref name="at"/>. A claim whose gateway call
    /// returned nothing is never given back early: a plugin reports a refusal and a fault alike by throwing, so the outcome
    /// is unknown and the claim, with its refund id, stays until <see cref="RefundClaimLease"/> runs out.
    /// </summary>
    /// <param name="at">When the refund begins (UTC); also the date its parts are recorded under.</param>
    /// <exception cref="DomainRuleException">The invoice is not Paid or PartiallyRefunded, or another refund is still in flight.</exception>
    public void BeginRefund(DateTimeOffset at)
    {
        EnsureRefundable();

        if (IsRefundInFlight(at))
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceRefundConflict, "Another refund of this invoice is still waiting for its gateway.");
        }

        RefundStartedAt = at;
    }

    /// <summary>
    /// Claims the invoice like <see cref="BeginRefund"/> and fixes the id the gateway is given for this refund. A claim whose
    /// attempt left no recorded refund (the gateway call timed out, threw or the process stopped, so the outcome is unknown)
    /// keeps its id: a retry of the same amount once the claim's lease has run out gets that id back, so the gateway answers
    /// the first attempt again instead of refunding twice. A different amount is a different refund and gets a new id.
    /// </summary>
    /// <param name="at">When the refund begins (UTC); also the date its parts are recorded under.</param>
    /// <param name="amount">The amount to refund, in the invoice currency.</param>
    /// <returns>The stable refund id to send the gateway.</returns>
    /// <exception cref="DomainRuleException">The invoice is not Paid or PartiallyRefunded, or another refund is still in flight.</exception>
    public Guid BeginGatewayRefund(DateTimeOffset at, decimal amount)
    {
        BeginRefund(at);

        // A different amount is a different refund. A gateway treats a repeated idempotency key as the same request and
        // either replays the first answer or refuses the changed amount, so the old id must not carry a new amount.
        if (PendingRefundId is null || PendingRefundAmount != amount)
        {
            PendingRefundId = Guid.NewGuid();
            PendingRefundAmount = amount;
        }

        return PendingRefundId.Value;
    }

    /// <summary>
    /// Hands a gateway refund claimed through <see cref="BeginGatewayRefund"/> over to a <see cref="PendingGatewayRefund"/>:
    /// the gateway accepted it but pays it out later, so the claim and its refund id are released and the pending record
    /// holds the amount as reserved from then on. A later refund then gets a new id instead of replaying this one. A
    /// claim that no longer holds <paramref name="refundId"/> is left as it is, so a repeat changes nothing.
    /// </summary>
    /// <param name="refundId">The refund id the claim was taken with.</param>
    public void HandOffGatewayRefund(Guid refundId)
    {
        if (PendingRefundId != refundId)
        {
            return;
        }

        PendingRefundId = null;
        PendingRefundAmount = null;
        RefundStartedAt = null;
    }

    /// <summary>
    /// Gets what a pre-tax line amount cost the payer on this invoice: its proportional share of
    /// <see cref="Total"/>, so the invoice's tax is included and its credit (money that never came
    /// from the payer) is left out. Rounded to the currency's minor unit, never more than <see cref="Total"/>.
    /// </summary>
    /// <param name="lineAmount">The line's amount before tax, in the invoice currency.</param>
    /// <returns>The line's share of the total, or zero when the invoice has no subtotal.</returns>
    public decimal ShareOfTotal(decimal lineAmount)
    {
        if (SubTotal <= 0 || lineAmount <= 0)
        {
            return 0m;
        }

        return Math.Min(Total, CurrencyCode.RoundToMinorUnits(Total * lineAmount / SubTotal, Currency));
    }

    /// <summary>
    /// Gets the part of a pre-tax line amount the client paid with credit on this invoice: the line's
    /// share of the total before credit (tax included) less its <see cref="ShareOfTotal"/>, so the two
    /// shares always add up to what the line cost. Never more than <see cref="Credit"/>.
    /// </summary>
    /// <param name="lineAmount">The line's amount before tax, in the invoice currency.</param>
    /// <returns>The line's credit share, or zero when the invoice used no credit or has no subtotal.</returns>
    public decimal ShareOfCredit(decimal lineAmount)
    {
        if (SubTotal <= 0 || lineAmount <= 0 || Credit <= 0)
        {
            return 0m;
        }

        var beforeCredit = SubTotal + Tax;
        var lineCost = Math.Min(beforeCredit, CurrencyCode.RoundToMinorUnits(beforeCredit * lineAmount / SubTotal, Currency));
        return Math.Min(Credit, Math.Max(0m, lineCost - ShareOfTotal(lineAmount)));
    }

    /// <summary>
    /// Creates a new Draft copy of this invoice (with all its line items).
    /// </summary>
    /// <remarks>
    /// The copy carries each line's <see cref="InvoiceItem.ClientServiceId"/> and
    /// <see cref="InvoiceItem.ProductSnapshot"/> across. A duplicate is the same charges billed
    /// again, so a line that was for a service is still for that service and sells what it sold;
    /// dropping the link here would quietly hide the copy from the service it belongs to, and
    /// dropping the snapshot would leave a paid digital copy with nothing to fulfil. It also carries each line's
    /// <see cref="InvoiceItem.DiscountPercent"/> with the already discounted price, so the copy is not discounted
    /// twice.
    /// </remarks>
    /// <param name="issuedAt">When the copy is issued (UTC).</param>
    /// <returns>A new Draft invoice with the same client, due date, currency and lines.</returns>
    /// <exception cref="DomainRuleException"><c>INVOICE_TOP_UP_FIXED</c> when this is a credit top-up invoice.</exception>
    public Invoice Duplicate(DateTimeOffset issuedAt)
    {
        // A copy is an ordinary invoice, and an ordinary invoice for "account credit" would take money and credit nothing.
        if (IsCreditTopUp)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceTopUpFixed, "A credit top-up invoice cannot be duplicated; the client adds funds again instead.");
        }

        // The same amounts in the same currency: a copy never re-labels the lines it carries.
        var copy = CreateDraft(ClientId, DueDate, Currency, issuedAt);
        // AddItem, never a renewal factory: a copy is not a renewal, and paying it must extend nothing.
        foreach (var item in _items)
        {
            copy.AddItem(
                item.Description,
                item.UnitPrice,
                item.Quantity,
                item.ClientServiceId,
                item.ProductSnapshot,
                item.DiscountPercent);
        }
        return copy;
    }

    /// <summary>
    /// Refunds a paid invoice and marks it as Refunded. <see cref="PaidAt"/> stays: the invoice
    /// was paid at that moment, and Refunded already says the money was given back.
    /// </summary>
    /// <exception cref="DomainRuleException"><c>INVOICE_NOT_PAID</c> when the invoice is not Paid or PartiallyRefunded.</exception>
    public void Refund()
    {
        EnsureRefundable();

        Status = InvoiceStatus.Refunded;
        GatewayTransactionId = null;
        GatewaySessionPaymentReference = null;
    }

    /// <summary>
    /// Refuses a credit note that this invoice cannot take: the invoice is not paid, is a credit top-up, or the note is
    /// more than <see cref="CreditableAmountLess"/> still allows once every earlier note and refund, and every gateway refund
    /// still waiting for its payout, is counted.
    /// </summary>
    /// <param name="total">The credit note's total, tax included, in the invoice currency.</param>
    /// <param name="now">The current moment (UTC), to tell whether a gateway refund is still waiting for its gateway.</param>
    /// <param name="reservedByPendingRefunds">The sum of the invoice's pending gateway refunds, in the invoice currency.</param>
    /// <exception cref="DomainRuleException">
    /// <c>INVOICE_NOT_PAID</c>, <c>CREDIT_NOTE_TOP_UP_INVOICE</c>, <c>INVOICE_REFUND_CONFLICT</c> while a gateway refund of the
    /// invoice is in flight (the note and the refund would give back the same money) or <c>CREDIT_NOTE_EXCEEDS_CREDITABLE</c>.
    /// </exception>
    public void EnsureCreditable(decimal total, DateTimeOffset now, decimal reservedByPendingRefunds)
    {
        if (IsCreditTopUp)
        {
            throw new DomainRuleException(
                BillingErrors.CreditNoteTopUpInvoice, "A credit top-up invoice is credit already; a credit note cannot be issued on it.");
        }

        if (!IsPaid)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceNotPaid, $"A credit note needs a Paid or PartiallyRefunded invoice; current status is {Status}.");
        }

        if (IsRefundInFlight(now))
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceRefundConflict, "A refund of this invoice is still waiting for its gateway, so a credit note cannot be issued on it yet.");
        }

        var creditable = CreditableAmountLess(reservedByPendingRefunds);
        if (total > creditable)
        {
            throw new DomainRuleException(
                BillingErrors.CreditNoteExceedsCreditable, $"Credit note {total} is more than the {creditable} still creditable.");
        }
    }

    /// <summary>
    /// Records a credit note kept as account credit against this invoice, holding its amount out of every later refund and
    /// credit note. Changes the invoice row, so a racing refund or credit note fails the row's concurrency check.
    /// </summary>
    /// <param name="total">The credit note's total, tax included, in the invoice currency; greater than 0.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="reservedByPendingRefunds">The sum of the invoice's pending gateway refunds, in the invoice currency.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="total"/> is not positive.</exception>
    /// <exception cref="DomainRuleException">The invoice cannot take it (see <see cref="EnsureCreditable"/>).</exception>
    public void AddCreditNoted(decimal total, DateTimeOffset now, decimal reservedByPendingRefunds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(total);
        EnsureCreditable(total, now, reservedByPendingRefunds);

        CreditNotedAmount += total;
    }

    /// <summary>Takes a voided credit note's amount back out of <see cref="CreditNotedAmount"/>, so the invoice can be credited or refunded again.</summary>
    /// <param name="total">The voided credit note's total; greater than 0.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="total"/> is not positive.</exception>
    /// <exception cref="DomainRuleException"><c>INVOICE_CREDIT_NOTED_EXCEEDED</c> when more is released than was noted.</exception>
    public void RemoveCreditNoted(decimal total)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(total);

        if (total > CreditNotedAmount)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceCreditNotedExceeded, $"Cannot release {total} of credit notes: only {CreditNotedAmount} is noted.");
        }

        CreditNotedAmount -= total;
    }

    /// <summary>Refuses a refund of an invoice that holds no paid money: anything but Paid or PartiallyRefunded.</summary>
    /// <exception cref="DomainRuleException"><c>INVOICE_NOT_PAID</c> when <see cref="IsPaid"/> is false.</exception>
    private void EnsureRefundable()
    {
        if (!IsPaid)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceNotPaid, $"Only Paid or PartiallyRefunded invoices can be refunded; current status is {Status}.");
        }
    }

    /// <summary>Refuses a confirm or a reject while no bank transfer waits on the invoice.</summary>
    /// <exception cref="DomainRuleException">The invoice is not waiting for a bank transfer.</exception>
    private void EnsureBankTransferPending()
    {
        if (!IsBankTransferPending)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceBankTransferNotPending, $"No bank transfer is waiting on an invoice with status {Status}.");
        }
    }

    /// <summary>Refuses any payment while the invoice is not open for one.</summary>
    /// <exception cref="DomainRuleException">The invoice is not Unpaid or Overdue.</exception>
    private void EnsurePayable()
    {
        if (!IsPayable)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceNotPayable, $"Invoice cannot be paid in status {Status}.");
        }
    }

    /// <summary>
    /// Refuses a cancel, a reopen or a historical close of an invoice that already took a payment:
    /// that money is undone only by deleting the payment or refunding it.
    /// </summary>
    /// <exception cref="DomainRuleException"><c>INVOICE_HAS_PAYMENTS</c> when a payment is recorded on the invoice.</exception>
    private void EnsureNoPayments()
    {
        if (PaymentsRecorded > 0)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceHasPayments, $"The invoice already took {PaymentsRecorded}; refund or delete that payment first.");
        }
    }

    /// <summary>
    /// Refuses a line or tax change whose charge before credit would be less than the payments
    /// already recorded, so <see cref="Total"/> never drops below them once <see cref="ExcessCredit"/> is returned.
    /// </summary>
    /// <param name="subTotal">The sub-total the change would leave.</param>
    /// <param name="taxRate">The tax rate the change would leave.</param>
    /// <exception cref="DomainRuleException"><c>INVOICE_TOTAL_BELOW_PAID</c> when the charge would be less than the payments.</exception>
    private void EnsureChargeCoversPayments(decimal subTotal, decimal taxRate)
    {
        var charge = subTotal + TaxOn(subTotal, taxRate);
        if (charge < PaymentsRecorded)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceTotalBelowPaid, $"The invoice would charge {charge}, less than the {PaymentsRecorded} already paid.");
        }
    }

    /// <summary>Refuses any change to the lines or the tax rate once the invoice has left Draft and Unpaid.</summary>
    /// <exception cref="DomainRuleException">The invoice is not Draft or Unpaid.</exception>
    private void EnsureEditable()
    {
        if (IsCreditTopUp)
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceTopUpFixed, "A credit top-up invoice is one fixed line and cannot be changed.");
        }

        if (Status is not (InvoiceStatus.Draft or InvoiceStatus.Unpaid))
        {
            throw new DomainRuleException(
                BillingErrors.InvoiceNotEditable, $"Cannot change the lines of an invoice with status {Status}.");
        }
    }

    /// <summary>
    /// The single place an invoice turns Paid: status, time, reference and event change together. The
    /// stored gateway session stays, so a payment it takes after another path settled the invoice is
    /// still found.
    /// </summary>
    /// <param name="reference">Reference of the payment.</param>
    /// <param name="paidAt">When the payment was received (UTC).</param>
    private void ApplyPaid(string reference, DateTimeOffset paidAt)
    {
        Status = InvoiceStatus.Paid;
        PaidAt = paidAt;
        GatewayTransactionId = reference;
        AddDomainEvent(new PaymentReceivedEvent(Id, ClientId, Total, reference) { OccurredAt = paidAt });
    }

    /// <summary>Sums the recorded transactions of one type.</summary>
    /// <param name="type">Payment or refund.</param>
    /// <returns>The sum, zero when there are none.</returns>
    private decimal SumOf(InvoiceTransactionType type) => _transactions.Where(t => t.Type == type).Sum(t => t.Amount);

    /// <summary>The tax a sub-total carries at a rate, rounded to the invoice currency's minor unit.</summary>
    /// <param name="subTotal">The sub-total, in the invoice currency.</param>
    /// <param name="taxRate">The tax percentage.</param>
    /// <returns>The tax amount, an amount a payer can really be charged.</returns>
    private decimal TaxOn(decimal subTotal, decimal taxRate) =>
        CurrencyCode.RoundToMinorUnits(subTotal * taxRate / 100, Currency);

    /// <summary>
    /// The amount before tax of a total that includes tax at a rate: the total less its tax share, rounded to the currency's
    /// minor unit, or the neighbouring amount when that one adds back to the total exactly and the first does not.
    /// </summary>
    /// <param name="grossTotal">The total including tax, rounded to the currency's minor unit.</param>
    /// <param name="taxRate">The tax percentage the total includes.</param>
    /// <returns>The amount before tax, an amount a payer can really be charged.</returns>
    private decimal NetOf(decimal grossTotal, decimal taxRate)
    {
        var estimate = CurrencyCode.RoundToMinorUnits(grossTotal / (1 + (taxRate / 100)), Currency);
        var step = 1m / CurrencyCode.MinorUnitScale(Currency);

        foreach (var candidate in new[] { estimate, estimate + step, estimate - step })
        {
            if (candidate + TaxOn(candidate, taxRate) == grossTotal)
            {
                return candidate;
            }
        }

        return estimate;
    }

    /// <summary>
    /// Recomputes <see cref="SubTotal"/>, <see cref="Tax"/>, and <see cref="Total"/> from current
    /// line items, the sub-total, the tax and the total rounded to the currency's minor unit, and
    /// <see cref="HasDigitalItems"/> from the lines' snapshots. Every path that changes a line runs
    /// through here, so the stored flag cannot drift from the lines.
    /// </summary>
    private void RecalculateTotals()
    {
        HasDigitalItems = _items.Any(i => i.IsDigital);
        SubTotal = CurrencyCode.RoundToMinorUnits(_items.Sum(i => i.Amount), Currency);
        Tax = TaxOn(SubTotal, TaxRate);
        Total = CurrencyCode.RoundToMinorUnits(SubTotal + Tax - Credit, Currency);
        ShareTaxOverLines(TaxRate);
    }

    /// <summary>
    /// Gives every line the tax rate and its share of <see cref="Tax"/>: the line's part of the running total of the
    /// lines times the tax, rounded, less what the lines before it took, so the shares add up to the
    /// invoice's rounded tax exactly. This is the one place a line's tax is worked out.
    /// </summary>
    /// <param name="lineRate">The tax percentage the lines are recorded at.</param>
    private void ShareTaxOverLines(decimal lineRate)
    {
        var lineTotal = _items.Sum(i => i.Amount);
        var runningAmount = 0m;
        var shared = 0m;
        foreach (var item in _items)
        {
            runningAmount += item.Amount;
            var runningTax = lineTotal == 0m ? 0m : CurrencyCode.RoundToMinorUnits(Tax * runningAmount / lineTotal, Currency);
            item.ApplyTax(lineRate, runningTax - shared);
            shared = runningTax;
        }
    }
}
