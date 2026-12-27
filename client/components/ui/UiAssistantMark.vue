<template>
  <span
    class="grid size-6 shrink-0 place-items-center rounded-lg bg-gradient-brand text-on-brand"
    :title="label"
    aria-hidden="true"
    data-testid="ui-assistant-mark"
  >
    <Sparkles :size="14" :stroke-width="2" />
  </span>
</template>

<script setup lang="ts">
/**
 * UiAssistantMark: the small square brand mark that signs the replies of an assistant in a chat, on the brand gradient.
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
