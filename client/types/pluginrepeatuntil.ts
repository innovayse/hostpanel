/**
 * What ends a repeated call (`repeatUntil` of an action or a form's submit), for work a plugin does in steps because one
 * call may last only so long: the panel sends the same call again until this field of the call's own reply strictly equals
 * one of the values. Unlike a `followUp`, which only watches, each call does the next step.
 *
 * @module types/pluginrepeatuntil
 */

import type { PluginConditionValue } from '~/types/pluginviewcondition'

/** The end of a repeated call. */
export interface PluginRepeatUntil {
  /** The dotted path of the field compared, in the reply of the call itself. */
  field: string
  /** The value the field must equal, or a list of values one of which it must equal. */
  equals: PluginConditionValue | readonly PluginConditionValue[]
}
