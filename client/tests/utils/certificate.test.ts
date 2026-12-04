/**
 * Tests for `utils/certificate.ts`: reading typed names, the proofs of control a set of names allows, the browser-side
 * refusal of a pasted private key, and the joined PEM file.
 *
 * @module tests/utils/certificate.test
 */

import { describe, expect, it } from 'vitest'
import { CertificateCoverage, CertificateDcvMethod, CertificateValidationLevel } from '~/types/servicecertificate'
import {
  allowedDcvMethods,
  CERTIFICATE_FAILURE_CODES,
  certificateFailureKey,
  csrRefusal,
  CsrRefusal,
  fullChainPem,
  hasWildcard,
  isKnownCertificateFailure,
  needsOrganization,
  parseNames
} from '~/utils/certificate'

/** A request in the shape the form accepts. */
const CSR = '-----BEGIN CERTIFICATE REQUEST-----\nMIIB\n-----END CERTIFICATE REQUEST-----'

describe('parseNames', () => {
  it('reads one name per line, trims, drops blanks and keeps a name once', () => {
    expect(parseNames(' www.example.com\n\nshop.example.com \nwww.example.com\n')).toEqual(['www.example.com', 'shop.example.com'])
  })

  it('also splits on commas', () => {
    expect(parseNames('a.example.com, b.example.com')).toEqual(['a.example.com', 'b.example.com'])
  })
})

describe('hasWildcard and allowedDcvMethods', () => {
  it('finds a wildcard name', () => {
    expect(hasWildcard(['a.example.com', '*.example.com'])).toBe(true)
    expect(hasWildcard(['a.example.com'])).toBe(false)
  })

  it('offers every proof for plain names', () => {
    expect(allowedDcvMethods(CertificateCoverage.MultiDomain, ['a.example.com'])).toEqual([
      CertificateDcvMethod.Email, CertificateDcvMethod.Http, CertificateDcvMethod.Cname, CertificateDcvMethod.DnsTxt
    ])
  })

  it('withholds the file proof when a name is a wildcard', () => {
    expect(allowedDcvMethods(CertificateCoverage.MultiDomain, ['*.example.com'])).not.toContain(CertificateDcvMethod.Http)
  })

  it('withholds the file proof for a wildcard product', () => {
    expect(allowedDcvMethods(CertificateCoverage.Wildcard, [])).toEqual([CertificateDcvMethod.Email, CertificateDcvMethod.Cname, CertificateDcvMethod.DnsTxt])
  })
})

describe('needsOrganization', () => {
  it('is true for Organization and Extended validation only', () => {
    expect(needsOrganization(CertificateValidationLevel.Organization)).toBe(true)
    expect(needsOrganization(CertificateValidationLevel.Extended)).toBe(true)
    expect(needsOrganization(CertificateValidationLevel.Domain)).toBe(false)
    expect(needsOrganization(null)).toBe(false)
  })
})

describe('csrRefusal', () => {
  it('lets a CSR through', () => {
    expect(csrRefusal(CSR)).toBeNull()
  })

  it('refuses an empty paste', () => {
    expect(csrRefusal('  \n')).toBe(CsrRefusal.Empty)
  })

  it.each([
    '-----BEGIN PRIVATE KEY-----\nabc\n-----END PRIVATE KEY-----',
    '-----BEGIN RSA PRIVATE KEY-----\nabc\n-----END RSA PRIVATE KEY-----',
    `${CSR}\n-----BEGIN ENCRYPTED PRIVATE KEY-----\nabc`
  ])('refuses text that holds a private key', (text) => {
    expect(csrRefusal(text)).toBe(CsrRefusal.PrivateKey)
  })

  it('refuses text that is not a CSR', () => {
    expect(csrRefusal('hello')).toBe(CsrRefusal.NotCsr)
  })
})

describe('fullChainPem', () => {
  it('puts the certificate before the chain', () => {
    expect(fullChainPem('LEAF\n', '\nCHAIN')).toBe('LEAF\nCHAIN\n')
  })

  it('is the certificate alone when there is no chain', () => {
    expect(fullChainPem('LEAF', '')).toBe('LEAF\n')
  })
})

describe('certificateFailureKey', () => {
  it('gives every known refusal its own sentence', () => {
    for (const code of CERTIFICATE_FAILURE_CODES) {
      expect(isKnownCertificateFailure(code)).toBe(true)
      expect(certificateFailureKey(code)).toBe(`client.services.certificate.failureCodes.${code}`)
    }
  })

  it('falls back to the general sentence for any other code', () => {
    expect(isKnownCertificateFailure('SOMETHING_ELSE')).toBe(false)
    expect(certificateFailureKey('SOMETHING_ELSE')).toBe('client.services.certificate.failure')
  })
})
