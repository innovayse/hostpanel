/**
 * Class strings the storefront header paints its controls with.
 *
 * Every control in the bar (language, currency, theme, cart, account, menu button) shares one
 * height, radius and border, so they read as one family. The strings are complete class names
 * (Tailwind reads them from this file) and use the redesign (`rd`) tokens, so the storefront bar
 * matches the client portal's top bar in light and dark.
 *
 * @module utils/headerControl
 */

/** Ring drawn by the keyboard on every header control, in the brand colour. */
export const HEADER_FOCUS = 'focus-visible:ring-classic-brand dark:focus-visible:ring-classic-brand focus-visible:ring-offset-classic-surface dark:focus-visible:ring-offset-classic-surface'

/**
 * Frame of a header control: 44px tall on a phone (touch target) and 40px from `sm`, the kit radius, a hairline border, the accent
 * edge and tint on hover. Add `w-11 sm:w-10` for an icon-only control or `gap-2 px-3` for one with text.
 * `ui-header-control` keeps a template's button radius rule (classic) off these controls, so every header control has one shape.
 */
export const HEADER_CONTROL = `ui-header-control h-11 sm:h-10 rounded-[var(--rd-r)] border border-rd-line-strong bg-rd-surface text-rd-text transition-colors hover:border-rd-accent-edge hover:bg-rd-accent-soft hover:text-rd-accent active:bg-rd-accent-soft ${HEADER_FOCUS}`

/** Frame of a navigation entry inside the bar's segmented group: a little lower than the controls, no border. */
export const HEADER_NAV_ITEM = `inline-flex h-9 items-center gap-1.5 rounded-lg px-3.5 text-sm font-medium transition-colors ${HEADER_FOCUS}`

/** A navigation entry that is not the current page. */
export const HEADER_NAV_IDLE = 'text-rd-muted hover:bg-rd-surface-2 hover:text-rd-text'

/** The navigation entry of the current page: a raised surface with the accent text, like the portal's active tab. */
export const HEADER_NAV_ACTIVE = 'bg-rd-surface font-semibold text-rd-accent-ink shadow-[var(--rd-shadow-1)] ring-1 ring-rd-line'

/** The segmented group the desktop navigation entries sit in. */
export const HEADER_NAV_GROUP = 'rounded-xl border border-rd-line bg-rd-surface-2/70 p-1'

/** The floating panel of a header dropdown (navigation groups, the account menu). */
export const HEADER_PANEL = 'absolute top-full z-50 mt-2 w-72 rounded-[14px] border border-rd-line bg-rd-surface p-1.5 shadow-[var(--rd-shadow-3)] rd-pop'

/** Row of a dropdown or drawer link. */
export const HEADER_MENU_ROW = `flex items-start gap-3 rounded-lg px-3 py-2.5 text-rd-text transition-colors hover:bg-rd-surface-2 focus-visible:bg-rd-surface-2 ${HEADER_FOCUS}`

/**
 * Row of a dropdown link that carries an icon tile: a fixed 60px height so every row is the same
 * whether or not it has a description, the tile centred on the left, and the `group` the tile
 * reads to fill in on hover and keyboard focus.
 */
export const HEADER_ICON_ROW = `group flex min-h-[60px] items-center gap-3 rounded-lg px-3 py-2.5 text-rd-text transition-colors hover:bg-rd-surface-2 focus-visible:bg-rd-surface-2 ${HEADER_FOCUS}`
