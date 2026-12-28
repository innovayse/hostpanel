<template>
  <UiStack :gap="UiGap.Sm" :align="UiCrossAlign.Center" class="plugin-empty relative px-4 py-10 text-center" data-testid="plugin-chat-empty">
    <!-- A soft brand glow behind the mark makes the first screen of the assistant feel alive before any message. -->
    <UiBlock as="span" class="plugin-empty-glow pointer-events-none absolute left-1/2 top-6 size-40 -translate-x-1/2 rounded-full bg-rd-accent/20 blur-3xl" aria-hidden="true" />
    <UiAssistantMark :icon="pluginIcon" size="lg" class="plugin-empty-mark relative shadow-glow-primary" />
    <UiText v-if="intro?.title" :as="UiTextTag.P" :size="UiTextSize.Lg" :weight="UiTextWeight.Semibold" class="relative mt-2 tracking-tight" data-testid="plugin-chat-intro-title">{{ intro.title }}</UiText>
    <UiText :as="UiTextTag.P" :size="UiTextSize.Sm" :tone="UiTextTone.Muted" class="relative max-w-sm" data-testid="plugin-chat-intro-text">{{ intro?.text ?? placeholder }}</UiText>
    <UiStack v-if="suggestions.length" :direction="UiDirection.Row" :gap="UiGap.Xs" :justify="UiJustify.Center" wrap class="relative mt-3 max-w-md" data-testid="plugin-chat-suggestions">
      <UiSuggestionChip
        v-for="(suggestion, position) in suggestions"
        :key="`${position}-${suggestion.label}`"
        :disabled="disabled"
        :class="['plugin-empty-chip hover:-translate-y-0.5 hover:shadow-[var(--rd-shadow-2)]', CHIP_DELAYS[position % CHIP_DELAYS.length]]"
        :data-testid="`plugin-chat-suggestion-${position}`"
        @click="emit('pick', suggestion.text ?? suggestion.label)"
      >
        <Wand2 :size="12" :stroke-width="2" class="text-rd-accent" aria-hidden="true" />
        {{ suggestion.label }}
      </UiSuggestionChip>
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginChatEmpty. What an empty chat shows: the assistant's mark (the plugin's own icon when it ships one), large and on a soft glow, the plugin's introduction (the block's
 * `intro`, else its placeholder as the sentence) and its ready-made messages as chips that rise in one after another.
 * Pressing a chip asks the chat to send that message. Every motion stands still for readers who ask for reduced motion.
 */
import { Wand2 } from 'lucide-vue-next'
import { usePluginIcon } from '~/composables/usePluginView'
import type { PluginChatSuggestion } from '~/types/pluginblock'
import { UiCrossAlign, UiDirection, UiGap, UiJustify, UiTextSize, UiTextTag, UiTextTone, UiTextWeight } from '~/utils/ui/enums'

/** Props of PluginChatEmpty. */
interface Props {
  /** The plugin's introduction; absent, the placeholder is the sentence. */
  intro?: {
    /** The heading. */
    title?: string
    /** The sentence below it. */
    text?: string
  }
  /** The sentence shown when the introduction has none. */
  placeholder: string
  /** The ready-made messages. */
  suggestions: readonly PluginChatSuggestion[]
  /** Whether the chips are disabled, as while a reply streams. */
  disabled: boolean
}

/** The props. */
withDefaults(defineProps<Props>(), {
  intro: undefined,
})

/** The events of PluginChatEmpty. */
const emit = defineEmits<{
  /** The reader pressed a chip: the message to send. */
  pick: [text: string]
}>()

/** The address of the plugin's own icon; undefined when it ships none. */
const pluginIcon = usePluginIcon()

/** The entrance delay of each chip in turn, as complete classes so Tailwind emits them. */
const CHIP_DELAYS: readonly string[] = [
  '[animation-delay:120ms]',
  '[animation-delay:180ms]',
  '[animation-delay:240ms]',
  '[animation-delay:300ms]',
  '[animation-delay:360ms]',
  '[animation-delay:420ms]',
]
</script>

<style scoped>
.plugin-empty {
  animation: plugin-empty-in 0.5s var(--ease-out) both;
}

.plugin-empty-mark {
  animation: plugin-empty-float 4s ease-in-out infinite;
}

.plugin-empty-glow {
  animation: plugin-empty-glow 4s ease-in-out infinite;
}

.plugin-empty-chip {
  animation: plugin-empty-in 0.45s var(--ease-spring) both;
}

@keyframes plugin-empty-in {
  from {
    opacity: 0;
    transform: translateY(10px);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@keyframes plugin-empty-float {
  0%,
  100% {
    transform: translateY(0);
  }

  50% {
    transform: translateY(-5px);
  }
}

@keyframes plugin-empty-glow {
  0%,
  100% {
    opacity: 0.7;
  }

  50% {
    opacity: 1;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-empty,
  .plugin-empty-mark,
  .plugin-empty-glow,
  .plugin-empty-chip {
    animation: none;
  }
}
</style>
