<script setup lang="ts">
/**
 * The "Sign-in with external providers" card of the General tab: two switches that decide what an
 * external sign-in may do beyond signing in an account that is already linked.
 *
 * - `auth.external_sign_in_registration`: a new visitor may create an account by signing in with a provider
 *   that verified the email address.
 * - `auth.external_sign_in_email_link`: a sign-in may link to the existing account whose email matches the
 *   provider-verified email.
 *
 * Both are off unless turned on. Each row is a draft of the page's save bar, stored as the string `true` or
 * `false`; a row the server never seeded is replaced by a notice, because the panel cannot create settings.
 */
import { useI18n } from 'vue-i18n'
import SettingToggleField from '@/components/settings/SettingToggleField.vue'
import SettingsSection from '@/components/settings/SettingsSection.vue'
import UiStack from '@/components/ui/UiStack.vue'
import { AuthSettingKey } from '@/types/setting'
import type { Setting } from '@/types/setting'
import { UiGap } from '@/utils/ui/layout'

/** Translation function. */
const { t } = useI18n()

/** Props for ExternalSignInCard. */
defineProps<{
  /** All system settings, as loaded from the backend. */
  settings: Setting[]
}>()
</script>

<template>
  <SettingsSection
    :title="t('settings.externalSignIn.title')"
    :description="t('settings.externalSignIn.description')"
    data-testid="external-sign-in-settings"
  >
    <UiStack :gap="UiGap.Md">
      <SettingToggleField
        :settings="settings"
        :setting-key="AuthSettingKey.ExternalSignInRegistration"
        :label="t('settings.externalSignIn.registration.label')"
        :hint="t('settings.externalSignIn.registration.hint')"
        :default-on="false"
        testid="external-sign-in-registration"
      />
      <SettingToggleField
        :settings="settings"
        :setting-key="AuthSettingKey.ExternalSignInEmailLink"
        :label="t('settings.externalSignIn.emailLink.label')"
        :hint="t('settings.externalSignIn.emailLink.hint')"
        :default-on="false"
        testid="external-sign-in-email-link"
      />
    </UiStack>
  </SettingsSection>
</template>
