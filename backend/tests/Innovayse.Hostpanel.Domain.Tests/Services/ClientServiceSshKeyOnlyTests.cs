using Innovayse.Hostpanel.Domain.Orders;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services;

namespace Innovayse.Hostpanel.Domain.Tests.Services;

/// <summary>
/// A virtual server with no root password: the service never stores one (<see cref="ClientService.MarkSshKeyOnly"/>), and the SSH
/// key an order carries is kept in its canonical form only when it is a valid public key.
/// </summary>
public sealed class ClientServiceSshKeyOnlyTests
{
    /// <summary>The fixed moment every domain method in these tests is handed as "now".</summary>
    private static readonly DateTimeOffset Now = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A real ED25519 public key, as a person pastes it with a comment.</summary>
    private const string PastedKey = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIG6EJIHRxsxge2aZnl+clPBfoX0nmvD7FfHXM2QQ3+3b user@host";

    /// <summary>The same key without the comment, which is what the host keeps.</summary>
    private const string CanonicalKey = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIG6EJIHRxsxge2aZnl+clPBfoX0nmvD7FfHXM2QQ3+3b";

    /// <summary>Marking a service key-only drops the password it holds and says so.</summary>
    [Fact]
    public void MarkSshKeyOnly_DropsTheStoredPassword()
    {
        var service = ClientService.Create(1, 2, BillingCycle.Monthly, Now);
        service.AssignHostingAccount("vps1.example.com", "root", "generated-before-the-call");

        service.MarkSshKeyOnly();

        service.SshKeyOnly.Should().BeTrue();
        service.Password.Should().BeNull();
    }

    /// <summary>Clearing the key-only flag makes the service an ordinary server again, still holding no password.</summary>
    [Fact]
    public void ClearSshKeyOnly_ClearsTheFlag()
    {
        var service = ClientService.Create(1, 2, BillingCycle.Monthly, Now);
        service.MarkSshKeyOnly();

        service.ClearSshKeyOnly();

        service.SshKeyOnly.Should().BeFalse();
        service.Password.Should().BeNull();
    }

    /// <summary>Once key-only, no later assignment of the hosting account stores a password.</summary>
    [Fact]
    public void AssignHostingAccount_AfterSshKeyOnly_StoresNoPassword()
    {
        var service = ClientService.Create(1, 2, BillingCycle.Monthly, Now);
        service.MarkSshKeyOnly();

        service.AssignHostingAccount("vps1.example.com", "root", "retry-generated");

        service.Password.Should().BeNull();
        service.Domain.Should().Be("vps1.example.com");
    }

    /// <summary>Staff correcting the hosting account of a key-only service cannot give it a password either.</summary>
    [Fact]
    public void RecordHostingAccount_AfterSshKeyOnly_StoresNoPassword()
    {
        var service = ClientService.Create(1, 2, BillingCycle.Monthly, Now);
        service.MarkSshKeyOnly();

        service.RecordHostingAccount(new ServiceHostingAccount(null, "vps1.example.com", "vm-1", "203.0.113.5", "root", "typed-by-staff"));

        service.Password.Should().BeNull();
        service.Username.Should().Be("root");
    }

    /// <summary>A service that was never marked keeps the password it was given, as before.</summary>
    [Fact]
    public void AssignHostingAccount_WithoutTheFlag_KeepsThePassword()
    {
        var service = ClientService.Create(1, 2, BillingCycle.Monthly, Now);

        service.AssignHostingAccount("vps1.example.com", "root", "kept");

        service.SshKeyOnly.Should().BeFalse();
        service.Password.Should().Be("kept");
    }

    /// <summary>The key an order line carries is stored on the service it creates.</summary>
    [Fact]
    public void CreateOrdered_KeepsTheLinesKey()
    {
        var service = ClientService.CreateOrdered(
            1, 2, BillingCycle.Monthly, null, 5m, 5m, null, null, Now, sshPublicKey: CanonicalKey);

        service.SshPublicKey.Should().Be(CanonicalKey);
        service.SshKeyOnly.Should().BeFalse();
    }

    /// <summary>A pasted key is reduced to its canonical form on the order line: the comment never reaches the platform.</summary>
    [Fact]
    public void OrderItem_Create_KeepsTheCanonicalKeyOnly()
    {
        var order = NewOrder();

        order.AddItem(2, "VPS", BillingCycle.Monthly, 5m, 5m, null, null, sshPublicKey: PastedKey);

        order.Items.Single().SshPublicKey.Should().Be(CanonicalKey);
    }

    /// <summary>A blank key is no key.</summary>
    /// <param name="key">The blank or missing SSH public key.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void OrderItem_Create_BlankKey_IsNone(string? key)
    {
        var order = NewOrder();

        order.AddItem(2, "VPS", BillingCycle.Monthly, 5m, 5m, null, null, sshPublicKey: key);

        order.Items.Single().SshPublicKey.Should().BeNull();
    }

    /// <summary>Something that is not an ED25519 public key, and above all a private key, is refused and never stored.</summary>
    /// <param name="key">The invalid SSH key text.</param>
    [Theory]
    [InlineData("ssh-rsa AAAAB3NzaC1yc2EAAAADAQABAAABAQ user")]
    [InlineData("not a key")]
    [InlineData("-----BEGIN OPENSSH PRIVATE KEY-----\nb3BlbnNzaC1rZXktdjEAAAAA\n-----END OPENSSH PRIVATE KEY-----")]
    public void OrderItem_Create_InvalidKey_IsRefused(string key)
    {
        var order = NewOrder();

        var act = () => order.AddItem(2, "VPS", BillingCycle.Monthly, 5m, 5m, null, null, sshPublicKey: key);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ProductsErrors.ProductSshKeyInvalid);
    }

    /// <summary>Builds an empty order to put a line on.</summary>
    /// <returns>The order.</returns>
    private static Order NewOrder()
    {
        return Order.Create("ORD-1", 1, "bank_transfer", null, "USD", Now);
    }
}
