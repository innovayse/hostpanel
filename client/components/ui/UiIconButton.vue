<template>
  <button
    :type="type"
    :aria-label="label"
    :title="title ?? label"
    :disabled="disabled"
    :data-testid="testid"
    :class="classes"
  >
    <component :is="icon" v-if="icon" :size="iconSize" :stroke-width="2" />
    <slot />
  </button>
</template>

<script setup lang="ts">
/**
 * UiIconButton: a square button that holds only an icon.
 *
 * `label` is required because an icon alone tells a screen reader nothing; it becomes the
 * `aria-label` (and the tooltip unless `title` says otherwise). The icon is a lucide component
 * passed as `icon`, or any content in the default slot.
 */
import { computed } from 'vue'
import type { Component } from 'vue'
import { UiButtonType, UiIconButtonVariant, UiSize } from '~/utils/ui/enums'
import { FOCUS_RING } from '~/utils/ui/tones'

/** Props of UiIconButton. */
interface Props {
  /** Accessible name; required. */
  label: string
  /** A lucide icon component. */
  icon?: Component
  /** Tooltip text; defaults to `label`. */
  title?: string
  /** Look of the button. */
  variant?: `${UiIconButtonVariant}`
  /** Size step. */
  size?: `${UiSize}`
  /** Native button type. */
  type?: `${UiButtonType}`
  /** Disables the button. */
  disabled?: boolean
  /** `data-testid` of the button. */
  testid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  icon: undefined,
  title: undefined,
  variant: UiIconButtonVariant.Subtle,
  size: UiSize.Md,
  type: UiButtonType.Button,
  disabled: false,
  testid: undefined,
})

/** Frame and colours per variant. */
const VARIANT_CLASSES: Record<UiIconButtonVariant, string> = {
  [UiIconButtonVariant.Subtle]: 'border-rd-line bg-rd-surface-2 text-rd-faint hover:text-rd-text hover:border-rd-accent-edge',
  [UiIconButtonVariant.Ghost]: 'border-transparent text-rd-faint hover:bg-rd-surface-2 hover:text-rd-text',
  [UiIconButtonVariant.Primary]: 'border-transparent bg-rd-accent text-on-brand hover:bg-rd-accent-ink',
  [UiIconButtonVariant.Danger]: 'border-transparent text-rd-bad hover:bg-rd-bad/12',
  [UiIconButtonVariant.Bare]: '',
}

/** Square dimensions per size; the small and medium steps are 44px on a phone so a finger has a target. */
const SIZE_CLASSES: Record<UiSize, string> = {
  [UiSize.Sm]: 'w-11 h-11 sm:w-8 sm:h-8',
  [UiSize.Md]: 'w-11 h-11 sm:w-9 sm:h-9',
  [UiSize.Lg]: 'w-11 h-11 sm:w-10 sm:h-10',
}

/** Icon pixel size per size step. */
const ICON_SIZES: Record<UiSize, number> = {
  [UiSize.Sm]: 16,
  [UiSize.Md]: 18,
  [UiSize.Lg]: 20,
}

/** Pixel size of the icon. */
const iconSize = computed(() => ICON_SIZES[props.size as UiSize])

/** Class list of the button. */
const classes = computed(() => [
  'inline-flex items-center justify-center rounded-[var(--rd-r)] border transition-all duration-200 ease-[var(--rd-ease)] disabled:opacity-50 disabled:cursor-not-allowed',
  FOCUS_RING,
  VARIANT_CLASSES[props.variant as UiIconButtonVariant],
  SIZE_CLASSES[props.size as UiSize],
].join(' '))
</script>
