/**
 * Tests for TrialStatus: the values are the backend's names, which the API reads and writes as they are.
 */
import { describe, expect, it } from 'vitest'
import { TrialStatus } from '@/types/trialstatus'

describe('TrialStatus', () => {
  it('names the four states as the backend does', () => {
    expect(Object.values(TrialStatus)).toEqual(['Active', 'AwaitingPayment', 'ConvertedToPaid', 'Terminated'])
  })
})
