<script setup lang="ts">
/**
 * The round mark that signs the replies of the other party in a chat.
 *
 * Decorative: the reply's own name line, when there is one, names the sender, so the mark is hidden from
 * assistive technology; `label` only gives sighted readers a tooltip.
 */

/** The Sonik feather, the mark of the assistant. */
const SONIK_MARK = `${import.meta.env.BASE_URL}sonik-mark.svg`

/** Props for UiChatAvatar. */
withDefaults(defineProps<{
  /** The sender's name, shown as the tooltip. */
  label?: string
}>(), {
  label: undefined,
})
</script>

<template>
  <span
    class="grid h-7 w-7 shrink-0 place-items-center rounded-full border border-border bg-surface-card"
    :title="label"
    aria-hidden="true"
    data-testid="ui-chat-avatar"
  >
    <img :src="SONIK_MARK" alt="" class="size-5 object-contain">
  </span>
</template>
