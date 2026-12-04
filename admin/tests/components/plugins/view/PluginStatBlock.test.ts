/**
 * Unit tests for PluginStatBlock: a written value, a money value read from a route, a badge value and
 * the API sentence of a failed read in place of the value.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { PluginBlockKind, PluginBlockTone, PluginValueFormat } from '@/types/pluginview'
import { toneBadgeClasses, UiTone } from '@/utils/ui/tone'
import { json, problem } from '../../../helpers/fetch'
import { ext, mountLoadingPluginView, mountPluginView } from '../../../helpers/pluginView'

afterEach(() => {
  vi.unstubAllGlobals()
})

/** The route the stat reads. */
const usage = { route: { method: 'get', path: '/usage' }, field: 'spent' }

describe('PluginStatBlock', () => {
  it('shows the label and the written value', async () => {
    const { wrapper } = await mountPluginView([{ kind: PluginBlockKind.Stat, label: 'Sites', value: 3 }])

    const stat = wrapper.get('[data-testid="plugin-stat"]')
    expect(stat.text()).toContain('Sites')
    expect(stat.text()).toContain('3')
  })

  it('draws the stat as a tile', async () => {
    const { wrapper } = await mountPluginView([{ kind: PluginBlockKind.Stat, label: 'Sites', value: 3 }])

    expect(wrapper.get('[data-testid="plugin-stat"] p.font-display').text()).toBe('3')
  })

  it('formats a money value read from the route', async () => {
    const { wrapper } = await mountPluginView([{ kind: PluginBlockKind.Stat, label: 'Spent', source: usage, format: PluginValueFormat.Money }], {
      routes: { [`GET ${ext('usage')}`]: () => json({ spent: { amount: 12.5, currency: 'USD' } }) },
    })

    expect(wrapper.get('[data-testid="plugin-stat"]').text()).toContain('$12.50')
  })

  it('draws a badge value as a badge', async () => {
    const { wrapper } = await mountPluginView([{ kind: PluginBlockKind.Stat, label: 'State', value: 'Live', format: PluginValueFormat.Badge }])

    expect(wrapper.get('[data-testid="plugin-stat-badge"]').text()).toBe('Live')
  })

  it('colours a badge read from the route by the first tone rule that holds for the reply, reading it once', async () => {
    const overview = { route: { method: 'get', path: '/overview' }, field: 'status' }
    const toneWhen = [
      { field: 'connected', equals: true, tone: PluginBlockTone.Success },
      { field: 'connected', equals: false, tone: PluginBlockTone.Danger },
    ]
    const { wrapper, fetch } = await mountPluginView(
      [{ kind: PluginBlockKind.Stat, label: 'Status', source: overview, format: PluginValueFormat.Badge, toneWhen }],
      { routes: { [`GET ${ext('overview')}`]: () => json({ status: 'Not connected', connected: false }) } },
    )

    const badge = wrapper.get('[data-testid="plugin-stat-badge"]')
    expect(badge.text()).toBe('Not connected')
    expect(badge.classes()).toEqual(expect.arrayContaining(toneBadgeClasses[UiTone.Danger].split(' ')))
    expect(fetch).toHaveBeenCalledTimes(1)
  })

  it('keeps the badge neutral when no tone rule holds', async () => {
    const overview = { route: { method: 'get', path: '/overview' }, field: 'status' }
    const toneWhen = [{ field: 'connected', equals: true, tone: PluginBlockTone.Success }]
    const { wrapper } = await mountPluginView(
      [{ kind: PluginBlockKind.Stat, label: 'Status', source: overview, format: PluginValueFormat.Badge, toneWhen }],
      { routes: { [`GET ${ext('overview')}`]: () => json({ status: 'Unknown' }) } },
    )

    const badge = wrapper.get('[data-testid="plugin-stat-badge"]')
    expect(badge.classes()).toEqual(expect.arrayContaining(toneBadgeClasses[UiTone.Neutral].split(' ')))
  })

  it('shows the API sentence when the read fails', async () => {
    const { wrapper } = await mountPluginView([{ kind: PluginBlockKind.Stat, label: 'Spent', source: usage }], {
      routes: { [`GET ${ext('usage')}`]: () => problem('Usage is not available.', 502) },
    })

    expect(wrapper.get('[data-testid="plugin-stat"]').text()).toContain('Usage is not available.')
  })

  it('keeps the tile in place and draws its skeleton while the source is read', async () => {
    const wrapper = await mountLoadingPluginView([{ kind: PluginBlockKind.Stat, label: 'Spent', source: usage }])

    expect(wrapper.get('[data-testid="plugin-stat"]').attributes('aria-busy')).toBe('true')
    expect(wrapper.find('[data-testid="ui-stat-tile-skeleton"]').exists()).toBe(true)
  })
})
