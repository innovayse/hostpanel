<template>
  <UiStack gap="none" data-testid="kb-page">
    <!-- Hero / Search -->
    <KbSupportHero
      :eyebrow="t('kb.badge')"
      :icon="LifeBuoy"
      :highlight="t('kb.title')"
      :subtitle="t('kb.subtitle')"
      testid="kb-hero"
      heading-testid="kb-heading"
    >
      <KbSupportSearch
        v-model="searchQuery"
        :placeholder="t('kb.searchPlaceholder')"
        :submit-label="t('ui.searchButton')"
        testid="kb-search"
        @submit="doSearch"
        @clear="clearSearch"
      />
      <template #footer>
        <UiText v-if="!searched && searchQuery.trim()" :as="UiTextTag.Span" size="xs" tone="subtle" class="rd-pop" data-testid="kb-instant-hint">
          {{ t('rdSupport.kb.instantHint') }}
        </UiText>
        <template v-else-if="categories.length">
          <UiText :as="UiTextTag.Span" class="rd-chip">
            <FolderOpen :size="14" :stroke-width="2" />
            {{ t('rdSupport.kb.categoryCount', { n: categories.length }) }}
          </UiText>
          <UiText :as="UiTextTag.Span" class="rd-chip">
            <FileText :size="14" :stroke-width="2" />
            {{ t('rdSupport.kb.articleCount', { n: totalArticles }) }}
          </UiText>
          <UiButton :to="localePath(SITE_FAQ_PATH)" variant="bare" pill class="rd-chip" data-testid="kb-hero-faq">
            <HelpCircle :size="14" :stroke-width="2" class="mr-2" />
            {{ t('faq.title') }}
          </UiButton>
        </template>
      </template>
    </KbSupportHero>

    <!-- Content -->
    <UiSection padding="sm">
      <UiStack gap="xl" class="w-full">
        <!-- Search results -->
        <template v-if="searched">
          <UiStack direction="row" justify="between" align="center" wrap gap="sm">
            <UiHeading :level="2" size="subsection" class="flex items-center gap-2" data-testid="kb-search-count">
              <Search :size="18" :stroke-width="2" class="text-text-accent" />
              {{ searchResults.length }} {{ t('kb.articles') }}
            </UiHeading>
            <UiButton
              variant="ghost"
              size="sm"
              :hint="t('ui.clearSearch')"
              data-testid="kb-clear-search"
              @click="clearSearch"
            >
              <X :size="14" :stroke-width="2" class="mr-1.5" />
              {{ t('common.clear') }}
            </UiButton>
          </UiStack>

          <UiCard v-if="searchPending" padding="none" class="overflow-hidden" data-testid="kb-search-loading">
            <UiStack gap="none" class="divide-y divide-border-subtle">
              <UiStack v-for="i in 5" :key="i" direction="row" gap="md" align="center" class="px-5 py-4">
                <UiSkeleton shape="block" class="!h-10 !w-10 shrink-0" />
                <UiStack gap="xs" class="flex-1">
                  <UiSkeleton width="heading" />
                  <UiSkeleton />
                </UiStack>
              </UiStack>
            </UiStack>
          </UiCard>

          <UiCard v-else-if="!searchResults.length" class="relative overflow-hidden rd-rise" data-testid="kb-search-empty">
            <UiDecor class="-top-24 left-1/2 h-56 w-72 -translate-x-1/2 rounded-full bg-primary-500/10 blur-3xl" />
            <UiEmptyState :icon="SearchX" :title="t('kb.noResults')" :description="t('rdSupport.search.noMatchHint')">
              <UiStack direction="row" wrap justify="center" gap="xs">
                <UiButton variant="subtle" data-testid="kb-search-empty-clear" @click="clearSearch">
                  <X :size="14" :stroke-width="2" class="mr-1.5" />
                  {{ t('rdSupport.search.clear') }}
                </UiButton>
                <UiButton :to="localePath(SITE_CONTACT_PATH)" variant="primary" data-testid="kb-search-empty-contact">
                  <MessageSquare :size="14" :stroke-width="2" class="mr-1.5" />
                  {{ t('common.contactUs') }}
                </UiButton>
              </UiStack>
            </UiEmptyState>
          </UiCard>

          <UiCard
            v-else
            padding="none"
            class="overflow-hidden rd-rise"
            data-testid="kb-search-results"
          >
            <UiStack gap="none" class="divide-y divide-border-subtle [.tpl-classic_&]:divide-classic-border">
              <KbArticleRow v-for="article in searchResults" :key="article.id" :article="article" />
            </UiStack>
          </UiCard>
        </template>

        <!-- Default: categories + the first page of articles -->
        <!-- The landing read failed: say why and offer to read again, never the empty text. The wrapper carries
             `kb-load-error` and the panel's `kb` base gives its button `kb-retry`. -->
        <UiStack v-else-if="!landingPending && loadError" gap="none" data-testid="kb-load-error">
          <UiErrorPanel :message="loadError" retryable testid="kb" @retry="refreshLanding()" />
        </UiStack>

        <template v-else>
          <!-- Categories grid -->
          <UiStack gap="lg" data-testid="kb-categories">
            <UiStack direction="row" justify="between" align="end" gap="sm">
              <UiStack gap="none">
                <UiText :as="UiTextTag.Span" class="rd-eyebrow">{{ t('rdSupport.kb.browseEyebrow') }}</UiText>
                <UiHeading :level="2" size="section">{{ t('kb.categories') }}</UiHeading>
              </UiStack>
            </UiStack>

            <UiGrid v-if="catPending" cols="3">
              <UiCard v-for="i in 6" :key="i" padding="lg">
                <UiStack gap="md">
                  <UiSkeleton shape="block" class="!h-12 !w-12" />
                  <UiSkeleton width="heading" />
                  <UiSkeleton class="!w-1/3" />
                </UiStack>
              </UiCard>
            </UiGrid>

            <UiCard v-else-if="!visibleCategories.length" class="rd-rise" data-testid="kb-categories-empty">
              <UiEmptyState
                :icon="searchQuery.trim() ? SearchX : FolderOpen"
                :title="searchQuery.trim() ? t('rdSupport.search.noMatch', { q: searchQuery.trim() }) : t('kb.empty')"
                :description="searchQuery.trim() ? t('rdSupport.kb.pressEnter') : undefined"
              />
            </UiCard>

            <UiGrid v-else cols="3">
              <UiScrollReveal v-for="(cat, index) in visibleCategories" :key="cat.name" :step="index">
                <KbCategoryCard
                  :name="cat.name"
                  :to="localePath(siteKnowledgebaseCategoryPath(kbCategorySlug(cat.name)))"
                  :count-label="`${cat.articleCount} ${cat.articleCount === 1 ? t('kb.article') : t('kb.articles')}`"
                  :action-label="t('rdSupport.kb.browse')"
                  :description="previewOf(cat.name)"
                  :testid="`kb-category-card-${kbCategorySlug(cat.name)}`"
                />
              </UiScrollReveal>
            </UiGrid>
          </UiStack>

          <!-- The first page of published articles -->
          <UiStack gap="lg" data-testid="kb-articles">
            <UiStack gap="none">
              <UiText :as="UiTextTag.Span" class="rd-eyebrow">{{ t('rdSupport.kb.latestEyebrow') }}</UiText>
              <UiHeading :level="2" size="section">{{ t('kb.articlesHeading') }}</UiHeading>
            </UiStack>

            <UiCard v-if="artPending" padding="none" class="overflow-hidden">
              <UiStack gap="none" class="divide-y divide-border-subtle">
                <UiStack v-for="i in 5" :key="i" direction="row" gap="md" align="center" class="px-5 py-4">
                  <UiSkeleton shape="block" class="!h-10 !w-10 shrink-0" />
                  <UiStack gap="xs" class="flex-1">
                    <UiSkeleton width="heading" />
                    <UiSkeleton />
                  </UiStack>
                </UiStack>
              </UiStack>
            </UiCard>

            <UiCard v-else-if="!visibleArticles.length" class="rd-rise" data-testid="kb-articles-empty">
              <UiEmptyState
                :icon="searchQuery.trim() ? SearchX : FileText"
                :title="searchQuery.trim() ? t('rdSupport.search.noMatch', { q: searchQuery.trim() }) : t('kb.empty')"
                :description="searchQuery.trim() ? t('rdSupport.kb.pressEnter') : undefined"
              >
                <UiButton v-if="searchQuery.trim()" variant="primary" data-testid="kb-search-everything" @click="doSearch">
                  <Search :size="14" :stroke-width="2" class="mr-1.5" />
                  {{ t('rdSupport.kb.searchEverywhere') }}
                </UiButton>
              </UiEmptyState>
            </UiCard>

            <UiScrollReveal v-else>
              <UiCard padding="none" class="overflow-hidden">
                <UiStack gap="none" class="divide-y divide-border-subtle [.tpl-classic_&]:divide-classic-border">
                  <KbArticleRow v-for="article in visibleArticles" :key="article.id" :article="article" />
                </UiStack>
              </UiCard>
            </UiScrollReveal>
          </UiStack>

          <FaqContactCard
            :title="t('faq.cta.title')"
            :description="t('faq.cta.description')"
            :secondary-to="SITE_FAQ_PATH"
            :secondary-label="t('faq.title')"
            :secondary-icon="HelpCircle"
          />
        </template>
      </UiStack>
    </UiSection>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Public knowledgebase index page.
 * Shows the categories grid and the first page of published articles; typing in the hero search narrows both at once
 * (on what is already loaded), and submitting runs the full search across the knowledgebase.
 * Supports live search via query param.
 */

import { FileText, FolderOpen, HelpCircle, LifeBuoy, MessageSquare, Search, SearchX, X } from 'lucide-vue-next'
import { storeToRefs } from 'pinia'
import FaqContactCard from '~/components/faq/FaqContactCard.vue'
import KbArticleRow from '~/components/kb/ArticleRow.vue'
import KbCategoryCard from '~/components/kb/CategoryCard.vue'
import KbSupportHero from '~/components/kb/SupportHero.vue'
import KbSupportSearch from '~/components/kb/SupportSearch.vue'
import { useContentStore } from '~/stores/content'
import type { KbArticleSummary } from '~/types/kbarticlesummary'
import type { KbCategory } from '~/types/kbcategory'
import { kbCategorySlug } from '~/utils/kbCategory'
import { SITE_CONTACT_PATH, SITE_FAQ_PATH, siteKnowledgebaseCategoryPath } from '~/constants/siteRoutes'
import { UiTextTag } from '~/utils/ui/enums'

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()
/** The current route. */
const route = useRoute()
/** Router, used to keep the search in the URL. */
const router = useRouter()
/** Translates a key in the active language; `locale` is that language. */
const { t, locale } = useI18n()

useSeoMeta({
  title: t('kb.title'),
  description: t('kb.subtitle')
})

// Categories and the first page of articles, read through the content store; a language change reads them again.
/** The content store that owns the lists this page renders. */
const content = useContentStore()
/** Whether the landing read is still running, and the action that reads it again. */
const { pending: landingPending, refresh: refreshLanding } = await useAsyncData(
  'kb:landing',
  () => Promise.all([content.loadKbCategories(), content.loadLandingArticles()]),
  { watch: [locale] }
)

/**
 * The sentence for a failed read, kept by the content store (it catches the failure, so the
 * async data never carries an error of its own); empty when the read succeeded.
 */
const { error: loadError } = storeToRefs(content)

/** The categories grid and the article list are loaded together, so they share one pending flag. */
const catPending = landingPending

/** Same flag for the article list. */
const artPending = landingPending

/** All top-level categories */
const categories = computed<KbCategory[]>(() => content.kbCategories)

/** The first page of published articles, no category filter. */
const landingArticles = computed<KbArticleSummary[]>(() => content.landingArticles)

/** Articles across every category, for the hero chip. */
const totalArticles = computed(() => categories.value.reduce((sum, cat) => sum + cat.articleCount, 0))

// ── Search ──────────────────────────────────────────────────────────────────

/** The text in the search box; starts from `?q=` so a shared link repeats the search. */
const searchQuery = ref(String(route.query.q ?? ''))

/** Whether the results view (rather than the landing view) is showing. */
const searched = ref(!!route.query.q)

/** Whether a search is in flight. */
const searchPending = computed(() => content.searching)

/** The articles the last search found. */
const searchResults = computed<KbArticleSummary[]>(() => content.searchResults)

/** The typed text, trimmed and lower-cased, for the instant filter. */
const needle = computed(() => searchQuery.value.trim().toLowerCase())

/** The landing articles that match the typed text (all of them while the box is empty). */
const visibleArticles = computed(() => landingArticles.value.filter(article => !needle.value
  || article.title.toLowerCase().includes(needle.value)
  || article.excerpt.toLowerCase().includes(needle.value)))

/** The categories whose name, or one of whose loaded articles, matches the typed text. */
const visibleCategories = computed(() => categories.value.filter(cat => !needle.value
  || cat.name.toLowerCase().includes(needle.value)
  || visibleArticles.value.some(article => article.category === cat.name)))

/**
 * A line under a category card: the titles of its first loaded articles.
 *
 * @param name - The category's name.
 * @returns Up to two article titles joined by a dot, or undefined when none is loaded.
 */
const previewOf = (name: string): string | undefined => {
  const titles = landingArticles.value.filter(article => article.category === name).slice(0, 2).map(article => article.title)
  return titles.length ? titles.join(' · ') : undefined
}

/** Clear search and return to default view */
const clearSearch = (): void => {
  searchQuery.value = ''
  searched.value = false
  content.clearSearch()
  router.replace({ query: {} })
}

/** Run search and update URL query string */
const doSearch = async (): Promise<void> => {
  if (!searchQuery.value.trim()) {
    clearSearch()
    return
  }
  searched.value = true
  router.replace({ query: { q: searchQuery.value } })
  await content.searchArticles(searchQuery.value)
}

// Re-run search if page is loaded with ?q= param
onMounted(async () => {
  if (route.query.q) {
    await content.searchArticles(searchQuery.value)
  }
})

// Editing the text after a full search goes back to the instant view, so the lists follow every keystroke again.
watch(searchQuery, (value) => {
  if (searched.value && value.trim() !== String(route.query.q ?? '').trim()) {
    searched.value = false
    content.clearSearch()
    router.replace({ query: {} })
  }
})
</script>
