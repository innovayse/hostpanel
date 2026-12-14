<template>
  <div :class="frameClasses" :data-testid="testid">
    <!-- The coloured bar on the leading edge carries the meaning at a glance; the tile repeats it for colour-blind readers through its icon. -->
    <span :class="edgeClasses" aria-hidden="true" />
    <span :class="tileClasses" aria-hidden="true">
      <component :is="icon" :size="18" :stroke-width="2" />
    </span>
    <div class="min-w-0 flex-1">
      <p class="text-sm font-semibold text-rd-text">{{ title }}</p>
      <p v-if="$slots.default" class="mt-0.5 text-sm text-rd-muted"><slot /></p>
      <div v-if="$slots.action" class="mt-3">
        <slot name="action" />
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
/**
 * UiAttentionCard: one thing that needs the reader, with the action that settles it. A card with a coloured bar on its
 * leading edge and a tinted icon tile, a bold title, a short line of why, and an `action` slot for the one button that
 * fixes it. A row of these replaces a stack of banners: each is as tall as its content and sits beside the others.
 *
 * Slots: default (the line under the title), `action` (the button that settles it).
 */
import { computed } from 'vue'
import type { Component } from 'vue'
import { UiTone } from '~/utils/ui/enums'
import { ICON_TONE_CLASSES } from '~/utils/ui/tones'

/** Props of UiAttentionCard. */
interface Props {
  /** What needs attention, in one line. */
  title: string
  /** A lucide icon component for the tile. */
  icon: Component
  /** Meaning of the card; colours the bar and the tile. `primary` draws the brand gradient bar. */
  tone?: `${UiTone}`
  /** `data-testid` of the card. */
  testid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  tone: UiTone.Warning,
  testid: undefined,
})

/** Edge colour per tone; the brand one is the operator's gradient. */
const EDGE_CLASSES: Record<UiTone, string> = {
  [UiTone.Default]: 'bg-rd-line-strong',
  [UiTone.Primary]: 'bg-gradient-brand',
  [UiTone.Secondary]: 'bg-accent-secondary',
  [UiTone.Success]: 'bg-rd-ok',
  [UiTone.Warning]: 'bg-rd-warn',
  [UiTone.Danger]: 'bg-rd-bad',
  [UiTone.Info]: 'bg-rd-info',
}

/** Frame of the card: the kit surface, lifted a little on hover. */
const frameClasses = 'relative flex items-start gap-3.5 overflow-hidden rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface p-4 shadow-[var(--rd-shadow-1)] '
  + 'transition duration-base ease-[var(--rd-ease)] hover:-translate-y-0.5 hover:shadow-[var(--rd-shadow-2)]'

/** The leading edge bar in the tone's colour. */
const edgeClasses = computed(() => `absolute inset-y-0 left-0 w-[3px] ${EDGE_CLASSES[props.tone as UiTone]}`)

/** The icon tile: the brand gradient for `primary`, the tone's tint otherwise. */
const tileClasses = computed(() => {
  const look = props.tone === UiTone.Primary ? 'bg-gradient-brand text-on-brand shadow-glow-primary' : ICON_TONE_CLASSES[props.tone as UiTone]
  return `flex h-10 w-10 shrink-0 items-center justify-center rounded-[var(--rd-r)] ${look}`
})
</script>
