
<template>
  <UiForm :error="shownError" spacing="md" :data-testid="`service-certificate-${mode}-form`" @submit="submit">
    <UiTextarea
      v-model="csr"
      :label="$t('client.services.certificate.form.csr')"
      :placeholder="$t('client.services.certificate.form.csrPlaceholder')"
      :hint="$t('client.services.certificate.form.csrHint')"
      :rows="8"
      :max-length="MAX_CSR_LENGTH"
      testid="service-certificate-csr"
      required
    />

    <UiTextarea
      v-if="showNames"
      v-model="namesText"
      :label="$t('client.services.certificate.form.sans')"
      :placeholder="$t('client.services.certificate.form.sansPlaceholder')"
      :hint="namesHint"
      :rows="3"
      testid="service-certificate-sans"
    />

    <UiSelect
      v-model="dcvMethod"
      :label="$t('client.services.certificate.form.dcv')"
      :options="dcvOptions"
      :placeholder="$t('client.services.certificate.form.dcvPlaceholder')"
      :hint="$t('client.services.certificate.form.dcvHint')"
      testid="service-certificate-dcv"
      required
    />
    <UiText v-if="wildcardInUse" size="xs" tone="muted" data-testid="service-certificate-http-unavailable">
      {{ $t('client.services.certificate.form.httpUnavailable') }}
    </UiText>

    <UiInput
      v-if="dcvMethod === CertificateDcvMethod.Email"
      v-model="approverEmail"
      type="email"
      :label="$t('client.services.certificate.form.approver')"
      :placeholder="$t('client.services.certificate.form.approverPlaceholder')"
      autocomplete="off"
      testid="service-certificate-approver"
      required
    />

    <UiStack v-if="askApproverPerName" gap="sm" data-testid="service-certificate-approvers">
      <UiText size="xs" tone="muted">{{ $t('client.services.certificate.form.approverPerNameHint') }}</UiText>
      <UiInput
        v-for="name in names"
        :key="name"
        v-model="approversByName[name]"
        type="email"
        :label="$t('client.services.certificate.form.approverFor', { name })"
        :placeholder="$t('client.services.certificate.form.approverPlaceholder')"
        autocomplete="off"
        :testid="`service-certificate-approver-${name}`"
      />
    </UiStack>

    <fieldset v-if="askOrganization" class="min-w-0 rounded-xl border border-border p-4" data-testid="service-certificate-organization">
      <legend class="px-2 text-sm font-semibold text-text-primary">{{ $t('client.services.certificate.form.org.legend') }}</legend>
      <UiGrid cols="2" gap="md">
        <UiInput v-model="org.organizationName" :label="$t('client.services.certificate.form.org.name')" :placeholder="$t('client.services.certificate.form.org.namePlaceholder')" autocomplete="organization" testid="service-certificate-org-name" required />
        <UiInput v-model="org.addressLine" :label="$t('client.services.certificate.form.org.address')" :placeholder="$t('client.services.certificate.form.org.addressPlaceholder')" autocomplete="street-address" testid="service-certificate-org-address" required />
        <UiInput v-model="org.city" :label="$t('client.services.certificate.form.org.city')" :placeholder="$t('client.services.certificate.form.org.cityPlaceholder')" autocomplete="address-level2" testid="service-certificate-org-city" required />
        <UiInput v-model="org.region" :label="$t('client.services.certificate.form.org.region')" :placeholder="$t('client.services.certificate.form.org.regionPlaceholder')" autocomplete="address-level1" testid="service-certificate-org-region" />
        <UiInput v-model="org.postalCode" :label="$t('client.services.certificate.form.org.postalCode')" :placeholder="$t('client.services.certificate.form.org.postalCodePlaceholder')" autocomplete="postal-code" testid="service-certificate-org-postal" />
        <UiInput
          v-model="org.countryCode"
          :label="$t('client.services.certificate.form.org.country')"
          :placeholder="$t('client.services.certificate.form.org.countryPlaceholder')"
          :hint="$t('client.services.certificate.form.org.countryHint')"
          autocomplete="country"
          testid="service-certificate-org-country"
          required
        />
        <UiInput v-model="org.phone" type="tel" :label="$t('client.services.certificate.form.org.phone')" :placeholder="$t('client.services.certificate.form.org.phonePlaceholder')" autocomplete="tel" testid="service-certificate-org-phone" required />
        <UiInput
          v-model="org.organizationDivision"
          :label="$t('client.services.certificate.form.org.division')"
          :placeholder="$t('client.services.certificate.form.org.divisionPlaceholder')"
          autocomplete="off"
          testid="service-certificate-org-division"
        />
        <UiInput v-model="org.givenName" :label="$t('client.services.certificate.form.org.givenName')" :placeholder="$t('client.services.certificate.form.org.givenNamePlaceholder')" autocomplete="given-name" testid="service-certificate-org-given-name" required />
        <UiInput v-model="org.familyName" :label="$t('client.services.certificate.form.org.familyName')" :placeholder="$t('client.services.certificate.form.org.familyNamePlaceholder')" autocomplete="family-name" testid="service-certificate-org-family-name" required />
        <UiInput v-model="org.contactEmail" type="email" :label="$t('client.services.certificate.form.org.contactEmail')" :placeholder="$t('client.services.certificate.form.org.contactEmailPlaceholder')" autocomplete="email" testid="service-certificate-org-contact-email" required />
        <UiInput v-model="org.contactPhone" type="tel" :label="$t('client.services.certificate.form.org.contactPhone')" :placeholder="$t('client.services.certificate.form.org.contactPhonePlaceholder')" autocomplete="tel" testid="service-certificate-org-contact-phone" required />
      </UiGrid>
    </fieldset>

    <template #actions>
      <UiButton variant="primary" type="submit" :loading="submitting" data-testid="service-certificate-submit">
        {{ mode === 'order' ? $t('client.services.certificate.form.submitOrder') : $t('client.services.certificate.form.submitReissue') }}
      </UiButton>
    </template>
  </UiForm>
</template>

<script setup lang="ts">
/**
 * ServiceCertificateForm. The form that orders a certificate (the CSR, the additional names, the proof of control and,
 * for an Organization or Extended product, the organisation) or reissues an issued one (the same without the
 * organisation). With the e-mail proof each additional name may have its own approver mailbox; a name left empty uses the
 * shared one. Only a CSR is asked for: a paste that holds a private key is refused here and never leaves the
 * browser. The wildcard names rule out the file proof, which is then not offered. The backend re-validates everything;
 * the checks here are for instant feedback. The request itself belongs to the panel, which receives the filled order.
 */
import { computed, reactive, ref, watch } from 'vue'
import {
  CertificateDcvMethod,
  type CertificateOrder,
  type CertificateOrganization,
  type CertificateProduct
} from '~/types/servicecertificate'
import { allowedDcvMethods, csrRefusal, needsOrganization, parseNames } from '~/utils/certificate'

/** Longest CSR the field accepts; a CSR is a few kilobytes at most. */
const MAX_CSR_LENGTH = 16384

/** Two letters, as the country code is sent. */
const COUNTRY_CODE = /^[A-Za-z]{2}$/

/** Props of ServiceCertificateForm. */
interface Props {
  /** Whether the form orders the certificate or reissues it. */
  mode: 'order' | 'reissue'
  /** The certificate product; null when it is no longer offered. */
  product: CertificateProduct | null
  /** Whether the request is on its way. */
  submitting?: boolean
  /** The API's sentence when the last request was refused; empty for none. */
  error?: string
}

/** The props of the component. */
const props = withDefaults(defineProps<Props>(), { submitting: false, error: '' })

/** Emits of ServiceCertificateForm. */
const emit = defineEmits<{
  /** The form is filled and passed the browser-side checks. */
  submit: [order: CertificateOrder]
}>()

/** Translates a key into the active locale. */
const { t } = useI18n()

/** The pasted CSR. */
const csr = ref('')

/** The additional names as typed, one per line. */
const namesText = ref('')

/** The chosen proof of control. */
const dcvMethod = ref<string>(CertificateDcvMethod.Email)

/** The mailbox the confirmation goes to. */
const approverEmail = ref('')

/** The mailbox per additional name, as typed; an empty one means the shared mailbox. */
const approversByName = reactive<Record<string, string>>({})

/** The browser-side refusal of the last attempt, as a key under `localError`; empty for none. */
const localError = ref('')

/** The organisation fields as typed. */
const org = reactive({
  organizationName: '',
  addressLine: '',
  city: '',
  region: '',
  postalCode: '',
  countryCode: '',
  phone: '',
  organizationDivision: '',
  givenName: '',
  familyName: '',
  contactEmail: '',
  contactPhone: ''
})

/** The additional names typed. */
const names = computed(() => parseNames(namesText.value))

/** Whether the field for additional names is shown: a product that takes none has no use for it. */
const showNames = computed(() => !props.product || props.product.maxSans > 0)

/** Whether a mailbox may be given per additional name: the e-mail proof with names to cover. */
const askApproverPerName = computed(() => dcvMethod.value === CertificateDcvMethod.Email && showNames.value && names.value.length > 0)

/** Whether the product asks for the organisation; only the order carries it. */
const askOrganization = computed(() => props.mode === 'order' && needsOrganization(props.product?.validationLevel))

/** Whether a wildcard is in play, from the product or from a typed name. */
const wildcardInUse = computed(() => !allowedDcvMethods(props.product?.coverage, names.value).includes(CertificateDcvMethod.Http))

/** The proofs of control the reader may choose. */
const dcvOptions = computed(() =>
  allowedDcvMethods(props.product?.coverage, names.value).map(method => ({
    value: method,
    label: t(`client.services.certificate.form.dcvMethod.${method}`)
  })))

/** The hint under the names field, with the limit of the product when it has one. */
const namesHint = computed(() => props.product
  ? t('client.services.certificate.form.sansHint', { max: props.product.maxSans })
  : t('client.services.certificate.form.sansHintNoLimit'))

/** The line above the form: a browser-side refusal first, else the API's sentence. */
const shownError = computed(() => localError.value ? t(`client.services.certificate.localError.${localError.value}`) : props.error)

// A file proof cannot cover a wildcard: when one appears, the choice moves to the e-mail proof.
watch(wildcardInUse, (inUse) => {
  if (inUse && dcvMethod.value === CertificateDcvMethod.Http) {
    dcvMethod.value = CertificateDcvMethod.Email
  }
})

/**
 * Reads the mailboxes typed per additional name, for the names still listed.
 *
 * @returns The mailbox per name, or null when none was typed.
 */
const approversBody = (): Record<string, string> | null => {
  if (!askApproverPerName.value) {
    return null
  }
  const entries = names.value
    .map(name => [name, (approversByName[name] ?? '').trim()] as const)
    .filter(([, address]) => address !== '')
  return entries.length > 0 ? Object.fromEntries(entries) : null
}

/**
 * Reads the organisation fields into the body the backend takes.
 *
 * @returns The organisation, with the optional fields null when empty.
 */
const organizationBody = (): CertificateOrganization => ({
  organizationName: org.organizationName.trim(),
  addressLine: org.addressLine.trim(),
  city: org.city.trim(),
  region: org.region.trim() || null,
  postalCode: org.postalCode.trim() || null,
  countryCode: org.countryCode.trim().toUpperCase(),
  phone: org.phone.trim(),
  contactName: `${org.givenName.trim()} ${org.familyName.trim()}`.trim(),
  givenName: org.givenName.trim(),
  familyName: org.familyName.trim(),
  organizationDivision: org.organizationDivision.trim() || null,
  contactEmail: org.contactEmail.trim(),
  contactPhone: org.contactPhone.trim()
})

/**
 * Finds why the form cannot be sent yet.
 *
 * @returns A key under `localError`, or an empty string when the form may be sent.
 */
const findLocalError = (): string => {
  const refusal = csrRefusal(csr.value)
  if (refusal) {
    return refusal
  }
  if (props.product && names.value.length > props.product.maxSans) {
    return 'tooManyNames'
  }
  if (dcvMethod.value === CertificateDcvMethod.Email && approverEmail.value.trim() === '') {
    return 'approverRequired'
  }
  if (askOrganization.value) {
    const body = organizationBody()
    const required = [body.organizationName, body.addressLine, body.city, body.phone, body.givenName, body.familyName, body.contactEmail, body.contactPhone]
    if (required.some(value => value === '')) {
      return 'organizationRequired'
    }
    if (!COUNTRY_CODE.test(body.countryCode)) {
      return 'countryInvalid'
    }
  }
  return ''
}

/**
 * Checks the form and hands the filled order to the panel. A refused form is not sent.
 */
const submit = (): void => {
  localError.value = findLocalError()
  if (localError.value) {
    return
  }
  emit('submit', {
    csrPem: csr.value.trim(),
    sans: showNames.value ? names.value : [],
    dcvMethod: dcvMethod.value as CertificateDcvMethod,
    approverEmail: dcvMethod.value === CertificateDcvMethod.Email ? approverEmail.value.trim() : null,
    approverEmails: approversBody(),
    organization: askOrganization.value ? organizationBody() : null
  })
}
</script>
