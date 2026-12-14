<template>
  <div class="rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface shadow-[var(--rd-shadow-1)] overflow-hidden" data-testid="ui-nav-group">
    <div class="px-4 py-2.5 border-b border-rd-line flex items-center gap-2">
      <component :is="icon" v-if="icon" :size="13" :stroke-width="2" class="text-rd-faint" />
      <span class="text-xs font-semibold text-rd-faint uppercase tracking-normal sm:tracking-wide">{{ title }}</span>
    </div>
    <nav class="p-1" :aria-label="title">
      <slot />
    </nav>
  </div>
</template>

<script setup lang="ts">
/**
 * UiNavGroup: a titled panel of UiNavItem entries (the side menu of a detail page).
 */
import type { Component } from 'vue'

/** Props of UiNavGroup. */
interface Props {
  /** Heading of the group; also the accessible name of its menu. */
  title: string
  /** A lucide icon component shown before the heading. */
  icon?: Component
}

withDefaults(defineProps<Props>(), {
  icon: undefined,
})
</script>
