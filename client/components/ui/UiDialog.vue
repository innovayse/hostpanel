<template>
  <Teleport to="body">
    <Transition
      enter-active-class="transition-opacity duration-200 ease-out"
      leave-active-class="transition-opacity duration-150 ease-in"
      enter-from-class="opacity-0"
      leave-to-class="opacity-0"
    >
      <div
        v-if="modelValue"
        class="fixed inset-0 z-50 flex justify-center"
        :class="wrapperClasses"
        data-testid="ui-dialog"
      >
        <!-- Backdrop -->
        <div
          class="absolute inset-0 bg-overlay-backdrop backdrop-blur-sm"
          data-testid="ui-dialog-backdrop"
          @click="onBackdropClick"
        />

        <!-- Panel -->
        <div
          ref="panelRef"
          role="dialog"
          aria-modal="true"
          :aria-label="$slots.header ? undefined : title"
          :aria-labelledby="$slots.header ? headerId : undefined"
          tabindex="-1"
          :class="panelClasses"
          @pointerdown="drag.onPointerdown"
          @pointermove="drag.onPointermove"
          @pointerup="drag.onPointerup"
          @pointercancel="drag.onPointercancel"
        >
          <div v-if="isBottomSheet" data-sheet-handle :class="[SHEET_HANDLE_AREA_CLASSES, 'sm:hidden']" aria-hidden="true">
            <span :class="SHEET_HANDLE_CLASSES" />
          </div>
          <div v-if="title || $slots.header" :id="headerId" class="flex shrink-0 items-center justify-between gap-3 p-4 sm:p-6 border-b border-rd-line">
            <slot name="header">
              <h3 class="min-w-0 break-words text-xl font-semibold text-rd-text">
                {{ title }}
              </h3>
            </slot>

            <UiIconButton
              v-if="closable"
              :icon="X"
              :label="$t('ui.close')"
              testid="ui-dialog-close"
              @click="close"
            />
          </div>

          <div class="min-h-0 flex-1 overflow-y-auto p-4 sm:p-6" data-testid="ui-dialog-body">
            <slot />
          </div>

          <div v-if="$slots.footer" class="flex shrink-0 flex-col-reverse gap-3 p-4 sm:flex-row sm:flex-wrap sm:items-center sm:justify-end sm:p-6 border-t border-rd-line bg-rd-surface-2 [&>*]:w-full sm:[&>*]:w-auto">
            <slot name="footer" />
          </div>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
/**
 * UiDialog: a centred modal with a backdrop, an optional header, a body and a footer.
 *
 * Teleports to `<body>` so it stacks above everything, locks page scrolling while open (shared
 * counter, see `utils/ui/overlay.ts`), closes on Escape, and closes on a backdrop click when
 * `closeOnBackdrop` is set. Closing emits `update:modelValue(false)` and `close`.
 *
 * From `sm` the panel is the centred card of the chosen size. Below `sm` `phoneLayout` decides:
 * `fullscreen` (default) fills the screen with the body scrolling inside it and the header and footer
 * pinned, so the actions are always in reach; `card` keeps the centred card, for a short confirmation
 * that would be lost in a full screen; `bottom` is a sheet on the bottom edge, as tall as its content
 * with a grab handle, for pickers and short choices.
 */
import { computed, ref, useId } from 'vue'
import { X } from 'lucide-vue-next'
import { UiDialogPhoneLayout, UiPanelSize } from '~/utils/ui/enums'
import { SHEET_HANDLE_AREA_CLASSES, SHEET_HANDLE_CLASSES, usePhoneSheet } from '~/composables/usePhoneSheet'
import { useSheetDrag } from '~/composables/useSheetDrag'
import { useOverlay } from '~/utils/ui/overlay'

/** Props of UiDialog. */
interface Props {
  /** Whether the dialog is open (v-model). */
  modelValue: boolean
  /** Header title; without a title or a `header` slot there is no header bar. */
  title?: string
  /** Panel width. */
  size?: `${UiPanelSize}`
  /** Shows the close button in the header. */
  closable?: boolean
  /** Closes when the backdrop is clicked. */
  closeOnBackdrop?: boolean
  /** Layout of the panel below `sm`: full screen, centred card or bottom sheet. */
  phoneLayout?: `${UiDialogPhoneLayout}`
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  title: undefined,
  size: UiPanelSize.Md,
  closable: true,
  closeOnBackdrop: true,
  phoneLayout: UiDialogPhoneLayout.Fullscreen,
})

/** Id of the header, referenced by `aria-labelledby` when a custom header is slotted. */
const headerId = useId()

/** The panel element; the overlay helper traps focus inside it. */
const panelRef = ref<HTMLElement | null>(null)

/** Emits the component raises. */
const emit = defineEmits<{
  /** The dialog asked to open or close. */
  'update:modelValue': [value: boolean]
  /** The dialog was closed by the reader. */
  close: []
}>()

/** Panel width utility per size; a sheet is full width below `sm`, so the cap starts there. */
const SIZE_CLASSES: Record<UiPanelSize, string> = {
  [UiPanelSize.Sm]: 'sm:max-w-sm',
  [UiPanelSize.Md]: 'sm:max-w-md',
  [UiPanelSize.Lg]: 'sm:max-w-lg',
  [UiPanelSize.Xl]: 'sm:max-w-2xl',
  [UiPanelSize.Full]: 'sm:max-w-6xl',
}

/** Panel shape per phone layout: below `sm` as named, from `sm` the centred card. */
const PHONE_LAYOUT_CLASSES: Record<UiDialogPhoneLayout, string> = {
  [UiDialogPhoneLayout.Fullscreen]: 'h-dvh rounded-none border-0 sm:h-auto sm:max-h-[90dvh] sm:rounded-[var(--rd-r-lg)] sm:border',
  [UiDialogPhoneLayout.Card]: 'max-h-[90dvh] rounded-[var(--rd-r-lg)] border',
  [UiDialogPhoneLayout.Bottom]: 'max-h-[85dvh] rounded-t-[var(--rd-r-lg)] border border-b-0 pt-2 pb-[env(safe-area-inset-bottom)] animate-reveal-up motion-reduce:animate-none sm:max-h-[90dvh] sm:rounded-[var(--rd-r-lg)] sm:border sm:pt-0 sm:pb-0 sm:animate-none',
}

/** Position of the panel in the viewport per phone layout: the bottom sheet sits on the bottom edge with no gutter. */
const WRAPPER_CLASSES: Record<UiDialogPhoneLayout, string> = {
  [UiDialogPhoneLayout.Fullscreen]: 'items-center sm:p-4',
  [UiDialogPhoneLayout.Card]: 'items-center p-4',
  [UiDialogPhoneLayout.Bottom]: 'items-end sm:items-center sm:p-4',
}

/** Whether the phone layout is the bottom sheet, which draws a grab handle on a phone. */
const isBottomSheet = computed(() => props.phoneLayout === UiDialogPhoneLayout.Bottom)

/** Class list of the wrapper that positions the panel. */
const wrapperClasses = computed(() => WRAPPER_CLASSES[props.phoneLayout as UiDialogPhoneLayout])

/** Class list of the panel. */
const panelClasses = computed(() => [
  'relative w-full bg-rd-surface border-rd-line shadow-[var(--rd-shadow-3)] flex flex-col overflow-hidden',
  SIZE_CLASSES[props.size as UiPanelSize],
  PHONE_LAYOUT_CLASSES[props.phoneLayout as UiDialogPhoneLayout],
].join(' '))

/** Closes the dialog and tells the parent. */
const close = (): void => {
  emit('update:modelValue', false)
  emit('close')
}

/** Closes on a backdrop click when allowed. */
const onBackdropClick = (): void => {
  if (props.closeOnBackdrop) {
    close()
  }
}

useOverlay(() => props.modelValue, close, () => panelRef.value)

/** Whether the screen is phone-sized, where the bottom layout is a sheet. */
const isPhone = usePhoneSheet()

/** Whether the panel is currently drawn as a bottom sheet, the only shape that can be dragged away. */
const dragEnabled = computed(() => isBottomSheet.value && isPhone.value)

/** Drag-down-to-dismiss of the bottom sheet. */
const drag = useSheetDrag({ panel: panelRef, enabled: dragEnabled, close })
</script>
