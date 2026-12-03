namespace Innovayse.Hostpanel.Application.Services.Commands.StartMyTrial;

/// <summary>
/// Command for a client starting the free trial of a product on their own account. Names no account, cycle or
/// amount: the handler resolves the caller and the trial's terms come from the product.
/// </summary>
/// <param name="ProductId">The product whose trial is started.</param>
/// <param name="LocationId">
/// The location the client chose for the trial's virtual server, or <see langword="null"/> for none. Resolved against the
/// product's allowed locations exactly like an order line's (<c>PRODUCT_LOCATION_INVALID</c> when it does not fit).
/// </param>
/// <param name="SshPublicKey">
/// The SSH public key the client gave for the trial's virtual server, or <see langword="null"/> for none; required when the product's
/// platform creates servers only with a key, exactly like an order's.
/// </param>
public sealed record StartMyTrialCommand(int ProductId, string? LocationId = null, string? SshPublicKey = null);
