using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Certificates;

/// <summary>Tests of <see cref="CertificateOrder"/>: the idempotency reference, the status rules and the key guard.</summary>
public sealed class CertificateOrderTests
{
    /// <summary>The moment every test starts at.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The request a reissue is claimed with in these tests.</summary>
    private static readonly CertificateRequestDetails NewRequest =
        new("csr-2", "new.example.com", ["www.new.example.com"], CertificateDcvMethod.Cname, null, null);

    /// <summary>A new certificate awaits configuration with a reference already chosen.</summary>
    [Fact]
    public void Create_AwaitsConfiguration_WithReference()
    {
        var order = CertificateOrder.Create(7, 3, "dv", 12, Now);

        order.Status.Should().Be(CertificateOrderStatus.AwaitingConfiguration);
        order.ServiceReference.Should().NotBeNullOrWhiteSpace();
        order.ProvisioningRef.Should().BeNull();
    }

    /// <summary>A submission keeps its reference, so a retry finds the order instead of buying again.</summary>
    [Fact]
    public void Submit_KeepsReference_AndIsDue()
    {
        var order = CertificateOrder.Create(7, 3, "dv", 12, Now);
        var reference = order.ServiceReference;

        Submit(order);

        order.Status.Should().Be(CertificateOrderStatus.Submitting);
        order.ServiceReference.Should().Be(reference);
        order.NextCheckAt.Should().Be(Now);
    }

    /// <summary>E-mail validation without an approver is refused.</summary>
    [Fact]
    public void Submit_EmailWithoutApprover_Throws()
    {
        var order = CertificateOrder.Create(7, 3, "dv", 12, Now);

        var act = () => order.Submit("csr", "example.com", [], CertificateDcvMethod.Email, null, null, Now);

        act.Should().Throw<DomainRuleException>();
    }

    /// <summary>An authority that says issued without handing the certificate over never makes it issued.</summary>
    [Fact]
    public void RecordPlaced_Issued_StaysValidatingUntilStored()
    {
        var order = CertificateOrder.Create(7, 3, "dv", 12, Now);
        Submit(order);

        order.RecordPlaced("ord-1", CertificateOrderStatus.Issued, [], Now.AddMinutes(10), Now);

        order.Status.Should().Be(CertificateOrderStatus.Validating);
        order.HasCertificate.Should().BeFalse();
    }

    /// <summary>A refused first order goes back to the client under a fresh reference.</summary>
    [Fact]
    public void RecordSubmissionRefused_FirstOrder_BackToClient()
    {
        var order = CertificateOrder.Create(7, 3, "dv", 12, Now);
        Submit(order);
        var reference = order.ServiceReference;

        order.RecordSubmissionRefused("PANEL_CSR_INVALID", Now);

        order.Status.Should().Be(CertificateOrderStatus.AwaitingConfiguration);
        order.FailureCode.Should().Be("PANEL_CSR_INVALID");
        order.ServiceReference.Should().NotBe(reference);
    }

    /// <summary>Material that holds a private key is never stored.</summary>
    [Fact]
    public void RecordIssued_PrivateKey_Throws()
    {
        var order = Placed();

        var act = () => order.RecordIssued("-----BEGIN PRIVATE KEY-----", string.Empty, "01", Now, Now.AddYears(1), Now);

        act.Should().Throw<DomainRuleException>();
        order.HasCertificate.Should().BeFalse();
    }

    /// <summary>A DNS TXT step keeps its record name and value, so the client can be shown what to publish.</summary>
    [Fact]
    public void RecordStatus_KeepsTxtRecordOfDnsTxtStep()
    {
        var order = Placed();
        var step = new CertificateValidationStep(
            "example.com", CertificateDcvMethod.DnsTxt, CertificateValidationStepStatus.Pending, null, null, null, null, null,
            "_dnsauth.example.com", "token-123");

        order.RecordStatus(CertificateOrderStatus.Validating, [step], Now.AddMinutes(10), Now);

        var stored = order.ValidationSteps.Should().ContainSingle().Subject;
        stored.TxtRecordName.Should().Be("_dnsauth.example.com");
        stored.TxtRecordValue.Should().Be("token-123");
    }

    /// <summary>
    /// A renewal links to the old order and takes a new reference; a refusal keeps it a renewal that awaits the client's new
    /// request, still linked to the old order and holding the issued certificate, so the transition the handlers relied on
    /// afterwards is never needed.
    /// </summary>
    [Fact]
    public void BeginRenewal_ThenRefused_AwaitsRenewalRequest()
    {
        var order = Placed();
        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "01", Now, Now.AddYears(1), Now);
        var reference = order.ServiceReference;

        order.BeginRenewal(Now);

        order.PreviousProvisioningRef.Should().Be("ord-1");
        order.ServiceReference.Should().NotBe(reference);
        order.Status.Should().Be(CertificateOrderStatus.Submitting);

        var renewalReference = order.ServiceReference;
        order.RecordSubmissionRefused("PANEL_REFUSED", Now);

        order.Status.Should().Be(CertificateOrderStatus.AwaitingConfiguration);
        order.IsAwaitingRenewalRequest.Should().BeTrue();
        order.PreviousProvisioningRef.Should().Be("ord-1");
        order.ProvisioningRef.Should().BeNull();
        order.ServiceReference.Should().NotBe(renewalReference);
        order.FailureCode.Should().Be("PANEL_REFUSED");
        order.HasCertificate.Should().BeTrue();
        order.NextCheckAt.Should().BeNull();

        // Withdrawn, it goes back to the issued order.
        order.WithdrawRenewalRequest(Now);
        order.Status.Should().Be(CertificateOrderStatus.Issued);
        order.ProvisioningRef.Should().Be("ord-1");
        order.PreviousProvisioningRef.Should().BeNull();
    }

    /// <summary>A refused renewal is replaced by the client's next submission, which is placed as a renewal of the same order.</summary>
    [Fact]
    public void RefusedRenewal_NextSubmission_IsPlacedAsTheRenewal()
    {
        var order = Placed();
        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "01", Now, Now.AddYears(1), Now);
        order.BeginRenewal(Now);
        order.RecordSubmissionRefused("PANEL_CSR_INVALID", Now);

        Submit(order);

        order.Status.Should().Be(CertificateOrderStatus.Submitting);
        order.PreviousProvisioningRef.Should().Be("ord-1");
        order.FailureCode.Should().BeNull();

        order.RecordPlaced("ord-2", CertificateOrderStatus.Validating, [], Now.AddMinutes(10), Now);
        order.ProvisioningRef.Should().Be("ord-2");
        order.PreviousProvisioningRef.Should().Be("ord-1");
    }

    /// <summary>A claim moves the next check of a submitting certificate past the attempt, so the background job leaves it alone.</summary>
    [Fact]
    public void ClaimPlacement_Submitting_MovesTheNextCheck()
    {
        var order = CertificateOrder.Create(7, 3, "dv", 12, Now);
        Submit(order);

        order.ClaimPlacement(Now.AddMinutes(10), Now);

        order.Status.Should().Be(CertificateOrderStatus.Submitting);
        order.NextCheckAt.Should().Be(Now.AddMinutes(10));
        order.CheckedAt.Should().Be(Now);
    }

    /// <summary>Only a submitting certificate can be claimed for placing, and only an issued one for a reissue.</summary>
    [Fact]
    public void Claims_WrongStatus_Throw()
    {
        var order = CertificateOrder.Create(7, 3, "dv", 12, Now);

        var place = () => order.ClaimPlacement(Now.AddMinutes(10), Now);
        var reissue = () => order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        place.Should().Throw<DomainRuleException>();
        reissue.Should().Throw<DomainRuleException>();
    }

    /// <summary>
    /// A renewal that needs a new request goes back to the client linked to the old order, keeps the issued certificate, and the
    /// client's next submission is placed as a renewal.
    /// </summary>
    [Fact]
    public void AwaitRenewalRequest_LinksOldOrder_AndTakesNewSubmission()
    {
        var order = Placed();
        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "01", Now, Now.AddYears(1), Now);
        var reference = order.ServiceReference;

        order.AwaitRenewalRequest(Now);

        order.Status.Should().Be(CertificateOrderStatus.AwaitingConfiguration);
        order.PreviousProvisioningRef.Should().Be("ord-1");
        order.ProvisioningRef.Should().BeNull();
        order.ServiceReference.Should().NotBe(reference);
        order.HasCertificate.Should().BeTrue();

        Submit(order);

        order.Status.Should().Be(CertificateOrderStatus.Submitting);
        order.PreviousProvisioningRef.Should().Be("ord-1");
    }

    /// <summary>A certificate that was never issued cannot await a renewal request.</summary>
    [Fact]
    public void AwaitRenewalRequest_NotIssued_Throws()
    {
        var order = Placed();

        var act = () => order.AwaitRenewalRequest(Now);

        act.Should().Throw<DomainRuleException>();
    }

    /// <summary>A withdrawn renewal request puts the certificate back on the order it renews, still issued.</summary>
    [Fact]
    public void WithdrawRenewalRequest_RestoresIssuedOrder()
    {
        var order = Placed();
        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "01", Now, Now.AddYears(1), Now);
        order.AwaitRenewalRequest(Now);
        order.IsAwaitingRenewalRequest.Should().BeTrue();

        order.WithdrawRenewalRequest(Now);

        order.Status.Should().Be(CertificateOrderStatus.Issued);
        order.ProvisioningRef.Should().Be("ord-1");
        order.PreviousProvisioningRef.Should().BeNull();
        order.IsAwaitingRenewalRequest.Should().BeFalse();
    }

    /// <summary>A withdrawn renewal of a certificate past its validity leaves it expired.</summary>
    [Fact]
    public void WithdrawRenewalRequest_PastValidity_Expired()
    {
        var order = Placed();
        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "01", Now, Now.AddDays(1), Now);
        order.AwaitRenewalRequest(Now);

        order.WithdrawRenewalRequest(Now.AddDays(2));

        order.Status.Should().Be(CertificateOrderStatus.Expired);
        order.ProvisioningRef.Should().Be("ord-1");
    }

    /// <summary>A first order awaiting its request has no renewal to withdraw.</summary>
    [Fact]
    public void WithdrawRenewalRequest_FirstOrder_Throws()
    {
        var order = CertificateOrder.Create(7, 3, "dv", 12, Now);

        order.IsAwaitingRenewalRequest.Should().BeFalse();
        var act = () => order.WithdrawRenewalRequest(Now);

        act.Should().Throw<DomainRuleException>();
    }

    /// <summary>An issued certificate past its validity expires.</summary>
    [Fact]
    public void ExpireIfPast_AfterNotAfter_Expires()
    {
        var order = Placed();
        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "01", Now, Now.AddDays(1), Now);

        order.ExpireIfPast(Now.AddDays(2)).Should().BeTrue();
        order.Status.Should().Be(CertificateOrderStatus.Expired);
    }

    /// <summary>An approver per name is kept for e-mail validation, and dropped for any other method.</summary>
    [Fact]
    public void Submit_ApproverPerName_KeptOnlyForEmail()
    {
        var approvers = new Dictionary<string, string> { ["www.example.com"] = "admin@www.example.com" };
        var email = CertificateOrder.Create(7, 3, "dv", 12, Now);
        var dns = CertificateOrder.Create(8, 3, "dv", 12, Now);

        email.Submit("csr", "example.com", ["www.example.com"], CertificateDcvMethod.Email, "admin@example.com", null, Now, approvers);
        dns.Submit("csr", "example.com", ["www.example.com"], CertificateDcvMethod.DnsTxt, null, null, Now, approvers);

        email.ApproverEmails.Should().Equal(approvers);
        dns.ApproverEmails.Should().BeNull();
        dns.DcvMethod.Should().Be(CertificateDcvMethod.DnsTxt);
    }

    /// <summary>An approver map that names a name the request does not carry is refused.</summary>
    [Fact]
    public void Submit_ApproverForAnotherName_Throws()
    {
        var order = CertificateOrder.Create(7, 3, "dv", 12, Now);
        var approvers = new Dictionary<string, string> { ["other.example.com"] = "admin@example.com" };

        var act = () => order.Submit("csr", "example.com", [], CertificateDcvMethod.Email, "admin@example.com", null, Now, approvers);

        act.Should().Throw<DomainRuleException>();
    }

    /// <summary>A reissue claim moves an issued certificate to reissuing, keeps it downloadable and is due once the claim runs out.</summary>
    [Fact]
    public void ClaimReissue_MovesToReissuing_KeepsCertificate()
    {
        var order = Issued();

        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        order.Status.Should().Be(CertificateOrderStatus.Reissuing);
        order.HasCertificate.Should().BeTrue();
        order.NextCheckAt.Should().Be(Now.AddMinutes(10));
        order.IsInProgress.Should().BeFalse();
    }

    /// <summary>A second claim while a reissue runs is refused, so a second reissue never reaches the authority.</summary>
    [Fact]
    public void ClaimReissue_WhileReissuing_Throws()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        var again = () => order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        again.Should().Throw<DomainRuleException>();
    }

    /// <summary>A reissue the authority accepted replaces the request with the one saved with the claim and validates again.</summary>
    [Fact]
    public void RecordReissued_FromReissuing_ReplacesRequest()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        order.RecordReissued("ord-2", CertificateOrderStatus.Validating, [], Now.AddMinutes(5), Now);

        order.Status.Should().Be(CertificateOrderStatus.Validating);
        order.ProvisioningRef.Should().Be("ord-2");
        order.CsrPem.Should().Be("csr-2");
        order.CommonName.Should().Be("new.example.com");        order.PendingReissueRequest.Should().BeNull();
    }

    /// <summary>A reissue is recorded only under its claim.</summary>
    [Fact]
    public void RecordReissued_WithoutClaim_Throws()
    {
        var order = Issued();

        var act = () => order.RecordReissued("ord-2", CertificateOrderStatus.Validating, [], Now, Now);

        act.Should().Throw<DomainRuleException>();
    }

    /// <summary>A refused reissue goes back to issued with the old request and the expiry check.</summary>
    [Fact]
    public void RecordReissueRefused_BackToIssued()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        order.RecordReissueRefused(Now);

        order.Status.Should().Be(CertificateOrderStatus.Issued);
        order.CsrPem.Should().Be("csr");
        order.ProvisioningRef.Should().Be("ord-1");
        order.NextCheckAt.Should().Be(order.NotAfter);
        order.FailureCode.Should().BeNull();
    }

    /// <summary>A reissue whose answer was lost stays reissuing and is read again later.</summary>
    [Fact]
    public void RecordReissueUnfinished_StaysReissuing()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        order.RecordReissueUnfinished(Now.AddMinutes(20), Now);

        order.Status.Should().Be(CertificateOrderStatus.Reissuing);
        order.NextCheckAt.Should().Be(Now.AddMinutes(20));
    }

    /// <summary>An unanswered reissue the authority reports validating takes its reference and is validated again.</summary>
    [Fact]
    public void ResolveReissue_Validating_TakesReference()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        order.ResolveReissue("ord-2", CertificateOrderStatus.Validating, [], Now.AddMinutes(30), Now);

        order.Status.Should().Be(CertificateOrderStatus.Validating);
        order.ProvisioningRef.Should().Be("ord-2");
        order.NextCheckAt.Should().Be(Now.AddMinutes(30));
        order.HasCertificate.Should().BeTrue();
    }

    /// <summary>An unanswered reissue reported issued waits for its certificate as validating, then is issued once stored.</summary>
    [Fact]
    public void ResolveReissue_Issued_ValidatingUntilStored()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        order.ResolveReissue("ord-1", CertificateOrderStatus.Issued, [], Now.AddMinutes(30), Now);
        order.Status.Should().Be(CertificateOrderStatus.Validating);

        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "02", Now, Now.AddYears(1), Now);
        order.Status.Should().Be(CertificateOrderStatus.Issued);
        order.SerialNumber.Should().Be("02");
    }

    /// <summary>A status only the host sets is refused and leaves the reissue untouched.</summary>
    [Fact]
    public void ResolveReissue_HostStatus_ThrowsWithoutChange()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        var act = () => order.ResolveReissue("ord-2", CertificateOrderStatus.Reissuing, [], Now, Now);

        act.Should().Throw<DomainRuleException>();
        order.Status.Should().Be(CertificateOrderStatus.Reissuing);
        order.ProvisioningRef.Should().Be("ord-1");
    }

    /// <summary>A certificate being reissued can neither be renewed nor reported on through the plain status path.</summary>
    [Fact]
    public void Reissuing_RefusesRenewalAndStatus()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        var renew = () => order.BeginRenewal(Now);
        var status = () => order.RecordStatus(CertificateOrderStatus.Validating, [], Now, Now);

        renew.Should().Throw<DomainRuleException>();
        status.Should().Throw<DomainRuleException>();
    }

    /// <summary>A certificate being reissued can still be revoked.</summary>
    [Fact]
    public void Reissuing_CanBeRevoked()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        order.MarkRevoked(Now);

        order.Status.Should().Be(CertificateOrderStatus.Revoked);
    }

    /// <summary>A reissue claim keeps the new request beside the recorded one until the reissue resolves.</summary>
    [Fact]
    public void ClaimReissue_KeepsNewRequestPending()
    {
        var order = Issued();

        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        order.PendingReissueRequest.Should().NotBeNull();
        order.PendingReissueRequest!.CsrPem.Should().Be("csr-2");
        order.PendingReissueRequest.CommonName.Should().Be("new.example.com");
        order.CsrPem.Should().Be("csr");
        order.CommonName.Should().Be("example.com");
    }

    /// <summary>A reissue claimed with an out-of-range request is refused and leaves the certificate issued.</summary>
    [Fact]
    public void ClaimReissue_InvalidRequest_ThrowsWithoutChange()
    {
        var order = Issued();
        var invalid = NewRequest with { DcvMethod = CertificateDcvMethod.Email, ApproverEmail = null };

        var act = () => order.ClaimReissue(invalid, Now.AddMinutes(10), Now);

        act.Should().Throw<DomainRuleException>();
        order.Status.Should().Be(CertificateOrderStatus.Issued);
        order.PendingReissueRequest.Should().BeNull();
    }

    /// <summary>An unanswered reissue that resolves keeps its request pending until a certificate shows which one it certifies.</summary>
    [Fact]
    public void ResolveReissue_KeepsPendingRequestUntilIssued()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);
        order.RecordReissueUnfinished(Now.AddMinutes(20), Now);

        order.ResolveReissue("ord-2", CertificateOrderStatus.Validating, [], Now.AddMinutes(30), Now);

        order.CsrPem.Should().Be("csr");
        order.CommonName.Should().Be("example.com");
        order.PendingReissueRequest!.CsrPem.Should().Be("csr-2");
    }

    /// <summary>A stored certificate that certifies the reissue's key makes the reissue's request the certificate's.</summary>
    [Fact]
    public void SettlePendingReissueRequest_Certified_AppliesPendingRequest()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);
        order.ResolveReissue("ord-2", CertificateOrderStatus.Issued, [], Now.AddMinutes(30), Now);
        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "02", Now, Now.AddYears(1), Now);

        order.SettlePendingReissueRequest(certifiesPendingRequest: true);

        order.CsrPem.Should().Be("csr-2");
        order.CommonName.Should().Be("new.example.com");
        order.Sans.Should().Equal("www.new.example.com");
        order.DcvMethod.Should().Be(CertificateDcvMethod.Cname);
        order.PendingReissueRequest.Should().BeNull();
    }

    /// <summary>A stored certificate that does not certify the reissue's key keeps the old request and discards the reissue's.</summary>
    [Fact]
    public void SettlePendingReissueRequest_NotCertified_KeepsOldRequest()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);
        order.ResolveReissue("ord-1", CertificateOrderStatus.Issued, [], Now.AddMinutes(30), Now);
        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "01", Now, Now.AddYears(1), Now);

        order.SettlePendingReissueRequest(certifiesPendingRequest: false);

        order.CsrPem.Should().Be("csr");
        order.CommonName.Should().Be("example.com");
        order.PendingReissueRequest.Should().BeNull();
    }

    /// <summary>A pending request is settled only once a certificate is stored.</summary>
    [Fact]
    public void SettlePendingReissueRequest_NotIssued_Throws()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        var act = () => order.SettlePendingReissueRequest(certifiesPendingRequest: true);

        act.Should().Throw<DomainRuleException>();
        order.PendingReissueRequest.Should().NotBeNull();
    }

    /// <summary>A status only the host sets leaves the pending request in place for the next read.</summary>
    [Fact]
    public void ResolveReissue_HostStatus_KeepsPendingRequest()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        var act = () => order.ResolveReissue("ord-2", CertificateOrderStatus.Submitting, [], Now, Now);

        act.Should().Throw<DomainRuleException>();
        order.PendingReissueRequest!.CommonName.Should().Be("new.example.com");
        order.CsrPem.Should().Be("csr");
    }

    /// <summary>A refused reissue discards the request it was sent with.</summary>
    [Fact]
    public void RecordReissueRefused_DiscardsPendingRequest()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        order.RecordReissueRefused(Now);

        order.PendingReissueRequest.Should().BeNull();
        order.CommonName.Should().Be("example.com");
    }

    /// <summary>A renewal paid during a reissue is marked due once per paid line, and is not startable while the reissue runs.</summary>
    [Fact]
    public void MarkRenewalDue_WhileReissuing_OncePerLine()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);

        order.MarkRenewalDue(41).Should().BeTrue();
        order.MarkRenewalDue(41).Should().BeFalse();

        order.IsRenewalDue.Should().BeTrue();
        order.RenewalInvoiceItemId.Should().Be(41);
        order.HasRenewalFor(41).Should().BeTrue();
        order.CanStartDueRenewal.Should().BeFalse();
    }

    /// <summary>A second paid line while a renewal is already due joins it instead of replacing it.</summary>
    [Fact]
    public void MarkRenewalDue_AnotherLineWhileDue_KeepsFirst()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);
        order.MarkRenewalDue(41);

        order.MarkRenewalDue(42).Should().BeFalse();

        order.RenewalInvoiceItemId.Should().Be(41);
    }

    /// <summary>A renewal is marked due only while a reissue runs; an issued certificate is renewed right away instead.</summary>
    [Fact]
    public void MarkRenewalDue_NotReissuing_Throws()
    {
        var order = Issued();

        var act = () => order.MarkRenewalDue(41);

        act.Should().Throw<DomainRuleException>();
        order.IsRenewalDue.Should().BeFalse();
    }

    /// <summary>A refused reissue makes a due renewal startable and due for the background job now.</summary>
    [Fact]
    public void RecordReissueRefused_WithDueRenewal_SchedulesItNow()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);
        order.MarkRenewalDue(41);

        order.RecordReissueRefused(Now.AddMinutes(1));

        order.CanStartDueRenewal.Should().BeTrue();
        order.NextCheckAt.Should().Be(Now.AddMinutes(1));
    }

    /// <summary>A reissue resolved through validation keeps the renewal due until the reissued certificate is stored.</summary>
    [Fact]
    public void ResolvedReissue_WithDueRenewal_StartableOnceIssued()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);
        order.MarkRenewalDue(41);

        order.ResolveReissue("ord-2", CertificateOrderStatus.Validating, [], Now.AddMinutes(30), Now);
        order.CanStartDueRenewal.Should().BeFalse();
        order.NextCheckAt.Should().Be(Now.AddMinutes(30));

        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "02", Now, Now.AddYears(1), Now.AddMinutes(40));

        order.CanStartDueRenewal.Should().BeTrue();
        order.NextCheckAt.Should().Be(Now.AddMinutes(40));
    }

    /// <summary>Starting the due renewal clears the mark and keeps the paid line, so it never starts twice.</summary>
    [Fact]
    public void BeginRenewal_ForDueLine_ClearsDueAndKeepsLine()
    {
        var order = Issued();
        order.ClaimReissue(NewRequest, Now.AddMinutes(10), Now);
        order.MarkRenewalDue(41);
        order.RecordReissueRefused(Now);

        order.BeginRenewal(Now, 41);

        order.IsRenewalDue.Should().BeFalse();
        order.CanStartDueRenewal.Should().BeFalse();
        order.HasRenewalFor(41).Should().BeTrue();
        order.Status.Should().Be(CertificateOrderStatus.Submitting);
    }

    /// <summary>A paid renewal that needs a new request also records its line and clears the mark.</summary>
    [Fact]
    public void AwaitRenewalRequest_ForPaidLine_RecordsLine()
    {
        var order = Issued();

        order.AwaitRenewalRequest(Now, 41);

        order.HasRenewalFor(41).Should().BeTrue();
        order.IsRenewalDue.Should().BeFalse();
    }

    /// <summary>Submits a fixed request.</summary>
    /// <param name="order">The certificate.</param>
    private static void Submit(CertificateOrder order) =>
        order.Submit("csr", "example.com", ["www.example.com"], CertificateDcvMethod.Cname, null, null, Now);

    /// <summary>Builds a certificate with a placed order.</summary>
    /// <returns>The certificate.</returns>
    private static CertificateOrder Placed()
    {
        var order = CertificateOrder.Create(7, 3, "dv", 12, Now);
        Submit(order);
        order.RecordPlaced("ord-1", CertificateOrderStatus.Pending, [], Now.AddMinutes(10), Now);
        return order;
    }

    /// <summary>Builds a certificate with an issued order.</summary>
    /// <returns>The certificate.</returns>
    private static CertificateOrder Issued()
    {
        var order = Placed();
        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "01", Now, Now.AddYears(1), Now);
        return order;
    }
}
