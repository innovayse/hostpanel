using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Clients;

/// <summary>
/// Represents a pending invitation for a new user to join a client account.
/// Created by an admin or account owner, consumed when the invitee registers.
/// </summary>
public sealed class Invitation : BaseEntity
{
    /// <summary>How long an issued link can be accepted.</summary>
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <summary>Gets the FK to the client account the user is being invited to.</summary>
    public int ClientId { get; private set; }

    /// <summary>Gets the unique, unguessable token used to accept the invitation.</summary>
    public string Token { get; private set; } = string.Empty;

    /// <summary>Gets the email address of the invited user.</summary>
    public string Email { get; private set; } = string.Empty;

    /// <summary>Gets the first name of the invited user.</summary>
    public string FirstName { get; private set; } = string.Empty;

    /// <summary>Gets the last name of the invited user.</summary>
    public string LastName { get; private set; } = string.Empty;

    /// <summary>Gets the permissions that will be granted upon acceptance.</summary>
    public ClientPermission Permissions { get; private set; }

    /// <summary>Gets the UTC timestamp when this invitation expires.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Gets the UTC timestamp when this invitation was created.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Gets the UTC timestamp when this invitation was accepted, or <see langword="null"/> if still pending.</summary>
    public DateTimeOffset? AcceptedAt { get; private set; }

    /// <summary>Tells whether this invitation has expired at the given moment.</summary>
    /// <param name="now">The moment to test against, UTC.</param>
    /// <returns><see langword="true"/> when <paramref name="now"/> is at or past <see cref="ExpiresAt"/>.</returns>
    public bool IsExpiredAt(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>Gets a value indicating whether this invitation has been accepted.</summary>
    public bool IsAccepted => AcceptedAt.HasValue;

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private Invitation() { }

    /// <summary>
    /// Creates a new invitation for a user to join a client account.
    /// </summary>
    /// <param name="clientId">FK to the client account.</param>
    /// <param name="email">Email address of the invitee.</param>
    /// <param name="firstName">First name of the invitee.</param>
    /// <param name="lastName">Last name of the invitee.</param>
    /// <param name="permissions">Permissions to grant upon acceptance.</param>
    /// <param name="now">The moment the invitation is issued, UTC; it expires 7 days later.</param>
    /// <returns>A new <see cref="Invitation"/> instance with a generated token and 7-day expiry.</returns>
    public static Invitation Create(
        int clientId,
        string email,
        string firstName,
        string lastName,
        ClientPermission permissions,
        DateTimeOffset now)
    {
        return new Invitation
        {
            ClientId = clientId,
            Token = NewToken(),
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            Permissions = permissions,
            CreatedAt = now,
            ExpiresAt = now.Add(Lifetime),
        };
    }

    /// <summary>
    /// Issues this invitation again: a new token, so every earlier link stops working, and a new expiry.
    /// An expired invitation is renewed.
    /// </summary>
    /// <param name="now">The moment of reissuing, UTC; the new link expires 7 days later.</param>
    /// <exception cref="InvalidOperationException">Thrown when the invitation has already been accepted.</exception>
    public void Reissue(DateTimeOffset now)
    {
        if (IsAccepted)
        {
            throw new InvalidOperationException("This invitation has already been accepted.");
        }

        Token = NewToken();
        ExpiresAt = now.Add(Lifetime);
    }

    /// <summary>Generates an unguessable acceptance token.</summary>
    /// <returns>32 hex characters.</returns>
    private static string NewToken() => Guid.NewGuid().ToString("N");

    /// <summary>
    /// Marks this invitation as accepted, setting <see cref="AcceptedAt"/> to <paramref name="acceptedAt"/>.
    /// </summary>
    /// <param name="acceptedAt">When the invitee accepted, UTC.</param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the invitation has already expired or has already been accepted.
    /// </exception>
    public void Accept(DateTimeOffset acceptedAt)
    {
        if (IsExpiredAt(acceptedAt))
        {
            throw new InvalidOperationException("This invitation has expired.");
        }

        if (IsAccepted)
        {
            throw new InvalidOperationException("This invitation has already been accepted.");
        }

        AcceptedAt = acceptedAt;
    }
}
