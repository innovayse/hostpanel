<template>
  <div ref="rootEl" class="relative">
    <slot name="trigger" :open="modelValue" :toggle="toggle" :close="close" />

    <!-- The panel lives on <body>, so no scrolling or clipping container (a table, a card) can cut it off. -->
    <Teleport to="body">
      <!-- On a phone a veil covers the page under the bottom sheet; a tap on it closes the sheet. -->
      <div
        v-if="modelValue && isSheet"
        class="fixed inset-0 z-50 bg-overlay-backdrop"
        aria-hidden="true"
        data-testid="ui-popover-backdrop"
        @click="close"
      />
      <Transition v-bind="isSheet ? SHEET_TRANSITION : {}">
        <div
          v-if="modelValue || keepMounted"
          v-show="modelValue"
          ref="panelEl"
          role="menu"
          data-testid="ui-popover-panel"
          :class="panelClasses"
          :style="isSheet ? undefined : panelStyle"
          @click.capture="onPanelClick"
          @keydown="onPanelKeydown"
          @pointerdown="drag.onPointerdown"
          @pointermove="drag.onPointermove"
          @pointerup="drag.onPointerup"
          @pointercancel="drag.onPointercancel"
        >
          <div v-if="isSheet" data-sheet-handle :class="SHEET_HANDLE_AREA_CLASSES" aria-hidden="true">
            <span :class="SHEET_HANDLE_CLASSES" />
          </div>
          <slot :close="close" />
        </div>
      </Transition>
    </Teleport>
  </div>
</template>

<script setup lang="ts">
/**
 * UiPopover: a floating panel opened from a trigger, for menus and tile launchers.
 *
 * The trigger lives in the `trigger` slot and receives `open`, `toggle` and `close`; the default
 * slot is the panel body and receives `close`. The panel closes on Escape and on a click anywhere
 * outside the trigger and the panel.
 *
 * Since the panel sits at the end of the page and not after its trigger, a panel with menu rows takes the focus when it
 * opens, on the checked row or the first one. The arrow keys, Home and End move between the rows, Tab closes the panel and
 * goes on from the trigger, and closing returns the focus to the trigger when it was inside the panel.
 *
 * The panel is teleported to `<body>` and placed with fixed coordinates taken from the trigger, so a
 * container that scrolls or clips (a table row, a card with `overflow-hidden`) never cuts it off. It
 * opens under the trigger, or above it when there is no room below and more room above, and lines up
 * with the trigger's right edge by default (`align="end"`) or its left edge (`align="start"`); when the
 * preferred edge would push it past the viewport and the other would not, it opens from the other edge.
 * Its width is capped to the viewport and it follows the trigger while the page scrolls or resizes.
 * The screen only chooses how wide the panel is, through `panelClass`.
 *
 * Below `sm` the panel is a bottom sheet instead: full width on the bottom edge with a grab handle,
 * sliding up over a veil that closes it on tap, with the page scroll locked; `panelClass` does not
 * apply there.
 */
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { CSSProperties } from 'vue'
import { UiMenuAlign } from '~/utils/ui/enums'
import { MENU_VIEWPORT_CAP, MENU_VIEWPORT_GUTTER, resolveMenuAlign } from '~/utils/ui/menuAlign'
import { lockBodyScroll, unlockBodyScroll } from '~/utils/ui/overlay'
import { BOTTOM_SHEET_CLASSES, SHEET_HANDLE_AREA_CLASSES, SHEET_HANDLE_CLASSES, SHEET_TRANSITION, usePhoneSheet } from '~/composables/usePhoneSheet'
import { useSheetDrag } from '~/composables/useSheetDrag'

/** Gap, in pixels, between the trigger and the panel. */
const PANEL_GAP = 8

/** Props of UiPopover. */
interface Props {
  /** Whether the panel is open (v-model). */
  modelValue?: boolean
  /** Edge of the trigger the panel lines up with. */
  align?: `${UiMenuAlign}`
  /** Width utilities of the panel (`w-72`); placement belongs to the component. */
  panelClass?: string
  /** Keeps the closed panel in the DOM, hidden, for content that must go on working while the panel is closed. */
  keepMounted?: boolean
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  modelValue: false,
  align: UiMenuAlign.End,
  panelClass: '',
  keepMounted: false,
})

/** Events this component raises. */
const emit = defineEmits<{
  /** Fires when the panel opens or closes. */
  'update:modelValue': [value: boolean]
}>()

/** Root element (the trigger), used to place the panel and to tell an inside click from an outside one. */
const rootEl = ref<HTMLElement | null>(null)

/** Panel element, measured once open to keep it inside the viewport. */
const panelEl = ref<HTMLElement | null>(null)

/** Fixed coordinates of the panel; hidden until the first measurement so it never flashes at the corner. */
const panelStyle = ref<CSSProperties>({ visibility: 'hidden' })

/** Whether the panel opens as a bottom sheet (phone width) instead of next to the trigger. */
const isSheet = usePhoneSheet()

/** Drag-down-to-dismiss of the bottom sheet. */
const drag = useSheetDrag({ panel: panelEl, enabled: isSheet, close: () => close() })

/**
 * Class list of the panel. On a phone: the bottom sheet, whatever width the screen asked for. Otherwise:
 * fixed on top of the page, the surface, the width cap, then the screen's width.
 */
const panelClasses = computed(() => isSheet.value ? BOTTOM_SHEET_CLASSES : [
  'fixed z-50 flex flex-col rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface p-2.5 shadow-[var(--rd-shadow-3)]',
  MENU_VIEWPORT_CAP,
  props.panelClass,
].filter(Boolean).join(' '))

/** Places the open panel next to the trigger: below or above, from the edge that keeps it on screen. */
const placePanel = (): void => {
  if (!rootEl.value || !panelEl.value) {
    return
  }
  const trigger = rootEl.value.getBoundingClientRect()
  const viewportWidth = document.documentElement.clientWidth
  const viewportHeight = window.innerHeight
  const width = panelEl.value.offsetWidth
  const height = panelEl.value.offsetHeight

  const align = resolveMenuAlign(props.align, trigger.left, trigger.right, width, viewportWidth)
  const spaceBelow = viewportHeight - trigger.bottom - PANEL_GAP
  const spaceAbove = trigger.top - PANEL_GAP
  const above = height > spaceBelow && spaceAbove > spaceBelow

  const style: CSSProperties = above
    ? { bottom: `${viewportHeight - trigger.top + PANEL_GAP}px` }
    : { top: `${trigger.bottom + PANEL_GAP}px` }
  if (align === UiMenuAlign.End) {
    style.right = `${Math.max(MENU_VIEWPORT_GUTTER, viewportWidth - trigger.right)}px`
  } else {
    style.left = `${Math.max(MENU_VIEWPORT_GUTTER, trigger.left)}px`
  }
  panelStyle.value = style
}

/** The rows of a menu the keyboard can reach. */
const MENU_ROW_SELECTOR = '[role^="menuitem"]:not(:disabled)'

/**
 * The rows of the open panel; empty for a panel that holds something other than a menu.
 *
 * @returns The rows, in menu order.
 */
const menuRows = (): HTMLElement[] => [...panelEl.value?.querySelectorAll<HTMLElement>(MENU_ROW_SELECTOR) ?? []]

/** Measures and places the panel once it is in the DOM, then moves the focus to its checked or first row. */
const openPanel = async (): Promise<void> => {
  panelStyle.value = { visibility: 'hidden' }
  await nextTick()
  placePanel()
  // A hidden element takes no focus: the placed panel is visible from the next render on.
  await nextTick()
  if (props.modelValue) {
    const rows = menuRows()
    const row = rows.find(candidate => candidate.getAttribute('aria-checked') === 'true') ?? rows[0]
    row?.focus({ preventScroll: true })
  }
}

/** Focuses the trigger. */
const focusTrigger = (): void => {
  rootEl.value?.querySelector<HTMLElement>('button, a[href]')?.focus({ preventScroll: true })
}

/** Gives the focus back to the trigger when it is inside the panel, which is about to go. */
const returnFocus = (): void => {
  if (panelEl.value?.contains(document.activeElement)) {
    focusTrigger()
  }
}

/**
 * Gives the focus back before a chosen row acts: a dialog the row opens may render before the panel closes, and it returns
 * the focus to whatever held it then.
 *
 * @param event The click on its way to what was pressed inside the panel.
 */
const onPanelClick = (event: MouseEvent): void => {
  if (event.target instanceof Element && event.target.closest(MENU_ROW_SELECTOR)) {
    focusTrigger()
  }
}

/** Where each key of a menu leads from the row at `at` among `count` rows; it goes round at both ends. */
const ROW_MOVES: Readonly<Record<string, (at: number, count: number) => number>> = {
  ArrowDown: (at, count) => (at + 1) % count,
  ArrowUp: (at, count) => (at <= 0 ? count : at) - 1,
  Home: () => 0,
  End: (_at, count) => count - 1,
}

/**
 * Moves between the rows of a menu, and leaves it on Tab: the browser then goes on from the trigger.
 *
 * @param event The key press inside the panel.
 */
const onPanelKeydown = (event: KeyboardEvent): void => {
  const rows = menuRows()
  if (!rows.length) {
    return
  }
  if (event.key === 'Tab') {
    returnFocus()
    close()
    return
  }
  const move = ROW_MOVES[event.key]
  if (move) {
    event.preventDefault()
    rows[move(rows.findIndex(row => row === document.activeElement), rows.length)]?.focus()
  }
}

/** Keeps the open panel on its trigger while the page scrolls or resizes; a bottom sheet stays where it is. */
const onViewportChange = (): void => {
  if (props.modelValue && !isSheet.value) {
    placePanel()
  }
}

/** Whether this popover currently holds the page scroll lock (an open bottom sheet). */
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

watch(() => props.modelValue && isSheet.value, setScrollLock, { immediate: true })

watch(
  () => [props.modelValue, props.align] as const,
  ([open]) => {
    if (open) {
      void openPanel()
    } else {
      returnFocus()
    }
  },
)

/** Opens a closed panel and closes an open one. */
const toggle = (): void => {
  emit('update:modelValue', !props.modelValue)
}

/** Closes the panel. */
const close = (): void => {
  emit('update:modelValue', false)
}

/**
 * Closes the panel when the click landed outside both the trigger and the panel.
 *
 * @param event The document click.
 */
const onClickOutside = (event: MouseEvent): void => {
  const target = event.target as Node // target is always a Node for a document click
  if (props.modelValue && !rootEl.value?.contains(target) && !panelEl.value?.contains(target)) {
    close()
  }
}

/**
 * Closes the panel on Escape.
 *
 * @param event The document key press.
 */
const onEscape = (event: KeyboardEvent): void => {
  if (event.key === 'Escape') {
    close()
  }
}

onMounted(() => {
  document.addEventListener('click', onClickOutside)
  document.addEventListener('keydown', onEscape)
  window.addEventListener('scroll', onViewportChange, true)
  window.addEventListener('resize', onViewportChange)
  if (props.modelValue) {
    void openPanel()
  }
})

onBeforeUnmount(() => {
  document.removeEventListener('click', onClickOutside)
  document.removeEventListener('keydown', onEscape)
  window.removeEventListener('scroll', onViewportChange, true)
  window.removeEventListener('resize', onViewportChange)
  setScrollLock(false)
})
</script>
