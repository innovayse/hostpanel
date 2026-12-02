namespace Innovayse.Hostpanel.Infrastructure.Auth;

/// <summary>
/// One browser sign-in session opened through the generic OpenID Connect provider. The browser holds
/// only the opaque <see cref="Id"/> (inside a protected cookie); the serialized authentication ticket lives here,
/// so a session can be ended from the server by deleting its row.
/// </summary>
public sealed class OidcSession
{
    /// <summary>The longest <see cref="Id"/>, <see cref="Subject"/> and <see cref="ProviderSessionId"/> the table stores.</summary>
    public const int MaxKeyLength = 200;

    /// <summary>Gets or sets the opaque random session key the cookie points at.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the identity provider's subject for the signed-in person; the key a revoke-all deletes by.</summary>
    public string Subject { get; set; } = string.Empty;

    /// <summary>Gets or sets the identity provider's own session id (the <c>sid</c> claim), or null when the provider issued none.</summary>
    public string? ProviderSessionId { get; set; }

    /// <summary>Gets or sets the serialized authentication ticket (the claims the cookie scheme restores on each request).</summary>
    public byte[] Ticket { get; set; } = [];

    /// <summary>Gets or sets when the session was opened.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets when the session stops being accepted; expired rows are deleted lazily.</summary>
    public DateTimeOffset ExpiresAt { get; set; }
}
