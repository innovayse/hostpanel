<template>
  <UiStack :as="UiStackTag.Section" gap="none" class="rd-page relative overflow-hidden py-10 md:py-16" data-testid="hosting-plan-details">
    <UiDecor class="rd-float left-1/4 top-1/3 h-72 w-72 rounded-full bg-rd-accent-soft blur-3xl" />

    <UiContainer class="relative z-10 w-full">
      <UiStack gap="lg">
        <!-- Billing cycles -->
        <UiCard
          v-if="cycles.length"
          tone="bare"
          padding="xl"
          data-testid="hosting-plan-cycles"
          class="rd-card animate-reveal-up motion-reduce:animate-none max-sm:p-4"
        >
          <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow">{{ $t('hosting.billingCycles') }}</UiText>
          <UiGrid cols="2" gap="sm" class="mt-4 md:grid-cols-3 lg:grid-cols-6">
            <UiButton
              v-for="option in cycles"
              :key="option.cycle"
              variant="bare"
              full-width
              :aria-pressed="selectedCycle === option.cycle"
              :class="[
                'rounded-xl border px-3 py-3 transition-all duration-200 motion-reduce:transition-none',
                selectedCycle === option.cycle
                  ? 'rd-gradient-border -translate-y-0.5 shadow-[var(--rd-glow)]'
                  : 'border-rd-line bg-rd-surface-2 hover:-translate-y-0.5 hover:border-rd-accent-edge',
              ]"
              :data-testid="`hosting-plan-cycle-${option.cycle}`"
              @click="emit('update:selectedCycle', option.cycle)"
            >
              <UiStack :as="UiStackTag.Span" gap="none" align="center">
                <UiText :as="UiTextTag.Span" size="xs" weight="semibold" tone="inherit" class="text-rd-muted">{{ option.label }}</UiText>
                <UiText :as="UiTextTag.Span" weight="bold" tone="inherit" :class="['mt-1 font-display', selectedCycle === option.cycle ? 'rd-grad-text' : 'text-rd-text']">{{ option.price }}</UiText>
              </UiStack>
            </UiButton>
          </UiGrid>
        </UiCard>

        <!-- Features -->
        <UiCard
          v-if="features.length"
          tone="bare"
          padding="xl"
          data-testid="hosting-plan-features"
          class="rd-card animate-reveal-up motion-reduce:animate-none max-sm:p-4"
          :class="revealDelay(100)"
        >
          <UiHeading :level="2" size="bare" class="mb-4 break-words font-display text-lg font-bold tracking-tight text-rd-text sm:mb-6 sm:text-2xl">{{ $t('hosting.includedFeatures') }}</UiHeading>
          <UiGrid :as="UiGridTag.Ul" cols="1" gap="sm" class="md:grid-cols-2">
            <UiListItem
              v-for="(feature, index) in features"
              :key="feature"
              class="flex items-center gap-3 rounded-xl border border-rd-line bg-rd-surface-2 px-4 py-3 transition-colors hover:border-rd-accent-edge animate-reveal-up motion-reduce:animate-none"
              :class="revealDelay(index * 50)"
            >
              <UiStack :as="UiStackTag.Span" direction="row" align="center" justify="center" gap="none" class="h-7 w-7 shrink-0 rounded-full bg-rd-ok/12">
                <CheckCircle :size="16" :stroke-width="2" class="text-rd-ok" />
              </UiStack>
              <UiText :as="UiTextTag.Span" size="sm" tone="inherit" class="text-rd-text">{{ feature }}</UiText>
            </UiListItem>
          </UiGrid>
        </UiCard>

        <!-- Closing call to action -->
        <UiStack
          gap="none"
          align="center"
          class="text-center pt-4 animate-reveal-up motion-reduce:animate-none"
          :class="revealDelay(200)"
        >
          <UiButton
            variant="bare"
            size="lg"
            class="rd-btn-brand rounded-xl px-8 font-semibold max-sm:w-full"
            data-testid="hosting-plan-order-bottom"
            @click="emit('order')"
          >
            <ShoppingCart :size="18" :stroke-width="2" class="mr-2" />
            {{ inCart ? $t('hosting.inCart') : $t('hosting.orderNow') }}
          </UiButton>
          <UiText size="sm" tone="inherit" class="mt-3 text-rd-muted">
            <Lock :size="12" :stroke-width="2" class="inline mr-1" />
            {{ $t('cart.secureCheckout') }}
          </UiText>
        </UiStack>
      </UiStack>
    </UiContainer>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Body of a hosting plan page: the billing-cycle choice, the included features and the closing
 * order button.
 *
 * Presentational: the page owns the plan, the selected cycle and the cart.
 */

import { revealDelay } from '~/utils/reveal'
import { CheckCircle, Lock, ShoppingCart } from 'lucide-vue-next'
import type { PricingCycle } from '~/types/pricingcycle'
import type { PricingCycleOption } from '~/types/pricingcycleoption'
import { UiGridTag, UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** Props of HostingPlanDetails. */
interface Props {
  /** The cycles the plan is priced for; the card is hidden when there are none. */
  cycles: PricingCycleOption[]
  /** The selected cycle. */
  selectedCycle: PricingCycle
  /** Bullet lines of the plan description. */
  features: string[]
  /** Whether the plan is already in the cart. */
  inCart: boolean
}

defineProps<Props>()

/** Events of HostingPlanDetails. */
const emit = defineEmits<{
  /** The visitor chose another billing cycle. */
  'update:selectedCycle': [cycle: PricingCycle]
  /** The visitor pressed the order button. */
  order: []
}>()
</script>
