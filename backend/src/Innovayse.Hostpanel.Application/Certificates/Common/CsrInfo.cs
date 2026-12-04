namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>What a checked CSR asks for. It holds no part of the CSR text itself.</summary>
/// <param name="CommonName">The common name, lower case.</param>
/// <param name="Sans">The DNS names of the subject alternative name extension besides the common name, lower case, each once.</param>
/// <param name="KeyAlgorithm">The key algorithm, <c>RSA</c> or <c>EC</c>.</param>
/// <param name="KeySize">The key size in bits.</param>
public sealed record CsrInfo(string CommonName, IReadOnlyList<string> Sans, string KeyAlgorithm, int KeySize);
