<script setup lang="ts">
/**
 * The operator's interface language, as one globe trigger that opens a menu of the shipped languages.
 *
 * The trigger shows a globe and the short code of the active language (`EN`); the menu lists the languages by their
 * own names and marks the active one with a check. It is the shared {@link UiMenu}, so it brings the keyboard
 * behaviour and the radio-item roles. Used by the top bar, the phone menu drawer and the pre-sign-in screens.
 */
import { useI18n } from 'vue-i18n'
import { Icon } from '@/lib/icons'
import { useLocaleActions } from '@/composables/useLocaleActions'
import UiIcon from '@/components/ui/UiIcon.vue'
import UiMenu from '@/components/ui/UiMenu.vue'
import UiText from '@/components/ui/UiText.vue'
import { iconTriggerClasses, iconTriggerIconSize } from '@/utils/ui/button'
import { UiTextSize, UiTextTag, UiTextTone } from '@/utils/ui/text'

/** Props of the language menu. */
withDefaults(defineProps<{
  /** `data-testid` of the trigger; each option is `locale-option-` plus its code. */
  testid?: string
}>(), {
  testid: 'locale-menu',
})

/** Translation function and the active locale. */
const { t, locale } = useI18n()

/** One menu action per supported language, the active one checked. */
const actions = useLocaleActions()
</script>

<template>
  <UiMenu :actions="actions" :aria-label="t('shared.language')" :testid="testid">
    <UiText :as="UiTextTag.Span" :tone="UiTextTone.Plain" :class="[iconTriggerClasses, 'gap-1 px-2']">
      <UiIcon :markup="Icon.Globe" :size="iconTriggerIconSize" />
      <UiText :as="UiTextTag.Span" :tone="UiTextTone.Plain" :size="UiTextSize.Xs" class="font-medium uppercase">{{ locale }}</UiText>
    </UiText>
  </UiMenu>
</template>
