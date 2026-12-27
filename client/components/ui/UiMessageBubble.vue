<template>
  <div :class="classes" :data-side="side" data-testid="ui-message-bubble">
    <slot />
  </div>
</template>

<script setup lang="ts">
/**
 * UiMessageBubble: the frame of one chat message. The reader's own message is a solid brand bubble with its contrast text,
 * as wide as its words up to a reading measure. The other party's has no surface of its own: it takes the whole width of
 * the column up to a reading measure, which is what a long answer with lists, steps and cards needs in a narrow pane and
 * on a phone, and its parts stand under each other at one distance. The caller aligns it.
 *
 * The text is the reading size of an assistant chat, 16px on 28px lines, at every width.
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

/** Surface, width and text per side, from the theme tokens. */
const SIDE_CLASSES: Readonly<Record<`${UiChatBubbleSide}`, string>> = {
  [UiChatBubbleSide.Own]: 'max-w-[75ch] whitespace-pre-line break-words rounded-2xl bg-primary-600 px-4 py-2.5 text-on-primary',
  [UiChatBubbleSide.Other]: 'flex w-full max-w-[75ch] flex-col gap-3 text-rd-text',
}

/** Class list of the bubble. */
const classes = computed(() => [
  'min-w-0 animate-rise text-base leading-7',
  SIDE_CLASSES[props.side],
].join(' '))
</script>
