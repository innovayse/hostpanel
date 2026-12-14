<template>
  <div ref="rootEl" class="relative">
    <slot name="trigger" :open="modelValue" :toggle="toggle" :close="close" />

    <!-- The panel lives on <body>, so no scrolling or clipping container (a table, a card) can cut it off. -->
    <Teleport to="body">
      <div
        v-if="modelValue"
        ref="panelEl"
        role="menu"
        data-testid="ui-popover-panel"
        :class="panelClasses"
        :style="panelStyle"
      >
        <slot :close="close" />
      </div>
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
 * The panel is teleported to `<body>` and placed with fixed coordinates taken from the trigger, so a
 * container that scrolls or clips (a table row, a card with `overflow-hidden`) never cuts it off. It
 * opens under the trigger, or above it when there is no room below and more room above, and lines up
 * with the trigger's right edge by default (`align="end"`) or its left edge (`align="start"`); when the
 * preferred edge would push it past the viewport and the other would not, it opens from the other edge.
 * Its width is capped to the viewport and it follows the trigger while the page scrolls or resizes.
 * The screen only chooses how wide the panel is, through `panelClass`.
 */
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { CSSProperties } from 'vue'
import { UiMenuAlign } from '~/utils/ui/enums'
import { MENU_VIEWPORT_CAP, MENU_VIEWPORT_GUTTER, resolveMenuAlign } from '~/utils/ui/menuAlign'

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
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  modelValue: false,
  align: UiMenuAlign.End,
  panelClass: '',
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

/** Class list of the panel: fixed on top of the page, the surface, the width cap, then the screen's width. */
const panelClasses = computed(() => [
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

/** Measures and places the panel once it is in the DOM. */
const openPanel = async (): Promise<void> => {
  panelStyle.value = { visibility: 'hidden' }
  await nextTick()
  placePanel()
}

/** Keeps the open panel on its trigger while the page scrolls or resizes. */
const onViewportChange = (): void => {
  if (props.modelValue) {
    placePanel()
  }
}

watch(
  () => [props.modelValue, props.align] as const,
  ([open]) => {
    if (open) {
      void openPanel()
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
})
</script>
