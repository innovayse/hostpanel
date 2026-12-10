<template>
  <UiStack gap="none" data-testid="faq-category-page">
    <KbSupportHero
      :eyebrow="t('faq.badge')"
      :icon="HelpCircle"
      :title="t(`seo.faqCategory.${slug}.h1`)"
      :subtitle="t(`seo.faqCategory.${slug}.description`)"
      compact
      testid="faq-category-hero"
    >
      <template #breadcrumbs>
        <UiBreadcrumbs
          :items="breadcrumbs"
          container-class="justify-center"
        />
      </template>

      <KbSupportSearch
        v-if="categoryFaqs.length > 3"
        v-model="query"
        :placeholder="t('rdSupport.faq.searchPlaceholder')"
        testid="faq-category-search"
      />

      <template #footer>
        <!-- Other categories -->
        <FaqCategoryNav :active="category" show-all :counts="counts" />
      </template>
    </KbSupportHero>

    <!-- FAQs for this category -->
    <UiSection padding="sm">
      <UiStack class="w-full" gap="xl">
        <!-- Empty state -->
        <UiCard v-if="visible.length === 0" class="relative overflow-hidden rd-rise" data-testid="faq-empty">
          <UiDecor class="-top-24 left-1/2 h-56 w-72 -translate-x-1/2 rounded-full bg-primary-500/10 blur-3xl" />
          <UiEmptyState
            :icon="query ? SearchX : HelpCircle"
            :title="query ? t('rdSupport.search.noMatch', { q: query }) : t('faq.noResults')"
            :description="query ? t('rdSupport.faq.noMatchHint') : undefined"
          >
            <UiButton v-if="query" variant="subtle" data-testid="faq-clear-search" @click="query = ''">
              <X :size="14" :stroke-width="2" class="mr-1.5" />
              {{ t('rdSupport.search.clear') }}
            </UiButton>
            <UiButton v-else :to="localePath(SITE_FAQ_PATH)" variant="ghost" data-testid="faq-view-all">
              {{ t('faq.viewAll') }}
            </UiButton>
          </UiEmptyState>
        </UiCard>

        <!-- FAQ accordion -->
        <FaqAccordion
          v-else
          :key="query"
          :items="visible"
          open-first
        />

        <!-- Back to all FAQs -->
        <UiStack align="center">
          <UiButton
            :to="localePath(SITE_FAQ_PATH)"
            variant="subtle"
            size="lg"
            pill
            :hint="t('faq.backToAll')"
            data-testid="faq-back-to-all"
          >
            <ArrowLeft :size="16" :stroke-width="2" class="mr-2" />
            {{ t('common.back') }}
          </UiButton>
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
 * FAQ topic page: the questions of one topic as a smooth accordion under a compact hero (breadcrumbs, an instant
 * filter once the topic is long enough, the topic links), with its own SEO tags and structured data. An unknown topic
 * is a 404.
 */
import { ArrowLeft, BookOpen, HelpCircle, SearchX, X } from 'lucide-vue-next'
import FaqAccordion from '~/components/faq/FaqAccordion.vue'
import FaqCategoryNav from '~/components/faq/FaqCategoryNav.vue'
import FaqContactCard from '~/components/faq/FaqContactCard.vue'
import KbSupportHero from '~/components/kb/SupportHero.vue'
import KbSupportSearch from '~/components/kb/SupportSearch.vue'
import { useStorefrontStore } from '~/stores/storefront'
import { FaqCategory } from '~/types/faqcategory'
import { SeoPageType } from '~/types/seopagetype'
import { faqCategoryFromParam, faqCategorySlug } from '~/utils/faqCategory'
import { SITE_FAQ_PATH, SITE_KNOWLEDGEBASE_PATH, siteFaqCategoryPath } from '~/constants/siteRoutes'

/** The current route. */
const route = useRoute()
/** Translates a key in the active language. */
const { t, locale } = useI18n()

/** Operator-set site name that the SEO copy interpolates as `{site}`. */
const { name: siteName } = useSiteIdentity()

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()

/** The storefront content: testimonials, partners, projects and FAQs. */
const storefront = useStorefrontStore()

// An unknown topic is a 404 on every navigation, including a param change on the same page
definePageMeta({
  validate: to => faqCategoryFromParam(to.params.category as string | string[] | undefined) !== undefined
})

/** The topic named by the first render's route slug, or `undefined` when the slug names none. */
const initial = faqCategoryFromParam(route.params.category as string | string[] | undefined)

// 404 if the route names a topic that does not exist
if (initial === undefined) {
  throw createError({ statusCode: 404, statusMessage: 'FAQ category not found' })
}

/** The topic named by the route; follows the route when its parameter changes. */
const category = computed<FaqCategory>(() => faqCategoryFromParam(route.params.category as string | string[] | undefined) ?? initial)

/** The topic's lowercase slug: the URL segment and the locale-key suffix. */
const slug = computed(() => faqCategorySlug(category.value))

// The questions are read before the structured data is built, and again when the language changes.
await useAsyncData('storefront:faqs', () => storefront.loadFaqs(), { watch: [locale] })

/** The trail above the title: the FAQ landing page, then this topic. */
const breadcrumbs = computed(() => [
  { label: t('faq.title'), to: localePath(SITE_FAQ_PATH) },
  { label: t(`faq.categories.${slug.value}`) }
])

/** The questions of this topic, already worded in the active language by the API. */
const categoryFaqs = computed(() => storefront.faqsIn(category.value))

/** Questions per topic, for the chips in the hero. */
const counts = computed(() => Object.fromEntries(Object.values(FaqCategory).map(value => [
  value,
  storefront.faqsIn(value).length,
])) as Record<FaqCategory, number>)

/** The text typed into the filter. */
const query = ref('')

/** The questions of this topic that match the filter (all of them while it is empty). */
const visible = computed(() => {
  const needle = query.value.trim().toLowerCase()
  return needle
    ? categoryFaqs.value.filter(faq => faq.question.toLowerCase().includes(needle) || faq.answer.toLowerCase().includes(needle))
    : categoryFaqs.value
})

// Per-category SEO
useSeo({
  title: t(`seo.faqCategory.${slug.value}.title`, { site: siteName.value }),
  description: t(`seo.faqCategory.${slug.value}.description`, { site: siteName.value }),
  keywords: t(`seo.faqCategory.${slug.value}.keywords`, { site: siteName.value }),
  type: SeoPageType.Website,
  path: siteFaqCategoryPath(slug.value)
})

// FAQ schema.org for this category only
/** Builder and publisher of the FAQ structured data. */
const { faqSchema, injectSchema } = useSchemaOrg()
injectSchema(faqSchema(categoryFaqs.value.map(faq => ({ question: faq.question, answer: faq.answer }))))
</script>
