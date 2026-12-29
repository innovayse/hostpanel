<template>
  <span
    class="grid size-7 shrink-0 place-items-center rounded-full bg-rd-accent-soft text-rd-accent"
    :title="label"
    aria-hidden="true"
    data-testid="ui-chat-avatar"
  >
    <UiImage src="/sonik-mark.svg" alt="" :width="20" :height="20" unoptimised />
  </span>
</template>

<script setup lang="ts">
/**
 * UiChatAvatar: the round mark that signs the replies of the other party in a chat.
 *
 * Decorative: the reply's own name line, when there is one, names the sender, so the mark is hidden from assistive
 * technology; `label` only gives sighted readers a tooltip.
 */

/** Props of UiChatAvatar. */
interface Props {
  /** The sender's name, shown as the tooltip. */
  label?: string
}

/** The props, read in the template. */
withDefaults(defineProps<Props>(), {
  label: undefined,
})
</script>
