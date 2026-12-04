/**
 * Tests for ExternalSignInCard: both switches read off by default, show the stored value, are drafts of the page
 * save bar saved as the literal `true` or `false`, and an unseeded row is replaced by a notice.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import ExternalSignInCard from '@/components/settings/ExternalSignInCard.vue'
import { AuthSettingKey } from '@/types/setting'
import type { Setting, SettingSave } from '@/types/setting'
import { mountSettingsCard } from '../../helpers/settingsPage'

/** The save callback the page bar is given; it answers that the value was stored. */
const save = vi.fn<SettingSave>(async () => ({ saved: true, error: null }))

beforeEach(() => {
  save.mockClear()
})

/**
 * Builds the settings list for the two rows.
 *
 * @param registration - Stored value of the registration row, or null for a row the server never seeded.
 * @param emailLink - Stored value of the email link row, or null for a row the server never seeded.
 * @returns The rows.
 */
const rowsFor = (registration: string | null, emailLink: string | null): Setting[] => [
  ...(registration === null ? [] : [{ id: 31, key: AuthSettingKey.ExternalSignInRegistration, value: registration } as Setting]),
  ...(emailLink === null ? [] : [{ id: 32, key: AuthSettingKey.ExternalSignInEmailLink, value: emailLink } as Setting]),
]

describe('ExternalSignInCard', () => {
  it('shows both switches off when the rows say false', async () => {
    const { wrapper } = await mountSettingsCard(ExternalSignInCard, rowsFor('false', 'false'))

    expect(wrapper.get('[data-testid="external-sign-in-registration"]').attributes('aria-checked')).toBe('false')
    expect(wrapper.get('[data-testid="external-sign-in-email-link"]').attributes('aria-checked')).toBe('false')
  })

  it('shows a stored true as on', async () => {
    const { wrapper } = await mountSettingsCard(ExternalSignInCard, rowsFor('true', 'false'))

    expect(wrapper.get('[data-testid="external-sign-in-registration"]').attributes('aria-checked')).toBe('true')
    expect(wrapper.get('[data-testid="external-sign-in-email-link"]').attributes('aria-checked')).toBe('false')
  })

  it('saves a flipped registration switch as the literal true', async () => {
    const { wrapper, registry } = await mountSettingsCard(ExternalSignInCard, rowsFor('false', 'false'))

    await wrapper.get('[data-testid="external-sign-in-registration"]').trigger('click')
    await registry.saveAll(save)

    expect(save.mock.calls).toEqual([[31, 'true']])
  })

  it('saves a flipped email link switch as the literal false', async () => {
    const { wrapper, registry } = await mountSettingsCard(ExternalSignInCard, rowsFor('false', 'true'))

    await wrapper.get('[data-testid="external-sign-in-email-link"]').trigger('click')
    await registry.saveAll(save)

    expect(save.mock.calls).toEqual([[32, 'false']])
  })

  it('does not save before anything changed', async () => {
    const { registry } = await mountSettingsCard(ExternalSignInCard, rowsFor('false', 'false'))

    await registry.saveAll(save)

    expect(save).not.toHaveBeenCalled()
  })

  it('names the key and hides the switch when a row was never seeded', async () => {
    const { wrapper } = await mountSettingsCard(ExternalSignInCard, rowsFor(null, 'false'))

    expect(wrapper.text()).toContain(AuthSettingKey.ExternalSignInRegistration)
    expect(wrapper.find('[data-testid="external-sign-in-registration"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="external-sign-in-email-link"]').exists()).toBe(true)
  })
})
