<template>
  <UiCard padding="none" :class="['relative overflow-hidden', !compact && 'rounded-panel']" data-testid="credit-balance-card">
    <!-- A brand wash and a slow glow behind the figure, so the balance reads as the page's headline. -->
    <UiDecor class="inset-0 bg-gradient-to-br from-rd-accent/10 via-transparent to-rd-primary/10" />
    <UiDecor class="-right-20 -top-24 h-64 w-64 rounded-full bg-rd-accent/20 blur-3xl animate-float-particle motion-reduce:animate-none" />
    <UiStack gap="md" :class="['relative', compact ? 'p-4 sm:p-5' : 'p-4 sm:p-6 lg:p-8']">
      <UiStack direction="row" justify="between" align="center" wrap gap="md">
        <UiStack direction="row" align="center" gap="md" class="min-w-0">
          <UiTile :icon="Wallet" :size="compact ? 'lg' : 'xl'" class="rounded-card bg-gradient-brand text-on-brand shadow-glow-primary" />
          <UiStack gap="none" class="min-w-0">
            <UiText size="sm" tone="muted">{{ $t('client.credit.balance') }}</UiText>
            <UiSkeleton v-if="loading" shape="block" class="mt-1 h-9 w-40" data-testid="credit-balance-loading" />
            <UiHeading
              v-else
              :level="2"
              :size="compact ? 'section' : 'title'"
              class="font-display tabular-nums tracking-tight"
              data-testid="credit-balance"
            >
              {{ amount }}
            </UiHeading>
          </UiStack>
        </UiStack>
        <UiStack direction="row" gap="sm" align="center">
          <UiButton v-if="compact" :to="CLIENT_CREDIT_PATH" variant="subtle" size="sm" :hint="$t('client.credit.view')" data-testid="credit-view">
            {{ $t('common.view') }}
          </UiButton>
          <UiButton
            variant="primary"
            :to="CLIENT_CREDIT_ADD_PATH"
            size="sm"
            class="shadow-glow-primary transition duration-base ease-out hover:-translate-y-0.5"
            data-testid="credit-add-funds"
          >
            <Plus :size="14" :stroke-width="2" class="mr-1.5" />
            {{ $t('client.credit.addFunds') }}
          </UiButton>
        </UiStack>
      </UiStack>
      <UiText v-if="!compact" size="sm" tone="muted" class="max-w-[75ch]" data-testid="credit-balance-note">{{ $t('client.credit.balanceNote') }}</UiText>
    </UiStack>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * BalanceCard: the client's credit balance with the way to add funds, on a brand-washed card
 * with a soft glow, the figure in the display face.
 *
 * The balance is shown in the client's billing currency, as the backend sent it. The compact form is the dashboard widget:
 * the same figure and button, plus a link to the credit page where the history is.
 */
import { computed } from 'vue'
import { Plus, Wallet } from 'lucide-vue-next'
import { CLIENT_CREDIT_ADD_PATH, CLIENT_CREDIT_PATH } from '~/constants/clientRoutes'
import type { ClientCredit } from '~/types/clientcredit'
import { formatCurrency } from '~/utils/formatCurrency'

/** Props of BalanceCard. */
interface Props {
  /** The client's credit; null until it is read or when it could not be. */
  credit: ClientCredit | null
  /** Whether the credit is still being read. */
  loading?: boolean
  /** The dashboard widget form: a link to the credit page, no explanation. */
  compact?: boolean
}

/** The props of the component. */
const props = withDefaults(defineProps<Props>(), { loading: false, compact: false })

/** The balance as the card shows it; a balance that is not known yet reads as zero. */
const amount = computed<string>(() =>
  formatCurrency(props.credit?.balance ?? 0, { code: props.credit?.currency }))
</script>
