/**
 * A text that arrives in bursts, written out evenly. An assistant's answer often starts with a few hundred characters at
 * once and then comes piece by piece; shown as it arrives, a short answer jumps onto the page whole. This hands out the
 * part to draw now: a burst is written over the next moment, quickly at first and slower towards its end, and a small
 * piece is drawn at once.
 *
 * Nothing is paced for a reader who asks for reduced motion or while the page is hidden, where no frames are drawn.
 *
 * @module composables/useSmoothText
 */

import type { Ref } from 'vue'

/** The media query of a reader who asked for less motion. */
const REDUCED_MOTION_QUERY = '(prefers-reduced-motion: reduce)'

/** A rest this short, in characters, is drawn at once: it is the size of an ordinary piece of a stream. */
const DRAWN_AT_ONCE_CHARS = 24

/** The share of what is still to be written that one frame writes: a burst is out in about a second. */
const SHARE_PER_FRAME = 1 / 18

/** The fewest characters one frame writes. */
const LEAST_PER_FRAME = 3

/**
 * Whether the text must be drawn as it is.
 *
 * @returns True for a reader who asked for less motion, on a hidden page and where there is no window.
 */
const isStill = (): boolean =>
  typeof window === 'undefined' || document.hidden || Boolean(window.matchMedia?.(REDUCED_MOTION_QUERY).matches)

/**
 * Where to cut a text so that a character written as two units is never cut in half.
 *
 * @param text - The text.
 * @param at - Where the cut should be.
 * @returns The cut, moved behind the character when it fell inside one.
 */
const cutAt = (text: string, at: number): number => {
  const unit = text.charCodeAt(at - 1)
  return unit >= 0xD800 && unit <= 0xDBFF ? at + 1 : at
}

/**
 * Writes a growing text out evenly.
 *
 * @param source - The whole text received so far.
 * @param growing - Whether the text is still being received; a text that changes otherwise is drawn as it is.
 * @returns The part of the text to draw now.
 */
export const useSmoothText = (source: () => string, growing: () => boolean): Readonly<Ref<string>> => {
  /** The part drawn. */
  const shown = ref(source())
  /** The pending animation frame, or 0. */
  let frame = 0

  /**
   * Writes the next part and asks for another frame while something is left.
   *
   * @returns Nothing.
   */
  const write = (): void => {
    frame = 0
    const text = source()
    const left = text.length - shown.value.length
    if (left <= DRAWN_AT_ONCE_CHARS || isStill()) {
      shown.value = text
      return
    }
    shown.value = text.slice(0, cutAt(text, shown.value.length + Math.max(LEAST_PER_FRAME, Math.ceil(left * SHARE_PER_FRAME))))
    frame = requestAnimationFrame(write)
  }

  watch(source, (text) => {
    if (frame !== 0 && !isStill() && text.startsWith(shown.value)) {
      // The frame already asked for takes the new text in.
      return
    }
    cancelAnimationFrame(frame)
    frame = 0
    if (growing() && text.startsWith(shown.value)) {
      write()
    }
    else {
      shown.value = text
    }
  })

  onBeforeUnmount(() => cancelAnimationFrame(frame))

  return shown
}
