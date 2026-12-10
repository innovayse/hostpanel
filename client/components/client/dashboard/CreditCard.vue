<template>
  <UiBlock v-if="!store.error" class="rd-card p-5" data-testid="dashboard-credit">
    <UiStack gap="xs" data-testid="credit-balance-card">
      <UiBlock class="flex items-center justify-between gap-3">
        <UiText :as="UiTextTag.H2" size="inherit" tone="inherit" class="rd-eyebrow">{{ $t('rdShell.dashboard.credit.title') }}</UiText>
        <NuxtLink
          :to="localePath(CLIENT_CREDIT_ADD_PATH)"
          class="group inline-flex items-center gap-1 text-[13px] font-semibold text-rd-accent"
          data-testid="credit-add-funds"
        >
          <Plus :size="14" :stroke-width="2.2" class="transition-transform duration-200 group-hover:rotate-90" aria-hidden="true" />
          {{ $t('client.credit.addFunds') }}
        </NuxtLink>
      </UiBlock>
      <UiSkeleton v-if="store.loading" shape="block" class="h-10 !w-44" data-testid="credit-balance-loading" />
      <UiText
        v-else
        :as="UiTextTag.P"
        size="inherit"
        tone="inherit"
        weight="bold"
        class="mt-1 font-display text-[32px] leading-none tracking-tight text-rd-text"
        data-testid="credit-balance"
      >
        <UiCountUp :value="balance" :format="money" />
      </UiText>
      <UiSparkline v-if="trend.length > 1" :points="trend" class="mt-3 h-11" />
      <UiText v-else-if="!store.loading" :as="UiTextTag.P" size="xs" tone="inherit" class="mt-2 text-rd-faint">{{ $t('rdShell.dashboard.credit.noHistory') }}</UiText>
      <NuxtLink
        :to="localePath(CLIENT_CREDIT_PATH)"
        class="mt-1 self-start text-xs text-rd-muted transition-colors hover:text-rd-text"
        data-testid="credit-view"
      >
        {{ $t('client.credit.view') }}
      </NuxtLink>
    </UiStack>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * The dashboard's balance widget: the balance as one large figure that counts up when seen, the link to add funds beside
 * the caption, a sparkline of the balance after each recent movement that draws itself in, and a quiet link to the
 * credit page, read when the card appears.
 *
 * A credit that cannot be read (an identity that is not a customer account, or a failed request) shows nothing at all: the
 * dashboard already explains those cases once, and a second error beside the first would only repeat it.
 */
import { computed, onMounted } from 'vue'
import { Plus } from 'lucide-vue-next'
import { CLIENT_CREDIT_ADD_PATH, CLIENT_CREDIT_PATH } from '~/constants/clientRoutes'
import { useCreditStore } from '~/stores/credit'
import { formatCurrency } from '~/utils/formatCurrency'
import { UiTextTag } from '~/utils/ui/enums'

/** The credit store: the balance shown in the widget. */
const store = useCreditStore()

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()

/** The balance as a number; a balance not known yet reads as zero. */
const balance = computed<number>(() => Number(store.credit?.balance ?? 0))

/** The balance after each movement on the first history page, oldest first, ending at today's balance. */
const trend = computed<number[]>(() => {
  const entries = store.credit?.entries?.items ?? []
  if (!entries.length) {
    return []
  }
  return [...entries].reverse().map(entry => Number(entry.balanceAfter)).concat(balance.value)
})

/**
 * Formats a (running) amount in the client's billing currency, as the backend sent it.
 *
 * @param value - The amount.
 * @returns The amount with its currency.
 */
const money = (value: number): string => formatCurrency(value, { code: store.credit?.currency })

onMounted(async () => {
  await store.load(1)
})
</script>
