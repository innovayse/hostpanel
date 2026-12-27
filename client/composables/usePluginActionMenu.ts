/**
 * The link between a menu of plugin actions and the actions inside it. An action hides itself by its own `visibleWhen`
 * and runs on after the menu has closed, so the menu cannot know from the view document whether it has anything to offer
 * or is still at work: each action drawn in it says so.
 *
 * @module composables/usePluginActionMenu
 */

import type { ComputedRef, InjectionKey, Ref } from 'vue'

/** What a menu keeps about the actions drawn in it. */
interface PluginActionMenuContext {
  /** The actions on show, each with whether its call runs. */
  items: Ref<ReadonlyMap<symbol, boolean>>
}

/** The state of a menu, for the component that draws its trigger. */
export interface PluginActionMenuState {
  /** Whether at least one action shows, so the menu has something to open. */
  hasItems: ComputedRef<boolean>
  /** Whether the call of one of its actions runs. */
  running: ComputedRef<boolean>
}

/** The injection key of the menu around an action. */
const PLUGIN_ACTION_MENU_KEY: InjectionKey<PluginActionMenuContext> = Symbol('plugin-action-menu')

/**
 * Makes the calling component a menu for the actions below it.
 *
 * @returns Whether the menu has anything to offer and whether one of its actions runs.
 */
export const providePluginActionMenu = (): PluginActionMenuState => {
  /** The actions on show; replaced as a whole on every change. */
  const items = shallowRef<ReadonlyMap<symbol, boolean>>(new Map())
  provide(PLUGIN_ACTION_MENU_KEY, { items })
  return {
    hasItems: computed(() => items.value.size > 0),
    running: computed(() => [...items.value.values()].includes(true)),
  }
}

/**
 * Joins the menu around the calling action, if there is one, for as long as the action is on the page.
 *
 * @param running - Whether the action's call runs.
 * @returns True when the action is a row of a menu.
 */
export const usePluginActionMenuItem = (running: Ref<boolean>): boolean => {
  const menu = inject(PLUGIN_ACTION_MENU_KEY, null)
  if (!menu) {
    return false
  }
  /** This action in the menu's list. */
  const key = Symbol('plugin-action')
  onMounted(() => {
    menu.items.value = new Map(menu.items.value).set(key, running.value)
  })
  watch(running, (value) => {
    menu.items.value = new Map(menu.items.value).set(key, value)
  })
  onUnmounted(() => {
    const next = new Map(menu.items.value)
    next.delete(key)
    menu.items.value = next
  })
  return true
}
