/**
 * Timings and sizes the screens and stores share, so no page or store writes the number itself.
 *
 * @module constants/uiDefaults
 */

/** How long a success banner stays visible after a form was sent, in milliseconds. */
export const SUCCESS_BANNER_MS = 5000

/** How long an item stays flagged as just added to the cart, in milliseconds. */
export const RECENTLY_ADDED_MS = 2000

/** Time each testimonial stays on screen before the carousel advances, in milliseconds. */
export const TESTIMONIAL_AUTOPLAY_MS = 5000

/** Rows per page in a paged list until the customer picks another size. */
export const DEFAULT_PAGE_SIZE = 10

/** The media query of the `lg` breakpoint (tailwind.config `screens.lg`), from which the client area's sidebar is a column, not a drawer. */
export const DESKTOP_MEDIA_QUERY = '(min-width: 1024px)'
