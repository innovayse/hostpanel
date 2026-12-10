<template>
  <ClientDashboardListCard
    :title="$t('client.dashboard.announcements')"
    :empty="!announcements.length"
    :empty-icon="Megaphone"
    :empty-text="$t('client.dashboard.noAnnouncements')"
    empty-testid="dashboard-news-empty"
    testid="dashboard-news"
  >
    <template v-if="billingPortalUrl" #action>
      <UiLink
        :href="`${billingPortalUrl}/announcements.php`"
        external
        tone="inherit"
        :underline="false"
        class="group inline-flex items-center gap-1 text-[13px] font-semibold text-rd-accent"
        testid="dashboard-news-all"
      >
        {{ $t('client.dashboard.viewAll') }}
        <ArrowRight :size="14" :stroke-width="2" class="transition-transform duration-200 group-hover:translate-x-0.5" aria-hidden="true" />
      </UiLink>
    </template>

    <UiBlock
      v-for="announcement in announcements.slice(0, 3)"
      :key="announcement.id"
      class="flex items-start gap-3 rounded-xl px-3 py-2.5"
      :data-testid="`dashboard-news-${announcement.id}`"
    >
      <UiBlock as="span" class="grid h-8 w-8 shrink-0 place-items-center rounded-[9px] bg-rd-accent-soft text-rd-accent" aria-hidden="true">
        <Megaphone :size="15" :stroke-width="2" />
      </UiBlock>
      <UiBlock as="span" class="min-w-0">
        <b class="block text-[13px] font-semibold leading-snug text-rd-text">{{ announcement.title }}</b>
        <UiBlock as="span" class="mt-0.5 block text-xs text-rd-faint">{{ formatDate(announcement.publishedAt) }}</UiBlock>
      </UiBlock>
    </UiBlock>
  </ClientDashboardListCard>
</template>

<script setup lang="ts">
/**
 * The dashboard's "Recent News" card in the redesigned look: the latest three published announcements, each with a
 * megaphone tile, its title and publication date, and an empty state when there is none.
 *
 * The server route behind the store's `recentNews` returns only published rows, with no
 * editorial `isPublished` flag; the card shows each one's title and publication date.
 */
import { ArrowRight, Megaphone } from 'lucide-vue-next'
import { useContentStore } from '~/stores/content'
import { formatDate } from '~/utils/formatDate'

/** Runtime config; its public half carries the auth mode and the portal URLs. */
const config = useRuntimeConfig()

/** Base URL of the legacy billing portal; the "view all" link is hidden when it is not configured. */
const billingPortalUrl = config.public.billingPortalUrl as string | undefined

/** Content store: the announcements the dashboard shows. */
const contentStore = useContentStore()

/** Published announcements for the card. */
const announcements = computed(() => contentStore.recentNews)
</script>
