/**
 * Tests for SharedZonesCard: the stored zones in the textarea, an edit saved through the page save bar in lower case with
 * newline separators, the refusal of a line that is not a DNS name, and the unseeded warning.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import SharedZonesCard from '@/components/settings/SharedZonesCard.vue'
import type { Setting, SettingSave } from '@/types/setting'
import { mountSettingsCard } from '../../helpers/settingsPage'

/** The save callback the card is given; it answers that the value was stored. */
const save = vi.fn<SettingSave>(async () => ({ saved: true, error: null }))

beforeEach(() => {
  save.mockClear()
})

/** The row the card edits, as the API seeds it. */
const rows: Setting[] = [{ id: 1, key: 'hosting.shared_zones', value: 'sites.example.net' }]

describe('SharedZonesCard', () => {
  it('shows the stored zones', async () => {
    const { wrapper } = await mountSettingsCard(SharedZonesCard, rows)

    expect((wrapper.get('[data-testid="shared-zones-input"]').element as HTMLTextAreaElement).value).toBe('sites.example.net')
    expect(wrapper.find('[data-testid="shared-zones-input-invalid"]').exists()).toBe(false)
  })

  it('saves the zones in lower case, one per line', async () => {
    const { wrapper, registry } = await mountSettingsCard(SharedZonesCard, rows)

    await wrapper.get('[data-testid="shared-zones-input"]').setValue('Sites.Example.Net\r\nother.example.org')
    await registry.saveAll(save)

    expect(save.mock.calls).toEqual([[1, 'sites.example.net\nother.example.org']])
  })

  it('flags a line that is not a DNS name', async () => {
    const { wrapper } = await mountSettingsCard(SharedZonesCard, rows)

    await wrapper.get('[data-testid="shared-zones-input"]').setValue('sites.example.net\n*.bad.example')

    expect(wrapper.get('[data-testid="shared-zones-input-invalid"]').text()).toContain('*.bad.example')
  })

  it('warns when the API never seeded the row and hides the field', async () => {
    const { wrapper } = await mountSettingsCard(SharedZonesCard, [])

    expect(wrapper.find('[data-testid="setting-not-seeded"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="shared-zones-input"]').exists()).toBe(false)
  })
})
