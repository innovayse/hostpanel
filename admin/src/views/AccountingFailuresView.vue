<script setup lang="ts">
/**
 * Failed accounting deliveries: the billing events the accounting plugin could not take over, newest first, narrowed by
 * a search over the plugin id and paged by the server. Each row names the plugin, the event, the document it is about
 * (a link to the invoice or the credit note while it exists), how often it was tried and the last error. A row carries
 * a Retry action, confirmed first; the outcome (success, or the API's own sentence) shows as a toast and the list
 * reloads. The search text and the page live in the address (`useListQuery`). A refused load shows the sentence with a
 * Retry.
 */
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import UiDataTable from '@/components/ui/UiDataTable.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiErrorState from '@/components/ui/UiErrorState.vue'
import UiLink from '@/components/ui/UiLink.vue'
import UiListToolbar from '@/components/ui/UiListToolbar.vue'
import UiPageHeader from '@/components/ui/UiPageHeader.vue'
import UiRowActions from '@/components/ui/UiRowActions.vue'
import UiSchemaTableHead from '@/components/ui/UiSchemaTableHead.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiTableBody from '@/components/ui/UiTableBody.vue'
import UiTableCell from '@/components/ui/UiTableCell.vue'
import UiTableRow from '@/components/ui/UiTableRow.vue'
import UiText from '@/components/ui/UiText.vue'
import schema from '@/views/AccountingFailuresView.schema'
import { useListQuery } from '@/composables/useListQuery'
import { useOutcomeToast } from '@/composables/useOutcomeToast'
import { EMPTY_VALUE, formatDateTime } from '@/lib/format'
import { Icon } from '@/lib/icons'
import { ownValue } from '@/lib/ownLookup'
import { creditNotePath, invoicePath } from '@/lib/routes'
import { schemaHeader } from '@/lib/schemaHeader'
import { useAccountingEventsStore } from '@/stores/accountingEvents'
import type { FailedAccountingEvent } from '@/types/accountingevent'
import { UiButtonVariant } from '@/utils/ui/button'
import { UiDialogVariant } from '@/utils/ui/dialog'
import type { UiMenuAction } from '@/utils/ui/menu'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'

const { t } = useI18n()

/** The failed deliveries store: owns the list, the load state and the retry. */
const store = useAccountingEventsStore()

/** The search text and the page of the list, kept in the address. */
const { search, appliedSearch, page, setPage, loadOnChange } = useListQuery([])

/** The event whose retry the operator is asked to confirm; null while no prompt is open. */
const pending = ref<FailedAccountingEvent | null>(null)

/** True while a retry is being sent. */
const retrying = ref(false)

/** The outcome toast of a retry. */
const feedback = useOutcomeToast()

/** The confirmation sentence, naming the plugin whose delivery is retried. */
const confirmMessage = computed<string>(() =>
  t('billing.accountingFailures.confirmRetryMessage', { plugin: pending.value?.pluginId ?? '' }),
)

/**
 * Loads the page of failed deliveries the address names with the search it holds.
 *
 * @returns Promise that resolves when the page is loaded.
 */
const load = (): Promise<void> => store.fetchPage(page.value, appliedSearch.value)

// Every change of the search or the page loads the list the address names.
loadOnChange(load)

/** Locale key of the sentence for each last error code this panel knows. */
const ERROR_LABEL_KEYS: Readonly<Record<string, string>> = {
  'ACCOUNTING_PLUGIN_FAILED': 'billing.accountingFailures.error.ACCOUNTING_PLUGIN_FAILED',
  'ACCOUNTING_PLUGIN_TIMED_OUT': 'billing.accountingFailures.error.ACCOUNTING_PLUGIN_TIMED_OUT',
  'ACCOUNTING_ATTEMPT_ABANDONED': 'billing.accountingFailures.error.ACCOUNTING_ATTEMPT_ABANDONED',
  'ACCOUNTING_DOCUMENT_UNAVAILABLE': 'billing.accountingFailures.error.ACCOUNTING_DOCUMENT_UNAVAILABLE',
}

/** Locale key of the name of each event kind this panel knows. */
const KIND_LABEL_KEYS: Readonly<Record<string, string>> = {
  'InvoiceIssued': 'billing.accountingFailures.kindLabel.InvoiceIssued',
  'InvoiceUpdated': 'billing.accountingFailures.kindLabel.InvoiceUpdated',
  'InvoicePaid': 'billing.accountingFailures.kindLabel.InvoicePaid',
  'InvoiceVoided': 'billing.accountingFailures.kindLabel.InvoiceVoided',
  'PaymentRecorded': 'billing.accountingFailures.kindLabel.PaymentRecorded',
  'PaymentReversed': 'billing.accountingFailures.kindLabel.PaymentReversed',
  'Refunded': 'billing.accountingFailures.kindLabel.Refunded',
  'CreditNoteIssued': 'billing.accountingFailures.kindLabel.CreditNoteIssued',
  'CreditNoteVoided': 'billing.accountingFailures.kindLabel.CreditNoteVoided',
  'CreditNoteApplied': 'billing.accountingFailures.kindLabel.CreditNoteApplied',
}

/**
 * Gives the label of a last error code.
 *
 * @param code - The code the event ended with, null when none was recorded.
 * @returns The localized sentence, the bare code for one this panel does not know, a dash for none.
 */
const errorLabel = (code: string | null): string => {
  if (code === null) {
    return EMPTY_VALUE
  }
  const key = ownValue(ERROR_LABEL_KEYS, code)
  return key === undefined ? code : t(key)
}

/**
 * Gives the label of an event kind.
 *
 * @param kind - The kind the event carries.
 * @returns The localized name, the bare kind for one this panel does not know.
 */
const kindLabel = (kind: string): string => {
  const key = ownValue(KIND_LABEL_KEYS, kind)
  return key === undefined ? kind : t(key)
}

/**
 * The row actions of a failed delivery: retry.
 *
 * @param event - The row.
 * @returns The action list passed to UiRowActions.
 */
const eventActions = (event: FailedAccountingEvent): UiMenuAction[] => [
  {
    label: t('shared.retry'),
    icon: Icon.Refresh,
    testid: `billing-accounting-failures-retry-${event.id}`,
    /**
     * Asks for confirmation before the delivery is retried.
     *
     * @returns Nothing.
     */
    onSelect: (): void => {
      pending.value = event
    },
  },
]

/** Closes the confirmation prompt; ignored while the retry is being sent. */
const dismiss = (): void => {
  if (!retrying.value) {
    pending.value = null
  }
}

/**
 * Sends the confirmed retry, toasts the outcome and reloads the list.
 *
 * @returns Resolves when the request has settled.
 */
const retry = async (): Promise<void> => {
  /** The event the operator confirmed. */
  const event = pending.value
  if (event === null) {
    return
  }
  retrying.value = true
  /** True when the API accepted the retry. */
  const ok = await store.retry(event.id)
  retrying.value = false
  pending.value = null
  if (ok) {
    feedback.show(t('billing.accountingFailures.retried'), false)
  } else {
    feedback.show(store.retryError ?? t('errors.noAnswer'), true)
  }
  // An accepted retry leaves the list, and a refusal (gone, or no longer retryable) means the list is stale.
  await load()
}
</script>

<template>
  <UiStack data-testid="billing-accounting-failures-view">
    <UiPageHeader v-bind="schemaHeader(schema, t)" />

    <UiListToolbar
      v-model:search="search"
      search-testid="billing-accounting-failures-search"
      :search-placeholder="t('billing.accountingFailures.searchPlaceholder')"
    />

    <UiErrorState
      v-if="store.error"
      :message="store.error"
      :loading="store.loading"
      testid="billing-accounting-failures-error"
      @retry="load"
    />

    <UiDataTable
      :empty-text="t('billing.accountingFailures.empty')"
      :loading="store.loading && store.events.length === 0"
      :empty="!store.loading && !store.error && store.events.length === 0"
      :page="page"
      :total="store.totalCount"
      :page-size="store.pageSize"
      pagination-testid="billing-accounting-failures-pagination"
      data-testid="billing-accounting-failures-table"
      @update:page="setPage"
    >
      <UiSchemaTableHead :columns="schema.table.columns" />
      <UiTableBody>
        <UiTableRow v-for="event in store.events" :key="event.id" hoverable>
          <UiTableCell muted>{{ formatDateTime(event.createdAt) }}</UiTableCell>
          <UiTableCell>{{ event.pluginId }}</UiTableCell>
          <UiTableCell>{{ kindLabel(event.kind) }}</UiTableCell>
          <UiTableCell>
            <template v-if="event.invoiceId !== null || event.creditNoteId !== null">
              <UiText v-if="event.documentDeleted" :tone="UiTextTone.Secondary" :size="UiTextSize.Sm">
                {{ t('billing.accountingFailures.documentDeleted', { id: event.invoiceId ?? event.creditNoteId }) }}
              </UiText>
              <UiLink
                v-else-if="event.invoiceId !== null"
                :to="invoicePath(event.invoiceId)"
                :variant="UiButtonVariant.Link"
                :data-testid="`billing-accounting-failures-invoice-${event.id}`"
              >
                #{{ event.invoiceId }}
              </UiLink>
              <UiLink
                v-else-if="event.creditNoteId !== null"
                :to="creditNotePath(event.creditNoteId)"
                :variant="UiButtonVariant.Link"
                :data-testid="`billing-accounting-failures-credit-note-${event.id}`"
              >
                {{ t('billing.accountingFailures.creditNoteId', { id: event.creditNoteId }) }}
              </UiLink>
            </template>
            <template v-else>{{ EMPTY_VALUE }}</template>
          </UiTableCell>
          <UiTableCell numeric muted>{{ event.attempts }}</UiTableCell>
          <UiTableCell>
            <UiText :tone="UiTextTone.Danger">{{ errorLabel(event.lastErrorCode) }}</UiText>
          </UiTableCell>
          <UiTableCell actions>
            <UiRowActions :actions="eventActions(event)" :testid="`billing-accounting-failures-actions-${event.id}`" />
          </UiTableCell>
        </UiTableRow>
      </UiTableBody>
    </UiDataTable>

    <UiDialog
      :open="pending !== null"
      :variant="UiDialogVariant.Confirm"
      :title="t('billing.accountingFailures.confirmRetryTitle')"
      :message="confirmMessage"
      :confirm-label="t('shared.retry')"
      :loading="retrying"
      @confirm="retry"
      @close="dismiss"
    />
  </UiStack>
</template>
