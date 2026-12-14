<template>
  <div data-testid="language-switcher">
    <!-- One trigger everywhere: the active flag and code, a full-width row with the language name in a stretched layout. -->
    <button
      type="button"
      data-testid="language-switcher-trigger"
      :aria-label="$t('ui.language')"
      aria-haspopup="dialog"
      :aria-expanded="isOpen"
      :class="triggerClasses"
      @click="isOpen = true"
    >
      <NuxtImg :src="flagOf(currentLocale.code)" :alt="currentLocale.name" width="20" height="20" class="w-5 h-5 flex-shrink-0" />
      <span v-if="isStretched" class="flex-1 truncate text-left text-sm font-medium text-rd-text">{{ currentLocale.name }}</span>
      <span class="text-sm font-medium text-rd-text">{{ currentLocale.code.toUpperCase() }}</span>
      <Languages :size="14" :stroke-width="2" class="text-rd-faint" aria-hidden="true" />
    </button>

    <!-- The choice: a centred card on every screen, short enough that a full-screen sheet would only waste the phone. -->
    <UiDialog v-model="isOpen" :title="$t('ui.language')" :size="UiPanelSize.Sm" :phone-layout="UiDialogPhoneLayout.Bottom">
      <div class="grid grid-cols-1 gap-2 sm:grid-cols-2" role="listbox" :aria-label="$t('ui.language')" data-testid="language-options">
        <button
          v-for="loc in availableLocales"
          :key="loc.code"
          type="button"
          role="option"
          :aria-selected="locale === loc.code"
          :data-testid="`language-option-${loc.code}`"
          :class="optionClasses(loc.code)"
          @click="switchLanguage(loc.code)"
        >
          <NuxtImg :src="flagOf(loc.code)" :alt="loc.name" width="24" height="24" class="w-6 h-6 flex-shrink-0" />
          <span class="min-w-0 flex-1 truncate text-left">{{ loc.name }}</span>
          <span class="text-xs font-semibold text-rd-faint">{{ loc.code.toUpperCase() }}</span>
          <Check v-if="locale === loc.code" :size="16" :stroke-width="2.5" class="text-rd-accent flex-shrink-0" />
        </button>
      </div>
    </UiDialog>
  </div>
</template>

<script setup lang="ts">
/**
 * LanguageSwitcher (`UiLanguageSwitcher`): the one language picker of the portal.
 *
 * A single trigger (the active flag and code) opens a dialog listing every language, on every screen; there is no
 * dropdown and no row of cards. In the `responsive` layout (the mobile menus) the trigger is a full-width row that
 * also names the language. Switching reloads the page on the localised path so SSR and third-party widgets such as
 * the live-chat SDK re-initialise in the new language.
 */
import { computed, ref } from 'vue'
import { Check, Languages } from 'lucide-vue-next'
import { AppLocale } from '~/types/applocale'
import { UiDialogPhoneLayout, UiLanguageLayout, UiPanelSize } from '~/utils/ui/enums'
import { FOCUS_RING, PICKER_TRIGGER } from '~/utils/ui/tones'

/** Props of LanguageSwitcher. */
interface Props {
  /** `dropdown`: a compact trigger; `responsive`: a full-width trigger row for the mobile menus. */
  layout?: `${UiLanguageLayout}`
  /** Replaces the default tinted frame of the trigger (shape, spacing and colours); focus and display stay. */
  triggerClass?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  layout: UiLanguageLayout.Dropdown,
  triggerClass: undefined,
})

/** Flag image per locale code; unknown codes get the neutral flag. */
const FLAGS: Record<AppLocale, string> = {
  [AppLocale.En]: '/flags/us.svg',
  [AppLocale.Ru]: '/flags/ru.svg',
  [AppLocale.Hy]: '/flags/am.svg',
  [AppLocale.De]: '/flags/de.svg',
  [AppLocale.Es]: '/flags/es.svg',
  [AppLocale.Fr]: '/flags/fr.svg',
}

/** Active locale code and the locales the portal offers. */
const { locale, locales } = useI18n()
/** Builds the localised path for a locale code. */
const switchLocalePath = useSwitchLocalePath()
/** Router used for in-app navigation on the server path. */
const router = useRouter()

/** Whether the dialog is showing. */
const isOpen = ref(false)

/** Whether the trigger is the full-width row of the mobile menus. */
const isStretched = computed(() => props.layout === UiLanguageLayout.Responsive)

/** Every locale the portal offers. */
const availableLocales = computed(() => locales.value)

/** The locale entry matching the active code (first entry, then the bare code, as fallbacks). */
const currentLocale = computed(() =>
  locales.value.find((entry) => entry.code === locale.value) ?? locales.value.at(0) ?? { code: locale.value, name: locale.value },
)

/** Class list of the trigger. */
const triggerClasses = computed(() => [
  'flex',
  props.triggerClass ?? `min-h-11 items-center gap-2 px-3 py-2 sm:min-h-0 rounded-[var(--rd-r)] ${PICKER_TRIGGER}`,
  isStretched.value ? 'w-full min-h-11' : '',
  FOCUS_RING,
].join(' '))

/**
 * Class list of one language in the dialog: framed in the brand colour when it is the active one.
 *
 * @param code Locale code of the option.
 * @returns The classes.
 */
const optionClasses = (code: string): string => [
  'flex min-h-11 w-full items-center gap-3 rounded-control border px-3 py-2.5 text-sm transition-colors duration-150',
  FOCUS_RING,
  locale.value === code
    ? 'border-rd-accent-edge bg-rd-accent-soft font-medium text-rd-accent'
    : 'border-rd-line bg-rd-surface-2 text-rd-muted hover:border-rd-line-strong hover:bg-rd-surface-3 hover:text-rd-text',
].join(' ')

/**
 * Flag image for a locale code.
 *
 * @param code Locale code.
 * @returns Path of the flag SVG.
 */
const flagOf = (code: string): string => FLAGS[code as AppLocale] ?? '/flags/un.svg'

/**
 * Switches the portal to another language.
 *
 * @param code Locale code to switch to.
 */
const switchLanguage = async (code: string): Promise<void> => {
  isOpen.value = false
  if (code === locale.value) {
    return
  }

  const path = switchLocalePath(code as AppLocale)

  // A hard reload keeps SSR and third-party widgets (the live-chat SDK) consistent with the new language.
  if (import.meta.client) {
    window.location.href = path
  } else {
    await router.push(path)
  }
}
</script>
