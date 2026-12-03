namespace Innovayse.Hostpanel.Integration.Tests.Certificates;

/// <summary>
/// Fixed certificate requests signed with SHA-1, for the tests of the weak signature check. .NET on Linux refuses to sign
/// with SHA-1, so these cannot be built at run time; they are kept as text and shared by every test that needs one.
/// </summary>
internal static class WeakCsrFixtures
{
    // Fixed CSRs made with openssl, with throwaway keys that were discarded. .NET on Linux refuses to sign with SHA-1,
    // so these weak signatures cannot be built at run time. Each verifies, subject CN=example.com.

    /// <summary>An RSA 2048 CSR signed with sha1WithRSAEncryption (PKCS#1 v1.5).</summary>
    public const string RsaSha1Csr = """
        -----BEGIN CERTIFICATE REQUEST-----
        MIICWzCCAUMCAQAwFjEUMBIGA1UEAwwLZXhhbXBsZS5jb20wggEiMA0GCSqGSIb3
        DQEBAQUAA4IBDwAwggEKAoIBAQC+OAKo04lD2iS7mmF8vIfBaVBctUqfyoD3unau
        skLWzFiuRBHnp3iis/82sNhK9REwaEmz8i6eWh11mRcZCgJMmmzShjTOf7Z9gDz1
        1gU9v2B6g2ZCXSoZKIs4aIc541yghYTgqEChynEaP2fmJr0LzgwxPPIN9/cLuICo
        OcnGGgJ1lqMUz+58ERCnYZruVTzTg0uVp5H2sgxISDvRdFtp5iLPf5KpPDuBT2kP
        v9PxeWAW7sxuMWzhDjQV5MgUkK8lJ6s44hRML7bCmY2SZgj7+AMKKymsTmrAAOK/
        Qlq+gUkX1hUNoQfkdDvIZzejiKeiZJa8lGoE6rHxhNMhOoLVAgMBAAGgADANBgkq
        hkiG9w0BAQUFAAOCAQEAsObSABKhXWbf1QdcoOk/4D3h7NMKtDYxhIDv6gW3X810
        147G/AFvG1/lpEKcdMYtUQ2oxlYT+atWq3WL+xi1sY3EL6G7nXiXxLf928ORxkSd
        y7vKZdZi3g8ISokTT/XaU7hAmAJBKrbDxdtK1F43o2R613cMJvacEfTY2KO4JF65
        dD5k8zvd4qgu9Yvx4jOTqy1sOKG1Fpkwtk6fvHoYkV3+RM8HB0z2MzJDmaxY2W1u
        +qMCGbv3AgziSJJ4L6WuNQZZkdznEzuH1TB5Z903SPhNCUzmsM3Bu66BNytqQd+X
        T4gfiggTtWfnVx9YHbDbpnfYWAKreROk1VgtysIlDw==
        -----END CERTIFICATE REQUEST-----
        """;

    /// <summary>A P-256 CSR signed with ecdsa-with-SHA1.</summary>
    public const string EcdsaSha1Csr = """
        -----BEGIN CERTIFICATE REQUEST-----
        MIHQMHgCAQAwFjEUMBIGA1UEAwwLZXhhbXBsZS5jb20wWTATBgcqhkjOPQIBBggq
        hkjOPQMBBwNCAAQUBd1v3mXTS2lUbBi9/Late01mHMqoinSnK66p0xRnqgncGikM
        7fMbJ2HtPqt0nUTkMpMF6AmRlIbNu/QLsmGFoAAwCQYHKoZIzj0EAQNJADBGAiEA
        vk4Ueqrjd7MAuZZWOOXyBmrzjJB45S1BRwOvhf+ibRICIQDJ4x+tNk09deaEUUQD
        2FFeB3TDnbmERMvPqBDv9Zqx0g==
        -----END CERTIFICATE REQUEST-----
        """;

    /// <summary>An RSA 2048 CSR signed with RSASSA-PSS and a SHA-1 digest.</summary>
    public const string PssSha1Csr = """
        -----BEGIN CERTIFICATE REQUEST-----
        MIICWzCCAUMCAQAwFjEUMBIGA1UEAwwLZXhhbXBsZS5jb20wggEiMA0GCSqGSIb3
        DQEBAQUAA4IBDwAwggEKAoIBAQCnGi9Uh+wtCTOO05ARsJxT99XlLhx9+nP1Nte7
        08tpwiD3qkBdUwaL80lnLkYtLBKVglaAsIaszzBIyh4hYkogsP7H2pkBp2cjFRKh
        O7UoEhooXOtbDhJVlVVimXuZ3mofW7pqU0i9UAOCi7HZVrZx6bBAuzpSOv/wRTxd
        ZfDq1TUz1dotBpO4CjMM/AUTdNHx1uE9/W/taUGFXiN5A9RJhoYxOnrMNgX7wGdX
        ZeXQ/8dA7UjyxkA4nNOikfH/yZA0tor45mIInAw8gYHBMtQhuaDjOiagiH4Iirzu
        VaiWj9pT3WzPq6xMqNjgBBPyIXH7uiPpMl3Q8BcFrPtlBrLlAgMBAAGgADANBgkq
        hkiG9w0BAQowAAOCAQEAFab1kvlMgHw39Lxv2laI1oZTncqlmtbRS2KgWvN7OtJo
        h+PXQYxxvpcnXz8aQ31NKLCcQEWBd+LW0/htVeqNPyL3NDiAkY6oY2+iEtW5tDhe
        FJqzyAWmxpjS4YZCMNK7B/XSgaZi/+9/6wcpHdi4d1y5CtbXx/OKdjWoc86clKlE
        Xtj7kH36iqkuxCpVXi5/JupqFYuvCCi46i5Ct3U3efqEM+vkx8tWtskTSU5zGplG
        LZ8lkyoHBAQtTdTVbcIQt1XV+bpfUoJlEVeU/3WLpxcy+rzOpTD/TTR63vvvCnwB
        ucPtSaQdc+blwDEJj4a9Wfvd+9Twzt6qXfFq1TAQIA==
        -----END CERTIFICATE REQUEST-----
        """;
}
