using Innovayse.Hostpanel.Domain.Services;
using Innovayse.Hostpanel.Domain.Services.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Services;

/// <summary>Unit tests for the <see cref="CancellationRequest"/> entity.</summary>
public sealed class CancellationRequestTests
{
    /// <summary>Backdate moves the request to the day it was made and keeps it open.</summary>
    [Fact]
    public void Backdate_MovesTheCreationDateOnly()
    {
        var request = CancellationRequest.Create(serviceId: 1, CancellationType.EndOfBillingPeriod, "Budget cut");
        var made = new DateTimeOffset(2026, 9, 2, 9, 0, 0, TimeSpan.Zero);

        request.Backdate(made);

        request.CreatedAt.Should().Be(made);
        request.Status.Should().Be(CancellationStatus.Open);
    }

    /// <summary>Withdraw moves an open request to Withdrawn and keeps what it recorded.</summary>
    [Fact]
    public void Withdraw_MarksTheRequestWithdrawn()
    {
        var request = CancellationRequest.Create(serviceId: 1, CancellationType.EndOfBillingPeriod, "Budget cut", setAutoTerminate: true);

        request.Withdraw();

        request.Status.Should().Be(CancellationStatus.Withdrawn);
        request.SetAutoTerminate.Should().BeTrue();
    }

    /// <summary>A new request records that it did not switch the termination on unless told so.</summary>
    [Fact]
    public void Create_DefaultsSetAutoTerminateToFalse()
    {
        var request = CancellationRequest.Create(serviceId: 1, CancellationType.Immediate, null);

        request.SetAutoTerminate.Should().BeFalse();
        request.Status.Should().Be(CancellationStatus.Open);
    }
}
