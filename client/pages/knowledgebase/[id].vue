<template>
  <UiStack gap="none" data-testid="kb-article-page">
    <!-- Loading -->
    <UiSection v-if="pending" padding="sm" data-testid="kb-article-loading">
      <UiStack gap="lg" class="w-full">
        <UiCard padding="xl">
          <UiStack gap="md">
            <UiSkeleton class="!w-1/3" />
            <UiSkeleton shape="block" class="h-10" width="three-quarters" />
            <UiSkeleton class="!w-1/4" />
          </UiStack>
        </UiCard>
        <UiCard padding="xl">
          <UiSkeleton :lines="8" />
        </UiCard>
      </UiStack>
    </UiSection>

    <!-- Article -->
    <KbArticleLayout
      v-else-if="article"
      :title="article.title"
      :html="article.body ?? ''"
      :breadcrumbs="breadcrumbs"
      testid="kb-article"
      heading-testid="kb-article-heading"
    >
      <template #mark>
        <KbTopicTile :name="categoryName" :icon="categoryName ? undefined : BookOpen" />
      </template>
      <template #meta>
        <UiText v-if="article.dateupdated" :as="UiTextTag.Span" class="rd-chip !min-h-[28px] !text-xs" data-testid="kb-article-updated">
          <Calendar :size="13" :stroke-width="2" />
          {{ t('kb.lastUpdated') }}: {{ article.dateupdated }}
        </UiText>
        <UiText v-if="article.views" :as="UiTextTag.Span" class="rd-chip !min-h-[28px] !text-xs" data-testid="kb-article-views">
          <Eye :size="13" :stroke-width="2" />
          {{ article.views }} {{ t('kb.views') }}
        </UiText>
      </template>

      <template #after>
        <!-- Was this helpful? -->
        <UiScrollReveal>
          <KbHelpfulVote v-model="vote" />
        </UiScrollReveal>

        <UiButton
          :to="localePath(backPath)"
          variant="ghost"
          class="self-start"
          :hint="t('kb.backToKb')"
          data-testid="kb-back"
        >
          <ArrowLeft :size="16" :stroke-width="2" class="mr-2" />
          {{ t('common.back') }}
        </UiButton>
      </template>

      <template #aside>
        <!-- Related articles, when the store already holds the article's neighbours -->
        <UiCard v-if="related.length" padding="none" class="overflow-hidden" data-testid="kb-related">
          <UiText :as="UiTextTag.Span" class="rd-eyebrow block px-5 pb-1 pt-5">
            {{ t('rdSupport.article.related') }}
          </UiText>
          <UiStack gap="none" class="divide-y divide-border-subtle pb-1">
            <KbArticleRow v-for="other in related" :key="other.id" :article="other" compact />
          </UiStack>
        </UiCard>

        <!-- Still stuck: the way to a person -->
        <UiCard padding="md" class="relative overflow-hidden" data-testid="kb-article-help">
          <UiDecor class="-right-10 -top-10 h-28 w-28 rounded-full bg-secondary-500/15 blur-2xl" />
          <UiStack gap="sm" class="relative">
            <UiTile :icon="LifeBuoy" size="lg" :tone="UiTone.Primary" />
            <UiText weight="semibold">{{ t('rdSupport.help.title') }}</UiText>
            <UiText size="sm" tone="subtle">{{ t('rdSupport.help.text') }}</UiText>
            <UiButton :to="localePath(SITE_CONTACT_PATH)" variant="primary" size="sm" class="self-start" data-testid="kb-article-contact">
              <MessageSquare :size="14" :stroke-width="2" class="mr-1.5" />
              {{ t('common.contactUs') }}
            </UiButton>
          </UiStack>
        </UiCard>
      </template>
    </KbArticleLayout>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Knowledgebase article detail page.
 * Fetches a single article by ID and renders the full HTML body from the API in the shared reading layout (breadcrumbs,
 * read time, table of contents, the helpful vote, related articles when the store already holds them). An article that
 * does not exist or is not published is a real 404, not a page that says so with a 200; a read that
 * fails any other way keeps the upstream status (502 without an answer), so it is not taken for gone.
 */

import { ArrowLeft, BookOpen, Calendar, Eye, LifeBuoy, MessageSquare } from 'lucide-vue-next'
import KbArticleLayout from '~/components/kb/ArticleLayout.vue'
import KbArticleRow from '~/components/kb/ArticleRow.vue'
import KbHelpfulVote from '~/components/kb/HelpfulVote.vue'
import KbTopicTile from '~/components/kb/TopicTile.vue'
import { useContentStore } from '~/stores/content'
import type { KbArticleSummary } from '~/types/kbarticlesummary'
import type { KbVote } from '~/types/kbvote'
import { SeoPageType } from '~/types/seopagetype'
import { kbCategorySlug } from '~/utils/kbCategory'
import { pageLoadError } from '~/utils/pageLoadError'
import { detailTitle } from '~/utils/seoTitle'
import { SITE_CONTACT_PATH, SITE_KNOWLEDGEBASE_PATH, siteKnowledgebaseCategoryPath } from '~/constants/siteRoutes'
import { UiTextTag, UiTone } from '~/utils/ui/enums'

/** How many related articles the side column lists. */
const RELATED_LIMIT = 5

/** The current route. */
const route = useRoute()

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()
/** Translates a key in the active language; `locale` is that language. */
const { t, locale } = useI18n()

// The article, read through the content store; the key follows the route, so a new article is
// read, and a language change reads it again.
/** The content store that owns the lists this page renders. */
const content = useContentStore()
/** Whether the read is still running. */
const { pending } = await useAsyncData(
  () => `kb:article:${String(route.params.id)}`,
  () => content.loadArticle(String(route.params.id)),
  { watch: [locale] }
)

/** The article the route names, once the store has it. */
const article = computed(() => content.articleFor(String(route.params.id)))

/** Local helpful vote state (UI only, no API submission) */
const vote = ref<KbVote | null>(null)

// The article is read before the head and the status decision, so a crawler sees the final status:
// 404 when the backend has no such article, the upstream status when the read itself failed.
if (!pending.value && !article.value) {
  throw pageLoadError(content.errorStatus, 'Article not found')
}

/**
 * This article's listing row among those the store already holds (the landing list, a category list or the last
 * search), which carries its category; null on a direct visit.
 */
const summary = computed<KbArticleSummary | null>(() => {
  const id = String(route.params.id)
  const pools = [content.landingArticles, content.searchResults, ...Object.values(content.articlesByCategory)]
  for (const pool of pools) {
    const found = pool.find(entry => String(entry.id) === id)
    if (found) {
      return found
    }
  }
  return null
})

/** The article's category name when known, else empty. */
const categoryName = computed(() => summary.value?.category ?? '')

/** Where the way back leads: the article's category when known, else the knowledgebase. */
const backPath = computed(() => (categoryName.value ? siteKnowledgebaseCategoryPath(kbCategorySlug(categoryName.value)) : SITE_KNOWLEDGEBASE_PATH))

/** The trail above the title: the knowledgebase, its category when known, then this article. */
const breadcrumbs = computed(() => [
  { label: t('kb.title'), to: localePath(SITE_KNOWLEDGEBASE_PATH) },
  ...(categoryName.value ? [{ label: categoryName.value, to: localePath(backPath.value) }] : []),
  { label: article.value?.title ?? '' },
])

/** Other articles of the same category (or of the landing list) the store already holds. */
const related = computed<KbArticleSummary[]>(() => {
  const id = String(route.params.id)
  const pool = categoryName.value && content.articlesFor(categoryName.value).length
    ? content.articlesFor(categoryName.value)
    : content.landingArticles.filter(entry => !categoryName.value || entry.category === categoryName.value)
  return pool.filter(entry => String(entry.id) !== id).slice(0, RELATED_LIMIT)
})

// Head tags follow the article, so a new article or a language change never leaves stale tags.
/** The canonical URL of this article in the active language. */
const { canonicalUrl } = useSeo(() => ({
  title: article.value ? detailTitle(article.value.title, t('kb.title')) : undefined,
  description: article.value?.excerpt,
  type: SeoPageType.Article
}))

/** Builder and publisher of the article structured data. */
const { articleSchema, injectSchema } = useSchemaOrg()
injectSchema(() => article.value
  ? [articleSchema({ headline: article.value.title, description: article.value.excerpt, url: canonicalUrl.value })]
  : [])
</script>
