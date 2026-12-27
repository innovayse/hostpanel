/**
 * Tests for `composables/usePluginRepeatedCall.ts`, through the real store, API composable and transport against a stub
 * server: one call without a `repeatUntil`, the same body again until the reply's field holds, and each end of a repetition
 * that is not finished: a refusal, the most calls one click may make, and the block leaving the page.
 *
 * @module tests/composables/usePluginRepeatedCall.test
 */

import { enableAutoUnmount } from '@vue/test-utils'
import type { VueWrapper } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { usePluginRepeatedCall } from '~/composables/usePluginRepeatedCall'
import type { PluginRepeatedCall, PluginRepeatedCallEnd } from '~/composables/usePluginRepeatedCall'
import { providePluginView } from '~/composables/usePluginView'
import { PLUGIN_REPEAT_MAX_CALLS, PLUGIN_REPEAT_PAUSE_MS } from '~/constants/pluginRepeat'
import { problem, ROUTES_URL, startPluginApi, TEST_PLUGIN, TEST_ROUTES } from '~/tests/helpers/mountPlugin'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import { settle, until } from '~/tests/helpers/settle'
import type { StubReply, StubServer } from '~/tests/helpers/stubServer'

/** The end these tests repeat for: a field that may reach one of two values. */
const UNTIL = { field: 'site.state', equals: ['ready', 'live'] } as const

/** The stub playing the BFF. */
let stub: StubServer

/**
 * Starts the stub, answering the publish route by the number of the call.
 *
 * @param reply - The answer to the nth call, counted from 1.
 * @returns Resolves once the stub listens.
 */
const answer = async (reply: (call: number) => StubReply): Promise<void> => {
  let calls = 0
  stub = await startPluginApi({
    [`POST ${ROUTES_URL}/sites/7/publish`]: () => {
      calls += 1
      return reply(calls)
    },
  })
}

/**
 * Mounts a block that prepares the call inside a view for the page `/sites/7`.
 *
 * @returns The mounted view and the call its block prepared.
 */
const mountCall = (): { wrapper: VueWrapper; call: PluginRepeatedCall } => {
  let call: PluginRepeatedCall | undefined
  const Block = defineComponent({
    setup() {
      call = usePluginRepeatedCall()
      return () => null
    },
  })
  const Host = defineComponent({
    setup() {
      providePluginView({
        pluginId: TEST_PLUGIN,
        values: { siteId: '7' },
        externalOrigins: [],
        frameOrigins: [],
        refreshes: ref({}),
        refresh: () => undefined,
        open: () => undefined,
        adopt: () => () => undefined,
        track: () => undefined,
      })
      return () => h(Block)
    },
  })
  const wrapper = mountWithKit(Host)
  return { wrapper, call: call! }
}

/**
 * Moves the faked clock over each pause until the work has ended.
 *
 * @param work - The running call.
 * @returns Its end.
 */
const finish = async (work: Promise<PluginRepeatedCallEnd>): Promise<PluginRepeatedCallEnd> => {
  let end: PluginRepeatedCallEnd | undefined
  void work.then((value) => {
    end = value
  })
  await until(() => {
    vi.advanceTimersByTime(PLUGIN_REPEAT_PAUSE_MS)
    return end !== undefined
  }, 'the repeated call ended')
  return end!
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
})

enableAutoUnmount(afterEach)

afterEach(async () => {
  vi.useRealTimers()
  await stub.close()
})

describe('usePluginRepeatedCall', () => {
  it('sends one call when nothing ends a repetition', async () => {
    await answer(() => ({ body: { message: 'Done.' } }))
    const onStep = vi.fn()

    const end = await finish(mountCall().call(TEST_ROUTES.publish, {}, undefined, onStep))

    expect(end).toMatchObject({ finished: true, calls: 1, result: { ok: true, data: { message: 'Done.' } } })
    expect(onStep).not.toHaveBeenCalled()
    expect(stub.requests).toHaveLength(1)
  })

  it('sends the same body again until the field reaches one of the values, telling of each step before the last', async () => {
    await answer(call => ({ body: { site: { state: call === 3 ? 'live' : 'building' }, step: call } }))
    const onStep = vi.fn()

    const end = await finish(mountCall().call(TEST_ROUTES.publish, { name: 'Bakery' }, UNTIL, onStep))

    expect(end).toMatchObject({ finished: true, calls: 3, result: { data: { step: 3 } } })
    expect(onStep.mock.calls.map(([result]) => result.data.step)).toEqual([1, 2])
    expect(stub.requests.map(request => JSON.parse(request.body))).toEqual(Array(3).fill({ name: 'Bakery' }))
  })

  it('ends unfinished at a refusal', async () => {
    await answer(call => (call === 1 ? { body: { site: { state: 'building' } } } : problem(502, 'The server did not answer.')))

    const end = await finish(mountCall().call(TEST_ROUTES.publish, {}, UNTIL, () => undefined))

    expect(end).toMatchObject({ finished: false, calls: 2, result: { ok: false } })
    expect(stub.requests).toHaveLength(2)
  })

  it('gives up unfinished after the most calls one click may make', async () => {
    await answer(() => ({ body: { site: { state: 'building' } } }))

    const end = await finish(mountCall().call(TEST_ROUTES.publish, {}, UNTIL, () => undefined))

    expect(end).toMatchObject({ finished: false, calls: PLUGIN_REPEAT_MAX_CALLS, result: { ok: true } })
    expect(stub.requests).toHaveLength(PLUGIN_REPEAT_MAX_CALLS)
  })

  it('ends the pause at once and calls no more when the block leaves the page', async () => {
    await answer(() => ({ body: { site: { state: 'building' } } }))
    const { wrapper, call } = mountCall()
    const onStep = vi.fn()
    const work = call(TEST_ROUTES.publish, {}, UNTIL, onStep)
    await until(() => onStep.mock.calls.length === 1, 'the first step was told')

    wrapper.unmount()

    // Without moving the clock: the pause does not have to run out.
    await expect(work).resolves.toMatchObject({ finished: false, calls: 1 })
    vi.advanceTimersByTime(PLUGIN_REPEAT_PAUSE_MS * 3)
    await settle()
    expect(stub.requests).toHaveLength(1)
  })
})
