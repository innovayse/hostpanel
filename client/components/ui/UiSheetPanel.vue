<template>
  <!-- On a phone the panel moves to <body> as a bottom sheet; from `sm` up it stays where the control put it. -->
  <Teleport to="body" :disabled="!isSheet">
    <div
      v-if="open && isSheet"
      class="fixed inset-0 z-50 bg-overlay-backdrop"
      aria-hidden="true"
      data-testid="ui-sheet-backdrop"
      @click="emit('close')"
    />
    <Transition v-bind="isSheet ? SHEET_TRANSITION : transition">
      <div
        v-if="lazy ? open : true"
        v-show="open"
        data-ui-sheet
        v-bind="$attrs"
        :class="isSheet ? BOTTOM_SHEET_CLASSES : anchoredClass"
      >
        <span v-if="isSheet" :class="SHEET_HANDLE_CLASSES" aria-hidden="true" />
        <slot />
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
/**
 * UiSheetPanel: the floating panel of a kit control (select list, picker), drawn next to the control
 * from `sm` up and as a bottom sheet on a phone.
 *
 * From `sm` up the panel renders in place with the classes the control gives (`anchoredClass`,
 * usually `absolute … mt-2 w-full`) and the control's own transition. Below `sm` it moves to `<body>`
 * as a full-width sheet on the bottom edge with a grab handle, over a veil whose tap emits `close`,
 * and the page scroll is locked while it is open. The panel carries `data-ui-sheet`, so the control's
 * click-outside check can ignore clicks inside it (`ignore: ['[data-ui-sheet]']`).
 */
import { onBeforeUnmount, watch } from 'vue'
import { lockBodyScroll, unlockBodyScroll } from '~/utils/ui/overlay'
import { BOTTOM_SHEET_CLASSES, SHEET_HANDLE_CLASSES, SHEET_TRANSITION, usePhoneSheet } from '~/composables/usePhoneSheet'

defineOptions({ inheritAttrs: false })

/** Transition classes of the anchored panel. */
interface PanelTransition {
  /** Classes while entering. */
  enterActiveClass?: string
  /** Classes at the start of entering. */
  enterFromClass?: string
  /** Classes while leaving. */
  leaveActiveClass?: string
  /** Classes at the end of leaving. */
  leaveToClass?: string
}

/** Props of UiSheetPanel. */
interface Props {
  /** Whether the panel is open. */
  open: boolean
  /** Classes of the panel from `sm` up: position, size and surface. */
  anchoredClass: string
  /** Transition of the panel from `sm` up. */
  transition?: PanelTransition
  /** Whether the closed panel leaves the DOM (true) or stays hidden in it (false). */
  lazy?: boolean
}

/** Props with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  transition: () => ({}),
  lazy: true,
})

/** Events this component raises. */
const emit = defineEmits<{
  /** The veil behind the bottom sheet was tapped. */
  close: []
}>()

/** Whether the screen is phone-sized, so the panel is a bottom sheet. */
const isSheet = usePhoneSheet()

/** Whether this panel currently holds the page scroll lock. */
let holdsScrollLock = false

/**
 * Locks the page scroll while an open bottom sheet covers it, and releases it otherwise.
 *
 * @param locked Whether the lock should be held.
 */
const setScrollLock = (locked: boolean): void => {
  if (locked && !holdsScrollLock) {
    lockBodyScroll()
  } else if (!locked && holdsScrollLock) {
    unlockBodyScroll()
  }
  holdsScrollLock = locked
}

watch(() => props.open && isSheet.value, setScrollLock, { immediate: true })

onBeforeUnmount(() => setScrollLock(false))
</script>
