<template>
  <UiStack gap="none" data-testid="kb-category-page">
    <KbSupportHero
      :eyebrow="t('kb.title')"
      :icon="BookOpen"
      :title="categoryName || t('kb.title')"
      :subtitle="category ? t('kb.categorySeoDescription', { category: categoryName }) : undefined"
      compact
      testid="kb-category-hero"
      :heading-testid="category ? 'kb-category-heading' : undefined"
    >
      <template #breadcrumbs>
        <UiBreadcrumbs :items="breadcrumbs" container-class="justify-center" />
      </template>
      <template v-if="category" #mark>
        <KbTopicTile :name="categoryName" class="rd-float" />
      </template>

      <KbSupportSearch
        v-if="articles.length > 3"
        v-model="filter"
        :placeholder="t('rdSupport.kb.filterPlaceholder', { category: categoryName })"
        testid="kb-category-filter"
      />

      <template v-if="category" #footer>
        <UiText :as="UiTextTag.Span" class="rd-chip" data-testid="kb-category-count">
          <FileText :size="14" :stroke-width="2" />
          {{ articles.length }} {{ t('kb.articles') }}
        </UiText>
      </template>
    </KbSupportHero>

    <UiSection padding="sm">
      <UiStack class="w-full" gap="lg">
        <!-- Loading -->
        <UiCard v-if="pending" padding="none" class="overflow-hidden" data-testid="kb-category-loading">
          <UiStack gap="none" class="divide-y divide-border-subtle">
            <UiStack v-for="i in 6" :key="i" direction="row" gap="md" align="center" class="px-5 py-4">
              <UiSkeleton shape="block" class="!h-10 !w-10 shrink-0" />
              <UiStack gap="xs" class="flex-1">
                <UiSkeleton width="heading" />
                <UiSkeleton />
              </UiStack>
            </UiStack>
          </UiStack>
        </UiCard>

        <!-- The read failed: say why and offer to read again, never the empty text. The wrapper carries
             `kb-category-error` and the panel's `kb-category` base gives its button `kb-category-retry`. -->
        <UiStack v-else-if="loadError" gap="none" data-testid="kb-category-error">
          <UiErrorPanel :message="loadError" retryable testid="kb-category" @retry="retry()" />
        </UiStack>

        <!-- Empty: none in the category, or none matches the filter -->
        <UiCard v-else-if="!visible.length" class="relative overflow-hidden rd-rise" data-testid="kb-category-empty">
          <UiDecor class="-top-24 left-1/2 h-56 w-72 -translate-x-1/2 rounded-full bg-primary-500/10 blur-3xl" />
          <UiEmptyState
            :icon="filter ? SearchX : FileText"
            :title="filter ? t('rdSupport.search.noMatch', { q: filter }) : t('kb.empty')"
            :description="filter ? t('rdSupport.search.noMatchHint') : undefined"
          >
            <UiButton v-if="filter" variant="subtle" data-testid="kb-category-clear-filter" @click="filter = ''">
              <X :size="14" :stroke-width="2" class="mr-1.5" />
              {{ t('rdSupport.search.clear') }}
            </UiButton>
            <UiButton v-else :to="localePath(SITE_KNOWLEDGEBASE_PATH)" variant="subtle" data-testid="kb-category-empty-back">
              <ArrowLeft :size="14" :stroke-width="2" class="mr-1.5" />
              {{ t('kb.backToKb') }}
            </UiButton>
          </UiEmptyState>
        </UiCard>

        <!-- Articles list -->
        <UiScrollReveal v-else>
          <UiCard
            padding="none"
            class="overflow-hidden"
            data-testid="kb-category-articles"
          >
            <UiStack gap="none" class="divide-y divide-border-subtle [.tpl-classic_&]:divide-classic-border">
              <KbArticleRow v-for="article in visible" :key="article.id" :article="article" />
            </UiStack>
          </UiCard>
        </UiScrollReveal>

        <!-- Back link -->
        <UiButton
          :to="localePath(SITE_KNOWLEDGEBASE_PATH)"
          variant="ghost"
          class="self-start"
          :hint="t('kb.backToKb')"
          data-testid="kb-back"
        >
          <ArrowLeft :size="16" :stroke-width="2" class="mr-2" />
          {{ t('common.back') }}
        </UiButton>
      </UiStack>
    </UiSection>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Knowledgebase category page.
 * Lists all articles of the category the route slug names, under a compact hero with the category's tile and an
 * instant filter (shown once the list is long enough to need one). An unknown slug is a 404 only once the
 * categories were read; a failed category read shows the API sentence with a retry instead, under the plain
 * knowledgebase title rather than a category heading.
 */

import { ArrowLeft, BookOpen, FileText, SearchX, X } from 'lucide-vue-next'
import { storeToRefs } from 'pinia'
import KbArticleRow from '~/components/kb/ArticleRow.vue'
import KbSupportHero from '~/components/kb/SupportHero.vue'
import KbSupportSearch from '~/components/kb/SupportSearch.vue'
import KbTopicTile from '~/components/kb/TopicTile.vue'
import { useContentStore } from '~/stores/content'
import type { KbArticleSummary } from '~/types/kbarticlesummary'
import type { KbCategory } from '~/types/kbcategory'
import { SeoPageType } from '~/types/seopagetype'
import { kbCategorySlug } from '~/utils/kbCategory'
import { SITE_KNOWLEDGEBASE_PATH, siteKnowledgebaseCategoryPath } from '~/constants/siteRoutes'
import { UiTextTag } from '~/utils/ui/enums'

/** The current route. */
const route = useRoute()

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()
/** Translates a key in the active language; `locale` is that language. */
const { t, locale } = useI18n()

/** The category slug the route names. */
const slug = computed(() => String(route.params.id))

// Categories first: the slug only becomes a category, and so an articles query, once they are known.
/** The content store that owns the lists this page renders. */
const content = useContentStore()

/** Reads the categories again; used by {@link retry} after a failed read. */
const { refresh: refreshCategories } = await useAsyncData('kb:categories', () => content.loadKbCategories(), { watch: [locale] })

/**
 * The sentence for a failed read, kept by the content store (it catches the failure, so the
 * async data never carries an error of its own); empty when the read succeeded.
 */
const { error: loadError } = storeToRefs(content)

/** The category the slug names, or null when no category has that slug or the categories failed to load. */
const found = computed<KbCategory | null>(() => content.categoryBySlug(slug.value))

/**
 * Builds the 404 for a slug that the loaded categories do not contain.
 *
 * @returns The 404 error for this page.
 */
const notFound = () => createError({ statusCode: 404, statusMessage: 'Knowledgebase category not found' })

// 404 only when the categories were read and none has this slug; a failed read is an error state.
if (found.value === null && !loadError.value) {
  throw notFound()
}

/** The last category the route resolved to; kept while a later read fails. */
const resolved = ref<KbCategory | null>(found.value)

/** The category the route names; follows the route when its parameter changes, null until one resolves. */
const category = computed<KbCategory | null>(() => found.value ?? resolved.value)

/** The category's name, as the backend sends it; empty while no category is resolved. */
const categoryName = computed(() => category.value?.name ?? '')

/**
 * Reads the articles of the resolved category; without one there is nothing to ask for.
 *
 * @returns The articles of the category; empty while no category is resolved.
 */
const loadArticles = async (): Promise<KbArticleSummary[]> =>
  category.value ? content.loadCategoryArticles(category.value.name) : []

/** Fetch the articles of this category; the key follows the slug and a language change reads them again. `refresh` reads them again after a failure. */
const { pending, refresh } = await useAsyncData(
  () => `kb:category:${slug.value}`,
  loadArticles,
  { watch: [locale] }
)

/**
 * Reads again after a failure: the categories first when they are what failed, then the
 * articles. A slug the now-loaded categories do not contain becomes the 404 page.
 */
const retry = async (): Promise<void> => {
  if (category.value === null) {
    await refreshCategories()
    if (found.value === null) {
      if (!loadError.value) {
        showError(notFound())
      }
      return
    }
    resolved.value = found.value
  }
  await refresh()
}

/** The articles of this category. */
const articles = computed<KbArticleSummary[]>(() => content.articlesFor(categoryName.value))

/** The text typed into the hero filter. */
const filter = ref('')

/** The articles that match the filter (all of them while it is empty). */
const visible = computed(() => {
  const needle = filter.value.trim().toLowerCase()
  return needle
    ? articles.value.filter(article => article.title.toLowerCase().includes(needle) || article.excerpt.toLowerCase().includes(needle))
    : articles.value
})

/** The trail above the title: the knowledgebase, then this category. */
const breadcrumbs = computed(() => [
  { label: t('kb.title'), to: localePath(SITE_KNOWLEDGEBASE_PATH) },
  ...(categoryName.value ? [{ label: categoryName.value }] : []),
])

/** The page path in the default language, built on the canonical slug of the category. */
const pagePath = computed(() => siteKnowledgebaseCategoryPath(kbCategorySlug(categoryName.value)))

/** Page title: the category inside the knowledgebase. */
const seoTitle = computed(() => t('kb.categorySeoTitle', { category: categoryName.value }))

/** Meta description of the category page. */
const seoDescription = computed(() => t('kb.categorySeoDescription', { category: categoryName.value }))

useSeo({
  title: seoTitle.value,
  description: seoDescription.value,
  type: SeoPageType.Website,
  path: pagePath.value
})

// Breadcrumb structured data: the knowledgebase, then this category.
/** Builder and publisher of the breadcrumb structured data. */
const { breadcrumbSchema, injectSchema } = useSchemaOrg()
injectSchema(breadcrumbSchema([
  { name: t('kb.title'), url: localePath(SITE_KNOWLEDGEBASE_PATH) },
  { name: categoryName.value, url: localePath(pagePath.value) }
]))
</script>
