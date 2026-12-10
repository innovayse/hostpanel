<template>
  <UiStack gap="lg" class="max-w-3xl" data-testid="client-credit-add">
    <UiPageHeroBand
      :title="$t('client.credit.add.title')"
      :description="$t('client.credit.add.subtitle')"
      :eyebrow="$t('rdPages.credit.eyebrow')"
      :icon="Wallet"
      :back-to="CLIENT_CREDIT_PATH"
      :back-label="$t('client.credit.add.back')"
      back-testid="credit-add-back"
    >
      <UiHeroMetric
        v-if="store.credit"
        :label="$t('client.credit.balance')"
        :value="store.credit.balance"
        :format="money"
        :icon="Wallet"
        :tone="UiTone.Primary"
        class="col-span-2"
        testid="credit-add-metric-balance"
      />
    </UiPageHeroBand>

    <UiErrorPanel
      v-if="store.error"
      :message="store.error"
      retryable
      :loading="store.loading"
      testid="credit-add-load-error"
      @retry="store.load(1)"
    />

    <UiSkeleton v-else-if="!store.credit" shape="block" class="h-48 !rounded-panel" data-testid="credit-add-loading" />

    <ClientCreditAddFundsForm
      v-else
      :minimum="store.credit.topUpMinimum"
      :maximum="store.credit.topUpMaximum"
      :currency="store.credit.currency"
      :busy="store.topUpBusy"
      :error="store.topUpError"
      class="animate-rise [animation-delay:120ms]"
      @submit="addFunds"
    />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Add funds: a hero with the current balance, then the form where the client chooses an amount inside the admin's limits; the
 * top-up invoice is raised, and the client is sent to pay it on the ordinary invoice payment page (a bank transfer or an
 * installed gateway). The balance rises when that invoice is paid, not before, and the page says so.
 */
import { Wallet } from 'lucide-vue-next'
import { CLIENT_CREDIT_PATH, clientInvoicePayPath } from '~/constants/clientRoutes'
import { useCreditStore } from '~/stores/credit'
import { formatCurrency } from '~/utils/formatCurrency'
import { UiTone } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

/** Prefixes a path with the active locale. */
const localePath = useLocalePath()

/** The credit store: the limits to hold the amount to, and the creation of the top-up invoice. */
const store = useCreditStore()

await useAsyncData('client-credit-add', () => store.load(1))

/**
 * Formats an amount in the client's billing currency.
 *
 * @param value - The amount.
 * @returns The formatted amount.
 */
const money = (value: number): string => formatCurrency(value, { code: store.credit?.currency })

/**
 * Raises the top-up invoice for the chosen amount and sends the client to pay it.
 *
 * @param amount - The amount the client chose.
 * @returns Resolves once the client has been sent on, or the refusal is on screen.
 */
const addFunds = async (amount: number): Promise<void> => {
  const invoiceId = await store.createTopUp(amount)
  if (invoiceId !== null) {
    await navigateTo(localePath(clientInvoicePayPath(invoiceId)))
  }
}
</script>
