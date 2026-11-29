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

/** Focus ring used by every focusable kit control; `focus-visible` so a mouse click or a programmatic focus draws nothing. */
export const FOCUS_RING = 'focus:outline-none focus-visible:ring-2 focus-visible:ring-text-accent focus-visible:ring-offset-2 focus-visible:ring-offset-transparent'

/** Trigger of a header picker (language, currency): a tinted brand outline with a brand-tint hover, drawn from theme tokens in light and dark. */
export const PICKER_TRIGGER = 'border border-primary-500/30 bg-primary-500/5 hover:border-primary-500/50 hover:bg-primary-500/10 transition duration-200'

/** Focus ring that also offsets from the theme surface (so the gap is white in light, near-black in dark), for filled buttons. */
export const FOCUS_RING_OFFSET = 'focus:outline-none focus-visible:ring-2 focus-visible:ring-offset-2 focus-visible:ring-text-accent focus-visible:ring-offset-ui-surface'

/** Soft badge / chip colours per tone, light and dark. */
export const BADGE_TONE_CLASSES: Record<UiTone, string> = {
  [UiTone.Default]: 'bg-surface-hover text-text-secondary',
  [UiTone.Primary]: 'bg-primary-100 text-primary-800 dark:bg-primary-500/25 dark:text-primary-200',
  [UiTone.Secondary]: 'bg-tint-secondary text-accent-secondary-ink',
  [UiTone.Success]: 'bg-tint-green text-status-green',
  [UiTone.Warning]: 'bg-tint-yellow text-status-yellow',
  [UiTone.Danger]: 'bg-tint-red text-status-red',
  [UiTone.Info]: 'bg-tint-blue text-status-blue',
}

/** Icon colour per tone, used where an icon sits on a neutral surface (stat tiles). */
export const ICON_TONE_CLASSES: Record<UiTone, string> = {
  [UiTone.Default]: 'bg-surface-hover text-text-secondary',
  [UiTone.Primary]: 'bg-primary-500/10 text-text-accent',
  [UiTone.Secondary]: 'bg-secondary-500/10 text-accent-secondary',
  [UiTone.Success]: 'bg-tint-green text-status-green',
  [UiTone.Warning]: 'bg-tint-yellow text-status-yellow',
  [UiTone.Danger]: 'bg-tint-red text-status-red',
  [UiTone.Info]: 'bg-tint-blue text-status-blue',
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
    wrap: 'bg-tint-yellow border-status-yellow/30',
    icon: 'text-status-yellow',
    title: 'text-status-yellow',
    body: 'text-status-yellow',
  },
  [UiAlertVariant.Error]: {
    wrap: 'bg-tint-red border-status-red/20',
    icon: 'text-status-red',
    title: 'text-status-red',
    body: 'text-status-red',
  },
  [UiAlertVariant.Info]: {
    wrap: 'bg-tint-blue border-status-blue/20',
    icon: 'text-status-blue',
    title: 'text-status-blue',
    body: 'text-status-blue',
  },
  [UiAlertVariant.Success]: {
    wrap: 'bg-tint-green border-status-green/20',
    icon: 'text-status-green',
    title: 'text-status-green',
    body: 'text-status-green',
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
  [UiSize.Sm]: 'min-h-11 px-3 py-1.5 text-sm sm:min-h-9',
  [UiSize.Md]: 'min-h-11 px-4 py-2 text-base',
  [UiSize.Lg]: 'min-h-14 px-5 py-3 text-lg',
}

/** Height, padding and type size of a button per size step; the heights match {@link CONTROL_SIZE_CLASSES}. */
export const BUTTON_SIZE_CLASSES: Record<UiSize, string> = {
  [UiSize.Sm]: 'min-h-11 px-3 py-1.5 text-sm sm:min-h-9',
  [UiSize.Md]: 'min-h-11 px-4 py-2 text-base',
  [UiSize.Lg]: 'min-h-14 px-6 py-3 text-lg',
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
  const frame = 'ui-field block w-full border rounded-lg transition-all duration-200 text-text-primary'
  let look: string
  if (state.error) {
    look = 'ui-field-error border-status-red/50 focus-visible:border-status-red focus-visible:ring-status-red/50 bg-tint-red'
  } else if (state.open) {
    look = 'border-primary-500 ring-2 ring-primary-500/50 bg-surface-field'
  } else {
    look = 'border-border-control hover:border-border-control-hover focus-visible:border-text-accent focus-visible:ring-primary-500/50 bg-surface-field'
  }
  const disabled = state.disabled ? 'bg-surface-hover cursor-not-allowed opacity-60' : ''
  return [frame, 'focus:outline-none focus-visible:ring-2', look, disabled].filter(Boolean).join(' ')
}
