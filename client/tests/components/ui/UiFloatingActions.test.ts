/**
 * Unit tests for FloatingActions: the fan opens and closes, each action appears only when the
 * operator configured it, as the operator wrote it, and Escape or an outside click closes the fan.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { nextTick } from 'vue'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import { loadPortalSettings, usePortalSettingsServer } from '~/tests/helpers/portalSettings'
import FloatingActions from '~/components/ui/UiFloatingActions.vue'
import { PortalSettingKey } from '~/constants/portalSettingKey'
import { LIVE_CHAT_API_GLOBAL, openLiveChat } from '~/utils/liveChat'
import { LiveChatPanelState } from '~/types/livechatpanelstate'
import { ChatProvider } from '~/types/chatprovider'

/**
 * The channel list the operator would save.
 *
 * @param entries - The entries as stored.
 * @returns The setting value, a JSON list.
 */
const channelList = (...entries: Array<Record<string, string>>): string => JSON.stringify(entries)

/** What the stub answers, by route; the hooks start the stub before each test and close it after. */
const { replies } = usePortalSettingsServer({ openLiveChat })

/**
 * Mounts the component attached to the page so document listeners see its elements.
 *
 * @returns The wrapper.
 */
const mountAttached = () => mountWithKit(FloatingActions, { attachToBody: true })

describe('FloatingActions', () => {
  afterEach(() => {
    vi.restoreAllMocks()
    // The widget API is set on the real window by the tests; drop it so the next test starts without one.
    Reflect.deleteProperty(window, LIVE_CHAT_API_GLOBAL)
  })

  it('starts closed with only the toggle button', async () => {
    await loadPortalSettings(replies, { [PortalSettingKey.ContactChannels]: channelList({ label: 'Chat', icon: 'chat', url: 'https://chat.example.test/acme' }) })

    const wrapper = mountAttached()

    expect(wrapper.find('[data-testid="floating-toggle"]').attributes('aria-expanded')).toBe('false')
    expect(wrapper.find('[data-testid="floating-channel-0"]').exists()).toBe(false)
    wrapper.unmount()
  })

  it('opens the stack with the configured channels, in the operator order, as the operator wrote them', async () => {
    await loadPortalSettings(replies, {
      [PortalSettingKey.ContactChannels]: channelList(
        { label: 'Chat with us', icon: 'chat', url: 'https://chat.example.test/acme?text=Hello', hint: 'We reply within an hour' },
        { label: 'Call', icon: 'phone', url: 'tel:+15550100200' },
        { label: 'Write', icon: 'mail', url: 'mailto:hi@example.test' }
      )
    })
    const wrapper = mountAttached()

    await wrapper.find('[data-testid="floating-toggle"]').trigger('click')

    expect(wrapper.find('[data-testid="floating-toggle"]').attributes('aria-expanded')).toBe('true')
    const first = wrapper.find('[data-testid="floating-channel-0"]')
    expect(first.attributes('href')).toBe('https://chat.example.test/acme?text=Hello')
    expect(first.attributes('target')).toBe('_blank')
    expect(first.attributes('rel')).toBe('noopener noreferrer')
    expect(first.attributes('title')).toBe('We reply within an hour')
    expect(first.text()).toContain('Chat with us')
    expect(first.text()).toContain('We reply within an hour')
    const call = wrapper.find('[data-testid="floating-channel-1"]')
    expect(call.attributes('href')).toBe('tel:+15550100200')
    expect(call.attributes('target')).toBeUndefined()
    expect(wrapper.find('[data-testid="floating-channel-2"]').attributes('href')).toBe('mailto:hi@example.test')
    expect(wrapper.find('[data-testid="floating-live-chat"]').exists()).toBe(false)
    wrapper.unmount()
  })

  it('never links an address that is not https, mailto or tel', async () => {
    await loadPortalSettings(replies, {
      [PortalSettingKey.ContactChannels]: channelList(
        { label: 'Script', icon: 'chat', url: 'javascript:alert(1)' },
        { label: 'Plain', icon: 'chat', url: 'http://chat.example.test' },
        { label: 'Fine', icon: 'chat', url: 'https://chat.example.test' }
      )
    })
    const wrapper = mountAttached()

    await wrapper.find('[data-testid="floating-toggle"]').trigger('click')

    expect(wrapper.findAll('[data-testid^="floating-channel-"]').map(link => link.attributes('href'))).toEqual(['https://chat.example.test'])
    wrapper.unmount()
  })

  it.each([[ChatProvider.LegacyChat], [ChatProvider.Innochat], ['InnoChat']])('offers live chat for the %s provider', async (provider) => {
    await loadPortalSettings(replies, { [PortalSettingKey.ChatProvider]: provider })
    const wrapper = mountAttached()

    await wrapper.find('[data-testid="floating-toggle"]').trigger('click')

    expect(wrapper.find('[data-testid="floating-live-chat"]').exists()).toBe(true)
    wrapper.unmount()
  })

  it('does not offer live chat for an unknown provider', async () => {
    await loadPortalSettings(replies, { [PortalSettingKey.ChatProvider]: 'other' })
    const wrapper = mountAttached()

    await wrapper.find('[data-testid="floating-toggle"]').trigger('click')

    expect(wrapper.find('[data-testid="floating-live-chat"]').exists()).toBe(false)
    wrapper.unmount()
  })

  it('opens the widget and closes the fan after choosing live chat', async () => {
    const toggle = vi.fn()
    Reflect.set(window, LIVE_CHAT_API_GLOBAL, { toggle })
    await loadPortalSettings(replies, { [PortalSettingKey.ChatProvider]: ChatProvider.Innochat })
    const wrapper = mountAttached()
    await wrapper.find('[data-testid="floating-toggle"]').trigger('click')

    await wrapper.find('[data-testid="floating-live-chat"]').trigger('click')

    expect(toggle).toHaveBeenCalledWith(LiveChatPanelState.Open)
    expect(wrapper.find('[data-testid="floating-toggle"]').attributes('aria-expanded')).toBe('false')
    wrapper.unmount()
  })

  it('closes the fan after choosing live chat even when the widget is not running yet', async () => {
    // The component logs that the widget is not running; the log is silenced here, not what this test is about.
    vi.spyOn(console, 'warn').mockImplementation(() => {})
    await loadPortalSettings(replies, { [PortalSettingKey.ChatProvider]: ChatProvider.Innochat })
    const wrapper = mountAttached()
    await wrapper.find('[data-testid="floating-toggle"]').trigger('click')

    await wrapper.find('[data-testid="floating-live-chat"]').trigger('click')

    expect(wrapper.find('[data-testid="floating-toggle"]').attributes('aria-expanded')).toBe('false')
    wrapper.unmount()
  })

  it('closes on Escape', async () => {
    await loadPortalSettings(replies, { [PortalSettingKey.ContactChannels]: channelList({ label: 'Chat', icon: 'chat', url: 'https://chat.example.test/acme' }) })
    const wrapper = mountAttached()
    await wrapper.find('[data-testid="floating-toggle"]').trigger('click')

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))
    await nextTick()

    expect(wrapper.find('[data-testid="floating-toggle"]').attributes('aria-expanded')).toBe('false')
    wrapper.unmount()
  })

  it('sits above the cookie banner through the shared height variable', async () => {
    await loadPortalSettings(replies)

    const wrapper = mountAttached()

    expect(wrapper.find('[data-testid="floating-actions"]').classes())
      .toContain('bottom-[calc(1.5rem+var(--cookie-banner-height,0px))]')
    wrapper.unmount()
  })

  it('paints the toggle with brand tokens', async () => {
    await loadPortalSettings(replies)

    const wrapper = mountAttached()
    const toggle = wrapper.find('[data-testid="floating-toggle"]').classes()

    expect(toggle).toEqual(expect.arrayContaining(['bg-primary-600', 'text-on-primary']))
    expect(toggle).not.toContain('from-channel-chat')
    wrapper.unmount()
  })

  it('closes on a click outside', async () => {
    await loadPortalSettings(replies, { [PortalSettingKey.ContactChannels]: channelList({ label: 'Chat', icon: 'chat', url: 'https://chat.example.test/acme' }) })
    const wrapper = mountAttached()
    await wrapper.find('[data-testid="floating-toggle"]').trigger('click')

    document.body.click()
    await nextTick()

    expect(wrapper.find('[data-testid="floating-toggle"]').attributes('aria-expanded')).toBe('false')
    wrapper.unmount()
  })
})
