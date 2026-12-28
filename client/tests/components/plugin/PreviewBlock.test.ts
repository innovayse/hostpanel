/**
 * Tests for PluginPreviewBlock: an address on an exact frame origin is framed; a foreign origin, `javascript:`, http, the
 * panel's own origin and user info show no frame and no link; the switches; a document loaded for another page loads the
 * page in full, once.
 *
 * @module tests/components/plugin/PreviewBlock.test
 */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { reactive } from 'vue'
import { mountBlocks, ROUTES_URL, startPluginApi, TEST_PLUGIN, TEST_ROUTES } from '~/tests/helpers/mountPlugin'
import { settle } from '~/tests/helpers/settle'
import type { StubServer } from '~/tests/helpers/stubServer'
import type { PluginPreviewBlock } from '~/types/pluginblock'
import { PluginBlockKind } from '~/types/pluginblockkind'
import { PluginPreviewSize } from '~/types/pluginpreviewsize'

/** The one origin the page may frame. */
const ORIGIN = 'https://site.example.test'

/** The stub API of the running test. */
let api: StubServer | undefined

/** The block under test. */
const preview: PluginPreviewBlock = {
  kind: PluginBlockKind.Preview,
  id: 'site-preview',
  sources: [
    { id: 'preview', label: 'Preview', route: TEST_ROUTES.site, field: 'previewUrl' },
    { id: 'live', label: 'Live', route: TEST_ROUTES.site, field: 'liveUrl' },
  ],
}

/**
 * Says which address the document was loaded from.
 *
 * @param path - The document's path.
 * @returns Nothing.
 */
const documentAt = (path: string): void => {
  vi.spyOn(performance, 'getEntriesByType').mockReturnValue([
    { name: `${window.location.origin}${path}`, serverTiming: [{ name: 'plugin-frames' }] } as unknown as PerformanceEntry,
  ])
}

/**
 * Mounts the block with the stub answering these addresses.
 *
 * @param previewUrl - The address of the first source.
 * @param liveUrl - The address of the second.
 * @returns The mounted view, its read ended.
 */
const mountPreview = async (previewUrl: unknown, liveUrl: unknown = `${ORIGIN}/live`): Promise<ReturnType<typeof mountBlocks>> => {
  api = await startPluginApi({ [`GET ${ROUTES_URL}/sites/7`]: { body: { previewUrl, liveUrl } } })
  const wrapper = mountBlocks([preview], { frameOrigins: [ORIGIN] })
  await settle()
  return wrapper
}

/** The route the block reads, reactive as the real one is, so a test can move it. */
const routed = reactive({ params: {}, query: {}, path: '/', fullPath: '/', meta: {} })

beforeEach(() => {
  sessionStorage.clear()
  documentAt(`/apps/${TEST_PLUGIN}/sites/7`)
  routed.path = `/apps/${TEST_PLUGIN}/sites/7`
  vi.stubGlobal('useRoute', () => routed)
})

afterEach(async () => {
  await api?.close()
  api = undefined
  vi.restoreAllMocks()
})

describe('PluginPreviewBlock', () => {
  it('frames an address on an allowed origin, sandboxed, with an open link', async () => {
    const wrapper = await mountPreview(`${ORIGIN}/p`)

    const frame = wrapper.get('[data-testid="plugin-preview-frame"]')
    expect(frame.attributes('src')).toBe(`${ORIGIN}/p`)
    expect(frame.attributes('title')).toBe('Preview')
    expect(frame.attributes('sandbox')).toBe('allow-scripts allow-forms')
    const open = wrapper.get('[data-testid="plugin-preview-open"]')
    expect(open.attributes('rel')).toContain('noreferrer')
  })

  it.each([
    ['a foreign origin', 'https://evil.test/'],
    ['a look-alike suffix', 'https://site.example.test.evil.test/'],
    ['a child of the origin', 'https://x.site.example.test/'],
    ['javascript:', 'javascript:alert(1)'],
    ['data:', 'data:text/html,<script>alert(1)</script>'],
    ['http in production', 'http://site.example.test/'],
    ['user info', 'https://user:pw@site.example.test/'],
    ['a relative address', '/services'],
    ['a value that is no string', 42],
  ])('shows no frame and no link for %s', async (_name, address) => {
    const wrapper = await mountPreview(address)

    expect(wrapper.find('iframe').exists()).toBe(false)
    expect(wrapper.find('[data-testid="plugin-preview-open"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="plugin-preview-address"]').exists()).toBe(false)
  })

  it('never frames the panel itself, even when the list names it', async () => {
    api = await startPluginApi({ [`GET ${ROUTES_URL}/sites/7`]: { body: { previewUrl: `${window.location.origin}/x` } } })
    const wrapper = mountBlocks([preview], { frameOrigins: [window.location.origin] })
    await settle()

    expect(wrapper.find('iframe').exists()).toBe(false)
  })

  it('frames an http origin only when the host listed it, as it does in development', async () => {
    api = await startPluginApi({ [`GET ${ROUTES_URL}/sites/7`]: { body: { previewUrl: 'http://localhost:8088/' } } })
    const wrapper = mountBlocks([preview], { frameOrigins: ['http://localhost:8088'] })
    await settle()

    expect(wrapper.get('iframe').attributes('src')).toBe('http://localhost:8088/')
  })

  it('switches the source and the size', async () => {
    const wrapper = await mountPreview(`${ORIGIN}/p`)

    await wrapper.get('[data-testid="plugin-preview-source-live"]').trigger('click')
    await settle()
    expect(wrapper.get('iframe').attributes('src')).toBe(`${ORIGIN}/live`)
    expect(wrapper.get('iframe').attributes('title')).toBe('Live')

    await wrapper.get('[data-testid="plugin-preview-size"]').trigger('click')
    await wrapper.get('[data-testid="plugin-preview-size-phone"]').trigger('click')
    expect(wrapper.get('[data-testid="plugin-preview-viewport"]').classes()).toContain('max-w-[375px]')
  })

  it('shows the first other source with an address while the first has none', async () => {
    const wrapper = await mountPreview(null)

    expect(wrapper.get('iframe').attributes('src')).toBe(`${ORIGIN}/live`)
    expect(wrapper.get('iframe').attributes('title')).toBe('Live')
  })

  describe('a source the reader works in', () => {
    /**
     * Mounts a live source and an interactive one, whose address is a new one-time link at every read.
     *
     * @param available - Whether the condition of the interactive source holds.
     * @returns The view, how many links were asked for, and what makes the condition's reads fail from then on.
     */
    const mountAdmin = async (available: boolean): Promise<{ wrapper: ReturnType<typeof mountBlocks>, links: () => number, fail: () => void }> => {
      let links = 0
      let failing = false
      api = await startPluginApi({
        [`GET ${ROUTES_URL}/sites/7`]: () => (failing ? { status: 502, body: {} } : { body: { liveUrl: `${ORIGIN}/live`, available } }),
        [`GET ${ROUTES_URL}/sites/7/admin`]: () => {
          links += 1
          return { body: { url: `${ORIGIN}/enter?t=${links}` } }
        },
        [`POST ${ROUTES_URL}/sites/7/publish`]: { body: {} },
      })
      const wrapper = mountBlocks([
        {
          ...preview,
          sources: [
            { id: 'live', label: 'Live', route: TEST_ROUTES.site, field: 'liveUrl' },
            {
              id: 'admin',
              label: 'Admin',
              route: { method: 'get', path: '/sites/{siteId}/admin' },
              field: 'url',
              interactive: true,
              visibleWhen: { route: TEST_ROUTES.site, field: 'available', equals: true },
            },
          ],
        },
        { kind: PluginBlockKind.Action, label: 'Change', route: TEST_ROUTES.publish, refresh: ['site-preview'] },
      ], { frameOrigins: [ORIGIN] })
      await settle()
      return { wrapper, links: () => links, fail: () => { failing = true } }
    }

    it('is not offered, nor its link asked for, while its condition does not hold', async () => {
      const { wrapper, links } = await mountAdmin(false)

      expect(wrapper.find('[data-testid="plugin-preview-source"]').exists()).toBe(false)
      expect(links()).toBe(0)
    })

    it('is read only when chosen, keeps its own origin and shows no token', async () => {
      const { wrapper, links } = await mountAdmin(true)
      expect(links()).toBe(0)
      expect(wrapper.get('[data-testid="plugin-preview-frame"]').attributes('sandbox')).toBe('allow-scripts allow-forms')

      await wrapper.get('[data-testid="plugin-preview-source-admin"]').trigger('click')
      await settle()

      const frame = wrapper.get('[data-testid="plugin-preview-frame"]')
      expect(links()).toBe(1)
      expect(frame.attributes('src')).toBe(`${ORIGIN}/enter?t=1`)
      expect(frame.attributes('sandbox')).toBe('allow-scripts allow-forms allow-same-origin')
      expect(wrapper.get('[data-testid="plugin-preview-address"]').text()).toBe(ORIGIN)
      expect(wrapper.find('[data-testid="plugin-preview-open"]').exists()).toBe(false)
    })

    it('asks for a new link each time it is chosen, since one is good for one use', async () => {
      const { wrapper, links } = await mountAdmin(true)
      for (const id of ['admin', 'live', 'admin']) {
        await wrapper.get(`[data-testid="plugin-preview-source-${id}"]`).trigger('click')
        await settle()
      }

      expect(links()).toBe(2)
      expect(wrapper.get('[data-testid="plugin-preview-frame"]').attributes('src')).toBe(`${ORIGIN}/enter?t=2`)
    })

    it('keeps its page through a refresh of the block', async () => {
      const { wrapper, links } = await mountAdmin(true)
      await wrapper.get('[data-testid="plugin-preview-source-admin"]').trigger('click')
      await settle()
      const before = wrapper.get('[data-testid="plugin-preview-frame"]').element

      await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
      await settle()

      expect(wrapper.get('[data-testid="plugin-preview-frame"]').element).toBe(before)
      expect(links()).toBe(1)
    })

    it('asks for one link when it is chosen after a refresh', async () => {
      const { wrapper, links } = await mountAdmin(true)
      await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
      await settle()

      await wrapper.get('[data-testid="plugin-preview-source-admin"]').trigger('click')
      await settle()

      expect(links()).toBe(1)
    })

    it('keeps its page when its condition cannot be read again', async () => {
      const { wrapper, fail } = await mountAdmin(true)
      await wrapper.get('[data-testid="plugin-preview-source-admin"]').trigger('click')
      await settle()
      const before = wrapper.get('[data-testid="plugin-preview-frame"]').element

      fail()
      await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
      await settle()

      expect(wrapper.get('[data-testid="plugin-preview-frame"]').element).toBe(before)
    })
  })

  it('says there is nothing to show when no source has an address', async () => {
    const wrapper = await mountPreview(null, '')

    expect(wrapper.find('iframe').exists()).toBe(false)
    expect(wrapper.find('[data-testid="plugin-preview-empty"]').exists()).toBe(true)
  })

  it('stays on the source the reader chose, though it has no address', async () => {
    const wrapper = await mountPreview(null)

    await wrapper.get('[data-testid="plugin-preview-source-preview"]').trigger('click')
    await settle()

    expect(wrapper.find('iframe').exists()).toBe(false)
    expect(wrapper.find('[data-testid="plugin-preview-empty"]').exists()).toBe(true)
  })

  it('starts at the size the view names and hides the source switch for one source', async () => {
    api = await startPluginApi({ [`GET ${ROUTES_URL}/sites/7`]: { body: { previewUrl: `${ORIGIN}/p` } } })
    const wrapper = mountBlocks([{ ...preview, size: PluginPreviewSize.Phone, sources: [preview.sources[0]!] }], { frameOrigins: [ORIGIN] })
    await settle()

    expect(wrapper.find('[data-testid="plugin-preview-source"]').exists()).toBe(false)
    expect(wrapper.get('[data-testid="plugin-preview-viewport"]').classes()).toContain('max-w-[375px]')
  })

  it('loads the page in full, once, when the document was served for another page of the same plugin', async () => {
    documentAt(`/apps/${TEST_PLUGIN}/overview`)
    const assign = vi.fn()
    vi.stubGlobal('location', { origin: window.location.origin, href: 'https://panel.test/client/apps/x', assign })

    const first = await mountPreview(`${ORIGIN}/p`)
    expect(first.find('iframe').exists()).toBe(false)
    expect(assign).toHaveBeenCalledTimes(1)
    await api?.close()

    // The loop guard: a document that still does not match frames nothing and does not load again.
    await mountPreview(`${ORIGIN}/p`)
    expect(assign).toHaveBeenCalledTimes(1)
  })

  it('takes the frame away and loads in full when a router move leaves the page the document was served for', async () => {
    const assign = vi.fn()
    const wrapper = await mountPreview(`${ORIGIN}/p`)
    expect(wrapper.find('iframe').exists()).toBe(true)
    vi.stubGlobal('location', { origin: window.location.origin, href: 'https://panel.test/client/apps/x', assign })

    routed.path = `/apps/${TEST_PLUGIN}/sites/8`
    await settle()

    expect(wrapper.find('iframe').exists()).toBe(false)
    expect(assign).toHaveBeenCalledTimes(1)
  })

  it('loads the page in full, once, when the document was loaded for something else, and frames nothing meanwhile', async () => {
    documentAt('/dashboard')
    const assign = vi.fn()
    vi.stubGlobal('location', { origin: window.location.origin, href: 'https://panel.test/client/apps/x', assign })

    const first = await mountPreview(`${ORIGIN}/p`)
    expect(first.find('iframe').exists()).toBe(false)
    expect(assign).toHaveBeenCalledTimes(1)
    await api?.close()

    await mountPreview(`${ORIGIN}/p`)
    expect(assign).toHaveBeenCalledTimes(1)
    vi.unstubAllGlobals()
  })

  it('loads the page in full once when its document holds no origins, the address being the same (a sign-in inside it)', async () => {
    const path = `/apps/${TEST_PLUGIN}/sites/7`
    vi.spyOn(performance, 'getEntriesByType').mockReturnValue([
      { name: `${window.location.origin}${path}`, serverTiming: [] } as unknown as PerformanceEntry,
    ])
    const assign = vi.fn()
    vi.stubGlobal('location', { ...window.location, origin: window.location.origin, href: `${window.location.origin}${path}`, assign })

    const wrapper = await mountPreview(`${ORIGIN}/stage`)

    expect(assign).toHaveBeenCalledTimes(1)
    expect(wrapper.find('[data-testid="plugin-preview-frame"]').exists()).toBe(false)
    vi.unstubAllGlobals()
  })

  it('on plain http frames as usual where the browser still shows the timing entry', async () => {
    vi.stubGlobal('isSecureContext', false)
    const wrapper = await mountPreview(`${ORIGIN}/a`, `${ORIGIN}/b`)

    expect(wrapper.find('[data-testid="plugin-preview-insecure"]').exists()).toBe(false)
    expect(wrapper.find('iframe').exists()).toBe(true)
  })

  it('on plain http with the timing entry hidden warns why, frames nothing and does not reload', async () => {
    vi.stubGlobal('isSecureContext', false)
    const assign = vi.fn()
    vi.stubGlobal('location', { origin: window.location.origin, href: 'http://panel.test/client/apps/x', assign })
    vi.spyOn(performance, 'getEntriesByType').mockReturnValue([
      { name: `${window.location.origin}/apps/${TEST_PLUGIN}/sites/7`, serverTiming: [] } as unknown as PerformanceEntry,
    ])
    const wrapper = await mountPreview(`${ORIGIN}/a`, `${ORIGIN}/b`)

    expect(wrapper.find('[data-testid="plugin-preview-insecure"]').exists()).toBe(true)
    expect(wrapper.find('iframe').exists()).toBe(false)
    expect(wrapper.find('[data-testid="plugin-preview-open"]').exists()).toBe(false)
    expect(assign).not.toHaveBeenCalled()
  })

  it('draws a new frame when another block refreshes it, at the address with a revision so the cache cannot answer, with the sandbox as it was', async () => {
    api = await startPluginApi({
      [`GET ${ROUTES_URL}/sites/7`]: { body: { previewUrl: `${ORIGIN}/stage`, liveUrl: `${ORIGIN}/live` } },
      [`POST ${ROUTES_URL}/sites/7/publish`]: { body: {} },
    })
    const wrapper = mountBlocks([
      preview,
      { kind: PluginBlockKind.Action, label: 'Change', route: TEST_ROUTES.publish, refresh: ['site-preview'] },
    ], { frameOrigins: [ORIGIN] })
    await settle()
    const first = wrapper.get('[data-testid="plugin-preview-frame"]').element

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    const second = wrapper.get('[data-testid="plugin-preview-frame"]')
    expect(second.element).not.toBe(first)
    expect(second.attributes('src')).toBe(`${ORIGIN}/stage?hp-revision=1`)
    expect(second.attributes('sandbox')).toBe('allow-scripts allow-forms')
  })

  it('draws the frame again, with a revision in its address, when the release on the preview moves and the address does not', async () => {
    let release = 'r5'
    api = await startPluginApi({
      [`GET ${ROUTES_URL}/sites/7`]: () => ({ body: { previewUrl: `${ORIGIN}/stage`, liveUrl: `${ORIGIN}/live`, notes: { preview: 'Version' }, release } }),
      [`POST ${ROUTES_URL}/sites/7/publish`]: { body: {} },
    })
    const wrapper = mountBlocks([
      {
        ...preview,
        note: { route: TEST_ROUTES.site, field: 'notes' },
        selection: { sources: ['preview'], route: TEST_ROUTES.publish, release: { route: TEST_ROUTES.site, field: 'release' } },
      },
      { kind: PluginBlockKind.Action, label: 'Change', route: TEST_ROUTES.publish, refresh: ['site-preview'] },
    ], { frameOrigins: [ORIGIN] })
    await settle()
    const first = wrapper.get('[data-testid="plugin-preview-frame"]')
    expect(first.attributes('src')).toBe(`${ORIGIN}/stage`)

    release = 'r6'
    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    const second = wrapper.get('[data-testid="plugin-preview-frame"]')
    expect(second.element).not.toBe(first.element)
    expect(second.attributes('src')).toBe(`${ORIGIN}/stage?hp-revision=1`)
  })

  it('never loads a one-time address twice when the note and the release change after the address was read again', async () => {
    let links = 0
    let version = 5
    api = await startPluginApi({
      [`GET ${ROUTES_URL}/sites/7`]: () => ({ body: { notes: { preview: `Version ${version}` }, release: `r${version}` } }),
      [`GET ${ROUTES_URL}/sites/7/admin`]: () => {
        links += 1
        return { body: { url: `${ORIGIN}/enter?t=${links}` } }
      },
      [`POST ${ROUTES_URL}/sites/7/publish`]: { body: {} },
    })
    const wrapper = mountBlocks([
      {
        ...preview,
        sources: [{ id: 'preview', label: 'Preview', route: { method: 'get', path: '/sites/{siteId}/admin' }, field: 'url' }],
        note: { route: TEST_ROUTES.site, field: 'notes' },
        selection: { sources: ['preview'], route: TEST_ROUTES.publish, release: { route: TEST_ROUTES.site, field: 'release' } },
      },
      { kind: PluginBlockKind.Action, label: 'Change', route: TEST_ROUTES.publish, refresh: ['site-preview'] },
    ], { frameOrigins: [ORIGIN] })
    await settle()

    // The first refresh answers a new address and the old version; the second finds the version changed.
    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()
    version = 6
    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()

    expect(wrapper.get('[data-testid="plugin-preview-frame"]').attributes('src')).toBe(`${ORIGIN}/enter?t=${links}`)
  })

  describe('sources in groups', () => {
    /** The site and its admin, each live and as a preview. */
    const grouped: PluginPreviewBlock = {
      ...preview,
      sources: [
        { id: 'live', label: 'Live', group: { id: 'site', label: 'Site' }, route: TEST_ROUTES.site, field: 'liveUrl' },
        { id: 'preview', label: 'Preview', group: { id: 'site', label: 'Site' }, route: TEST_ROUTES.site, field: 'previewUrl' },
        { id: 'admin', label: 'Live', group: { id: 'admin', label: 'Admin' }, route: TEST_ROUTES.site, field: 'adminUrl', interactive: true },
        {
          id: 'adminPreview',
          label: 'Preview',
          group: { id: 'admin', label: 'Admin' },
          route: TEST_ROUTES.site,
          field: 'adminPreviewUrl',
          interactive: true,
          visibleWhen: { route: TEST_ROUTES.site, field: 'hasPreviewAdmin', equals: true },
        },
      ],
      note: { route: TEST_ROUTES.site, field: 'notes' },
    }

    /**
     * Mounts the grouped block.
     *
     * @param hasPreviewAdmin - Whether the admin of the preview is offered.
     * @returns The mounted view, its reads ended.
     */
    const mountGrouped = async (hasPreviewAdmin: boolean): Promise<ReturnType<typeof mountBlocks>> => {
      api = await startPluginApi({
        [`GET ${ROUTES_URL}/sites/7`]: {
          body: {
            liveUrl: `${ORIGIN}/live`,
            previewUrl: `${ORIGIN}/stage`,
            adminUrl: `${ORIGIN}/admin`,
            adminPreviewUrl: `${ORIGIN}/stage-admin`,
            hasPreviewAdmin,
            notes: { preview: 'Version 3', adminPreview: 'Only the preview' },
          },
        },
      })
      const wrapper = mountBlocks([grouped], { frameOrigins: [ORIGIN] })
      await settle()
      return wrapper
    }

    /**
     * Chooses a group in the menu.
     *
     * @param wrapper - The mounted view.
     * @param id - The group.
     * @returns Resolves when its source was read.
     */
    const chooseGroup = async (wrapper: ReturnType<typeof mountBlocks>, id: string): Promise<void> => {
      await wrapper.get('[data-testid="plugin-preview-group"]').trigger('click')
      await wrapper.get(`[data-testid="plugin-preview-group-${id}"]`).trigger('click')
      await settle()
    }

    it('offers the source as a menu on a phone, where the switch has no room beside the group', async () => {
      const wrapper = await mountGrouped(true)

      expect(wrapper.get('[data-testid="plugin-preview-source"]').classes()).toContain('max-sm:hidden')
      const menu = wrapper.get('[data-testid="plugin-preview-source-menu"]')
      expect(menu.text()).toBe('Live')
      await menu.trigger('click')
      await wrapper.get('[role="menuitemradio"][data-testid="plugin-preview-source-preview"]').trigger('click')
      await settle()

      expect(wrapper.get('[data-testid="plugin-preview-frame"]').attributes('src')).toBe(`${ORIGIN}/stage`)
      expect(wrapper.get('[data-testid="plugin-preview-source-menu"]').text()).toBe('Preview')
    })

    it('switches the group and keeps the live or the preview side', async () => {
      const wrapper = await mountGrouped(true)
      expect(wrapper.get('[data-testid="plugin-preview-group"]').text()).toBe('Site')
      expect(wrapper.find('[data-testid="plugin-preview-source-admin"]').exists()).toBe(false)

      await wrapper.get('[data-testid="plugin-preview-source-preview"]').trigger('click')
      await settle()
      await chooseGroup(wrapper, 'admin')

      const frame = wrapper.get('[data-testid="plugin-preview-frame"]')
      expect(frame.attributes('src')).toBe(`${ORIGIN}/stage-admin`)
      expect(frame.attributes('title')).toBe('Admin: Preview')

      await wrapper.get('[data-testid="plugin-preview-source-admin"]').trigger('click')
      await settle()
      expect(wrapper.get('[data-testid="plugin-preview-frame"]').attributes('src')).toBe(`${ORIGIN}/admin`)
    })

    it('opens the first offered source of a group without one of the same label', async () => {
      const wrapper = await mountGrouped(false)
      await wrapper.get('[data-testid="plugin-preview-source-preview"]').trigger('click')
      await settle()
      await chooseGroup(wrapper, 'admin')

      expect(wrapper.get('[data-testid="plugin-preview-frame"]').attributes('src')).toBe(`${ORIGIN}/admin`)
      expect(wrapper.find('[data-testid="plugin-preview-source-adminPreview"]').exists()).toBe(false)
    })

    it('writes the note of a page the reader works in above the frame, never over it', async () => {
      const wrapper = await mountGrouped(true)
      await wrapper.get('[data-testid="plugin-preview-source-preview"]').trigger('click')
      await settle()
      expect(wrapper.get('[data-testid="plugin-preview-canvas"]').find('[data-testid="plugin-preview-note"]').exists()).toBe(true)

      await chooseGroup(wrapper, 'admin')
      expect(wrapper.get('[data-testid="plugin-preview-note"]').text()).toBe('Only the preview')
      expect(wrapper.get('[data-testid="plugin-preview-canvas"]').find('[data-testid="plugin-preview-note"]').exists()).toBe(false)
    })
  })

  it('writes the selected source\'s note over the frame, as text', async () => {
    api = await startPluginApi({ [`GET ${ROUTES_URL}/sites/7`]: { body: { previewUrl: `${ORIGIN}/stage`, liveUrl: `${ORIGIN}/live`, notes: { preview: 'Version 3, <b>not live</b>' } } } })
    const wrapper = mountBlocks([{ ...preview, note: { route: TEST_ROUTES.site, field: 'notes' } }], { frameOrigins: [ORIGIN] })
    await settle()

    const note = wrapper.get('[data-testid="plugin-preview-note"]')
    expect(note.text()).toBe('Version 3, <b>not live</b>')
    expect(note.find('b').exists()).toBe(false)
  })

  it('with a note, keeps the frame through a refresh and draws a new one when the note changes', async () => {
    let note = 'Version 3'
    api = await startPluginApi({
      [`GET ${ROUTES_URL}/sites/7`]: () => ({ body: { previewUrl: `${ORIGIN}/stage`, liveUrl: `${ORIGIN}/live`, notes: { preview: note } } }),
      [`POST ${ROUTES_URL}/sites/7/publish`]: { body: {} },
    })
    const wrapper = mountBlocks([
      { ...preview, note: { route: TEST_ROUTES.site, field: 'notes' } },
      { kind: PluginBlockKind.Action, label: 'Change', route: TEST_ROUTES.publish, refresh: ['site-preview'] },
    ], { frameOrigins: [ORIGIN] })
    await settle()
    const first = wrapper.get('[data-testid="plugin-preview-frame"]').element

    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()
    expect(wrapper.get('[data-testid="plugin-preview-frame"]').element).toBe(first)

    note = 'Version 4'
    await wrapper.get('[data-testid="plugin-action-button"]').trigger('click')
    await settle()
    expect(wrapper.get('[data-testid="plugin-preview-frame"]').element).not.toBe(first)
  })
})
