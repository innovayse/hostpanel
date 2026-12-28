<template>
  <UiStack :direction="UiDirection.Row" :gap="UiGap.Xs" wrap class="min-w-0" role="group" :aria-label="$t('plugins.chatSelectionActions')" data-testid="plugin-chat-selection-actions">
    <UiButton
      v-for="(action, position) in actions"
      :key="`${position}-${action.label}`"
      :variant="UiButtonVariant.Outline"
      :size="UiSize.Sm"
      :disabled="disabled"
      class="rounded-pill"
      :data-testid="`plugin-chat-selection-action-${position}`"
      @click="choose(action)"
    >
      {{ action.label }}
    </UiButton>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginChatSelectionActions: what a reader can do with the elements selected on a preview, one button each. A press writes
 * the beginning of the message and leaves the sending to the reader, who may have to finish it ("Change the text to: ").
 * Pressing another button changes that beginning and keeps what the reader wrote after it.
 */
import type { PluginChatSuggestion } from '~/types/pluginblock'
import { UiButtonVariant, UiDirection, UiGap, UiSize } from '~/utils/ui/enums'

/** Props of PluginChatSelectionActions. */
interface Props {
  /** The actions; `text` is the beginning of the message, the label when absent. */
  actions: readonly PluginChatSuggestion[]
  /** Whether the buttons are disabled, as while a reply streams. */
  disabled: boolean
}

/** The props. */
const props = defineProps<Props>()

/** The message being written. */
const draft = defineModel<string>({ required: true })

/** The events of PluginChatSelectionActions. */
const emit = defineEmits<{
  /** A beginning was written, so the field should take the focus. */
  chosen: []
}>()

/**
 * The beginning an action writes, with one space after it.
 *
 * @param action - The action.
 * @returns The text.
 */
const beginning = (action: PluginChatSuggestion): string => `${(action.text ?? action.label).trimEnd()} `

/**
 * Puts an action's beginning before what the reader wrote, in place of another action's.
 *
 * @param action - The chosen action.
 * @returns Nothing.
 */
const choose = (action: PluginChatSuggestion): void => {
  const earlier = props.actions.map(beginning).find(text => draft.value.startsWith(text)) ?? ''
  draft.value = beginning(action) + draft.value.slice(earlier.length)
  emit('chosen')
}
</script>
