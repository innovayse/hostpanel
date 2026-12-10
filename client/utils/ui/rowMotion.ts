/**
 * The staggered entrance of list rows and cards on the redesigned client pages: each row rises a little later than the
 * one above it, so a list arrives as one calm movement. The delays are complete class literals so Tailwind emits them;
 * the motion itself is the `animate-rise` token, which reduced motion already shortens to nothing.
 *
 * @module utils/ui/rowMotion
 */

/** Delay per step, 40 ms apart; a row past the last step starts with the last one. */
const ROW_DELAYS: readonly string[] = [
  '[animation-delay:0ms]', '[animation-delay:40ms]', '[animation-delay:80ms]', '[animation-delay:120ms]',
  '[animation-delay:160ms]', '[animation-delay:200ms]', '[animation-delay:240ms]', '[animation-delay:280ms]',
  '[animation-delay:320ms]', '[animation-delay:360ms]', '[animation-delay:400ms]', '[animation-delay:440ms]',
]

/**
 * The entrance classes of the row at a position in its list.
 *
 * @param index - Zero-based position of the row.
 * @returns The rise animation with the delay of that position.
 */
export const riseClass = (index: number): string =>
  `animate-rise ${ROW_DELAYS[Math.min(ROW_DELAYS.length - 1, Math.max(0, Math.round(index)))]}`
