<template>
  <UiBlock v-if="loading" class="space-y-2" aria-hidden="true" data-testid="plugin-progress-loading">
    <UiSkeleton shape="line" class="w-1/3" />
    <UiSkeleton shape="block" class="h-2.5" />
  </UiBlock>
  <UiText v-else-if="error" size="sm" tone="danger" class="flex items-center gap-1.5" data-testid="plugin-progress-error">
    <AlertCircle :size="14" class="shrink-0" aria-hidden="true" />{{ error }}
  </UiText>
  <UiCard v-else padding="none" class="plugin-progress px-4 py-3">
    <UiBlock class="mb-2 flex items-baseline justify-between gap-3">
      <UiText :as="UiTextTag.Span" size="sm" weight="medium" class="min-w-0 truncate">{{ block.label }}</UiText>
      <UiText :as="UiTextTag.Span" size="sm" weight="semibold" :class="['shrink-0 tabular-nums', complete ? 'text-status-green' : 'text-text-accent']" aria-hidden="true">{{ rounded }}%</UiText>
    </UiBlock>
    <!-- The bar is the kit's; the moving sheen over it says the work goes on until it is full. -->
    <UiBlock class="relative">
      <UiProgress :value="percent" :label="block.label" :tone="complete ? UiTone.Success : UiTone.Primary" class="!h-2.5" data-testid="plugin-progress" />
      <UiBlock v-if="!complete && percent > 0" as="span" class="plugin-progress-sheen pointer-events-none absolute inset-0 overflow-hidden rounded-full" aria-hidden="true" />
    </UiBlock>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * PluginProgressBlock: a progress bar, its value written in the view or read from a GET route, shown as a share
 * of `max` (100 when absent or not positive) and clamped to 0..100, so a plugin cannot draw past the bar.
 *
 * It is drawn as a small card: the label and the percentage over a thick bar, with a light sweeping over it while it is not
 * full; a full bar turns green. While the value is read a ghost bar shimmers; a failed read shows the sentence in red.
 */
import { AlertCircle } from 'lucide-vue-next'
import { usePluginSource } from '~/composables/usePluginView'
import type { PluginProgressBlock } from '~/types/pluginblock'
import { UiTextTag, UiTone } from '~/utils/ui/enums'

/** Props of PluginProgressBlock. */
interface Props {
  /** The block. */
  block: PluginProgressBlock
}

/** The props. */
const props = defineProps<Props>()

/** The largest value when the view gives none. */
const DEFAULT_MAX = 100

/** The full bar, in percent. */
const FULL = 100

/** The source read, when the block names one. */
const { value, loading, error } = usePluginSource(() => props.block.source, () => props.block.id)

/** The value as a percentage, 0 to 100; 0 for anything that is not a finite number. */
const percent = computed(() => {
  const raw = props.block.source ? value.value : props.block.value
  const number = typeof raw === 'number' ? raw : typeof raw === 'string' && raw.trim() !== '' ? Number(raw) : Number.NaN
  const max = props.block.max !== undefined && props.block.max > 0 ? props.block.max : DEFAULT_MAX
  return Number.isFinite(number) ? Math.min(FULL, Math.max(0, (number / max) * FULL)) : 0
})

/** The percentage as the reader sees it. */
const rounded = computed(() => Math.round(percent.value))

/** Whether the bar is full. */
const complete = computed(() => rounded.value >= FULL)
</script>

<style scoped>
.plugin-progress {
  animation: plugin-progress-in 0.45s var(--ease-out) both;
}

.plugin-progress-sheen::after {
  content: "";
  position: absolute;
  inset: 0;
  background: linear-gradient(90deg, transparent, color-mix(in srgb, white 35%, transparent), transparent);
  transform: translateX(-100%);
  animation: plugin-progress-sheen 1.8s ease-in-out infinite;
}

@keyframes plugin-progress-in {
  from {
    opacity: 0;
    transform: translateY(6px);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@keyframes plugin-progress-sheen {
  to {
    transform: translateX(100%);
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-progress,
  .plugin-progress-sheen::after {
    animation: none;
  }
}
</style>
