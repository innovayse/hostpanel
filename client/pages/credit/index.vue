<template>
  <UiStack gap="lg" data-testid="client-credit">
    <UiPageHeroBand
      :title="$t('client.credit.title')"
      :description="$t('client.credit.subtitle')"
      :eyebrow="$t('rdPages.credit.eyebrow')"
      :icon="Wallet"
    />

    <!-- Not a customer account: the same explanation every customer-only page gives, checked before the failure branch. -->
    <ClientNoProfileNotice v-if="!store.loading && client.clientProfileMissing" />

    <UiErrorPanel
      v-else-if="store.error"
      :message="store.error"
      retryable
      :loading="store.loading"
      testid="credit-error"
      @retry="store.load(store.requestedPage)"
    />

    <template v-else>
      <ClientCreditBalanceCard :credit="store.credit" :loading="store.loading && !store.credit" class="animate-rise" />

      <!-- What this page of the history shows at a glance: money in, money out, and how many movements in all. -->
      <UiBlock v-if="store.credit" class="grid grid-cols-2 gap-3 lg:grid-cols-3" data-testid="credit-metrics">
        <UiHeroMetric
          :label="$t('rdPages.credit.added')"
          :value="added"
          :format="money"
          :icon="ArrowDownLeft"
          :tone="UiTone.Success"
          :hint="$t('rdPages.credit.onThisPage')"
          testid="credit-metric-added"
        />
        <UiHeroMetric
          :label="$t('rdPages.credit.spent')"
          :value="spent"
          :format="money"
          :icon="ArrowUpRight"
          :tone="UiTone.Warning"
          :hint="$t('rdPages.credit.onThisPage')"
          testid="credit-metric-spent"
        />
        <UiHeroMetric
          :label="$t('rdPages.credit.movements')"
          :value="store.credit.entries.totalCount"
          :icon="History"
          :tone="UiTone.Primary"
          class="col-span-2 lg:col-span-1"
          testid="credit-metric-movements"
        />
      </UiBlock>

      <template v-if="store.credit">
        <ClientCreditHistoryTable :entries="store.credit.entries.items" :currency="store.credit.currency" />
        <UiPagination
          v-if="store.credit.entries.totalPages > 1"
          :model-value="store.page"
          :total-pages="store.credit.entries.totalPages"
          :per-page="CREDIT_PAGE_SIZE"
          :page-sizes="[CREDIT_PAGE_SIZE]"
          @update:model-value="store.load"
        />
      </template>
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Credit: a hero, the client's balance with the button to add funds, three figures of the history
 * page on screen (added, spent, movements in all), and the history of every movement of the
 * balance, a page at a time.
 *
 * Everything shown is the backend's: the balance, the currency and each line's signed change and resulting balance. Movements older
 * than the history are not listed; the balance stays right regardless. Loading and failure states come from the credit store.
 */
import { ArrowDownLeft, ArrowUpRight, History, Wallet } from 'lucide-vue-next'
import { useClientStore } from '~/stores/client'
import { CREDIT_PAGE_SIZE, useCreditStore } from '~/stores/credit'
import { formatCurrency } from '~/utils/formatCurrency'
import { UiTone } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

usePortalTitle('client.credit.title')

/** The credit store that owns the credit and its loading and failure state. */
const store = useCreditStore()

/** The client store, which knows whether the identity is a customer account at all. */
const client = useClientStore()

await useAsyncData('client-credit', () => store.load(1))

/** The history lines on screen. */
const entries = computed(() => store.credit?.entries.items ?? [])

/** The money added on the page of history shown. */
const added = computed(() => entries.value.reduce((sum, entry) => (entry.change > 0 ? sum + entry.change : sum), 0))

/** The money taken off on the page of history shown, as a positive amount. */
const spent = computed(() => entries.value.reduce((sum, entry) => (entry.change < 0 ? sum - entry.change : sum), 0))

/**
 * Formats an amount in the credit's currency.
 *
 * @param value - The amount.
 * @returns The formatted amount.
 */
const money = (value: number): string => formatCurrency(value, { code: store.credit?.currency })
</script>
