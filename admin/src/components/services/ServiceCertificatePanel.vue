<script setup lang="ts">
/**
 * The certificate panel of a TLS certificate service: where the order stands, what it is for (product, names, how the domains are
 * checked, the organization), the domain checks with what has to be done to pass each, the validity and serial of the issued
 * certificate, why an order failed, and the authority's references.
 *
 * The commands are offered only when the status allows them: read again, renew (an issued or expired certificate of an active
 * service), cancel (an order not issued yet) and revoke. Renew and cancel ask once; revoke cannot be undone, so its dialog states
 * that and enables the button only after the operator types the certificate's main name. The private key and the certificate
 * request are never shown, because the API never returns them. A refusal is shown in the panel's own wording for the codes it
 * knows, and in the API's sentence for any other. A service that turns out to be no certificate shows nothing.
 */
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiField from '@/components/ui/UiField.vue'
import UiGrid from '@/components/ui/UiGrid.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiLabel from '@/components/ui/UiLabel.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { useOutcomeToast } from '@/composables/useOutcomeToast'
import {
  certificateCommands,
  certificateCoverageLabel,
  certificateDcvLabel,
  certificateErrorMessage,
  certificateLevelLabel,
  certificateStatusLabel,
  certificateStatusTone,
  certificateStepLabel,
  certificateStepTone,
} from '@/lib/certificate'
import { EMPTY_VALUE, formatDate, formatDateTime } from '@/lib/format'
import { useServicesStore } from '@/stores/services'
import { CertificateDcvMethod, CertificateErrorCode, CertificateStatus } from '@/types/certificate'
import type { CertificateValidationStepDto } from '@/types/certificate'
import type { ServiceStatus } from '@/types/service'
import { UiActionKind } from '@/utils/ui/actions'
import { UiButtonType, UiButtonVariant } from '@/utils/ui/button'
import { UiDialogVariant } from '@/utils/ui/dialog'
import { UiInputType } from '@/utils/ui/input'
import { UiAlignItems, UiDirection, UiGap } from '@/utils/ui/layout'
import { UiLabelVariant, UiTextSize, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'

/** Translation function. */
const { t } = useI18n()

/** Props for ServiceCertificatePanel. */
const props = defineProps<{
  /** The service the certificate belongs to. */
  serviceId: number | string
  /** The service's own status; a renewal needs an active service. */
  serviceStatus: ServiceStatus
}>()

const emit = defineEmits<{
  /** Emitted after a command changed the certificate, so the page can read the service again. */
  changed: []
}>()

/** Services store: owns the certificate requests. */
const store = useServicesStore()

/** Toasts how a command ended. */
const feedback = useOutcomeToast()

/** The command waiting for the operator's confirmation. */
type PendingCommand = 'renew' | 'cancel' | 'revoke'

/** The command whose dialog is open; null when none. */
const pending = ref<PendingCommand | null>(null)

/** What the operator typed in the revoke dialog. */
const typedName = ref('')

/** Whether the service turned out to be no certificate, so the panel has nothing to show. */
const notCertificate = computed<boolean>(() => store.certificateCode === CertificateErrorCode.ServiceNotCertificate)

/** The sentence of the last refused request, in the panel's wording where it has one; null when none. */
const failure = computed<string | null>(() =>
  store.certificateError === null ? null : certificateErrorMessage(store.certificateCode, store.certificateError),
)

/** The commands the certificate's status allows; none while nothing is read. */
const commands = computed(() =>
  store.certificate === null
    ? { refresh: false, renew: false, cancel: false, revoke: false }
    : certificateCommands(store.certificate.status, props.serviceStatus, store.certificate.canRevoke),
)

/** Whether the order waits for the client's certificate request. */
const awaitingClient = computed<boolean>(() => store.certificate?.status === CertificateStatus.AwaitingConfiguration)

/** The main name the operator must type to revoke; empty when the certificate has none. */
const requiredName = computed<string>(() => store.certificate?.commonName?.trim() ?? '')

/** Whether the typed name matches, so the revoke button is enabled. */
const revokeConfirmed = computed<boolean>(() => requiredName.value !== '' && typedName.value.trim().toLowerCase() === requiredName.value.toLowerCase())

/** The names of the certificate, the main one first; empty when the client has not sent the request. */
const namesText = computed<string>(() => {
  const certificate = store.certificate
  if (certificate === null) {
    return ''
  }
  return [certificate.commonName, ...certificate.sans].filter((name): name is string => name !== null && name !== '').join(', ')
})

/** The validity of the issued certificate, written out; empty before it is issued. */
const validityText = computed<string>(() => {
  const certificate = store.certificate
  return certificate?.notBefore && certificate.notAfter ? `${formatDate(certificate.notBefore)} – ${formatDate(certificate.notAfter)}` : ''
})

/**
 * Reads the certificate; clears what an earlier service left first.
 *
 * @returns Resolves when the read is done.
 */
const load = async (): Promise<void> => {
  store.clearCertificate()
  await store.fetchCertificate(props.serviceId)
}

/**
 * Runs a command, toasts how it ended and tells the page when it changed the certificate.
 *
 * @param run - The store command.
 * @param doneKey - Locale key of the success sentence.
 * @returns Resolves when the command is done.
 */
const runCommand = async (run: (id: number | string) => Promise<boolean>, doneKey: string): Promise<boolean> => {
  const ok = await run(props.serviceId)
  feedback.show(ok ? t(doneKey) : (failure.value ?? t('clients.clientServiceDetail.certificate.unavailable')), !ok)
  if (ok) {
    emit('changed')
  }
  return ok
}

/**
 * Asks the authority where the order stands.
 *
 * @returns Resolves when the read is done.
 */
const refresh = async (): Promise<void> => {
  await runCommand(store.refreshCertificate, 'clients.clientServiceDetail.certificate.refreshed')
}

/**
 * Opens the dialog of a command that needs a confirmation.
 *
 * @param command - The command.
 * @returns Nothing.
 */
const ask = (command: PendingCommand): void => {
  typedName.value = ''
  store.clearCertificateError()
  pending.value = command
}

/**
 * Closes the dialog, unless its request is still running.
 *
 * @returns Nothing.
 */
const closeDialog = (): void => {
  if (!store.certificateLoading) {
    pending.value = null
  }
}

/**
 * Runs the confirmed command and closes its dialog when it was accepted. Revoke is run only once the typed name matches.
 *
 * @returns Resolves when the command is done.
 */
const confirm = async (): Promise<void> => {
  const command = pending.value
  if (command === null || (command === 'revoke' && !revokeConfirmed.value)) {
    return
  }
  const run = { renew: store.renewCertificate, cancel: store.cancelCertificate, revoke: store.revokeCertificate }[command]
  const done = {
    renew: 'clients.clientServiceDetail.certificate.renewed',
    cancel: 'clients.clientServiceDetail.certificate.cancelled',
    revoke: 'clients.clientServiceDetail.certificate.revoked',
  }[command]
  if (await runCommand(run, done)) {
    pending.value = null
  }
}

/**
 * What the applicant has to do to pass one domain check, as lines of caption and value; empty when the authority gave no instruction.
 *
 * @param step - The domain check.
 * @returns The instruction lines.
 */
const instructionOf = (step: CertificateValidationStepDto): { label: string; value: string }[] => {
  const lines: [string, string | null][] =
    step.method === CertificateDcvMethod.Email
      ? [['clients.clientServiceDetail.certificate.approverEmail', step.approverEmail]]
      : step.method === CertificateDcvMethod.Http
        ? [
            ['clients.clientServiceDetail.certificate.httpUrl', step.httpUrl],
            ['clients.clientServiceDetail.certificate.httpContent', step.httpContent],
          ]
        : step.method === CertificateDcvMethod.Cname
          ? [
              ['clients.clientServiceDetail.certificate.cnameHost', step.cnameHost],
              ['clients.clientServiceDetail.certificate.cnameTarget', step.cnameTarget],
            ]
          : step.method === CertificateDcvMethod.DnsTxt
            ? [
                ['clients.clientServiceDetail.certificate.txtRecordName', step.txtRecordName ?? null],
                ['clients.clientServiceDetail.certificate.txtRecordValue', step.txtRecordValue ?? null],
              ]
            : []
  return lines.flatMap(([key, value]) => (value ? [{ label: t(key), value }] : []))
}

onMounted(load)
watch(() => props.serviceId, load)
</script>

<template>
  <UiStack v-if="!notCertificate" :gap="UiGap.Md" data-testid="service-certificate-panel">
    <UiText :tone="UiTextTone.Muted">{{ t('clients.clientServiceDetail.certificate.lifecycleHint') }}</UiText>

    <UiAlert v-if="awaitingClient" :variant="UiTone.Info" data-testid="service-certificate-awaiting">
      {{ t('clients.clientServiceDetail.certificate.awaitingNote') }}
    </UiAlert>

    <UiGrid v-if="store.certificate !== null" :columns="2" :gap="UiGap.Sm" container>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.status') }}</UiLabel>
        <UiStack :direction="UiDirection.Row">
          <UiBadge :tone="certificateStatusTone(store.certificate.status)" data-testid="service-certificate-status">
            {{ certificateStatusLabel(store.certificate.status) }}
          </UiBadge>
        </UiStack>
      </UiStack>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.product') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" class="break-words" data-testid="service-certificate-product">
          {{ store.certificate.product?.name ?? store.certificate.productCode }}
        </UiText>
        <UiText v-if="store.certificate.product" :tone="UiTextTone.Muted" :size="UiTextSize.Sm" data-testid="service-certificate-product-facts">
          {{ certificateLevelLabel(store.certificate.product.validationLevel) }} ·
          {{ certificateCoverageLabel(store.certificate.product.coverage) }}
        </UiText>
      </UiStack>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.term') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" data-testid="service-certificate-term">
          {{ t('clients.clientServiceDetail.certificate.termMonths', { count: store.certificate.termMonths }) }}
        </UiText>
      </UiStack>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.names') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" class="break-all" data-testid="service-certificate-names">{{ namesText || EMPTY_VALUE }}</UiText>
      </UiStack>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.dcvMethod') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" data-testid="service-certificate-dcv">
          {{ store.certificate.dcvMethod === null ? EMPTY_VALUE : certificateDcvLabel(store.certificate.dcvMethod) }}
        </UiText>
      </UiStack>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.organization') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" class="break-words" data-testid="service-certificate-organization">
          {{ store.certificate.organizationName || EMPTY_VALUE }}
        </UiText>
      </UiStack>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.validity') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" data-testid="service-certificate-validity">{{ validityText || EMPTY_VALUE }}</UiText>
      </UiStack>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.serial') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" class="break-all font-mono" data-testid="service-certificate-serial">
          {{ store.certificate.serialNumber || EMPTY_VALUE }}
        </UiText>
      </UiStack>
      <UiStack v-if="store.certificate.failureCode" :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.failureCode') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" class="break-all font-mono" data-testid="service-certificate-failure">
          {{ store.certificate.failureCode }}
        </UiText>
      </UiStack>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.submittedAt') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" data-testid="service-certificate-submitted">{{ formatDateTime(store.certificate.submittedAt) }}</UiText>
      </UiStack>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.checkedAt') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" data-testid="service-certificate-checked">{{ formatDateTime(store.certificate.checkedAt) }}</UiText>
      </UiStack>
      <UiStack :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.provisioningRef') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" class="break-all font-mono" data-testid="service-certificate-ref">
          {{ store.certificate.provisioningRef || EMPTY_VALUE }}
        </UiText>
      </UiStack>
      <UiStack v-if="store.certificate.previousProvisioningRef" :gap="UiGap.Xs">
        <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.previousRef') }}</UiLabel>
        <UiText :tone="UiTextTone.Secondary" class="break-all font-mono" data-testid="service-certificate-previous-ref">
          {{ store.certificate.previousProvisioningRef }}
        </UiText>
      </UiStack>
    </UiGrid>

    <UiStack v-if="store.certificate !== null && store.certificate.validationSteps.length > 0" :gap="UiGap.Sm" data-testid="service-certificate-steps">
      <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.certificate.validationSteps') }}</UiLabel>
      <UiStack
        v-for="(step, index) in store.certificate.validationSteps"
        :key="`${step.name}-${index}`"
        :gap="UiGap.Xs"
        class="rounded-md border border-border p-3"
        data-testid="service-certificate-step"
      >
        <UiStack :direction="UiDirection.Row" :gap="UiGap.Sm" :align="UiAlignItems.Center" wrap>
          <UiText :tone="UiTextTone.Primary" class="break-all">{{ step.name }}</UiText>
          <UiBadge :tone="certificateStepTone(step.status)">{{ certificateStepLabel(step.status) }}</UiBadge>
          <UiText v-if="step.method" :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ certificateDcvLabel(step.method) }}</UiText>
        </UiStack>
        <UiStack v-for="line in instructionOf(step)" :key="line.label" :gap="UiGap.Xs">
          <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ line.label }}</UiText>
          <UiText :tone="UiTextTone.Secondary" class="break-all font-mono" data-testid="service-certificate-step-instruction">{{ line.value }}</UiText>
        </UiStack>
      </UiStack>
    </UiStack>

    <UiAlert v-if="failure !== null && pending === null" :variant="UiTone.Danger" data-testid="service-certificate-error">
      {{ failure }}
    </UiAlert>

    <UiStack :direction="UiDirection.Row" :gap="UiGap.Sm" :align="UiAlignItems.Center" wrap>
      <UiButton
        v-if="commands.refresh"
        :action="UiActionKind.Refresh"
        :type="UiButtonType.Button"
        :variant="UiButtonVariant.Secondary"
        :loading="store.certificateLoading"
        data-testid="service-certificate-refresh"
        @click="refresh"
      >
        {{ t('clients.clientServiceDetail.certificate.refresh') }}
      </UiButton>
      <UiButton
        v-if="commands.renew"
        :action="UiActionKind.Refresh"
        :type="UiButtonType.Button"
        :variant="UiButtonVariant.Secondary"
        :loading="store.certificateLoading"
        data-testid="service-certificate-renew"
        @click="ask('renew')"
      >
        {{ t('clients.clientServiceDetail.certificate.renew') }}
      </UiButton>
      <UiButton
        v-if="commands.cancel"
        :action="UiActionKind.Cancel"
        :type="UiButtonType.Button"
        :variant="UiButtonVariant.Secondary"
        :loading="store.certificateLoading"
        data-testid="service-certificate-cancel"
        @click="ask('cancel')"
      >
        {{ t('clients.clientServiceDetail.certificate.cancel') }}
      </UiButton>
      <UiButton
        v-if="commands.revoke"
        :action="UiActionKind.Delete"
        :type="UiButtonType.Button"
        :variant="UiButtonVariant.Danger"
        :loading="store.certificateLoading"
        data-testid="service-certificate-revoke"
        @click="ask('revoke')"
      >
        {{ t('clients.clientServiceDetail.certificate.revoke') }}
      </UiButton>
    </UiStack>

    <UiDialog
      v-if="pending === 'renew' || pending === 'cancel'"
      :variant="UiDialogVariant.Confirm"
      :title="t(`clients.clientServiceDetail.certificate.${pending}Title`)"
      :message="t(`clients.clientServiceDetail.certificate.${pending}Message`)"
      :confirm-label="t(`clients.clientServiceDetail.certificate.${pending}`)"
      :tone="pending === 'cancel' ? UiTone.Danger : UiTone.Primary"
      :loading="store.certificateLoading"
      data-testid="service-certificate-confirm-dialog"
      @confirm="confirm"
      @close="closeDialog"
    />

    <UiDialog
      v-if="pending === 'revoke'"
      :title="t('clients.clientServiceDetail.certificate.revokeTitle')"
      data-testid="service-certificate-revoke-dialog"
      @close="closeDialog"
    >
      <UiStack :gap="UiGap.Sm">
        <UiAlert :variant="UiTone.Danger" data-testid="service-certificate-revoke-warning">
          {{ t('clients.clientServiceDetail.certificate.revokeWarning') }}
        </UiAlert>
        <UiField :label="t('clients.clientServiceDetail.certificate.revokeTypeName', { name: requiredName })">
          <template #default="{ id }">
            <UiInput
              :id="id"
              v-model="typedName"
              :type="UiInputType.Text"
              autocomplete="off"
              :placeholder="requiredName"
              data-testid="service-certificate-revoke-input"
              @keydown.enter.prevent="confirm"
            />
          </template>
        </UiField>
        <UiAlert v-if="failure !== null" :variant="UiTone.Danger" data-testid="service-certificate-revoke-error">
          {{ failure }}
        </UiAlert>
      </UiStack>

      <template #footer>
        <UiButton
          :action="UiActionKind.Cancel"
          :variant="UiButtonVariant.Secondary"
          data-testid="service-certificate-revoke-cancel"
          @click="closeDialog"
        >
          {{ t('shared.cancel') }}
        </UiButton>
        <UiButton
          :action="UiActionKind.Delete"
          :variant="UiButtonVariant.Danger"
          :loading="store.certificateLoading"
          :disabled="!revokeConfirmed"
          data-testid="service-certificate-revoke-confirm"
          @click="confirm"
        >
          {{ t('clients.clientServiceDetail.certificate.revoke') }}
        </UiButton>
      </template>
    </UiDialog>
  </UiStack>
</template>
