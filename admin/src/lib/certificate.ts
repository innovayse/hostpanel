/**
 * Words and rules of the TLS certificate product type: the sentence for each refusal the certificate screens know, the names of a
 * status, a validation level, a coverage and a domain check method, the tone of a status, and which commands a status allows.
 */
import { translateOrRaw } from '@/lib/translate'
import {
  CertificateCoverage,
  CertificateDcvMethod,
  CertificateErrorCode,
  CertificateStatus,
  CertificateStepStatus,
  CertificateValidationLevel,
} from '@/types/certificate'
import { ServiceStatus } from '@/types/service'
import { UiTone } from '@/utils/ui/tone'

/** Locale key of the sentence for each refusal code the certificate screens map. */
export const CERTIFICATE_ERROR_KEYS: Record<CertificateErrorCode, string> = {
  [CertificateErrorCode.ServiceNotCertificate]: 'errors.certificate.serviceNotCertificate',
  [CertificateErrorCode.ServerNotCertificate]: 'errors.certificate.serverNotCertificate',
}

/** Locale key of the name of each certificate status. */
export const CERTIFICATE_STATUS_KEYS: Record<CertificateStatus, string> = {
  [CertificateStatus.AwaitingConfiguration]: 'clients.clientServiceDetail.certificate.statusName.awaitingConfiguration',
  [CertificateStatus.Submitting]: 'clients.clientServiceDetail.certificate.statusName.submitting',
  [CertificateStatus.Pending]: 'clients.clientServiceDetail.certificate.statusName.pending',
  [CertificateStatus.Validating]: 'clients.clientServiceDetail.certificate.statusName.validating',
  [CertificateStatus.Issued]: 'clients.clientServiceDetail.certificate.statusName.issued',
  [CertificateStatus.Rejected]: 'clients.clientServiceDetail.certificate.statusName.rejected',
  [CertificateStatus.Revoked]: 'clients.clientServiceDetail.certificate.statusName.revoked',
  [CertificateStatus.Expired]: 'clients.clientServiceDetail.certificate.statusName.expired',
  [CertificateStatus.Cancelled]: 'clients.clientServiceDetail.certificate.statusName.cancelled',
  [CertificateStatus.Reissuing]: 'clients.clientServiceDetail.certificate.statusName.reissuing',
}

/** Badge tone of each certificate status. */
export const CERTIFICATE_STATUS_TONES: Record<CertificateStatus, UiTone> = {
  [CertificateStatus.AwaitingConfiguration]: UiTone.Info,
  [CertificateStatus.Submitting]: UiTone.Primary,
  [CertificateStatus.Pending]: UiTone.Primary,
  [CertificateStatus.Validating]: UiTone.Warning,
  [CertificateStatus.Issued]: UiTone.Success,
  [CertificateStatus.Rejected]: UiTone.Danger,
  [CertificateStatus.Revoked]: UiTone.Danger,
  [CertificateStatus.Expired]: UiTone.Danger,
  [CertificateStatus.Cancelled]: UiTone.Neutral,
  [CertificateStatus.Reissuing]: UiTone.Primary,
}

/** Locale key of the name of each validation level. */
export const CERTIFICATE_LEVEL_KEYS: Record<CertificateValidationLevel, string> = {
  [CertificateValidationLevel.Domain]: 'clients.clientServiceDetail.certificate.level.domain',
  [CertificateValidationLevel.Organization]: 'clients.clientServiceDetail.certificate.level.organization',
  [CertificateValidationLevel.Extended]: 'clients.clientServiceDetail.certificate.level.extended',
}

/** Locale key of the name of each coverage. */
export const CERTIFICATE_COVERAGE_KEYS: Record<CertificateCoverage, string> = {
  [CertificateCoverage.Single]: 'clients.clientServiceDetail.certificate.coverage.single',
  [CertificateCoverage.MultiDomain]: 'clients.clientServiceDetail.certificate.coverage.multiDomain',
  [CertificateCoverage.Wildcard]: 'clients.clientServiceDetail.certificate.coverage.wildcard',
}

/** Locale key of the name of each domain check method. */
export const CERTIFICATE_DCV_KEYS: Record<CertificateDcvMethod, string> = {
  [CertificateDcvMethod.Email]: 'clients.clientServiceDetail.certificate.dcv.email',
  [CertificateDcvMethod.Http]: 'clients.clientServiceDetail.certificate.dcv.http',
  [CertificateDcvMethod.Cname]: 'clients.clientServiceDetail.certificate.dcv.cname',
  [CertificateDcvMethod.DnsTxt]: 'clients.clientServiceDetail.certificate.dcv.dnsTxt',
}

/** Locale key of the name of each domain check status. */
export const CERTIFICATE_STEP_KEYS: Record<CertificateStepStatus, string> = {
  [CertificateStepStatus.Pending]: 'clients.clientServiceDetail.certificate.step.pending',
  [CertificateStepStatus.Passed]: 'clients.clientServiceDetail.certificate.step.passed',
  [CertificateStepStatus.Failed]: 'clients.clientServiceDetail.certificate.step.failed',
}

/** Badge tone of each domain check status. */
export const CERTIFICATE_STEP_TONES: Record<CertificateStepStatus, UiTone> = {
  [CertificateStepStatus.Pending]: UiTone.Warning,
  [CertificateStepStatus.Passed]: UiTone.Success,
  [CertificateStepStatus.Failed]: UiTone.Danger,
}

/**
 * Looks a value up in a locale key table, showing the value as received when the table does not know it.
 *
 * @param keys - Locale key of each known value.
 * @param value - The value as the API sent it.
 * @returns The translated name, or the value itself.
 */
const labelOf = (keys: Record<string, string>, value: string): string => (value in keys ? translateOrRaw(keys[value] as string, value) : value)

/**
 * The sentence to show for a refused certificate request: the panel's own wording for a code it knows, otherwise the API's sentence.
 *
 * @param code - The machine-readable code of the refusal, or null when it carried none.
 * @param sentence - The API's own sentence, shown for a code the panel does not map.
 * @returns The text to show.
 */
export const certificateErrorMessage = (code: string | null, sentence: string): string =>
  code !== null && code in CERTIFICATE_ERROR_KEYS ? translateOrRaw(CERTIFICATE_ERROR_KEYS[code as CertificateErrorCode], sentence) : sentence

/**
 * The name of a certificate status.
 *
 * @param status - The status as sent by the API.
 * @returns The translated name, or the value as received for a status the panel does not know.
 */
export const certificateStatusLabel = (status: string): string => labelOf(CERTIFICATE_STATUS_KEYS, status)

/**
 * Tone of a certificate status badge.
 *
 * @param status - The status as sent by the API.
 * @returns The kit tone; neutral for a status the API adds later.
 */
export const certificateStatusTone = (status: string): UiTone => (CERTIFICATE_STATUS_TONES as Record<string, UiTone>)[status] ?? UiTone.Neutral

/**
 * The name of a validation level.
 *
 * @param level - The level as sent by the API.
 * @returns The translated name, or the value as received.
 */
export const certificateLevelLabel = (level: string): string => labelOf(CERTIFICATE_LEVEL_KEYS, level)

/**
 * The name of a coverage.
 *
 * @param coverage - The coverage as sent by the API.
 * @returns The translated name, or the value as received.
 */
export const certificateCoverageLabel = (coverage: string): string => labelOf(CERTIFICATE_COVERAGE_KEYS, coverage)

/**
 * The name of a domain check method.
 *
 * @param method - The method as sent by the API.
 * @returns The translated name, or the value as received.
 */
export const certificateDcvLabel = (method: string): string => labelOf(CERTIFICATE_DCV_KEYS, method)

/**
 * The name of a domain check status.
 *
 * @param status - The status as sent by the API.
 * @returns The translated name, or the value as received.
 */
export const certificateStepLabel = (status: string): string => labelOf(CERTIFICATE_STEP_KEYS, status)

/**
 * Tone of a domain check status badge.
 *
 * @param status - The status as sent by the API.
 * @returns The kit tone; neutral for a status the API adds later.
 */
export const certificateStepTone = (status: string): UiTone => (CERTIFICATE_STEP_TONES as Record<string, UiTone>)[status] ?? UiTone.Neutral

/** What the operator may do with a certificate. */
export interface CertificateCommands {
  /** Ask the authority where the order stands. */
  refresh: boolean
  /** Order a new certificate in place of this one. */
  renew: boolean
  /** Cancel the order before it is issued. */
  cancel: boolean
  /** Revoke the issued certificate for good. */
  revoke: boolean
}

/** Statuses in which the authority holds an order that can be read again. */
const READABLE_STATUSES: readonly CertificateStatus[] = [
  CertificateStatus.Submitting,
  CertificateStatus.Pending,
  CertificateStatus.Validating,
  CertificateStatus.Issued,
  CertificateStatus.Reissuing,
  CertificateStatus.Expired,
]

/** Statuses in which an order is not issued yet and can be cancelled. */
const CANCELLABLE_STATUSES: readonly CertificateStatus[] = [
  CertificateStatus.AwaitingConfiguration,
  CertificateStatus.Submitting,
  CertificateStatus.Pending,
  CertificateStatus.Validating,
]

/**
 * Which commands a certificate allows. The API refuses the others, so a button is shown only when it can succeed.
 *
 * @param status - The certificate's status.
 * @param serviceStatus - The service's own status; a renewal needs an active service.
 * @param canRevoke - Whether the authority's plugin can revoke; revoke is never offered otherwise.
 * @returns For each command, whether it is offered.
 */
export const certificateCommands = (status: CertificateStatus, serviceStatus: ServiceStatus, canRevoke: boolean): CertificateCommands => ({
  refresh: READABLE_STATUSES.includes(status),
  renew: (status === CertificateStatus.Issued || status === CertificateStatus.Expired) && serviceStatus === ServiceStatus.Active,
  cancel: CANCELLABLE_STATUSES.includes(status),
  revoke: (status === CertificateStatus.Issued || status === CertificateStatus.Reissuing) && canRevoke,
})
