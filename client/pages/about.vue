<template>
  <UiStack gap="none" class="rd-page" data-testid="about-page">
    <MarketingPageHero
      :badge="t('rdHome.about.badge')"
      :title="t('about.title')"
      :subtitle="tagline || undefined"
    />

    <UiSection padding="lg">
      <UiGrid cols="1" gap="xl" class="lg:grid-cols-[minmax(0,1fr)_20rem] lg:items-start">
        <!-- The operator's story, one paragraph after another -->
        <UiScrollReveal>
          <UiCard tone="bare" padding="xl" class="rd-card" data-testid="legal-section-story">
            <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow">{{ t('rdHome.about.storyEyebrow') }}</UiText>
            <UiHeading :level="UiHeadingLevel.H2" size="bare" class="mt-2 font-display text-xl font-bold tracking-tight text-rd-text sm:text-3xl">
              {{ t('about.storyTitle', { site: siteName }) }}
            </UiHeading>
            <UiStack gap="md" class="mt-6">
              <UiText
                v-for="(paragraph, index) in paragraphs"
                :key="index"
                tone="inherit"
                :class="['max-w-[75ch] leading-relaxed text-rd-muted', index === 0 ? 'text-lg text-rd-text' : '']"
              >
                {{ paragraph }}
              </UiText>
            </UiStack>
          </UiCard>
        </UiScrollReveal>

        <!-- Aside: the way to a person -->
        <UiScrollReveal :step="2" class="lg:sticky lg:top-24">
          <UiStack gap="none" class="rd-promo p-4 sm:p-6" data-testid="about-contact">
            <UiHeading :level="UiHeadingLevel.H2" size="bare" class="font-display text-xl font-bold text-on-brand">
              {{ t('rdHome.about.ctaTitle') }}
            </UiHeading>
            <UiText size="sm" tone="inherit" class="mt-2 text-on-brand/80">
              {{ t('rdHome.about.ctaText') }}
            </UiText>
            <UiButton
              :to="localePath(SITE_CONTACT_PATH)"
              variant="bare"
              size="md"
              class="group mt-5 self-start rounded-xl bg-on-brand px-5 font-semibold text-rd-promo-bg"
              data-testid="about-contact-link"
            >
              {{ t('rdHome.about.ctaButton') }}
              <ArrowRight :size="16" :stroke-width="2" class="ml-2 transition-transform duration-200 group-hover:translate-x-1" />
            </UiButton>
          </UiStack>
        </UiScrollReveal>
      </UiGrid>
    </UiSection>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * About page.
 *
 * Tells the operator's company story, read from the `portal.about.text` settings in the visitor's language, on a
 * redesigned card under a hero with drifting brand glows, beside a deep promo panel leading to the contact page. The
 * page writes no story of its own: an install with none set sends the visitor to the contact page instead.
 */
import { ArrowRight } from 'lucide-vue-next'
import MarketingPageHero from '~/components/marketing/MarketingPageHero.vue'
import { SITE_CONTACT_PATH } from '~/constants/siteRoutes'
import { UiHeadingLevel, UiTextTag } from '~/utils/ui/enums'

/** Translates a key in the active language. */
const { t } = useI18n()

/** Builds a path in the active language. */
const localePath = useLocalePath()

/** Operator-set site name and tagline. */
const { name: siteName, tagline } = useSiteIdentity()

/** The operator's story, one entry per paragraph. */
const { paragraphs } = useAboutText()

if (paragraphs.value.length === 0) {
  await navigateTo(localePath(SITE_CONTACT_PATH), { redirectCode: 302 })
}

useSeoMeta({
  title: t('seo.about.title', { site: siteName.value }),
  description: t('seo.about.description', { site: siteName.value }),
  ogTitle: t('seo.about.title', { site: siteName.value }),
  ogDescription: t('seo.about.description', { site: siteName.value }),
  ogType: 'website',
  twitterCard: 'summary',
  twitterTitle: t('seo.about.title', { site: siteName.value }),
  twitterDescription: t('seo.about.description', { site: siteName.value })
})
</script>
