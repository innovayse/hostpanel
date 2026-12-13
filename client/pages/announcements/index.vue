<template>
  <UiStack gap="none" data-testid="announcements-page">
    <!-- Hero with the instant filter -->
    <KbSupportHero
      :eyebrow="t('announcements.badge')"
      :icon="Megaphone"
      :title="t('announcements.title')"
      :subtitle="t('announcements.subtitle')"
      testid="announcements-hero"
    >
      <KbSupportSearch
        v-if="!needsSignIn && !error"
        v-model="query"
        :placeholder="t('rdSupport.announcements.searchPlaceholder')"
        testid="announcements-search"
      />
      <template v-if="items.length" #footer>
        <UiText :as="UiTextTag.Span" class="rd-chip">
          <Newspaper :size="14" :stroke-width="2" />
          {{ t('rdSupport.announcements.count', { n: items.length }) }}
        </UiText>
        <UiText v-if="freshCount" :as="UiTextTag.Span" class="rd-chip !text-text-accent">
          <UiLiveDot :tone="UiTone.Primary" />
          {{ t('rdSupport.announcements.freshCount', { n: freshCount }) }}
        </UiText>
      </template>
    </KbSupportHero>

    <!-- Content -->
    <UiSection padding="sm">
      <UiStack class="w-full" gap="lg">
        <!-- Month filter -->
        <UiChipTabs
          v-if="months.length > 1"
          v-model="activeMonth"
          :tabs="monthTabs"
          :label="t('announcements.filterLabel')"
          testid="announcements-months"
        />

        <!-- Loading -->
        <UiStack v-if="pending" gap="md" data-testid="announcements-loading">
          <UiCard v-for="i in 4" :key="i" padding="lg">
            <UiStack direction="row" gap="md">
              <UiSkeleton shape="block" class="!h-16 !w-16 shrink-0" />
              <UiStack gap="xs" class="flex-1">
                <UiSkeleton width="heading" />
                <UiSkeleton :lines="2" />
              </UiStack>
            </UiStack>
          </UiCard>
        </UiStack>

        <!-- Signed out: the API serves announcements to signed-in members only -->
        <UiCard v-else-if="needsSignIn" class="relative overflow-hidden rd-rise" data-testid="announcements-sign-in">
          <UiDecor class="-top-24 left-1/2 h-56 w-72 -translate-x-1/2 rounded-full bg-primary-500/15 blur-3xl" />
          <UiEmptyState
            :icon="Megaphone"
            :title="t('announcements.signInRequired')"
            :description="t('announcements.signInRequiredDesc')"
          >
            <UiButton variant="primary" :to="localePath(`${CLIENT_LOGIN_PATH}?${CLIENT_REDIRECT_QUERY}=${SITE_ANNOUNCEMENTS_PATH}`)" class="shadow-glow-primary" data-testid="announcements-sign-in-link">
              <LogIn :size="16" :stroke-width="2" class="mr-2" />
              {{ t('common.signIn') }}
            </UiButton>
          </UiEmptyState>
        </UiCard>

        <!-- Error -->
        <UiErrorPanel
          v-else-if="error"
          :message="t('announcements.errorDesc')"
          retryable
          :loading="pending"
          testid="announcements-error"
          @retry="refresh()"
        />

        <!-- Empty: nothing published, or nothing matches the filter -->
        <UiCard v-else-if="!filtered.length" class="relative overflow-hidden rd-rise" data-testid="announcements-empty">
          <UiDecor class="-top-24 left-1/2 h-56 w-72 -translate-x-1/2 rounded-full bg-primary-500/10 blur-3xl" />
          <UiEmptyState
            :icon="query ? SearchX : Megaphone"
            :title="query ? t('rdSupport.search.noMatch', { q: query }) : t('announcements.empty')"
            :description="query ? t('rdSupport.search.noMatchHint') : t('rdSupport.announcements.emptyHint')"
          >
            <UiButton v-if="query" variant="subtle" data-testid="announcements-clear-filter" @click="query = ''">
              <X :size="14" :stroke-width="2" class="mr-1.5" />
              {{ t('rdSupport.search.clear') }}
            </UiButton>
          </UiEmptyState>
        </UiCard>

        <!-- The feed: newest first, a calendar leaf on the left and a "new" pill on fresh posts -->
        <UiStack v-else gap="md" class="relative" data-testid="announcements-list">
          <UiDecor class="bottom-8 left-8 top-8 hidden w-px bg-gradient-to-b from-primary-500/40 via-border to-transparent sm:block" />
          <UiScrollReveal v-for="(item, index) in filtered" :key="item.id" :step="index">
            <UiLinkCard
              :to="localePath(siteAnnouncementPath(item.id))"
              :testid="`announcement-${item.id}`"
              :class="['rd-lift relative !bg-ui-surface !p-5 sm:!p-6', isFresh(item) ? '!border-primary-500/30' : '']"
            >
              <UiStack direction="row" gap="md" align="start">
                <KbDateBadge :date="item.publishedAt" class="relative" />
                <UiStack gap="xs" class="min-w-0 flex-1">
                  <UiStack direction="row" wrap align="center" gap="xs">
                    <UiBadge v-if="isFresh(item)" variant="primary" size="sm" rounded class="gap-1.5" data-testid="announcements-new">
                      <UiLiveDot :tone="UiTone.Primary" />
                      {{ t('rdSupport.announcements.new') }}
                    </UiBadge>
                    <UiText :as="UiTextTag.Span" size="xs" tone="subtle" class="inline-flex items-center gap-1.5">
                      <Calendar :size="12" :stroke-width="2" />
                      {{ formatDate(item.publishedAt, locale) }}
                      <UiText :as="UiTextTag.Span" tone="inherit" aria-hidden="true">·</UiText>
                      <Clock :size="12" :stroke-width="2" />
                      {{ t('rdSupport.article.readTime', { n: readMinutes(item.content) }) }}
                    </UiText>
                  </UiStack>
                  <UiHeading
                    :level="2"
                    size="bare"
                    class="text-lg font-semibold text-text-primary transition-colors group-hover:text-text-accent sm:text-xl"
                  >
                    {{ item.title }}
                  </UiHeading>
                  <UiText v-if="excerpt(item)" size="sm" tone="muted" class="line-clamp-2 max-w-[75ch]">
                    {{ excerpt(item) }}
                  </UiText>
                  <UiText
                    :as="UiTextTag.Span"
                    size="sm"
                    tone="primary"
                    weight="medium"
                    class="mt-1 inline-flex items-center gap-1.5"
                  >
                    {{ t('announcements.readMore') }}
                    <ArrowRight :size="14" :stroke-width="2" class="transition-transform duration-300 group-hover:translate-x-1" />
                  </UiText>
                </UiStack>
              </UiStack>
            </UiLinkCard>
          </UiScrollReveal>
        </UiStack>
      </UiStack>
    </UiSection>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Public announcements list page.
 * Fetches all announcements from the API and supports month-based filtering and an instant text filter; the feed shows
 * a calendar leaf per post and marks the ones published in the last fortnight as new.
 */

import { CLIENT_LOGIN_PATH, CLIENT_REDIRECT_QUERY } from '~/constants/clientRoutes'
import { SessionCookie } from '~/constants/sessionCookie'
import { ArrowRight, Calendar, Clock, LogIn, Megaphone, Newspaper, SearchX, X } from 'lucide-vue-next'
import KbDateBadge from '~/components/kb/DateBadge.vue'
import KbSupportHero from '~/components/kb/SupportHero.vue'
import KbSupportSearch from '~/components/kb/SupportSearch.vue'
import { useContentStore } from '~/stores/content'
import { formatDate } from '~/utils/formatDate'
import { plainDescription } from '~/utils/seoTitle'
import type { PublishedAnnouncement } from '~/types/publishedannouncement'
import type { ChipTab } from '~/types/chiptab'
import { SITE_ANNOUNCEMENTS_PATH, siteAnnouncementPath } from '~/constants/siteRoutes'
import { UiTextTag, UiTone } from '~/utils/ui/enums'

/** Month-filter value that shows every announcement. */
const ALL_MONTHS = 'all'

/** How long a post counts as new, in milliseconds (14 days). */
const FRESH_MS = 14 * 24 * 60 * 60 * 1000

/** Reading speed used for the "min read" estimate, in words per minute. */
const WORDS_PER_MINUTE = 200

/** Length of the excerpt under a title, in characters. */
const EXCERPT_LENGTH = 180

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()
/** Translates a key in the active language; `locale` is that language. */
const { t, locale } = useI18n()

useSeoMeta({
  title: t('announcements.title'),
  description: t('announcements.subtitle')
})

// The announcements, read through the content store; the read runs again when the language changes.
/** The content store that owns the lists this page renders. */
const content = useContentStore()
/** Whether the read is still running, and the action that reads it again. */
const { pending, refresh } = await useAsyncData('announcements:list', () => content.loadAnnouncements(), { watch: [locale] })

/** The sentence explaining why the list could not be read, or `''`. */
const error = computed(() => content.error)

/** The `authed` cookie the sign-in sets; its absence means the visitor has no session. */
const authed = useCookie(SessionCookie.Authed)

/**
 * Whether the refusal is just "not signed in". The API serves published announcements to signed-in
 * members only, while the site footer links this page to every visitor, so a refusal with no
 * session is an invitation to sign in, not a failure worth a "try again later".
 */
const needsSignIn = computed(() => !!error.value && !authed.value)

/** All announcement items from API */
const items = computed<PublishedAnnouncement[]>(() => content.announcements)

/** The text typed into the hero filter. */
const query = ref('')

/**
 * Whether a post was published within the last fortnight.
 *
 * @param item - The announcement.
 * @returns True for a fresh post.
 */
const isFresh = (item: PublishedAnnouncement): boolean => {
  const published = new Date(item.publishedAt).getTime()
  return !Number.isNaN(published) && Date.now() - published < FRESH_MS
}

/** How many posts are fresh, for the hero chip. */
const freshCount = computed(() => items.value.filter(isFresh).length)

/**
 * The plain-text opening of a post.
 *
 * @param item - The announcement.
 * @returns Up to {@link EXCERPT_LENGTH} characters of its text.
 */
const excerpt = (item: PublishedAnnouncement): string => plainDescription(item.content ?? '', EXCERPT_LENGTH)

/**
 * The estimated reading time of an HTML body.
 *
 * @param html - The body.
 * @returns Whole minutes, at least one.
 */
const readMinutes = (html: string): number => {
  const words = plainDescription(html ?? '', Number.MAX_SAFE_INTEGER).split(/\s+/).filter(Boolean).length
  return Math.max(1, Math.round(words / WORDS_PER_MINUTE))
}

/**
 * The month each announcement belongs to, as a label a person reads.
 *
 * Derived from the timestamp rather than by pattern-matching a formatted string: the backend
 * sends an ISO timestamp, not a month name. Parsing the date also makes the labels follow the
 * chosen language, which a regex over English month names could not do.
 *
 * @param value - The announcement's ISO publication timestamp.
 * @returns The month and year in the active locale, or an empty string when unparseable.
 */
const monthLabel = (value: string | undefined): string => {
  if (!value) {
    return ''
  }
  const parsed = new Date(value)
  if (Number.isNaN(parsed.getTime())) {
    return ''
  }
  return new Intl.DateTimeFormat(locale.value, { month: 'long', year: 'numeric' }).format(parsed)
}

/**
 * The distinct months present, newest first, with "all" in front.
 *
 * Only offered when there is more than one: a single tab beside "all" is a control that cannot
 * change anything.
 */
const months = computed(() => {
  const seen: string[] = []
  for (const item of items.value) {
    const label = monthLabel(item.publishedAt)
    if (label && !seen.includes(label)) {
      seen.push(label)
    }
  }
  return seen.length > 1 ? [ALL_MONTHS, ...seen] : []
})

/** The month chips: "all" reads as its translated label, every other month as its own name. */
const monthTabs = computed<ChipTab[]>(() => months.value.map(month => ({
  value: month,
  label: month === ALL_MONTHS ? t('announcements.allMonths') : month,
  testid: `announcements-month-${month}`,
})))

/** The month filter currently chosen. */
const activeMonth = ref(ALL_MONTHS)

/** Announcements filtered by the active month and the typed text (title or body, any case). */
const filtered = computed(() => {
  const needle = query.value.trim().toLowerCase()
  return items.value.filter((item) => {
    if (activeMonth.value !== ALL_MONTHS && monthLabel(item.publishedAt) !== activeMonth.value) {
      return false
    }
    if (!needle) {
      return true
    }
    return item.title.toLowerCase().includes(needle) || excerpt(item).toLowerCase().includes(needle)
  })
})
</script>
