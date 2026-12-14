<template>
  <UiBlock
v-if="servicesNeedingSetup.length > 0 || unpaidInvoices.length > 0 || showExpiring"
    as="section"
    :aria-label="$t('rdShell.dashboard.attention')"
    data-testid="dashboard-alerts"
  >
    <UiBlock class="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
      <!-- Unpaid invoices first: they can stop a service, so they lead the row. -->
      <UiScrollReveal v-if="unpaidInvoices.length > 0" :step="0">
        <UiAttentionCard :title="unpaidTitle" :icon="Receipt" :tone="UiTone.Warning" class="h-full" testid="dashboard-alert-unpaid">
          {{ unpaidLine }}
          <template #action>
            <NuxtLink
              :to="localePath(CLIENT_INVOICES_PATH)"
              class="rd-btn-brand inline-flex h-11 items-center gap-1.5 rounded-[10px] px-3 text-[13px] font-semibold sm:h-8"
              data-testid="dashboard-alert-unpaid-action"
            >
              <CreditCard :size="14" :stroke-width="2" aria-hidden="true" />
              {{ $t('client.dashboard.unpaidAction') }}
            </NuxtLink>
          </template>
        </UiAttentionCard>
      </UiScrollReveal>

      <!-- Services requiring setup -->
      <UiScrollReveal v-if="servicesNeedingSetup.length > 0" :step="1">
        <UiAttentionCard :title="setupTitle" :icon="Wrench" :tone="UiTone.Info" class="h-full" testid="dashboard-alert-setup">
          {{ $t('client.dashboard.setupAlertSubtitle') }}
          <template #action>
            <UiButton size="sm" variant="subtle" :to="CLIENT_SERVICES_PATH" data-testid="dashboard-alert-setup-action">
              <ArrowRight :size="13" :stroke-width="2" class="mr-1" />
              {{ $t('client.dashboard.setupAlertAction') }}
            </UiButton>
          </template>
        </UiAttentionCard>
      </UiScrollReveal>

      <!-- Domains expiring soon -->
      <UiScrollReveal v-if="showExpiring" :step="2">
        <UiAttentionCard :title="$t('client.dashboard.expiringSoonTitle')" :icon="Globe" :tone="UiTone.Warning" class="h-full" testid="dashboard-alert-expiring">
          {{ expiringDomains.length === 1
            ? $t('client.dashboard.expiringSoonSingle')
            : $t('client.dashboard.expiringSoonMultiple', { count: expiringDomains.length }) }}
          <template #action>
            <UiButton size="sm" variant="subtle" :to="CLIENT_DOMAINS_PATH" data-testid="dashboard-alert-expiring-action">
              <RefreshCw :size="12" :stroke-width="2" class="mr-1" />
              {{ $t('client.dashboard.expiringSoonRenew') }}
            </UiButton>
          </template>
        </UiAttentionCard>
      </UiScrollReveal>
    </UiBlock>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * What needs the reader, under the dashboard hero: unpaid invoices (with the total and the earliest due date, and a
 * brand button to the invoice list), services waiting for setup and domains close to expiry, each a card
 * with the one button that settles it, side by side, rising in as they come into view. Renders nothing when there is
 * nothing to flag.
 */
import { CLIENT_DOMAINS_PATH, CLIENT_INVOICES_PATH, CLIENT_SERVICES_PATH } from '~/constants/clientRoutes'
import { ArrowRight, CreditCard, Globe, Receipt, RefreshCw, Wrench } from 'lucide-vue-next'
import { useClientStore } from '~/stores/client'
import { useDashboardSummary } from '~/composables/useDashboardSummary'
import { formatCurrency } from '~/utils/formatCurrency'
import { formatDate } from '~/utils/formatDate'
import { UiTone } from '~/utils/ui/enums'

/** The lists behind the three cards, derived from the client store. */
const { servicesNeedingSetup, unpaidInvoices, expiringDomains } = useDashboardSummary()

/** Translator for the strings this file builds itself. */
const { t } = useI18n()
/** Client store: the signed-in person and their services, invoices, domains and tickets. */
const store = useClientStore()

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()

/** Whether the expiry card shows: it waits for the domains, so a half-loaded list never flashes a warning. */
const showExpiring = computed(() => !store.domainsLoading && expiringDomains.value.length > 0)

/** Title of the setup card, singular or plural. */
const setupTitle = computed(() => {
  const count = servicesNeedingSetup.value.length
  return count === 1
    ? t('client.dashboard.setupAlertSingle')
    : t('client.dashboard.setupAlertMultiple', { count })
})

/** Title of the unpaid card, singular or plural. */
const unpaidTitle = computed(() => {
  const count = unpaidInvoices.value.length
  return count === 1
    ? t('client.dashboard.unpaidSingle')
    : t('client.dashboard.unpaidMultiple', { count })
})

/** The unpaid invoice due first. */
const firstDue = computed(() => [...unpaidInvoices.value].sort((a, b) => a.dueDate.localeCompare(b.dueDate))[0] ?? null)


/** The line under the unpaid title: the amount and due date of the first one, then why it matters. */
const unpaidLine = computed(() => {
  const invoice = firstDue.value
  if (!invoice) {
    return t('client.dashboard.unpaidSubtitle')
  }
  const amount = formatCurrency(invoice.amountDue ?? invoice.total, { code: invoice.currency })
  return `#${invoice.id} · ${amount} · ${t('client.dashboard.due')} ${formatDate(invoice.dueDate)}. ${t('client.dashboard.unpaidSubtitle')}`
})
</script>
