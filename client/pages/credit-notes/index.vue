<template>
  <UiStack gap="lg" data-testid="client-credit-notes">
    <UiPageHeroBand
      :title="$t('client.creditNotes.title')"
      :description="$t('client.creditNotes.subtitle')"
      :eyebrow="$t('rdPages.creditNotes.eyebrow')"
      :icon="FileMinus"
    >
      <UiHeroMetric
        :label="$t('rdPages.creditNotes.issued')"
        :value="store.notes.length"
        :icon="FileMinus"
        :tone="UiTone.Primary"
        :loading="store.loading"
        testid="credit-notes-metric-total"
      />
      <UiHeroMetric
        :label="$t('rdPages.creditNotes.applied')"
        :value="countOf(ClientCreditNoteStatus.Applied)"
        :icon="CheckCircle2"
        :tone="UiTone.Success"
        :loading="store.loading"
        testid="credit-notes-metric-applied"
      />
      <UiHeroMetric
        :label="$t('rdPages.creditNotes.refunded')"
        :value="refundedValue"
        :format="refundedFormat"
        :icon="Undo2"
        :tone="UiTone.Info"
        :loading="store.loading"
        testid="credit-notes-metric-refunded"
      />
      <UiHeroMetric
        :label="$t('rdPages.creditNotes.voided')"
        :value="countOf(ClientCreditNoteStatus.Voided)"
        :icon="Ban"
        :tone="UiTone.Default"
        :loading="store.loading"
        testid="credit-notes-metric-voided"
      />
    </UiPageHeroBand>

    <UiAlert variant="info" data-testid="credit-notes-explain">{{ $t('client.creditNotes.explain') }}</UiAlert>

    <!-- Not a customer account: the same explanation every customer-only page gives, checked before the failure branch. -->
    <ClientNoProfileNotice v-if="!store.loading && client.clientProfileMissing" />

    <UiErrorPanel
      v-else-if="store.error"
      :message="store.error"
      retryable
      :loading="store.loading"
      testid="credit-notes-error"
      @retry="store.load()"
    />

    <template v-else>
      <UiAlert v-if="store.downloadError" variant="error" data-testid="credit-notes-download-error">{{ store.downloadError }}</UiAlert>
      <UiRowsSkeleton v-if="store.loading && !store.notes.length" testid="credit-notes-loading" />
      <ClientCreditnotesTable v-else :notes="store.notes" :loading="false" @download="store.downloadPdf" @print="store.printPdf" />
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Credit notes: a hero with the headline figures (issued, applied, refunded, voided), then the documents issued to the client
 * that reverse part of an invoice they already paid, each downloadable or printable as a PDF.
 *
 * A credit note is not invoice credit (the balance the client spends on an invoice, on the Credit page). Only the caller's own notes
 * are listed: the backend takes the client from the session. Loading, empty and failure states come from the credit notes store.
 */
import { Ban, CheckCircle2, FileMinus, Undo2 } from 'lucide-vue-next'
import { useClientStore } from '~/stores/client'
import { useCreditNotesStore } from '~/stores/creditnotes'
import { ClientCreditNoteStatus } from '~/types/clientcreditnote'
import { formatCurrency } from '~/utils/formatCurrency'
import { UiTone } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

usePortalTitle('client.creditNotes.title')

/** The store that owns the notes and their loading and failure state. */
const store = useCreditNotesStore()

/** The client store, which knows whether the identity is a customer account at all. */
const client = useClientStore()

await useAsyncData('client-credit-notes', () => store.load())

/**
 * How many notes are in a state.
 *
 * @param status - The state to count.
 * @returns The number of notes in it.
 */
const countOf = (status: ClientCreditNoteStatus): number => store.notes.filter((note) => note.status === status).length

/** The notes that still count (not voided). */
const live = computed(() => store.notes.filter((note) => note.status !== ClientCreditNoteStatus.Voided))

/** The one currency every live note is in, or null when they are in several or there are none. */
const currency = computed<string | null>(() => {
  const codes = new Set(live.value.map((note) => note.currency))
  return codes.size === 1 ? [...codes][0] ?? null : null
})

/** The value credited back in one currency, or the number of live notes when the currencies differ. */
const refundedValue = computed(() => (currency.value === null
  ? live.value.length
  : live.value.reduce((sum, note) => sum + note.total, 0)))

/** How the refunded figure is written: money when it is an amount, a count otherwise. */
const refundedFormat = computed(() => {
  const code = currency.value
  return code === null ? undefined : (value: number): string => formatCurrency(value, { code })
})
</script>
