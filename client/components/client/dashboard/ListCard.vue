<template>
  <UiBlock as="section" class="rd-card flex h-full flex-col p-4 sm:p-5" :data-testid="testid">
    <UiBlock class="mb-3 flex items-center justify-between gap-3">
      <UiText :as="UiTextTag.H2" size="inherit" tone="inherit" class="rd-eyebrow">{{ title }}</UiText>
      <slot name="action" />
    </UiBlock>

    <!-- Loading: one shimmering placeholder per row the list will show. -->
    <UiBlock v-if="loading" class="flex flex-col gap-2 py-1" :data-testid="`${testid}-loading`">
      <UiSkeleton v-for="index in rows" :key="index" shape="block" class="h-12" />
    </UiBlock>

    <!-- Empty: a soft icon tile, one sentence and, when given, the one step that fills the list. -->
    <UiBlock v-else-if="empty" class="flex flex-1 flex-col items-center justify-center gap-2.5 px-4 py-6 text-center" :data-testid="emptyTestid">
      <UiBlock as="span" class="grid h-11 w-11 place-items-center rounded-xl bg-rd-accent-soft text-rd-accent" aria-hidden="true">
        <component :is="emptyIcon" :size="20" :stroke-width="1.9" />
      </UiBlock>
      <UiText :as="UiTextTag.P" size="sm" tone="inherit" class="max-w-xs text-rd-muted">{{ emptyText }}</UiText>
      <slot name="empty-action" />
    </UiBlock>

    <UiBlock v-else class="-mx-2 flex flex-col gap-0.5">
      <slot />
    </UiBlock>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * The frame every list card of the dashboard shares (invoices, tickets, domains, news): the redesigned card with an
 * uppercase caption and an optional link beside it, then one of three states: shimmering placeholders while the
 * section loads, an empty state with an icon, a sentence and an optional first step, or the rows from the default slot.
 */
import type { Component } from 'vue'
import { UiTextTag } from '~/utils/ui/enums'

/** Props of ClientDashboardListCard. */
interface Props {
  /** Caption of the card. */
  title: string
  /** Whether the section is still loading. */
  loading?: boolean
  /** Whether the list has nothing to show. */
  empty?: boolean
  /** Icon of the empty state. */
  emptyIcon: Component
  /** Sentence of the empty state. */
  emptyText: string
  /** `data-testid` of the empty state. */
  emptyTestid?: string
  /** How many placeholder rows to show while loading. */
  rows?: number
  /** `data-testid` of the card. */
  testid: string
}

withDefaults(defineProps<Props>(), {
  loading: false,
  empty: false,
  emptyTestid: undefined,
  rows: 3,
})
</script>
