namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>The readable name of a gateway id that payments are stored under.</summary>
/// <param name="Method">The gateway id as it is stored.</param>
/// <param name="Name">The name to show for it.</param>
public sealed record PaymentMethodNameDto(string Method, string Name);
