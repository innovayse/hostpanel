/**
 * Tests for ExpiringTrial: the row carries what the dashboard card links and prints.
 */
import { describe, expect, it } from 'vitest'
import type { ExpiringTrial } from '@/types/expiringtrial'

describe('ExpiringTrial', () => {
  it('holds a trial without a domain of its own', () => {
    const row: ExpiringTrial = { serviceId: 1, clientId: 2, clientName: 'Ada', productName: 'VPS', domain: null, trialEndsAt: '2026-12-06T00:00:00Z', trialDaysLeft: 0 }

    expect(row.domain).toBeNull()
  })
})
