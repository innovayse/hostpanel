<template>
  <UiPopover v-model="open" panel-class="w-full sm:w-[320px]">
    <template #trigger="{ toggle }">
      <UiIconButton
        :icon="Bell"
        :label="$t('rdShell.topbar.notifications')"
        variant="ghost"
        class="relative"
        :aria-expanded="open"
        :size="UiSize.Lg"
        testid="client-notifications-trigger"
        @click="toggle"
      >
        <UiBlock
          v-if="items.length"
          as="span"
          class="absolute right-2 top-2 h-2 w-2 rounded-full bg-rd-bad ring-2 ring-rd-bg"
          aria-hidden="true"
        >
          <UiBlock as="span" class="absolute inset-0 animate-ping rounded-full bg-rd-bad motion-reduce:hidden" />
        </UiBlock>
      </UiIconButton>
    </template>

    <template #default="{ close }">
      <UiText :as="UiTextTag.P" size="inherit" tone="inherit" weight="semibold" class="px-2 pb-2 pt-1 text-xs uppercase tracking-normal sm:tracking-[0.06em] text-rd-faint">{{ $t('rdShell.topbar.notifications') }}</UiText>
      <UiBlock v-if="!items.length && status === 'loading'" class="flex flex-col items-center gap-2 px-3 py-6 text-center" role="status" data-testid="client-notifications-loading">
        <UiBlock as="span" class="grid h-10 w-10 place-items-center rounded-full bg-rd-surface-2 text-rd-muted" aria-hidden="true">
          <LoaderCircle :size="18" :stroke-width="2" class="animate-spin motion-reduce:animate-none" />
        </UiBlock>
        <UiText :as="UiTextTag.P" size="sm" tone="inherit" class="text-rd-muted">{{ $t('rdShell.topbar.notificationsLoading') }}</UiText>
      </UiBlock>
      <UiBlock v-else-if="!items.length && status === 'error'" class="flex flex-col items-center gap-2 px-3 py-6 text-center" role="alert" data-testid="client-notifications-error">
        <UiBlock as="span" class="grid h-10 w-10 place-items-center rounded-full bg-rd-bad/12 text-rd-bad" aria-hidden="true">
          <TriangleAlert :size="18" :stroke-width="2" />
        </UiBlock>
        <UiText :as="UiTextTag.P" size="sm" tone="inherit" class="text-rd-muted">{{ $t('rdShell.topbar.notificationsFailed') }}</UiText>
        <UiButton variant="ghost" size="sm" data-testid="client-notifications-retry" @click="$emit('retry')">
          {{ $t('rdShell.topbar.notificationsRetry') }}
        </UiButton>
      </UiBlock>
      <UiBlock v-else-if="!items.length" class="flex flex-col items-center gap-2 px-3 py-6 text-center" data-testid="client-notifications-empty">
        <UiBlock as="span" class="grid h-10 w-10 place-items-center rounded-full bg-rd-ok/12 text-rd-ok" aria-hidden="true">
          <CheckCheck :size="18" :stroke-width="2" />
        </UiBlock>
        <UiText :as="UiTextTag.P" size="sm" tone="inherit" class="text-rd-muted">{{ $t('rdShell.topbar.noNotifications') }}</UiText>
      </UiBlock>
      <NuxtLink
        v-for="item in items"
        :key="item.key"
        :to="localePath(item.to)"
        role="menuitem"
        class="flex items-center gap-3 rounded-xl px-2 py-2.5 text-sm text-rd-text transition-colors duration-150 hover:bg-rd-surface-2"
        :data-testid="`client-notification-${item.key}`"
        @click="close"
      >
        <UiBlock as="span" class="grid h-10 w-10 shrink-0 place-items-center rounded-lg" :class="item.toneClass" aria-hidden="true">
          <component :is="item.icon" :size="16" :stroke-width="2" />
        </UiBlock>
        <UiBlock as="span" class="min-w-0 flex-1 font-medium">{{ item.label }}</UiBlock>
        <ChevronRight :size="14" :stroke-width="2" class="shrink-0 text-rd-faint" aria-hidden="true" />
      </NuxtLink>
    </template>
  </UiPopover>
</template>

<script lang="ts">
import type { Component } from 'vue'
import { Bell, CheckCheck, ChevronRight, LoaderCircle, TriangleAlert } from 'lucide-vue-next'
import { UiSize, UiTextTag } from '~/utils/ui/enums'

/** One thing that needs the person, as the top bar's bell lists it. */
export interface ShellNotification {
  /** Stable key. */
  key: string
  /** The translated sentence. */
  label: string
  /** Where to settle it, without the language prefix. */
  to: string
  /** Lucide icon. */
  icon: Component
  /** Tint classes of the icon tile. */
  toneClass: string
}

/** Whether the bell's figures are known: still loading, failed to load, or read. */
export type NotificationsStatus = 'loading' | 'error' | 'ready'
</script>

<script setup lang="ts">
/**
 * The bell in the client top bar: a red dot that pings while something needs the person, and a panel listing those
 * things (unpaid invoices, services waiting for setup, domains close to expiry, open tickets), each a link to settle it.
 * Purely presentational: the layout hands it the list and whether the figures behind it are known. "All quiet" shows only
 * once they were read and nothing needs the person; while they load, or after they failed, the panel says so instead.
 */

/** Props of ClientLayoutNotificationsMenu. */
interface Props {
  /** What needs the person, most pressing first; empty for an all-clear. */
  items: ShellNotification[]
  /** Whether the figures behind the list are known; an empty list means "all quiet" only when `ready`. */
  status?: NotificationsStatus
}

withDefaults(defineProps<Props>(), { status: 'ready' })

/** Events of ClientLayoutNotificationsMenu. */
defineEmits<{
  /** The person asked to read the figures again after they failed. */
  retry: []
}>()

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()

/** Whether the panel is open. */
const open = ref(false)
</script>
