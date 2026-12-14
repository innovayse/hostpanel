<template>
  <component :is="tag" :class="classes">
    <slot />
  </component>
</template>

<script setup lang="ts">
/**
 * UiHeading: a heading whose semantic level and visual size are chosen separately.
 *
 * `level` picks h1 to h6 (what assistive technology and search engines read); `size` picks how
 * it looks, defaulting to the size that normally goes with that level. A card title can be an
 * h2 for the outline yet look like a subsection title.
 */
import { computed } from 'vue'
import { UiHeadingLevel, UiHeadingSize } from '~/utils/ui/enums'

/** Props of UiHeading. */
interface Props {
  /** Semantic level, 1 to 6. */
  level?: UiHeadingLevel
  /** Visual size; defaults from the level. */
  size?: `${UiHeadingSize}`
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  level: UiHeadingLevel.H2,
  size: undefined,
})

/** Size that goes with each level when none is given. */
const DEFAULT_SIZES: Record<UiHeadingLevel, UiHeadingSize> = {
  [UiHeadingLevel.H1]: UiHeadingSize.Title,
  [UiHeadingLevel.H2]: UiHeadingSize.Section,
  [UiHeadingLevel.H3]: UiHeadingSize.Subsection,
  [UiHeadingLevel.H4]: UiHeadingSize.Subsection,
  [UiHeadingLevel.H5]: UiHeadingSize.Label,
  [UiHeadingLevel.H6]: UiHeadingSize.Label,
}

/** Type utilities per visual size; a heading breaks inside a long word instead of overflowing its column. */
const SIZE_CLASSES: Record<UiHeadingSize, string> = {
  [UiHeadingSize.Display]: 'break-words text-3xl sm:text-4xl md:text-6xl font-bold tracking-tight text-rd-text',
  [UiHeadingSize.Title]: 'break-words text-xl sm:text-3xl md:text-4xl font-bold text-rd-text',
  [UiHeadingSize.Section]: 'break-words text-lg sm:text-2xl md:text-3xl font-bold text-rd-text',
  [UiHeadingSize.Subsection]: 'break-words text-lg font-semibold text-rd-text',
  [UiHeadingSize.Label]: 'text-xs font-semibold uppercase tracking-normal sm:tracking-wider text-rd-faint',
  [UiHeadingSize.Bare]: '',
}

/** The element to render, h1 to h6. */
const tag = computed(() => 'h' + String(Number(props.level)))

/** Class list of the heading. */
const classes = computed(() => {
  const size = (props.size as UiHeadingSize | undefined) ?? DEFAULT_SIZES[Number(props.level) as UiHeadingLevel]
  // The bare size paints nothing: the screen supplies every class itself.
  if (size === UiHeadingSize.Bare) {
    return SIZE_CLASSES[size]
  }
  // A heading is often a flex item beside an icon: `min-w-0` lets it shrink below its longest word,
  // and `break-words` with hyphenation breaks a word longer than a phone's width instead of pushing
  // the page sideways (Armenian and Russian legal titles carry such words).
  return ['min-w-0 break-words hyphens-auto', SIZE_CLASSES[size]]
})
</script>
