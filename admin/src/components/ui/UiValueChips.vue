<script setup lang="ts">
/**
 * Values the reader has entered one by one, each as a removable chip. Renders nothing while there are none.
 *
 * The chips only report which one is to be removed; the owner holds the list. On a phone the remove button keeps its
 * 20px look but reaches 44px for a finger.
 */
import UiIcon from '@/components/ui/UiIcon.vue'
import UiIconButton from '@/components/ui/UiIconButton.vue'
import { Icon } from '@/lib/icons'
import type { UiValueChip } from '@/utils/ui/valueChip'
import { UiSize } from '@/utils/ui/size'

/** Props for UiValueChips. */
defineProps<{
  /** The chips, in the order they are shown. */
  chips: UiValueChip[]
}>()

const emit = defineEmits<{
  /** Emitted with the key of the chip whose remove button was pressed. */
  remove: [key: number]
}>()
</script>

<template>
  <ul v-if="chips.length > 0" class="flex flex-wrap gap-2">
    <li v-for="chip in chips" :key="chip.key">
      <span
        class="inline-flex items-center gap-1 rounded-pill border bg-surface-inset py-0.5 pl-3 pr-1 text-[0.8125rem] text-text-primary"
        :class="chip.invalid ? 'border-status-red' : 'border-border'"
        :data-testid="chip.testid"
      >
        {{ chip.label }}
        <UiIconButton
          :label="chip.removeLabel"
          :size="UiSize.Xs"
          class="relative before:absolute before:-inset-3 before:content-[''] sm:before:hidden"
          :data-testid="chip.removeTestid"
          @click="emit('remove', chip.key)"
        >
          <UiIcon :markup="Icon.Close" :size="UiSize.Xs" />
        </UiIconButton>
      </span>
    </li>
  </ul>
</template>
