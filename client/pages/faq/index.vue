<template>
  <UiStack gap="none" data-testid="faq-page">
    <KbSupportHero
      :eyebrow="t('faq.badge')"
      :icon="HelpCircle"
      :highlight="t('faq.title')"
      :subtitle="t('faq.subtitle')"
      testid="faq-hero"
    >
      <KbSupportSearch
        v-model="query"
        :placeholder="t('rdSupport.faq.searchPlaceholder')"
        testid="faq-search"
      />
      <template #footer>
        <!-- Category links for SEO -->
        <FaqCategoryNav :counts="counts" />
      </template>
    </KbSupportHero>

    <UiSection padding="sm">
      <UiStack class="w-full" gap="xl">
        <!-- The read failed: say why and offer to read again -->
        <UiErrorPanel
          v-if="loadError && !faqs.length"
          :message="loadError"
          retryable
          :loading="pending"
          testid="faq-error"
          @retry="refresh()"
        />

        <!-- Loading -->
        <UiStack v-else-if="pending && !faqs.length" gap="sm" data-testid="faq-loading">
          <UiCard v-for="i in 6" :key="i" padding="md">
            <UiStack direction="row" gap="md" align="center">
              <UiSkeleton shape="block" class="!h-8 !w-8 shrink-0" />
              <UiSkeleton width="three-quarters" />
            </UiStack>
          </UiCard>
        </UiStack>

        <!-- Nothing at all, or nothing matches -->
        <UiCard v-else-if="!matches.length" class="relative overflow-hidden rd-rise" data-testid="faq-empty">
          <UiDecor class="-top-24 left-1/2 h-56 w-72 -translate-x-1/2 rounded-full bg-primary-500/10 blur-3xl" />
          <UiEmptyState
            :icon="query ? SearchX : HelpCircle"
            :title="query ? t('rdSupport.search.noMatch', { q: query }) : t('faq.noResults')"
            :description="query ? t('rdSupport.faq.noMatchHint') : undefined"
          >
            <UiStack direction="row" wrap justify="center" gap="xs">
              <UiButton v-if="query" variant="subtle" data-testid="faq-clear-search" @click="query = ''">
                <X :size="14" :stroke-width="2" class="mr-1.5" />
                {{ t('rdSupport.search.clear') }}
              </UiButton>
              <UiButton v-if="query" :to="localePath(`${SITE_KNOWLEDGEBASE_PATH}?q=${encodeURIComponent(query)}`)" variant="primary" data-testid="faq-search-kb">
                <BookOpen :size="14" :stroke-width="2" class="mr-1.5" />
                {{ t('rdSupport.faq.searchKb') }}
              </UiButton>
            </UiStack>
          </UiEmptyState>
        </UiCard>

        <!-- The questions, grouped by topic -->
        <UiStack v-else gap="xl" data-testid="sections-faq">
          <UiStack v-for="group in groups" :key="group.category" gap="md" :data-testid="`faq-group-${group.slug}`">
            <UiStack direction="row" justify="between" align="end" gap="sm">
              <UiStack gap="none">
                <UiText :as="UiTextTag.Span" class="rd-eyebrow">
                  {{ t('rdSupport.faq.questions', { n: group.items.length }) }}
                </UiText>
                <UiHeading :level="2" size="section">{{ t(`faq.categories.${group.slug}`) }}</UiHeading>
              </UiStack>
              <UiLink
                :to="localePath(siteFaqCategoryPath(group.slug))"
                :underline="false"
                class="inline-flex min-h-11 shrink-0 items-center gap-1 text-sm font-medium sm:min-h-0"
                :testid="`faq-group-link-${group.slug}`"
              >
                {{ t('rdSupport.faq.openTopic') }}
                <ArrowRight :size="14" :stroke-width="2" />
              </UiLink>
            </UiStack>
            <FaqAccordion :key="`${group.slug}-${query}`" :items="group.items" :open-first="!!query" :testid="`faq-list-${group.slug}`" />
          </UiStack>
        </UiStack>

        <FaqContactCard
          :title="t('faq.cta.title')"
          :description="t('faq.cta.description')"
          :secondary-to="SITE_KNOWLEDGEBASE_PATH"
          :secondary-label="t('kb.title')"
          :secondary-icon="BookOpen"
        />
      </UiStack>
    </UiSection>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * FAQ landing page: the hero with a search that narrows the questions as you type and the topic links (with how many
 * questions each holds), then every question grouped by topic as smooth accordions, and the contact card.
 *
 * The page owns the SEO tags and the structured data; the questions come from the storefront store.
 */
import { ArrowRight, BookOpen, HelpCircle, SearchX, X } from 'lucide-vue-next'
import FaqAccordion from '~/components/faq/FaqAccordion.vue'
import FaqCategoryNav from '~/components/faq/FaqCategoryNav.vue'
import FaqContactCard from '~/components/faq/FaqContactCard.vue'
import KbSupportHero from '~/components/kb/SupportHero.vue'
import KbSupportSearch from '~/components/kb/SupportSearch.vue'
import { useStorefrontStore } from '~/stores/storefront'
import { FaqCategory } from '~/types/faqcategory'
import type { FAQ } from '~/types/faq'
import { SeoPageType } from '~/types/seopagetype'
import { StorefrontSection } from '~/types/storefrontsection'
import { faqCategorySlug } from '~/utils/faqCategory'
import { SITE_FAQ_PATH, SITE_KNOWLEDGEBASE_PATH, siteFaqCategoryPath } from '~/constants/siteRoutes'
import { UiTextTag } from '~/utils/ui/enums'

/** Translates a key in the active language. */
const { t, locale } = useI18n()

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()

/** Operator-set site name that the SEO copy interpolates as `{site}`. */
const { name: siteName } = useSiteIdentity()

useSeo({
  title: t('seo.faq.title', { site: siteName.value }),
  description: t('seo.faq.description', { site: siteName.value }),
  keywords: t('seo.faq.keywords', { site: siteName.value }),
  type: SeoPageType.Website,
  path: SITE_FAQ_PATH
})

/** The storefront content: testimonials, partners, projects and FAQs. */
const storefront = useStorefrontStore()

// The questions are read before the structured data is built, and again when the language changes.
/** Whether the read is running, and the action that reads again. */
const { pending, refresh } = await useAsyncData('storefront:faqs', () => storefront.loadFaqs(), { watch: [locale] })

/** Every question in the active language. */
const faqs = computed<FAQ[]>(() => storefront.faqs)

/** The sentence of a failed read, or empty. */
const loadError = computed(() => storefront.errors[StorefrontSection.Faqs])

/** The text typed into the hero search. */
const query = ref('')

/** The questions whose question or answer contains the typed text (all of them while it is empty). */
const matches = computed(() => {
  const needle = query.value.trim().toLowerCase()
  return needle
    ? faqs.value.filter(faq => faq.question.toLowerCase().includes(needle) || faq.answer.toLowerCase().includes(needle))
    : faqs.value
})

/** Questions per topic, for the chips in the hero. */
const counts = computed(() => Object.fromEntries(Object.values(FaqCategory).map(category => [
  category,
  faqs.value.filter(faq => faq.category === category).length,
])) as Record<FaqCategory, number>)

/** The matching questions grouped by topic, in topic order, empty groups left out. */
const groups = computed(() => Object.values(FaqCategory)
  .map(category => ({
    category,
    slug: faqCategorySlug(category),
    items: matches.value.filter(faq => faq.category === category),
  }))
  .filter(group => group.items.length))

/** Builder and publisher of the FAQ structured data. */
const { faqSchema, injectSchema } = useSchemaOrg()

/** Every question and answer in the active language, for the FAQ structured data. */
const faqData = computed(() => storefront.faqs.map(faq => ({ question: faq.question, answer: faq.answer })))
injectSchema(faqSchema(faqData.value))
</script>
