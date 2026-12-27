<template>
  <UiStack v-if="message.role === PluginChatRole.User" :gap="UiGap.Xs" :align="UiCrossAlign.End" class="plugin-msg plugin-msg-own pl-[15%]">
    <UiMessageBubble side="own" :data-testid="`plugin-chat-${message.role}`">
      {{ message.text }}
      <UiStack v-if="message.selectionChips?.length" :direction="UiDirection.Row" :gap="UiGap.Xs" wrap class="mt-1.5" data-testid="plugin-chat-message-selection">
        <UiBlock v-for="chip in message.selectionChips" :key="chip.id" as="span" class="inline-flex h-6 items-center gap-1 rounded-control bg-on-brand/20 px-2 text-xs font-semibold">
          <MousePointer2 :size="12" aria-hidden="true" />{{ chip.label }}
        </UiBlock>
      </UiStack>
    </UiMessageBubble>
    <UiText v-if="message.sentAt" :as="UiTextTag.Time" :datetime="isoTime" :size="UiTextSize.Xs" :tone="UiTextTone.Subtle" data-testid="plugin-chat-time">{{ time }}</UiText>
  </UiStack>
  <UiStack v-else :gap="UiGap.Sm" class="plugin-msg min-w-0" data-testid="plugin-chat-reply">
    <!-- The signature stands over the reply, not beside it, so the reply has the whole width of a narrow pane. -->
    <UiStack :direction="UiDirection.Row" :gap="UiGap.Sm" :align="UiCrossAlign.Center" class="min-w-0">
      <!-- While the reply is written the mark breathes with a soft halo, so the reader sees the assistant at work. -->
      <UiBlock as="span" class="relative shrink-0">
        <UiBlock v-if="writing" as="span" class="plugin-mark-halo absolute inset-0 rounded-lg bg-rd-accent/40" aria-hidden="true" />
        <UiAssistantMark :label="assistantLabel" class="relative" />
      </UiBlock>
      <UiText v-if="assistantLabel" :as="UiTextTag.Span" :size="UiTextSize.Sm" :weight="UiTextWeight.Medium" class="truncate" data-testid="plugin-chat-assistant-label">{{ assistantLabel }}</UiText>
    </UiStack>
    <UiStack :gap="UiGap.Xs" class="min-w-0">
      <UiMessageBubble v-if="hasBody">
        <UiStack v-if="message.text !== '' || message.links.length" :gap="UiGap.Xs" class="text-sm text-rd-text" :data-testid="`plugin-chat-${message.role}`">
          <UiMarkdownText
            v-if="message.text !== ''"
            :text="message.text"
            :copy-label="$t('plugins.chatCopyCode')"
            :copied-label="$t('common.copied')"
            :caret="writing"
          />
          <template v-for="link in message.links" :key="link.key">
            <UiLink v-if="link.external" :href="link.href" external :tone="UiLinkTone.Primary" class="block" testid="plugin-chat-link">{{ link.text }}</UiLink>
            <UiLink v-else :to="link.href" :tone="UiLinkTone.Primary" class="block" testid="plugin-chat-link">{{ link.text }}</UiLink>
          </template>
        </UiStack>
        <UiStack v-if="writing && message.status" :direction="UiDirection.Row" :gap="UiGap.Xs" :align="UiCrossAlign.Center" class="w-fit max-w-full rounded-xl border border-rd-accent/30 bg-rd-accent/5 px-2.5 py-1.5" role="status">
          <LoaderCircle :size="14" class="shrink-0 animate-spin text-rd-accent motion-reduce:animate-none" aria-hidden="true" />
          <UiText :as="UiTextTag.Span" :size="UiTextSize.Xs" class="plugin-status-text min-w-0 font-medium" data-testid="plugin-chat-status">{{ message.status }}</UiText>
        </UiStack>
        <PluginChatSteps v-if="message.steps.length" :steps="message.steps" />
        <UiAlert v-for="issue in message.issues" :key="issue.key" :variant="UiAlertVariant.Error" data-testid="plugin-chat-issue">{{ issue.text }}</UiAlert>
        <PluginChatResultCard
          v-for="result in message.results"
          :key="result.key"
          :result="result"
          :refresh="refresh"
          :disabled="disabled"
          @resend="emit('resend')"
        />
      </UiMessageBubble>
      <UiMessageBubble v-else-if="waiting">
        <UiTypingDots :label="$t('plugins.chatWriting')" />
      </UiMessageBubble>
      <UiStack v-if="!writing && (message.text !== '' || message.sentAt)" :direction="UiDirection.Row" :gap="UiGap.Xs" :align="UiCrossAlign.Center" class="plugin-msg-meta">
        <UiCopyButton
          v-if="message.text !== ''"
          :value="message.text"
          :label="$t('plugins.chatCopy')"
          :copied-label="$t('common.copied')"
          testid="plugin-chat-copy"
        />
        <UiText v-if="message.sentAt" :as="UiTextTag.Time" :datetime="isoTime" :size="UiTextSize.Xs" :tone="UiTextTone.Subtle" data-testid="plugin-chat-time">{{ time }}</UiText>
      </UiStack>
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginChatMessage: one message of a plugin chat. The reader's own message is an accent bubble on the right; the plugin's
 * reply stands under the assistant mark and its optional name with no frame of its own, over the whole width of the chat up
 * to about 75 characters, with a copy button under it. Both rise into place as they appear. While a reply is written the
 * assistant mark breathes with a soft halo and the plugin's `status` is a pill whose words shimmer. Every motion stands still for readers
 * who ask for reduced motion.
 *
 * A reply is read as the small Markdown subset of `UiMarkdownText` (code blocks carry their own copy button) and ends in a
 * blinking caret while it is written. Before its first words it shows the typing dots; what the plugin says it is doing
 * (`status`) shows inside it with a spinner. Steps, issues and result cards follow the text. The time shows for
 * a message this session wrote, never for one read from the history.
 */
import { LoaderCircle, MousePointer2 } from 'lucide-vue-next'
import type { PluginChatMessage } from '~/types/pluginchatmessage'
import { PluginChatRole } from '~/types/pluginchatrole'
import { formatTime } from '~/utils/formatDate'
import { UiAlertVariant, UiCrossAlign, UiDirection, UiGap, UiLinkTone, UiTextSize, UiTextTag, UiTextTone, UiTextWeight } from '~/utils/ui/enums'

/** Props of PluginChatMessage. */
interface Props {
  /** The message. */
  message: PluginChatMessage
  /** The name that signs a reply; absent, a reply is signed by the avatar alone. */
  assistantLabel?: string
  /** The ids of the blocks the chat reads again after a turn; passed on to a card's actions. */
  refresh: readonly string[]
  /** Whether a "try again" on a card is disabled, as while a reply streams. */
  disabled: boolean
  /** Whether this is the reply being written now. */
  writing: boolean
}

/** The props. */
const props = withDefaults(defineProps<Props>(), {
  assistantLabel: undefined,
})

/** The events of PluginChatMessage. */
const emit = defineEmits<{
  /** A card's action asked to send the conversation's last message again. */
  resend: []
}>()

/** The time the message was written, for the reader. */
const time = computed(() => formatTime(props.message.sentAt))

/** The same moment for the `datetime` attribute. */
const isoTime = computed(() => (props.message.sentAt ? new Date(props.message.sentAt).toISOString() : undefined))

/** Whether the reply has anything to show inside its bubble: text, a link, a status, steps, issues or cards. */
const hasBody = computed(() =>
  props.message.text !== '' || props.message.links.length > 0 || (props.writing && props.message.status !== '')
  || props.message.steps.length > 0 || props.message.results.length > 0 || props.message.issues.length > 0)

/** Whether the reply has shown nothing yet while it is written: the typing dots stand in. */
const waiting = computed(() =>
  props.writing && props.message.text === '' && props.message.status === '' && props.message.links.length === 0
  && props.message.steps.length === 0 && props.message.results.length === 0 && props.message.issues.length === 0)
</script>

<style scoped>
.plugin-msg {
  animation: plugin-msg-in 0.45s var(--ease-spring) both;
  transform-origin: left bottom;
}

.plugin-msg-own {
  transform-origin: right bottom;
}

.plugin-msg-meta {
  animation: plugin-msg-fade 0.4s var(--ease-out) both;
}

.plugin-mark-halo {
  animation: plugin-mark-halo 1.6s var(--ease-out) infinite;
}

.plugin-status-text {
  background: linear-gradient(90deg, var(--rd-muted) 0%, var(--rd-text) 50%, var(--rd-muted) 100%);
  background-size: 200% 100%;
  background-clip: text;
  -webkit-background-clip: text;
  color: transparent;
  animation: plugin-status-shimmer 2s linear infinite;
}

@keyframes plugin-msg-in {
  from {
    opacity: 0;
    transform: translateY(10px) scale(0.96);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@keyframes plugin-msg-fade {
  from {
    opacity: 0;
  }

  to {
    opacity: 1;
  }
}

@keyframes plugin-mark-halo {
  0% {
    opacity: 0.6;
    transform: scale(1);
  }

  100% {
    opacity: 0;
    transform: scale(1.6);
  }
}

@keyframes plugin-status-shimmer {
  from {
    background-position: 100% 0;
  }

  to {
    background-position: -100% 0;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-msg,
  .plugin-msg-meta,
  .plugin-mark-halo,
  .plugin-status-text {
    animation: none;
  }

  .plugin-mark-halo {
    opacity: 0;
  }

  .plugin-status-text {
    color: var(--rd-muted);
    background: none;
  }
}
</style>
