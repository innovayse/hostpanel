<template>
  <UiStack :gap="UiGap.Xs" data-testid="plugin-chat-composer">
    <!-- The box sits on a soft brand glow that wakes up on focus and flows while a reply streams. -->
    <!-- The voice strip: what the microphone is doing, with a live level, the words as they are heard, and the wake phrase. -->
    <UiBlock
      v-if="voiceStrip"
      :class="['plugin-voice-strip flex items-center gap-3 rounded-[var(--rd-r)] border px-3 py-2', `plugin-voice-${voiceStrip}`]"
      :style="{ '--voice-level': String(voice.level.value) }"
      role="status"
      aria-live="polite"
      data-testid="plugin-chat-voice-strip"
    >
      <UiBlock as="span" class="plugin-voice-orb relative grid size-8 shrink-0 place-items-center rounded-full" aria-hidden="true">
        <UiBlock as="span" class="plugin-voice-ring absolute inset-0 rounded-full" />
        <UiBlock as="span" class="plugin-voice-ring plugin-voice-ring-late absolute inset-0 rounded-full" />
        <component :is="voiceStrip === 'transcribing' ? Loader2 : Mic" :size="14" :class="['relative', voiceStrip === 'transcribing' ? 'animate-spin' : '']" />
      </UiBlock>
      <UiBlock class="min-w-0 flex-1">
        <UiText :size="UiTextSize.Xs" class="font-medium text-rd-text">{{ voiceStripTitle }}</UiText>
        <UiText :size="UiTextSize.Xs" :tone="UiTextTone.Subtle" class="truncate">{{ voiceStripLine }}</UiText>
      </UiBlock>
      <UiBlock v-if="voiceStrip !== 'transcribing'" as="span" class="plugin-voice-bars flex h-6 items-center gap-0.5" aria-hidden="true">
        <UiBlock v-for="bar in 5" :key="bar" as="span" class="plugin-voice-bar w-1 rounded-full" :style="{ '--bar': String(bar) }" />
      </UiBlock>
    </UiBlock>
    <UiBlock :class="['plugin-composer group relative rounded-xl max-md:rounded-[1.75rem]', streaming ? 'plugin-composer-busy' : '', voice.state.value === PluginChatVoiceState.Recording ? 'plugin-composer-listening' : '']" :style="{ '--voice-level': String(voice.level.value) }">
      <UiBlock as="span" class="plugin-composer-glow pointer-events-none absolute -inset-px rounded-[inherit]" aria-hidden="true" />
      <UiPromptInput
        ref="input"
        v-model="draft"
        :label="$t('plugins.chatMessage')"
        :placeholder="placeholder"
        :max-length="maxLength"
        testid="plugin-chat-input"
        class="relative shadow-[var(--rd-shadow-1)]"
        @submit="emit('send')"
      >
        <template v-if="$slots.top" #top>
          <slot name="top" />
        </template>
        <template v-if="$slots.tools" #tools>
          <slot name="tools" />
        </template>
        <template #hint>
          <UiText :as="UiTextTag.Span" :size="UiTextSize.Xs" :tone="UiTextTone.Subtle" class="hidden truncate sm:block" data-testid="plugin-chat-hint">
            <UiBlock v-if="streaming" as="span" class="inline-flex items-center gap-1.5 font-medium text-rd-accent">
              <UiBlock as="span" class="plugin-composer-dot size-1.5 rounded-full bg-rd-accent" aria-hidden="true" />
              {{ $t('rdPlugins.chatThinking') }}
            </UiBlock>
            <template v-else>{{ $t('plugins.chatHint') }}</template>
          </UiText>
        </template>
        <template #action>
          <UiStack :direction="UiDirection.Row" :gap="UiGap.Xs" :align="UiCrossAlign.Center">
            <UiIconButton
              v-if="voice.available.value && voice.handsFreeSupported.value"
              :icon="voice.handsFree.value ? Ear : EarOff"
              :label="voice.handsFree.value ? $t('plugins.chatWakeOff') : $t('plugins.chatWakeOn')"
              :variant="UiIconButtonVariant.Ghost"
              :class="voice.handsFree.value ? 'text-rd-accent' : ''"
              :aria-pressed="voice.handsFree.value"
              testid="plugin-chat-wake"
              @click="voice.toggleHandsFree"
            />
            <UiIconButton
              v-if="voice.available.value"
              :icon="voiceIcon"
              :label="voiceLabel"
              :variant="voice.state.value === PluginChatVoiceState.Recording ? UiIconButtonVariant.Danger : UiIconButtonVariant.Ghost"
              :disabled="streaming || voice.state.value === PluginChatVoiceState.Transcribing"
              :class="voice.state.value === PluginChatVoiceState.Recording ? 'plugin-composer-recording' : ''"
              testid="plugin-chat-voice"
              @click="voice.toggle"
            />
            <UiIconButton
              :icon="streaming ? Square : ArrowUp"
              :label="streaming ? $t('plugins.chatStop') : $t('common.send')"
              :variant="UiIconButtonVariant.Primary"
              :disabled="!streaming && !canSend"
              :testid="streaming ? 'plugin-chat-stop' : 'plugin-chat-send'"
              class="shadow-glow-primary transition duration-base ease-spring hover:-translate-y-px hover:-rotate-6 active:scale-95"
              @click="handleAction"
            />
          </UiStack>
        </template>
      </UiPromptInput>
    </UiBlock>
    <UiText v-if="voice.error.value" :size="UiTextSize.Xs" :tone="UiTextTone.Danger" role="alert" data-testid="plugin-chat-voice-error">{{ voice.error.value }}</UiText>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginChatComposer. The message box of a plugin chat: what the message will carry above the text (the `top` slot, such
 * as the elements picked on a preview), a growing field, the chat's own controls (the `tools` slot), a quiet hint about the keyboard and the send control, which turns
 * into Stop while a reply streams. Send and Stop are one button that changes its icon, label and action, so the keyboard
 * focus stays on it when a reply starts.
 *
 * The box stands on a brand glow that shows while the field has focus and flows round the edge while a reply streams;
 * the hint then says the assistant is working. Every motion stands still for readers who ask for reduced motion.
 *
 * It owns no draft: the text is the chat's (v-model), kept by `usePluginChatDraft`. Enter in the field and the Send
 * button both ask the chat to `send`; the chat decides whether a send is allowed. `focus()` puts the cursor back in the
 * field, which the chat does after every send.
 *
 * When the chat has a `voice` route, a microphone sits beside Send: a press records, a second press stops and the
 * plugin turns the clip into text, which is added to the draft for the reader to read and send (`usePluginChatVoice`).
 */
import { ArrowUp, Ear, EarOff, Loader2, Mic, Square } from 'lucide-vue-next'
import { PluginChatVoiceState, usePluginChatVoice } from '~/composables/usePluginChatVoice'
import type { PluginViewRoute } from '~/types/pluginviewroute'
import { UiCrossAlign, UiDirection, UiGap, UiIconButtonVariant, UiTextSize, UiTextTag, UiTextTone } from '~/utils/ui/enums'

/** Props of PluginChatComposer. */
interface Props {
  /** Hint shown inside the empty field. */
  placeholder: string
  /** The most characters a message may have. */
  maxLength?: number
  /** Whether a reply streams, which turns Send into Stop. */
  streaming: boolean
  /** Whether a message can be sent now. */
  canSend: boolean
  /** The route that turns a recorded clip into text; no microphone when absent. */
  voiceRoute?: PluginViewRoute
}

/** The props. */
const props = withDefaults(defineProps<Props>(), {
  maxLength: undefined,
  voiceRoute: undefined,
})

/** The translator. */
const { t } = useI18n()

/** The message being written. */
const draft = defineModel<string>({ required: true })

/** The events of PluginChatComposer. */
const emit = defineEmits<{
  /** The reader asked to send the message. */
  send: []
  /** The reader asked to stop the reply. */
  stop: []
}>()

/** The field. */
const input = ref<{ focus: () => void } | null>(null)

/** What the field held when the recording started; the spoken words go after it and replace each other as they grow. */
let draftBefore = ''

/** The microphone: the words appear in the field as they are said, after what was already written. */
const voice = usePluginChatVoice(() => props.voiceRoute, (text) => {
  draft.value = draftBefore.trim() === '' ? text : `${draftBefore.trimEnd()} ${text}`
  input.value?.focus()
}, () => props.streaming, () => {
  draftBefore = draft.value
})

/** Which voice strip shows: while recording, while the clip turns into text, or while waiting for "Hi Sonik". */
const voiceStrip = computed<'recording' | 'transcribing' | 'waiting' | null>(() => {
  if (voice.state.value === PluginChatVoiceState.Recording) {
    return 'recording'
  }
  if (voice.state.value === PluginChatVoiceState.Transcribing) {
    return 'transcribing'
  }
  return voice.waiting.value ? 'waiting' : null
})

/** The strip's first line. */
const voiceStripTitle = computed(() => {
  if (voiceStrip.value === 'recording') {
    return t('plugins.chatVoiceListening')
  }
  return voiceStrip.value === 'transcribing' ? t('plugins.chatVoiceTranscribing') : t('plugins.chatWakeWaiting')
})

/** The strip's second line: what happens next. */
const voiceStripLine = computed(() => {
  if (voiceStrip.value === 'recording') {
    return t('plugins.chatVoiceSilenceHint')
  }
  return voiceStrip.value === 'transcribing' ? t('plugins.chatVoiceTranscribingHint') : t('plugins.chatWakeHint')
})

/** The microphone's icon: a spinner while the clip is turned into text, a stop square while recording. */
const voiceIcon = computed(() => {
  if (voice.state.value === PluginChatVoiceState.Transcribing) {
    return Loader2
  }
  return voice.state.value === PluginChatVoiceState.Recording ? Square : Mic
})

/** The microphone's accessible name, which says what a press does now. */
const voiceLabel = computed(() => {
  if (voice.state.value === PluginChatVoiceState.Transcribing) {
    return t('plugins.chatVoiceTranscribing')
  }
  return voice.state.value === PluginChatVoiceState.Recording ? t('plugins.chatVoiceStop') : t('plugins.chatVoiceStart')
})

/**
 * Runs the action button's current job: stops the reply while one streams, otherwise asks to send.
 *
 * @returns Nothing.
 */
const handleAction = (): void => {
  if (props.streaming) {
    emit('stop')
  } else {
    emit('send')
  }
}

/**
 * Puts the keyboard focus in the field.
 *
 * @returns Nothing.
 */
const focus = (): void => {
  input.value?.focus()
}

/** The handle the parent reaches the field through. */
defineExpose({ focus })
</script>

<style scoped>
.plugin-composer-glow {
  background: var(--rd-grad);
  filter: blur(10px);
  opacity: 0;
  transition: opacity var(--duration-slow) var(--ease-out);
}

.group:focus-within .plugin-composer-glow {
  opacity: 0.35;
}

.plugin-composer-busy .plugin-composer-glow {
  opacity: 0.5;
  background-size: 200% 200%;
  animation: plugin-composer-flow 2.4s ease-in-out infinite;
}

.plugin-composer-dot,
.plugin-composer-recording {
  animation: plugin-composer-blink 1.2s ease-in-out infinite;
}

@keyframes plugin-composer-flow {
  0%,
  100% {
    background-position: 0% 50%;
    opacity: 0.35;
  }

  50% {
    background-position: 100% 50%;
    opacity: 0.6;
  }
}

@keyframes plugin-composer-blink {
  50% {
    opacity: 0.25;
  }
}

/* Recording: the box glows in the brand gradient, brighter as the voice gets louder. */
.plugin-composer-listening .plugin-composer-glow {
  opacity: calc(0.45 + var(--voice-level, 0) * 0.5);
  background-size: 200% 200%;
  animation: plugin-composer-flow 1.6s ease-in-out infinite;
}

.plugin-voice-strip {
  --voice-level: 0;

  border-color: var(--rd-line);
  background: var(--rd-surface-2);
}

.plugin-voice-recording {
  border-color: color-mix(in srgb, var(--rd-bad) 45%, transparent);
}

.plugin-voice-orb {
  color: var(--rd-muted);
  background: var(--rd-surface-3);
}

.plugin-voice-recording .plugin-voice-orb {
  color: var(--rd-surface);
  background: var(--rd-bad);
  transform: scale(calc(1 + var(--voice-level) * 0.25));
  transition: transform 100ms linear;
}

.plugin-voice-waiting .plugin-voice-orb {
  color: var(--rd-accent);
  transform: scale(calc(1 + var(--voice-level) * 0.15));
  transition: transform 100ms linear;
}

.plugin-voice-waiting .plugin-voice-bar {
  background: var(--rd-accent);
  opacity: 0.6;
}

.plugin-voice-ring {
  border: 2px solid currentcolor;
  opacity: 0;
}

.plugin-voice-recording .plugin-voice-ring {
  border-color: var(--rd-bad);
  animation: plugin-voice-ripple 1.6s ease-out infinite;
}

.plugin-voice-waiting .plugin-voice-ring {
  animation: plugin-voice-ripple 2.8s ease-out infinite;
}

.plugin-voice-ring-late {
  animation-delay: 0.8s !important;
}

.plugin-voice-bar {
  height: 100%;
  background: var(--rd-bad);
  transform-origin: center;
  transform: scaleY(calc(0.2 + var(--voice-level) * (0.4 + 0.15 * var(--bar))));
  transition: transform 100ms linear;
  animation: plugin-voice-wobble 0.9s ease-in-out infinite;
  animation-delay: calc(var(--bar) * -0.15s);
}

@keyframes plugin-voice-ripple {
  0% {
    opacity: 0.6;
    transform: scale(1);
  }

  100% {
    opacity: 0;
    transform: scale(1.9);
  }
}

@keyframes plugin-voice-wobble {
  50% {
    opacity: 0.6;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-composer-busy .plugin-composer-glow,
  .plugin-composer-listening .plugin-composer-glow,
  .plugin-composer-dot,
  .plugin-composer-recording,
  .plugin-voice-ring,
  .plugin-voice-bar {
    animation: none;
  }
}
</style>
