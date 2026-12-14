<template>
  <UiStack gap="none" class="relative" :data-testid="`product-plan-${plan.id}`">
    <!-- Outside the card, which would clip a badge sitting on its edge. -->
    <UiText
      v-if="popular"
      :as="UiTextTag.Span"
      size="xs"
      tone="inherit"
      weight="semibold"
      :class="BADGE_CLASSES"
      data-testid="product-plan-popular"
    >
      {{ $t('products.pricing.popular') }}
    </UiText>

    <UiCard tone="bare" padding="lg" :class="[CARD_CLASSES, popular ? POPULAR_CARD_CLASSES : '']" @pointermove="trackPointer">
      <UiHeading
        :level="UiHeadingLevel.H3"
        size="bare"
        class="font-display text-xl font-bold tracking-tight text-rd-text md:text-2xl"
        data-testid="product-plan-name"
      >
        {{ plan.tier }}
      </UiHeading>

      <!-- Interpolated, never HTML: `parseDescription` has already stripped the operator's tags. The box keeps its height without copy, so the price lines up across a row. -->
      <UiText
        size="sm"
        tone="inherit"
        class="mt-2 min-h-[3rem] line-clamp-2 leading-relaxed text-rd-muted"
        data-testid="product-plan-description"
      >
        {{ plan.description }}
      </UiText>

      <UiStack direction="row" wrap align="end" gap="xs" class="mt-5">
        <UiText
          :key="price"
          :as="UiTextTag.Span"
          size="inherit"
          tone="inherit"
          weight="bold"
          :class="['rd-pop font-display text-xl leading-none tabular-nums sm:text-4xl', popular ? 'rd-grad-text' : 'text-rd-text']"
          data-testid="product-plan-price"
        >
          {{ price || '—' }}
        </UiText>
        <UiText
          v-if="price"
          :as="UiTextTag.Span"
          size="sm"
          tone="inherit"
          weight="medium"
          class="text-rd-muted"
          data-testid="product-plan-period"
        >
          {{ $t(`products.pricing.period.${PRICING_CYCLE_I18N_KEY[cycle]}`) }}
        </UiText>
      </UiStack>

      <!-- Always present, so a card without a saving is as tall as one with it. -->
      <UiStack direction="row" align="center" class="mt-2 min-h-6">
        <UiText v-if="saving !== null" :as="UiTextTag.Span" size="xs" weight="semibold" tone="inherit" class="rd-pop rounded-full bg-rd-ok/12 px-2.5 py-0.5 text-rd-ok" data-testid="product-plan-saving">
          {{ $t('products.pricing.save', { percent: saving }) }}
        </UiText>
      </UiStack>

      <UiList v-if="visibleFeatures.length" list-style="plain" class="mt-5 space-y-3 border-t border-rd-line pt-5" data-testid="product-plan-features">
        <UiListItem
          v-for="feature in visibleFeatures"
          :key="feature"
          class="flex items-start gap-3 text-sm text-rd-text"
        >
          <Check :size="16" :stroke-width="2.5" :class="[ACCENT_CLASSES.text, 'mt-0.5 flex-shrink-0']" />
          <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="min-w-0 break-words">{{ feature }}</UiText>
        </UiListItem>
        <UiListItem
          v-if="hiddenCount > 0"
          class="text-sm font-medium text-rd-muted"
          data-testid="product-plan-more"
        >
          {{ $t('products.pricing.more', { count: hiddenCount }) }}
        </UiListItem>
      </UiList>

      <!-- mt-auto pins the buttons to the card bottom whatever the height of the lists above. -->
      <UiStack gap="sm" class="mt-auto pt-6">
        <UiButton
          :variant="inCart ? UiButtonVariant.Secondary : UiButtonVariant.Bare"
          :size="UiSize.Lg"
          full-width
          :class="inCart ? 'rounded-xl' : 'rd-btn-brand rounded-xl font-semibold'"
          :data-testid="`product-add-${plan.id}`"
          @click="emit('addToCart', plan)"
        >
          <Check v-if="inCart" :size="16" :stroke-width="2.5" class="mr-2" />
          <ShoppingCart v-else :size="16" :stroke-width="2" class="mr-2" />
          {{ inCart ? $t('hosting.inCart') : $t('hosting.addToCart') }}
        </UiButton>

        <!-- The product's own free trial. A licence cannot be tried: the trial request carries no licence address. -->
        <UiButton
          v-if="offersTrial"
          :variant="UiButtonVariant.Outline"
          :size="UiSize.Lg"
          full-width
          class="rounded-xl"
          :to="localePath(siteTrialConfigurePath(plan.id))"
          :data-testid="`product-trial-${plan.id}`"
        >
          {{ $t('trial.cta') }}
        </UiButton>

        <!-- Otherwise, only when this deployment has an external order page to send the visitor to. -->
        <UiButton
          v-else-if="trialUrl"
          :variant="UiButtonVariant.Outline"
          :size="UiSize.Lg"
          full-width
          class="rounded-xl"
          :data-testid="`product-trial-${plan.id}`"
          @click="emit('trial', plan)"
        >
          {{ $t('trial.cta') }}
        </UiButton>
      </UiStack>
    </UiCard>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * One plan of a product family: name, short description, the price for the chosen cycle with its
 * period and (for a year) the saving, the plan's own feature lines up to `maxFeatures` with a
 * "+N more" line for the rest, and the cart and trial buttons pinned to the card bottom.
 *
 * Presentational and painted in the colour of the surrounding `UiAccent`. Every card in a row is
 * the same height: the description and saving rows reserve their space and the buttons sit at
 * the bottom. The size scale is that of the hosting plan cards (p-6, a 4xl price, default buttons).
 */
import { Check, ShoppingCart } from 'lucide-vue-next'
import { PLAN_FEATURE_LIMIT } from '~/constants/planFeatureLimit'
import { PRICING_CYCLE_I18N_KEY } from '~/constants/pricingCycle'
import { siteTrialConfigurePath } from '~/constants/siteRoutes'
import { PricingCycle } from '~/types/pricingcycle'
import { ProductType } from '~/types/producttype'
import type { ProductPlan } from '~/types/productplan'
import { ACCENT_CLASSES } from '~/utils/ui/accent'
import { UiButtonVariant, UiHeadingLevel, UiSize, UiTextTag } from '~/utils/ui/enums'
import { yearlySavingPercent } from '~/utils/yearlySaving'

/** Props of ProductPlanCard. */
interface Props {
  /** The plan to show. */
  plan: ProductPlan
  /** The plan's price for the chosen cycle, formatted; empty when it has none for that cycle. */
  price: string
  /** The billing cycle the price is for. */
  cycle: PricingCycle
  /** Whether the plan is already in the cart for that cycle. */
  inCart: boolean
  /** Whether the card wears the recommended badge and frame. */
  popular?: boolean
  /** The external order page of the plan, or null when this deployment has none. */
  trialUrl?: string | null
  /** Most feature lines the card lists; the rest collapse into a "+N more" line. */
  maxFeatures?: number
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  popular: false,
  trialUrl: null,
  maxFeatures: PLAN_FEATURE_LIMIT,
})

/** Events of ProductPlanCard. */
const emit = defineEmits<{
  /** The visitor asked to add the plan to the cart. */
  addToCart: [plan: ProductPlan]
  /** The visitor asked to start a trial of the plan. */
  trial: [plan: ProductPlan]
}>()

/** The badge on the card's top edge, in the accent colour (the brand colour under classic). */
const BADGE_CLASSES = 'rd-btn-brand absolute -top-3 left-1/2 z-10 -translate-x-1/2 whitespace-nowrap rounded-full px-2.5 py-1 uppercase tracking-normal sm:tracking-wider'

/** Structure of the card: it fills the height of its row and stacks its parts. */
const CARD_CLASSES = 'rd-card rd-lift rd-spot relative flex h-full flex-col'

/** The recommended card's frame; important so it beats the kit's hairline in every template. */
const POPULAR_CARD_CLASSES = 'rd-gradient-border shadow-[var(--rd-glow)] md:-translate-y-2'

/** Writes the pointer position into `--rd-mx` / `--rd-my` so the `.rd-spot` light follows it. */
const trackPointer = (event: PointerEvent): void => {
  const card = (event.currentTarget as { $el?: HTMLElement } | HTMLElement | null)
  const el = card instanceof HTMLElement ? card : card?.$el
  if (!el) {
    return
  }
  const box = el.getBoundingClientRect()
  el.style.setProperty('--rd-mx', `${event.clientX - box.left}px`)
  el.style.setProperty('--rd-my', `${event.clientY - box.top}px`)
}

/** Prefixes a path with the active language. */
const localePath = useLocalePath()

/** Whether the plan has a free trial of its own that the client can start. */
const offersTrial = computed(() => props.plan.trialEnabled === true && props.plan.type !== ProductType.Licence)

/** The feature lines the card lists. */
const visibleFeatures = computed(() => props.plan.features.slice(0, props.maxFeatures))

/** How many feature lines the card leaves out. */
const hiddenCount = computed(() => Math.max(0, props.plan.features.length - props.maxFeatures))

/** The yearly saving, announced only while the yearly price is the one on show. */
const saving = computed<number | null>(() => (props.cycle === PricingCycle.Annual ? yearlySavingPercent(props.plan.pricing) : null))
</script>
