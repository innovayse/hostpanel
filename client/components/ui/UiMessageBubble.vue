<template>
  <div :class="classes" :data-side="side" data-testid="ui-message-bubble">
    <slot />
  </div>
</template>

<script setup lang="ts">
/**
 * UiMessageBubble: the surface of one chat message. The reader's own message is filled with the accent and its contrast
 * text, with the soft accent glow; the other party's is a neutral tinted surface with a hairline border, so a long answer
 * stays calm and the reader's turns stand out. A bubble is at most a reading measure wide; the caller aligns it.
 *
 * The content is the default slot, never bound as HTML; line breaks of the reader's own text are kept. It rises into place
 * as it appears; the reduced-motion tokens shorten that to nothing.
 */
import { computed } from 'vue'
import { UiChatBubbleSide } from '~/utils/ui/enums'

/** Props of UiMessageBubble. */
interface Props {
  /** Who wrote the message. */
  side?: `${UiChatBubbleSide}`
}

/** Props with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  side: UiChatBubbleSide.Other,
})

/** Surface, border and text per side, from the theme tokens. */
const SIDE_CLASSES: Readonly<Record<`${UiChatBubbleSide}`, string>> = {
  [UiChatBubbleSide.Own]: 'whitespace-pre-line bg-rd-accent text-on-brand shadow-[var(--rd-shadow-2)]',
  [UiChatBubbleSide.Other]: 'border border-rd-line bg-rd-surface-2 text-rd-text',
}

/** Class list of the bubble. */
const classes = computed(() => [
  'min-w-0 max-w-[75ch] animate-rise rounded-[var(--rd-r-lg)] px-3.5 py-2.5 text-sm leading-6',
  SIDE_CLASSES[props.side],
].join(' '))
</script>
