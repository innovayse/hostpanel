<template>
  <UiCard v-if="!notCertificate && (certificate || loadError)" data-testid="service-certificate">
    <UiCardHeader :title="$t('client.services.certificate.title')" :icon="ShieldCheck">
      <UiBadge v-if="certificate" :variant="STATUS_TONES[certificate.status]" rounded data-testid="service-certificate-status">
        {{ $t(`client.services.certificate.status.${certificate.status}`) }}
      </UiBadge>
    </UiCardHeader>

    <UiStack gap="lg">
      <UiStack v-if="loadError" gap="sm">
        <UiAlert variant="error" data-testid="service-certificate-load-error">{{ loadError }}</UiAlert>
        <UiButton variant="outline" size="sm" data-testid="service-certificate-retry" @click="load">
          {{ $t('common.retry') }}
        </UiButton>
      </UiStack>

      <template v-if="certificate">
        <UiGrid :as="UiGridTag.Dl" cols="2" gap="lg">
          <UiDescriptionItem
            v-if="certificate.product"
            :label="$t('client.services.certificate.product')"
            :value="certificate.product.name"
            data-testid="service-certificate-product"
          />
          <UiDescriptionItem v-if="certificate.product" :label="$t('client.services.certificate.validation')" data-testid="service-certificate-level">
            {{ $t(`client.services.certificate.level.${certificate.product.validationLevel}`) }}
          </UiDescriptionItem>
          <UiDescriptionItem v-if="certificate.product" :label="$t('client.services.certificate.coverageLabel')" data-testid="service-certificate-coverage">
            {{ $t(`client.services.certificate.coverage.${certificate.product.coverage}`) }}
          </UiDescriptionItem>
          <UiDescriptionItem
            v-if="certificate.termMonths > 0"
            :label="$t('client.services.certificate.term')"
            :value="$t('client.services.certificate.termMonths', { count: certificate.termMonths })"
          />
          <UiDescriptionItem
            v-if="certificate.commonName"
            :label="$t('client.services.certificate.commonName')"
            :value="certificate.commonName"
            value-class="font-mono text-xs break-all"
            data-testid="service-certificate-common-name"
          />
          <UiDescriptionItem v-if="certificate.sans.length > 0" :label="$t('client.services.certificate.names')" data-testid="service-certificate-sans-list">
            <UiList list-style="bare" class="space-y-0.5 font-mono text-xs break-all">
              <UiListItem v-for="name in certificate.sans" :key="name" class="font-mono text-xs">{{ name }}</UiListItem>
            </UiList>
          </UiDescriptionItem>
          <UiDescriptionItem
            v-if="certificate.organizationName"
            :label="$t('client.services.certificate.organization')"
            :value="certificate.organizationName"
          />
          <template v-if="holdsIssued">
            <UiDescriptionItem
              :label="$t('client.services.certificate.validFrom')"
              :value="formatDate(certificate.notBefore, locale)"
              data-testid="service-certificate-not-before"
            />
            <UiDescriptionItem
              :label="$t('client.services.certificate.validTo')"
              :value="formatDate(certificate.notAfter, locale)"
              data-testid="service-certificate-not-after"
            />
            <UiDescriptionItem
              v-if="certificate.serialNumber"
              :label="$t('client.services.certificate.serial')"
              :value="certificate.serialNumber"
              value-class="font-mono text-xs break-all"
              data-testid="service-certificate-serial"
            />
          </template>
        </UiGrid>

        <UiAlert v-if="certificate.failureCode" variant="error" :live="false" data-testid="service-certificate-failure">
          {{ $t(certificateFailureKey(certificate.failureCode), { code: certificate.failureCode }) }}
          <UiText v-if="isKnownCertificateFailure(certificate.failureCode)" size="xs" class="mt-1 font-mono" data-testid="service-certificate-failure-code">
            {{ $t('client.services.certificate.failureReference', { code: certificate.failureCode }) }}
          </UiText>
        </UiAlert>

        <!-- The issuer is working: nothing to do but wait and read again. -->
        <UiAlert v-if="isInProgress" variant="info" :live="false" data-testid="service-certificate-progress">
          {{ $t(`client.services.certificate.progress.${certificate.status}`) }}
          <template #action>
            <UiButton variant="outline" size="sm" class="shrink-0" :loading="loading" data-testid="service-certificate-reload" @click="load">
              <RefreshCw v-if="!loading" :size="14" :stroke-width="2" class="mr-1.5" />
              {{ $t('client.services.certificate.reload') }}
            </UiButton>
          </template>
        </UiAlert>

        <UiStack v-if="certificate.validationSteps.length > 0" gap="sm" data-testid="service-certificate-steps">
          <UiText weight="semibold">{{ $t('client.services.certificate.steps.title') }}</UiText>
          <UiStack
            v-for="(step, index) in certificate.validationSteps"
            :key="`${index}:${step.name ?? ''}:${step.method ?? ''}`"
            gap="xs"
            class="min-w-0 rounded-xl border border-rd-line p-4"
            data-testid="service-certificate-step"
          >
            <UiStack direction="row" wrap gap="sm" align="center" justify="between">
              <UiText weight="medium" class="min-w-0 break-all font-mono text-sm">{{ step.name }}</UiText>
              <UiBadge :variant="STEP_TONES[step.status]" rounded data-testid="service-certificate-step-status">
                {{ $t(`client.services.certificate.steps.status.${step.status}`) }}
              </UiBadge>
            </UiStack>
            <UiText v-if="step.method" size="xs" tone="muted">{{ $t(`client.services.certificate.form.dcvMethod.${step.method}`) }}</UiText>

            <UiText v-if="step.method === CertificateDcvMethod.Email" size="sm" data-testid="service-certificate-step-email">
              {{ $t('client.services.certificate.steps.email', { email: step.approverEmail ?? '' }) }}
            </UiText>

            <UiStack v-else-if="step.method === CertificateDcvMethod.Http" gap="xs" data-testid="service-certificate-step-http">
              <UiText size="sm">{{ $t('client.services.certificate.steps.http') }}</UiText>
              <template v-for="row in httpRows(step)" :key="row.key">
                <UiText size="xs" tone="muted">{{ $t(`client.services.certificate.steps.${row.key}`) }}</UiText>
                <UiStack direction="row" gap="sm" align="stretch">
                  <UiCodeBlock :as="UiCodeBlockTag.Pre" class="min-w-0 flex-1 whitespace-pre-wrap break-all" :data-testid="`service-certificate-${row.key}`">{{ row.value }}</UiCodeBlock>
                  <UiCopyButton :value="row.value" :label="$t('common.copy')" :copied-label="$t('common.copied')" :testid="`service-certificate-copy-${row.key}`" />
                </UiStack>
              </template>
            </UiStack>

            <UiStack v-else-if="step.method === CertificateDcvMethod.DnsTxt" gap="xs" data-testid="service-certificate-step-txt">
              <UiText size="sm">{{ $t('client.services.certificate.steps.txt') }}</UiText>
              <template v-for="row in txtRows(step)" :key="row.key">
                <UiText size="xs" tone="muted">{{ $t(`client.services.certificate.steps.${row.key}`) }}</UiText>
                <UiStack direction="row" gap="sm" align="stretch">
                  <UiCodeBlock :as="UiCodeBlockTag.Pre" class="min-w-0 flex-1 whitespace-pre-wrap break-all" :data-testid="`service-certificate-${row.key}`">{{ row.value }}</UiCodeBlock>
                  <UiCopyButton :value="row.value" :label="$t('common.copy')" :copied-label="$t('common.copied')" :testid="`service-certificate-copy-${row.key}`" />
                </UiStack>
              </template>
            </UiStack>

            <UiStack v-else-if="step.method === CertificateDcvMethod.Cname" gap="xs" data-testid="service-certificate-step-cname">
              <UiText size="sm">{{ $t('client.services.certificate.steps.cname') }}</UiText>
              <template v-for="row in cnameRows(step)" :key="row.key">
                <UiText size="xs" tone="muted">{{ $t(`client.services.certificate.steps.${row.key}`) }}</UiText>
                <UiStack direction="row" gap="sm" align="stretch">
                  <UiCodeBlock :as="UiCodeBlockTag.Pre" class="min-w-0 flex-1 whitespace-pre-wrap break-all" :data-testid="`service-certificate-${row.key}`">{{ row.value }}</UiCodeBlock>
                  <UiCopyButton :value="row.value" :label="$t('common.copy')" :copied-label="$t('common.copied')" :testid="`service-certificate-copy-${row.key}`" />
                </UiStack>
              </template>
            </UiStack>
          </UiStack>
        </UiStack>

        <UiAlert v-if="submitted" variant="success" :live="false" data-testid="service-certificate-submitted">
          {{ $t(`client.services.certificate.form.${submitted}`) }}
        </UiAlert>

        <!-- Waiting for the customer: the first order, or a paid renewal that needs a new CSR (a certificate is already issued). -->
        <UiStack v-if="certificate.status === CertificateStatus.AwaitingConfiguration" gap="sm" data-testid="service-certificate-order">
          <UiText weight="semibold">{{ $t(`client.services.certificate.form.${certificate.hasCertificate ? 'renewTitle' : 'orderTitle'}`) }}</UiText>
          <UiText size="sm" tone="muted">{{ $t(`client.services.certificate.form.${certificate.hasCertificate ? 'renewHint' : 'orderHint'}`) }}</UiText>
          <ServiceCertificateForm mode="order" :product="certificate.product" :submitting="submitting" :error="submitError" @submit="placeOrder" />
        </UiStack>

        <!-- Issued: the files, then a reissue with a new CSR. While a reissue is with the issuer the files stay, the form does not. -->
        <template v-if="holdsIssued">
          <UiStack gap="sm" data-testid="service-certificate-download">
            <UiText weight="semibold">{{ $t('client.services.certificate.download.title') }}</UiText>
            <UiText size="sm" tone="muted">{{ $t('client.services.certificate.download.hint') }}</UiText>
            <UiAlert v-if="downloadError" variant="error" data-testid="service-certificate-download-error">{{ downloadError }}</UiAlert>
            <UiStack direction="row" wrap gap="sm">
              <UiButton
                v-for="file in DOWNLOADS"
                :key="file"
                variant="secondary"
                size="sm"
                :disabled="downloading"
                :data-testid="`service-certificate-download-${file}`"
                @click="download(file)"
              >
                <Download :size="14" :stroke-width="2" class="mr-1.5" />
                {{ $t(`client.services.certificate.download.${file}`) }}
              </UiButton>
            </UiStack>
          </UiStack>

          <UiStack v-if="certificate.status === CertificateStatus.Issued" gap="sm" data-testid="service-certificate-reissue">
            <UiText weight="semibold">{{ $t('client.services.certificate.form.reissueTitle') }}</UiText>
            <UiText size="sm" tone="muted">{{ $t('client.services.certificate.form.reissueHint') }}</UiText>
            <ServiceCertificateForm mode="reissue" :product="certificate.product" :submitting="submitting" :error="submitError" @submit="placeReissue" />
          </UiStack>
        </template>
      </template>
    </UiStack>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * ServiceCertificatePanel. The TLS certificate of a certificate service on the service page: its status, the product,
 * the names, the validity and serial number once issued, why an order failed, and what the customer must do to prove
 * control of each name. A service waiting for its configuration shows the order form; an issued one offers the files
 * to download (the certificate, the chain and both together) and a reissue form; while the issuer works the panel
 * says so and offers a button that reads the state again. A service that is not a certificate draws nothing at all:
 * the backend says so with `SERVICE_NOT_CERTIFICATE`. Only a CSR is ever sent. The reads and the refusals belong to
 * {@link useMyCertificate}, the form to {@link ServiceCertificateForm}.
 */
import { computed, onMounted, ref } from 'vue'
import { Download, RefreshCw, ShieldCheck } from 'lucide-vue-next'
import ServiceCertificateForm from '~/components/client/services/ServiceCertificateForm.vue'
import { useMyCertificate } from '~/composables/useMyCertificate'
import { ActionOutcome } from '~/types/actionoutcome'
import type { ClientService } from '~/types/clientservice'
import {
  CertificateDcvMethod,
  CertificateStatus,
  CertificateStepStatus,
  type CertificateOrder,
  type CertificateValidationStep
} from '~/types/servicecertificate'
import { CertificateFile, certificateFailureKey, isKnownCertificateFailure } from '~/utils/certificate'
import { formatDate } from '~/utils/formatDate'
import { UiCodeBlockTag, UiGridTag, UiTone } from '~/utils/ui/enums'

/** Props of ServiceCertificatePanel. */
interface Props {
  /** The service whose certificate is shown. */
  service: ClientService
}

/** The props of the component. */
const props = defineProps<Props>()

/** The locale code the dates are written in. */
const { locale } = useI18n()

/** Badge colour of each certificate status. */
const STATUS_TONES: Record<CertificateStatus, `${UiTone}`> = {
  [CertificateStatus.AwaitingConfiguration]: UiTone.Warning,
  [CertificateStatus.Submitting]: UiTone.Info,
  [CertificateStatus.Pending]: UiTone.Info,
  [CertificateStatus.Validating]: UiTone.Info,
  [CertificateStatus.Issued]: UiTone.Success,
  [CertificateStatus.Rejected]: UiTone.Danger,
  [CertificateStatus.Revoked]: UiTone.Danger,
  [CertificateStatus.Expired]: UiTone.Danger,
  [CertificateStatus.Cancelled]: UiTone.Default,
  [CertificateStatus.Reissuing]: UiTone.Info
}

/** Badge colour of each validation step status. */
const STEP_TONES: Record<CertificateStepStatus, `${UiTone}`> = {
  [CertificateStepStatus.Pending]: UiTone.Warning,
  [CertificateStepStatus.Passed]: UiTone.Success,
  [CertificateStepStatus.Failed]: UiTone.Danger
}

/** The files offered once the certificate is issued, in the order of the buttons. */
const DOWNLOADS: CertificateFile[] = [CertificateFile.Leaf, CertificateFile.Chain, CertificateFile.Full]

/** The certificate of this service. */
const { certificate, notCertificate, loadError, submitError, downloadError, loading, submitting, downloading, load, order, reissue, download } =
  useMyCertificate(String(props.service.id))

/** What was just sent, so the panel can confirm it; empty until something went through. */
const submitted = ref<'ordered' | 'reissued' | ''>('')

/** Whether the issuer is working on the order, which is when only reading again helps. */
const isInProgress = computed(() => {
  const status = certificate.value?.status
  return (
    status === CertificateStatus.Submitting ||
    status === CertificateStatus.Pending ||
    status === CertificateStatus.Validating ||
    status === CertificateStatus.Reissuing
  )
})

/** Whether the issued certificate is current: issued, or issued with a reissue in progress at the issuer. */
const holdsIssued = computed(() => {
  const status = certificate.value?.status
  return status === CertificateStatus.Issued || status === CertificateStatus.Reissuing
})

/**
 * The rows of a file proof: where to serve the file and what it holds.
 *
 * @param step - The validation step.
 * @returns The rows to show, each with the locale key of its label and its value.
 */
const httpRows = (step: CertificateValidationStep): { key: string, value: string }[] =>
  [{ key: 'httpUrl', value: step.httpUrl }, { key: 'httpContent', value: step.httpContent }]
    .filter((row): row is { key: string, value: string } => Boolean(row.value))

/**
 * The rows of a DNS proof: the host name of the record and where it points.
 *
 * @param step - The validation step.
 * @returns The rows to show, each with the locale key of its label and its value.
 */
const cnameRows = (step: CertificateValidationStep): { key: string, value: string }[] =>
  [{ key: 'cnameHost', value: step.cnameHost }, { key: 'cnameTarget', value: step.cnameTarget }]
    .filter((row): row is { key: string, value: string } => Boolean(row.value))

/**
 * The rows of a DNS TXT proof: the name of the record and the value it must hold.
 *
 * @param step - The validation step.
 * @returns The rows to show, each with the locale key of its label and its value.
 */
const txtRows = (step: CertificateValidationStep): { key: string, value: string }[] =>
  [{ key: 'txtRecordName', value: step.txtRecordName }, { key: 'txtRecordValue', value: step.txtRecordValue }]
    .filter((row): row is { key: string, value: string } => Boolean(row.value))

/**
 * Orders the certificate with the filled form.
 *
 * @param body - The checked order.
 * @returns Resolves when the attempt has ended.
 */
const placeOrder = async (body: CertificateOrder): Promise<void> => {
  submitted.value = ''
  if (await order(body) === ActionOutcome.Succeeded) {
    submitted.value = 'ordered'
  }
}

/**
 * Reissues the certificate with the filled form; the organisation is not part of a reissue.
 *
 * @param body - The checked form.
 * @returns Resolves when the attempt has ended.
 */
const placeReissue = async (body: CertificateOrder): Promise<void> => {
  submitted.value = ''
  const { csrPem, sans, dcvMethod, approverEmail, approverEmails } = body
  if (await reissue({ csrPem, sans, dcvMethod, approverEmail, approverEmails }) === ActionOutcome.Succeeded) {
    submitted.value = 'reissued'
  }
}

onMounted(load)
</script>
