<template>
  <UiStack :gap="UiGap.Xs" data-testid="plugin-chat-composer">
    <!-- The box sits on a soft brand glow that wakes up on focus and flows while a reply streams. -->
    <UiBlock :class="['plugin-composer group relative rounded-[var(--rd-r-lg)]', streaming ? 'plugin-composer-busy' : '']">
      <UiBlock as="span" class="plugin-composer-glow pointer-events-none absolute -inset-px rounded-[var(--rd-r-lg)]" aria-hidden="true" />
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
          <UiIconButton
            :icon="streaming ? Square : ArrowUp"
            :label="streaming ? $t('plugins.chatStop') : $t('common.send')"
            :variant="UiIconButtonVariant.Primary"
            :disabled="!streaming && !canSend"
            :testid="streaming ? 'plugin-chat-stop' : 'plugin-chat-send'"
            class="shadow-glow-primary transition duration-base ease-spring hover:-translate-y-px hover:-rotate-6 active:scale-95"
            @click="handleAction"
          />
        </template>
      </UiPromptInput>
    </UiBlock>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginChatComposer. The message box of a plugin chat: what the message will carry above the text (the `top` slot, such
 * as the elements picked on a preview), a growing field, a quiet hint about the keyboard and the send control, which turns
 * into Stop while a reply streams. Send and Stop are one button that changes its icon, label and action, so the keyboard
 * focus stays on it when a reply starts.
 *
 * The box stands on a brand glow that shows while the field has focus and flows round the edge while a reply streams;
 * the hint then says the assistant is working. Every motion stands still for readers who ask for reduced motion.
 *
 * It owns no draft: the text is the chat's (v-model), kept by `usePluginChatDraft`. Enter in the field and the Send
 * button both ask the chat to `send`; the chat decides whether a send is allowed. `focus()` puts the cursor back in the
 * field, which the chat does after every send.
 */
import { ArrowUp, Square } from 'lucide-vue-next'
import { UiGap, UiIconButtonVariant, UiTextSize, UiTextTag, UiTextTone } from '~/utils/ui/enums'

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
}

/** The props. */
const props = withDefaults(defineProps<Props>(), {
  maxLength: undefined,
})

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

.plugin-composer-dot {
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

@media (prefers-reduced-motion: reduce) {
  .plugin-composer-busy .plugin-composer-glow,
  .plugin-composer-dot {
    animation: none;
  }
}
</style>
