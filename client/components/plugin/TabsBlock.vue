<template>
  <UiStack :gap="inPane ? 'sm' : 'md'" :class="inPane ? 'flex-1 md:min-h-0' : ''" data-testid="plugin-tabs">
    <!-- The tabs ask for the width of all their titles, so the actions move to a line of their own before a tab is hidden. -->
    <UiStack v-if="!inPane" direction="row" gap="sm" align="center" wrap data-testid="plugin-tabs-row">
      <UiTabs v-model="active" :tabs="tabs" class="grow basis-[max-content]" />
      <UiStack v-if="block.actions?.length" direction="row" gap="sm" justify="end" wrap class="ml-auto max-w-full" data-testid="plugin-tabs-actions">
        <PluginActionBlock v-for="(action, position) in block.actions" :key="`${position}-${action.label}`" :block="action" />
      </UiStack>
    </UiStack>
    <!-- A pane is narrow: one low line, the tabs scrolling sideways and the actions behind one button. -->
    <UiStack v-else direction="row" gap="xs" align="center" class="shrink-0" data-testid="plugin-tabs-row">
      <UiTabs v-model="active" :tabs="tabs" dense class="flex-1" />
      <PluginActionMenu v-if="block.actions?.length" :actions="block.actions" class="shrink-0" @message="message = $event" />
    </UiStack>
    <UiText v-if="message?.text" :key="message.text" size="xs" :tone="message.failed ? 'danger' : 'success'" data-testid="plugin-tabs-message">{{ message.text }}</UiText>
    <!-- Keyed by the open tab, so each switch fades the new tab's blocks in and starts at the top. -->
    <UiStack :key="active" gap="md" :class="['plugin-tab-panel', inPane ? PANE_PANEL_CLASSES : '']" data-testid="plugin-tab-panel">
      <PluginBlocks :blocks="openBlocks" :scope="`${active}:`" />
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginTabsBlock: tabs, each holding blocks. Only the open tab's blocks are rendered, so a closed tab reads no
 * route; opening it mounts its blocks, which read then. The optional `actions` sit on the tab row, whichever tab is open,
 * and drop below it when the row is too narrow for every tab.
 * In a split pane the tabs take the pane's height and the open tab scrolls under them: its blocks keep their own height
 * instead of being squeezed into the pane's, and only a chat takes what is left, so its composer stays in view. There the
 * actions sit in a menu at the end of the tab line, and their sentence shows under it. The open tab's blocks fade in on
 * every switch; they do not move, since a moving block would make the pane scroll for a moment.
 */
import PluginActionBlock from '~/components/plugin/ActionBlock.vue'
import PluginActionMenu from '~/components/plugin/ActionMenu.vue'
import { usePluginPane } from '~/composables/usePluginView'
import type { PluginActionMessage } from '~/composables/usePluginView'
import type { PluginTabsBlock } from '~/types/pluginblock'

/** Props of PluginTabsBlock. */
interface Props {
  /** The block. */
  block: PluginTabsBlock
}

/**
 * The open tab in a pane: on a wide screen it scrolls inside the pane's height, blocks at their own height and a chat in
 * what is left; on a phone it keeps a floor, so a switch to a short or a loading tab does not make the page jump.
 */
const PANE_PANEL_CLASSES = 'min-h-[60dvh] flex-1 [scrollbar-width:thin] md:min-h-0 md:overflow-y-auto md:overflow-x-hidden [&>*]:shrink-0 [&>[data-testid=plugin-chat]]:shrink'

/** The props. */
const props = defineProps<Props>()

/** Whether the tabs sit in a split pane, which gives them their height on a wide screen. */
const inPane = usePluginPane()

/** The last sentence an action of the menu answered with; null until one has. */
const message = ref<PluginActionMessage | null>(null)

/** The open tab's id; the first tab to begin with. */
const active = ref(props.block.tabs[0]?.id ?? '')

/** The tabs as the kit draws them; the titles are text. */
const tabs = computed(() => props.block.tabs.map(tab => ({ value: tab.id, label: tab.title })))

/** The open tab's blocks; the tab id scopes their keys, so switching tabs mounts fresh blocks. */
const openBlocks = computed(() => props.block.tabs.find(tab => tab.id === active.value)?.blocks ?? [])
</script>

<style scoped>
.plugin-tab-panel {
  animation: plugin-tab-in 0.35s var(--ease-out) both;
}

@keyframes plugin-tab-in {
  from {
    opacity: 0;
  }

  to {
    opacity: 1;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-tab-panel {
    animation: none;
  }
}
</style>
