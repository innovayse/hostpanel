<template>
  <UiCard tone="bare" :padding="padding" :class="classes">
    <slot />
  </UiCard>
</template>

<script setup lang="ts">
/**
 * ClassicCard. The classic template's card on the redesigned surface: the `rd-card` surface,
 * hairline, large radius and resting depth. With `hover` it lifts (`rd-lift`) and shows the soft
 * spotlight (`rd-spot`). It wraps the kit's bare `UiCard`, which keeps the border width and padding
 * and leaves every colour to the caller.
 */
import { computed } from 'vue'
import { UiCardPadding } from '~/utils/ui/enums'

/** Props of ClassicCard. */
interface Props {
  /** Inner padding step of the card. */
  padding?: `${UiCardPadding}`
  /** Lifts the card and lights the spotlight on hover. */
  hover?: boolean
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  padding: UiCardPadding.Lg,
  hover: false,
})

/** Class list of the card. */
const classes = computed(() => [
  'rd-card',
  props.hover ? 'rd-lift rd-spot' : '',
].filter(Boolean).join(' '))
</script>
