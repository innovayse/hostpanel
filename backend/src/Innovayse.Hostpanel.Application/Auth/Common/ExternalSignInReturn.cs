namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>The body of the start and link routes: where the browser returns once the attempt ends.</summary>
/// <param name="ReturnPath">A local path, or <see langword="null"/> for the default page.</param>
public sealed record ExternalSignInReturn(string? ReturnPath);
