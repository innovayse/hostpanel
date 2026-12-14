<template>
  <UiCard padding="none" class="overflow-hidden rounded-panel animate-rise [animation-delay:120ms]" data-testid="credit-history">
    <UiBlock class="border-b border-rd-line px-4 pt-4 sm:px-6 sm:pt-6">
      <UiCardHeader :title="$t('client.credit.history.title')" :icon="History" />
    </UiBlock>

    <UiTable
      flush
      scrollable
      :label="$t('client.credit.history.title')"
      :columns="5"
      :empty="entries.length === 0"
      :empty-text="$t('client.credit.history.empty')"
      :empty-description="$t('client.credit.history.emptyHint')"
      :empty-icon="History"
      data-testid="credit-history-table"
    >
      <template #head>
        <UiTableHead>
          <UiTableRow :hoverable="false">
            <UiTableTh>{{ $t('client.credit.history.colDate') }}</UiTableTh>
            <UiTableTh>{{ $t('client.credit.history.colType') }}</UiTableTh>
            <UiTableTh>{{ $t('client.credit.history.colInvoice') }}</UiTableTh>
            <UiTableTh align="right">{{ $t('client.credit.history.colChange') }}</UiTableTh>
            <UiTableTh align="right">{{ $t('client.credit.history.colBalance') }}</UiTableTh>
          </UiTableRow>
        </UiTableHead>
      </template>
      <UiTableBody>
        <UiTableRow
          v-for="(entry, index) in entries"
          :key="entry.id"
          group
          :to="entryPath(entry)"
          :class="riseClass(index)"
          :data-testid="`credit-entry-${entry.id}`"
        >
          <UiTableTd>
            <UiText :as="UiTextTag.Span" size="sm" :tone="UiTextTone.Subtle">{{ formatDateTime(entry.date) }}</UiText>
          </UiTableTd>
          <UiTableTd>
            <UiStack direction="row" align="center" gap="xs">
              <UiTile
                :icon="entry.change >= 0 ? ArrowDownLeft : ArrowUpRight"
                :tone="entry.change >= 0 ? UiTone.Success : UiTone.Warning"
                size="md"
                class="transition-transform duration-base ease-spring group-hover:scale-110"
              />
              <UiText :as="UiTextTag.Span" size="sm" :data-testid="`credit-entry-type-${entry.id}`">{{ $t(`client.credit.movement.${entry.movement}`) }}</UiText>
            </UiStack>
          </UiTableTd>
          <UiTableTd>
            <UiLink v-if="entry.invoiceId !== null" tone="primary" :to="clientInvoicePath(entry.invoiceId)" :data-testid="`credit-entry-invoice-${entry.id}`">
              #{{ entry.invoiceId }}
            </UiLink>
            <UiText v-else :as="UiTextTag.Span" size="sm" :tone="UiTextTone.Subtle">{{ EMPTY_DATE }}</UiText>
          </UiTableTd>
          <UiTableTd align="right">
            <UiText
              :as="UiTextTag.Span"
              size="sm"
              weight="semibold"
              :tone="entry.change >= 0 ? UiTextTone.Success : UiTextTone.Danger"
              class="tabular-nums"
              :data-testid="`credit-entry-change-${entry.id}`"
            >
              {{ signed(entry.change) }}
            </UiText>
          </UiTableTd>
          <UiTableTd align="right">
            <UiText :as="UiTextTag.Span" size="sm" class="tabular-nums" :data-testid="`credit-entry-balance-${entry.id}`">{{ money(entry.balanceAfter) }}</UiText>
          </UiTableTd>
        </UiTableRow>
      </UiTableBody>
    </UiTable>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * HistoryTable. The client's credit history: every movement of the balance with its type (a green tile for money in, an amber
 * one for money out), the invoice it concerned, the signed change and the balance it left, newest first as the backend sent it.
 * The rows rise in one after another.
 *
 * Nothing is computed here: the backend records the change and the balance after it, so the table only formats them.
 */
import { ArrowDownLeft, ArrowUpRight, History } from 'lucide-vue-next'
import { riseClass } from '~/utils/ui/rowMotion'
import { clientInvoicePath } from '~/constants/clientRoutes'
import type { ClientCreditEntry } from '~/types/clientcreditentry'
import { formatCurrency } from '~/utils/formatCurrency'
import { EMPTY_DATE, formatDateTime } from '~/utils/formatDate'
import { UiTextTag, UiTextTone, UiTone } from '~/utils/ui/enums'

/** Props of HistoryTable. */
interface Props {
  /** The page of history lines to show. */
  entries: ClientCreditEntry[]
  /** ISO 4217 code the amounts are in. */
  currency: string
}

/** The props of the component. */
const props = defineProps<Props>()

/** Prefixes a path with the active locale. */
const localePath = useLocalePath()

/**
 * The page a history line opens: the invoice it belongs to.
 *
 * @param entry - The history line.
 * @returns The invoice's path, or undefined for a line no invoice caused, which is then not a link.
 */
const entryPath = (entry: ClientCreditEntry): string | undefined =>
  entry.invoiceId === null ? undefined : localePath(clientInvoicePath(entry.invoiceId))

/**
 * Formats an amount in the credit's currency.
 *
 * @param amount - The amount.
 * @returns The formatted amount.
 */
const money = (amount: number): string => formatCurrency(amount, { code: props.currency })

/**
 * Formats a signed change, always with its sign so an addition and a deduction read apart.
 *
 * @param change - The signed change.
 * @returns The formatted change, led by a plus for an addition.
 */
const signed = (change: number): string => (change > 0 ? `+${money(change)}` : money(change))
</script>
