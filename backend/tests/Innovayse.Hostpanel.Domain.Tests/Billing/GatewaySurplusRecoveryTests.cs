using Innovayse.Hostpanel.Domain.Billing;

namespace Innovayse.Hostpanel.Domain.Tests.Billing;

/// <summary>
/// Unit tests for <see cref="GatewaySurplusRecovery"/>: the part of a reversed payment that went to the balance comes off
/// the balance as far as it holds it, and the rest is a shortfall for staff.
/// </summary>
public sealed class GatewaySurplusRecoveryTests
{
    /// <summary>A balance that still holds the whole surplus covers it: nothing is short.</summary>
    [Fact]
    public void Plan_BalanceHoldsTheSurplus_TakesItAllFromCredit()
    {
        var recovery = GatewaySurplusRecovery.Plan(surplus: 10m, creditBalance: 25m);

        recovery.FromCredit.Should().Be(10m);
        recovery.Shortfall.Should().Be(0m);
        recovery.HasShortfall.Should().BeFalse();
    }

    /// <summary>A balance the client partly spent covers what it holds; the rest is short.</summary>
    [Fact]
    public void Plan_BalancePartlySpent_TakesWhatItHoldsAndLeavesTheRestShort()
    {
        var recovery = GatewaySurplusRecovery.Plan(surplus: 10m, creditBalance: 4m);

        recovery.FromCredit.Should().Be(4m);
        recovery.Shortfall.Should().Be(6m);
        recovery.HasShortfall.Should().BeTrue();
    }

    /// <summary>An empty balance covers nothing; a negative one is read as empty, never as a debt to add to.</summary>
    /// <param name="balance">The balance.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Plan_EmptyBalance_LeavesItAllShort(decimal balance)
    {
        var recovery = GatewaySurplusRecovery.Plan(surplus: 10m, creditBalance: balance);

        recovery.FromCredit.Should().Be(0m);
        recovery.Shortfall.Should().Be(10m);
    }

    /// <summary>No surplus leaves nothing to take and nothing short.</summary>
    [Fact]
    public void Plan_NoSurplus_IsEmpty()
    {
        GatewaySurplusRecovery.Plan(surplus: 0m, creditBalance: 50m).Should().Be(default(GatewaySurplusRecovery));
    }

    /// <summary>A negative surplus is a caller bug.</summary>
    [Fact]
    public void Plan_NegativeSurplus_Throws()
    {
        var plan = () => GatewaySurplusRecovery.Plan(surplus: -1m, creditBalance: 50m);

        plan.Should().Throw<ArgumentOutOfRangeException>();
    }
}
