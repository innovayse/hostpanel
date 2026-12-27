<template>
  <UiCard padding="none" class="plugin-chat relative p-3 sm:p-4 flex flex-1 flex-col overflow-hidden md:min-h-0" data-testid="plugin-chat">
    <!-- A thin brand line along the top edge, alive while a reply streams. -->
    <UiBlock as="span" :class="['pointer-events-none absolute inset-x-0 top-0 h-0.5 bg-gradient-brand transition-opacity duration-slow', streaming ? 'plugin-chat-busy opacity-100' : 'opacity-0']" aria-hidden="true" />
    <UiStack :gap="UiGap.Sm" class="flex-1 md:min-h-0">
      <!-- The log fills the pane and scrolls by itself, so the composer below it stays at the bottom. -->
      <UiStack :gap="UiGap.None" class="relative flex-1 md:min-h-0">
        <UiScrollArea
          v-model:element="log"
          role="log"
          aria-live="polite"
          :aria-busy="streaming"
          :aria-label="$t('plugins.chatLog')"
          :class="['plugin-chat-log -mr-2 min-h-64 flex-1 overflow-x-hidden overscroll-contain pr-2 sm:-mr-3 sm:pr-3', inPane ? 'max-h-[60dvh] md:max-h-none' : 'max-h-[60dvh]']"
          data-testid="plugin-chat-log"
          @scroll="onScroll"
        >
          <!-- While the history is read, ghost bubbles stand where the conversation will be. -->
          <UiStack v-if="!loaded && messages.length === 0" :gap="UiGap.Md" class="px-1 py-3" aria-hidden="true" data-testid="plugin-chat-loading">
            <UiBlock v-for="ghost in GHOSTS" :key="ghost.key" :class="['flex gap-2.5', ghost.own ? 'flex-row-reverse' : '']">
              <UiSkeleton v-if="!ghost.own" shape="block" class="size-6 shrink-0 rounded-lg" />
              <UiSkeleton shape="block" :class="['h-12 rounded-card', ghost.width]" />
            </UiBlock>
          </UiStack>
          <PluginChatEmpty
            v-else-if="loaded && messages.length === 0"
            :intro="block.intro"
            :placeholder="block.placeholder ?? $t('plugins.chatEmpty')"
            :suggestions="block.suggestions ?? []"
            :disabled="streaming"
            @pick="pick"
          />
          <UiStack :gap="UiGap.Lg" class="py-1" data-testid="plugin-chat-messages">
            <PluginChatMessage
              v-for="message in messages"
              :key="message.key"
              :message="message"
              :assistant-label="block.assistant?.label"
              :refresh="block.refresh ?? []"
              :disabled="streaming"
              :writing="isWriting(message.key)"
              @resend="resendLast(false)"
            />
            <UiAlert v-if="error" :variant="UiAlertVariant.Error">
              <UiText :as="UiTextTag.Span" :size="UiTextSize.Sm" data-testid="plugin-chat-error">{{ error }}</UiText>
              <template v-if="retryable" #action>
                <UiButton :variant="UiButtonVariant.Outline" :size="UiSize.Sm" :disabled="streaming" data-testid="plugin-chat-retry" @click="resendLast(true)">{{ $t('common.retry') }}</UiButton>
              </template>
            </UiAlert>
          </UiStack>
        </UiScrollArea>
        <UiStack v-if="!following" :align="UiCrossAlign.Center" class="pointer-events-none absolute inset-x-0 bottom-2">
          <UiButton :variant="UiButtonVariant.Secondary" :size="UiSize.Sm" class="pointer-events-auto animate-rise rounded-pill shadow-[var(--rd-shadow-3)]" data-testid="plugin-chat-jump" @click="jumpToLatest">
            <ArrowDown :size="14" class="mr-1" aria-hidden="true" />
            {{ $t('plugins.chatJumpToLatest') }}
          </UiButton>
        </UiStack>
      </UiStack>
      <UiStack
        v-if="loaded && messages.length > 0 && block.suggestions?.length"
        :direction="UiDirection.Row"
        :gap="UiGap.Xs"
        class="plugin-chat-quick no-scrollbar overflow-x-auto sm:flex-wrap sm:overflow-visible"
        data-testid="plugin-chat-quick"
      >
        <UiSuggestionChip
          v-for="(suggestion, position) in block.suggestions"
          :key="`${position}-${suggestion.label}`"
          :disabled="streaming"
          :data-testid="`plugin-chat-quick-${position}`"
          @click="pick(suggestion.text ?? suggestion.label)"
        >
          <Sparkles :size="12" :stroke-width="2" class="text-rd-accent" aria-hidden="true" />
          {{ suggestion.label }}
        </UiSuggestionChip>
      </UiStack>
      <UiText v-if="selection?.error.value" :size="UiTextSize.Sm" :tone="UiTextTone.Danger" data-testid="plugin-chat-selection-error">{{ selection.error.value }}</UiText>
      <UiText v-if="selectionStale" :size="UiTextSize.Sm" :tone="UiTextTone.Danger" role="alert" data-testid="plugin-chat-selection-stale">{{ $t('plugins.chatSelectionStale') }}</UiText>
      <PluginChatComposer
        ref="composer"
        v-model="draft"
        :placeholder="block.placeholder ?? $t('plugins.chatMessage')"
        :max-length="block.maxLength"
        :streaming="streaming"
        :can-send="canSend"
        :voice-route="block.voice"
        @send="send"
        @stop="stop"
      >
        <template v-if="selection?.chips.value.length" #top>
          <UiStack :direction="UiDirection.Row" :gap="UiGap.Xs" wrap class="min-w-0" data-testid="plugin-chat-selection">
            <UiSelectionChip
              v-for="chip in selection.chips.value"
              :key="chip.id"
              :label="chip.label"
              :remove-label="`${$t('common.remove')}: ${chip.label}`"
              remove-testid="plugin-chat-selection-remove"
              data-testid="plugin-chat-selection-chip"
              @remove="selection?.remove(chip.id)"
            />
          </UiStack>
        </template>
      </PluginChatComposer>
    </UiStack>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * PluginChatBlock. A chat with the plugin: earlier messages read from the `history` GET route, and each message
 * sent to the streaming `send` route (both `{ method, path }`), whose events are shown as they arrive: `delta` adds
 * text to the reply, `message` replaces it, `status` says what the plugin is doing, `error` shows the sentence (the
 * plugin's `text`, or the host's localised `message` when the plugin failed mid-stream), `link` (`{ text, url }`)
 * adds a link to the reply when the link-block rule admits the address, `done` ends the reply.
 * `step` (`{ id?, label, state }`) keeps a compact list inside the reply, a repeated key updating its row; `result`
 * adds a card with a tone edge and actions under the same link and route rules as other blocks; `issue` shows the
 * plugin's own failure in the danger tone while the stream goes on, `error` and `done` staying the host's. A malformed
 * event of these three is ignored whole. Everything is shown as text, never HTML; a reply's own text is read as the
 * small Markdown subset of `UiMarkdownText`, which builds known tags with `h()`, and the reader's own message stays as typed.
 * The events become messages in `usePluginChatMessages`; the message, the empty state, the composer and the step list are
 * their own components (PluginChatMessage, PluginChatEmpty, PluginChatComposer, PluginChatSteps). While the history is
 * read, ghost bubbles stand in its place, and while a reply streams a thin brand line runs along the card's top edge.
 *
 * The stream is read through the store, which opens it with `apiStream` (fetch through the panel's own server,
 * with the CSRF and language headers), never with `EventSource`. Stop, leaving the page and a lost connection end
 * it, and the plugin's call ends with it. After a Stop a step still running shows as stopped and no failure is shown.
 *
 * The log (`role="log"`) scrolls on its own and follows the reply, unless the reader scrolled up, when "Jump to latest"
 * offers the way back (`usePluginChatScroll`). Enter sends, Shift+Enter writes a new line, and the field takes the focus
 * again after every send.
 *
 * The unsent draft is kept in the tab's session storage (`usePluginChatDraft`) and forgotten once a reply arrived, or on
 * sign-out; leaving the page, or a Stop before the first word, keeps it. A send that got no reply (it failed, was
 * stopped, or went to a route the page cannot call) gives its text back to the field and is not left shown as sent; a
 * failed turn with a reply, or one that carried a selection, keeps its messages and offers "Retry", which replaces the
 * failed turn with a send of the same message. The turns themselves are `usePluginChatTurn`, the same in both apps;
 * this block draws them and supplies the element selection.
 *
 * A card's action reads again the blocks named in `refresh`, as a finished reply does, whether the reply ended well or
 * not. A card may also keep `details` lines behind a switch, and an action with `resend: true` sends the conversation's
 * last message again. An action with `visibleWhen` shows only while its condition holds, read again whenever a block
 * named in `refresh` is refreshed (PluginChatCardAction), so a card stops offering what no longer applies; the row of
 * actions hides itself when every action is hidden (PluginChatCardActions).
 *
 * An empty chat shows the block's `intro` and its `suggestions`, which send their text when pressed; once the conversation
 * has begun the same suggestions stay as small chips over the field: wrapped where there is room, and on a phone one row to
 * swipe, faded at its end so a cut chip reads as "more this way". `assistant.label`
 * signs each reply, `maxLength` caps the field. With `selection: true` the elements selected on the preview the reader
 * last selected on show as chips inside the message box, above the text, each labelled by the plugin, never by the frame, and go with the next
 * message; sending ends that preview's selection, and a "try again" sends the same one while that preview still holds the
 * release it was selected on. After that it sends nothing: the ids may name other content in a new release, and the message
 * without them would reach further than what the reader chose, so the reader is asked to select again and the text waits in
 * the field. When another block refreshes this one by its `id` (a "new
 * conversation" action), the reply in flight is stopped, the messages are cleared and the history is read again.
 */
import { ArrowDown, Sparkles } from 'lucide-vue-next'
import { UiAlertVariant, UiButtonVariant, UiCrossAlign, UiDirection, UiGap, UiSize, UiTextSize, UiTextTag, UiTextTone } from '~/utils/ui/enums'
import { usePluginChatTurn } from '~/composables/usePluginChatTurn'
import type { PluginChatCarried, PluginChatSelectionHooks } from '~/composables/usePluginChatTurn'
import { usePluginSelection } from '~/composables/usePluginSelection'
import { usePluginPane } from '~/composables/usePluginView'
import { usePluginsStore } from '~/stores/plugins'
import type { PluginChatBlock } from '~/types/pluginblock'
import type { PluginChatMessage } from '~/types/pluginchatmessage'
import type { PluginSelectionChip, PluginSelectionClaim } from '~/types/pluginpreviewselection'

/** Props of PluginChatBlock. */
interface Props {
  /** The block. */
  block: PluginChatBlock
}

/** One ghost bubble of the loading state. */
interface Ghost {
  /** A stable key. */
  key: number
  /** Whether it stands on the reader's side. */
  own: boolean
  /** Its width, as a complete class so Tailwind emits it. */
  width: string
}

/** The props. */
const props = defineProps<Props>()

/** The ghost bubbles shown while the history is read. */
const GHOSTS: readonly Ghost[] = [
  { key: 1, own: true, width: 'w-2/5' },
  { key: 2, own: false, width: 'w-3/5' },
  { key: 3, own: true, width: 'w-1/3' },
]

/** The selections of the document's previews; null when this chat takes none. */
const selections = props.block.selection ? usePluginSelection() : null
/** The selection this chat shows and sends: the one of the preview last selected on. */
const selection = computed(() => selections?.current.value ?? null)
/** The plugin store, which reads the history and the stream. */
const store = usePluginsStore()

/** Whether the chat sits in a split pane, which gives it its height on a wide screen. */
const inPane = usePluginPane()

/** The message field, which takes the focus back after a send. */
const composer = ref<{ focus: () => void } | null>(null)

/**
 * What a message carries once elements were selected for it: the claim goes in its body, and the message keeps the
 * claim, the chips and their preview so a "try again" can send the same.
 *
 * @param claim - The selected elements.
 * @param chips - Those elements as the plugin named them.
 * @param owner - The preview they were selected on.
 * @returns What the message carries.
 */
const carry = (claim: PluginSelectionClaim, chips: readonly PluginSelectionChip[], owner: string): PluginChatCarried => ({
  body: { selection: claim },
  mark: (message: PluginChatMessage): void => {
    message.selection = claim
    message.selectionChips = chips
    message.selectionOwner = owner
  },
})

/** The element selection of this chat, which spends it on a send and checks it again before a "try again". */
const selectionHooks: PluginChatSelectionHooks = {
  /**
   * Takes the selection into a send and ends it.
   *
   * @returns What the message carries, or undefined when nothing is selected.
   */
  spend: () => {
    const source = selection.value
    const claim = source?.claim() ?? undefined
    const chips = source ? [...source.chips.value] : []
    const owner = source?.owner ?? ''
    source?.clear()
    return claim ? carry(claim, chips, owner) : undefined
  },
  /**
   * Carries the selection of a message again.
   *
   * @param message - The message being sent again.
   * @returns What the message carries, undefined when it had no selection, null when its release changed.
   */
  repeat: (message) => {
    if (!message.selection) {
      return undefined
    }
    // Fails closed: a plugin reads a message with no selection as free to change anything, so dropping the claim would widen the edit.
    if (selections?.releaseOf(message.selectionOwner ?? '') !== message.selection.releaseId) {
      return null
    }
    return carry(message.selection, message.selectionChips ?? [], message.selectionOwner ?? '')
  },
}

/** The turns of the chat and the state the screen draws. */
const {
  messages, draft, log, following, error, retryable, selectionStale, streaming, loaded, canSend,
  isWriting, onScroll, jumpToLatest, send, pick, resendLast, stop,
} = usePluginChatTurn({
  /**
   * Reads the block this chat draws.
   *
   * @returns The block.
   */
  block: () => props.block,
  store,
  /**
   * Gives the message field the focus back.
   *
   * @returns Nothing.
   */
  focusField: () => composer.value?.focus(),
  selection: selectionHooks,
})

// The notice is about a selection the reader has since replaced once they select again; a refused retry sets it after, so it shows.
watch(() => selection.value?.chips.value, () => {
  selectionStale.value = false
})
</script>

<style scoped>
/* A quiet bar: the conversation is what the reader looks at, not the bar beside it. */
.plugin-chat-log::-webkit-scrollbar {
  width: 6px;
}

.plugin-chat-log::-webkit-scrollbar-track {
  background: var(--rd-surface);
}

.plugin-chat-log::-webkit-scrollbar-thumb {
  border: 0;
  border-radius: 999px;
  background: var(--rd-line-strong);
}

@media (max-width: 639px) {
  .plugin-chat-quick {
    padding-right: 1.5rem;
    mask-image: linear-gradient(90deg, var(--rd-text) calc(100% - 2rem), transparent);
  }
}

.plugin-chat-busy {
  background-size: 200% 100%;
  animation: plugin-chat-line 1.6s linear infinite;
}

@keyframes plugin-chat-line {
  from {
    background-position: 200% 0;
  }

  to {
    background-position: 0 0;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-chat-busy {
    animation: none;
  }
}
</style>
