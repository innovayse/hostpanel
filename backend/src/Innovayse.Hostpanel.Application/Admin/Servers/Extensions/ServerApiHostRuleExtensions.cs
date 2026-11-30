using FluentValidation;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;

namespace Innovayse.Hostpanel.Application.Admin.Servers.Extensions;

/// <summary>
/// The rule chain for a server's API address, kept with the Servers feature that owns <see cref="ServerApiHostRules"/> so the
/// shared validator extensions do not know a feature.
/// </summary>
/// <remarks>
/// Call it directly on <c>RuleFor</c>: it needs the initial rule builder to start its own cascade, so it cannot follow another rule.
/// </remarks>
public static class ServerApiHostRuleExtensions
{
    /// <summary>
    /// Requires a server's API address, when one is given, to be a host name or an IP address of at most
    /// <see cref="ServerApiHostRules.MaxLength"/> characters that the host may dial (see <see cref="ServerApiHostRules"/>). A blank
    /// address passes: the API is then dialled at the host name. Create and update share this one chain, which stops at the first
    /// rule that fails so an address reports one sentence.
    /// </summary>
    /// <typeparam name="T">The command being validated.</typeparam>
    /// <param name="rule">The rule builder for the optional API address property.</param>
    /// <param name="tooLongMessage">The localized sentence reported when the address is longer than a host name may be.</param>
    /// <param name="malformedMessage">The localized sentence reported when the address is not a host name or an IP address.</param>
    /// <param name="refusedMessage">The localized sentence reported when the address is an IP address that is never dialled.</param>
    /// <returns>The rule builder, for chaining.</returns>
    public static IRuleBuilderOptions<T, string?> MustBeAnApiHost<T>(
        this IRuleBuilderInitial<T, string?> rule, string tooLongMessage, string malformedMessage, string refusedMessage)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Cascade(CascadeMode.Stop)
            .MaximumLength(ServerApiHostRules.MaxLength).WithMessage(tooLongMessage)
            .Must(ServerApiHostRules.IsWellFormed).WithMessage(malformedMessage)
            .Must(ServerApiHostRules.IsDialable).WithMessage(refusedMessage);
    }
}
