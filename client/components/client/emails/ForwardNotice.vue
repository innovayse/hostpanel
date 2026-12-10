<template>
  <UiBlock class="grid min-h-[40vh] place-items-center" role="status" :aria-label="$t('rdPages.forward.label')" data-testid="client-forward-notice">
    <UiBlock class="relative flex flex-col items-center gap-4 text-center animate-rise">
      <UiDecor class="-inset-16 rounded-full bg-primary-500/15 blur-3xl" />
      <UiBlock as="span" class="relative grid h-14 w-14 place-items-center rounded-card bg-gradient-brand text-on-brand shadow-glow-primary">
        <component :is="icon" :size="24" :stroke-width="2" />
        <UiBlock as="span" class="absolute inset-0 rounded-card ring-2 ring-primary-500/40 animate-ping motion-reduce:hidden" aria-hidden="true" />
      </UiBlock>
      <UiText size="sm" weight="medium" tone="muted" class="relative">{{ $t('rdPages.forward.label') }}</UiText>
      <UiBlock as="span" class="relative h-1 w-40 overflow-hidden rounded-full bg-surface-track" aria-hidden="true">
        <UiBlock as="span" class="block h-full w-1/2 animate-sheen rounded-full bg-gradient-brand motion-reduce:animate-none" />
      </UiBlock>
    </UiBlock>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * ForwardNotice. What an entry route shows for the moment before it forwards to the place its
 * content lives (the emails, users and profile routes all open a tab of the account page): a
 * glowing brand tile with a ping, a line saying where the reader is going and a sweeping bar.
 */
import type { Component } from 'vue'

/** Props of ForwardNotice. */
interface Props {
  /** Lucide icon of the place being opened. */
  icon: Component
}

defineProps<Props>()
</script>
