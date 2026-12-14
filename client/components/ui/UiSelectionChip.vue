<template>
  <span class="inline-flex h-7 max-w-full items-center gap-1.5 rounded-[var(--rd-r-sm)] bg-rd-accent-soft pl-2.5 pr-0.5 text-xs font-semibold text-rd-accent">
    <MousePointerClick :size="12" :stroke-width="2" class="shrink-0" aria-hidden="true" />
    <span class="min-w-0 truncate">{{ label }}</span>
    <button
      type="button"
      :aria-label="removeLabel"
      :title="removeLabel"
      :data-testid="removeTestid"
      :class="REMOVE_CLASSES"
      @click="emit('remove')"
    >
      <X :size="12" :stroke-width="2" aria-hidden="true" />
    </button>
  </span>
</template>

<script setup lang="ts">
/**
 * UiSelectionChip: one element the reader picked, shown as a small accent chip with a pointer mark, its label and a
 * remove button. The label is text, never HTML; the test id of the chip falls through to its root.
 */
import { MousePointerClick, X } from 'lucide-vue-next'
import { FOCUS_RING } from '~/utils/ui/tones'

/** Props of UiSelectionChip. */
interface Props {
  /** What was picked, as its owner names it. */
  label: string
  /** Accessible name of the remove button. */
  removeLabel: string
  /** `data-testid` of the remove button. */
  removeTestid?: string
}

withDefaults(defineProps<Props>(), {
  removeTestid: undefined,
})

/** The events of UiSelectionChip. */
const emit = defineEmits<{
  /** The reader asked to drop the element. */
  remove: []
}>()

/** Class list of the remove button: a small square that lights up on hover. */
const REMOVE_CLASSES = `relative grid size-6 shrink-0 place-items-center before:absolute before:-inset-2.5 before:content-[''] rounded-[var(--rd-r-sm)] opacity-70 transition duration-fast hover:bg-rd-accent/15 hover:opacity-100 ${FOCUS_RING}`
</script>
