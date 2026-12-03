/**
 * Client-side helpers of the certificate panel: reading the names a customer typed, deciding which proofs of
 * control a set of names allows, and refusing a paste that must never leave the browser. The backend re-validates
 * everything; these checks give instant feedback and are never the gate.
 *
 * @module utils/certificate
 */

import { CertificateCoverage, CertificateDcvMethod, CertificateValidationLevel } from '~/types/servicecertificate'
import { looksLikePrivateKey } from '~/utils/sshKey'

/** The files an issued certificate is saved as. */
export enum CertificateFile {
  /** The certificate alone. */
  Leaf = 'leaf',
  /** The issuing chain alone. */
  Chain = 'chain',
  /** The certificate followed by the chain. */
  Full = 'full'
}

/** The file name each saved file carries. */
export const CERTIFICATE_FILE_NAMES: Record<CertificateFile, string> = {
  [CertificateFile.Leaf]: 'certificate.crt',
  [CertificateFile.Chain]: 'ca-bundle.crt',
  [CertificateFile.Full]: 'fullchain.pem'
}

/** Why a CSR paste is refused in the browser; each reason has its own sentence under the panel's locale keys. */
export enum CsrRefusal {
  /** Nothing was pasted. */
  Empty = 'empty',
  /** The paste holds a private key. */
  PrivateKey = 'privateKey',
  /** The paste is not a CSR. */
  NotCsr = 'notCsr'
}

/** Armour line every PEM certificate signing request starts with (the old form carries `NEW`). */
const CSR_ARMOUR = /-----BEGIN (?:NEW )?CERTIFICATE REQUEST-----/

/**
 * Reads the additional names typed one per line; commas and spaces also separate, and a name is kept once.
 *
 * @param text - What was typed.
 * @returns The names, trimmed and in the order typed.
 */
export const parseNames = (text: string): string[] => {
  const names = text.split(/[\s,;]+/).map(name => name.trim()).filter(name => name !== '')
  return [...new Set(names)]
}

/**
 * Whether any name is a wildcard.
 *
 * @param names - The names.
 * @returns True when one starts with `*.`.
 */
export const hasWildcard = (names: string[]): boolean => names.some(name => name.startsWith('*.'))

/**
 * The proofs of control a certificate allows: a wildcard name cannot be proved with a file on a web site.
 *
 * @param coverage - What the product covers; null when unknown.
 * @param names - Every name the order carries, the additional ones and, when known, the main one.
 * @returns The methods that may be chosen.
 */
export const allowedDcvMethods = (coverage: CertificateCoverage | null | undefined, names: string[]): CertificateDcvMethod[] => {
  const all = Object.values(CertificateDcvMethod)
  return coverage === CertificateCoverage.Wildcard || hasWildcard(names)
    ? all.filter(method => method !== CertificateDcvMethod.Http)
    : all
}

/**
 * Whether a product asks for the organisation behind the certificate.
 *
 * @param level - The validation level of the product; null when unknown.
 * @returns True for Organization and Extended validation.
 */
export const needsOrganization = (level: CertificateValidationLevel | null | undefined): boolean =>
  level === CertificateValidationLevel.Organization || level === CertificateValidationLevel.Extended

/**
 * Checks a pasted CSR before it is sent. A private key, in any format, is refused first: it must not leave the browser.
 *
 * @param text - The pasted text.
 * @returns Why it is refused, or null when it may be sent.
 */
export const csrRefusal = (text: string): CsrRefusal | null => {
  if (text.trim() === '') {
    return CsrRefusal.Empty
  }
  if (looksLikePrivateKey(text)) {
    return CsrRefusal.PrivateKey
  }
  return CSR_ARMOUR.test(text) ? null : CsrRefusal.NotCsr
}

/**
 * Joins the certificate and its chain into one PEM file.
 *
 * @param certificatePem - The certificate.
 * @param chainPem - The issuing chain.
 * @returns The certificate followed by the chain, each ending in a line break.
 */
export const fullChainPem = (certificatePem: string, chainPem: string): string =>
  [certificatePem, chainPem].map(pem => pem.trim()).filter(pem => pem !== '').join('\n') + '\n'

/**
 * The refusal codes an issuer's answer can leave on a certificate order, each with its own sentence under
 * `client.services.certificate.failureCodes`. They are the refusals about the request, which only the customer can fix.
 */
export const CERTIFICATE_FAILURE_CODES = [
  'PANEL_CSR_INVALID',
  'PANEL_DCV_METHOD_NOT_ALLOWED',
  'PANEL_PRODUCT_UNKNOWN',
  'PANEL_PACKAGE_UNKNOWN',
  'PANEL_VALIDATION_FAILED',
  'PANEL_DOMAIN_INVALID',
  'PANEL_OPERATION_NOT_SUPPORTED',
  'PANEL_REFUSED'
] as const

/** One of the {@link CERTIFICATE_FAILURE_CODES}. */
export type CertificateFailureCode = (typeof CERTIFICATE_FAILURE_CODES)[number]

/**
 * Tells whether a failure code has its own sentence.
 *
 * @param code - The failure code the order carries.
 * @returns True for one of the {@link CERTIFICATE_FAILURE_CODES}.
 */
export const isKnownCertificateFailure = (code: string): code is CertificateFailureCode =>
  (CERTIFICATE_FAILURE_CODES as readonly string[]).includes(code)

/**
 * The locale key of the sentence that explains a failed order. A known code has its own sentence; any other code is
 * shown in the general sentence, which names it as a reference for support.
 *
 * @param code - The failure code the order carries.
 * @returns The locale key under `client.services.certificate`.
 */
export const certificateFailureKey = (code: string): string =>
  isKnownCertificateFailure(code)
    ? `client.services.certificate.failureCodes.${code}`
    : 'client.services.certificate.failure'
