<template>
  <span class="flex h-8 min-w-40 flex-1 items-center gap-2 rounded-control border border-border bg-surface-card px-3" :title="address" :aria-label="label">
    <Lock v-if="secure" :size="14" :stroke-width="2" class="shrink-0 text-status-green" aria-hidden="true" />
    <Globe v-else :size="14" :stroke-width="2" class="shrink-0 text-text-muted" aria-hidden="true" />
    <span class="min-w-0 truncate font-mono text-xs text-text-secondary">{{ address }}</span>
  </span>
</template>

<script setup lang="ts">
/**
 * UiAddressBar: the address of a previewed page, read-only, in a browser-like bar: a lock for an https address, a globe
 * otherwise, and the address in monospace, cut with an ellipsis when it is long (its full text is the tooltip).
 */
import { Globe, Lock } from 'lucide-vue-next'

/** Props of UiAddressBar. */
interface Props {
  /** The address shown. */
  address: string
  /** Whether the address is served over https. */
  secure?: boolean
  /** Accessible name of the bar. */
  label?: string
}

withDefaults(defineProps<Props>(), {
  secure: false,
  label: undefined,
})
</script>
