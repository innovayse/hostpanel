/**
 * Types of the TLS certificate product type: the products a certificate authority account sells, and the certificate a service
 * holds. The private key and the certificate request are never part of these types: the API never returns them.
 */

/** How thoroughly the authority checks who asks for a certificate. */
export enum CertificateValidationLevel {
  /** The applicant proves control of the domain. */
  Domain = 'Domain',
  /** The organization behind the domain is checked too. */
  Organization = 'Organization',
  /** The organization is checked to the strictest standard. */
  Extended = 'Extended',
}

/** Which names one certificate covers. */
export enum CertificateCoverage {
  /** One name. */
  Single = 'Single',
  /** Several names. */
  MultiDomain = 'MultiDomain',
  /** One name and all its subdomains. */
  Wildcard = 'Wildcard',
}

/** Where a certificate stands in its life. */
export enum CertificateStatus {
  /** The service is active and waits for the client's request. */
  AwaitingConfiguration = 'AwaitingConfiguration',
  /** The request is being sent to the authority. */
  Submitting = 'Submitting',
  /** The authority has the request and has not started checking it. */
  Pending = 'Pending',
  /** The authority waits for the domain checks to pass. */
  Validating = 'Validating',
  /** The certificate is issued. */
  Issued = 'Issued',
  /** The authority refused the request. */
  Rejected = 'Rejected',
  /** The certificate was revoked. */
  Revoked = 'Revoked',
  /** The certificate ran out. */
  Expired = 'Expired',
  /** The order was cancelled before the certificate was issued. */
  Cancelled = 'Cancelled',
  /** A reissue of the issued certificate is with the authority; the issued certificate stays valid meanwhile. */
  Reissuing = 'Reissuing',
}

/** How the applicant proves control of a domain. */
export enum CertificateDcvMethod {
  /** A message to an approver address. */
  Email = 'Email',
  /** A file served by the domain. */
  Http = 'Http',
  /** A DNS record of the domain. */
  Cname = 'Cname',
  /** A TXT record in the domain's DNS. */
  DnsTxt = 'DnsTxt',
}

/** Where one domain check stands. */
export enum CertificateStepStatus {
  /** Not passed yet. */
  Pending = 'Pending',
  /** Passed. */
  Passed = 'Passed',
  /** Failed. */
  Failed = 'Failed',
}

/** The codes of refusals the certificate screens map to their own sentence. */
export enum CertificateErrorCode {
  /** The service is not a certificate. */
  ServiceNotCertificate = 'SERVICE_NOT_CERTIFICATE',
  /** The server's module is not a certificate plugin. */
  ServerNotCertificate = 'SERVER_NOT_CERTIFICATE',
}

/** A product a certificate authority account sells (`GET /admin/servers/{id}/certificate/products`). */
export interface CertificateProductDto {
  /** The authority's product id. */
  id: string
  /** The product's name. */
  name: string
  /** How thoroughly the applicant is checked. */
  validationLevel: CertificateValidationLevel
  /** Which names one certificate covers. */
  coverage: CertificateCoverage
  /** The most names one certificate takes. */
  maxSans: number
  /** The terms, in months, the product can be ordered for. */
  termsMonths: number[]
  /** What the product costs the reseller, or null when the authority does not say. */
  cost: number | null
  /** The currency of `cost`, or null when it is not given. */
  currency: string | null
}

/** One domain check of a certificate, with what the applicant has to do to pass it. */
export interface CertificateValidationStepDto {
  /** The name being checked. */
  name: string
  /** How the name is checked; null when the authority has not chosen yet. */
  method: CertificateDcvMethod | null
  /** Where the check stands. */
  status: CertificateStepStatus
  /** The address the approval message goes to, for the email method. */
  approverEmail: string | null
  /** The address the file must be served at, for the file method. */
  httpUrl: string | null
  /** What the file must contain, for the file method. */
  httpContent: string | null
  /** The DNS name of the record, for the DNS method. */
  cnameHost: string | null
  /** What the DNS record must point to, for the DNS method. */
  cnameTarget: string | null
  /** The fully qualified name of the TXT record, for the DNS TXT method; null for every other method. */
  txtRecordName: string | null
  /** The value the TXT record must hold, for the DNS TXT method; null for every other method. */
  txtRecordValue: string | null
}

/** The certificate a service holds (`GET /admin/services/{id}/certificate`). */
export interface CertificateDetailsDto {
  /** The service the certificate belongs to. */
  serviceId: number
  /** Where the certificate stands in its life. */
  status: CertificateStatus
  /** The authority's product id the service was ordered with. */
  productCode: string
  /** The product as the authority lists it; null when it no longer does. */
  product: CertificateProductDto | null
  /** The term, in months. */
  termMonths: number
  /** The main name of the certificate; empty before the client sent the request. */
  commonName: string | null
  /** The further names of the certificate. */
  sans: string[]
  /** How the applicant proves control of the names; null before one is chosen. */
  dcvMethod: CertificateDcvMethod | null
  /** The approver address for the email method; null when none. */
  approverEmail: string | null
  /** The organization named on the certificate; null for a domain-validated one. */
  organizationName: string | null
  /** The domain checks. */
  validationSteps: CertificateValidationStepDto[]
  /** Whether the authority holds an issued certificate. */
  hasCertificate: boolean
  /** The serial number of the issued certificate; null before it is issued. */
  serialNumber: string | null
  /** ISO 8601 start of validity; null before the certificate is issued. */
  notBefore: string | null
  /** ISO 8601 end of validity; null before the certificate is issued. */
  notAfter: string | null
  /** Code of the reason the authority refused or failed the order; null when none. */
  failureCode: string | null
  /** ISO 8601 time the request was sent to the authority; null before. */
  submittedAt: string | null
  /** ISO 8601 time the authority was last asked; null before. */
  checkedAt: string | null
  /** The authority's reference of the current order; null before one exists. */
  provisioningRef: string | null
  /** The authority's reference of the order a renewal replaced; null when none. */
  previousProvisioningRef: string | null
  /** Whether the authority's plugin can revoke an issued certificate; revoke is offered only then. */
  canRevoke: boolean
}

/** Body of the revoke request (`POST /admin/services/{id}/certificate/revoke`). */
export interface CertificateRevokePayload {
  /** Must be true: a revocation cannot be undone. */
  confirm: true
}
