using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Domain.Billing;

namespace Innovayse.Hostpanel.Integration.Tests.Billing;

/// <summary>Unit tests for <see cref="GatewayRefundClaimUrl"/>: only an absolute HTTPS link without user info survives.</summary>
public sealed class GatewayRefundClaimUrlTests
{
    /// <summary>An acceptable link is returned in its absolute form.</summary>
    [Fact]
    public void Acceptable_AnHttpsLink_IsKept() =>
        GatewayRefundClaimUrl.Acceptable("https://pay.example.com/claim/abc").Should().Be("https://pay.example.com/claim/abc");

    /// <summary>A link the host must not show is dropped.</summary>
    /// <param name="stored">The stored link.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://pay.example.com/claim")]
    [InlineData("javascript:alert(1)")]
    [InlineData("//pay.example.com/claim")]
    [InlineData("/claim/abc")]
    [InlineData("https://user:secret@pay.example.com/claim")]
    [InlineData("not a url")]
    public void Acceptable_AnUnsafeLink_IsDropped(string? stored) =>
        GatewayRefundClaimUrl.Acceptable(stored).Should().BeNull();

    /// <summary>A link longer than the table holds is dropped.</summary>
    [Fact]
    public void Acceptable_ATooLongLink_IsDropped() =>
        GatewayRefundClaimUrl.Acceptable("https://pay.example.com/" + new string('a', PendingGatewayRefund.MaxClaimUrlLength))
            .Should().BeNull();
}
