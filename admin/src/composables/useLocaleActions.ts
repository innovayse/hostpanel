/**
 * The interface languages as menu actions: one radio-style entry per shipped language, named in its own
 * words, the active one checked. Every language menu (the top bar's and the phone drawer's) lists them from here, so
 * the set, the labels and the switch are written once.
 */
import { computed } from 'vue'
import type { ComputedRef } from 'vue'
import { useI18n } from 'vue-i18n'
import { Icon } from '@/lib/icons'
import { SUPPORTED_LOCALES, setLocale } from '@/i18n'
import type { SupportedLocale } from '@/i18n'
import type { UiMenuAction } from '@/utils/ui/menu'

/**
 * One menu action per supported language, the active one checked.
 *
 * @returns The reactive list of actions; each `onSelect` switches the interface to its language.
 */
export const useLocaleActions = (): ComputedRef<UiMenuAction[]> => {
  /** Translation function and the active locale. */
  const { t, locale } = useI18n()

  /** Display labels of the supported languages. */
  const localeLabels = computed<Record<SupportedLocale, string>>(() => ({
    en: t('layout.localeLabels.en'),
    hy: t('layout.localeLabels.hy'),
    ru: t('layout.localeLabels.ru'),
    de: t('layout.localeLabels.de'),
    es: t('layout.localeLabels.es'),
  }))

  return computed<UiMenuAction[]>(() =>
    SUPPORTED_LOCALES.map(code => ({
      label: localeLabels.value[code],
      icon: Icon.Globe,
      checked: locale.value === code,
      testid: `locale-option-${code}`,
      /**
       * Switches the interface to this language.
       *
       * @returns Nothing; the locale store applies the choice.
       */
      onSelect: () => setLocale(code),
    })),
  )
}
