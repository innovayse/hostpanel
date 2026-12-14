/**
 * Phone layout switch shared by the kit's floating panels (menus, pickers, dialogs).
 *
 * Below the `sm` breakpoint a floating panel opens as a sheet from the bottom of the screen instead
 * of an anchored popover; one query keeps every panel on the same breakpoint as Tailwind's `sm`.
 *
 * @module composables/usePhoneSheet
 */

import { useMediaQuery } from '@vueuse/core'
import type { Ref } from 'vue'

/** Width below which a panel is a bottom sheet: Tailwind's `sm` (640px). */
export const PHONE_SHEET_QUERY = '(max-width: 639.98px)'

/** Classes of a bottom sheet panel: full width on the bottom edge, rounded top, scrolling inside, clear of the home bar. */
export const BOTTOM_SHEET_CLASSES = 'fixed inset-x-0 bottom-0 z-50 flex w-full max-w-none max-h-[85dvh] flex-col overflow-y-auto rounded-t-[var(--rd-r-lg)] border border-b-0 border-rd-line bg-rd-surface px-2.5 pt-2 pb-[max(1rem,env(safe-area-inset-bottom))] shadow-[var(--rd-shadow-3)]'

/**
 * Classes of the grab area at the top of a bottom sheet: a full-width strip the finger or mouse drags
 * by (it takes the pointer for itself, so the browser never scrolls instead), centring the handle bar.
 */
export const SHEET_HANDLE_AREA_CLASSES = 'flex w-full shrink-0 cursor-grab touch-none justify-center pb-3 pt-1 active:cursor-grabbing'

/** Classes of the handle bar drawn inside the grab area. */
export const SHEET_HANDLE_CLASSES = 'h-1 w-10 rounded-full bg-rd-line-strong'

/** Transition classes that slide a bottom sheet up from below the screen (none with reduced motion). */
export const SHEET_TRANSITION = {
  enterActiveClass: 'transition-transform duration-200 ease-[var(--rd-ease)] motion-reduce:transition-none',
  leaveActiveClass: 'transition-transform duration-150 ease-in motion-reduce:transition-none',
  enterFromClass: 'translate-y-full',
  leaveToClass: 'translate-y-full',
} as const

/**
 * Whether the screen is phone-sized, so floating panels open as bottom sheets.
 *
 * @returns A reactive flag, false during server rendering.
 */
export const usePhoneSheet = (): Readonly<Ref<boolean>> => useMediaQuery(PHONE_SHEET_QUERY, { ssrWidth: 1024 })
