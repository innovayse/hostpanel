<template>
  <UiStack gap="md" :class="inPane ? 'flex-1 md:min-h-0' : ''" data-testid="plugin-tabs">
    <!-- The tabs ask for the width of all their titles, so the actions move to a line of their own before a tab is hidden. -->
    <UiStack direction="row" gap="sm" align="center" wrap data-testid="plugin-tabs-row">
      <UiTabs v-model="active" :tabs="tabs" class="grow basis-[max-content]" />
      <UiStack v-if="block.actions?.length" direction="row" gap="sm" justify="end" wrap class="ml-auto max-w-full" data-testid="plugin-tabs-actions">
        <PluginActionBlock v-for="(action, position) in block.actions" :key="`${position}-${action.label}`" :block="action" />
      </UiStack>
    </UiStack>
    <!-- Keyed by the open tab, so each switch fades the new tab's blocks in. -->
    <UiStack :key="active" gap="md" :class="['plugin-tab-panel', inPane ? 'flex-1 md:min-h-0' : '']" data-testid="plugin-tab-panel">
      <PluginBlocks :blocks="openBlocks" :scope="`${active}:`" />
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginTabsBlock: tabs, each holding blocks. Only the open tab's blocks are rendered, so a closed tab reads no
 * route; opening it mounts its blocks, which read then. The optional `actions` sit on the tab row, whichever tab is open,
 * and drop below it when the row is too narrow for every tab.
 * In a split pane the tabs pass the pane's height on, so a chat in a tab keeps its composer in view. The open tab's
 * blocks fade and rise in on every switch.
 */
import PluginActionBlock from '~/components/plugin/ActionBlock.vue'
import { usePluginPane } from '~/composables/usePluginView'
import type { PluginTabsBlock } from '~/types/pluginblock'

/** Props of PluginTabsBlock. */
interface Props {
  /** The block. */
  block: PluginTabsBlock
}

/** The props. */
const props = defineProps<Props>()

/** Whether the tabs sit in a split pane, which gives them their height on a wide screen. */
const inPane = usePluginPane()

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
    transform: translateY(6px);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-tab-panel {
    animation: none;
  }
}
</style>
