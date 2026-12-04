namespace Innovayse.Hostpanel.Domain.Servers;

/// <summary>
/// The server module ids the host's own code names, spelled exactly as they are stored. A server's module is an open text id,
/// because a panel plugin declares its own ids (<c>serverModules</c> in its manifest); the host provisions no control panel itself,
/// so every orderable module comes from an installed plugin. <see cref="Linux"/> is an infrastructure type, not a product: listed in
/// the catalog (<see cref="Listed"/>) so an existing server can be added with it, but never orderable. <see cref="Sandbox"/> is the
/// in-process stand-in of development and the public demo, never listed. Compare two ids with <see cref="Same"/>.
/// </summary>
public static class ServerModules
{
    /// <summary>A plain Linux server with no control panel; the SSH agent serves it with its built-in profile, and orders never pick it.</summary>
    public const string Linux = "Linux";

    /// <summary>
    /// The stand-in panel of the development fake provider and of the public demo: those in-process providers answer for it, so
    /// seeded servers can take orders without a live control panel. No real deployment serves it, and the catalog never lists it.
    /// </summary>
    public const string Sandbox = "Sandbox";

    /// <summary>The modules the catalog lists without any plugin installed: only <see cref="Linux"/>, which is listed but never orderable.</summary>
    public static readonly IReadOnlyList<string> Listed = Array.AsReadOnly<string>([Linux]);

    /// <summary>Tells whether two module ids name the same module: ordinal, ignoring case, the one comparison every caller uses.</summary>
    /// <param name="a">The first id, or <see langword="null"/>.</param>
    /// <param name="b">The second id, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when both are set and equal ignoring case.</returns>
    public static bool Same(string? a, string? b)
    {
        return a is not null && b is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
