/**
 * The key a compact plugin header provides to the blocks it lines up, so its primary action can be drawn as the page's
 * one decisive action. It is the header's own signal between two plugin components, not view data.
 *
 * @module components/plugin/compactHeader
 */
import type { InjectionKey } from 'vue'

/** Provided as `true` by a compact PluginHeaderBlock to its actions. */
export const PLUGIN_COMPACT_HEADER_KEY: InjectionKey<boolean> = Symbol('plugin-compact-header')
