/**
 * Drag-to-dismiss for the kit's bottom sheets (UiPopover and UiDialog on a phone).
 *
 * The sheet follows the finger downwards; released past {@link SHEET_CLOSE_RATIO} of its height, or
 * flicked down faster than {@link SHEET_FLICK_VELOCITY}, it closes, otherwise it springs back. A touch
 * or pen drag may start anywhere on the sheet except a form control, but never while the content under
 * the finger is scrolled down (that gesture scrolls the content back up); a mouse drags only by the
 * grab handle (`data-sheet-handle`). Pointer events, so touch, pen and mouse share one path; the
 * spring-back animation is skipped when the reader prefers reduced motion.
 *
 * @module composables/useSheetDrag
 */

import { ref, watch } from 'vue'
import type { Ref } from 'vue'

/** Share of the sheet's height it must be dragged down to close on release. */
export const SHEET_CLOSE_RATIO = 0.3

/** Downward speed, in pixels per millisecond, that closes the sheet whatever the distance. */
export const SHEET_FLICK_VELOCITY = 0.5

/** Distance, in pixels, the pointer must travel before the press becomes a drag (so a tap stays a tap). */
export const SHEET_DRAG_SLOP = 6

/** Time window, in milliseconds, the release speed is measured over. */
export const SHEET_VELOCITY_WINDOW = 100

/** Marks the grab handle, the only place a mouse can drag from. */
export const SHEET_HANDLE_SELECTOR = '[data-sheet-handle]'

/** Elements a drag never starts from: they need the pointer for themselves. */
export const SHEET_IGNORED_SELECTOR = 'input, textarea, select, [role="slider"]'

/** Spring-back of a sheet released without closing. */
const SNAP_BACK = 'transform 200ms cubic-bezier(0.2, 0.8, 0.2, 1)'

/** One pointer position over time, for the release speed. */
interface Sample {
  /** Vertical position, in pixels. */
  y: number
  /** Time stamp, in milliseconds. */
  t: number
}

/** The press being followed. */
interface Gesture {
  /** Pointer being followed. */
  pointerId: number
  /** Where the press started. */
  startY: number
  /** Whether the pointer has moved far enough to be a drag. */
  active: boolean
  /** Recent positions, for the release speed. */
  samples: Sample[]
}

/** What the sheet needs to be dragged. */
export interface SheetDragOptions {
  /** The sheet panel, moved by the drag. */
  panel: Ref<HTMLElement | null>
  /** Whether the panel is currently a bottom sheet (dragging is off otherwise). */
  enabled: Readonly<Ref<boolean>>
  /** Closes the sheet. */
  close: () => void
}

/** Pointer handlers to bind on the sheet panel, and whether a drag is under way. */
export interface SheetDrag {
  /** True while the sheet follows the pointer. */
  dragging: Ref<boolean>
  /** Starts following a press. */
  onPointerdown: (event: PointerEvent) => void
  /** Moves the sheet with the pointer. */
  onPointermove: (event: PointerEvent) => void
  /** Closes or springs back on release. */
  onPointerup: (event: PointerEvent) => void
  /** Springs back when the browser takes the pointer away. */
  onPointercancel: (event: PointerEvent) => void
}

/**
 * Downward speed of the pointer over the last {@link SHEET_VELOCITY_WINDOW} milliseconds.
 *
 * @param samples Recent positions, oldest first.
 * @returns Pixels per millisecond, positive downwards; 0 with too few samples.
 */
export const flickVelocity = (samples: readonly Sample[]): number => {
  const last = samples[samples.length - 1]
  const first = samples[0]
  if (!last || !first || last.t === first.t) {
    return 0
  }
  return (last.y - first.y) / (last.t - first.t)
}

/**
 * Whether the sheet closes on release.
 *
 * @param offset How far down the sheet was dragged, in pixels.
 * @param velocity Release speed, pixels per millisecond, positive downwards.
 * @param height Height of the sheet, in pixels.
 * @returns True when the sheet should close.
 */
export const releaseCloses = (offset: number, velocity: number, height: number): boolean =>
  offset > 0 && (offset >= height * SHEET_CLOSE_RATIO || velocity >= SHEET_FLICK_VELOCITY)

/**
 * Whether the reader asked the system for reduced motion.
 *
 * @returns True when animations should be skipped.
 */
const prefersReducedMotion = (): boolean =>
  typeof window !== 'undefined' && Boolean(window.matchMedia?.('(prefers-reduced-motion: reduce)').matches)

/**
 * Whether anything between the press target and the panel is scrolled down, so the gesture belongs to it.
 *
 * @param target Element under the pointer.
 * @param panel The sheet panel.
 * @returns True when a scrolled container holds the target.
 */
const insideScrolledContent = (target: Element, panel: HTMLElement): boolean => {
  for (let node: Element | null = target; node && panel.contains(node); node = node.parentElement) {
    if (node.scrollTop > 0) {
      return true
    }
  }
  return false
}

/**
 * Swallows the click the browser fires right after a drag ends, so releasing over a menu item does not
 * choose it. The guard lifts itself on the next frame if no click comes.
 */
const swallowNextClick = (): void => {
  /**
   * Stops the click from reaching the page.
   *
   * @param event The click that ended the drag.
   */
  const stop = (event: MouseEvent): void => {
    event.stopPropagation()
    event.preventDefault()
  }
  window.addEventListener('click', stop, { capture: true, once: true })
  window.setTimeout(() => window.removeEventListener('click', stop, { capture: true }), 0)
}

/**
 * Makes a bottom sheet draggable downwards to dismiss it.
 *
 * @param options The panel, whether it is a sheet, and how to close it.
 * @returns Handlers to bind on the panel and the dragging flag.
 */
export const useSheetDrag = (options: SheetDragOptions): SheetDrag => {
  const dragging = ref(false)
  let gesture: Gesture | null = null

  /**
   * Moves the panel to an offset, animated back to rest when `animate` is set.
   *
   * @param px Downward offset in pixels; 0 is the resting place.
   * @param animate Whether to animate the move.
   */
  const moveTo = (px: number, animate = false): void => {
    const panel = options.panel.value
    if (!panel) {
      return
    }
    panel.style.transition = animate && !prefersReducedMotion() ? SNAP_BACK : 'none'
    panel.style.transform = px === 0 ? '' : `translateY(${px}px)`
  }

  /** Drops the gesture and puts the panel back at rest. */
  const reset = (): void => {
    gesture = null
    dragging.value = false
    moveTo(0)
  }

  // A panel that stops being a sheet (the screen widened) must not keep a half-made drag.
  watch(options.enabled, reset)

  const onPointerdown = (event: PointerEvent): void => {
    const panel = options.panel.value
    const target = event.target instanceof Element ? event.target : null
    if (!options.enabled.value || !panel || !target || event.button !== 0 || target.closest(SHEET_IGNORED_SELECTOR)) {
      return
    }
    const onHandle = target.closest(SHEET_HANDLE_SELECTOR) !== null
    if (event.pointerType === 'mouse' ? !onHandle : !onHandle && insideScrolledContent(target, panel)) {
      return
    }
    gesture = { pointerId: event.pointerId, startY: event.clientY, active: false, samples: [{ y: event.clientY, t: event.timeStamp }] }
  }

  const onPointermove = (event: PointerEvent): void => {
    if (!gesture || gesture.pointerId !== event.pointerId) {
      return
    }
    const offset = event.clientY - gesture.startY
    if (!gesture.active) {
      // Upwards is the content's scroll, not the sheet's: let it go.
      if (offset < -SHEET_DRAG_SLOP) {
        gesture = null
        return
      }
      if (offset < SHEET_DRAG_SLOP) {
        return
      }
      gesture.active = true
      dragging.value = true
      options.panel.value?.setPointerCapture?.(event.pointerId)
    }
    gesture.samples.push({ y: event.clientY, t: event.timeStamp })
    while (gesture.samples.length > 2 && event.timeStamp - (gesture.samples[0] as Sample).t > SHEET_VELOCITY_WINDOW) {
      gesture.samples.shift()
    }
    moveTo(Math.max(0, offset))
  }

  const onPointerup = (event: PointerEvent): void => {
    if (!gesture || gesture.pointerId !== event.pointerId) {
      return
    }
    const { active, startY, samples } = gesture
    gesture = null
    dragging.value = false
    if (!active) {
      return
    }
    swallowNextClick()
    const height = options.panel.value?.offsetHeight ?? 0
    if (releaseCloses(event.clientY - startY, flickVelocity(samples), height)) {
      options.close()
      return
    }
    moveTo(0, true)
  }

  const onPointercancel = (event: PointerEvent): void => {
    if (gesture?.pointerId === event.pointerId) {
      gesture = null
      dragging.value = false
      moveTo(0, true)
    }
  }

  return { dragging, onPointerdown, onPointermove, onPointerup, onPointercancel }
}
