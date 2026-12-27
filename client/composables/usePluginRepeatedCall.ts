/**
 * The call behind an action or a form's submit, sent once, or again and again while its `repeatUntil` does not hold yet.
 *
 * @module composables/usePluginRepeatedCall
 */

import { onScopeDispose } from 'vue'
import { usePluginView } from '~/composables/usePluginView'
import { PLUGIN_REPEAT_MAX_CALLS, PLUGIN_REPEAT_PAUSE_MS } from '~/constants/pluginRepeat'
import { usePluginsStore } from '~/stores/plugins'
import type { PluginCallResult } from '~/types/plugincallresult'
import type { PluginRepeatUntil } from '~/types/pluginrepeatuntil'
import type { PluginViewRoute } from '~/types/pluginviewroute'
import { pluginFieldEquals } from '~/utils/plugins'

/** The end of a repeated call. */
export interface PluginRepeatedCallEnd {
  /** The last answer. */
  result: PluginCallResult
  /** Whether the work is over: the call succeeded and, with a `repeatUntil`, its field reached one of the values. */
  finished: boolean
  /** How many calls were made. */
  calls: number
}

/**
 * Sends a call.
 *
 * @param route - The route called.
 * @param body - The body, the same one every time.
 * @param repeatUntil - What ends the repetition; undefined sends one call.
 * @param onStep - Told of each answer after which another call follows.
 * @returns The end of the work.
 */
export type PluginRepeatedCall = (
  route: PluginViewRoute,
  body: Record<string, unknown>,
  repeatUntil: PluginRepeatUntil | undefined,
  onStep: (result: PluginCallResult) => void,
) => Promise<PluginRepeatedCallEnd>

/**
 * Prepares the calls of one block. A call is sent again only after the one before it answered, so two never run at once;
 * a refusal, {@link PLUGIN_REPEAT_MAX_CALLS} calls or the block leaving the page end the repetition. The steps done until
 * then stay done: the plugin's route is one that goes on from where it stopped.
 *
 * @returns Sends a call.
 */
export const usePluginRepeatedCall = (): PluginRepeatedCall => {
  const context = usePluginView()
  const store = usePluginsStore()

  /** Whether the block has left the page. */
  let left = false
  /** Ends the pause before the next call at once; undefined while there is none. */
  let endPause: (() => void) | undefined

  onScopeDispose(() => {
    left = true
    endPause?.()
  })

  /**
   * Waits before the next call, or until the block leaves the page.
   *
   * @returns Resolves when the pause is over.
   */
  const pause = (): Promise<void> => new Promise((resolve) => {
    const timer = setTimeout(resolve, PLUGIN_REPEAT_PAUSE_MS)
    /**
     * Ends the pause at once.
     *
     * @returns Nothing.
     */
    endPause = (): void => {
      clearTimeout(timer)
      resolve()
    }
  })

  /**
   * Sends the call until its work is over.
   *
   * @param route - The route called.
   * @param body - The body, the same one every time.
   * @param repeatUntil - What ends the repetition; undefined sends one call.
   * @param onStep - Told of each answer after which another call follows.
   * @returns The end of the work.
   */
  const call: PluginRepeatedCall = async (route, body, repeatUntil, onStep) => {
    for (let calls = 1; ; calls += 1) {
      const result = await store.callRoute(context.pluginId, route, context.values, body)
      const finished = result.ok && (!repeatUntil || pluginFieldEquals(result.data, repeatUntil.field, repeatUntil.equals))
      if (finished || !result.ok || left || calls >= PLUGIN_REPEAT_MAX_CALLS) {
        return { result, finished, calls }
      }
      onStep(result)
      await pause()
      endPause = undefined
      if (left) {
        return { result, finished, calls }
      }
    }
  }

  return call
}
