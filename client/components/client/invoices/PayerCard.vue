<template>
  <UiCard v-if="visible" data-testid="invoice-payer">
    <UiStack gap="md">
      <UiStack direction="row" align="center" justify="between" wrap gap="sm">
        <UiHeading :level="2" size="subsection">{{ $t('checkout.payer.title') }}</UiHeading>
        <UiButton
          v-if="canEdit && recorded && !editing"
          variant="subtle"
          size="sm"
          data-testid="invoice-payer-edit"
          @click="startEdit"
        >
          <Pencil :size="14" :stroke-width="2" class="mr-1.5" />
          {{ $t('checkout.payer.edit') }}
        </UiButton>
      </UiStack>

      <UiAlert v-if="store.loadError" variant="error" data-testid="invoice-payer-load-error">{{ store.loadError }}</UiAlert>

      <template v-else>
        <UiText v-if="!recorded" size="sm" tone="muted" data-testid="invoice-payer-missing">
          {{ $t('checkout.payer.notRecorded') }}
        </UiText>

        <UiGrid v-if="recorded && !editing" :as="UiGridTag.Dl" cols="2" gap="sm" data-testid="invoice-payer-details">
          <UiDescriptionItem :label="$t('contactPerson.firstName')" :value="recorded.firstName" value-class="break-words" />
          <UiDescriptionItem :label="$t('contactPerson.lastName')" :value="recorded.lastName" value-class="break-words" />
          <UiDescriptionItem :label="$t('contactPerson.email')" :value="recorded.email" value-class="break-all" />
          <UiDescriptionItem :label="$t('contactPerson.phone')" :value="recorded.phone ?? ''" />
        </UiGrid>

        <UiForm v-if="formOpen" :error="store.saveError" spacing="sm" data-testid="invoice-payer-form" @submit="submit">
          <ClientContactPersonFields
            :model-value="person"
            :errors="personErrors(store.fieldErrors, 'payer')"
            :disabled="store.saving"
            testid="invoice-payer-fields"
            @update:model-value="draft = $event"
          />
          <template #actions>
            <UiButton v-if="recorded" variant="subtle" type="button" data-testid="invoice-payer-cancel" @click="cancelEdit">
              <X :size="14" :stroke-width="2" class="mr-1.5" />
              {{ $t('common.cancel') }}
            </UiButton>
            <UiButton variant="primary" type="submit" :loading="store.saving" data-testid="invoice-payer-save">
              <Save v-if="!store.saving" :size="14" :stroke-width="2" class="mr-1.5" />
              {{ $t('common.save') }}
            </UiButton>
          </template>
        </UiForm>
      </template>
    </UiStack>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * PayerCard: who pays the order behind an invoice, and the form that changes it.
 *
 * Hidden when the invoice bills no order. With no payer recorded the form is open and starts from
 * the signed-in account. Changing needs the "place new orders" permission; the API repeats the
 * check. A failed read is said on the card and leaves the rest of the invoice page as it is.
 */
import { computed, onMounted, ref } from 'vue'
import { Pencil, Save, X } from 'lucide-vue-next'
import ClientContactPersonFields from '~/components/client/ContactPersonFields.vue'
import { useClientStore } from '~/stores/client'
import { useInvoicePayerStore } from '~/stores/invoicepayer'
import type { ContactPerson } from '~/types/contactperson'
import { Permission } from '~/types/permission'
import { personErrors, personFromProfile } from '~/utils/contactPerson'
import { UiGridTag } from '~/utils/ui/enums'

/** Props of PayerCard. */
interface Props {
  /** The id of the invoice. */
  invoiceId: string
}

/** The props of the component. */
const props = defineProps<Props>()

/** The payer of the invoice. */
const store = useInvoicePayerStore()

/** The signed-in account and what it may do. */
const clientStore = useClientStore()

/** What was typed; null while the starting person is shown. */
const draft = ref<ContactPerson | null>(null)

/** Whether a recorded payer is being edited. */
const editing = ref(false)

/** The recorded payer; null when none is. */
const recorded = computed(() => store.info?.payer ?? null)

/** Whether the card is on screen: the read failed, or the invoice bills an order. */
const visible = computed(() => !!store.loadError || (store.info !== null && store.info.orderId !== null))

/** Whether the signed-in person may change the payer. */
const canEdit = computed(() => clientStore.mayDo(Permission.PlaceNewOrders))

/** Whether the form is on screen. */
const formOpen = computed(() => canEdit.value && (editing.value || !recorded.value))

/** The person in the form: what was typed, else the recorded payer, else the account's own details. */
const person = computed(() => draft.value ?? recorded.value ?? personFromProfile(clientStore.user))

/** Opens the form on the recorded payer. */
const startEdit = (): void => {
  draft.value = null
  store.clearRefusal()
  editing.value = true
}

/** Closes the form without saving and drops its refusal. */
const cancelEdit = (): void => {
  draft.value = null
  store.clearRefusal()
  editing.value = false
}

/** Saves the person in the form and closes it. */
const submit = async (): Promise<void> => {
  if (await store.save(props.invoiceId, person.value)) {
    editing.value = false
    draft.value = null
  }
}

onMounted(async () => {
  await Promise.all([store.load(props.invoiceId), clientStore.fetchUser()])
})
</script>
