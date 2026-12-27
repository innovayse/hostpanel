namespace Innovayse.Hostpanel.Infrastructure.Auth;

/// <summary>The last sign-in to this product of one person the sign-on provider owns: one row per subject.</summary>
public sealed class SignOnRecord
{
    /// <summary>The longest <see cref="Subject"/> the table stores.</summary>
    public const int MaxSubjectLength = 200;

    /// <summary>Gets or sets the identity provider's subject; the key.</summary>
    public string Subject { get; set; } = string.Empty;

    /// <summary>Gets or sets when the person last signed in to this product, UTC.</summary>
    public DateTimeOffset LastSignedInAt { get; set; }
}
