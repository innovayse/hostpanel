<script setup lang="ts">
/**
 * The signed-in account at the foot of the sidebar: an initials avatar, the name, the role, and
 * the account menu (settings, sign-out). The whole card is the menu trigger, sized and padded like a navigation entry.
 *
 * Naming the account lets an operator tell which account they are acting as, which matters on a panel
 * where several people share one screen. In the icon rail only the avatar is drawn.
 */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import AccountAvatar from '@/components/layout/AccountAvatar.vue'
import UiIcon from '@/components/ui/UiIcon.vue'
import UiMenu from '@/components/ui/UiMenu.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { AppRoute } from '@/lib/routes'
import { useAuthStore } from '@/stores/auth'
import { initialsOf } from '@/lib/format'
import type { UiMenuAction } from '@/utils/ui/menu'
import { useLocaleActions } from '@/composables/useLocaleActions'
import { useThemeSwitch } from '@/composables/useThemeSwitch'
import { UiTextSize, UiTextTag, UiTextTone } from '@/utils/ui/text'
import { Icon } from '@/lib/icons'
import { FloatingAlign } from '@/utils/ui/floating'
import { UiAlignItems, UiDirection, UiGap, UiStackTag } from '@/utils/ui/layout'

/** Props of the account card. */
defineProps<{
  /** Draws only the avatar, for the folded icon rail. */
  rail?: boolean
}>()

/** Translation function. */
const { t } = useI18n()

/** Router, for sign-out. */
const router = useRouter()

/** Auth store: the signed-in account and the sign-out action. */
const auth = useAuthStore()

/** The signed-in operator's name (their address when the account holds none), or a neutral label before the profile has loaded. */
const accountLabel = computed<string>(() => auth.displayName ?? t('common.admin'))

/** The full address, shown as the tooltip of the name; empty before the profile has loaded. */
const accountEmail = computed<string>(() => auth.user?.email ?? '')

/** The most privileged role the account holds, in the language on screen; empty before the profile has loaded. */
const roleLabel = computed<string>(() => (auth.primaryRole === null ? '' : t(`common.roles.${auth.primaryRole}`)))

/** Accessible name of the trigger: the account and its role, or the plain menu name before the profile has loaded. */
const triggerLabel = computed<string>(() => (roleLabel.value === '' ? t('layout.userMenu') : t('layout.userMenuFor', { name: accountLabel.value, role: roleLabel.value })))

/** The avatar's initials, taken from the name shown. */
const initials = computed<string>(() => initialsOf(accountLabel.value))

/**
 * Ends the session and returns to the sign-in screen.
 *
 * @returns Promise that resolves once the operator is on the sign-in screen.
 */
const signOut = async (): Promise<void> => {
  await auth.logout()
  await router.push(AppRoute.Login)
}

/** The language entries, shared with the top bar's language menu; their own test ids keep the two menus apart. */
const localeActions = useLocaleActions('sidebar-')

/** The theme in use: its icon and the switch, shared with the theme toggle. */
const { icon: themeIcon, toggle: toggleTheme } = useThemeSwitch()

/**
 * The account menu: settings, the languages, the theme switch, then sign-out (the menu puts the destructive one last).
 * The theme entry carries no checked state, so it is a plain menu item and not a sixth radio among the languages; its
 * icon shows the theme in use.
 */
const accountActions = computed<UiMenuAction[]>(() => [
  { label: t('nav.settings'), icon: Icon.Settings, to: AppRoute.Settings, testid: 'sidebar-settings' },
  ...localeActions.value,
  { label: t('layout.theme.label'), icon: themeIcon.value, onSelect: toggleTheme, testid: 'sidebar-theme-toggle' },
  { label: t('shared.signOut'), icon: Icon.SignOut, danger: true, onSelect: signOut, testid: 'sidebar-sign-out' },
])
</script>

<template>
  <!-- The whole card is the menu trigger (a button with the menu popup attributes), so a click or Enter anywhere on it opens the account menu. -->
  <UiMenu
    block
    :actions="accountActions"
    :align="rail ? FloatingAlign.Start : FloatingAlign.End"
    :aria-label="triggerLabel"
    testid="sidebar-user-menu"
  >
    <UiStack
      :as="UiStackTag.Span"
      :direction="UiDirection.Row"
      :align="UiAlignItems.Center"
      :gap="UiGap.None"
      class="w-full min-w-0 border-border bg-surface-row transition-colors hover:bg-surface-hover"
      :class="rail ? 'justify-center rounded-control border p-0.5' : 'gap-3 rounded-control border px-3 py-1'"
      data-testid="account-card"
    >
      <AccountAvatar :initials="initials" :rail="rail" />
      <template v-if="!rail">
        <UiStack :as="UiStackTag.Span" :gap="UiGap.None" class="min-w-0 flex-1">
          <UiText :as="UiTextTag.Span" :size="UiTextSize.Sm" class="truncate font-semibold" :title="accountEmail" data-testid="account-name">{{ accountLabel }}</UiText>
          <UiText :as="UiTextTag.Span" :tone="UiTextTone.Muted" :size="UiTextSize.Xs" class="truncate" :title="roleLabel" data-testid="account-role">{{ roleLabel }}</UiText>
        </UiStack>
        <UiIcon :markup="Icon.MoreHorizontal" size="sm" class="text-text-muted" />
      </template>
    </UiStack>
  </UiMenu>
</template>
