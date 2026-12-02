/**
 * The light or dark theme as something a control can show and flip: whether the light scheme is applied, the icon of
 * the theme in use, and the switch. The theme toggle buttons (top bar and phone drawer) read it from here.
 */
import { computed } from 'vue'
import type { ComputedRef } from 'vue'
import { Icon } from '@/lib/icons'
import { useThemeStore } from '@/stores/theme'

/** What {@link useThemeSwitch} hands back. */
export interface ThemeSwitch {
  /** Whether the light scheme is applied. */
  isLight: ComputedRef<boolean>
  /** Icon of the theme in use: the moon while the dark theme is on, the sun while the light one is. */
  icon: ComputedRef<string>
  /** Flips between the light and the dark theme. */
  toggle: () => void
}

/**
 * Reads the theme store as a switch.
 *
 * @returns The state, the icon of the theme in use and the toggle.
 */
export const useThemeSwitch = (): ThemeSwitch => {
  /** Theme store: the applied scheme and the switch. */
  const theme = useThemeStore()

  return {
    isLight: computed<boolean>(() => theme.isLight),
    icon: computed<string>(() => (theme.isLight ? Icon.Sun : Icon.Moon)),
    /** Flips between the light and the dark theme. */
    toggle: () => {
      theme.toggle()
    },
  }
}
