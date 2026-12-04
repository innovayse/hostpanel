/**
 * Tests for UiValueChips: one chip per value, removal reported by key, nothing without values.
 */
import { describe, expect, it } from 'vitest'
import UiValueChips from '@/components/ui/UiValueChips.vue'
import { mountScreen } from '../../helpers/mount'

/** One acceptable and one refused value. */
const chips = [
  { key: 3, label: 'three', removeLabel: 'Remove three', testid: 'chip-3', removeTestid: 'chip-remove-3' },
  { key: 9, label: 'nine', removeLabel: 'Remove nine', testid: 'chip-9', removeTestid: 'chip-remove-9', invalid: true }
]

describe('UiValueChips', () => {
  it('shows each value, marking a refused one', async () => {
    const { wrapper } = await mountScreen(UiValueChips, { chips })

    expect(wrapper.get('[data-testid="chip-3"]').text()).toBe('three')
    expect(wrapper.get('[data-testid="chip-9"]').classes()).toContain('border-status-red')
  })

  it('reports the key of the removed value', async () => {
    const { wrapper } = await mountScreen(UiValueChips, { chips })

    await wrapper.get('[data-testid="chip-remove-9"]').trigger('click')

    expect(wrapper.emitted('remove')).toEqual([[9]])
  })

  it('draws nothing without values', async () => {
    const { wrapper } = await mountScreen(UiValueChips, { chips: [] })

    expect(wrapper.find('ul').exists()).toBe(false)
  })
})
