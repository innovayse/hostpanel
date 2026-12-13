<template>
  <ClientDashboardListCard
    :title="$t('client.dashboard.myDomains')"
    :loading="store.domainsLoading"
    :empty="!store.domains.length"
    :empty-icon="Globe"
    :empty-text="$t('client.dashboard.noDomains')"
    empty-testid="dashboard-domains-empty"
    :rows="2"
    testid="dashboard-domains"
  >
    <template #action>
      <NuxtLink
        :to="localePath(CLIENT_DOMAINS_PATH)"
        class="group inline-flex items-center gap-1 text-[13px] font-semibold text-rd-accent"
        data-testid="dashboard-domains-all"
      >
        {{ $t('client.dashboard.viewAll') }}
        <ArrowRight :size="14" :stroke-width="2" class="transition-transform duration-200 group-hover:translate-x-0.5" aria-hidden="true" />
      </NuxtLink>
    </template>

    <template #empty-action>
      <NuxtLink :to="localePath(SITE_DOMAINS_PATH)" class="rd-chip" data-testid="dashboard-domains-search">
        <Search :size="15" :stroke-width="1.9" aria-hidden="true" />
        {{ $t('client.domains.searchDomains') }}
      </NuxtLink>
    </template>

    <ClientDashboardListRow
      v-for="domain in store.domains.slice(0, 4)"
      :key="domain.id"
      :to="clientDomainPath(domain.id)"
      :testid="`dashboard-domain-${domain.id}`"
    >
      <UiBlock as="span" class="flex min-w-0 items-center gap-3">
        <UiBlock as="span" class="grid h-8 w-8 shrink-0 place-items-center rounded-[9px] bg-rd-accent-soft text-rd-accent transition-transform duration-200 group-hover:scale-110" aria-hidden="true">
          <Globe :size="15" :stroke-width="2" />
        </UiBlock>
        <UiBlock as="span" class="min-w-0">
          <b class="block truncate font-mono text-[13px] font-semibold text-rd-text group-hover:text-rd-accent">{{ domain.name }}</b>
          <UiBlock as="span" class="block text-xs text-rd-faint">{{ domainDateLabel(domain) }}</UiBlock>
        </UiBlock>
      </UiBlock>
      <ClientStatusBadge :status="domain.status" class="flex-shrink-0" />
    </ClientDashboardListRow>
  </ClientDashboardListCard>
</template>

<script setup lang="ts">
/**
 * The dashboard's "My Domains" card in the redesigned look: the first four domains in a monospace line with their most
 * relevant date and status, each opening the domain; shimmering rows while loading, and a domain search as the first step
 * when there is none.
 */
import { CLIENT_DOMAINS_PATH, clientDomainPath } from '~/constants/clientRoutes'
import { ArrowRight, Globe, Search } from 'lucide-vue-next'
import { useClientStore } from '~/stores/client'
import type { ClientDomain } from '~/types/clientdomain'
import { EMPTY_DATE, formatDate } from '~/utils/formatDate'
import { SITE_DOMAINS_PATH } from '~/constants/siteRoutes'

/** Translator for the strings this file builds itself. */
const { t } = useI18n()
/** Client store: the signed-in person and their services, invoices, domains and tickets. */
const store = useClientStore()

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()

/**
 * The one date worth showing for a domain in the summary list, with its own label.
 *
 * Expiry first, then next-due, then registration: the row has space for one, and that is the
 * order in which a customer needs it. `formatDate` treats both zero-date sentinels as absent,
 * so a field that carries one falls through to the next candidate here.
 *
 * @param domain - The domain row being rendered.
 * @returns The labelled date, or the em dash when the domain carries none.
 */
const domainDateLabel = (domain: ClientDomain): string => {
  const candidates: Array<[string, string | null | undefined]> = [
    ['client.dashboard.exp', domain.expiresAt],
    ['client.dashboard.due', domain.nextDueDate],
    ['client.dashboard.reg', domain.registeredAt]
  ]

  for (const [key, value] of candidates) {
    const formatted = formatDate(value)
    if (formatted !== EMPTY_DATE) {
      return `${t(key)} ${formatted}`
    }
  }

  return EMPTY_DATE
}
</script>
