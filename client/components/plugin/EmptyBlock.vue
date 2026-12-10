<template>
  <UiCard tone="bare" padding="none" class="plugin-empty relative overflow-hidden border-dashed border-border-strong bg-surface-card" data-testid="plugin-empty">
    <!-- A quiet dot grid and a soft brand glow behind the icon, so an empty place still looks designed. -->
    <UiBlock as="span" class="pointer-events-none absolute inset-0 opacity-60 [background-image:radial-gradient(var(--border-strong)_1px,transparent_1px)] [background-size:20px_20px] [mask-image:radial-gradient(ellipse_at_center,black,transparent_70%)]" aria-hidden="true" />
    <UiBlock as="span" class="pointer-events-none absolute left-1/2 top-8 size-32 -translate-x-1/2 rounded-full bg-primary-500/15 blur-3xl" aria-hidden="true" />
    <UiEmptyState :icon="Inbox" :title="block.title" :description="block.text" class="relative" />
  </UiCard>
</template>

<script setup lang="ts">
/**
 * PluginEmptyBlock. A plugin's empty state: a title and an optional sentence, both shown as text, under an icon on a
 * dashed panel with a faint dot grid and a soft brand glow, rising into place.
 */
import { Inbox } from 'lucide-vue-next'
import type { PluginEmptyBlock } from '~/types/pluginblock'

/** Props of PluginEmptyBlock. */
interface Props {
  /** The block. */
  block: PluginEmptyBlock
}

defineProps<Props>()
</script>

<style scoped>
.plugin-empty {
  animation: plugin-empty-block-in 0.5s var(--ease-out) both;
}

@keyframes plugin-empty-block-in {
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
  .plugin-empty {
    animation: none;
  }
}
</style>
