/**
 * Tests for the public status page against the real API composable and transport, with a stub BFF
 * answering on a real socket: the overall state, components with their uptime bars, the window
 * switch, the open incidents, the history and the error state.
 *
 * @module tests/pages/status.test
 */
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { registerPageComponents, seoTags, stubPublicPageRuntime } from '~/tests/helpers/publicPage'
import type { PublicPageSpies } from '~/tests/helpers/publicPage'
import { mountRenderedPage } from '~/tests/helpers/renderedPage'
import { queryOf, readOf, requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'
import StatusIncidentCard from '~/components/status/StatusIncidentCard.vue'
import Page from '~/pages/status.vue'

/** The BFF path of the overview. */
const OVERVIEW = '/api/portal/public/status'

/** The BFF path of the uptime history. */
const UPTIME = '/api/portal/public/status/uptime'

/** The BFF path of the incident history. */
const INCIDENTS = '/api/portal/public/status/incidents'

/** The root element of the page. */
const ROOT = 'status-page'

/** An open incident with one timeline entry. */
const OPEN_INCIDENT = {
  id: 7,
  title: 'Mail delays',
  state: 'Identified',
  startedAt: '2026-12-01T10:00:00Z',
  resolvedAt: null,
  updates: [{ id: 70, message: 'Queue is draining.', state: 'Identified', createdAt: '2026-12-01T10:30:00Z' }],
}

/** A resolved incident. */
const PAST_INCIDENT = {
  id: 5,
  title: 'Network blip',
  state: 'Resolved',
  startedAt: '2026-11-20T08:00:00Z',
  resolvedAt: '2026-11-20T08:20:00Z',
  updates: [{ id: 50, message: 'All clear.', state: 'Resolved', createdAt: '2026-11-20T08:20:00Z' }],
}

/** One group with a degraded component. */
const OVERVIEW_BODY = {
  overallState: 'Degraded',
  groups: [{ id: 1, name: 'Hosting', components: [{ id: 3, name: 'Web server', description: null, state: 'Degraded' }] }],
  activeIncidents: [OPEN_INCIDENT],
}

/**
 * The uptime answer for a window.
 *
 * @param days - The window.
 * @returns The body.
 */
const uptimeBody = (days: number) => ({
  days,
  components: [{
    id: 3,
    name: 'Web server',
    uptimePercent: 99.9,
    daily: Array.from({ length: days }, (_, i) => ({
      date: new Date(Date.UTC(2026, 8, 1 + i)).toISOString().slice(0, 10),
      uptimePercent: i === 0 ? 50 : 100,
    })),
  }],
})

/** Spies of the stood-in runtime. */
let spies: PublicPageSpies

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test. */
let table: StubRouteTable

describe('pages/status', () => {
  beforeEach(async () => {
    spies = stubPublicPageRuntime()
    registerPageComponents({ StatusIncidentCard })
    table = {
      [readOf(OVERVIEW)]: { body: OVERVIEW_BODY },
      [readOf(UPTIME)]: request => ({ body: uptimeBody(Number(queryOf(request).days)) }),
      [readOf(INCIDENTS)]: { body: [OPEN_INCIDENT, PAST_INCIDENT] },
    }
    stub = await startTransport(routeTable(table))
  })

  afterEach(async () => {
    await stub.close()
  })

  it('shows the hero and sets the page title', async () => {
    const wrapper = await mountRenderedPage(Page, ROOT)

    expect(wrapper.find('h1').text()).toBe('status.title')
    expect(seoTags(spies)).toMatchObject({ title: 'status.seoTitle' })
  })

  it('shows the overall state as affected when a component is not operational', async () => {
    const wrapper = await mountRenderedPage(Page, ROOT)

    expect(wrapper.find('[data-testid="status-overall-badge"]').text()).toBe('status.componentState.Degraded')
    expect(wrapper.find('[data-testid="status-overall"]').text()).toContain('status.someAffected')
  })

  it('lists each component with its state and one uptime bar per day of the 90-day default window', async () => {
    const wrapper = await mountRenderedPage(Page, ROOT)

    expect(wrapper.find('[data-testid="status-component-3"]').text()).toContain('Web server')
    expect(wrapper.find('[data-testid="status-component-3-state"]').text()).toBe('status.componentState.Degraded')
    const bars = wrapper.find('[data-testid="status-component-3-bars"]').findAll('[data-testid="status-component-3-bar"]')
    expect(bars).toHaveLength(90)
    expect(bars[0]?.classes()).toContain('bg-status-red')
    expect(bars[1]?.classes()).toContain('bg-status-green')
    expect(queryOf(requestsTo(stub.requests, UPTIME)[0]!).days).toBe('90')
  })

  it('reads the uptime again over the window the reader picks', async () => {
    const wrapper = await mountRenderedPage(Page, ROOT)

    await wrapper.find('[data-testid="status-window-30"]').trigger('click')

    await waitUntil(() => expect(wrapper.find('[data-testid="status-component-3-bars"]').findAll('[data-testid="status-component-3-bar"]')).toHaveLength(30))
    expect(queryOf(requestsTo(stub.requests, UPTIME).at(-1)!).days).toBe('30')
  })

  it('shows the open incidents at the top and only resolved ones in the history', async () => {
    const wrapper = await mountRenderedPage(Page, ROOT)

    const active = wrapper.find('[data-testid="status-active-incidents"]')
    expect(active.find('[data-testid="status-incident-7"]').text()).toContain('Mail delays')
    expect(active.find('[data-testid="status-incident-update-70"]').text()).toContain('Queue is draining.')
    const history = wrapper.find('[data-testid="status-history"]')
    expect(history.find('[data-testid="status-incident-5"]').exists()).toBe(true)
    expect(history.find('[data-testid="status-incident-7"]').exists()).toBe(false)
  })

  it('renders an incident message as text, never as markup', async () => {
    table[readOf(OVERVIEW)] = {
      body: { ...OVERVIEW_BODY, activeIncidents: [{ ...OPEN_INCIDENT, updates: [{ ...OPEN_INCIDENT.updates[0], message: '<img src=x onerror=alert(1)>' }] }] },
    }

    const wrapper = await mountRenderedPage(Page, ROOT)

    const update = wrapper.find('[data-testid="status-incident-update-70"]')
    expect(update.find('img').exists()).toBe(false)
    expect(update.text()).toContain('<img src=x onerror=alert(1)>')
  })

  it('says there were no incidents when the history is empty', async () => {
    table[readOf(INCIDENTS)] = { body: [] }

    const wrapper = await mountRenderedPage(Page, ROOT)

    expect(wrapper.find('[data-testid="status-history-empty"]').exists()).toBe(true)
  })

  it('shows an error instead of a false all-clear when the overview cannot be read', async () => {
    table[readOf(OVERVIEW)] = { status: 503, body: { type: 'UNAVAILABLE', detail: 'Down.' } }

    const wrapper = await mountRenderedPage(Page, ROOT)

    expect(wrapper.find('[data-testid="status-error"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="status-overall"]').exists()).toBe(false)
  })
})
