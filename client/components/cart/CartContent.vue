<template>
  <UiSection :padding="UiSectionPadding.Md" :contained="false" class="relative overflow-hidden" data-testid="cart-content">
    <!-- A soft brand wash behind the whole cart; flat under the classic template. -->
    <UiDecor class="right-0 top-10 h-72 w-72 rounded-full bg-rd-accent-soft opacity-60 blur-3xl [.tpl-classic_&]:hidden" />
    <UiContainer class="relative z-10">
      <!-- Empty cart -->
      <UiCard v-if="items.length === 0" tone="bare" padding="none" class="rd-card rd-rise relative mx-auto max-w-xl overflow-hidden border-dashed py-10" data-testid="cart-empty">
        <UiDecor class="-top-24 left-1/2 h-48 w-96 -translate-x-1/2 rounded-full bg-rd-accent-soft blur-3xl [.tpl-classic_&]:hidden" />
        <UiEmptyState :icon="ShoppingCart" :title="$t('cart.empty')" :description="$t('cart.emptyHint')">
          <UiButton :to="localePath(SITE_HOSTING_PATH)" :variant="UiButtonVariant.Bare" :size="UiSize.Lg" class="rd-btn-brand rounded-xl px-6 max-sm:w-full" data-testid="cart-browse">
            <Server :size="16" :stroke-width="2" class="mr-2" />
            {{ $t('cart.browseHosting') }}
          </UiButton>
        </UiEmptyState>
      </UiCard>

      <UiGrid v-else cols="1" gap="xl" class="items-start lg:grid-cols-12">
        <!-- Lines -->
        <UiStack :gap="UiGap.Md" class="lg:col-span-7">
          <UiStack :direction="UiDirection.Row" :align="UiCrossAlign.Center" :justify="UiJustify.Between">
            <UiText :as="UiTextTag.Span" :tone="UiTextTone.Inherit" class="rd-eyebrow">{{ $t('rdCatalog.cart.lines', { count: items.length }, items.length) }}</UiText>
            <UiButton :variant="UiButtonVariant.Ghost" :size="UiSize.Sm" class="!text-rd-muted" data-testid="cart-clear" @click="emit('clear')">
              <Trash2 :size="14" class="mr-1.5" />
              {{ $t('cart.clearCart') }}
            </UiButton>
          </UiStack>

          <!-- Items priced in a currency the payer no longer holds -->
          <UiAlert v-if="staleCount > 0" :variant="UiAlertVariant.Warning" data-testid="cart-stale">
            {{ $t('cart.staleCurrencyNotice') }}
          </UiAlert>

          <TransitionGroup
            tag="div"
            class="relative space-y-3"
            enter-active-class="transition-all duration-500 ease-out"
            leave-active-class="transition-all duration-300 ease-in absolute inset-x-0"
            move-class="transition-transform duration-300"
            enter-from-class="opacity-0 translate-y-3 scale-[0.98]"
            leave-to-class="opacity-0 translate-x-8"
          >
            <UiCard
              v-for="item in items"
              :key="cartLineKey(item)"
              tone="bare"
              :padding="UiCardPadding.Sm"
              class="rd-card rd-lift group flex items-center justify-between gap-4 max-sm:flex-col max-sm:items-stretch"
              data-testid="cart-item"
            >
              <UiStack :direction="UiDirection.Row" :align="UiCrossAlign.Center" class="min-w-0">
                <UiBlock as="span" class="grid h-11 w-11 shrink-0 place-items-center rounded-xl bg-rd-accent-soft text-rd-accent transition-transform duration-300 group-hover:scale-110">
                  <Globe v-if="item.itemType === CartItemType.Domain" :size="20" :stroke-width="2" />
                  <Server v-else :size="20" :stroke-width="2" />
                </UiBlock>
                <UiStack :gap="UiGap.None" class="min-w-0">
                  <UiText :weight="UiTextWeight.Semibold" :tone="UiTextTone.Inherit" class="break-words text-rd-text" data-testid="cart-item-name">{{ item.name }}</UiText>
                  <UiText :size="UiTextSize.Xs" :tone="UiTextTone.Inherit" class="mt-0.5 text-rd-muted">{{ item.cycleLabel }}</UiText>
                  <UiText
                    v-if="cartLineLocation(item)"
                    :size="UiTextSize.Xs"
                    :tone="UiTextTone.Muted"
                    data-testid="cart-item-location"
                  >{{ $t('configure.location') }}: {{ cartLineLocation(item) }}</UiText>
                </UiStack>
              </UiStack>

              <UiStack :direction="UiDirection.Row" :align="UiCrossAlign.Center" class="flex-shrink-0 max-sm:justify-between">
                <UiStack :gap="UiGap.None" class="text-right">
                  <UiText :size="UiTextSize.Lg" :weight="UiTextWeight.Bold" :tone="UiTextTone.Inherit" class="font-display tabular-nums text-rd-text">{{ priceOf(item) }}</UiText>
                  <UiText :size="UiTextSize.Xs" :tone="UiTextTone.Inherit" class="text-rd-faint">/ {{ item.cycleLabel }}</UiText>
                </UiStack>
                <UiIconButton
                  :icon="Trash2"
                  :label="$t('common.remove')"
                  :variant="UiIconButtonVariant.Ghost"
                  :size="UiSize.Sm"
                  class="hover:!text-rd-bad"
                  testid="cart-item-remove"
                  @click="emit('remove', item)"
                />
              </UiStack>
            </UiCard>
          </TransitionGroup>

          <UiLink :to="localePath(SITE_PRODUCTS_PATH)" tone="muted" :underline="false" class="group inline-flex w-fit items-center gap-2 text-sm font-medium" testid="cart-continue">
            <ArrowLeft :size="14" class="transition-transform group-hover:-translate-x-1" />
            {{ $t('rdCatalog.cart.continueShopping') }}
          </UiLink>
        </UiStack>

        <!-- Order summary -->
        <UiStack :as="UiStackTag.Aside" :gap="UiGap.Md" class="lg:sticky lg:top-24 lg:col-span-5">
          <UiCard tone="bare" padding="none" class="rd-card relative overflow-hidden p-4 sm:p-6 shadow-[var(--rd-shadow-2)]" data-testid="cart-summary">
            <UiBlock as="span" class="pointer-events-none absolute inset-x-0 top-0 h-1 bg-[image:var(--rd-grad)]" aria-hidden="true" />
            <UiStack :direction="UiDirection.Row" :align="UiCrossAlign.Center" :gap="UiGap.Sm" class="mb-5">
              <Receipt :size="18" class="text-rd-accent" />
              <UiText :as="UiTextTag.Span" :weight="UiTextWeight.Bold" :tone="UiTextTone.Inherit" class="font-display text-lg text-rd-text">{{ $t('cart.summary') }}</UiText>
            </UiStack>
            <UiStack :gap="UiGap.Xs">
              <UiKeyValue v-for="item in items" :key="cartLineKey(item)" :label="item.name" :value="priceOf(item)" />
              <CheckoutBundleSummary :name="bundleName" :offer="bundleOffer" :discount="bundleDiscount" class="pt-1" />
              <UiDivider class="mt-3" />
              <UiStack :direction="UiDirection.Row" :justify="UiJustify.Between" :align="UiCrossAlign.End" :gap="UiGap.None" class="pt-3">
                <UiText :as="UiTextTag.Span" :weight="UiTextWeight.Semibold" :tone="UiTextTone.Inherit" class="text-rd-muted">{{ $t('cart.total') }}</UiText>
                <UiText :as="UiTextTag.Span" :tone="UiTextTone.Inherit" :weight="UiTextWeight.Bold" class="rd-grad-text font-display text-xl tabular-nums sm:text-3xl" data-testid="cart-total">
                  <UiCountUp v-if="totalAmount !== null && formatTotal" :value="totalAmount" :format="formatTotal" :duration="600" />
                  <template v-else>{{ totalLabel }}</template>
                </UiText>
              </UiStack>
              <UiText :size="UiTextSize.Xs" :tone="UiTextTone.Inherit" class="text-rd-faint">{{ $t('rdCatalog.cart.summaryHint') }}</UiText>
            </UiStack>

            <UiButton
              :to="localePath(SITE_CHECKOUT_PATH)"
              :variant="UiButtonVariant.Bare"
              :size="UiSize.Lg"
              full-width
              class="rd-btn-brand group mt-6 !h-12 rounded-xl font-semibold"
              data-testid="cart-checkout"
            >
              <Lock :size="16" :stroke-width="2" class="mr-2" />
              {{ $t('cart.checkout') }}
              <ArrowRight :size="16" class="ml-2 transition-transform group-hover:translate-x-1" />
            </UiButton>

            <UiText :size="UiTextSize.Xs" :tone="UiTextTone.Inherit" class="mt-4 flex items-center justify-center gap-1.5 text-center text-rd-muted">
              <ShieldCheck :size="13" :stroke-width="2" class="text-rd-ok" />
              {{ $t('cart.secureCheckout') }}
            </UiText>
          </UiCard>
        </UiStack>
      </UiGrid>
    </UiContainer>
  </UiSection>
</template>

<script setup lang="ts">
/**
 * The body of the cart page: the empty notice, or the lines (which slide in and out as they are added and removed),
 * and a sticky order summary whose total counts smoothly to its new value when a line goes, with the way to checkout.
 *
 * Presentational: the page owns the cart store and the currency, and passes the lines, how many of
 * them are priced in a stale currency, the formatted total (and, for the animation, the total as a number with its
 * formatter), a function that formats one line and, for a cart filled from a bundle, the bundle line.
 */
import { UiAlertVariant, UiButtonVariant, UiCardPadding, UiCrossAlign, UiDirection, UiGap, UiIconButtonVariant, UiJustify, UiSectionPadding, UiSize, UiStackTag, UiTextSize, UiTextTag, UiTextTone, UiTextWeight } from '~/utils/ui/enums'
import { ArrowLeft, ArrowRight, Globe, Lock, Receipt, Server, ShieldCheck, ShoppingCart, Trash2 } from 'lucide-vue-next'
import type { CartItem } from '~/types/cartitem'
import { CartItemType } from '~/types/cartitemtype'
import { cartLineKey, cartLineLocation } from '~/stores/cart'
import { SITE_CHECKOUT_PATH, SITE_HOSTING_PATH, SITE_PRODUCTS_PATH } from '~/constants/siteRoutes'

/** Props of CartContent. */
interface Props {
  /** The cart lines. */
  items: CartItem[]
  /** How many lines are priced in a currency other than the payer's current one. */
  staleCount: number
  /** The total of the lines in the payer's currency, formatted. */
  totalLabel: string
  /** The same total as a number, for the counting animation; null shows {@link Props.totalLabel} as is. */
  totalAmount?: number | null
  /** Formats a (running) total in the payer's currency; without it the label is shown as is. */
  formatTotal?: ((value: number) => string) | null
  /** Formats one line's price in the currency it was added in. */
  priceOf: (item: CartItem) => string
  /** The bundle the lines came from; empty for a cart of plain lines. */
  bundleName?: string
  /** The bundle's discount in words, e.g. "10% off"; empty when it has none. */
  bundleOffer?: string
  /** The estimated discount taken off the total, formatted. */
  bundleDiscount?: string
}

withDefaults(defineProps<Props>(), { bundleName: '', bundleOffer: '', bundleDiscount: '', totalAmount: null, formatTotal: null })

/** Events of CartContent. */
const emit = defineEmits<{
  /** The visitor removed a line. */
  remove: [item: CartItem]
  /** The visitor emptied the cart. */
  clear: []
}>()

/** Prefixes a path with the active language. */
const localePath = useLocalePath()
</script>
