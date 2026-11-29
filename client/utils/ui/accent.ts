/**
 * Per-item accent colour of the Ui* kit.
 *
 * A product, a slide or a plan carries its own colour as data (a hex from the catalogue), so no
 * Tailwind class can name it. `UiAccent` writes that colour once, as the `--accent` custom
 * property of a wrapper; every class here reads the property through the `accent-item` theme
 * colours (`tailwind.config.ts`, values in `assets/css/ui.css`), so the colour-dependent look is a
 * literal Tailwind class (`text-accent-item-text`) and a screen never carries a hex or an inline
 * style of its own. A tint is made with `color-mix` at fixed opacity steps (8 %, 10 %, 15 %, 20 %,
 * 25 % and 40 %).
 *
 * @module utils/ui/accent
 */

/** The custom property `UiAccent` writes and the classes below read. */
export const ACCENT_VARIABLE = '--accent'

/** The custom property holding the text colour that reads on a solid accent fill. */
export const ACCENT_INK_VARIABLE = '--accent-ink'

/** Ink that reads on a dark accent fill: the light ink token of `assets/css/ui.css`. */
const ACCENT_INK_LIGHT = 'var(--accent-ink-light)'

/** Ink that reads on a pale accent fill: the dark ink token of `assets/css/ui.css`. */
const ACCENT_INK_DARK = 'var(--accent-ink-dark)'

/** Look of a UiAccentButton. */
export enum UiAccentAppearance {
  /** Filled with the accent. */
  Solid = 'solid',
  /** Tinted fill, accent text, thin accent border. */
  Soft = 'soft',
  /** Transparent, accent text, accent border. */
  Outline = 'outline',
}

/** Edge length of a UiAccentTile. */
export enum UiAccentTileSize {
  /** 1.5 rem, a heading marker. */
  Xs = 'xs',
  /** 3 rem, a list row. */
  Sm = 'sm',
  /** 3.5 rem, a card header. */
  Md = 'md',
  /** 4 rem, a detail header. */
  Lg = 'lg',
  /** 5 rem, a hero. */
  Xl = 'xl',
}

/** Whether a value is a colour a stylesheet may take from data: a `#rgb`, `#rrggbb` or `#rrggbbaa` hex. */
const ACCENT_COLOR = /^#(?:[0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})$/i

/**
 * Checks a colour from the catalogue before it is written into a style.
 *
 * A colour is operator data; anything that is not a plain hex (a `url()`, a second declaration)
 * must never reach a stylesheet, so it is refused rather than escaped.
 *
 * @param value The colour string from the data.
 * @returns True when it is a hex colour.
 */
export const isAccentColor = (value: string | null | undefined): value is string =>
  typeof value === 'string' && ACCENT_COLOR.test(value)

/**
 * Classes that read the `--accent` property, through the `accent-item` colours and `accent-*` shadows of
 * `tailwind.config.ts` (values in `assets/css/ui.css`). Complete literals, so Tailwind emits them.
 */
export const ACCENT_CLASSES = {
  /** Accent as text or icon colour: a deeper mix on a light page so it holds AA, a lightened mix on a dark one. */
  text: 'text-accent-item-text',
  /** Accent as a solid fill. */
  fill: 'bg-accent-item',
  /** The text colour that reads on a solid accent fill (`--accent-ink`, light ink when `UiAccent` wrote none). */
  ink: 'text-accent-item-ink',
  /** A faint tint of the accent as a fill (about 8 %). */
  tint: 'bg-accent-item-tint',
  /** A soft tint of the accent as a fill (about 15 %). */
  tintStrong: 'bg-accent-item-tint-strong',
  /** A soft accent border (about 25 %). */
  borderSoft: 'border-accent-item-edge-soft',
  /** A medium accent border (about 40 %). */
  borderMedium: 'border-accent-item-edge-medium',
  /** A full accent border. */
  border: 'border-accent-item',
  /** A soft glow around the element. */
  glow: 'shadow-accent-glow',
} as const

/** Edge length and icon size per tile size. */
export const ACCENT_TILE_CLASSES: Record<UiAccentTileSize, { box: string; icon: string }> = {
  [UiAccentTileSize.Xs]: { box: 'w-6 h-6 rounded-lg border', icon: 'text-sm' },
  [UiAccentTileSize.Sm]: { box: 'w-12 h-12 rounded-xl border', icon: 'text-2xl' },
  [UiAccentTileSize.Md]: { box: 'w-14 h-14 rounded-xl border-2', icon: 'text-3xl' },
  [UiAccentTileSize.Lg]: { box: 'w-16 h-16 rounded-xl border-2', icon: 'text-4xl' },
  [UiAccentTileSize.Xl]: { box: 'w-20 h-20 rounded-2xl border-2', icon: 'text-5xl' },
}

/** Colour classes of a UiAccentButton per appearance. */
export const ACCENT_BUTTON_CLASSES: Record<UiAccentAppearance, string> = {
  [UiAccentAppearance.Solid]: `${ACCENT_CLASSES.fill} ${ACCENT_CLASSES.ink} shadow-accent-lift hover:brightness-110`,
  [UiAccentAppearance.Soft]:
    'border bg-accent-item-tint-soft border-accent-item-edge-soft text-accent-item-text hover:bg-accent-item-tint-hover',
  [UiAccentAppearance.Outline]: 'border-2 border-accent-item-edge-medium text-accent-item-text hover:bg-surface-field',
}

/**
 * Picks the text colour that reads on a solid fill of the given hex colour.
 *
 * Uses the WCAG relative luminance: a light accent gets near-black text, a dark one white, so a
 * solid accent button never carries white on a pale colour. CSS cannot choose between two colours
 * by luminance, which is why the choice is made here and written next to `--accent`.
 *
 * @param hex A hex colour accepted by `isAccentColor`.
 * @returns A reference to the light or the dark ink token of `assets/css/ui.css`.
 */
export const accentInk = (hex: string): string => {
  /** The hex digits without the leading `#`. */
  const raw = hex.slice(1)
  /** The digits in the six (or eight) digit form, so a short hex reads like a long one. */
  const full = raw.length <= 4 ? raw.split('').map((c) => c + c).join('') : raw
  /**
   * Linear light of one colour channel.
   *
   * @param i Offset of the channel's two digits in `full`.
   * @returns The channel from 0 to 1, gamma removed.
   */
  const channel = (i: number): number => {
    const v = parseInt(full.slice(i, i + 2), 16) / 255
    return v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4
  }
  /** WCAG relative luminance of the fill. */
  const luminance = 0.2126 * channel(0) + 0.7152 * channel(2) + 0.0722 * channel(4)
  // White wins above a 4.5:1 ratio against the fill, i.e. luminance below about 0.18.
  return luminance < 0.18 ? ACCENT_INK_LIGHT : ACCENT_INK_DARK
}

/**
 * Class that points `--accent` at the portal's primary brand colour, for a tile or panel that sits
 * outside any `UiAccent` (a section card that has no catalogue colour of its own). Without it the
 * accent classes have no colour to mix and the tile turns white, which vanishes on a light page.
 * A complete literal, so Tailwind emits it; `--accent-brand` (`assets/css/ui.css`) carries the
 * brand primary-500 with the Tailwind default as its fallback.
 */
export const ACCENT_BRAND_CLASS = '[--accent:var(--accent-brand)]'

/**
 * Class that points `--accent` at the classic template's brand colour, so every accent class of a
 * catalogue block (tile, tint, border, glow, text) follows the classic look under `.tpl-classic`
 * while the other templates keep the item's own colour. A complete literal, so Tailwind emits it;
 * the one definition every catalogue component that wears the classic look shares.
 */
export const ACCENT_CLASSIC_SCOPE_CLASS = '[.tpl-classic_&]:[--accent:theme(colors.classic.brand)]'
