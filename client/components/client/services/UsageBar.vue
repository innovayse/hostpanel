<template>
  <UiCard
    padding="md"
    class="usage-tile group relative flex h-full flex-col gap-3 overflow-hidden transition duration-base ease-out hover:-translate-y-0.5 hover:border-rd-line-strong hover:shadow-[var(--rd-shadow-2)]"
    data-testid="usage-bar"
  >
    <UiBlock as="span" class="pointer-events-none absolute -right-10 -top-10 h-28 w-28 rounded-full bg-rd-accent/10 blur-2xl transition-opacity duration-slow group-hover:opacity-100" aria-hidden="true" />
    <UiStack direction="row" align="center" justify="between" gap="sm">
      <UiText :as="UiTextTag.Span" size="xs" weight="semibold" tone="subtle" class="uppercase tracking-normal sm:tracking-wider">{{ label }}</UiText>
      <UiBlock as="span" :class="['rounded-pill px-2 py-0.5 text-xs font-medium', nearlyFull ? 'bg-rd-bad/12 text-rd-bad' : 'bg-rd-surface-2 text-rd-muted']">
        {{ usageText }}
      </UiBlock>
    </UiStack>
    <UiText :as="UiTextTag.Span" weight="bold" class="font-display text-xl sm:text-3xl tracking-tight" data-testid="usage-bar-percent">
      <UiCountUp :value="Math.round(percent)" :decimals="0" :suffix="percentSuffix" />
    </UiText>
    <UiBlock class="usage-meter relative mt-auto">
      <UiProgress :value="percent" :label="label" :tone="nearlyFull ? 'danger' : tone" :value-text="usageText" />
      <UiBlock as="span" class="usage-sheen pointer-events-none absolute inset-y-0 left-0 w-1/4 rounded-full" aria-hidden="true" />
    </UiBlock>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * UsageBar. One quota of a hosting service (disk or bandwidth) as a metric tile: its name, "used / allowance" in a pill
 * (red once the quota is nearly used), the share used in large figures that count up when the tile comes into view, and
 * a bar that grows from nothing with a soft sheen passing over it. The bar is drawn at its real value from the server
 * markup on, so a reader never hears an empty bar; the motion is CSS only and stops when the reader asks for less.
 */
import { computed } from 'vue'
import type { UiTone } from '~/utils/ui/enums'
import { usagePercent } from '~/utils/serviceUsage'
import { UiTextTag } from '~/utils/ui/enums'

/** Share from which the tile warns, in percent. */
const NEARLY_FULL_FROM = 90

/** Translates a key in the active language, and names it. */
const { t, locale } = useI18n()

/** Props of UsageBar. */
interface Props {
  /** What is measured, for example "Disk". */
  label: string
  /** Use so far, in megabytes. */
  usedMb: number
  /** The allowance, in megabytes; positive (an unlimited quota draws no bar). */
  limitMb: number
  /** Colour of the bar. */
  tone?: `${UiTone}`
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  tone: 'primary',
})

/** The "used / allowance" line, shown beside the label and given to the bar as its value text. */
const usageText = computed(() => t('client.services.usageOf', { used: props.usedMb, limit: props.limitMb }))

/** The share used, 0 to 100. */
const percent = computed(() => usagePercent(props.usedMb, props.limitMb))

/** Whether the quota is nearly used. */
const nearlyFull = computed(() => percent.value >= NEARLY_FULL_FROM)

/** What the reader's locale writes after a whole percentage (" %" in some languages, "%" in others). */
const percentSuffix = computed(() => {
  const parts = new Intl.NumberFormat(locale.value, { style: 'percent' }).formatToParts(0.01)
  return parts.filter(part => part.type === 'percentSign' || part.type === 'literal').map(part => part.value).join('')
})
</script>

<style scoped>
.usage-meter :deep([data-testid='ui-progress-bar']) {
  transform-box: fill-box;
  transform-origin: left center;
  animation: rd-grow-x 1.2s cubic-bezier(0.2, 0.8, 0.2, 1) 0.2s both;
}

.usage-sheen {
  background: linear-gradient(90deg, transparent, color-mix(in srgb, white 45%, transparent), transparent);
  transform: translateX(-120%);
  animation: usage-sheen 3.2s ease-in-out 1.6s infinite;
}

@keyframes usage-sheen {
  0% {
    transform: translateX(-120%);
  }

  55%,
  100% {
    transform: translateX(420%);
  }
}

@media (prefers-reduced-motion: reduce) {
  .usage-meter :deep([data-testid='ui-progress-bar']),
  .usage-sheen {
    animation: none;
  }
}
</style>
