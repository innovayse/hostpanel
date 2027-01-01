<script setup lang="ts">
/**
 * One credit note: its number, state, invoice, client and reason, its lines and totals, the PDF download and, for a note that
 * stands, the button that voids it.
 *
 * Voiding asks first, in the app's own dialog, for a reason. A note paid out as a gateway refund cannot be voided, because the
 * refund cannot be taken back, so its button is replaced by that sentence. A voided note keeps its number and stays on record. The
 * outcome of an action shows above the note. Reads and writes `stores/creditNotes`. The header, the cards and the lines table come
 * from `CreditNoteDetailView.schema`; while the note is read they draw as the skeleton of that schema.
 */
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { useI18n } from 'vue-i18n'
import CreditNoteStatusBadge from '@/components/billing/CreditNoteStatusBadge.vue'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiDetailCards from '@/components/ui/UiDetailCards.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiErrorState from '@/components/ui/UiErrorState.vue'
import UiField from '@/components/ui/UiField.vue'
import UiLink from '@/components/ui/UiLink.vue'
import UiPageHeader from '@/components/ui/UiPageHeader.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiDataTable from '@/components/ui/UiDataTable.vue'
import UiTableBody from '@/components/ui/UiTableBody.vue'
import UiTableCell from '@/components/ui/UiTableCell.vue'
import UiSchemaTableHead from '@/components/ui/UiSchemaTableHead.vue'
import UiTableRow from '@/components/ui/UiTableRow.vue'
import UiTableTotals from '@/components/ui/UiTableTotals.vue'
import type { UiTotalRow } from '@/components/ui/UiTableTotals.vue'
import UiText from '@/components/ui/UiText.vue'
import UiTextarea from '@/components/ui/UiTextarea.vue'
import { useOutcomeToast } from '@/composables/useOutcomeToast'
import { usePageCrumbs } from '@/composables/usePageCrumbs'
import { formatDateTime } from '@/lib/format'
import { formatPlainAmount } from '@/lib/money'
import { clientPath, invoicePath } from '@/lib/routes'
import { useCreditNotesStore } from '@/stores/creditNotes'
import { CreditNoteMethod, CreditNoteStatus } from '@/types/creditnote'
import { UiButtonVariant } from '@/utils/ui/button'
import { saveBlob } from '@/utils/saveBlob'
import { UiDialogVariant } from '@/utils/ui/dialog'
import { UiGap } from '@/utils/ui/layout'
import { UiTone } from '@/utils/ui/tone'
import schema from '@/views/CreditNoteDetailView.schema'
import { UiActionKind } from '@/utils/ui/actions'
import { headerAction } from '@/utils/ui/actionBar'
import type { UiHeaderAction } from '@/utils/ui/actionBar'

const { t } = useI18n()

/** Builds the trail the header draws above the title: Billing, Credit notes, the credit note. */
const { crumbs } = usePageCrumbs()

/** The header actions, each with its icon; on a phone only the primary one stays a button. */
const headerActions = computed<UiHeaderAction[]>(() => [
  headerAction(UiActionKind.Download, { label: t('shared.pdf'), title: t('billing.actions.downloadPdf'), variant: UiButtonVariant.Secondary, testid: 'billing-credit-note-download', disabled: note.value === null, onSelect: downloadPdf }),
  ...(canVoid.value ? [headerAction(UiActionKind.Remove, { label: t('billing.creditNotes.voidButton'), variant: UiButtonVariant.Danger, testid: 'billing-credit-note-void', onSelect: askVoid })] : []),
])

/** Current route, source of the credit note id. */
const route = useRoute()

/** Store holding the note on screen. */
const store = useCreditNotesStore()

/** Longest reason the API accepts, mirrored here so the field stops typing at the limit. */
const REASON_MAX_LENGTH = 500

/** Credit note id from the route. */
const noteId = computed<string>(() => route.params.id as string)

/** The note on screen; null until loaded. */
const note = computed(() => store.detail?.note ?? null)

/** The credit note's heading and the last step of its trail; absent while the note is being read. */
const noteTitle = computed<string | undefined>(() => (note.value === null ? undefined : t('billing.creditNotes.detailTitle', { number: note.value.number ?? `#${note.value.id}` })))

/** The lines on screen. */
const items = computed(() => store.detail?.items ?? [])

/** The cards of the facts: the schema's cards without the lines card, which is a table of its own below them. */
const detailColumns = schema.columns.map((column) => column.filter((card) => card.key !== 'items'))

/** The columns of the lines table, taken from the schema's lines card: the one source of their captions, widths and alignment. */
const itemColumns = schema.columns.flat().find((card) => card.key === 'items')?.table?.columns ?? []

/** The totals under the lines: sub-total, tax at the note's rate and the total credited. */
const totalRows = computed<UiTotalRow[]>(() => {
  if (note.value === null) {
    return []
  }
  const { currency } = note.value
  return [
    { key: 'subtotal', label: t('billing.creditNotes.subTotal'), value: formatPlainAmount(note.value.subTotal, currency) },
    { key: 'tax', label: t('billing.creditNotes.taxAt', { rate: note.value.taxRate }), value: formatPlainAmount(note.value.tax, currency) },
    { key: 'total', label: t('billing.creditNotes.total'), value: formatPlainAmount(note.value.total, currency), strong: true, testid: 'billing-credit-note-total' },
  ]
})

/** The sentence of the last refused load, shown with Retry; null when the note loaded. */
const loadError = ref<string | null>(null)

/** The outcome line of the last action. */
const feedback = useOutcomeToast()

/** True while the void prompt is open. */
const voiding = ref(false)

/** The reason typed in the void prompt. */
const voidReason = ref('')

/** Sentence under the reason field when the prompt was confirmed without one. */
const voidReasonError = ref('')

/** True while the void request is in flight. */
const saving = ref(false)

/** True while the gateway has accepted the refund of a note but not paid it out; the panel applies or voids the note itself. */
const refundPending = computed<boolean>(() => note.value?.method === CreditNoteMethod.GatewayRefund && note.value.status === CreditNoteStatus.Issued)

/** True when a gateway refund note was paid out, which can never be voided. */
const refundPaidOut = computed<boolean>(() => note.value?.method === CreditNoteMethod.GatewayRefund && note.value.status === CreditNoteStatus.Applied)

/** True when the note stands and can be voided. */
const canVoid = computed<boolean>(() => note.value !== null && !refundPaidOut.value && !refundPending.value && (note.value.status === CreditNoteStatus.Issued || note.value.status === CreditNoteStatus.Applied))

/** Loads the note and records whether the load was refused. */
const load = async (): Promise<void> => {
  await store.fetchDetail(noteId.value)
  loadError.value = store.error
}

/** Downloads the note's PDF and saves it; a refusal is toasted with the API's own sentence. */
const downloadPdf = async (): Promise<void> => {
  const file = await store.downloadPdf(noteId.value)
  if (file === null) {
    feedback.show(store.error ?? t('errors.noAnswer'), true)
    return
  }
  saveBlob(file.blob, file.fileName ?? `credit-note-${noteId.value}.pdf`)
}

/** Opens the void prompt with an empty reason. */
const askVoid = (): void => {
  voidReason.value = ''
  voidReasonError.value = ''
  voiding.value = true
}

/** Closes the void prompt; ignored while the request is in flight. */
const dismissVoid = (): void => {
  if (!saving.value) {
    voiding.value = false
  }
}

/** Voids the note with the typed reason; an empty reason stays in the prompt with a sentence under the field. */
const confirmVoid = async (): Promise<void> => {
  if (voidReason.value.trim() === '') {
    voidReasonError.value = t('billing.creditNotes.voidReasonRequired')
    return
  }
  saving.value = true
  const voided = await store.voidNote(noteId.value, voidReason.value.trim())
  saving.value = false
  voiding.value = false
  feedback.show(voided ? t('billing.creditNotes.voided') : (store.error ?? t('errors.noAnswer')), !voided)
}

onMounted(load)
</script>

<template>
  <UiStack data-testid="billing-credit-note-view">
    <UiErrorState v-if="loadError !== null" :message="loadError" :loading="store.loading" testid="billing-credit-note-error" @retry="load" />

    <template v-else>
      <UiPageHeader :actions="headerActions"
        :title="noteTitle"
        :crumbs="crumbs(noteTitle)"
        :subtitle="note?.reason"
        :loading="note === null"
        :subtitle-loading="note === null"
      >
      </UiPageHeader>

      <UiAlert v-if="refundPending" :variant="UiTone.Info" data-testid="billing-credit-note-refund-pending">
        {{ t('billing.creditNotes.refundPending') }}
      </UiAlert>

      <UiAlert v-if="refundPaidOut" :variant="UiTone.Info" data-testid="billing-credit-note-refund-blocked">
        {{ t('billing.creditNotes.voidRefundBlocked') }}
      </UiAlert>

      <UiDetailCards :columns="detailColumns" :loading="note === null">
        <template #card-details>
          <UiStack v-if="note !== null" :gap="UiGap.Sm">
            <UiText data-testid="billing-credit-note-status"><CreditNoteStatusBadge :status="note.status" /></UiText>
            <UiText>
              {{ t('billing.creditNotes.invoice') }}:
              <UiLink :to="invoicePath(note.invoiceId)" :variant="UiButtonVariant.Link" data-testid="billing-credit-note-invoice">#{{ note.invoiceId }}</UiLink>
            </UiText>
            <UiText>
              {{ t('billing.creditNotes.client') }}:
              <UiLink :to="clientPath(note.clientId)" :variant="UiButtonVariant.Link">{{ note.clientName }}</UiLink>
            </UiText>
            <UiText>{{ t('billing.creditNotes.methodLabel') }}: {{ t(`billing.creditNotes.method.${note.method}`) }}</UiText>
            <UiText v-if="note.refundReference">{{ t('billing.creditNotes.refundReference') }}: {{ note.refundReference }}</UiText>
            <UiText data-testid="billing-credit-note-reason">{{ t('billing.creditNotes.reason') }}: {{ note.reason }}</UiText>
            <UiText>{{ t('billing.creditNotes.issuedAt') }}: {{ formatDateTime(note.issuedAt) }}</UiText>
            <UiText v-if="note.voidedAt" data-testid="billing-credit-note-voided">
              {{ t('billing.creditNotes.voidedAt') }}: {{ formatDateTime(note.voidedAt) }}
              <template v-if="note.voidReason">, {{ t('billing.creditNotes.voidReason') }}: {{ note.voidReason }}</template>
            </UiText>
          </UiStack>
        </template>
      </UiDetailCards>

      <UiDataTable
        :empty-text="t('billing.creditNotes.empty')"
        :loading="note === null"
        :empty="note !== null && items.length === 0"
        data-testid="billing-credit-note-items"
      >
        <UiSchemaTableHead :columns="itemColumns" />
        <UiTableBody>
          <template v-if="note !== null">
            <UiTableRow v-for="item in items" :key="item.id">
              <UiTableCell>{{ item.description }}</UiTableCell>
              <UiTableCell numeric>{{ item.quantity }}</UiTableCell>
              <UiTableCell numeric>{{ formatPlainAmount(item.unitPrice, note.currency) }}</UiTableCell>
              <UiTableCell numeric>{{ formatPlainAmount(item.amount, note.currency) }}</UiTableCell>
            </UiTableRow>
          </template>
        </UiTableBody>
        <UiTableTotals v-if="note !== null" :rows="totalRows" />
      </UiDataTable>
    </template>

    <UiDialog
      v-if="voiding && note !== null"
      :variant="UiDialogVariant.Confirm"
      :title="t('billing.creditNotes.voidTitle')"
      :message="t('billing.creditNotes.voidMessage', { number: note.number ?? `#${note.id}` })"
      :confirm-label="t('billing.creditNotes.voidButton')"
      :loading="saving"
      :tone="UiTone.Danger"
      data-testid="billing-credit-note-void-dialog"
      @confirm="confirmVoid"
      @close="dismissVoid"
    >
      <UiField
        :label="t('billing.creditNotes.voidReasonLabel')"
        :error="voidReasonError"
        required
        error-testid="billing-credit-note-void-reason-error"
      >
        <template #default="{ id, invalid, describedby }">
          <UiTextarea
            :id="id"
            v-model="voidReason"
            rows="3"
            :maxlength="REASON_MAX_LENGTH"
            :invalid="invalid"
            :aria-describedby="describedby"
            :placeholder="t('billing.creditNotes.voidReasonPlaceholder')"
            data-testid="billing-credit-note-void-reason"
          />
        </template>
      </UiField>
    </UiDialog>
  </UiStack>
</template>
