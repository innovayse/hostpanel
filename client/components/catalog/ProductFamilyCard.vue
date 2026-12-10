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
            class="rd-btn-brand absolute left-3 top-3 rounded-full px-3 py-1"
            data-testid="product-featured"
          >
            {{ $t('products.products.featured') }}
          </UiText>
        </UiStack>

        <!-- Icon chip, overlapping the cover edge -->
        <UiStack gap="none" class="relative z-10 -mt-7 ml-5 w-fit rounded-2xl bg-rd-surface p-1 shadow-[var(--rd-shadow-2)]">
          <UiAccentTile :icon="product.icon" size="sm" class="transition-transform group-hover:-rotate-6 group-hover:scale-110 motion-reduce:transition-none" />
        </UiStack>

        <!-- Body: text and bullets take the room that is left, the action stays at the bottom -->
        <UiStack gap="none" class="flex-1 px-5 pb-5 pt-3 sm:px-6 sm:pb-6">
          <UiStack gap="none" class="flex-1">
            <UiHeading :level="3" size="bare" class="break-words font-display text-xl font-bold tracking-tight text-rd-text transition-colors group-hover:text-accent-item-text">
              {{ product.name }}
            </UiHeading>
            <!-- Only the static domains card carries a tagline; families have no such field. -->
            <UiText v-if="product.tagline" :as="UiTextTag.Span" size="xs" weight="bold" tone="inherit" :class="[accent.text, 'block uppercase tracking-wider mt-1']">{{ product.tagline }}</UiText>

            <!-- Clamped: a long description never makes one card taller than the others in its row. -->
            <UiText tone="inherit" size="sm" class="mt-2 line-clamp-3 break-words leading-relaxed text-rd-muted">{{ product.description }}</UiText>

            <!-- Feature highlights -->
            <UiStack v-if="bullets.length" gap="xs" class="mt-4" data-testid="product-bullets">
              <UiStack v-for="(feature, featureIndex) in bullets" :key="featureIndex" direction="row" align="center" gap="xs">
                <CheckCircle :size="16" :stroke-width="2" :class="[accent.text, 'shrink-0']" />
                <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="line-clamp-1 text-rd-text">{{ feature }}</UiText>
              </UiStack>
            </UiStack>
          </UiStack>

          <!-- Action (the whole card is the link) -->
          <UiStack :as="UiStackTag.Span" direction="row" align="center" justify="center" gap="xs" :class="[accent.tintStrong, accent.borderMedium, 'group/btn relative mt-5 overflow-hidden rounded-xl border px-6 py-3 font-semibold text-rd-text transition-all duration-300']">
            <UiStack :as="UiStackTag.Span" direction="row" align="center" gap="xs" class="relative z-10 transition-transform group-hover:translate-x-1 motion-reduce:transition-none">
              {{ $t('products.pricing.cta.learnMore') }}
              <Icon name="mdi:arrow-right" :size="18" />
            </UiStack>
            <UiDecor :as="UiDecorTag.Span" class="inset-0 opacity-0 group-hover/btn:opacity-100 transition-opacity duration-300 bg-[linear-gradient(to_right,color-mix(in_srgb,var(--accent)_25%,transparent),color-mix(in_srgb,var(--accent)_12%,transparent))]" />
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
import { UiDecorTag, UiStackTag, UiTextTag } from '~/utils/ui/enums'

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
</script>
