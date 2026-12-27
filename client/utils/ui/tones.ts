/**
 * Tone, size and focus class maps shared by the Ui* kit.
 *
 * Every class here is a complete literal: Tailwind only emits a utility it can read in the
 * source, so a class assembled from pieces (`bg-${tone}-100`) would ship no CSS. The maps are
 * keyed by the enums in `enums.ts` so a component cannot invent a tone the kit does not own.
 *
 * @module utils/ui/tones
 */

import { UiAlertVariant, UiSize, UiTone } from './enums'

/** Focus ring used by every focusable kit control: drawn on the control's own edge (no offset gap, so it never grows a box around a small icon button), and `focus-visible` so a mouse click or a programmatic focus draws nothing. */
export const FOCUS_RING = 'focus:outline-none focus-visible:ring-2 focus-visible:ring-rd-accent/40'

/** {@link FOCUS_RING} for a decoration drawn beside a visually hidden native control: it follows the focus of the preceding `peer`. */
export const PEER_FOCUS_RING = 'peer-focus-visible:ring-2 peer-focus-visible:ring-rd-accent/40'

/** Trigger of a header picker (language, currency): a tinted brand outline with a brand-tint hover, drawn from theme tokens in light and dark. */
export const PICKER_TRIGGER = 'border border-rd-line bg-rd-surface text-rd-text hover:border-rd-accent-edge hover:bg-rd-accent-soft transition duration-200'

/** Focus ring that also offsets from the theme surface (so the gap is white in light, near-black in dark), for filled buttons. */
export const FOCUS_RING_OFFSET = 'focus:outline-none focus-visible:ring-2 focus-visible:ring-offset-2 focus-visible:ring-rd-accent/40 focus-visible:ring-offset-rd-surface'

/** Soft badge / chip colours per tone, light and dark. */
export const BADGE_TONE_CLASSES: Record<UiTone, string> = {
  [UiTone.Default]: 'bg-rd-surface-2 text-rd-muted',
  [UiTone.Primary]: 'bg-rd-accent-soft text-rd-accent-ink',
  [UiTone.Secondary]: 'bg-rd-info/12 text-rd-info',
  [UiTone.Success]: 'bg-rd-ok/12 text-rd-ok',
  [UiTone.Warning]: 'bg-rd-warn/12 text-rd-warn',
  [UiTone.Danger]: 'bg-rd-bad/12 text-rd-bad',
  [UiTone.Info]: 'bg-rd-info/12 text-rd-info',
}

/** Icon colour per tone, used where an icon sits on a neutral surface (stat tiles). */
export const ICON_TONE_CLASSES: Record<UiTone, string> = {
  [UiTone.Default]: 'bg-rd-surface-2 text-rd-muted',
  [UiTone.Primary]: 'bg-rd-accent-soft text-rd-accent',
  [UiTone.Secondary]: 'bg-rd-info/12 text-rd-info',
  [UiTone.Success]: 'bg-rd-ok/12 text-rd-ok',
  [UiTone.Warning]: 'bg-rd-warn/12 text-rd-warn',
  [UiTone.Danger]: 'bg-rd-bad/12 text-rd-bad',
  [UiTone.Info]: 'bg-rd-info/12 text-rd-info',
}

/** The parts of an alert banner that change with its meaning. */
export interface AlertToneClasses {
  /** Frame and background of the banner. */
  wrap: string
  /** Colour of the leading icon. */
  icon: string
  /** Colour of the bold title. */
  title: string
  /** Colour of the body text. */
  body: string
}

/** Alert banner colours per meaning, light and dark. */
export const ALERT_TONE_CLASSES: Record<UiAlertVariant, AlertToneClasses> = {
  [UiAlertVariant.Warning]: {
    wrap: 'bg-rd-warn/12 border-rd-warn/25',
    icon: 'text-rd-warn',
    title: 'text-rd-warn',
    body: 'text-rd-text/80',
  },
  [UiAlertVariant.Error]: {
    wrap: 'bg-rd-bad/12 border-rd-bad/25',
    icon: 'text-rd-bad',
    title: 'text-rd-bad',
    body: 'text-rd-text/80',
  },
  [UiAlertVariant.Info]: {
    wrap: 'bg-rd-info/12 border-rd-info/25',
    icon: 'text-rd-info',
    title: 'text-rd-info',
    body: 'text-rd-text/80',
  },
  [UiAlertVariant.Success]: {
    wrap: 'bg-rd-ok/12 border-rd-ok/25',
    icon: 'text-rd-ok',
    title: 'text-rd-ok',
    body: 'text-rd-text/80',
  },
}

/**
 * Height, padding and type size of a text control per size step. The minimum heights (44px on a
 * phone and 36px from `sm` for the small step, so a finger always has a 44px target; 44 and 56px
 * for the others) are the same as {@link BUTTON_SIZE_CLASSES}, so a field and a button of one
 * size line up in a row whatever border the button draws; the padding keeps the natural height
 * just below them.
 */
export const CONTROL_SIZE_CLASSES: Record<UiSize, string> = {
  [UiSize.Sm]: 'min-h-11 px-3 py-1.5 text-base sm:min-h-9 sm:text-sm',
  [UiSize.Md]: 'min-h-11 px-4 py-2 text-base',
  [UiSize.Lg]: 'min-h-11 px-4 py-2 text-base sm:min-h-14 sm:px-5 sm:py-3 sm:text-lg',
}

/** Height, padding and type size of a button per size step; the heights match {@link CONTROL_SIZE_CLASSES}. */
export const BUTTON_SIZE_CLASSES: Record<UiSize, string> = {
  [UiSize.Sm]: 'min-h-11 px-3 py-1.5 text-sm sm:min-h-9',
  [UiSize.Md]: 'min-h-11 px-4 py-2 text-base',
  [UiSize.Lg]: 'min-h-11 px-5 py-2 text-base sm:min-h-14 sm:px-6 sm:py-3 sm:text-lg',
}

/**
 * Classes of a text field's frame for its current state.
 *
 * One definition for UiInput, UiTextarea, UiSelect and UiDropdown, so an error or disabled field
 * looks identical whichever control draws it.
 *
 * @param state The field state flags.
 * @param state.error Whether the field shows an error.
 * @param state.disabled Whether the field is disabled.
 * @param state.open Whether a popup of the field is open (select/dropdown), which keeps the focus look.
 * @returns The Tailwind classes for border, background and ring.
 */
export const fieldStateClasses = (state: { error?: boolean; disabled?: boolean; open?: boolean }): string => {
  // `ui-field` (and `ui-field-error`) are template hooks that classic.css restyles.
  const frame = 'ui-field block w-full border rounded-[var(--rd-r)] transition-all duration-200 text-rd-text placeholder:text-rd-faint'
  let look: string
  if (state.error) {
    look = 'ui-field-error border-rd-bad/60 bg-rd-bad/5 focus-visible:border-rd-bad focus-visible:ring-rd-bad/15'
  } else if (state.open) {
    look = 'border-rd-accent ring-4 ring-rd-accent/15 bg-rd-surface'
  } else {
    look = 'bg-rd-surface-2 border-rd-line hover:border-rd-line-strong focus-visible:bg-rd-surface focus-visible:border-rd-accent focus-visible:ring-rd-accent/15'
  }
  const disabled = state.disabled ? 'bg-rd-surface-3 cursor-not-allowed opacity-60' : ''
  return [frame, 'focus:outline-none focus-visible:ring-4', look, disabled].filter(Boolean).join(' ')
}
