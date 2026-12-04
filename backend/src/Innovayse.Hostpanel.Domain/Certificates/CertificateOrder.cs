using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Certificates;

/// <summary>
/// The certificate of one certificate service: what the client asked for, the order at the certificate authority and the issued
/// certificate. Stored in the <c>CertificateOrders</c> table, one row per service. Generic: it names no authority and holds only
/// the plugin's reference.
/// </summary>
/// <remarks>
/// <para>
/// Buying is not reversible, so <see cref="ServiceReference"/> (the plugin's idempotency key) is chosen here and saved before the
/// plugin is called. A call whose answer is lost leaves the order <see cref="CertificateOrderStatus.Submitting"/>, and the next
/// attempt finds the order under the same reference instead of buying again. A renewal is a new order under a new reference,
/// linked to the one it renews by <see cref="PreviousProvisioningRef"/>.
/// </para>
/// <para>
/// No private key is ever held: the client generates it with the CSR and keeps it. The CSR, the approver address and the
/// organization are personal data and are never logged.
/// </para>
/// </remarks>
public sealed class CertificateOrder : BaseEntity, IAggregateRoot
{
    /// <summary>The longest CSR the host accepts, in characters.</summary>
    public const int MaxCsrLength = 16_000;

    /// <summary>The longest PEM text of a certificate or a chain the host stores, in characters.</summary>
    public const int MaxPemLength = 64_000;

    /// <summary>The longest reference, product code or serial number the table holds, in characters.</summary>
    public const int MaxReferenceLength = 200;

    /// <summary>The longest name, in characters (the DNS limit).</summary>
    public const int MaxNameLength = 253;

    /// <summary>The most names one order may carry besides the common name, whatever the product allows.</summary>
    public const int MaxSans = 250;

    /// <summary>The longest e-mail address, in characters.</summary>
    public const int MaxEmailLength = 254;

    /// <summary>The longest error code kept from a refused submission, in characters.</summary>
    public const int MaxFailureCodeLength = 100;

    /// <summary>The statuses whose order the authority still works on, so the host keeps asking about it.</summary>
    private static readonly CertificateOrderStatus[] InProgress =
        [CertificateOrderStatus.Submitting, CertificateOrderStatus.Pending, CertificateOrderStatus.Validating];

    /// <summary>The names besides the common name; backing field of <see cref="Sans"/>.</summary>
    private List<string> _sans = [];

    /// <summary>The approver address per name; backing field of <see cref="ApproverEmails"/>.</summary>
    private Dictionary<string, string>? _approverEmails;

    /// <summary>The validation steps; backing field of <see cref="ValidationSteps"/>.</summary>
    private List<CertificateValidationStep> _validationSteps = [];

    /// <summary>Initializes a new instance of the <see cref="CertificateOrder"/> class for EF Core.</summary>
    private CertificateOrder()
    {
    }

    /// <summary>Gets the client service the certificate belongs to; unique.</summary>
    public int ServiceId { get; private set; }

    /// <summary>Gets the server (the authority account) the certificate is ordered on.</summary>
    public int ServerId { get; private set; }

    /// <summary>Gets the authority's product id, from the product's package name.</summary>
    public string ProductCode { get; private set; } = string.Empty;

    /// <summary>Gets the term the certificate is ordered for, in months.</summary>
    public int TermMonths { get; private set; }

    /// <summary>Gets the host's reference of the current order, the plugin's idempotency key. Unique; renewed with each renewal.</summary>
    public string ServiceReference { get; private set; } = string.Empty;

    /// <summary>Gets the authority's reference of the current order, or <see langword="null"/> before it is placed.</summary>
    public string? ProvisioningRef { get; private set; }

    /// <summary>Gets the authority's reference of the order the current one renews, or <see langword="null"/>.</summary>
    public string? PreviousProvisioningRef { get; private set; }

    /// <summary>Gets where the certificate stands.</summary>
    public CertificateOrderStatus Status { get; private set; }

    /// <summary>Gets the CSR the current order was placed with, or <see langword="null"/> before the client submits one. Never logged.</summary>
    public string? CsrPem { get; private set; }

    /// <summary>Gets the common name of the CSR, lower case.</summary>
    public string? CommonName { get; private set; }

    /// <summary>Gets the names besides the common name, lower case, each once.</summary>
    public IReadOnlyList<string> Sans => _sans;

    /// <summary>Gets the validation method the client chose.</summary>
    public CertificateDcvMethod? DcvMethod { get; private set; }

    /// <summary>Gets the approver address for e-mail validation. Never logged.</summary>
    public string? ApproverEmail { get; private set; }

    /// <summary>
    /// Gets the approver address per name (the common name or a SAN) for e-mail validation, or <see langword="null"/> when every name
    /// uses <see cref="ApproverEmail"/>. Never logged.
    /// </summary>
    public IReadOnlyDictionary<string, string>? ApproverEmails => _approverEmails;

    /// <summary>Gets the organization for an organization or extended validation product. Never logged.</summary>
    public CertificateOrganization? Organization { get; private set; }

    /// <summary>Gets the validation steps the authority last reported.</summary>
    public IReadOnlyList<CertificateValidationStep> ValidationSteps => _validationSteps;

    /// <summary>Gets the issued leaf certificate in PEM form, or <see langword="null"/>.</summary>
    public string? CertificatePem { get; private set; }

    /// <summary>Gets the intermediate certificates in PEM form, or <see langword="null"/>.</summary>
    public string? ChainPem { get; private set; }

    /// <summary>Gets the serial number of the issued certificate, or <see langword="null"/>.</summary>
    public string? SerialNumber { get; private set; }

    /// <summary>Gets the start of validity of the issued certificate, or <see langword="null"/>.</summary>
    public DateTimeOffset? NotBefore { get; private set; }

    /// <summary>Gets the end of validity of the issued certificate, or <see langword="null"/>.</summary>
    public DateTimeOffset? NotAfter { get; private set; }

    /// <summary>Gets the error code of the last refused submission, shown to the client until the next one, or <see langword="null"/>.</summary>
    public string? FailureCode { get; private set; }

    /// <summary>Gets when the row was created (UTC).</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Gets when the current order was submitted (UTC), or <see langword="null"/>.</summary>
    public DateTimeOffset? SubmittedAt { get; private set; }

    /// <summary>Gets when the authority was last asked about the order (UTC), or <see langword="null"/>.</summary>
    public DateTimeOffset? CheckedAt { get; private set; }

    /// <summary>Gets when the background job asks about the order next (UTC), or <see langword="null"/> when it waits for nobody.</summary>
    public DateTimeOffset? NextCheckAt { get; private set; }

    /// <summary>
    /// Gets the request a reissue was sent with while that reissue is unresolved, or <see langword="null"/>. Saved with the
    /// reissue's claim, so a reissue whose answer was lost records the request the authority works on once it resolves. Never logged.
    /// </summary>
    public CertificateRequestDetails? PendingReissueRequest { get; private set; }

    /// <summary>
    /// Gets the paid invoice line the latest paid renewal belongs to (started, or due), or <see langword="null"/>. A paid line
    /// renews the certificate once: a repeated payment event for the same line changes nothing.
    /// </summary>
    public int? RenewalInvoiceItemId { get; private set; }

    /// <summary>
    /// Gets whether a paid renewal (of <see cref="RenewalInvoiceItemId"/>) waits to be started because it was paid while the
    /// certificate could not be renewed (a reissue ran). It is started once the certificate is issued or expired again.
    /// </summary>
    public bool IsRenewalDue { get; private set; }

    /// <summary>Gets whether a due paid renewal can be started now: the certificate is issued or expired again.</summary>
    public bool CanStartDueRenewal =>
        IsRenewalDue && Status is (CertificateOrderStatus.Issued or CertificateOrderStatus.Expired) && ProvisioningRef is not null;

    /// <summary>Gets whether the authority still works on the order, so the background job keeps asking.</summary>
    public bool IsInProgress => InProgress.Contains(Status);

    /// <summary>Gets whether an issued certificate is stored and can be downloaded.</summary>
    public bool HasCertificate => CertificatePem is not null;

    /// <summary>Creates the certificate of a service that was just activated: nothing is ordered until the client submits a CSR.</summary>
    /// <param name="serviceId">The client service.</param>
    /// <param name="serverId">The authority account the certificate is ordered on.</param>
    /// <param name="productCode">The authority's product id.</param>
    /// <param name="termMonths">The term in months.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns>The new certificate, awaiting configuration.</returns>
    /// <exception cref="DomainRuleException">An argument is out of range.</exception>
    public static CertificateOrder Create(int serviceId, int serverId, string productCode, int termMonths, DateTimeOffset now)
    {
        if (serviceId <= 0 || serverId <= 0 || termMonths <= 0 || string.IsNullOrWhiteSpace(productCode) || productCode.Length > MaxReferenceLength)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_INVALID", "A certificate needs a service, a server, a product code and a positive term.");
        }

        return new CertificateOrder
        {
            ServiceId = serviceId,
            ServerId = serverId,
            ProductCode = productCode.Trim(),
            TermMonths = termMonths,
            ServiceReference = NewReference(),
            Status = CertificateOrderStatus.AwaitingConfiguration,
            CreatedAt = now,
        };
    }

    /// <summary>
    /// Records what the client submitted and moves the certificate to <see cref="CertificateOrderStatus.Submitting"/>. The caller
    /// saves before it calls the plugin, so the reference and the CSR survive a lost answer.
    /// </summary>
    /// <param name="csrPem">The CSR, already checked by the host.</param>
    /// <param name="commonName">The common name of the CSR, lower case.</param>
    /// <param name="sans">The names besides the common name, lower case, each once.</param>
    /// <param name="dcvMethod">The validation method.</param>
    /// <param name="approverEmail">The approver address for e-mail validation, otherwise <see langword="null"/>.</param>
    /// <param name="organization">The organization for an organization or extended validation product, otherwise <see langword="null"/>.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="approverEmails">The approver address per name for e-mail validation, or <see langword="null"/> when every name uses <paramref name="approverEmail"/>.</param>
    /// <exception cref="DomainRuleException">The certificate is not awaiting configuration, or a value is out of range.</exception>
    public void Submit(
        string csrPem,
        string commonName,
        IReadOnlyList<string> sans,
        CertificateDcvMethod dcvMethod,
        string? approverEmail,
        CertificateOrganization? organization,
        DateTimeOffset now,
        IReadOnlyDictionary<string, string>? approverEmails = null)
    {
        RequireStatus(CertificateOrderStatus.AwaitingConfiguration);
        SetRequest(csrPem, commonName, sans, dcvMethod, approverEmail, approverEmails);
        Organization = organization;
        Status = CertificateOrderStatus.Submitting;
        SubmittedAt = now;
        NextCheckAt = now;
        FailureCode = null;
    }

    /// <summary>Records the order the authority placed (or found under the reference) and where it stands.</summary>
    /// <param name="provisioningRef">The authority's reference.</param>
    /// <param name="status">Where it stands; never <see cref="CertificateOrderStatus.AwaitingConfiguration"/> or <see cref="CertificateOrderStatus.Submitting"/>.</param>
    /// <param name="steps">The validation steps.</param>
    /// <param name="nextCheckAt">When to ask about it next.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">The certificate is not submitting, or the reference or the status is not usable.</exception>
    public void RecordPlaced(
        string provisioningRef, CertificateOrderStatus status, IReadOnlyList<CertificateValidationStep> steps, DateTimeOffset nextCheckAt, DateTimeOffset now)
    {
        RequireStatus(CertificateOrderStatus.Submitting);
        SetReference(provisioningRef);
        ApplyStatus(status, steps, nextCheckAt, now);
    }

    /// <summary>
    /// Claims a submitting certificate for one attempt at placing it: the next check moves to <paramref name="retryAt"/>, so the
    /// background job leaves it alone while the attempt runs and takes it up again only if the attempt never records an outcome.
    /// The caller saves the claim before it calls the plugin; the order's concurrency token makes a second attempt that read the
    /// same version fail that save, so only one attempt ever calls the authority.
    /// </summary>
    /// <param name="retryAt">When the background job may try again if this attempt records nothing.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">The certificate is not submitting.</exception>
    public void ClaimPlacement(DateTimeOffset retryAt, DateTimeOffset now)
    {
        RequireStatus(CertificateOrderStatus.Submitting);
        CheckedAt = now;
        NextCheckAt = retryAt;
    }

    /// <summary>
    /// Records that the authority accepted the submission but has not named an order yet, or that the answer was lost: the
    /// certificate stays submitting, and the background job tries again under the same reference.
    /// </summary>
    /// <param name="nextCheckAt">When to try again.</param>
    /// <param name="now">The current moment (UTC).</param>
    public void RecordSubmissionUnfinished(DateTimeOffset nextCheckAt, DateTimeOffset now)
    {
        RequireStatus(CertificateOrderStatus.Submitting);
        CheckedAt = now;
        NextCheckAt = nextCheckAt;
    }

    /// <summary>
    /// Records that the authority refused the submission, which is about the request, so the client must send a new one. A first
    /// order goes back to awaiting configuration. A refused renewal stays a renewal: it awaits the client's new request under a
    /// new reference and keeps the link to the order it renews until that request replaces it or the renewal is withdrawn (see
    /// <see cref="IsAwaitingRenewalRequest"/>), and the certificate already issued stays downloadable meanwhile.
    /// </summary>
    /// <param name="failureCode">The host's error code of the refusal, shown to the client.</param>
    /// <param name="now">The current moment (UTC).</param>
    public void RecordSubmissionRefused(string failureCode, DateTimeOffset now)
    {
        RequireStatus(CertificateOrderStatus.Submitting);
        FailureCode = Truncate(failureCode, MaxFailureCodeLength);
        CheckedAt = now;
        NextCheckAt = null;
        if (PreviousProvisioningRef is { } previous && !HasCertificate)
        {
            // A renewal of an order that never issued a certificate has nothing to keep for a new request.
            ProvisioningRef = previous;
            PreviousProvisioningRef = null;
            Status = CertificateOrderStatus.Rejected;
            return;
        }

        ProvisioningRef = null;
        Status = CertificateOrderStatus.AwaitingConfiguration;
        ServiceReference = NewReference();
    }

    /// <summary>Records where a placed order stands, as the authority reported it.</summary>
    /// <param name="status">Where it stands.</param>
    /// <param name="steps">The validation steps.</param>
    /// <param name="nextCheckAt">When to ask again while it is in progress.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">No order is placed, or the status is not one an order can report.</exception>
    public void RecordStatus(CertificateOrderStatus status, IReadOnlyList<CertificateValidationStep> steps, DateTimeOffset nextCheckAt, DateTimeOffset now)
    {
        if (ProvisioningRef is null || Status is CertificateOrderStatus.AwaitingConfiguration or CertificateOrderStatus.Submitting or CertificateOrderStatus.Reissuing)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", "No certificate order is placed yet.");
        }

        ApplyStatus(status, steps, nextCheckAt, now);
    }

    /// <summary>Stores the issued certificate. Public material only: the certificate and its chain, never a key.</summary>
    /// <param name="certificatePem">The leaf certificate.</param>
    /// <param name="chainPem">The intermediate certificates, possibly empty.</param>
    /// <param name="serialNumber">The serial number.</param>
    /// <param name="notBefore">The start of validity.</param>
    /// <param name="notAfter">The end of validity.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">No order is placed, the material holds a private key, or a value is out of range.</exception>
    public void RecordIssued(string certificatePem, string chainPem, string serialNumber, DateTimeOffset notBefore, DateTimeOffset notAfter, DateTimeOffset now)
    {
        if (ProvisioningRef is null)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", "No certificate order is placed yet.");
        }

        if (string.IsNullOrWhiteSpace(certificatePem) || certificatePem.Length > MaxPemLength || (chainPem?.Length ?? 0) > MaxPemLength
            || string.IsNullOrWhiteSpace(serialNumber) || serialNumber.Length > MaxReferenceLength || notAfter <= notBefore)
        {
            throw new DomainRuleException("CERTIFICATE_ISSUED_INVALID", "The issued certificate is incomplete or too large.");
        }

        // The contract never carries a key; a plugin that sends one anyway is refused, and nothing of it is stored.
        if (certificatePem.Contains("PRIVATE KEY", StringComparison.OrdinalIgnoreCase)
            || (chainPem?.Contains("PRIVATE KEY", StringComparison.OrdinalIgnoreCase) ?? false))
        {
            throw new DomainRuleException("CERTIFICATE_ISSUED_INVALID", "The issued certificate holds a private key.");
        }

        CertificatePem = certificatePem;
        ChainPem = chainPem ?? string.Empty;
        SerialNumber = serialNumber;
        NotBefore = notBefore;
        NotAfter = notAfter;
        PreviousProvisioningRef = null;
        Status = CertificateOrderStatus.Issued;
        CheckedAt = now;
        NextCheckAt = notAfter;
        ScheduleDueRenewal(now);
    }

    /// <summary>
    /// Claims an issued certificate for one reissue attempt and moves it to <see cref="CertificateOrderStatus.Reissuing"/>. The
    /// caller saves the claim before it calls the plugin; the order's concurrency token makes a second attempt that read the same
    /// version fail that save, and an attempt that reads after the save finds the certificate reissuing and is refused, so only one
    /// reissue reaches the authority. The new request is kept with the claim (<see cref="PendingReissueRequest"/>), so it is saved
    /// in the same write and recorded once the reissue resolves, even when its answer is lost. The issued certificate stays
    /// downloadable meanwhile.
    /// </summary>
    /// <param name="request">The new request, already checked by the host.</param>
    /// <param name="retryAt">When the background job reads the order if this attempt records no outcome.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">The certificate is not issued, or the request is out of range.</exception>
    public void ClaimReissue(CertificateRequestDetails request, DateTimeOffset retryAt, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequireStatus(CertificateOrderStatus.Issued);
        if (ProvisioningRef is null)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", "No certificate order is placed yet.");
        }

        ValidateRequest(request.CsrPem, request.CommonName, request.Sans, request.DcvMethod, request.ApproverEmail, request.ApproverEmails);
        PendingReissueRequest = request with
        {
            Sans = [.. request.Sans],
            ApproverEmail = request.DcvMethod is CertificateDcvMethod.Email ? request.ApproverEmail : null,
            ApproverEmails = request.DcvMethod is CertificateDcvMethod.Email && request.ApproverEmails is { Count: > 0 }
                ? new Dictionary<string, string>(request.ApproverEmails, StringComparer.Ordinal)
                : null,
        };
        Status = CertificateOrderStatus.Reissuing;
        CheckedAt = now;
        NextCheckAt = retryAt;
    }

    /// <summary>
    /// Records that the authority refused the reissue: nothing changed there, so the certificate goes back to issued with its old
    /// request, and the reissue's request is discarded. The refusal is answered to the client's request that caused it and is not
    /// kept on the certificate. A paid renewal that waited for the reissue is due now.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">The certificate is not reissuing.</exception>
    public void RecordReissueRefused(DateTimeOffset now)
    {
        RequireStatus(CertificateOrderStatus.Reissuing);
        PendingReissueRequest = null;
        Status = CertificateOrderStatus.Issued;
        CheckedAt = now;
        NextCheckAt = NotAfter;
        ScheduleDueRenewal(now);
    }

    /// <summary>
    /// Records that the reissue's answer was lost: whether the authority took it is unknown, so the certificate stays reissuing
    /// and the background job reads where the order stands at <paramref name="nextCheckAt"/>.
    /// </summary>
    /// <param name="nextCheckAt">When to read the order.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">The certificate is not reissuing.</exception>
    public void RecordReissueUnfinished(DateTimeOffset nextCheckAt, DateTimeOffset now)
    {
        RequireStatus(CertificateOrderStatus.Reissuing);
        CheckedAt = now;
        NextCheckAt = nextCheckAt;
    }

    /// <summary>
    /// Resolves an unanswered reissue from where the authority reports the order stands. Whether the authority ever received the
    /// reissue is unknown, so the request saved with the claim (<see cref="PendingReissueRequest"/>) is kept until the certificate
    /// is stored and shows which request it certifies (<see cref="SettlePendingReissueRequest"/>). An order reported issued is
    /// recorded as validating until its certificate is stored (<see cref="RecordIssued"/>), as with any order.
    /// </summary>
    /// <param name="provisioningRef">The order's reference as the authority reports it, which a reissue may change.</param>
    /// <param name="status">Where it stands; never a status only the host sets.</param>
    /// <param name="steps">The validation steps.</param>
    /// <param name="nextCheckAt">When to ask again while in progress.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">The certificate is not reissuing, or the reference or the status is not usable.</exception>
    public void ResolveReissue(
        string provisioningRef, CertificateOrderStatus status, IReadOnlyList<CertificateValidationStep> steps, DateTimeOffset nextCheckAt, DateTimeOffset now)
    {
        RequireStatus(CertificateOrderStatus.Reissuing);

        // Checked before anything changes, so a refused answer leaves the reissue as it was.
        if (status is CertificateOrderStatus.AwaitingConfiguration or CertificateOrderStatus.Submitting or CertificateOrderStatus.Reissuing)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", "An authority cannot report a status only the host sets.");
        }

        SetReference(provisioningRef);
        ApplyStatus(status, steps, nextCheckAt, now);
    }

    /// <summary>
    /// Settles the request kept from a reissue whose answer was lost, once the stored certificate shows which request it
    /// certifies: when it certifies the reissue's request, that request becomes the certificate's; otherwise the reissue never
    /// reached the authority, the old request stays, and the reissue's is discarded.
    /// </summary>
    /// <param name="certifiesPendingRequest">Whether the stored certificate certifies the key of the reissue's request.</param>
    /// <exception cref="DomainRuleException">The certificate is not issued.</exception>
    public void SettlePendingReissueRequest(bool certifiesPendingRequest)
    {
        RequireStatus(CertificateOrderStatus.Issued);
        if (certifiesPendingRequest)
        {
            ApplyPendingReissueRequest();
        }
        else
        {
            PendingReissueRequest = null;
        }
    }

    /// <summary>
    /// Records a reissue the authority accepted: the request saved with the claim replaces the old one, and the order is
    /// validated again.
    /// </summary>
    /// <param name="provisioningRef">The order's reference after the reissue, which the authority may change.</param>
    /// <param name="status">Where the reissue stands.</param>
    /// <param name="steps">The validation steps.</param>
    /// <param name="nextCheckAt">When to ask again.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">The certificate is not reissuing, or the reference or the status is not usable.</exception>
    public void RecordReissued(
        string provisioningRef, CertificateOrderStatus status, IReadOnlyList<CertificateValidationStep> steps, DateTimeOffset nextCheckAt, DateTimeOffset now)
    {
        RequireStatus(CertificateOrderStatus.Reissuing);

        // Checked before anything changes, so a refused answer leaves the reissue and its saved request as they were.
        if (status is CertificateOrderStatus.AwaitingConfiguration or CertificateOrderStatus.Submitting or CertificateOrderStatus.Reissuing)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", "An authority cannot report a status only the host sets.");
        }

        SetReference(provisioningRef);
        ApplyPendingReissueRequest();
        FailureCode = null;
        ApplyStatus(status, steps, nextCheckAt, now);
    }

    /// <summary>
    /// Records a renewal paid while the certificate is being reissued: it cannot be renewed now, so the renewal is marked due and
    /// started once the reissue resolves to an issued or expired certificate (see <see cref="CanStartDueRenewal"/>).
    /// </summary>
    /// <param name="invoiceItemId">The paid invoice line.</param>
    /// <returns>
    /// <see langword="true"/> when the renewal was marked due now; <see langword="false"/> when this line's renewal is already
    /// recorded, or another paid renewal is already due (one renewal covers both: they would renew the same certificate).
    /// </returns>
    /// <exception cref="DomainRuleException">The line is not a valid id, or the certificate is not reissuing.</exception>
    public bool MarkRenewalDue(int invoiceItemId)
    {
        if (invoiceItemId <= 0)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_INVALID", "A paid renewal needs its invoice line.");
        }

        if (RenewalInvoiceItemId == invoiceItemId || IsRenewalDue)
        {
            return false;
        }

        RequireStatus(CertificateOrderStatus.Reissuing);
        RenewalInvoiceItemId = invoiceItemId;
        IsRenewalDue = true;
        return true;
    }

    /// <summary>Tells whether the renewal of a paid invoice line is already started or due on this certificate.</summary>
    /// <param name="invoiceItemId">The paid invoice line.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public bool HasRenewalFor(int invoiceItemId) => RenewalInvoiceItemId == invoiceItemId;

    /// <summary>
    /// Starts a renewal: a new order under a new reference, linked to the current one, with the current request. The caller saves
    /// before it calls the plugin. The certificate already issued stays downloadable until the new one is.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="invoiceItemId">The paid invoice line the renewal belongs to, or <see langword="null"/> for a renewal staff started.</param>
    /// <exception cref="DomainRuleException">The certificate is neither issued nor expired.</exception>
    public void BeginRenewal(DateTimeOffset now, int? invoiceItemId = null)
    {
        if (Status is not (CertificateOrderStatus.Issued or CertificateOrderStatus.Expired) || ProvisioningRef is null || CsrPem is null)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", "Only an issued or expired certificate can be renewed.");
        }

        RecordRenewalStarted(invoiceItemId);
        PreviousProvisioningRef = ProvisioningRef;
        ProvisioningRef = null;
        ServiceReference = NewReference();
        Status = CertificateOrderStatus.Submitting;
        SubmittedAt = now;
        NextCheckAt = now;
        FailureCode = null;
    }

    /// <summary>
    /// Starts a renewal that needs a new request from the client: a new reference, linked to the current order, awaiting
    /// configuration. The client's next submission is placed as a renewal of the linked order. The certificate already issued
    /// stays downloadable, and the code of a refused renewal stays shown until the client submits again.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="invoiceItemId">The paid invoice line the renewal belongs to, or <see langword="null"/>.</param>
    /// <exception cref="DomainRuleException">The certificate is neither issued nor expired.</exception>
    public void AwaitRenewalRequest(DateTimeOffset now, int? invoiceItemId = null)
    {
        if (Status is not (CertificateOrderStatus.Issued or CertificateOrderStatus.Expired) || ProvisioningRef is null)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", "Only an issued or expired certificate can be renewed.");
        }

        RecordRenewalStarted(invoiceItemId);
        PreviousProvisioningRef = ProvisioningRef;
        ProvisioningRef = null;
        ServiceReference = NewReference();
        Status = CertificateOrderStatus.AwaitingConfiguration;
        CheckedAt = now;
        NextCheckAt = null;
    }

    /// <summary>Gets whether a renewal waits for the client's new request while the certificate it renews is still held.</summary>
    public bool IsAwaitingRenewalRequest =>
        Status is CertificateOrderStatus.AwaitingConfiguration && PreviousProvisioningRef is not null && HasCertificate;

    /// <summary>
    /// Withdraws a renewal that still waits for the client's request: nothing was ordered for it, so the certificate goes back to
    /// the order it renews, issued or, past its validity, expired.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">No renewal waits for a request.</exception>
    public void WithdrawRenewalRequest(DateTimeOffset now)
    {
        if (!IsAwaitingRenewalRequest)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", "No renewal waits for a request.");
        }

        ProvisioningRef = PreviousProvisioningRef;
        PreviousProvisioningRef = null;
        Status = NotAfter <= now ? CertificateOrderStatus.Expired : CertificateOrderStatus.Issued;
        CheckedAt = now;
        NextCheckAt = null;
    }

    /// <summary>Records that the order was cancelled before issuance.</summary>
    /// <param name="now">The current moment (UTC).</param>
    public void MarkCancelled(DateTimeOffset now)
    {
        PendingReissueRequest = null;
        Status = CertificateOrderStatus.Cancelled;
        CheckedAt = now;
        NextCheckAt = null;
    }

    /// <summary>Records that the certificate was revoked.</summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">The certificate was never issued.</exception>
    public void MarkRevoked(DateTimeOffset now)
    {
        if (!HasCertificate)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", "Only an issued certificate can be revoked.");
        }

        PendingReissueRequest = null;
        Status = CertificateOrderStatus.Revoked;
        CheckedAt = now;
        NextCheckAt = null;
    }

    /// <summary>Marks an issued certificate past its validity as expired.</summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns><see langword="true"/> when it expired now.</returns>
    public bool ExpireIfPast(DateTimeOffset now)
    {
        if (Status is not CertificateOrderStatus.Issued || NotAfter is not { } notAfter || notAfter > now)
        {
            return false;
        }

        Status = CertificateOrderStatus.Expired;
        NextCheckAt = null;
        ScheduleDueRenewal(now);
        return true;
    }

    /// <summary>Builds a new host reference for an order: random, so it says nothing about the client.</summary>
    /// <returns>The reference.</returns>
    private static string NewReference() => Guid.NewGuid().ToString("N");

    /// <summary>Cuts a text to a length.</summary>
    /// <param name="value">The text.</param>
    /// <param name="max">The longest it may be.</param>
    /// <returns>The text, at most <paramref name="max"/> characters.</returns>
    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    /// <summary>Refuses an operation the current status does not allow.</summary>
    /// <param name="expected">The status the operation needs.</param>
    /// <exception cref="DomainRuleException">The status differs.</exception>
    private void RequireStatus(CertificateOrderStatus expected)
    {
        if (Status != expected)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", $"The certificate is {Status}, not {expected}.");
        }
    }

    /// <summary>Stores the authority's reference.</summary>
    /// <param name="provisioningRef">The reference.</param>
    /// <exception cref="DomainRuleException">It is empty or too long.</exception>
    private void SetReference(string provisioningRef)
    {
        if (string.IsNullOrWhiteSpace(provisioningRef) || provisioningRef.Length > MaxReferenceLength)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", "The authority answered no usable order reference.");
        }

        ProvisioningRef = provisioningRef;
    }

    /// <summary>Records which paid line a renewal that starts now belongs to; any due renewal is started by it.</summary>
    /// <param name="invoiceItemId">The paid invoice line, or <see langword="null"/> for a renewal no line paid for.</param>
    private void RecordRenewalStarted(int? invoiceItemId)
    {
        if (invoiceItemId is { } item)
        {
            RenewalInvoiceItemId = item;
        }

        IsRenewalDue = false;
    }

    /// <summary>Makes a due paid renewal the background job's next work, once the certificate can be renewed again.</summary>
    /// <param name="now">The current moment (UTC).</param>
    private void ScheduleDueRenewal(DateTimeOffset now)
    {
        if (CanStartDueRenewal)
        {
            NextCheckAt = now;
        }
    }

    /// <summary>Makes the request saved with a reissue's claim the certificate's request, and discards it from the claim.</summary>
    private void ApplyPendingReissueRequest()
    {
        if (PendingReissueRequest is not { } pending)
        {
            return;
        }

        SetRequest(pending.CsrPem, pending.CommonName, pending.Sans, pending.DcvMethod, pending.ApproverEmail, pending.ApproverEmails);
        PendingReissueRequest = null;
    }

    /// <summary>Stores a request the host checked.</summary>
    /// <param name="csrPem">The CSR.</param>
    /// <param name="commonName">The common name.</param>
    /// <param name="sans">The other names.</param>
    /// <param name="dcvMethod">The validation method.</param>
    /// <param name="approverEmail">The approver address.</param>
    /// <param name="approverEmails">The approver address per name, each name the common name or one of <paramref name="sans"/>.</param>
    /// <exception cref="DomainRuleException">A value is out of range.</exception>
    private void SetRequest(
        string csrPem, string commonName, IReadOnlyList<string> sans, CertificateDcvMethod dcvMethod, string? approverEmail,
        IReadOnlyDictionary<string, string>? approverEmails)
    {
        ValidateRequest(csrPem, commonName, sans, dcvMethod, approverEmail, approverEmails);
        CsrPem = csrPem;
        CommonName = commonName;
        _sans = [.. sans];
        DcvMethod = dcvMethod;
        ApproverEmail = dcvMethod is CertificateDcvMethod.Email ? approverEmail : null;
        _approverEmails = dcvMethod is CertificateDcvMethod.Email && approverEmails is { Count: > 0 }
            ? new Dictionary<string, string>(approverEmails, StringComparer.Ordinal)
            : null;
    }

    /// <summary>Refuses a request that is incomplete or out of range.</summary>
    /// <param name="csrPem">The CSR.</param>
    /// <param name="commonName">The common name.</param>
    /// <param name="sans">The other names.</param>
    /// <param name="dcvMethod">The validation method.</param>
    /// <param name="approverEmail">The approver address.</param>
    /// <param name="approverEmails">The approver address per name, each name the common name or one of <paramref name="sans"/>.</param>
    /// <exception cref="DomainRuleException">A value is out of range.</exception>
    private static void ValidateRequest(
        string csrPem, string commonName, IReadOnlyList<string> sans, CertificateDcvMethod dcvMethod, string? approverEmail,
        IReadOnlyDictionary<string, string>? approverEmails)
    {
        ArgumentNullException.ThrowIfNull(sans);
        if (string.IsNullOrWhiteSpace(csrPem) || csrPem.Length > MaxCsrLength
            || string.IsNullOrWhiteSpace(commonName) || commonName.Length > MaxNameLength
            || sans.Count > MaxSans || sans.Any(name => string.IsNullOrWhiteSpace(name) || name.Length > MaxNameLength)
            || (dcvMethod is CertificateDcvMethod.Email && string.IsNullOrWhiteSpace(approverEmail))
            || (approverEmail?.Length ?? 0) > MaxEmailLength
            || (approverEmails is not null && !IsApproverMapFor(approverEmails, commonName, sans)))
        {
            throw new DomainRuleException("CERTIFICATE_REQUEST_INVALID", "The certificate request is incomplete or out of range.");
        }
    }

    /// <summary>Tells whether an approver map names only the request's own names, each with an address of a sane length.</summary>
    /// <param name="approverEmails">The map.</param>
    /// <param name="commonName">The common name.</param>
    /// <param name="sans">The other names.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    private static bool IsApproverMapFor(IReadOnlyDictionary<string, string> approverEmails, string commonName, IReadOnlyList<string> sans)
    {
        return approverEmails.All(entry =>
            (string.Equals(entry.Key, commonName, StringComparison.Ordinal) || sans.Contains(entry.Key, StringComparer.Ordinal))
            && !string.IsNullOrWhiteSpace(entry.Value) && entry.Value.Length <= MaxEmailLength);
    }

    /// <summary>Applies a status the authority reported.</summary>
    /// <param name="status">The status.</param>
    /// <param name="steps">The validation steps.</param>
    /// <param name="nextCheckAt">When to ask again while in progress.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="DomainRuleException">The status is one only the host sets.</exception>
    private void ApplyStatus(CertificateOrderStatus status, IReadOnlyList<CertificateValidationStep> steps, DateTimeOffset nextCheckAt, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (status is CertificateOrderStatus.AwaitingConfiguration or CertificateOrderStatus.Submitting or CertificateOrderStatus.Reissuing)
        {
            throw new DomainRuleException("CERTIFICATE_ORDER_STATE_INVALID", "An authority cannot report a status only the host sets.");
        }

        // Issued is recorded only with the certificate in hand (RecordIssued): until then the order is still validating, so an
        // authority that says issued but cannot hand the certificate over never makes the host show one.
        Status = status is CertificateOrderStatus.Issued ? CertificateOrderStatus.Validating : status;
        _validationSteps = [.. steps];
        CheckedAt = now;
        NextCheckAt = IsInProgress ? nextCheckAt : null;
        ScheduleDueRenewal(now);
    }
}
