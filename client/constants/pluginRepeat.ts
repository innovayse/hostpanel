/**
 * The bounds of a repeated plugin call (`repeatUntil` of an action or a form's submit). They belong to the host, never to
 * the plugin: a view names the field that ends the work, and the host decides how often and how many times it calls, so no
 * plugin can keep a reader's panel calling for ever.
 *
 * @module constants/pluginRepeat
 */

/** The most calls one click makes before it gives up; one call lasts up to the host's own time limit for a plugin route. */
export const PLUGIN_REPEAT_MAX_CALLS = 20

/** The pause between an answer and the next call, in milliseconds, so a route that answers at once is not hammered. */
export const PLUGIN_REPEAT_PAUSE_MS = 1000
