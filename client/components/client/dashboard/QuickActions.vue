<template>
  <UiBlock as="section" data-testid="dashboard-quick-actions">
    <UiText :as="UiTextTag.H2" size="inherit" tone="inherit" weight="semibold" class="mb-3.5 font-display text-xl tracking-tight text-rd-text">{{ $t('rdShell.dashboard.quickActions') }}</UiText>
    <UiBlock class="flex flex-wrap gap-2">
      <NuxtLink
        v-for="action in actions"
        :key="action.key"
        :to="localePath(action.to)"
        class="rd-chip group"
        :data-testid="`dashboard-quick-${action.key}`"
      >
        <component :is="action.icon" :size="15" :stroke-width="1.9" class="transition-transform duration-200 group-hover:-rotate-6 group-hover:scale-110" aria-hidden="true" />
        {{ action.label }}
      </NuxtLink>
    </UiBlock>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * The dashboard's quick actions: pill shortcuts to the things done most (order hosting, register a domain, write to
 * support, add funds, invoices, account), each shown only when the person holds the permission it needs.
 */
import type { Component } from 'vue'
import { CreditCard, FileText, Globe, LifeBuoy, ShoppingCart, UserCog } from 'lucide-vue-next'
import { CLIENT_ACCOUNT_PATH, CLIENT_CREDIT_ADD_PATH, CLIENT_INVOICES_PATH, CLIENT_TICKET_NEW_PATH } from '~/constants/clientRoutes'
import { SITE_DOMAINS_PATH, SITE_HOSTING_PATH } from '~/constants/siteRoutes'
import { useClientStore } from '~/stores/client'
import { Permission } from '~/types/permission'
import { UiTextTag } from '~/utils/ui/enums'

/** One shortcut. */
interface QuickAction {
  /** Stable key, also the test id suffix. */
  key: string
  /** Translated label. */
  label: string
  /** Lucide icon. */
  icon: Component
  /** Where it leads, without the language prefix. */
  to: string
  /** Permission the person needs. */
  permission: number
}

/** Translator for the labels. */
const { t } = useI18n()

/** Client store: decides which shortcuts the person may use. */
const store = useClientStore()

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()

/** The shortcuts the person may use. */
const actions = computed<QuickAction[]>(() => [
  { key: 'order-hosting', label: t('rdShell.dashboard.quick.orderHosting'), icon: ShoppingCart, to: SITE_HOSTING_PATH, permission: Permission.PlaceNewOrders },
  { key: 'register-domain', label: t('rdShell.dashboard.quick.registerDomain'), icon: Globe, to: SITE_DOMAINS_PATH, permission: Permission.PlaceNewOrders },
  { key: 'new-ticket', label: t('rdShell.dashboard.quick.newTicket'), icon: LifeBuoy, to: CLIENT_TICKET_NEW_PATH, permission: Permission.ViewOpenSupportTickets },
  { key: 'add-funds', label: t('rdShell.dashboard.quick.addFunds'), icon: CreditCard, to: CLIENT_CREDIT_ADD_PATH, permission: Permission.ViewPayInvoices },
  { key: 'invoices', label: t('rdShell.dashboard.quick.invoices'), icon: FileText, to: CLIENT_INVOICES_PATH, permission: Permission.ViewPayInvoices },
  { key: 'account', label: t('rdShell.dashboard.quick.account'), icon: UserCog, to: CLIENT_ACCOUNT_PATH, permission: Permission.None },
].filter(action => store.mayDo(action.permission)))
</script>
