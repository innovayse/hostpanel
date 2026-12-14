<template>
  <UiStack :as="UiStackTag.Section" gap="none" class="rd-page relative px-4 pt-8 sm:px-6 lg:px-8" data-testid="hosting-plan-hero">
    <UiContainer class="rd-hero relative w-full p-4 sm:px-10 sm:py-14">
      <UiBlock as="span" class="rd-grid-bg" aria-hidden="true" />
      <UiLink :to="localePath(SITE_HOSTING_PATH)" tone="muted" :underline="false" class="group mb-6 inline-flex min-h-11 items-center gap-2 text-sm sm:mb-8" testid="hosting-plan-back">
        <ArrowLeft :size="16" :stroke-width="2" class="transition-transform group-hover:-translate-x-1" />
        {{ $t('hosting.backToPlans') }}
      </UiLink>

      <!-- Loading -->
      <UiStack v-if="pending" gap="md" data-testid="hosting-plan-loading">
        <UiBlock as="span" class="rd-shimmer block h-8 w-48" />
        <UiBlock as="span" class="rd-shimmer block h-16 w-80 max-w-full" />
        <UiBlock as="span" class="rd-shimmer block h-5 w-96 max-w-full" />
        <UiBlock as="span" class="rd-shimmer mt-4 block h-14 w-40" />
      </UiStack>

      <!-- Not found -->
      <UiEmptyState v-else-if="!plan" :icon="AlertCircle" :title="$t('hosting.planNotFound')" data-testid="hosting-plan-missing">
        <UiLink :to="localePath(SITE_HOSTING_PATH)" tone="primary" testid="hosting-plan-all">{{ $t('hosting.viewAllPlans') }}</UiLink>
      </UiEmptyState>

      <!-- Plan -->
      <UiStack
        v-else
        gap="none"
        class="rd-rise"
      >
        <UiBlock as="span" class="rd-eyebrow mb-3">{{ $t('rdCatalog.hosting.eyebrow') }}</UiBlock>
        <!-- There is no "popular" badge or tagline: `ProductDto` has no field for either. -->
        <UiHeading :level="1" size="bare" class="mb-4 break-words font-display text-xl font-bold leading-tight tracking-tight sm:text-3xl md:text-5xl" data-testid="hosting-plan-name"><UiBlock as="span" class="rd-grad-text">{{ plan.name }}</UiBlock></UiHeading>

        <!-- Summary parsed out of the description; interpolated, never HTML. -->
        <UiText v-if="summary" tone="inherit" size="lg" class="mb-6 max-w-[75ch] text-rd-muted max-sm:text-sm sm:mb-8" data-testid="hosting-plan-summary">{{ summary }}</UiText>

        <UiStack direction="row" align="end" gap="lg" wrap>
          <!-- The price and its period share one text line so they sit on one baseline. -->
          <UiText size="inherit" tone="inherit" class="text-rd-text">
            <Transition enter-active-class="rd-pop" mode="out-in">
              <UiText :key="price" :as="UiTextTag.Span" size="inherit" tone="inherit" weight="bold" class="inline-block font-display text-3xl tracking-tight sm:text-5xl" data-testid="hosting-plan-price">{{ price }}</UiText>
            </Transition>
            <UiText :as="UiTextTag.Span" size="sm" tone="inherit" class="ml-1.5 text-rd-muted">{{ period }}</UiText>
          </UiText>
          <UiButton
            :variant="inCart ? 'secondary' : 'bare'"
            size="lg"
            class="rounded-xl px-6 max-sm:w-full"
            :class="{ 'rd-btn-brand': !inCart }"
            data-testid="hosting-plan-order"
            @click="emit('order')"
          >
            <ShoppingCart :size="18" :stroke-width="2" class="mr-2" />
            {{ inCart ? $t('hosting.inCart') : $t('hosting.orderNow') }}
          </UiButton>
          <UiButton
            v-if="plan.trialEnabled"
            variant="outline"
            size="lg"
            :to="localePath(siteTrialConfigurePath(plan.id))"
            data-testid="hosting-plan-trial"
          >
            {{ $t('trial.cta') }}
          </UiButton>
        </UiStack>
      </UiStack>
    </UiContainer>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Hero of a hosting plan page: the way back, then (while loading) a skeleton, (when the plan does
 * not exist) a notice, or the plan's name, summary, price, the order button and, for a plan with a free
 * trial, the way to start it.
 *
 * Presentational: the page decides which plan this is and what the order button does.
 */
import { AlertCircle, ArrowLeft, ShoppingCart } from 'lucide-vue-next'
import type { PortalProduct } from '~/types/portalproduct'
import { SITE_HOSTING_PATH, siteTrialConfigurePath } from '~/constants/siteRoutes'
import { UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** Props of HostingPlanHero. */
interface Props {
  /** Whether the catalogue is still being read. */
  pending: boolean
  /** The plan, or null when no plan matches the address. */
  plan: PortalProduct | null
  /** Leading prose of the plan description; empty for plans whose copy is bullets only. */
  summary: string
  /** The plan's price for the selected cycle, formatted. */
  price: string
  /** The unit the price is per, already translated ("/mo", "/qtr", "/yr" and so on), for the cycle the price is of. */
  period: string
  /** Whether the plan is already in the cart. */
  inCart: boolean
}

defineProps<Props>()

/** Events of HostingPlanHero. */
const emit = defineEmits<{
  /** The visitor pressed the order button. */
  order: []
}>()

/** Prefixes a path with the active language. */
const localePath = useLocalePath()
</script>
