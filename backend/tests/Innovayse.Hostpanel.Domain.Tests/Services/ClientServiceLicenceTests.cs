using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services;

namespace Innovayse.Hostpanel.Domain.Tests.Services;

/// <summary>Unit tests for the licence members of a <see cref="ClientService"/>: the binding, the stable reference and the vendor's reference.</summary>
public class ClientServiceLicenceTests
{
    /// <summary>The fixed moment every domain method in these tests is handed as "now".</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A service created for any other product holds no binding and no licence reference.</summary>
    [Fact]
    public void NewService_HoldsNoLicence()
    {
        var service = Pending();

        service.LicenceBinding.Should().BeNull();
        service.LicenceReference.Should().BeNull();
    }

    /// <summary>The reference is made once and every later call answers the very same one, so a retry never sends a new one.</summary>
    [Fact]
    public void EnsureLicenceReference_IsStableAcrossCalls()
    {
        var service = Pending();

        var first = service.EnsureLicenceReference();
        var second = service.EnsureLicenceReference();

        first.Should().NotBeNullOrWhiteSpace().And.Be(second);
        service.LicenceReference.Should().Be(first);
        first.Length.Should().BeLessThanOrEqualTo(ClientService.LicenceReferenceMaxLength);
    }

    /// <summary>Two services never share a reference.</summary>
    [Fact]
    public void EnsureLicenceReference_DiffersBetweenServices()
    {
        Pending().EnsureLicenceReference().Should().NotBe(Pending().EnsureLicenceReference());
    }

    /// <summary>The binding is stored as given.</summary>
    [Fact]
    public void RecordLicenceBinding_StoresTheBinding()
    {
        var service = Pending();

        service.RecordLicenceBinding("203.0.113.10");

        service.LicenceBinding.Should().Be("203.0.113.10");
    }

    /// <summary>A blank binding, or one longer than a host name, is refused.</summary>
    /// <param name="binding">The refused binding.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RecordLicenceBinding_Blank_IsRefused(string binding)
    {
        var act = () => Pending().RecordLicenceBinding(binding);

        act.Should().Throw<ArgumentException>();
    }

    /// <summary>A binding over the column's length is refused.</summary>
    [Fact]
    public void RecordLicenceBinding_TooLong_IsRefused()
    {
        var act = () => Pending().RecordLicenceBinding(new string('a', ClientService.LicenceBindingMaxLength + 1));

        act.Should().Throw<ArgumentException>();
    }

    /// <summary>A rebind stores the reference the vendor answered, which every later call names.</summary>
    [Fact]
    public void RecordLicenceProvisioningRef_ReplacesTheReference()
    {
        var service = Pending();
        service.ActivateOn(5, "lic-1", Now, Now);

        service.RecordLicenceProvisioningRef("lic-2");

        service.ProvisioningRef.Should().Be("lic-2");
    }

    /// <summary>A blank reference is refused, since no later call could find the licence.</summary>
    [Fact]
    public void RecordLicenceProvisioningRef_Blank_IsRefused()
    {
        var act = () => Pending().RecordLicenceProvisioningRef(" ");

        act.Should().Throw<ArgumentException>();
    }

    /// <summary>Creates a pending service.</summary>
    /// <returns>The service.</returns>
    private static ClientService Pending() => ClientService.Create(1, 2, BillingCycle.Monthly, Now);
}
