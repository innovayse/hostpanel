<template>
  <UiScrollReveal>
    <UiCard tone="bare" padding="none" class="rd-promo border-0 px-4 py-8 text-center sm:px-12 sm:py-10" data-testid="faq-contact">
      <UiStack align="center" gap="md">
        <UiTile size="xl" class="rd-float bg-on-brand/15 text-on-brand backdrop-blur">
          <MessageCircle :size="24" :stroke-width="2" />
        </UiTile>
        <UiHeading :level="2" size="bare" class="text-lg font-bold text-on-brand break-words sm:text-3xl">
          {{ title }}
        </UiHeading>
        <UiText tone="inherit" class="max-w-[75ch] text-on-brand/80">
          {{ description }}
        </UiText>
        <UiStack direction="row" wrap justify="center" gap="xs" class="mt-2">
          <UiButton
            :to="localePath(SITE_CONTACT_PATH)"
            variant="bare"
            size="lg"
            class="bg-on-brand px-6 font-semibold text-rd-promo-bg shadow-elevation-card transition hover:-translate-y-0.5"
            data-testid="faq-contact-button"
          >
            <MessageSquare :size="18" :stroke-width="2" class="mr-2" />
            {{ t('common.contactUs') }}
          </UiButton>
          <UiButton
            :to="localePath(secondaryTo)"
            variant="bare"
            size="lg"
            class="border border-on-brand/30 px-6 text-on-brand transition hover:bg-on-brand/10"
            data-testid="faq-contact-secondary"
          >
            <component :is="secondaryIcon" :size="18" :stroke-width="2" class="mr-2" />
            {{ secondaryLabel }}
          </UiButton>
        </UiStack>
      </UiStack>
    </UiCard>
  </UiScrollReveal>
</template>

<script setup lang="ts">
/**
 * FaqContactCard: the deep brand card closing a support page, "still have questions?", with the way to the contact
 * page and one more support destination (the knowledgebase from the FAQ, the FAQ from the knowledgebase). White text in
 * both colour modes, since the card is always dark.
 */
import type { Component } from 'vue'
import { MessageCircle, MessageSquare } from 'lucide-vue-next'
import { SITE_CONTACT_PATH } from '~/constants/siteRoutes'

/** Props of FaqContactCard. */
interface Props {
  /** Headline. */
  title: string
  /** One sentence under it. */
  description: string
  /** Route of the second button, before localisation. */
  secondaryTo: string
  /** Label of the second button. */
  secondaryLabel: string
  /** Icon of the second button. */
  secondaryIcon: Component
}

defineProps<Props>()

/** Translates a key in the active language. */
const { t } = useI18n()

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()
</script>
