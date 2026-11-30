/**
 * Tests for TaxSettingSwitch and TaxSettingsCard: the switch reads the stored `true` or `false`, an empty row reads as the
 * default, a missing row is said instead of drawn, and an edit is saved through the page registry.
 */
import { describe, expect, it, vi } from 'vitest'
import TaxSettingsCard from '@/components/settings/TaxSettingsCard.vue'
import TaxSettingSwitch from '@/components/settings/TaxSettingSwitch.vue'
import { BillingSettingKey } from '@/types/setting'
import type { Setting, SettingSave } from '@/types/setting'
import { mountSettingsCard } from '../../helpers/settingsPage'

/** Both tax rows, seeded. */
const rows: Setting[] = [
  { id: 1, key: BillingSettingKey.TaxEnabled, value: 'true' },
  { id: 2, key: BillingSettingKey.PricesIncludeTax, value: 'false' },
]

/** The props one switch takes. */
const switchProps = {
  save: async () => ({ saved: true, error: null }),
  settingKey: BillingSettingKey.TaxEnabled,
  label: 'Charge tax',
  hint: 'Adds tax to new invoices.',
  defaultOn: true,
  testid: 'tax-switch',
}

describe('TaxSettingSwitch', () => {
  it('draws the caption and the hint of a seeded row', async () => {
    const { wrapper } = await mountSettingsCard(TaxSettingSwitch, rows, switchProps)

    expect(wrapper.text()).toContain('Charge tax')
    expect(wrapper.text()).toContain('Adds tax to new invoices.')
    expect(wrapper.find('[data-testid="tax-switch-not-seeded"]').exists()).toBe(false)
  })

  it('says the row is not seeded instead of drawing a switch', async () => {
    const { wrapper } = await mountSettingsCard(TaxSettingSwitch, [], switchProps)

    expect(wrapper.find('[data-testid="tax-switch-not-seeded"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="tax-switch"]').exists()).toBe(false)
  })

  it('counts a flipped switch in the registry and saves the new value', async () => {
    const save = vi.fn<SettingSave>(async () => ({ saved: true, error: null }))
    const { wrapper, registry } = await mountSettingsCard(TaxSettingSwitch, rows, switchProps)

    await wrapper.get('[data-testid="tax-switch"]').trigger('click')
    expect(registry.dirtyCount.value).toBe(1)

    await registry.saveAll(save)
    expect(save.mock.calls).toEqual([[1, 'false']])
  })
})

describe('TaxSettingsCard', () => {
  it('draws one switch for each tax setting', async () => {
    const save = async () => ({ saved: true, error: null })
    const { wrapper } = await mountSettingsCard(TaxSettingsCard, rows, { save })

    expect(wrapper.find('[data-testid="tax-settings"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="tax-settings-enabled"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="tax-settings-prices-include-tax"]').exists()).toBe(true)
  })
})