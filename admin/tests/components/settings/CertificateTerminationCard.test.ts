/**
 * Tests for CertificateTerminationCard: the stored choice is shown, an empty row follows the server default, choosing to
 * revoke carries a warning, each pick is a draft of the page save bar saved as `true`, `false` or empty, and an unseeded row
 * is replaced by a notice.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import CertificateTerminationCard from '@/components/settings/CertificateTerminationCard.vue'
import { CertificateSettingKey } from '@/types/setting'
import type { Setting, SettingSave } from '@/types/setting'
import { pickOption } from '../../helpers/select'
import { mountSettingsCard } from '../../helpers/settingsPage'

/** The save callback the page bar is given; it answers that the value was stored. */
const save = vi.fn<SettingSave>(async () => ({ saved: true, error: null }))

beforeEach(() => {
  save.mockClear()
})

/**
 * Builds the settings list for one stored value.
 *
 * @param value - The stored value of the row, or null for a row the server never seeded.
 * @returns The rows.
 */
const rowsFor = (value: string | null): Setting[] =>
  value === null ? [] : [{ id: 21, key: CertificateSettingKey.RevokeOnTermination, value } as Setting]

describe('CertificateTerminationCard', () => {
  it('reads an empty row as the server default, without a warning', async () => {
    const { wrapper } = await mountSettingsCard(CertificateTerminationCard, rowsFor(''))

    expect(wrapper.get('[data-testid="certificate-revoke-on-termination"]').text()).toContain('Server default')
    expect(wrapper.find('[data-testid="certificate-revoke-warning"]').exists()).toBe(false)
  })

  it('warns while revoking is chosen', async () => {
    const { wrapper } = await mountSettingsCard(CertificateTerminationCard, rowsFor('true'))

    expect(wrapper.get('[data-testid="certificate-revoke-on-termination"]').text()).toContain('Revoke')
    expect(wrapper.get('[data-testid="certificate-revoke-warning"]').text()).toContain('cannot be undone')
  })

  it('saves revoke as the literal true', async () => {
    const { wrapper, registry } = await mountSettingsCard(CertificateTerminationCard, rowsFor(''))

    await pickOption(wrapper, 'certificate-revoke-on-termination', 'Revoke')
    await registry.saveAll(save)

    expect(save.mock.calls).toEqual([[21, 'true']])
  })

  it('saves keep as the literal false', async () => {
    const { wrapper, registry } = await mountSettingsCard(CertificateTerminationCard, rowsFor('true'))

    await pickOption(wrapper, 'certificate-revoke-on-termination', 'Keep')
    await registry.saveAll(save)

    expect(save.mock.calls).toEqual([[21, 'false']])
  })

  it('saves the server default as an empty value', async () => {
    const { wrapper, registry } = await mountSettingsCard(CertificateTerminationCard, rowsFor('false'))

    await pickOption(wrapper, 'certificate-revoke-on-termination', 'Server default')
    await registry.saveAll(save)

    expect(save.mock.calls).toEqual([[21, '']])
  })

  it('shows a notice for a row the server never seeded', async () => {
    const { wrapper } = await mountSettingsCard(CertificateTerminationCard, rowsFor(null))

    expect(wrapper.get('[data-testid="setting-not-seeded"]').text()).toContain(CertificateSettingKey.RevokeOnTermination)
    expect(wrapper.find('[data-testid="certificate-revoke-on-termination"]').exists()).toBe(false)
  })
})
