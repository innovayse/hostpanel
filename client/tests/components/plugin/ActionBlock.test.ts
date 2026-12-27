/**
 * Tests for PluginActionBlock: the call with the CSRF-carrying transport, the confirmation, the plugin's sentence,
 * a refusal's sentence, refreshing named blocks, opening the named page, and the follow-up refresh with its host
 * bounds and its end when the block leaves the page.
 *
 * @module tests/components/plugin/ActionBlock.test
 */

import { afterEach, describe, expect, it, vi } from 'vitest'
import { PLUGIN_FOLLOW_UP_INTERVAL_MS, PLUGIN_FOLLOW_UP_MAX_ATTEMPTS } from '~/constants/pluginFollowUp'
import { PLUGIN_REPEAT_MAX_CALLS, PLUGIN_REPEAT_PAUSE_MS } from '~/constants/pluginRepeat'
import type { StubServer } from '~/tests/helpers/stubServer'
import { mountBlocks, problem, ROUTES_URL, startPluginApi, TEST_ROUTES } from '~/tests/helpers/mountPlugin'
import { PluginBlockKind } from '~/types/pluginblockkind'
import { settle } from '~/tests/helpers/settle'

/** The stub API of the running test, closed after it. */
let api: StubServer | undefined

afterEach(async () => {
  vi.useRealTimers()
  await api?.close()
  api = undefined
  // Cleared before the globals are unstubbed, which takes the setup's `navigateTo` stand-in away with them.
  vi.mocked(navigateTo).mockClear()
  vi.unstubAllGlobals()
})

/** The publish button of the worked example. */
const publish = { kind: PluginBlockKind.Action, label: 'Publish', route: TEST_ROUTES.publish } as const

describe('PluginActionBlock', () => {
  it('calls the route and shows the plugin\'s message as text', async () => {
    api = await startPluginApi({ [`POST ${ROUTES_URL}/sites/7/publish`]: { body: { message: '<b>Published</b>' } } })
    const wrapper = mountBlocks([publish])

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    expect(api.requests.at(-1)?.method).toBe('POST')
    expect(wrapper.get('[data-testid="plugin-action-message"]').text()).toBe('<b>Published</b>')
    expect(wrapper.find('[data-testid="plugin-action-message"] b').exists()).toBe(false)
  })

  it('asks first when the view sets a confirmation, and calls nothing on cancel', async () => {
    api = await startPluginApi({ [`POST ${ROUTES_URL}/sites/7/publish`]: { status: 204 } })
    const wrapper = mountBlocks([{ ...publish, confirm: 'Publish now?' }])

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    expect(wrapper.get('[data-testid="ui-confirm-dialog"]').text()).toContain('Publish now?')
    await wrapper.get('[data-testid="ui-confirm-cancel"]').trigger('click')
    await settle()
    expect(api.requests).toHaveLength(0)

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await wrapper.get('[data-testid="ui-confirm-confirm"]').trigger('click')
    await settle()
    expect(api.requests).toHaveLength(1)
  })

  it('sends the members its body source read, in one read with the label, and fixes them at the click', async () => {
    const state = { body: { publishVersion: 14, publishLabel: 'Publish version 14' } }
    api = await startPluginApi({ [`GET ${ROUTES_URL}/sites/7`]: state, [`POST ${ROUTES_URL}/sites/7/publish`]: { body: { message: 'ok' } } })
    const wrapper = mountBlocks([{
      ...publish,
      id: 'publish',
      confirm: 'Sure?',
      labelSource: { route: TEST_ROUTES.site, field: 'publishLabel' },
      bodySource: { route: TEST_ROUTES.site, fields: { expectedVersion: 'publishVersion' } },
    }])
    await settle()
    expect(api.requests.filter(request => request.method === 'GET')).toHaveLength(1)
    expect(wrapper.get('[data-testid="plugin-action-button"]').text()).toBe('Publish version 14')

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await wrapper.get('[data-testid="ui-confirm-confirm"]').trigger('click')
    await settle()

    const call = api.requests.find(request => request.method === 'POST')
    expect(JSON.parse(call?.body ?? '')).toEqual({ expectedVersion: 14 })
  })

  it('stays disabled and sends nothing while a member of its body is missing', async () => {
    api = await startPluginApi({ [`GET ${ROUTES_URL}/sites/7`]: { body: { publishVersion: null } } })
    const wrapper = mountBlocks([{ ...publish, id: 'publish', bodySource: { route: TEST_ROUTES.site, fields: { expectedVersion: 'publishVersion' } } }])
    await settle()

    const button = wrapper.get('[data-testid="plugin-action-button"]')
    expect(button.attributes('disabled')).toBeDefined()
    await button.trigger('click')
    await settle()
    expect(api.requests.filter(request => request.method === 'POST')).toHaveLength(0)
  })

  it('reads its data again after a refusal and shows the refusal\'s sentence', async () => {
    const replies = [{ publishVersion: 14, publishLabel: 'Publish version 14' }, { publishVersion: 15, publishLabel: 'Publish version 15' }]
    api = await startPluginApi({
      [`GET ${ROUTES_URL}/sites/7`]: () => ({ body: replies.shift() }),
      [`POST ${ROUTES_URL}/sites/7/publish`]: problem(409, 'The preview has moved.'),
    })
    const wrapper = mountBlocks([{
      ...publish,
      id: 'publish',
      labelSource: { route: TEST_ROUTES.site, field: 'publishLabel' },
      bodySource: { route: TEST_ROUTES.site, fields: { expectedVersion: 'publishVersion' } },
    }])
    await settle()

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    expect(wrapper.get('[data-testid="plugin-action-message"]').text()).toBe('The preview has moved.')
    expect(wrapper.get('[data-testid="plugin-action-button"]').text()).toBe('Publish version 15')
  })

  it('sends the body a result card wrote', async () => {
    api = await startPluginApi({ [`POST ${ROUTES_URL}/sites/7/publish`]: { body: { message: 'ok' } } })
    const wrapper = mountBlocks([{ ...publish, body: { expectedVersion: 4 } }])

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    expect(JSON.parse(api.requests.at(-1)?.body ?? '')).toEqual({ expectedVersion: 4 })
  })

  it('shows the refusal\'s sentence', async () => {
    api = await startPluginApi({ [`POST ${ROUTES_URL}/sites/7/publish`]: problem(409, 'The site is building.') })
    const wrapper = mountBlocks([publish])

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    expect(wrapper.get('[data-testid="plugin-action-message"]').text()).toBe('The site is building.')
  })

  it('reads the named blocks again after a success', async () => {
    let reads = 0
    api = await startPluginApi({
      [`GET ${ROUTES_URL}/sites/7`]: () => ({ body: { status: `v${++reads}` } }),
      [`POST ${ROUTES_URL}/sites/7/publish`]: { status: 204 },
    })
    const wrapper = mountBlocks([
      { kind: PluginBlockKind.Badge, id: 'status', source: { route: TEST_ROUTES.site, field: 'status' } },
      { ...publish, refresh: ['status'] },
    ])
    await settle()
    expect(wrapper.get('[data-testid="plugin-badge"]').text()).toBe('v1')

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    expect(wrapper.get('[data-testid="plugin-badge"]').text()).toBe('v2')
  })

  it('opens the named page with parameters from the reply, and only a page of the index', async () => {
    api = await startPluginApi({ [`POST ${ROUTES_URL}/sites/7/publish`]: { body: { site: { id: 'a/b' } } } })
    const wrapper = mountBlocks([
      { ...publish, navigate: { page: 'site', params: { siteId: 'site.id' } } },
      { ...publish, label: 'Elsewhere', navigate: { page: 'not-in-index', params: { siteId: 'site.id' } } },
    ])

    const [known, unknown] = wrapper.findAll('[data-testid="plugin-action-button"]')
    await known!.trigger('click')
    await settle()
    expect(navigateTo).toHaveBeenCalledWith('/apps/acme-sites/sites/a%2Fb')

    vi.mocked(navigateTo).mockClear()
    await unknown!.trigger('click')
    await settle()
    expect(navigateTo).not.toHaveBeenCalled()
  })

  describe('repeated call', () => {
    /** A button that finishes work the plugin does in steps. */
    const finish = { ...publish, label: 'Finish', refresh: ['status'], repeatUntil: { field: 'ready', equals: true } }

    /** A badge read again once the work is over. */
    const badge = { kind: PluginBlockKind.Badge, id: 'status', source: { route: TEST_ROUTES.site, field: 'status' } } as const

    /**
     * The requests of one method the stub received.
     *
     * @param method - The method.
     * @returns How many.
     */
    const count = (method: string): number => api!.requests.filter(request => request.method === method).length

    it('calls again until the reply says the work is over, showing each step, and refreshes once at the end', async () => {
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
      let step = 0
      api = await startPluginApi({
        [`GET ${ROUTES_URL}/sites/7`]: { body: { status: 'x' } },
        [`POST ${ROUTES_URL}/sites/7/publish`]: () => {
          step += 1
          return { body: { ready: step === 3, message: step === 3 ? 'Ready.' : `Step ${step} of 3` } }
        },
      })
      const wrapper = mountBlocks([badge, finish])
      await settle()
      const reads = count('GET')

      await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
      await settle()
      expect(count('POST')).toBe(1)
      expect(wrapper.get('[data-testid="plugin-action-message"]').text()).toBe('Step 1 of 3')
      expect(wrapper.get('[data-testid="plugin-action-button"]').attributes('disabled')).toBeDefined()
      expect(count('GET')).toBe(reads)

      for (let i = 0; i < 2; i += 1) {
        vi.advanceTimersByTime(PLUGIN_REPEAT_PAUSE_MS)
        await settle()
      }
      expect(count('POST')).toBe(3)
      expect(wrapper.get('[data-testid="plugin-action-message"]').text()).toBe('Ready.')
      expect(wrapper.get('[data-testid="plugin-action-button"]').attributes('disabled')).toBeUndefined()
      expect(count('GET')).toBe(reads + 1)
    })

    it('stops at a refusal, shows its sentence and reads the blocks the done steps changed', async () => {
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
      let step = 0
      api = await startPluginApi({
        [`GET ${ROUTES_URL}/sites/7`]: { body: { status: 'x' } },
        [`POST ${ROUTES_URL}/sites/7/publish`]: () => (++step === 1 ? { body: { ready: false } } : problem(502, 'The server did not answer.')),
      })
      const wrapper = mountBlocks([badge, finish])
      await settle()
      const reads = count('GET')

      await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
      await settle()
      vi.advanceTimersByTime(PLUGIN_REPEAT_PAUSE_MS)
      await settle()
      vi.advanceTimersByTime(PLUGIN_REPEAT_PAUSE_MS * 5)
      await settle()

      expect(count('POST')).toBe(2)
      expect(wrapper.get('[data-testid="plugin-action-message"]').text()).toBe('The server did not answer.')
      expect(count('GET')).toBe(reads + 1)
    })

    it('gives up after the host\'s number of calls', async () => {
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
      api = await startPluginApi({ [`POST ${ROUTES_URL}/sites/7/publish`]: { body: { ready: false } } })
      const wrapper = mountBlocks([{ ...finish, refresh: [] }])

      await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
      await settle()
      for (let i = 0; i < PLUGIN_REPEAT_MAX_CALLS + 2; i += 1) {
        vi.advanceTimersByTime(PLUGIN_REPEAT_PAUSE_MS)
        await settle()
      }

      expect(count('POST')).toBe(PLUGIN_REPEAT_MAX_CALLS)
      expect(wrapper.get('[data-testid="plugin-action-button"]').attributes('disabled')).toBeUndefined()
    })

    it('makes no further call once the page is left', async () => {
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
      api = await startPluginApi({ [`POST ${ROUTES_URL}/sites/7/publish`]: { body: { ready: false } } })
      const wrapper = mountBlocks([{ ...finish, refresh: [] }])

      await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
      await settle()
      wrapper.unmount()
      vi.advanceTimersByTime(PLUGIN_REPEAT_PAUSE_MS * 3)
      await settle()

      expect(count('POST')).toBe(1)
    })
  })

  describe('follow-up', () => {
    /** The publish button, watching the site until it is live and refreshing the status badge meanwhile. */
    const watching = {
      ...publish,
      followUp: { refresh: ['status'], until: { route: TEST_ROUTES.site, field: 'status', equals: ['live', 'failed'] } },
    }

    /** The status badge the follow-up refreshes. */
    const badge = { kind: PluginBlockKind.Badge, id: 'status', source: { route: TEST_ROUTES.site, field: 'status' } } as const

    /**
     * The reads of the site route the stub received.
     *
     * @returns How many.
     */
    const siteReads = (): number => api!.requests.filter(request => request.method === 'GET').length

    it('shows the final value without a reload, then stops reading', async () => {
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
      let reads = 0
      api = await startPluginApi({
        [`GET ${ROUTES_URL}/sites/7`]: () => ({ body: { status: ++reads < 4 ? 'publishing' : 'live' } }),
        [`POST ${ROUTES_URL}/sites/7/publish`]: { status: 202 },
      })
      const wrapper = mountBlocks([badge, watching])
      await settle()
      await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
      await settle()
      expect(wrapper.get('[data-testid="plugin-badge"]').text()).toBe('publishing')

      for (let i = 0; i < 3; i += 1) {
        vi.advanceTimersByTime(PLUGIN_FOLLOW_UP_INTERVAL_MS)
        await settle()
      }
      expect(wrapper.get('[data-testid="plugin-badge"]').text()).toBe('live')

      const done = siteReads()
      vi.advanceTimersByTime(PLUGIN_FOLLOW_UP_INTERVAL_MS * 5)
      await settle()
      expect(siteReads()).toBe(done)
    })

    it('stops after the host\'s attempts when the value never becomes final', async () => {
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
      api = await startPluginApi({
        [`GET ${ROUTES_URL}/sites/7`]: { body: { status: 'publishing' } },
        [`POST ${ROUTES_URL}/sites/7/publish`]: { status: 202 },
      })
      const wrapper = mountBlocks([watching])
      await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
      await settle()

      for (let i = 0; i < PLUGIN_FOLLOW_UP_MAX_ATTEMPTS + 3; i += 1) {
        vi.advanceTimersByTime(PLUGIN_FOLLOW_UP_INTERVAL_MS)
        await settle()
      }

      expect(siteReads()).toBe(PLUGIN_FOLLOW_UP_MAX_ATTEMPTS)
    })

    it('reads nothing more once the page is left, and nothing at all after a refusal', async () => {
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
      let refuse = false
      api = await startPluginApi({
        [`GET ${ROUTES_URL}/sites/7`]: { body: { status: 'publishing' } },
        [`POST ${ROUTES_URL}/sites/7/publish`]: () => (refuse ? problem(409, 'Busy.') : { status: 202 }),
      })
      const left = mountBlocks([watching])
      await left.get('[data-testid="plugin-action-button"]').trigger('click')
      await settle()
      vi.advanceTimersByTime(PLUGIN_FOLLOW_UP_INTERVAL_MS)
      await settle()
      expect(siteReads()).toBe(1)

      left.unmount()
      vi.advanceTimersByTime(PLUGIN_FOLLOW_UP_INTERVAL_MS * 5)
      await settle()
      expect(siteReads()).toBe(1)

      refuse = true
      const refused = mountBlocks([watching])
      await refused.get('[data-testid="plugin-action-button"]').trigger('click')
      await settle()
      vi.advanceTimersByTime(PLUGIN_FOLLOW_UP_INTERVAL_MS * 3)
      await settle()
      expect(siteReads()).toBe(1)
    })
  })

  it('takes its label from a route once read, keeping the written one when the value is empty', async () => {
    api = await startPluginApi({ [`GET ${ROUTES_URL}/sites/7`]: { body: { label: 'Publish version 3', blank: '' } } })
    const wrapper = mountBlocks([
      { kind: PluginBlockKind.Action, label: 'Publish', route: TEST_ROUTES.publish, labelSource: { route: TEST_ROUTES.site, field: 'label' } },
      { kind: PluginBlockKind.Action, label: 'Publish', route: TEST_ROUTES.publish, labelSource: { route: TEST_ROUTES.site, field: 'blank' } },
    ])
    await settle()

    expect(wrapper.findAll('[data-testid="plugin-action-button"]').map(button => button.text())).toEqual(['Publish version 3', 'Publish'])
  })
})

describe('PluginActionBlock open URL', () => {
  /** The tab a stubbed `window.open` hands out. */
  const stubTab = (): { opener: unknown; location: { href: string }; close: ReturnType<typeof vi.fn> } => {
    const tab = { opener: 'page', location: { href: '' }, close: vi.fn() }
    vi.stubGlobal('open', vi.fn(() => tab))
    return tab
  }
  /** The publish button, opening the address its reply names. */
  const open = { ...publish, openUrlFrom: 'url' } as const
  /** The route of the button. */
  const route = `POST ${ROUTES_URL}/sites/7/publish`

  it('opens a blank tab in the click and sends it to the address of the reply', async () => {
    const tab = stubTab()
    api = await startPluginApi({ [route]: { body: { url: 'https://blog.sites.example.test/enter?t=1' } } })
    const wrapper = mountBlocks([open])

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    expect(window.open).toHaveBeenCalledWith('', '_blank')
    expect(tab.opener).toBeNull()
    expect(tab.location.href).toBe('https://blog.sites.example.test/enter?t=1')
    expect(tab.close).not.toHaveBeenCalled()
  })

  it('closes the tab and shows an error for an address outside the allowed origins', async () => {
    const tab = stubTab()
    api = await startPluginApi({ [route]: { body: { url: 'https://evil.test/' } } })
    const wrapper = mountBlocks([open])

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    expect(tab.location.href).toBe('')
    expect(tab.close).toHaveBeenCalled()
    expect(wrapper.get('[data-testid="plugin-action-message"]').text()).toBe('plugins.openUrlRefused')
  })

  it('closes the tab when the call fails', async () => {
    const tab = stubTab()
    api = await startPluginApi({ [route]: problem(409, 'Nothing to open.') })
    const wrapper = mountBlocks([open])

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    expect(tab.close).toHaveBeenCalled()
    expect(tab.location.href).toBe('')
  })

  it('makes no call when the browser blocks the tab', async () => {
    vi.stubGlobal('open', vi.fn(() => null))
    api = await startPluginApi({ [route]: { body: { url: 'https://blog.sites.example.test/' } } })
    const wrapper = mountBlocks([open])

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    expect(api.requests).toHaveLength(0)
    expect(wrapper.get('[data-testid="plugin-action-message"]').text()).toBe('plugins.openUrlBlocked')
  })

  it('opens no tab for an action without openUrlFrom', async () => {
    vi.stubGlobal('open', vi.fn())
    api = await startPluginApi({ [route]: { status: 204 } })
    const wrapper = mountBlocks([publish])

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    expect(window.open).not.toHaveBeenCalled()
  })
})
