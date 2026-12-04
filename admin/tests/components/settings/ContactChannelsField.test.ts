/**
 * Tests for ContactChannelsField: the stored JSON is edited as a list of entries, each edit is written back into the draft
 * the page bar saves, entries are added, moved and removed, a broken entry shows its problem, and a row the API never
 * seeded shows the warning instead of the editor.
 */
import { defineComponent, h, toRef } from 'vue'
import { describe, expect, it, vi } from 'vitest'
import ContactChannelsField from '@/components/settings/ContactChannelsField.vue'
import { useSettingDraft } from '@/composables/useSettingDraft'
import type { Setting, SettingSave } from '@/types/setting'
import { mountSettingsCard } from '../../helpers/settingsPage'

/** The key the host edits. */
const KEY = 'portal.contact.channels'

/**
 * A card with the field, the way a real card builds it: the draft from the settings it is handed.
 *
 * @returns The card component.
 */
const hostOf = () =>
  defineComponent({
    props: { settings: { type: Array as () => Setting[], required: true } },
    setup: (props) => {
      const draft = useSettingDraft(toRef(props, 'settings'), KEY)
      return () => h(ContactChannelsField, { draft, settingKey: KEY, envName: 'ENV_CHANNELS', testid: 'channels' })
    },
  })

/**
 * The stored row holding the given entries.
 *
 * @param entries - The entries, as JSON would hold them.
 * @returns The settings list.
 */
const rowOf = (entries: unknown[]): Setting[] => [{ id: 3, key: KEY, value: JSON.stringify(entries) }]

/** Two valid entries. */
const TWO = [
  { label: 'Chat', icon: 'chat', url: 'https://example.com/chat' },
  { label: 'Call', icon: 'phone', url: 'tel:+37400000000', hint: 'Weekdays' },
]

/**
 * Saves through the registry and returns the value that was written.
 *
 * @param registry - The page registry.
 * @returns The saved value, undefined when nothing was saved.
 */
const savedValue = async (registry: { saveAll: (save: SettingSave) => Promise<unknown> }): Promise<string | undefined> => {
  const save = vi.fn<SettingSave>(async () => ({ saved: true, error: null }))
  await registry.saveAll(save)
  return save.mock.calls[0]?.[1] as string | undefined
}

describe('ContactChannelsField', () => {
  it('lists the stored entries, and says so when there are none', async () => {
    const filled = await mountSettingsCard(hostOf(), rowOf(TWO))
    const empty = await mountSettingsCard(hostOf(), [{ id: 3, key: KEY, value: '' }])

    expect((filled.wrapper.get('[data-testid="channels-0-label"]').element as HTMLInputElement).value).toBe('Chat')
    expect((filled.wrapper.get('[data-testid="channels-1-url"]').element as HTMLInputElement).value).toBe('tel:+37400000000')
    expect((filled.wrapper.get('[data-testid="channels-1-hint"]').element as HTMLInputElement).value).toBe('Weekdays')
    expect(empty.wrapper.find('[data-testid="channels-empty"]').exists()).toBe(true)
  })

  it('writes an edit back into the draft the page bar saves', async () => {
    const { wrapper, registry } = await mountSettingsCard(hostOf(), rowOf(TWO))

    await wrapper.get('[data-testid="channels-0-label"]').setValue('Live chat')

    const saved = JSON.parse((await savedValue(registry)) ?? '[]') as Array<{ label: string }>
    expect(saved.map((entry) => entry.label)).toEqual(['Live chat', 'Call'])
  })

  it('adds an empty entry, moves entries and removes one', async () => {
    const { wrapper, registry } = await mountSettingsCard(hostOf(), rowOf(TWO))

    await wrapper.get('[data-testid="channels-add"]').trigger('click')
    expect(wrapper.find('[data-testid="channels-2"]').exists()).toBe(true)

    await wrapper.get('[data-testid="channels-1-up"]').trigger('click')
    expect((wrapper.get('[data-testid="channels-0-label"]').element as HTMLInputElement).value).toBe('Call')

    await wrapper.get('[data-testid="channels-0-remove"]').trigger('click')
    expect((wrapper.get('[data-testid="channels-0-label"]').element as HTMLInputElement).value).toBe('Chat')

    const saved = JSON.parse((await savedValue(registry)) ?? '[]') as Array<{ label: string }>
    expect(saved.map((entry) => entry.label)).toEqual(['Chat', ''])
  })

  it('keeps the first entry from moving up and the last from moving down', async () => {
    const { wrapper } = await mountSettingsCard(hostOf(), rowOf(TWO))

    expect(wrapper.get('[data-testid="channels-0-up"]').attributes('disabled')).toBeDefined()
    expect(wrapper.get('[data-testid="channels-1-down"]').attributes('disabled')).toBeDefined()
  })

  it('shows a problem under a broken entry, and none under an untouched blank one', async () => {
    const { wrapper } = await mountSettingsCard(hostOf(), rowOf([
      { label: 'Chat', icon: 'chat', url: 'http://insecure.example.com' },
      { label: '', icon: 'chat', url: '' },
    ]))

    expect(wrapper.find('[data-testid="channels-0-problem"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="channels-1-problem"]').exists()).toBe(false)
  })

  it('shows the warning for a row the API never seeded', async () => {
    const { wrapper } = await mountSettingsCard(hostOf(), [])

    expect(wrapper.find('[data-testid="channels"]').exists()).toBe(false)
    expect(wrapper.text()).toContain(KEY)
  })
})
