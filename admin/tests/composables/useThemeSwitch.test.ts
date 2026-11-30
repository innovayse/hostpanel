/**
 * Unit tests for `useThemeSwitch`: it reads the theme store's scheme, shows the sun or the moon for the theme in use,
 * and its toggle flips the store.
 */
import { beforeEach, describe, expect, it } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { useThemeSwitch } from '@/composables/useThemeSwitch'
import { Icon } from '@/lib/icons'
import { useThemeStore } from '@/stores/theme'
import { resetThemeDocument, stubSchemeQuery } from '../helpers/theme'

describe('useThemeSwitch', () => {
  beforeEach(() => {
    resetThemeDocument()
    stubSchemeQuery(false)
    setActivePinia(createPinia())
  })

  it('shows the moon while the dark theme is on', () => {
    const theme = useThemeStore()
    theme.isLight = false

    const sw = useThemeSwitch()

    expect(sw.isLight.value).toBe(false)
    expect(sw.icon.value).toBe(Icon.Moon)
  })

  it('shows the sun while the light theme is on', () => {
    const theme = useThemeStore()
    theme.isLight = true

    const sw = useThemeSwitch()

    expect(sw.isLight.value).toBe(true)
    expect(sw.icon.value).toBe(Icon.Sun)
  })

  it('flips the store with its toggle', () => {
    const theme = useThemeStore()
    theme.isLight = false
    const sw = useThemeSwitch()

    sw.toggle()

    expect(theme.isLight).toBe(true)
    expect(sw.icon.value).toBe(Icon.Sun)
  })
})
