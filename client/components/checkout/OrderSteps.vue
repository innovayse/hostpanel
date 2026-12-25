<template>
  <UiBlock as="nav" :aria-label="$t('rdCatalog.steps.label')" class="w-full" data-testid="order-steps">
    <UiBlock role="list" class="flex items-center gap-2 sm:gap-3">
      <UiBlock
        v-for="(step, index) in steps"
        :key="step"
        role="listitem"
        class="flex min-w-0 flex-1 items-center gap-2 sm:gap-3 last:flex-none"
        :aria-current="index === current ? 'step' : undefined"
      >
        <UiBlock
          as="span"
          class="grid h-9 w-9 shrink-0 place-items-center rounded-full text-sm font-bold transition-all duration-500"
          :class="dotClass(index)"
        >
          <Check v-if="index < current" :size="16" :stroke-width="3" class="rd-pop" />
          <template v-else>{{ index + 1 }}</template>
        </UiBlock>
        <UiBlock
          as="span"
          class="hidden truncate text-sm font-semibold sm:inline"
          :class="index <= current ? 'text-rd-text' : 'text-rd-faint'"
        >{{ $t(`rdCatalog.steps.${step}`) }}</UiBlock>
        <UiBlock v-if="index < steps.length - 1" as="span" class="rd-meter h-1 min-w-[16px] flex-1" aria-hidden="true">
          <UiBlock as="span" class="rd-meter-fill is-grad" :style="{ width: index < current ? '100%' : '0%' }" />
        </UiBlock>
      </UiBlock>
    </UiBlock>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * CheckoutOrderSteps: the purchase path as a row of numbered dots joined by bars: cart, details, payment, done. Steps
 * behind the current one show a check and a filled gradient bar that grows in; the current one glows.
 */
import { Check } from 'lucide-vue-next'

/** Props of CheckoutOrderSteps. */
interface Props {
  /** Zero-based index of the step the visitor is on. */
  current: number
}

/** The component's props. */
const props = defineProps<Props>()

/** The steps, as the last segment of their `rdCatalog.steps.*` key. */
const steps: readonly string[] = ['cart', 'details', 'payment', 'done']

/**
 * Class of one step's dot: done, current or ahead.
 *
 * @param index - Position of the step.
 * @returns The classes.
 */
const dotClass = (index: number): string => {
  if (index < props.current) {
    return 'bg-rd-ok text-on-brand'
  }
  if (index === props.current) {
    return 'rd-btn-brand scale-110'
  }
  return 'bg-rd-surface-2 text-rd-faint ring-1 ring-rd-line'
}
</script>
