<template>
  <span
    :class="['grid shrink-0 place-items-center overflow-hidden', SIZE_CLASSES[size], 'bg-rd-surface ring-1 ring-rd-line']"
    :title="label"
    aria-hidden="true"
    data-testid="ui-assistant-mark"
  >
    <UiImage
      v-if="picture"
      :src="picture"
      alt=""
      :width="ICON_PX[size].picture"
      :height="ICON_PX[size].picture"
      :fit="UiImageFit.Contain"
      :loading="UiImageLoading.Eager"
      unoptimised
      class="size-full"
      testid="ui-assistant-mark-icon"
      @error="failed = true"
    />
    <UiImage
      v-else
      src="/sonik-mark.svg"
      alt=""
      :width="ICON_PX[size].glyph"
      :height="ICON_PX[size].glyph"
      :fit="UiImageFit.Contain"
      :loading="UiImageLoading.Eager"
      unoptimised
      testid="ui-assistant-mark-sonik"
    />
  </span>
</template>

<script setup lang="ts">
/**
 * UiAssistantMark: the small square mark that signs the replies of an assistant in a chat: the assistant's own picture, or a
 * Sonik feather when it has none or the picture cannot be loaded.
 *
 * Decorative: the reply's own name line, when there is one, names the sender, so the mark is hidden from assistive
 * technology; `label` only gives sighted readers a tooltip.
 */
import { computed, ref, watch } from 'vue'
import { UiImageFit, UiImageLoading } from '~/utils/ui/enums'

/** The sizes of the mark: beside a line of text, or as the head of an empty chat. */
type MarkSize = 'sm' | 'lg'

/** Props of UiAssistantMark. */
interface Props {
  /** The sender's name, shown as the tooltip. */
  label?: string
  /** Address of the assistant's own picture; absent, the Sonik feather is drawn. */
  icon?: string
  /** The size of the mark. */
  size?: MarkSize
}

/** The props. */
const props = withDefaults(defineProps<Props>(), {
  label: undefined,
  icon: undefined,
  size: 'sm',
})

/** Box utilities per size. */
const SIZE_CLASSES: Record<MarkSize, string> = {
  sm: 'size-7 rounded-lg',
  lg: 'size-14 rounded-[var(--rd-r-lg)]',
}

/** Edges of the picture and of the Sonik feather per size, in pixels. */
const ICON_PX: Record<MarkSize, { picture: number, glyph: number }> = {
  sm: { picture: 28, glyph: 20 },
  lg: { picture: 56, glyph: 36 },
}

/** True once the browser failed to load the picture, so the Sonik feather takes its place. */
const failed = ref(false)

watch(() => props.icon, () => {
  failed.value = false
})

/** The address of the picture to draw; undefined when the Sonik feather stands in. */
const picture = computed(() => (failed.value ? undefined : props.icon))
</script>
