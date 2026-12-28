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
      <!-- While the reply is written the mark breathes, so the reader sees the assistant at work. -->
      <UiAssistantMark :label="assistantLabel" :icon="pluginIcon" :class="writing ? 'plugin-mark-breathing' : ''" />
      <UiText v-if="assistantLabel" :as="UiTextTag.Span" :size="UiTextSize.Sm" :weight="UiTextWeight.Medium" class="truncate" data-testid="plugin-chat-assistant-label">{{ assistantLabel }}</UiText>
    </UiStack>
    <UiStack :gap="UiGap.Xs" class="min-w-0">
      <UiMessageBubble v-if="hasBody || progress">
        <UiStack v-if="message.text !== '' || message.links.length" :gap="UiGap.Xs" class="text-rd-text" :data-testid="`plugin-chat-${message.role}`">
          <UiMarkdownText
            v-if="message.text !== ''"
            :text="shownText"
            :copy-label="$t('plugins.chatCopyCode')"
            :copied-label="$t('common.copied')"
            :caret="writing"
          />
          <template v-for="link in message.links" :key="link.key">
            <UiLink v-if="link.external" :href="link.href" external :tone="UiLinkTone.Primary" class="block" testid="plugin-chat-link">{{ link.text }}</UiLink>
            <UiLink v-else :to="link.href" :tone="UiLinkTone.Primary" class="block" testid="plugin-chat-link">{{ link.text }}</UiLink>
          </template>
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
        <PluginChatProgress v-if="progress" :text="progress" :since="startedAt" />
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
 * assistant mark breathes and a line says what the assistant does now with the time since the reply began (`PluginChatProgress`).
 * Every motion stands still for readers who ask for reduced motion. The mark is the plugin's own icon when it ships one.
 *
 * A reply is read as the small Markdown subset of `UiMarkdownText` (code blocks carry their own copy button) and ends in a
 * blinking caret while it is written. What arrives in a burst is written out evenly
 * (`useSmoothText`). Steps, issues and result cards follow the text, and the line stands last for as long as the reply is written: it
 * says what the plugin reports (`status`), else that the assistant writes while text arrives and that it thinks otherwise. The time shows for
 * a message this session wrote, never for one read from the history.
 */
import { MousePointer2 } from 'lucide-vue-next'
import { usePluginIcon } from '~/composables/usePluginView'
import { useSmoothText } from '~/composables/useSmoothText'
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
  /** The text on screen grew, so the log may have to follow it. */
  grow: []
}>()

/** Translates the line shown before the first words. */
const { t } = useI18n()

/** The address of the plugin's own icon; undefined when it ships none. */
const pluginIcon = usePluginIcon()

/** When the message appeared, which for a reply being written is when it began. */
const startedAt = Date.now()

/** The time the message was written, for the reader. */
const time = computed(() => formatTime(props.message.sentAt))

/** The same moment for the `datetime` attribute. */
const isoTime = computed(() => (props.message.sentAt ? new Date(props.message.sentAt).toISOString() : undefined))

/** The part of the text on screen: a burst of a reply being written is written out evenly. */
const shownText = useSmoothText(() => props.message.text, () => props.writing)

watch(shownText, () => emit('grow'), { flush: 'post' })

/** Whether the reply has anything of its own to show inside its bubble: text, a link, steps, issues or cards. */
const hasBody = computed(() =>
  props.message.text !== '' || props.message.links.length > 0
  || props.message.steps.length > 0 || props.message.results.length > 0 || props.message.issues.length > 0)

/** What the assistant does now: the plugin's status, else that it writes while text arrives and thinks otherwise; empty once the reply is finished. */
const progress = computed(() => {
  if (!props.writing) {
    return ''
  }
  return props.message.status || t(props.message.answering ? 'plugins.chatWriting' : 'plugins.chatThinking')
})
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

.plugin-mark-breathing {
  animation: plugin-mark-breathe 1.4s ease-in-out infinite;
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

@keyframes plugin-mark-breathe {
  0%,
  100% {
    opacity: 1;
    transform: scale(1);
    filter: drop-shadow(0 0 0 transparent);
  }

  50% {
    opacity: 0.6;
    transform: scale(0.88);
    filter: drop-shadow(0 0 6px var(--rd-accent));
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-msg,
  .plugin-msg-meta,
  .plugin-mark-breathing {
    animation: none;
  }
}
</style>
