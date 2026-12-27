/**
 * Tests for the repeated plugin call, through the real store and transport: one call without a `repeatUntil`, the same
 * body again until the reply's field holds, and each end of a repetition that is not finished: a refusal, the most calls
 * one click may make, and the block leaving the page.
 */
import type { VueWrapper } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { usePluginRepeatedCall } from '@/composables/usePluginRepeatedCall'
import type { PluginRepeatedCall } from '@/composables/usePluginRepeatedCall'
import { providePluginView } from '@/composables/usePluginView'
import { PLUGIN_REPEAT_MAX_CALLS, PLUGIN_REPEAT_PAUSE_MS } from '@/lib/pluginView'
import { json, problem } from '../helpers/fetch'
import { mountWithApp } from '../helpers/mount'
import { ext, SAMPLE_PLUGIN } from '../helpers/pluginView'
import { requestsOf, stubRouteTable } from '../helpers/routes'

/** The route these tests call. */
const ROUTE = { method: 'post', path: '/sites/{siteId}/publish' }

/** The end these tests repeat for: a field that may reach one of two values. */
const UNTIL = { field: 'site.state', equals: ['ready', 'live'] }

/** Longer than every pause a repetition can make. */
const ALL_PAUSES_MS = PLUGIN_REPEAT_PAUSE_MS * (PLUGIN_REPEAT_MAX_CALLS + 1)

/** The bodies the stub received, oldest first. */
let bodies: unknown[] = []

/**
 * Stubs the publish route of site 7, answering by the number of the call.
 *
 * @param reply - The answer to the nth call, counted from 1.
 * @returns The mock, for counting the requests.
 */
const answer = (reply: (call: number) => Response): ReturnType<typeof vi.fn> => stubRouteTable({
  [`POST ${ext('sites/7/publish')}`]: (body) => {
    bodies.push(body)
    return reply(bodies.length)
  },
})

/**
 * Mounts a block that prepares the call inside a view for site 7.
 *
 * @returns The mounted view and the call its block prepared.
 */
const mountCall = (): { wrapper: VueWrapper; call: PluginRepeatedCall } => {
  let call: PluginRepeatedCall | undefined
  const Block = defineComponent({
    setup: () => {
      call = usePluginRepeatedCall()
      return () => null
    },
  })
  const Host = defineComponent({
    setup: () => {
      providePluginView({
        pluginId: SAMPLE_PLUGIN,
        values: { siteId: '7' },
        externalOrigins: [],
        refreshes: ref({}),
        refresh: () => undefined,
        open: () => undefined,
        adopt: () => () => undefined,
      })
      return () => h(Block)
    },
  })
  const wrapper = mountWithApp(Host)
  return { wrapper, call: call! }
}

beforeEach(() => {
  bodies = []
  vi.useFakeTimers()
})

afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

describe('usePluginRepeatedCall', () => {
  it('sends one call when nothing ends a repetition', async () => {
    const fetch = answer(() => json({ message: 'Done.' }))
    const onStep = vi.fn()

    const work = mountCall().call(ROUTE, {}, undefined, onStep)
    await vi.advanceTimersByTimeAsync(ALL_PAUSES_MS)

    await expect(work).resolves.toMatchObject({ finished: true, calls: 1, result: { ok: true, data: { message: 'Done.' } } })
    expect(onStep).not.toHaveBeenCalled()
    expect(requestsOf(fetch)).toHaveLength(1)
  })

  it('sends the same body again until the field reaches one of the values, telling of each step before the last', async () => {
    answer(call => json({ site: { state: call === 3 ? 'live' : 'building' }, step: call }))
    const onStep = vi.fn()

    const work = mountCall().call(ROUTE, { name: 'Bakery' }, UNTIL, onStep)
    await vi.advanceTimersByTimeAsync(ALL_PAUSES_MS)

    await expect(work).resolves.toMatchObject({ finished: true, calls: 3, result: { data: { step: 3 } } })
    expect(onStep.mock.calls.map(([result]) => result.data.step)).toEqual([1, 2])
    expect(bodies).toEqual(Array(3).fill({ name: 'Bakery' }))
  })

  it('ends unfinished at a refusal', async () => {
    answer(call => (call === 1 ? json({ site: { state: 'building' } }) : problem('The server did not answer.', 502)))

    const work = mountCall().call(ROUTE, {}, UNTIL, () => undefined)
    await vi.advanceTimersByTimeAsync(ALL_PAUSES_MS)

    await expect(work).resolves.toMatchObject({ finished: false, calls: 2, result: { ok: false } })
    expect(bodies).toHaveLength(2)
  })

  it('gives up unfinished after the most calls one click may make', async () => {
    answer(() => json({ site: { state: 'building' } }))

    const work = mountCall().call(ROUTE, {}, UNTIL, () => undefined)
    await vi.advanceTimersByTimeAsync(ALL_PAUSES_MS)

    await expect(work).resolves.toMatchObject({ finished: false, calls: PLUGIN_REPEAT_MAX_CALLS, result: { ok: true } })
    expect(bodies).toHaveLength(PLUGIN_REPEAT_MAX_CALLS)
  })

  it('ends the pause at once and calls no more when the block leaves the page', async () => {
    answer(() => json({ site: { state: 'building' } }))
    const { wrapper, call } = mountCall()
    const onStep = vi.fn()
    const work = call(ROUTE, {}, UNTIL, onStep)
    await vi.advanceTimersByTimeAsync(0)
    expect(onStep).toHaveBeenCalledTimes(1)

    wrapper.unmount()

    // Without moving the clock: the pause does not have to run out.
    await expect(work).resolves.toMatchObject({ finished: false, calls: 1 })
    await vi.advanceTimersByTimeAsync(ALL_PAUSES_MS)
    expect(bodies).toHaveLength(1)
  })
})
