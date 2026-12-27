<template>
  <UiPopover v-model="open" :align="UiMenuAlign.Start" panel-class="w-72">
    <template #trigger="{ toggle }">
      <UiIconButton
        :icon="Lightbulb"
        :label="$t('rdPlugins.chatIdeas')"
        :variant="UiIconButtonVariant.Ghost"
        :disabled="disabled"
        aria-haspopup="menu"
        :aria-expanded="open"
        testid="plugin-chat-ideas"
        @click="toggle"
      />
    </template>
    <UiButton
      v-for="(suggestion, position) in suggestions"
      :key="`${position}-${suggestion.label}`"
      :variant="UiButtonVariant.Ghost"
      :size="UiSize.Sm"
      role="menuitem"
      full-width
      class="!justify-start gap-2 !whitespace-normal !text-left"
      :data-testid="`plugin-chat-quick-${position}`"
      @click="choose(suggestion)"
    >
      <Sparkles :size="14" :stroke-width="2" class="shrink-0 text-rd-accent" aria-hidden="true" />
      {{ suggestion.label }}
    </UiButton>
  </UiPopover>
</template>

<script setup lang="ts">
/**
 * PluginChatIdeas: the chat's ready-made messages behind one button of the composer, once the conversation has begun. As
 * chips over the field they took a line or two from a narrow conversation for good; here they take none until asked for.
 */
import { Lightbulb, Sparkles } from 'lucide-vue-next'
import type { PluginChatSuggestion } from '~/types/pluginblock'
import { UiButtonVariant, UiIconButtonVariant, UiMenuAlign, UiSize } from '~/utils/ui/enums'

/** Props of PluginChatIdeas. */
interface Props {
  /** The ready-made messages. */
  suggestions: readonly PluginChatSuggestion[]
  /** Whether the menu is disabled, as while a reply streams. */
  disabled: boolean
}

/** The props, read in the template. */
defineProps<Props>()

/** The events of PluginChatIdeas. */
const emit = defineEmits<{
  /** The reader chose a message: the text to send. */
  pick: [text: string]
}>()

/** Whether the menu is open. */
const open = ref(false)

/**
 * Closes the menu and asks the chat to send the chosen message.
 *
 * @param suggestion - The chosen message.
 * @returns Nothing.
 */
const choose = (suggestion: PluginChatSuggestion): void => {
  open.value = false
  emit('pick', suggestion.text ?? suggestion.label)
}
</script>
