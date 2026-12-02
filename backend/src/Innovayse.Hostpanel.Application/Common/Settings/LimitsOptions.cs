namespace Innovayse.Hostpanel.Application.Common.Settings;

/// <summary>
/// Optional caps on how much one installation may hold, for an operator who runs Hostpanel for others. Bound from the
/// "Limits" section; a deployment sets a value only to cap that resource.
/// </summary>
/// <remarks>
/// A value that is not set (the default) means unlimited, so an installation that configures nothing behaves exactly as
/// before. A cap is checked when a row is created, never afterwards: lowering a cap below the current count refuses new
/// rows and leaves the existing ones alone.
/// </remarks>
public sealed class LimitsOptions
{
    /// <summary>The configuration section name.</summary>
    public const string SectionName = "Limits";

    /// <summary>
    /// Gets or sets the most clients this installation may hold, or <see langword="null"/> for no cap. Every client row counts,
    /// whatever its status, so a closed client still takes its place; the creation of one more is refused with
    /// <c>INSTANCE_CLIENT_LIMIT_REACHED</c> (409).
    /// </summary>
    public int? MaxClients { get; set; }

    /// <summary>
    /// Gets or sets the most products this installation may hold, or <see langword="null"/> for no cap. Every product row counts,
    /// hidden ones included; the creation of one more is refused with <c>INSTANCE_PRODUCT_LIMIT_REACHED</c> (409).
    /// </summary>
    public int? MaxProducts { get; set; }

    /// <summary>Gets a value indicating whether the values are usable: a cap that is set is a positive whole number (zero or a negative number is a mistake, not "none").</summary>
    public bool IsValid => (MaxClients is null or > 0) && (MaxProducts is null or > 0);
}
