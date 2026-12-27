<template>
  <UiStack gap="lg" data-testid="account-page">
    <UiHeroFrame>
      <UiStack direction="row" align="center" justify="between" wrap gap="lg">
        <UiStack direction="row" align="center" gap="md" class="min-w-0">
          <!-- The person's initials on the brand gradient, ringed like the mockup's account chip. -->
          <UiBlock as="span" class="grid h-14 w-14 shrink-0 place-items-center rounded-full bg-gradient-brand font-display text-lg font-bold text-on-brand shadow-glow-primary ring-4 ring-rd-accent/15" aria-hidden="true" data-testid="account-initials">
            <template v-if="initials">{{ initials }}</template>
            <UserRound v-else :size="24" :stroke-width="2" />
          </UiBlock>
          <UiStack gap="none" class="min-w-0">
            <UiBlock as="span" class="text-xs font-semibold uppercase tracking-wider text-rd-accent-ink">{{ $t('rdPages.account.eyebrow') }}</UiBlock>
            <UiHeading :level="1" :size="UiHeadingSize.Bare" class="break-words font-display text-xl font-bold tracking-tight text-rd-text sm:text-3xl">{{ $t('client.account.title') }}</UiHeading>
            <UiText tone="muted" size="sm" class="truncate">{{ displayName || $t('client.account.subtitle') }}</UiText>
          </UiStack>
        </UiStack>
        <UiStack v-if="client.user" direction="row" align="center" gap="xs" wrap class="w-full sm:w-auto">
          <UiBlock v-if="client.user.email" as="span" class="inline-flex items-center gap-1.5 rounded-pill border border-rd-line bg-rd-surface px-3 py-1 text-xs text-rd-muted">
            <Mail :size="13" :stroke-width="2" aria-hidden="true" />
            {{ client.user.email }}
          </UiBlock>
          <UiBlock as="span" class="inline-flex items-center gap-1.5 rounded-pill border border-rd-line bg-rd-surface px-3 py-1 text-xs text-rd-muted" data-testid="account-2fa-chip">
            <UiLiveDot :tone="client.user.twoFactorEnabled ? UiTone.Success : UiTone.Warning" :live="client.user.twoFactorEnabled" />
            {{ client.user.twoFactorEnabled ? $t('rdPages.account.twoFactorOn') : $t('rdPages.account.twoFactorOff') }}
          </UiBlock>
        </UiStack>
      </UiStack>

      <UiBlock v-if="!client.clientProfileMissing" class="mt-6 grid grid-cols-2 gap-3 lg:grid-cols-4" data-testid="account-metrics">
        <!-- A count only for a tab the person may open: the number would otherwise leak what the tab hides. -->
        <UiHeroMetric v-if="client.mayDo(Permission.ViewManageContacts)" :label="$t('client.contacts.title')" :value="account.contacts.length" :icon="Contact" :tone="UiTone.Primary" :loading="account.contactsLoading" testid="account-metric-contacts" />
        <UiHeroMetric v-if="client.mayDo(Permission.All)" :label="$t('client.account.tabUsers')" :value="account.users.length" :icon="Users" :tone="UiTone.Secondary" :loading="account.usersLoading" testid="account-metric-users" />
        <UiHeroMetric v-if="client.mayDo(Permission.ViewEmails)" :label="$t('client.account.tabEmails')" :value="account.emails.length" :icon="Mail" :tone="UiTone.Info" :loading="account.emailsLoading" testid="account-metric-emails" />
        <UiHeroMetric v-if="client.mayDo(Permission.ViewPayInvoices)" :label="$t('client.account.tabPayment')" :value="storedMethods.methods.length" :icon="CreditCard" :tone="UiTone.Success" :loading="storedMethods.loading" testid="account-metric-payment" />
      </UiBlock>
    </UiHeroFrame>

    <!-- Not a customer account: there is no profile, contact, team or mail to show, only the explanation. -->
    <ClientNoProfileNotice v-if="client.clientProfileMissing" />

    <template v-else>
      <UiTabs v-model="activeTab" :tabs="tabs" />

      <!-- The active tab swaps with a short rise, keyed by the tab so every switch replays it. -->
      <UiBlock :key="activeTab" class="animate-rise">
        <AccountProfileTab v-if="activeTab === AccountTab.Details" />
        <AccountContactsTab v-else-if="activeTab === AccountTab.Contacts" />
        <AccountTeamTab v-else-if="activeTab === AccountTab.Users" />
        <AccountEmailsTab v-else-if="activeTab === AccountTab.Emails" />
        <AccountPaymentMethodsTab v-else-if="activeTab === AccountTab.Payment" />
      </UiBlock>
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Client account page: a hero with the person's initials, name, email and two-factor state and the
 * counts of what the tabs hold, then the tabs (profile, contacts, team, mail history and saved
 * payment methods).
 *
 * The page only chooses the tab and loads what the tabs read; each tab is a component under
 * `components/account/` and every change goes through the account store.
 *
 * @module pages/account/index
 */

import { Contact, CreditCard, Mail, UserRound, Users } from 'lucide-vue-next'
import { Permission } from '~/types/permission'
import { useAccountStore } from '~/stores/account'
import { useCatalogStore } from '~/stores/catalog'
import { useClientStore } from '~/stores/client'
import { useStoredMethodsStore } from '~/stores/storedmethods'
import { AccountTab } from '~/types/accounttab'
import { UiHeadingSize, UiTone } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

usePortalTitle('client.account.title')

/** Translator for the tab labels. */
const { t } = useI18n()

/** The current route; `?tab=` makes a tab directly linkable. */
const route = useRoute()

/** The router that keeps `?tab=` in step with the active tab. */
const router = useRouter()

/** The client store that holds the profile and knows what the signed-in person may do. */
const client = useClientStore()

/** Every tab with the permission that opens it; the details tab is for everyone. */
const allTabs = computed(() => [
  { value: AccountTab.Details, label: t('client.account.tabDetails'), permission: Permission.None },
  { value: AccountTab.Contacts, label: t('client.contacts.title'), permission: Permission.ViewManageContacts },
  // The flags have no user-management bit: the team is for a person with full access.
  { value: AccountTab.Users, label: t('client.account.tabUsers'), permission: Permission.All },
  { value: AccountTab.Emails, label: t('client.account.tabEmails'), permission: Permission.ViewEmails },
  // Always listed: a person without the invoices permission opens the tab and reads why it is
  // disabled, instead of the tab silently missing. The stored-methods card
  // is not shown for them.
  { value: AccountTab.Payment, label: t('client.account.tabPayment'), permission: Permission.None }
])

/** The tab strip: only the tabs the person may open. */
const tabs = computed(() => allTabs.value.filter(tab => client.mayDo(tab.permission)))

/**
 * The tab named by the query, or the details tab when it is missing, unknown or not permitted.
 *
 * @returns The tab to open first.
 */
const initialTab = (): AccountTab => {
  const requested = tabs.value.find(tab => tab.value === route.query.tab)
  return requested?.value ?? AccountTab.Details
}

/** The active tab. */
const activeTab = ref<AccountTab>(initialTab())

// Switching tabs rewrites the query so the address can be shared or reloaded.
watch(activeTab, (tab) => {
  router.replace({ query: { ...route.query, tab } })
})

/** The account store that holds every tab's list. */
const account = useAccountStore()

/** The catalogue store that holds the country list the forms offer. */
const catalog = useCatalogStore()

/** The stored payment methods the header figure counts; the tab's card reads the same list. */
const storedMethods = useStoredMethodsStore()

/** The person's full name, empty until the profile is read. */
const displayName = computed(() => `${client.user?.firstName ?? ''} ${client.user?.lastName ?? ''}`.trim())

/** Up to two initials for the badge, from the name or the email; empty draws a person icon instead. */
const initials = computed(() => {
  const source = displayName.value || client.user?.email || ''
  const letters = source.split(/[\s@.]+/).filter(Boolean).slice(0, 2).map(part => part.charAt(0).toUpperCase())
  return letters.join('')
})

await useAsyncData('client-user', () => client.fetchUser())
await useAsyncData('client-stored-methods', async () => {
  // The list is behind the invoices permission, like the tab that shows it.
  if (client.mayDo(Permission.ViewPayInvoices)) {
    await storedMethods.load()
  }
  return true
})
await useAsyncData('client-account', () => Promise.all([
  catalog.loadCountries(),
  account.loadGatewayMethods(),
  account.loadUsers(),
  account.loadInvitations(),
  account.loadContacts(),
  account.loadEmails()
]))
</script>
