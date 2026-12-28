<template>
  <UiStack :gap="workspace ? 'sm' : 'lg'" data-testid="plugin-view">
    <PluginBlocks :blocks="view.blocks" />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginView: renders a plugin view document (schema 1), block by block, with the host's own components.
 *
 * It owns the view's context for the blocks below it: the plugin id, the values a route's `{param}` segments are
 * filled from (the page's path parameters or the slot's verified context), the origins a link may open, the
 * refresh signals an action or a form sends to other blocks, how a row or an action opens another page of
 * the plugin, and the follow-ups it keeps running until the view is left. A block names a route by
 * `{ method, path }` exactly as the manifest declares it; the host checked every such reference at install, and the
 * server checks the caller again on every call, so nothing here decides who may call what.
 */
import { providePluginSelection } from '~/composables/usePluginSelection'
import { providePluginEmbedded, providePluginIcon, providePluginView } from '~/composables/usePluginView'
import { clientPluginPagePath } from '~/constants/clientRoutes'
import type { PluginPageLink } from '~/types/pluginblock'
import { usePluginsStore } from '~/stores/plugins'
import type { PluginView } from '~/types/pluginview'
import { fillPluginPath, pluginLinkParams } from '~/utils/plugins'

/** Props of PluginView. */
interface Props {
  /** The plugin id. */
  pluginId: string
  /** The view document. */
  view: PluginView
  /** The values route and page parameters are filled from, by parameter name. */
  values: Record<string, string>
  /** The only origins an absolute link may open; an empty list allows host-relative links only. */
  externalOrigins?: string[]
  /** The exact origins a preview block may frame, from the page's answer; a slot has none. */
  frameOrigins?: string[]
  /** The plugin's version when it ships an icon, null when it ships none. */
  iconVersion?: string | null
  /** Whether the view sits inside a host page (a slot widget) instead of being a plugin page of its own; its header is then compact. */
  embedded?: boolean
  /** Whether the view fills a workspace page, whose bars and panes stand close together. */
  workspace?: boolean
  /** Told of each block's first read as it starts, so a slot widget can tell a slow widget from a ready one. */
  track?: (read: Promise<void>) => void
}

/** The props. */
const props = withDefaults(defineProps<Props>(), {
  externalOrigins: () => [],
  frameOrigins: () => [],
  iconVersion: null,
  embedded: false,
  workspace: false,
  track: undefined,
})

/** The plugin store: the index's pages a link may open. */
const store = usePluginsStore()

/** Prefixes a path with the reader's language, so opening a plugin page keeps it. */
const localePath = useLocalePath()

/** How many times each block id was asked to read again; a block watches its own count. */
const refreshes = ref<Record<string, number>>({})

/**
 * Asks the blocks with these ids to read again.
 *
 * @param ids - The block ids.
 * @returns Nothing.
 */
const refresh = (ids: string[]): void => {
  const next = { ...refreshes.value }
  for (const id of ids) {
    next[id] = (next[id] ?? 0) + 1
  }
  refreshes.value = next
}

/** The follow-ups running in this view: the function that ends each, by the id of the block that started it. */
const watches = new Map<string, () => void>()

/**
 * Takes a follow-up into the view's keeping. The view, not the block that started the work, decides how long it
 * runs: a publish button hides itself the moment the publish it started has made it pointless, and the watch that is
 * still reading the result must not go with it. An earlier watch of the same block ends, so two clicks never run two.
 *
 * @param key - The starting block's id.
 * @param stop - Ends the watch.
 * @returns Lets go of the watch once it ended on its own.
 */
const adopt = (key: string, stop: () => void): (() => void) => {
  watches.get(key)?.()
  watches.set(key, stop)
  return () => {
    // A later watch under the same key is not this one's to drop.
    if (watches.get(key) === stop) {
      watches.delete(key)
    }
  }
}

onUnmounted(() => {
  for (const stop of watches.values()) {
    stop()
  }
  watches.clear()
})

/**
 * Opens a page of the plugin, its parameters read from a row or a reply.
 *
 * The page must be one the index offered the reader, and every `{param}` of its path must be filled; otherwise
 * nothing happens, so a view can never send the reader to an address it composed itself.
 *
 * @param link - The page link.
 * @param row - The row or reply its parameters are read from.
 * @returns Nothing.
 */
const open = (link: PluginPageLink, row: unknown): void => {
  const page = store.pages.find(candidate => candidate.pluginId === props.pluginId && candidate.id === link.page)
  const values = pluginLinkParams(link, row)
  if (!page || !values) {
    return
  }
  const path = fillPluginPath(page.path, values)
  if (path !== null) {
    void navigateTo(localePath(clientPluginPagePath(props.pluginId, path)))
  }
}

providePluginSelection(props.pluginId, props.values)

providePluginEmbedded(props.embedded)

providePluginIcon(props.iconVersion ? store.iconUrl(props.pluginId, props.iconVersion) : undefined)

providePluginView({
  pluginId: props.pluginId,
  values: props.values,
  externalOrigins: props.externalOrigins,
  frameOrigins: props.frameOrigins,
  refreshes,
  refresh,
  open,
  adopt,
  track: (read: Promise<void>): void => {
    props.track?.(read)
  },
})
</script>
