<template>
  <span
    class="grid size-8 shrink-0 place-items-center rounded-control bg-gradient-brand text-on-brand shadow-glow-primary"
    :title="label"
    aria-hidden="true"
    data-testid="ui-assistant-mark"
  >
    <Sparkles :size="16" :stroke-width="2" />
  </span>
</template>

<script setup lang="ts">
/**
 * UiAssistantMark: the square brand mark that signs the replies of an assistant in a chat, on the brand gradient with its
 * soft glow.
 *
 * Decorative: the reply's own name line, when there is one, names the sender, so the mark is hidden from assistive
 * technology; `label` only gives sighted readers a tooltip.
 */
import { Sparkles } from 'lucide-vue-next'

/** Props of UiAssistantMark. */
interface Props {
  /** The sender's name, shown as the tooltip. */
  label?: string
}

withDefaults(defineProps<Props>(), {
  label: undefined,
})
</script>
