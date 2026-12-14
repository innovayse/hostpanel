<template>
  <UiAccent :color="product.color">
    <UiCard
      tone="bare"
      padding="none"
      class="rd-card rd-lift rd-spot group relative flex flex-col self-stretch overflow-hidden animate-reveal-up motion-reduce:animate-none hover:border-accent-item-edge-medium hover:shadow-accent-lift"
      :class="[ACCENT_CLASSIC_SCOPE_CLASS, revealDelay(index * 100), product.featured ? 'rd-gradient-border shadow-[var(--rd-glow)]' : '']"
      :data-testid="`product-card-${product.id}`"
      @pointermove="trackPointer"
    >
      <NuxtLink :to="href" class="flex flex-col flex-1" :data-testid="`product-link-${product.id}`">
        <!-- Cover: the operator's group image, or the illustration generated for the family's type -->
        <UiStack
          gap="none"
          :class="[
            accent.tintStrong,
            'relative h-36 shrink-0 overflow-hidden',
          ]"
          data-testid="product-cover"
        >
          <UiImage
            v-if="product.image"
            :src="product.image"
            :alt="product.name"
            width="800"
            height="288"
            class="absolute inset-0 h-full w-full transition-transform duration-700 group-hover:scale-105 motion-reduce:transition-none"
            testid="product-cover-image"
          />
          <!-- The cover art stands in for a missing image, so it is content, not a .ui-decor layer the classic template hides. -->
          <UiStack
            v-else
            aria-hidden="true"
            :class="[accent.fill, coverClass, 'absolute inset-0 opacity-80 transition-transform duration-700 group-hover:scale-105 motion-reduce:transition-none']"
            data-testid="product-cover-art"
          />
          <UiText
            v-if="product.featured"
            :as="UiTextTag.Span"
            size="xs"
            weight="semibold"
            tone="inherit"
            class="rd-btn-brand absolute left-3 top-3 rounded-full px-2.5 py-1"
            data-testid="product-featured"
          >
            {{ $t('products.products.featured') }}
          </UiText>
        </UiStack>

        <!-- Icon chip, overlapping the cover edge -->
        <UiStack gap="none" class="relative z-10 -mt-7 ml-4 w-fit sm:ml-5 rounded-2xl bg-rd-surface p-1 shadow-[var(--rd-shadow-2)]">
          <UiAccentTile :icon="product.icon" size="sm" class="transition-transform group-hover:-rotate-6 group-hover:scale-110 motion-reduce:transition-none" />
        </UiStack>

        <!-- Body: text and bullets take the room that is left, the action stays at the bottom -->
        <UiStack gap="none" class="flex-1 px-4 pb-4 pt-3 sm:px-6 sm:pb-6">
          <UiStack gap="none" class="flex-1">
            <UiHeading :level="3" size="bare" class="break-words font-display text-xl font-bold tracking-tight text-rd-text transition-colors group-hover:text-accent-item-text">
              {{ product.name }}
            </UiHeading>
            <!-- Only the static domains card carries a tagline; families have no such field. -->
            <UiText v-if="product.tagline" :as="UiTextTag.Span" size="xs" weight="bold" tone="inherit" :class="[accent.text, 'block uppercase tracking-normal mt-1 sm:tracking-wider']">{{ product.tagline }}</UiText>

            <!-- Clamped and reserved: a short or long description takes the same two lines in every card. -->
            <UiText tone="inherit" size="sm" class="mt-2 line-clamp-3 min-h-[4.25rem] break-words leading-relaxed text-rd-muted">{{ product.description }}</UiText>

            <!-- Highlights: the family's feature lines, or else its plans with their prices; the block keeps one height either way. -->
            <UiStack gap="none" class="mt-4 min-h-[5.25rem] border-t border-rd-line pt-4" data-testid="product-highlights">
              <UiStack v-if="bullets.length" gap="xs" data-testid="product-bullets">
                <UiStack v-for="(feature, featureIndex) in bullets" :key="featureIndex" direction="row" align="center" gap="xs">
                  <CheckCircle :size="16" :stroke-width="2" :class="[accent.text, 'shrink-0']" />
                  <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="line-clamp-1 text-rd-text">{{ feature }}</UiText>
                </UiStack>
              </UiStack>
              <UiStack v-else-if="planRows.length" gap="xs" data-testid="product-plans">
                <UiStack v-for="plan in planRows" :key="plan.id" direction="row" align="center" justify="between" gap="sm" data-testid="product-plan-row">
                  <UiStack :as="UiStackTag.Span" direction="row" align="center" gap="xs" class="min-w-0">
                    <UiBlock as="span" aria-hidden="true" :class="[accent.fill, 'h-1.5 w-1.5 shrink-0 rounded-full']" />
                    <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="line-clamp-1 text-rd-text">{{ plan.tier }}</UiText>
                  </UiStack>
                  <UiText v-if="plan.price" :as="UiTextTag.Span" size="xs" weight="semibold" tone="inherit" class="shrink-0 tabular-nums text-rd-muted">{{ plan.price }}</UiText>
                </UiStack>
              </UiStack>
            </UiStack>
          </UiStack>

          <!-- Footer: the lowest price and the action (the whole card is the link) -->
          <UiStack direction="row" align="end" justify="between" gap="sm" class="mt-5" data-testid="product-footer">
            <UiStack v-if="lowest" gap="none" data-testid="product-from">
              <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="text-rd-faint">{{ $t('products.products.from') }}</UiText>
              <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" weight="bold" class="font-display text-xl tracking-tight text-rd-text">
                {{ lowest.price }}<UiText :as="UiTextTag.Span" size="xs" weight="normal" tone="inherit" class="ml-0.5 text-rd-muted">{{ periodLabel }}</UiText>
              </UiText>
            </UiStack>
            <UiText v-else-if="plansLabel" :as="UiTextTag.Span" size="xs" tone="inherit" class="text-rd-faint">{{ plansLabel }}</UiText>
            <UiStack v-else :as="UiStackTag.Span" gap="none" />
            <UiStack :as="UiStackTag.Span" direction="row" align="center" gap="xs" :class="[accent.tintStrong, accent.borderMedium, 'shrink-0 rounded-xl border px-4 py-2.5 text-sm font-semibold text-rd-text transition-[filter] duration-300 group-hover:brightness-105']">
              {{ $t('products.pricing.cta.learnMore') }}
              <Icon name="mdi:arrow-right" :size="18" class="transition-transform group-hover:translate-x-1 motion-reduce:transition-none" />
            </UiStack>
          </UiStack>
        </UiStack>
      </NuxtLink>
    </UiCard>
  </UiAccent>
</template>

<script setup lang="ts">
/**
 * One product-family card: a cover, an icon chip over the cover edge, the title, a clamped
 * description, up to three feature bullets and a button pinned to the bottom.
 *
 * The cover is the image an operator uploaded for the group, or else the illustration generated
 * for the family's product type (`utils/productTypeCover.ts`), drawn in the family accent.
 * Under the classic template the same markup turns into a flat, single-brand-colour card.
 * Shared by the products page and the home page so the two cards cannot drift apart.
 */

import { CheckCircle } from 'lucide-vue-next'
import { computed } from 'vue'
import { FAMILY_BULLET_LIMIT } from '~/constants/planFeatureLimit'
import { productTypeCover } from '~/utils/productTypeCover'
import { revealDelay } from '~/utils/reveal'
import { ACCENT_CLASSES, ACCENT_CLASSIC_SCOPE_CLASS } from '~/utils/ui/accent'
import type { ProductFamily } from '~/types/productfamily'
import { siteProductFamilyPath } from '~/constants/siteRoutes'
import { UiStackTag, UiTextTag } from '~/utils/ui/enums'
import { PRICING_CYCLE_I18N_KEY } from '~/constants/pricingCycle'
import type { ProductPricingRow } from '~/types/productpricingrow'

/** Props of ProductFamilyCard. */
interface Props {
  /** The family the card shows. */
  product: ProductFamily
  /** Position of the card in its grid; staggers the entrance. */
  index?: number
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  index: 0,
})

/** Prefixes a path with the active language. */
const localePath = useLocalePath()

/** Accent classes the card reads (the colour itself is set by the surrounding UiAccent). */
const accent = ACCENT_CLASSES

/** The localized address the card links to: the family's learn-more page, or its detail page when it has none. */
const href = computed<string>(() => localePath(props.product.learnMoreUrl || siteProductFamilyPath(props.product.id)))

/** Writes the pointer position into `--rd-mx` / `--rd-my` so the `.rd-spot` light follows it. */
const trackPointer = (event: PointerEvent): void => {
  const card = event.currentTarget as HTMLElement | null
  if (!card) {
    return
  }
  const box = card.getBoundingClientRect()
  card.style.setProperty('--rd-mx', `${event.clientX - box.left}px`)
  card.style.setProperty('--rd-my', `${event.clientY - box.top}px`)
}

/** Mask classes of the generated cover for the family's product type. */
const coverClass = computed<string>(() => productTypeCover(props.product.type))

/** The feature lines the card lists, never more than {@link FAMILY_BULLET_LIMIT}. */
const bullets = computed<string[]>(() => props.product.features.slice(0, FAMILY_BULLET_LIMIT))

/** Translator for the price period and the plan count. */
const { t } = useI18n()

/** The plans listed when the family has no feature lines, cheapest first, never more than {@link FAMILY_BULLET_LIMIT}. */
const planRows = computed<ProductPricingRow[]>(() =>
  [...props.product.pricing].sort((a, b) => (a.amount || Number.POSITIVE_INFINITY) - (b.amount || Number.POSITIVE_INFINITY)).slice(0, FAMILY_BULLET_LIMIT))

/** The cheapest priced plan, which the footer quotes as "from"; undefined when no plan has a price. */
const lowest = computed<ProductPricingRow | undefined>(() =>
  props.product.pricing.filter(row => row.price && row.amount > 0).sort((a, b) => a.amount - b.amount)[0])

/** The short period after the lowest price, e.g. "/mo". */
const periodLabel = computed<string>(() => (lowest.value ? t(`products.pricing.period.${PRICING_CYCLE_I18N_KEY[lowest.value.billingCycle]}`) : ''))

/** "3 plans" when the family has plans but none is priced; empty otherwise. */
const plansLabel = computed<string>(() => (props.product.pricing.length > 0 ? t('products.products.plans', { count: props.product.pricing.length }, props.product.pricing.length) : ''))
</script>
