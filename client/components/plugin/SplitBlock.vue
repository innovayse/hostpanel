<template>
  <UiGrid
    cols="1"
    gap="sm"
    class="flex-1 md:min-h-0 md:grid-cols-[340px_minmax(0,1fr)] md:grid-rows-[minmax(0,1fr)] lg:grid-cols-[minmax(340px,420px)_minmax(0,1fr)]"
    data-testid="plugin-split"
  >
    <UiStack
      v-for="(pane, position) in block.panes"
      :key="position"
      gap="none"
      class="plugin-split-pane min-w-0 md:min-h-0 md:overflow-y-auto"
      :data-testid="`plugin-split-pane-${position}`"
    >
      <UiStack gap="md" class="md:h-full">
        <PluginBlocks :blocks="pane.blocks" :scope="`${position}:`" />
      </UiStack>
    </UiStack>
  </UiGrid>
</template>

<script setup lang="ts">
/**
 * PluginSplitBlock: two panes side by side, the conversation's width bounded and the other pane taking the rest;
 * stacked on a phone, the first pane on top. Each pane scrolls on its own on a wide screen,
 * unless the block inside it takes the height and scrolls itself, as tabs do.
 *
 * The row is bounded to the block's height and a pane's content to the pane's: with an open-ended row a tall conversation
 * would stretch the pane instead of scrolling inside it, and its composer would leave the screen.
 *
 * The panes rise into place one after the other, the second a beat later. Motion is off for readers who ask for less.
 */
import { providePluginPane } from '~/composables/usePluginView'
import type { PluginSplitBlock } from '~/types/pluginblock'

/** Props of PluginSplitBlock. */
interface Props {
  /** The block. */
  block: PluginSplitBlock
}

/** The props, read in the template. */
defineProps<Props>()

providePluginPane()
</script>

<style scoped>
.plugin-split-pane {
  animation: plugin-split-in 0.5s var(--ease-out) both;
}

.plugin-split-pane:nth-child(2) {
  animation-delay: 0.08s;
}

@keyframes plugin-split-in {
  from {
    opacity: 0;
    transform: translateY(8px);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-split-pane {
    animation: none;
  }
}
</style>
