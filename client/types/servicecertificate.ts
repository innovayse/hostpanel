/**
 * The TLS certificate of a certificate service, as `GET /api/me/services/{id}/certificate` answers it, and the
 * bodies the order and the reissue send. The private key never appears here: only a certificate signing request
 * (CSR) is ever sent, and the backend refuses anything else.
 *
 * @module types/servicecertificate
 */

/** The state of a certificate order. */
export enum CertificateStatus {
  /** Paid for, waiting for the customer to send the CSR and the names. */
  AwaitingConfiguration = 'AwaitingConfiguration',
  /** The order is being sent to the issuer. */
  Submitting = 'Submitting',
  /** Sent, waiting for the issuer to start validation. */
  Pending = 'Pending',
  /** The issuer is checking that the customer controls the names. */
  Validating = 'Validating',
  /** Issued and ready to download. */
  Issued = 'Issued',
  /** The issuer refused the order. */
  Rejected = 'Rejected',
  /** Revoked after issue. */
  Revoked = 'Revoked',
  /** Past its end date. */
  Expired = 'Expired',
  /** Cancelled before issue. */
  Cancelled = 'Cancelled',
  /** A reissue is with the issuer; the issued certificate stays downloadable meanwhile. */
  Reissuing = 'Reissuing'
}

/** How much of the applicant's identity is checked before issue. */
export enum CertificateValidationLevel {
  /** The applicant controls the domain. */
  Domain = 'Domain',
  /** The organisation is checked as well. */
  Organization = 'Organization',
  /** The organisation is checked in depth. */
  Extended = 'Extended'
}

/** Which names one certificate covers. */
export enum CertificateCoverage {
  /** One name. */
  Single = 'Single',
  /** The main name and a list of others. */
  MultiDomain = 'MultiDomain',
  /** A wildcard name. */
  Wildcard = 'Wildcard'
}

/** How the customer proves that they control a name. */
export enum CertificateDcvMethod {
  /** A confirmation link sent to an approver mailbox of the domain. */
  Email = 'Email',
  /** A file served by the web site of the name. */
  Http = 'Http',
  /** A DNS CNAME record. */
  Cname = 'Cname',
  /** A DNS TXT record. */
  DnsTxt = 'DnsTxt'
}

/** The state of one validation step. */
export enum CertificateStepStatus {
  /** Not confirmed yet. */
  Pending = 'Pending',
  /** Confirmed. */
  Passed = 'Passed',
  /** Could not be confirmed. */
  Failed = 'Failed'
}

/** The certificate product the service was ordered from. */
export interface CertificateProduct {
  /** The product id. */
  id: string
  /** The product name. */
  name: string
  /** How much of the applicant is checked. */
  validationLevel: CertificateValidationLevel
  /** Which names the certificate covers. */
  coverage: CertificateCoverage
  /** The most additional names one order may carry. */
  maxSans: number
  /** The terms offered, in months. */
  termsMonths: number[]
  /** The cost of the product. */
  cost: number | null
  /** The currency of {@link cost}. */
  currency: string | null
}

/** One name's validation, with what the customer has to do. */
export interface CertificateValidationStep {
  /** The name being validated. */
  name: string | null
  /** How it is validated. */
  method: CertificateDcvMethod | null
  /** Where the step stands. */
  status: CertificateStepStatus
  /** The mailbox the confirmation goes to (email method). */
  approverEmail: string | null
  /** The address the file must be served at (http method). */
  httpUrl: string | null
  /** What the file must contain (http method). */
  httpContent: string | null
  /** The DNS host name of the record (cname method). */
  cnameHost: string | null
  /** The DNS target of the record (cname method). */
  cnameTarget: string | null
  /** The fully qualified name of the TXT record (dnsTxt method); null for every other method. */
  txtRecordName: string | null
  /** The value the TXT record must hold (dnsTxt method); null for every other method. */
  txtRecordValue: string | null
}

/** The certificate of one service. */
export interface ServiceCertificate {
  /** The service the certificate belongs to. */
  serviceId: number
  /** The state of the order. */
  status: CertificateStatus
  /** The provider's product code. */
  productCode: string
  /** The product; null when it is no longer offered. */
  product: CertificateProduct | null
  /** The term of the certificate, in months. */
  termMonths: number
  /** The main name; empty until the order is placed. */
  commonName: string | null
  /** The additional names. */
  sans: string[]
  /** How the names are validated. */
  dcvMethod: CertificateDcvMethod | null
  /** The approver mailbox of the email method. */
  approverEmail: string | null
  /** The organisation the certificate is issued to. */
  organizationName: string | null
  /** The validation of each name. */
  validationSteps: CertificateValidationStep[]
  /** Whether there is a certificate to download. */
  hasCertificate: boolean
  /** The serial number of the issued certificate. */
  serialNumber: string | null
  /** When the issued certificate starts to be valid (ISO 8601). */
  notBefore: string | null
  /** When the issued certificate ends (ISO 8601). */
  notAfter: string | null
  /** Why the order failed; a code the panel turns into a sentence. */
  failureCode: string | null
  /** When the order was sent (ISO 8601). */
  submittedAt: string | null
  /** When the issuer was last asked (ISO 8601). */
  checkedAt: string | null
}

/** The organisation a certificate of Organization or Extended validation is issued to. */
export interface CertificateOrganization {
  /** The legal name. */
  organizationName: string
  /** Street and number. */
  addressLine: string
  /** City. */
  city: string
  /** State or region; null when none. */
  region: string | null
  /** Postal code; null when none. */
  postalCode: string | null
  /** Two-letter country code, upper case. */
  countryCode: string
  /** Telephone of the organisation. */
  phone: string
  /** Full name of the contact person, the given and the family name joined. */
  contactName: string
  /** Given name of the contact person. */
  givenName: string
  /** Family name of the contact person. */
  familyName: string
  /** Organizational unit to show on the certificate; null when none. */
  organizationDivision: string | null
  /** E-mail of the contact person. */
  contactEmail: string
  /** Telephone of the contact person. */
  contactPhone: string
}

/** The names and the proof of control an order or a reissue carries. */
export interface CertificateRequest {
  /** The CSR in PEM form. */
  csrPem: string
  /** The additional names. */
  sans: string[]
  /** How control of the names is proved. */
  dcvMethod: CertificateDcvMethod
  /** The approver mailbox, for the email method; it covers every name `approverEmails` does not list. */
  approverEmail: string | null
  /** The approver mailbox per additional name, for the email method; null when every name uses `approverEmail`. */
  approverEmails: Record<string, string> | null
}

/** The body of the first order of a certificate. */
export interface CertificateOrder extends CertificateRequest {
  /** The organisation; null for a domain-validated product. */
  organization: CertificateOrganization | null
}

/** The issued certificate as `GET .../certificate/download` answers it. */
export interface CertificateDownload {
  /** The certificate itself in PEM form. */
  certificatePem: string
  /** The issuing chain in PEM form. */
  chainPem: string
  /** The serial number. */
  serialNumber: string
  /** Start of validity (ISO 8601). */
  notBefore: string
  /** End of validity (ISO 8601). */
  notAfter: string
}
