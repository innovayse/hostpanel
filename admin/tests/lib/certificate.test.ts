/**
 * Tests for the certificate module: every status has a name and a tone, and a certificate whose reissue is in progress offers
 * reading again and revoke like an issued one, but neither renew nor cancel.
 */
import { describe, expect, it } from 'vitest'
import { CERTIFICATE_STATUS_KEYS, CERTIFICATE_STATUS_TONES, certificateCommands } from '@/lib/certificate'
import { CertificateStatus } from '@/types/certificate'
import { ServiceStatus } from '@/types/service'

describe('certificate', () => {
  it('names and colours every status', () => {
    for (const status of Object.values(CertificateStatus)) {
      expect(CERTIFICATE_STATUS_KEYS[status]).toBeTruthy()
      expect(CERTIFICATE_STATUS_TONES[status]).toBeTruthy()
    }
  })

  it('offers refresh and revoke, not renew or cancel, while a reissue is in progress', () => {
    expect(certificateCommands(CertificateStatus.Reissuing, ServiceStatus.Active, true)).toEqual({
      refresh: true,
      renew: false,
      cancel: false,
      revoke: true
    })
  })

  it('never offers revoke when the plugin cannot revoke', () => {
    expect(certificateCommands(CertificateStatus.Reissuing, ServiceStatus.Active, false).revoke).toBe(false)
  })
})
