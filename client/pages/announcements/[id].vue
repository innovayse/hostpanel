<template>
  <UiStack gap="none" data-testid="announcement-page">
    <!-- Loading -->
    <UiSection v-if="pending" padding="sm" data-testid="announcement-loading">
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

    <!-- Content -->
    <KbArticleLayout
      v-else-if="item"
      :title="item.title"
      :html="item.content"
      :breadcrumbs="breadcrumbs"
      testid="announcement-article"
      heading-testid="announcement-heading"
    >
      <template #mark>
        <KbDateBadge :date="item.publishedAt" large />
      </template>
      <template #meta>
        <UiBadge v-if="fresh" variant="primary" size="sm" rounded class="gap-1.5" data-testid="announcement-new">
          <UiLiveDot :tone="UiTone.Primary" />
          {{ t('rdSupport.announcements.new') }}
        </UiBadge>
        <UiText :as="UiTextTag.Span" class="rd-chip !min-h-[28px] !text-xs" data-testid="announcement-date">
          <Calendar :size="13" :stroke-width="2" />
          {{ t('announcements.published') }}: {{ formatDate(item.publishedAt, locale) }}
        </UiText>
      </template>

      <template #after>
        <UiButton
          :to="localePath(SITE_ANNOUNCEMENTS_PATH)"
          variant="ghost"
          class="self-start"
          :hint="t('announcements.backToList')"
          data-testid="announcement-back"
        >
          <ArrowLeft :size="16" :stroke-width="2" class="mr-2" />
          {{ t('common.back') }}
        </UiButton>
      </template>

      <template #aside>
        <UiCard v-if="others.length" padding="none" class="overflow-hidden" data-testid="announcement-others">
          <UiText :as="UiTextTag.Span" class="rd-eyebrow block px-5 pb-2 pt-5">
            {{ t('rdSupport.announcements.more') }}
          </UiText>
          <UiStack gap="none" class="divide-y divide-border-subtle pb-2">
            <UiLink
              v-for="other in others"
              :key="other.id"
              :to="localePath(siteAnnouncementPath(other.id))"
              tone="inherit"
              :underline="false"
              class="group block px-5 py-3 !opacity-100 transition-colors hover:bg-surface-hover"
              :testid="`announcement-other-${other.id}`"
            >
              <UiText size="xs" tone="subtle">{{ formatDate(other.publishedAt, locale) }}</UiText>
              <UiText size="sm" weight="medium" class="line-clamp-2 transition-colors group-hover:text-text-accent">
                {{ other.title }}
              </UiText>
            </UiLink>
          </UiStack>
        </UiCard>
      </template>
    </KbArticleLayout>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Public announcement detail page.
 * Loads a single announcement by id from the public detail endpoint and renders the full HTML body in the shared
 * reading layout (date leaf, breadcrumbs, read time, table of contents, other announcements when the list is known).
 * An announcement that does not exist or is not published is a real 404; a read that fails any
 * other way keeps the upstream status (502 without an answer).
 */

import { ArrowLeft, Calendar } from 'lucide-vue-next'
import KbArticleLayout from '~/components/kb/ArticleLayout.vue'
import KbDateBadge from '~/components/kb/DateBadge.vue'
import { useContentStore } from '~/stores/content'
import { SeoPageType } from '~/types/seopagetype'
import { formatDate } from '~/utils/formatDate'
import { pageLoadError } from '~/utils/pageLoadError'
import { detailTitle, plainDescription } from '~/utils/seoTitle'
import { SITE_ANNOUNCEMENTS_PATH, siteAnnouncementPath } from '~/constants/siteRoutes'
import type { PublishedAnnouncement } from '~/types/publishedannouncement'
import { UiTextTag, UiTone } from '~/utils/ui/enums'

/** How long a post counts as new, in milliseconds (14 days). */
const FRESH_MS = 14 * 24 * 60 * 60 * 1000

/** How many other announcements the side column lists. */
const OTHERS_LIMIT = 4

/** The reader's language, so the publication date is written the way they read dates. */
const { t, locale } = useI18n()

/** The current route. */
const route = useRoute()

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()

/** The content store that owns the announcements this page renders. */
const content = useContentStore()
// The announcement is read by id, so one outside the first page of the list is still found; the
// key follows the route, and a language change reads it again.
/** Whether the read is still running. */
const { pending } = await useAsyncData(
  () => `announcement:${String(route.params.id)}`,
  () => content.loadAnnouncement(String(route.params.id)),
  { watch: [locale] }
)

/** The announcement the route names, once the store has it. */
const item = computed<PublishedAnnouncement | null>(() => content.announcementFor(String(route.params.id)))

// The announcement is read before the head and the status decision, so a crawler sees the final
// status: 404 when the backend has no such announcement, the upstream status when the read failed.
if (!pending.value && !item.value) {
  throw pageLoadError(content.errorStatus, 'Announcement not found')
}

/** Whether the announcement was published within the last fortnight. */
const fresh = computed(() => {
  const published = item.value ? new Date(item.value.publishedAt).getTime() : Number.NaN
  return !Number.isNaN(published) && Date.now() - published < FRESH_MS
})

/** The trail above the title: the announcements list, then this one. */
const breadcrumbs = computed(() => [
  { label: t('announcements.title'), to: localePath(SITE_ANNOUNCEMENTS_PATH) },
  { label: item.value?.title ?? '' },
])

/** Other announcements the store already holds (from the list page), newest first; empty on a direct visit. */
const others = computed(() => content.announcements
  .filter(other => String(other.id) !== String(route.params.id))
  .slice(0, OTHERS_LIMIT))

// Head tags follow the announcement, so a new one or a language change never leaves stale tags.
/** The canonical URL of this announcement in the active language. */
const { canonicalUrl } = useSeo(() => ({
  title: item.value ? detailTitle(item.value.title, t('announcements.title')) : undefined,
  description: item.value ? plainDescription(item.value.content) : undefined,
  type: SeoPageType.Article
}))

/** Builder and publisher of the article structured data. */
const { articleSchema, injectSchema } = useSchemaOrg()
injectSchema(() => item.value
  ? [articleSchema({
    headline: item.value.title,
    description: plainDescription(item.value.content),
    url: canonicalUrl.value,
    datePublished: item.value.publishedAt
  })]
  : [])
</script>
