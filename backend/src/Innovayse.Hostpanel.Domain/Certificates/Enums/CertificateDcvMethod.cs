namespace Innovayse.Hostpanel.Domain.Certificates.Enums;

/// <summary>How control of a name is proven to the certificate authority. Stored by name.</summary>
public enum CertificateDcvMethod
{
    /// <summary>An approval e-mail to an approver address of the domain.</summary>
    Email = 0,

    /// <summary>A file served over HTTP.</summary>
    Http = 1,

    /// <summary>A CNAME record in DNS.</summary>
    Cname = 2,

    /// <summary>A TXT record in the domain's DNS.</summary>
    DnsTxt = 3,
}
