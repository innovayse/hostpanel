/**
 * Words and rules of the Licence product type: the sentence for each refusal the licence screens know, the names of a binding
 * kind and of a licence status, and the loose client side check of an address.
 */
import { translateOrRaw } from '@/lib/translate'
import { LicenceBindingKind, LicenceErrorCode, LicenceStatus } from '@/types/licence'

/** Locale key of the sentence for each refusal code the licence screens map. */
export const LICENCE_ERROR_KEYS: Record<LicenceErrorCode, string> = {
  [LicenceErrorCode.BindingInvalid]: 'errors.licence.bindingInvalid',
  [LicenceErrorCode.ServiceNotLicence]: 'errors.licence.serviceNotLicence',
  [LicenceErrorCode.ServerNotLicence]: 'errors.licence.serverNotLicence',
  [LicenceErrorCode.ProductMissing]: 'errors.licence.productMissing',
  [LicenceErrorCode.PanelAddressInvalid]: 'errors.licence.addressInvalid',
  [LicenceErrorCode.PanelAddressTaken]: 'errors.licence.addressTaken',
  [LicenceErrorCode.UpstreamFailed]: 'errors.licence.upstreamFailed',
}

/** Locale key of the name of each binding kind. */
export const LICENCE_BINDING_KIND_KEYS: Record<LicenceBindingKind, string> = {
  [LicenceBindingKind.IpAddress]: 'clients.clientServiceDetail.licence.bindingKind.ipAddress',
  [LicenceBindingKind.Hostname]: 'clients.clientServiceDetail.licence.bindingKind.hostname',
}

/** Locale key of the name of each licence status. */
export const LICENCE_STATUS_KEYS: Record<LicenceStatus, string> = {
  [LicenceStatus.Active]: 'clients.clientServiceDetail.licence.statusName.active',
  [LicenceStatus.Pending]: 'clients.clientServiceDetail.licence.statusName.pending',
  [LicenceStatus.Suspended]: 'clients.clientServiceDetail.licence.statusName.suspended',
  [LicenceStatus.Expired]: 'clients.clientServiceDetail.licence.statusName.expired',
  [LicenceStatus.Cancelled]: 'clients.clientServiceDetail.licence.statusName.cancelled',
}

/**
 * The sentence to show for a refused licence request: the panel's own wording for a code it knows, otherwise the API's sentence.
 *
 * @param code - The machine-readable code of the refusal, or null when it carried none.
 * @param sentence - The API's own sentence, shown for a code the panel does not map.
 * @returns The text to show.
 */
export const licenceErrorMessage = (code: string | null, sentence: string): string =>
  code !== null && code in LICENCE_ERROR_KEYS ? translateOrRaw(LICENCE_ERROR_KEYS[code as LicenceErrorCode], sentence) : sentence

/**
 * The name of a binding kind.
 *
 * @param kind - The binding kind as sent by the API.
 * @returns The translated name, or the value as received for a kind the panel does not know.
 */
export const licenceBindingKindLabel = (kind: string): string =>
  kind in LICENCE_BINDING_KIND_KEYS ? translateOrRaw(LICENCE_BINDING_KIND_KEYS[kind as LicenceBindingKind], kind) : kind

/**
 * The name of a licence status.
 *
 * @param status - The licence status as sent by the API.
 * @returns The translated name, or the value as received for a status the panel does not know.
 */
export const licenceStatusLabel = (status: string): string =>
  status in LICENCE_STATUS_KEYS ? translateOrRaw(LICENCE_STATUS_KEYS[status as LicenceStatus], status) : status

/** The longest address the rebind form takes; a hostname is at most 253 characters. */
export const LICENCE_BINDING_MAX_LENGTH = 253

/**
 * Loose client side check of a binding: not empty, no whitespace inside, and not longer than a hostname may be. The API decides
 * whether the address is really valid for the vendor.
 *
 * @param binding - What the operator typed.
 * @returns True when the text may be sent.
 */
export const isPlausibleLicenceBinding = (binding: string): boolean => {
  const trimmed = binding.trim()
  return trimmed.length > 0 && trimmed.length <= LICENCE_BINDING_MAX_LENGTH && !/\s/.test(trimmed)
}
