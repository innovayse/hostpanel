<template>
  <UiCard tone="bare" padding="none" :class="['plugin-result !rounded-xl px-3 py-2.5', look.frame]" :data-tone="tone" data-testid="plugin-chat-result">
    <UiBlock class="flex items-start gap-2.5">
      <UiBlock as="span" :class="['plugin-result-mark mt-px grid size-[18px] shrink-0 place-items-center rounded-full', look.mark]" aria-hidden="true">
        <component :is="look.icon" :size="11" :stroke-width="3" />
      </UiBlock>
      <UiStack :gap="UiGap.Xs" class="min-w-0 flex-1">
        <UiText v-if="result.title" :as="UiTextTag.P" :size="UiTextSize.Sm" :weight="UiTextWeight.Semibold" class="break-words leading-5" data-testid="plugin-chat-result-title">{{ result.title }}</UiText>
        <UiText v-if="result.text" :as="UiTextTag.P" :size="UiTextSize.Xs" :tone="UiTextTone.Muted" class="break-words" data-testid="plugin-chat-result-text">{{ result.text }}</UiText>
        <PluginChatCardActions
          v-if="result.actions.length || result.details.length"
          :result="result"
          :refresh="refresh"
          :disabled="disabled"
          class="mt-1.5"
          @resend="emit('resend')"
          @toggle-details="open = !open"
        />
        <UiStack v-if="open" :as="UiStackTag.Ul" :gap="UiGap.Xs" class="plugin-result-details mt-1.5 min-w-0 break-words rounded-control border border-rd-line bg-rd-surface px-2.5 py-2 font-mono" data-testid="plugin-chat-result-details">
          <UiText v-for="line in result.details" :key="line" :as="UiTextTag.Li" :size="UiTextSize.Xs" :tone="UiTextTone.Muted">{{ line }}</UiText>
        </UiStack>
      </UiStack>
    </UiBlock>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * PluginChatResultCard. One result card of a plugin's reply: a flat card in a light tint of its tone, with a small mark
 * (a tick for success, a cross for danger, a warning sign, an info sign, a sparkle otherwise), a title and a sentence, the card's actions, and the detail lines behind a switch the card keeps open or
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
  /** The card's border and tint. */
  frame: string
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
  [UiTone.Default]: { icon: Sparkles, mark: 'bg-rd-surface-3 text-rd-muted', frame: 'border-rd-line bg-rd-surface-2/50' },
  [UiTone.Primary]: { icon: Sparkles, mark: 'bg-gradient-brand text-on-brand', frame: 'border-rd-accent/30 bg-rd-accent/5' },
  [UiTone.Secondary]: { icon: Sparkles, mark: 'bg-rd-primary/12 text-rd-primary', frame: 'border-rd-primary/30 bg-rd-primary/5' },
  [UiTone.Success]: { icon: Check, mark: 'bg-rd-ok/12 text-rd-ok', frame: 'border-rd-ok/30 bg-rd-ok/5' },
  [UiTone.Warning]: { icon: AlertTriangle, mark: 'bg-rd-warn/12 text-rd-warn', frame: 'border-rd-warn/30 bg-rd-warn/5' },
  [UiTone.Danger]: { icon: X, mark: 'bg-rd-bad/12 text-rd-bad', frame: 'border-rd-bad/30 bg-rd-bad/5' },
  [UiTone.Info]: { icon: Info, mark: 'bg-rd-info/12 text-rd-info', frame: 'border-rd-info/30 bg-rd-info/5' },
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
