<template>
  <UiCard tone="bare" padding="none" :class="['plugin-result relative mt-2 overflow-hidden bg-surface-card p-3 shadow-elevation-card', look.frame]" :data-tone="tone" data-testid="plugin-chat-result">
    <!-- A faint wash of the card's tone from its corner, so a finished build reads as an event, not as one more line. -->
    <UiBlock as="span" :class="['pointer-events-none absolute -right-10 -top-10 size-32 rounded-full blur-2xl', look.wash]" aria-hidden="true" />
    <UiBlock class="relative flex items-start gap-3">
      <UiBlock as="span" :class="['plugin-result-mark grid size-8 shrink-0 place-items-center rounded-control', look.mark]" aria-hidden="true">
        <component :is="look.icon" :size="16" :stroke-width="2.5" />
      </UiBlock>
      <UiStack :gap="UiGap.Xs" class="min-w-0 flex-1">
        <UiText v-if="result.title" :as="UiTextTag.P" :size="UiTextSize.Sm" :weight="UiTextWeight.Semibold" class="leading-5" data-testid="plugin-chat-result-title">{{ result.title }}</UiText>
        <UiText v-if="result.text" :as="UiTextTag.P" :size="UiTextSize.Xs" :tone="UiTextTone.Muted" data-testid="plugin-chat-result-text">{{ result.text }}</UiText>
        <PluginChatCardActions
          v-if="result.actions.length || result.details.length"
          :result="result"
          :refresh="refresh"
          :disabled="disabled"
          class="mt-1"
          @resend="emit('resend')"
          @toggle-details="open = !open"
        />
        <UiStack v-if="open" :as="UiStackTag.Ul" :gap="UiGap.Xs" class="plugin-result-details mt-1 rounded-control border border-border bg-surface-inset px-2.5 py-2 font-mono" data-testid="plugin-chat-result-details">
          <UiText v-for="line in result.details" :key="line" :as="UiTextTag.Li" :size="UiTextSize.Xs" :tone="UiTextTone.Muted">{{ line }}</UiText>
        </UiStack>
      </UiStack>
    </UiBlock>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * PluginChatResultCard. One result card of a plugin's reply: a raised card that pops into place with a mark in its tone
 * (a tick for success, a cross for danger, a warning sign, an info sign, a sparkle otherwise), a soft wash of that tone in
 * its corner, a title and a sentence, the card's actions, and the detail lines behind a switch the card keeps open or
 * closed itself. The tone is on `data-tone`; title, sentence and details are text.
 */
import type { Component } from 'vue'
import { AlertTriangle, Check, Info, Sparkles, X } from 'lucide-vue-next'
import { UiGap, UiStackTag, UiTextSize, UiTextTag, UiTextTone, UiTextWeight, UiTone } from '~/utils/ui/enums'
import type { PluginChatResult } from '~/types/pluginchatresult'
import { pluginUiTone } from '~/utils/plugins'

/** Props of PluginChatResultCard. */
interface Props {
  /** The card. */
  result: PluginChatResult
  /** The ids of the blocks the chat reads again after a turn; passed on to the card's actions. */
  refresh: readonly string[]
  /** Whether a "try again" is disabled, as while a reply streams. */
  disabled: boolean
}

/** How a card of one tone looks. */
interface ResultLook {
  /** The icon in its mark. */
  icon: Component
  /** The mark's surface and colour. */
  mark: string
  /** The card's border. */
  frame: string
  /** The wash in the corner. */
  wash: string
}

/** The props. */
const props = defineProps<Props>()

/** The events of PluginChatResultCard. */
const emit = defineEmits<{
  /** An action asked to send the conversation's last message again. */
  resend: []
}>()

/** The look of each tone, complete literals so Tailwind emits them. */
const LOOKS: Readonly<Record<UiTone, ResultLook>> = {
  [UiTone.Default]: { icon: Sparkles, mark: 'bg-surface-hover text-text-secondary', frame: 'border-border', wash: 'bg-primary-500/5' },
  [UiTone.Primary]: { icon: Sparkles, mark: 'bg-gradient-brand text-on-brand shadow-glow-primary', frame: 'border-primary-500/30', wash: 'bg-primary-500/15' },
  [UiTone.Secondary]: { icon: Sparkles, mark: 'bg-tint-secondary text-accent-secondary', frame: 'border-secondary-500/30', wash: 'bg-secondary-500/15' },
  [UiTone.Success]: { icon: Check, mark: 'bg-tint-green text-status-green', frame: 'border-status-green/30', wash: 'bg-status-green/15' },
  [UiTone.Warning]: { icon: AlertTriangle, mark: 'bg-tint-yellow text-status-yellow', frame: 'border-status-yellow/30', wash: 'bg-status-yellow/15' },
  [UiTone.Danger]: { icon: X, mark: 'bg-tint-red text-status-red', frame: 'border-status-red/30', wash: 'bg-status-red/15' },
  [UiTone.Info]: { icon: Info, mark: 'bg-tint-blue text-status-blue', frame: 'border-status-blue/30', wash: 'bg-status-blue/15' },
}

/** The card's tone, as the host names it. */
const tone = computed(() => pluginUiTone(props.result.tone))

/** The card's look. */
const look = computed(() => LOOKS[tone.value])

/** Whether the detail lines show. */
const open = ref(false)
</script>

<style scoped>
.plugin-result {
  animation: plugin-result-in 0.5s var(--ease-spring) both;
}

.plugin-result-mark {
  animation: plugin-result-mark 0.6s var(--ease-spring) 0.15s both;
}

.plugin-result-details {
  animation: plugin-result-in 0.25s var(--ease-out) both;
}

@keyframes plugin-result-in {
  from {
    opacity: 0;
    transform: translateY(8px) scale(0.98);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@keyframes plugin-result-mark {
  0% {
    transform: scale(0.4) rotate(-20deg);
  }

  70% {
    transform: scale(1.12) rotate(4deg);
  }

  100% {
    transform: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-result,
  .plugin-result-mark,
  .plugin-result-details {
    animation: none;
  }
}
</style>
