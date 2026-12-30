<template>
  <UiStack gap="lg" class="mx-auto w-full max-w-3xl">
    <UiBackLink :to="CLIENT_DOMAINS_PATH" :label="$t('client.domains.backTo')" testid="transfer-back" />

    <UiCard v-if="success" class="relative overflow-hidden animate-rise" data-testid="transfer-success">
      <UiDecor class="-top-24 left-1/2 h-56 w-56 -translate-x-1/2 rounded-full bg-rd-ok/20 blur-3xl" />
      <UiEmptyState :icon="CheckCircle" :title="$t('client.domainTransfer.successTitle')" :description="$t('client.domainTransfer.successDesc')">
        <UiStack direction="row" gap="sm" justify="center" wrap>
          <UiButton variant="primary" :to="localePath(clientInvoicePath(success.invoiceId))" class="shadow-glow-primary" data-testid="transfer-pay-invoice">
            <CreditCard :size="16" :stroke-width="2" class="mr-2" />
            {{ $t('common.pay') }}
          </UiButton>
          <UiButton :to="localePath(CLIENT_DOMAINS_PATH)" variant="subtle" data-testid="transfer-view-domains">
            <Globe :size="16" :stroke-width="2" class="mr-2" />
            {{ $t('client.domainTransfer.viewDomains') }}
          </UiButton>
        </UiStack>
      </UiEmptyState>
    </UiCard>

    <template v-else>
      <UiHeroFrame>
        <UiStack direction="row" align="center" gap="md">
          <UiTile :icon="ArrowLeftRight" size="xl" class="rounded-card bg-gradient-brand text-on-brand shadow-glow-primary" />
          <UiStack gap="none" class="min-w-0">
            <UiHeading :level="1" size="section" class="font-display tracking-tight">{{ $t('client.domainTransfer.title') }}</UiHeading>
            <UiText size="sm" tone="muted">{{ $t('client.domainTransfer.subtitle') }}</UiText>
          </UiStack>
        </UiStack>

        <!-- The three steps of a transfer, so the reader knows what happens after they submit. -->
        <UiGrid :as="UiGridTag.Ol" cols="3" gap="sm" class="mt-6 border-t border-rd-line pt-5" data-testid="transfer-steps">
          <UiStack v-for="(step, index) in steps" :key="step.key" :as="UiStackTag.Li" direction="row" align="start" gap="sm" :class="riseClass(index)">
            <UiBlock as="span" class="grid h-7 w-7 shrink-0 place-items-center rounded-full bg-rd-accent/12 text-xs font-bold text-rd-accent-ink">{{ index + 1 }}</UiBlock>
            <UiBlock as="span" class="min-w-0">
              <UiBlock as="span" class="block text-sm font-semibold text-rd-text">{{ step.title }}</UiBlock>
              <UiBlock as="span" class="block text-xs text-rd-muted">{{ step.text }}</UiBlock>
            </UiBlock>
          </UiStack>
        </UiGrid>
      </UiHeroFrame>

      <UiCard class="animate-rise [animation-delay:120ms]">
        <UiAlert variant="info" :icon-size="16" class="mb-5">{{ $t('client.domainTransfer.infoNote') }}</UiAlert>

        <UiForm data-testid="domain-transfer-form" :error="formError" spacing="sm" @submit="submit">
          <UiGrid cols="2" gap="md">
            <UiInput
              v-model="form.domain"
              :label="$t('client.domainTransfer.domainLabel')"
              :placeholder="$t('client.domainTransfer.domainPlaceholder')"
              :disabled="submitting"
              size="sm"
              testid="transfer-domain"
            />

            <UiInput
              v-model="form.eppcode"
              :label="$t('client.domainTransfer.eppLabel')"
              :placeholder="$t('client.domainTransfer.eppPlaceholder')"
              :disabled="submitting"
              size="sm"
              testid="transfer-epp"
            />
          </UiGrid>

          <DomainFieldsForm
            v-model="form.extendedAttributes"
            :fields="fields"
            :errors="domainsStore.transferFieldErrors"
            :disabled="submitting"
            testid="transfer-fields"
          />

          <UiGrid cols="2" gap="md">
            <UiSelect
              :model-value="form.years"
              :label="$t('client.domainTransfer.periodLabel')"
              :placeholder="$t('client.domainTransfer.periodPlaceholder')"
              :options="periodOptions"
              size="sm"
              testid="transfer-period"
              @update:model-value="form.years = Number($event)"
            />

            <UiSkeleton v-if="pmLoading" shape="block" class="h-10 self-end" />
            <UiSelect
              v-else-if="paymentOptions.length"
              v-model="form.paymentmethod"
              :label="$t('client.domainTransfer.paymentLabel')"
              :placeholder="$t('client.domainTransfer.paymentPlaceholder')"
              :options="paymentOptions"
              size="sm"
              testid="transfer-payment"
            />
            <UiText v-else size="xs" tone="subtle" class="self-end" data-testid="transfer-no-payment">{{ $t('client.domainTransfer.noPaymentMethods') }}</UiText>
          </UiGrid>

          <CheckoutPayerBlock
            v-model:selection="payerSelection"
            :account="payerAccount"
            :completable="!profileLoading"
            :errors="personErrors(domainsStore.transferFieldErrors, 'payer')"
            :disabled="submitting"
            testid="transfer-payer"
          />

          <CheckoutDomainContactsBlock
            v-model:selection="domainContactsSelection"
            :owner="domainContactsOwner"
            :errors="domainsStore.transferFieldErrors"
            :disabled="submitting"
            testid="transfer-domain-contacts"
          />

          <template #actions>
            <UiButton
              variant="primary"
              type="submit"
              :loading="submitting"
              :disabled="!form.domain || !form.paymentmethod || profileLoading"
              class="shadow-glow-primary"
              data-testid="transfer-submit"
            >
              <ArrowLeftRight v-if="!submitting" :size="14" :stroke-width="2" class="mr-1.5" />
              {{ $t('client.domainTransfer.submit') }}
            </UiButton>
          </template>
        </UiForm>

        <UiText size="xs" tone="subtle" class="mt-4 text-center">{{ $t('client.domainTransfer.note') }}</UiText>
      </UiCard>
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Domain transfer: a hero naming the three steps of a transfer, then the form that orders the
 * transfer of a domain in (name, EPP code, period, payment method) and, once the order is placed,
 * a link to its invoice. The order, its in-flight flag and the API's refusal belong to the domains
 * store.
 *
 * The form keeps a short column (a width cap, an allowed exception: form fields are intrinsically
 * narrow, so this is not page layout; the page width itself comes from the shared container).
 */
import { watchDebounced } from '@vueuse/core'
import CheckoutDomainContactsBlock from '~/components/checkout/DomainContactsBlock.vue'
import CheckoutPayerBlock from '~/components/checkout/PayerBlock.vue'
import DomainFieldsForm from '~/components/domains/DomainFieldsForm.vue'
import { riseClass } from '~/utils/ui/rowMotion'
import { CLIENT_DOMAINS_PATH, clientInvoicePath } from '~/constants/clientRoutes'
import { ArrowLeftRight, CheckCircle, CreditCard, Globe } from 'lucide-vue-next'
import { useAuthStore } from '~/stores/auth'
import { useDomainsStore } from '~/stores/domains'
import type { ClientUser } from '~/types/clientuser'
import type { DomainField } from '~/types/domainfield'
import type { DomainRolesSelection } from '~/types/domainrolesselection'
import { PayerChoice } from '~/types/payerchoice'
import type { PayerSelection } from '~/types/payerselection'
import { personErrors, personFromProfile } from '~/utils/contactPerson'
import { emptyDomainRolesSelection, orderDomainContacts } from '~/utils/orderDomainContacts'
import { emptyPayerSelection, payerOf } from '~/utils/payer'
import { DomainFieldOperation } from '~/types/domainfieldoperation'
import { attributesFor, holderOf } from '~/utils/domainFields'
import { toPaymentMethodOptions } from '~/utils/paymentMethodOptions'
import { buildYearOptions } from '~/utils/yearOptions'
import { UiGridTag, UiStackTag } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

/** Translates a key into the active locale. */
const { t } = useI18n()

/** Keeps the page language on the way to the invoice and the domains list. */
const localePath = useLocalePath()
/** The current route; its params name the record shown. */
const route = useRoute()

usePortalTitle('client.domainTransfer.title')

/** The form fields; the domain and EPP code may arrive in the query from the domain search. */
const form = reactive({
  domain: (route.query.domain as string) || '',
  eppcode: (route.query.eppcode as string) || '',
  years: 1,
  paymentmethod: '',
  /** The registry's extra values by field key, as typed. */
  extendedAttributes: {} as Record<string, string>,
})

/** The three steps of a transfer, shown in the hero. */
const steps = computed(() => [
  { key: 'code', title: t('rdPages.transfer.step1Title'), text: t('rdPages.transfer.step1Text') },
  { key: 'pay', title: t('rdPages.transfer.step2Title'), text: t('rdPages.transfer.step2Text') },
  { key: 'done', title: t('rdPages.transfer.step3Title'), text: t('rdPages.transfer.step3Text') },
])

/** The signed-in account, whose company decides the kind of registrant. */
const { user } = storeToRefs(useAuthStore())

/** The extra fields the registrar plugin asks for the domain typed so far; empty until they are read. */
const fields = ref<DomainField[]>([])

/** How long typing in the domain field settles before the fields are read, in milliseconds. */
const FIELDS_DEBOUNCE_MS = 400

/**
 * Reads the extra fields for the typed domain and keeps the values of the fields that still apply.
 *
 * @returns Resolves when the fields are read.
 */
const loadFields = async (): Promise<void> => {
  const name = form.domain.trim()
  fields.value = name.includes('.')
    ? await domainsStore.loadDomainFields(name, DomainFieldOperation.Transfer, holderOf(user.value?.companyName))
    : []
  form.extendedAttributes = attributesFor(fields.value, form.extendedAttributes)
}

/** The domains store; reset so a previous order's result does not linger. */
const domainsStore = useDomainsStore()
domainsStore.reset()

watchDebounced(() => form.domain, loadFields, { debounce: FIELDS_DEBOUNCE_MS, immediate: true })

/** Who pays the transfer. */
const payerSelection = ref<PayerSelection>(emptyPayerSelection())

/** Who holds the roles of the transferred domain. */
const domainContactsSelection = ref<DomainRolesSelection>(emptyDomainRolesSelection())

/** The account's profile the payer starts from; null until read. */
const profile = ref<ClientUser | null>(null)

/** Whether the profile is still being read; nothing is ordered until it has been. */
const profileLoading = ref(true)

/** The account owner's details. */
const payerAccount = computed(() => personFromProfile(profile.value))

/** The account owner with the details they completed in the payer block, who holds every role nobody is named for. */
const domainContactsOwner = computed(() => payerOf({ ...payerSelection.value, choice: PayerChoice.Self }, payerAccount.value))

onMounted(async () => {
  profile.value = await domainsStore.loadPrimaryProfile()
  profileLoading.value = false
})

/** Whether the order request is in flight. */
const submitting = computed(() => domainsStore.transferSaving)

/** The order a successful transfer raised; null until then. */
const success = computed(() => domainsStore.transferResult)

/** The sentence for a refused order (owned by the store). */
const formError = computed(() => domainsStore.transferError)

/** The period choices. */
const periodOptions = computed(() => buildYearOptions(t('client.domainTransfer.year'), t('client.domainTransfer.years')))

// Payment methods, read through the domains store.
/** Loading flag of the data this page reads. */
const { pending: pmLoading } = await useAsyncData('domain-transfer-payment-methods', () => domainsStore.loadPaymentMethods())

/** The saved payment methods as select options. */
const paymentOptions = computed(() => toPaymentMethodOptions(domainsStore.paymentMethods))

// Pre-select the first payment method.
watch(paymentOptions, (options) => {
  const [first] = options
  if (first && !form.paymentmethod) {
    form.paymentmethod = first.value
  }
}, { immediate: true })

/**
 * Places the transfer order through the store. The API validates the values and explains a
 * refusal, which is rendered from the store's `transferError`.
 *
 * @returns Resolves when the attempt has ended.
 */
const submit = async (): Promise<void> => {
  // Enter submits the form even while the button is disabled.
  if (profileLoading.value) {
    return
  }
  await domainsStore.placeTransfer({
    ...form,
    extendedAttributes: attributesFor(fields.value, form.extendedAttributes),
    payer: payerOf(payerSelection.value, payerAccount.value),
    domainContacts: orderDomainContacts(domainContactsSelection.value, domainContactsOwner.value),
  })
}
</script>
