<script setup lang="ts">
/**
 * Editable service detail page. Each section (hosting account, billing, automation, notes, status and
 * the termination date) saves through its own endpoint with its own, distinctly named button, and
 * toasts its outcome (success, or the API's sentence). A free trial is shown beside the status and can be converted to paid
 * or ended from the header. Supports lifecycle actions: Suspend, Unsuspend, Terminate; terminating, ending a trial, and
 * moving the status to Terminated, is confirmed first.
 */
import { ref, computed, onMounted, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import { useServicesStore } from '@/stores/services'
import { useServersStore } from '@/stores/servers'
import { useSettingsStore } from '@/stores/settings'
import { useOutcomeToast } from '@/composables/useOutcomeToast'
import { usePageCrumbs } from '@/composables/usePageCrumbs'
import { SERVICE_STATUS_OPTIONS, BILLING_CYCLE_OPTIONS } from '@/lib/constants'
import { serverAccountsLabel } from '@/lib/servers'
import { pluginIconPath } from '@/lib/apiPaths'
import { serviceStatusTone, statusLabel } from '@/lib/tones'
import { ProductType } from '@/types/productenums'
import { BillingCycle, PanelEntryKind, ServiceChangeReason, ServiceSection, ServiceStatus } from '@/types/service'
import { EMPTY_VALUE, formatDate, toDateInputValue } from '@/lib/format'
import type { PanelLoginDetails, ServiceListItem } from '@/types/service'
import PluginSlot from '@/components/plugins/PluginSlot.vue'
import ServicePanelLoginDialog from '@/components/services/ServicePanelLoginDialog.vue'
import ServiceCertificatePanel from '@/components/services/ServiceCertificatePanel.vue'
import ServiceLicencePanel from '@/components/services/ServiceLicencePanel.vue'
import ServicePanelSyncDialog from '@/components/services/ServicePanelSyncDialog.vue'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiDatePicker from '@/components/ui/UiDatePicker.vue'
import UiDetailCards from '@/components/ui/UiDetailCards.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiField from '@/components/ui/UiField.vue'
import UiFieldRow from '@/components/ui/UiFieldRow.vue'
import UiForm from '@/components/ui/UiForm.vue'
import UiGrid from '@/components/ui/UiGrid.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiLabel from '@/components/ui/UiLabel.vue'
import UiLink from '@/components/ui/UiLink.vue'
import UiNumberInput from '@/components/ui/UiNumberInput.vue'
import UiPageHeader from '@/components/ui/UiPageHeader.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiTabs from '@/components/ui/UiTabs.vue'
import UiText from '@/components/ui/UiText.vue'
import UiTextarea from '@/components/ui/UiTextarea.vue'
import UiToggle from '@/components/ui/UiToggle.vue'
import { PluginSlotId } from '@/types/pluginslot'
import { UiButtonVariant, UiButtonType } from '@/utils/ui/button'
import { UiAlignItems, UiDirection, UiGap } from '@/utils/ui/layout'
import type { UiTabItem } from '@/utils/ui/tabs'
import { UiLabelVariant, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'
import { UiDialogVariant } from '@/utils/ui/dialog'
import { ClientSection, clientItemPath, orderPath, servicePlanChangesPath } from '@/lib/routes'
import schema, { BILLING_COLUMNS, NOTES_COLUMNS } from '@/views/ClientServiceDetailView.schema'
import ServiceTrialBadge from '@/components/services/ServiceTrialBadge.vue'
import { TrialStatus } from '@/types/trialstatus'
import ServiceLocationName from '@/components/services/ServiceLocationName.vue'
import { UiActionKind } from '@/utils/ui/actions'
import { headerAction } from '@/utils/ui/actionBar'
import type { UiBarPluginIcon, UiHeaderAction } from '@/utils/ui/actionBar'
import { UiInputType } from '@/utils/ui/input'

const { t } = useI18n()

/** Builds the trail the header draws above the title: Clients, the client, the services, the service. */
const { clientCrumbs } = usePageCrumbs()

/**
 * Asks to confirm moving the trial to paid billing.
 *
 * @returns Nothing.
 */
const openConvertTrial = (): void => {
  showConvertTrialModal.value = true
}

/**
 * Asks to confirm ending the trial, which terminates the service.
 *
 * @returns Nothing.
 */
const askTerminateTrial = (): void => {
  dangerConfirm.value = DangerAction.TerminateTrial
}

/** The header actions, each with its icon; on a phone only the primary one stays a button. */
const headerActions = computed<UiHeaderAction[]>(() => [
  ...(service.value?.status !== ServiceStatus.Terminated && !isPluginOffer.value ? [headerAction(UiActionKind.Open, { label: t('shared.open'), title: t('clients.clientServiceDetail.loginToControlPanel'), pluginIcon: panelPluginIcon.value, variant: UiButtonVariant.Secondary, testid: 'client-service-panel', disabled: !service.value?.account.provisioningRef, loading: ssoLoading.value, onSelect: handleLoginToPanel })] : []),
  headerAction(UiActionKind.View, { label: t('shared.view'), title: t('serviceChangeRequests.viewHistory'), variant: UiButtonVariant.Secondary, testid: 'client-service-plan-changes', to: servicePlanChangesPath(serviceId.value) }),
  ...(canConvertTrial.value ? [headerAction(UiActionKind.Confirm, { label: t('clients.clientServiceDetail.convertTrial'), variant: UiButtonVariant.Secondary, testid: 'client-service-convert-trial', loading: commandLoading.value, onSelect: openConvertTrial })] : []),
  ...(canTerminateTrial.value ? [headerAction(UiActionKind.Delete, { label: t('clients.clientServiceDetail.terminateTrial'), variant: UiButtonVariant.Danger, testid: 'client-service-terminate-trial', loading: commandLoading.value, onSelect: askTerminateTrial })] : []),
  headerAction(UiActionKind.Cancel, { label: t('shared.cancel'), variant: UiButtonVariant.Secondary, testid: 'client-service-cancel', onSelect: handleCancel }),
])

/** The tabs of the page. */
enum ServiceTab {
  /** The hosting account and the module commands, status and termination date. */
  Account = 'account',
  /** What the service is billed, its automation and its addons. */
  Billing = 'billing',
  /** The admin notes. */
  Notes = 'notes',
}

/** The tab on show. */
const tab = ref<ServiceTab>(ServiceTab.Account)

/** The tab strip. */
const tabItems = computed<UiTabItem[]>(() => [
  { value: ServiceTab.Account, label: t('clients.clientServiceDetail.serviceInfo'), testid: 'client-service-tab-account' },
  { value: ServiceTab.Billing, label: t('clients.clientServiceDetail.billing'), testid: 'client-service-tab-billing' },
  { value: ServiceTab.Notes, label: t('shared.adminNotes'), testid: 'client-service-tab-notes' },
])

/** Default billing cycle. */
const DEFAULT_CYCLE = BillingCycle.Monthly

/**
 * Statuses that end the service; moving to one is confirmed like the Terminate command. A service
 * has no Cancelled status (the API's set is Pending, Active, Suspended, Terminated), so Terminated
 * is the only one.
 */
const TERMINAL_STATUSES: ServiceStatus[] = [ServiceStatus.Terminated]

/** The irreversible changes the danger confirmation guards. */
enum DangerAction {
  /** The Terminate module command. */
  Terminate = 'terminate',
  /** Saving the status section with a terminal status. */
  StatusChange = 'status-change',
  /** Reinstalling the account from its package, which wipes its data. */
  Reinstall = 'reinstall',
  /** Cutting a virtual server's power at once, which risks the guest's unsaved data. */
  ForcePowerOff = 'force-power-off',
  /** Ending a free trial, which terminates the service. */
  TerminateTrial = 'terminate-trial',
}

/** Current route, source of the client and service ids. */
const route = useRoute()

/** Router, used by the service switcher. */
const router = useRouter()

/** Services store, the only caller of the service endpoints. */
const store = useServicesStore()

/** Servers store, source of the server dropdown. */
const serversStore = useServersStore()

/** Toasts how a save, a module command or the control panel sign-in ended. */
const feedback = useOutcomeToast()

/** Settings store, source of the product dropdown. */
const settingsStore = useSettingsStore()

/** Client ID from route params. */
const clientId = computed(() => route.params.id as string)

/** Service ID from route params. */
const serviceId = computed(() => route.params.serviceId as string)

/** Fetched service detail, null until loaded (owned by the store). */
const service = computed(() => store.current)

/** Whether the service's virtual server has no root password and is reached only with its SSH key: no password is shown, edited or changed. */
const sshKeyOnly = computed(() => service.value?.account.sshKeyOnly === true)

/** The serving plugin's picture for the Open panel button; undefined (the generic icon) when no plugin serves the server's module or it ships no icon. */
const panelPluginIcon = computed<UiBarPluginIcon | undefined>(() => {
  const plugin = service.value?.server?.panelPlugin
  return plugin?.iconVersion ? { name: plugin.name, iconUrl: pluginIconPath(plugin.id, plugin.iconVersion) } : undefined
})

/** Whether the hard power off is offered: a virtual server whose serving plugin declares the force power off capability. */
const canForcePowerOff = computed<boolean>(() => isVirtualServer.value && service.value?.server?.panelPlugin?.supportsForcePowerOff === true)

/** True while the initial load is in flight (owned by the store). */
const loading = computed(() => store.loading)

/** True while the service is read for the first time: every card of the tab shows its skeleton, drawn from the schema. */
const initialLoading = computed<boolean>(() => loading.value && service.value === null)

/** Error message from the initial load (owned by the store). */
const error = computed(() => store.error)

/** The section whose save is in flight, null when none. */
const saving = ref<ServiceSection | null>(null)

/** True while a module command (suspend/unsuspend/terminate) is in flight. */
const commandLoading = ref(false)

/** Service domain. */
const domain = ref('')

/** Dedicated IP address. */
const dedicatedIp = ref('')

/** Control panel username. */
const username = ref('')

/** Control panel password. */
const password = ref('')

/** Recurring charge amount. */
const recurringAmount = ref(0)

/** Next due date (ISO date string). */
const nextDueDate = ref('')

/** Billing cycle. */
const billingCycle = ref<BillingCycle>(DEFAULT_CYCLE)

/** Payment method. */
const paymentMethod = ref('')

/** Automatic billing toggle; off means staff bill the service by hand and no billing run touches it. */
const autoRenew = ref(true)

/** Override auto-suspend toggle. */
const overrideAutoSuspend = ref(false)

/** Suspend-until date (ISO date string). */
const suspendUntil = ref('')

/** Auto-terminate at end of cycle toggle. */
const autoTerminateEndOfCycle = ref(false)

/** Auto-terminate reason. */
const autoTerminateReason = ref('')

/** Internal admin notes. */
const adminNotes = ref('')

/** Provisioning reference / server. */
const provisioningRef = ref('')

/** First payment amount. */
const firstPaymentAmount = ref(0)

/** Promotion code. */
const promotionCode = ref('')

/** Termination date (ISO date string). */
const terminatedAt = ref('')

/** Status (editable dropdown). */
const status = ref<ServiceStatus>(ServiceStatus.Active)

/** Subscription ID. */
const subscriptionId = ref('')

/** Quantity of units purchased. */
const quantity = ref(1)

/** FK to the assigned server. */
const serverId = ref<number | null>(null)

/** FK to the ordered product (for changing product). */
const productIdRef = ref<number | null>(null)

/** All services for the current client (for service switcher). */
const clientServices = ref<ServiceListItem[]>([])

/** Available servers for dropdown. */
const serverList = computed(() => serversStore.serverOptions)

/** Available products for dropdown. */
const productList = computed(() => settingsStore.products)

/** Whether the change password modal is visible. */
const showChangePasswordModal = ref(false)

/** New password for change password modal. */
const newPassword = ref('')

/** Whether the change package modal is visible. */
const showChangePackageModal = ref(false)

/** New package name for change package modal. */
const newPackage = ref('')

/** The packages the service's server offers; empty when its panel cannot list them, and the dialog then asks for the name by hand. */
const packageNames = ref<string[]>([])

/** True while the packages are being read, before the change package dialog opens. */
const packagesLoading = ref(false)

/** Package options for the UiSelect in the change package dialog. */
const packageOptions = computed(() => packageNames.value.map(name => ({ value: name, label: name })))

/** The sentence above the package field: asks to choose while the dialog shows the panel's package list, to type the name in free-text mode. */
const packagePrompt = computed(() =>
  packageOptions.value.length > 0
    ? t('clients.clientServiceDetail.chooseTheNewHostingPackage')
    : t('clients.clientServiceDetail.enterTheNewHostingPackage'),
)

/** Whether the suspend confirmation modal is visible. */
const showSuspendModal = ref(false)

/** Whether the "Sync with panel" dialog is visible: the confirmation first, then what the sync did. */
const showSyncDialog = ref(false)

/** How to sign in by hand to the panel, shown in its dialog; null while the dialog is closed. */
const panelLoginDetails = ref<PanelLoginDetails | null>(null)

/** The irreversible change waiting for confirmation, null when the prompt is closed. */
const dangerConfirm = ref<DangerAction | null>(null)

/** Whether the trial conversion confirmation is visible. */
const showConvertTrialModal = ref(false)

/** Whether the running trial of an active service can be moved to paid billing now. */
const canConvertTrial = computed<boolean>(() =>
  service.value?.trialStatus === TrialStatus.Active && service.value.status === ServiceStatus.Active)

/** Whether there is an unfinished trial to end: a running one, or one waiting for its first payment. */
const canTerminateTrial = computed<boolean>(() =>
  service.value?.trialStatus === TrialStatus.Active || service.value?.trialStatus === TrialStatus.AwaitingPayment)

/** Whether SSO URL is loading. */
const ssoLoading = ref(false)

/** Status options for the dropdown: only the statuses the domain allows from the current one (`allowedStatuses`). */
const statusOptions = computed(() =>
  SERVICE_STATUS_OPTIONS.filter(option => service.value?.allowedStatuses.includes(option.value)),
)

/** Whether the service is terminated: its status is final, so the status form gives way to the locked note. */
const isTerminated = computed<boolean>(() => service.value?.status === ServiceStatus.Terminated)

/** Whether the service is a licence: its product is of the Licence type, so the licence panel replaces the hosting account commands. */
const isLicence = computed<boolean>(() => settingsStore.products.find((p) => p.id === service.value?.productId)?.type === ProductType.Licence)

/** Whether the service is a TLS certificate: its product is of the Ssl type, so the certificate panel replaces the hosting account commands. */
const isCertificate = computed<boolean>(() => settingsStore.products.find((p) => p.id === service.value?.productId)?.type === ProductType.Ssl)

/** Whether the service is a virtual server: its product is of the Vps type, so the power commands of the platform apply. */
const isVirtualServer = computed<boolean>(() => settingsStore.products.find((p) => p.id === service.value?.productId)?.type === ProductType.Vps)

/** Whether the service is one of a plugin's offers, which is no hosting: it has no server, account or panel. */
const isPluginOffer = computed<boolean>(() => service.value?.isPluginOffer === true)

/** Whether the service has no hosting account to command: a licence and a certificate are kept at a vendor instead, and a plugin's offer is no hosting. */
const hasNoAccount = computed<boolean>(() => isLicence.value || isCertificate.value || isPluginOffer.value)

/** Billing cycle options for the UiSelect dropdown. */
const billingCycleOptions = BILLING_CYCLE_OPTIONS

/** Server options for UiSelect dropdown. */
const serverOptions = computed(() => [
  { value: 0, label: t('shared.none') },
  ...serverList.value.map(s => ({
    value: s.id,
    label: `${s.name} (${s.hostname}, ${serverAccountsLabel(s)})`,
  })),
])

/** Whether the service was bought once: it has no cycle, no recurring amount and nothing to renew or to end with a cycle. */
const isOneTime = computed<boolean>(() => service.value?.billing.isOneTime === true)

/** Product options for UiSelect dropdown: a service stays what it was bought as, a single purchase or a subscription. */
const productOptions = computed(() =>
  productList.value.filter(p => p.isOneTime === isOneTime.value).map(p => ({ value: p.id, label: p.name })),
)

/**
 * The label the service switcher gives a service: its number and product.
 *
 * @param id - The service id.
 * @param productName - The name of the ordered product.
 * @returns The label, for example `#34 Starter`.
 */
const switcherLabel = (id: number, productName: string): string => `#${id} ${productName}`

/** Service switcher options for UiSelect dropdown. */
const serviceSwitcherOptions = computed(() =>
  clientServices.value.map(s => ({
    value: s.id,
    label: switcherLabel(s.id, s.productName),
  })),
)

/**
 * The label of the open service. The options are one lookup page of the client's services, so the open one
 * is not always among them (a long list, a lookup that failed); the select then shows this label instead of its placeholder.
 */
const currentServiceLabel = computed<string | undefined>(() =>
  service.value ? switcherLabel(service.value.id, service.value.productName) : undefined,
)

/** Title of the danger confirmation. */
const dangerTitle = computed<string>(() => {
  switch (dangerConfirm.value) {
    case DangerAction.StatusChange:
      return t('clients.clientServiceDetail.changeStatusTo', { status: status.value })
    case DangerAction.Reinstall:
      return t('clients.clientServiceDetail.reinstallService')
    case DangerAction.ForcePowerOff:
      return t('clients.clientServiceDetail.forcePowerOffTitle')
    case DangerAction.TerminateTrial:
      return t('clients.clientServiceDetail.terminateTrialTitle')
    default:
      return t('clients.clientServiceDetail.terminateService')
  }
})

/** Body of the danger confirmation. */
const dangerMessage = computed<string>(() => {
  switch (dangerConfirm.value) {
    case DangerAction.Reinstall:
      return t('clients.clientServiceDetail.reinstallWarning')
    case DangerAction.ForcePowerOff:
      return t('clients.clientServiceDetail.forcePowerOffWarning')
    case DangerAction.TerminateTrial:
      return t('clients.clientServiceDetail.terminateTrialWarning')
    default:
      return t('clients.clientServiceDetail.thisActionCannotBeUndone')
  }
})

/** Confirm label of the danger confirmation. */
const dangerConfirmLabel = computed<string>(() => {
  switch (dangerConfirm.value) {
    case DangerAction.StatusChange:
      return t('shared.confirm')
    case DangerAction.Reinstall:
      return t('clients.clientServiceDetail.reinstall')
    case DangerAction.ForcePowerOff:
      return t('clients.clientServiceDetail.forcePowerOff')
    case DangerAction.TerminateTrial:
      return t('clients.clientServiceDetail.terminateTrial')
    default:
      return t('clients.clientServiceDetail.terminate')
  }
})

/** True while the confirmed irreversible change runs. */
const dangerLoading = computed<boolean>(() => commandLoading.value || saving.value === ServiceSection.Status)

/**
 * Toasts the outcome of a request that just settled: the success line, or the API's sentence.
 *
 * @param ok - Whether the request was accepted.
 * @param successKey - Locale key of the success line.
 */
const report = (ok: boolean, successKey: string): void => {
  feedback.show(ok ? t(successKey) : store.actionError ?? t('errors.noAnswer'), !ok)
}

/**
 * Populates the hosting account fields from the fetched service detail.
 *
 * @returns Nothing.
 */
const populateHostingAccount = (): void => {
  const s = service.value
  if (!s) {
    return
  }
  serverId.value = s.serverId ?? null
  domain.value = s.domain ?? ''
  provisioningRef.value = s.account.provisioningRef ?? ''
  dedicatedIp.value = s.account.dedicatedIp ?? ''
  username.value = s.account.username ?? ''
  password.value = s.account.password ?? ''
}

/**
 * Populates the billing fields from the fetched service detail.
 *
 * @returns Nothing.
 */
const populateBilling = (): void => {
  const s = service.value
  if (!s) {
    return
  }
  productIdRef.value = s.productId
  quantity.value = s.billing.quantity
  billingCycle.value = s.billing.billingCycle || DEFAULT_CYCLE
  firstPaymentAmount.value = s.billing.firstPaymentAmount
  recurringAmount.value = s.billing.recurringAmount
  nextDueDate.value = toDateInputValue(s.billing.nextDueDate)
  paymentMethod.value = s.billing.paymentMethod ?? ''
  promotionCode.value = s.billing.promotionCode ?? ''
  subscriptionId.value = s.billing.subscriptionId ?? ''
}

/**
 * Populates the automation fields from the fetched service detail.
 *
 * @returns Nothing.
 */
const populateAutomation = (): void => {
  const s = service.value
  if (!s) {
    return
  }
  autoRenew.value = s.billing.autoRenew
  overrideAutoSuspend.value = s.automation.overrideAutoSuspend
  suspendUntil.value = toDateInputValue(s.automation.suspendUntil)
  autoTerminateEndOfCycle.value = s.automation.autoTerminateEndOfCycle
  autoTerminateReason.value = s.automation.autoTerminateReason ?? ''
}

/**
 * Populates the admin notes from the fetched service detail.
 *
 * @returns Nothing.
 */
const populateNotes = (): void => {
  adminNotes.value = service.value?.adminNotes ?? ''
}

/**
 * Populates the status dropdown from the fetched service detail.
 *
 * @returns Nothing.
 */
const populateStatus = (): void => {
  status.value = service.value?.status || ServiceStatus.Active
}

/**
 * Populates the termination date from the fetched service detail.
 *
 * @returns Nothing.
 */
const populateTerminationDate = (): void => {
  terminatedAt.value = toDateInputValue(service.value?.terminatedAt)
}

/** Fills one section's form fields from the fetched service detail, keyed by section. */
const sectionPopulators: Record<ServiceSection, () => void> = {
  [ServiceSection.HostingAccount]: populateHostingAccount,
  [ServiceSection.Billing]: populateBilling,
  [ServiceSection.Automation]: populateAutomation,
  [ServiceSection.Notes]: populateNotes,
  [ServiceSection.Status]: populateStatus,
  [ServiceSection.TerminationDate]: populateTerminationDate,
}

/**
 * Populates every section's form fields from the fetched service detail.
 *
 * @returns Nothing.
 */
const populateForm = (): void => {
  if (!service.value) {
    return
  }
  Object.values(sectionPopulators).forEach(populate => {
    populate()
  })
}

/**
 * Fetches the service detail through the store and populates the whole form.
 *
 * @returns Promise that resolves when the service is loaded.
 */
const fetchService = async (): Promise<void> => {
  if (await store.fetchById(serviceId.value)) {
    populateForm()
  }
}

/**
 * Reloads the service after one section was saved and refreshes only that section's fields, so
 * unsaved edits in the other sections stay.
 *
 * @param section - The section that was saved.
 * @returns Promise that resolves when the service is reloaded.
 */
const refreshSection = async (section: ServiceSection): Promise<void> => {
  if (await store.fetchById(serviceId.value)) {
    sectionPopulators[section]()
  }
}

/**
 * Fetches all services for the current client (service switcher).
 *
 * @returns Promise that resolves when services are loaded.
 */
const fetchClientServices = async (): Promise<void> => {
  clientServices.value = await store.fetchClientServices(clientId.value)
}

/**
 * Resets form to the last saved state.
 *
 * @returns Nothing.
 */
const handleCancel = (): void => {
  populateForm()
}

/**
 * Runs one section's save with its busy flag and toasts the outcome; on success it reloads the service and
 * refreshes only that section's fields. A press while any save runs is ignored: the buttons stay focusable
 * (`aria-disabled`) so keyboard focus is not lost.
 *
 * @param section - The section being saved.
 * @param save - The store call that saves it.
 * @returns Promise that resolves when the save completes.
 */
const saveSection = async (section: ServiceSection, save: () => Promise<boolean>): Promise<void> => {
  if (saving.value !== null) {
    return
  }
  saving.value = section
  const saved = await save()
  saving.value = null
  report(saved, 'shared.changesSavedSuccessfully')
  if (saved) {
    await refreshSection(section)
  }
}

/**
 * Saves the hosting account section: server, domain, panel reference, dedicated IP and credentials.
 *
 * @returns Promise that resolves when the save completes.
 */
const saveHostingAccount = (): Promise<void> =>
  saveSection(ServiceSection.HostingAccount, () => store.updateHostingAccount(serviceId.value, {
    serverId: serverId.value,
    domain: domain.value.trim() || null,
    provisioningRef: provisioningRef.value.trim() || null,
    dedicatedIp: dedicatedIp.value.trim() || null,
    username: username.value.trim() || null,
    password: sshKeyOnly.value ? null : password.value.trim() || null,
  }))

/**
 * Saves the billing section: product, quantity, cycle, amounts, next due date and payment references.
 *
 * @returns Promise that resolves when the save completes.
 */
const saveBillingTerms = async (): Promise<void> => {
  if (productIdRef.value === null) {
    return
  }
  const productId = productIdRef.value
  await saveSection(ServiceSection.Billing, () => store.updateBillingTerms(serviceId.value, {
    productId,
    quantity: quantity.value,
    billingCycle: billingCycle.value,
    firstPaymentAmount: firstPaymentAmount.value,
    recurringAmount: recurringAmount.value,
    nextRenewalAt: nextDueDate.value || null,
    paymentMethod: paymentMethod.value.trim() || null,
    promotionCode: promotionCode.value.trim() || null,
    subscriptionId: subscriptionId.value.trim() || null,
  }))
}

/**
 * Saves the automation section. A hold date or a reason is only sent with its switch on, which is
 * what the API accepts.
 *
 * @returns Promise that resolves when the save completes.
 */
const saveAutomation = (): Promise<void> =>
  saveSection(ServiceSection.Automation, () => store.updateAutomation(serviceId.value, {
    autoRenew: autoRenew.value,
    overrideAutoSuspend: overrideAutoSuspend.value,
    suspendUntil: overrideAutoSuspend.value && suspendUntil.value ? suspendUntil.value : null,
    autoTerminateEndOfCycle: autoTerminateEndOfCycle.value,
    autoTerminateReason: autoTerminateEndOfCycle.value ? autoTerminateReason.value.trim() || null : null,
  }))

/**
 * Saves the admin notes.
 *
 * @returns Promise that resolves when the save completes.
 */
const saveNotes = (): Promise<void> =>
  saveSection(ServiceSection.Notes, () => store.updateNotes(serviceId.value, {
    adminNotes: adminNotes.value.trim() || null,
  }))

/**
 * Moves the service to the status chosen in the dropdown.
 *
 * @returns Promise that resolves when the change completes.
 */
const applyStatus = (): Promise<void> =>
  saveSection(ServiceSection.Status, () => store.changeStatus(serviceId.value, status.value))

/**
 * Saves the status section; a terminal status (see {@link TERMINAL_STATUSES}) opens the danger
 * confirmation first.
 *
 * @returns Promise that resolves when the change completes or the prompt is open.
 */
const saveStatus = async (): Promise<void> => {
  if (saving.value !== null) {
    return
  }
  if (TERMINAL_STATUSES.includes(status.value)) {
    dangerConfirm.value = DangerAction.StatusChange
    return
  }
  await applyStatus()
}

/**
 * Corrects the termination date of a terminated service.
 *
 * @returns Promise that resolves when the save completes.
 */
const saveTerminationDate = async (): Promise<void> => {
  if (!terminatedAt.value) {
    return
  }
  const date = terminatedAt.value
  await saveSection(ServiceSection.TerminationDate, () => store.correctTerminationDate(serviceId.value, date))
}

/**
 * Opens the service's control panel: through the single sign on address the panel issues, in a new browser tab, or, for a panel that
 * cannot sign anybody in, in the dialog that shows how to sign in by hand. A refusal is toasted with the API's own sentence.
 *
 * @returns Promise that resolves when the way into the panel has been read.
 */
const handleLoginToPanel = async (): Promise<void> => {
  ssoLoading.value = true
  const entry = await store.fetchPanelEntry(serviceId.value)
  ssoLoading.value = false
  if (entry === null) {
    feedback.show(store.actionError ?? t('errors.noAnswer'), true)
    return
  }
  if (entry.kind === PanelEntryKind.LoginDetails) {
    panelLoginDetails.value = entry.details
    return
  }
  window.open(entry.url, '_blank')
}

/**
 * Runs a provisioning command with the shared busy flag, toasts its outcome and reloads the service
 * when it succeeds.
 *
 * @param command - The store call to run.
 * @param successKey - Locale key of the line shown when the command is accepted.
 * @returns Promise that resolves with whether the command succeeded.
 */
const runCommand = async (command: () => Promise<boolean>, successKey: string): Promise<boolean> => {
  commandLoading.value = true
  const ok = await command()
  commandLoading.value = false
  report(ok, successKey)
  if (ok) {
    await fetchService()
  }
  return ok
}

/**
 * Provisions a pending service on the hosting server.
 *
 * @returns Promise that resolves when provisioning completes.
 */
const handleProvision = async (): Promise<void> => {
  await runCommand(() => store.provision(serviceId.value), 'clients.clientServiceDetail.provisioned')
}

/**
 * Changes the hosting account password via the provisioning server.
 *
 * @returns Promise that resolves when the password is changed.
 */
const handleChangePassword = async (): Promise<void> => {
  if (!newPassword.value.trim()) {
    return
  }
  if (await runCommand(() => store.changePassword(serviceId.value, newPassword.value), 'clients.clientServiceDetail.passwordChanged')) {
    showChangePasswordModal.value = false
    newPassword.value = ''
  }
}

/**
 * Opens the change package dialog once the server's packages are read, so it opens with a choice to make or, for a panel that cannot
 * list them, with the field to type in.
 *
 * @returns Promise that resolves when the dialog is open.
 */
const openChangePackage = async (): Promise<void> => {
  newPackage.value = ''
  packagesLoading.value = true
  packageNames.value = await store.fetchPackages(serviceId.value)
  packagesLoading.value = false
  showChangePackageModal.value = true
}

/**
 * Changes the hosting package via the provisioning server.
 *
 * @returns Promise that resolves when the package is changed.
 */
const handleChangePackage = async (): Promise<void> => {
  if (!newPackage.value.trim()) {
    return
  }
  if (await runCommand(() => store.changePackage(serviceId.value, newPackage.value), 'clients.clientServiceDetail.packageChanged')) {
    showChangePackageModal.value = false
    newPackage.value = ''
  }
}

/**
 * Opens the "Sync with panel" dialog on its confirmation, forgetting what an earlier sync did.
 *
 * @returns Nothing.
 */
const openSyncDialog = (): void => {
  store.clearSyncResult()
  showSyncDialog.value = true
}

/**
 * Reconciles the service with its hosting panel and re-fetches the detail, so the assigned IP address shows what the
 * panel reported. The dialog stays open on the per-field result; a refused sync closes it and shows its sentence.
 *
 * @param pushPassword - Whether the stored password is also set on the panel.
 * @returns Promise that resolves when the sync completes.
 */
const handleSync = async (pushPassword: boolean): Promise<void> => {
  if (!(await runCommand(() => store.syncWithPanel(serviceId.value, pushPassword), 'clients.clientServiceDetail.syncedWithPanel'))) {
    showSyncDialog.value = false
  }
}

/**
 * Suspends the service via the API and re-fetches the detail.
 *
 * @returns Promise that resolves when the action completes.
 */
const handleSuspend = async (): Promise<void> => {
  showSuspendModal.value = false
  await runCommand(() => store.suspend(serviceId.value, ServiceChangeReason.Suspended), 'clients.clientServiceDetail.suspended')
}

/**
 * Unsuspends the service via the API and re-fetches the detail.
 *
 * @returns Promise that resolves when the action completes.
 */
const handleUnsuspend = async (): Promise<void> => {
  await runCommand(() => store.unsuspend(serviceId.value), 'clients.clientServiceDetail.unsuspended')
}

/**
 * Terminates the service via the API and re-fetches the detail.
 *
 * @returns Promise that resolves when the action completes.
 */
const handleTerminate = async (): Promise<void> => {
  await runCommand(() => store.terminate(serviceId.value, ServiceChangeReason.Terminated), 'clients.clientServiceDetail.terminated')
}

/**
 * Runs the irreversible change the operator confirmed, then closes the prompt.
 *
 * @returns Promise that resolves when the change completes.
 */
const confirmDanger = async (): Promise<void> => {
  if (dangerConfirm.value === DangerAction.StatusChange) {
    await applyStatus()
  } else if (dangerConfirm.value === DangerAction.Reinstall) {
    await runCommand(() => store.reinstall(serviceId.value), 'clients.clientServiceDetail.reinstalled')
  } else if (dangerConfirm.value === DangerAction.ForcePowerOff) {
    await runCommand(() => store.forcePowerOff(serviceId.value), 'clients.clientServiceDetail.forcePoweredOff')
  } else if (dangerConfirm.value === DangerAction.TerminateTrial) {
    await runCommand(() => store.terminateTrial(serviceId.value), 'clients.clientServiceDetail.trialTerminated')
  } else if (dangerConfirm.value === DangerAction.Terminate) {
    await handleTerminate()
  }
  dangerConfirm.value = null
}

/**
 * Converts the confirmed trial to paid billing, then closes the prompt.
 *
 * @returns Promise that resolves when the change completes.
 */
const confirmConvertTrial = async (): Promise<void> => {
  await runCommand(() => store.convertTrial(serviceId.value), 'clients.clientServiceDetail.trialConverted')
  showConvertTrialModal.value = false
}

/** Closes the danger confirmation; ignored while the confirmed change runs. */
const dismissDanger = (): void => {
  if (!dangerLoading.value) {
    dangerConfirm.value = null
  }
}

/**
 * Opens another service of the same client from the switcher.
 *
 * @param val - The service id.
 * @returns Nothing.
 */
const switchService = (val: number): void => {
  router.push(clientItemPath(clientId.value, ClientSection.Services, val))
}

/**
 * Stores the server chosen in the dropdown; zero means "none".
 *
 * @param val - The chosen server id.
 * @returns Nothing.
 */
const setServer = (val: number): void => {
  serverId.value = val === 0 ? null : val
}

// Re-fetch service when navigating via the service switcher
watch(serviceId, () => {
  fetchService()
})

onMounted(() => {
  fetchService()
  fetchClientServices()
  serversStore.fetchServerOptions()
  settingsStore.fetchProducts()
})
</script>

<template>
  <UiStack>
    <UiAlert v-if="error && !service" :variant="UiTone.Danger" data-testid="client-service-error">
      {{ error }}
    </UiAlert>

    <template v-else>
      <UiStack :aria-busy="initialLoading ? 'true' : undefined">
        <UiPageHeader :actions="headerActions"
          :title="service ? t('clients.clientServiceDetail.serviceIdProductname', { id: service.id, productName: service.productName }) : undefined"
          :loading="!service"
          :crumbs="clientCrumbs(clientId, ClientSection.Services, service ? t('clients.clientServiceDetail.serviceIdProductname', { id: service.id, productName: service.productName }) : undefined)"
          :data-testid="service ? 'client-service-header' : 'client-service-loading'"
        >
          <template #badge>
            <UiStack v-if="service" :direction="UiDirection.Row" :gap="UiGap.Xs" :align="UiAlignItems.Center" wrap>
              <UiBadge :tone="serviceStatusTone(service.status)" data-testid="client-service-status-badge">
                {{ statusLabel(SERVICE_STATUS_OPTIONS, service.status) }}
              </UiBadge>
              <ServiceTrialBadge :status="service.trialStatus" :days-left="service.trialDaysLeft" testid="client-service-trial-badge" />
            </UiStack>
          </template>
          <UiStack v-if="clientServices.length > 1" :direction="UiDirection.Row" wrap :align="UiAlignItems.Center">
            <UiSelect
              data-testid="client-service-switcher"
              :model-value="Number(serviceId)"
              :options="serviceSwitcherOptions"
              :value-label="currentServiceLabel"
              :placeholder="t('shared.productService')"
              searchable
              @update:model-value="switchService"
            />
          </UiStack>
        </UiPageHeader>

        <UiTabs v-model="tab" :items="tabItems" :aria-label="t('clients.clientServiceDetail.serviceInfo')" />

        <UiDetailCards v-if="tab === ServiceTab.Account" :columns="schema.columns" :loading="initialLoading">
          <template #card-hosting>
            <UiForm
              stacked
              :aria-busy="saving === ServiceSection.HostingAccount"
              data-testid="client-service-hosting-form"
              @submit="saveHostingAccount"
            >
              <UiGrid :columns="2" :gap="UiGap.Sm" container>
                <UiStack :gap="UiGap.Xs">
                  <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.order') }}</UiLabel>
                  <UiLink v-if="service?.orderId" :variant="UiButtonVariant.Link" :to="orderPath(service.orderId)" data-testid="client-service-order">
                    {{ service.orderNumber }}
                  </UiLink>
                  <UiText v-else :tone="UiTextTone.Secondary" data-testid="client-service-order-none">{{ EMPTY_VALUE }}</UiText>
                </UiStack>
                <UiStack v-if="service?.trialEndsAt" :gap="UiGap.Xs" data-testid="client-service-trial-end">
                  <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.trialEnds') }}</UiLabel>
                  <UiText :tone="UiTextTone.Secondary">{{ formatDate(service.trialEndsAt) }}</UiText>
                </UiStack>
                <UiStack v-if="service?.locationId" :gap="UiGap.Xs" data-testid="client-service-location">
                  <UiLabel :variant="UiLabelVariant.Field">{{ t('clients.clientServiceDetail.location') }}</UiLabel>
                  <UiText :tone="UiTextTone.Secondary">
                    <ServiceLocationName :product-id="service.productId" :location-id="service.locationId" />
                  </UiText>
                </UiStack>
                <template v-if="!isPluginOffer">
                  <UiField :label="t('clients.clientServiceDetail.server')">
                    <UiSelect
                      data-testid="client-service-server"
                      :model-value="serverId ?? 0"
                      :options="serverOptions"
                      :placeholder="t('clients.clientServiceDetail.server')"
                      searchable
                      @update:model-value="setServer"
                    />
                  </UiField>
                  <UiField :label="t('shared.domain')">
                    <template #default="{ id }">
                      <UiInput
                        :id="id"
                        v-model="domain"
                        :type="UiInputType.Text"
                        :placeholder="t('shared.examples.domain')"
                        data-testid="client-service-domain"
                      />
                    </template>
                  </UiField>
                  <UiField :label="t('clients.clientServiceDetail.provisioningRef')">
                    <template #default="{ id }">
                      <UiInput
                        :id="id"
                        v-model="provisioningRef"
                        :type="UiInputType.Text"
                        :placeholder="t('shared.examples.hostingAccount')"
                        data-testid="client-service-provisioning-ref"
                      />
                    </template>
                  </UiField>
                  <UiField :label="t('clients.clientServiceDetail.dedicatedIp')">
                    <template #default="{ id }">
                      <UiInput
                        :id="id"
                        v-model="dedicatedIp"
                        :type="UiInputType.Text"
                        :placeholder="t('shared.examples.ipAddress')"
                        data-testid="client-service-dedicated-ip"
                      />
                    </template>
                  </UiField>
                  <UiField :label="t('shared.username')">
                    <template #default="{ id }">
                      <UiInput
                        :id="id"
                        v-model="username"
                        :type="UiInputType.Text"
                        :placeholder="t('shared.examples.hostingUser')"
                        data-testid="client-service-username"
                      />
                    </template>
                  </UiField>
                  <UiField v-if="!sshKeyOnly" :label="t('shared.password')">
                    <template #default="{ id }">
                      <UiInput
                        :id="id"
                        v-model="password"
                        :type="UiInputType.Password"
                        placeholder="********"
                        data-testid="client-service-password"
                      />
                    </template>
                  </UiField>
                  <UiField v-else :label="t('clients.clientServiceDetail.sshKeyOnly.title')">
                    <template #default>
                      <UiText :tone="UiTextTone.Muted" data-testid="client-service-ssh-key-only">
                        {{ t('clients.clientServiceDetail.sshKeyOnly.notice') }}
                      </UiText>
                    </template>
                  </UiField>
                </template>
              </UiGrid>
              <UiButton v-if="!isPluginOffer" :action="UiActionKind.Save"
                :type="UiButtonType.Submit"
                :variant="UiButtonVariant.Primary"
                :aria-disabled="saving !== null"
                data-testid="client-service-save-hosting"
              >
                {{ t('shared.save') }}
              </UiButton>
            </UiForm>
          </template>

          <template #card-commands>
            <UiText v-if="isTerminated" :tone="UiTextTone.Muted" data-testid="client-service-status-locked">
              {{ t('clients.clientServiceDetail.statusLocked') }}
            </UiText>

            <UiForm
              v-else
              :aria-busy="saving === ServiceSection.Status"
              data-testid="client-service-status-form"
              @submit="saveStatus"
            >
              <UiFieldRow>
                <UiField :label="t('shared.status')">
                  <UiSelect data-testid="client-service-status" v-model="status" :options="statusOptions" :placeholder="t('shared.status')" />
                </UiField>
                <UiButton :action="UiActionKind.Save"
                  :type="UiButtonType.Submit"
                  :variant="UiButtonVariant.Secondary"
                  :disabled="!service || status === service.status"
                  :aria-disabled="saving !== null"
                  data-testid="client-service-status-save"
                >
                  {{ t('shared.save') }}
                </UiButton>
              </UiFieldRow>
            </UiForm>

            <UiForm
              v-if="isTerminated"
              :aria-busy="saving === ServiceSection.TerminationDate"
              data-testid="client-service-termination-form"
              @submit="saveTerminationDate"
            >
              <UiStack>
                <UiText :tone="UiTextTone.Muted">
                  {{ t('clients.clientServiceDetail.serviceTerminated') }}
                </UiText>
                <UiFieldRow>
                  <UiField :label="t('clients.clientServiceDetail.terminationDate')">
                    <UiDatePicker v-model="terminatedAt" data-testid="client-service-termination-date" />
                  </UiField>
                  <UiButton :action="UiActionKind.Save"
                    :type="UiButtonType.Submit"
                    :variant="UiButtonVariant.Secondary"
                    :disabled="!terminatedAt"
                    :aria-disabled="saving !== null"
                    data-testid="client-service-save-termination-date"
                  >
                    {{ t('shared.save') }}
                  </UiButton>
                </UiFieldRow>
                <UiText v-if="service?.platformRemovalScheduledAt"
                  :tone="UiTextTone.Muted"
                  data-testid="client-service-platform-removal"
                >
                  {{ t('clients.clientServiceDetail.platformRemovalScheduledAt') }}
                  {{ formatDate(service.platformRemovalScheduledAt) }}
                </UiText>
              </UiStack>
            </UiForm>

            <UiStack v-else :direction="UiDirection.Row" wrap :gap="UiGap.Sm">
              <template v-if="service?.status === ServiceStatus.Pending">
                <UiButton v-if="!isPluginOffer" :action="UiActionKind.AddRow"
                  :type="UiButtonType.Button"
                  :variant="UiButtonVariant.Secondary"
                  :loading="commandLoading"
                  data-testid="client-service-create"
                  @click="handleProvision"
                >
                  {{ t('shared.create') }}
                </UiButton>
                <UiButton :action="UiActionKind.Delete"
                  :type="UiButtonType.Button"
                  :variant="UiButtonVariant.Danger"
                  :loading="commandLoading"
                  data-testid="client-service-terminate"
                  @click="dangerConfirm = DangerAction.Terminate"
                >
                  {{ t('clients.clientServiceDetail.terminate') }}
                </UiButton>
              </template>

              <template v-else-if="service?.status === ServiceStatus.Active">
                <UiButton :action="UiActionKind.Stop"
                  :type="UiButtonType.Button"
                  :variant="UiButtonVariant.Secondary"
                  :loading="commandLoading"
                  data-testid="client-service-suspend"
                  @click="showSuspendModal = true"
                >
                  {{ t('clients.clientServiceDetail.suspend') }}
                </UiButton>
                <UiButton :action="UiActionKind.Delete"
                  :type="UiButtonType.Button"
                  :variant="UiButtonVariant.Danger"
                  :loading="commandLoading"
                  data-testid="client-service-terminate"
                  @click="dangerConfirm = DangerAction.Terminate"
                >
                  {{ t('clients.clientServiceDetail.terminate') }}
                </UiButton>
                <UiButton v-if="!hasNoAccount" :action="UiActionKind.Edit"
                  :type="UiButtonType.Button"
                  :variant="UiButtonVariant.Secondary"
                  :loading="commandLoading || packagesLoading"
                  :disabled="!service.account.provisioningRef"
                  data-testid="client-service-change-package"
                  @click="openChangePackage"
                >
                  {{ t('clients.clientServiceDetail.changePackage') }}
                </UiButton>
                <UiButton v-if="!hasNoAccount && !sshKeyOnly" :action="UiActionKind.Edit"
                  :type="UiButtonType.Button"
                  :variant="UiButtonVariant.Secondary"
                  :loading="commandLoading"
                  :disabled="!service.account.provisioningRef"
                  data-testid="client-service-change-password"
                  @click="showChangePasswordModal = true"
                >
                  {{ t('shared.changePassword') }}
                </UiButton>
                <UiButton v-if="!hasNoAccount" :action="UiActionKind.Refresh"
                  :type="UiButtonType.Button"
                  :variant="UiButtonVariant.Danger"
                  :loading="commandLoading"
                  :disabled="!service.account.provisioningRef"
                  data-testid="client-service-reinstall"
                  @click="dangerConfirm = DangerAction.Reinstall"
                >
                  {{ t('clients.clientServiceDetail.reinstall') }}
                </UiButton>
                <UiButton v-if="canForcePowerOff" :action="UiActionKind.Stop"
                  :type="UiButtonType.Button"
                  :variant="UiButtonVariant.Danger"
                  :loading="commandLoading"
                  :disabled="!service.account.provisioningRef"
                  data-testid="client-service-force-power-off"
                  @click="dangerConfirm = DangerAction.ForcePowerOff"
                >
                  {{ t('clients.clientServiceDetail.forcePowerOff') }}
                </UiButton>
              </template>

              <template v-else-if="service?.status === ServiceStatus.Suspended">
                <UiButton :action="UiActionKind.Refresh"
                  :type="UiButtonType.Button"
                  :variant="UiButtonVariant.Secondary"
                  :loading="commandLoading"
                  data-testid="client-service-unsuspend"
                  @click="handleUnsuspend"
                >
                  {{ t('clients.clientServiceDetail.unsuspend') }}
                </UiButton>
                <UiButton :action="UiActionKind.Delete"
                  :type="UiButtonType.Button"
                  :variant="UiButtonVariant.Danger"
                  :loading="commandLoading"
                  data-testid="client-service-terminate"
                  @click="dangerConfirm = DangerAction.Terminate"
                >
                  {{ t('clients.clientServiceDetail.terminate') }}
                </UiButton>
              </template>

              <UiButton
                v-if="!hasNoAccount && (service?.status === ServiceStatus.Active || service?.status === ServiceStatus.Suspended)"
                :action="UiActionKind.Refresh"
                type="button"
                :variant="UiButtonVariant.Secondary"
                :loading="commandLoading"
                :disabled="!service.account.provisioningRef"
                data-testid="client-service-sync-panel"
                @click="openSyncDialog"
              >
                {{ t('clients.clientServiceDetail.syncWithPanel') }}
              </UiButton>
            </UiStack>

            <ServiceLicencePanel
              v-if="isLicence && service"
              :service-id="service.id"
              :service-status="service.status"
              :stored-binding="service.licenceBinding"
              @rebound="fetchService"
            />

            <ServiceCertificatePanel
              v-if="isCertificate && service"
              :service-id="service.id"
              :service-status="service.status"
              @changed="fetchService"
            />
          </template>
        </UiDetailCards>

        <UiDetailCards v-else-if="tab === ServiceTab.Billing" :columns="BILLING_COLUMNS" :loading="initialLoading">
          <template #card-billing>
            <UiForm
              stacked
              :aria-busy="saving === ServiceSection.Billing"
              data-testid="client-service-billing-form"
              @submit="saveBillingTerms"
            >
              <UiField :label="t('shared.productService')">
                <UiSelect
                  data-testid="client-service-product"
                  v-model="productIdRef"
                  :options="productOptions"
                  :placeholder="t('shared.productService')"
                  searchable
                />
              </UiField>
              <UiField :label="t('clients.clientServiceDetail.quantity')">
                <UiNumberInput data-testid="client-service-quantity" v-model="quantity" :min="1" placeholder="1" />
              </UiField>
              <UiGrid :columns="2" :gap="UiGap.Sm" container>
                <UiStack :gap="UiGap.Xs">
                  <UiLabel :variant="UiLabelVariant.Field">{{ t('shared.registrationDate') }}</UiLabel>
                  <UiText :tone="UiTextTone.Secondary" data-testid="client-service-registered">{{ formatDate(service?.createdAt) }}</UiText>
                </UiStack>
                <UiField :label="t('clients.clientServiceDetail.firstPaymentAmount')">
                  <UiNumberInput data-testid="client-service-first-payment" v-model="firstPaymentAmount" :step="0.01" :min="0" placeholder="0.00" />
                </UiField>
                <template v-if="!isOneTime">
                  <UiField :label="t('clients.clientServiceDetail.recurringAmount')">
                    <UiNumberInput data-testid="client-service-recurring" v-model="recurringAmount" :step="0.01" :min="0" placeholder="0.00" />
                  </UiField>
                  <UiField :label="t('shared.nextDueDate')">
                    <UiDatePicker v-model="nextDueDate" />
                  </UiField>
                  <UiField :label="t('shared.billingCycle')">
                    <UiSelect data-testid="client-service-billing-cycle" v-model="billingCycle" :options="billingCycleOptions" :placeholder="t('shared.billingCycle')" />
                  </UiField>
                </template>
                <UiStack v-else :gap="UiGap.Xs">
                  <UiLabel :variant="UiLabelVariant.Field">{{ t('shared.billingCycle') }}</UiLabel>
                  <UiText :tone="UiTextTone.Secondary" data-testid="client-service-one-time">{{ t('shared.oneTime') }}</UiText>
                </UiStack>
                <UiField :label="t('shared.paymentMethod')">
                  <template #default="{ id }">
                    <UiInput
                      :id="id"
                      v-model="paymentMethod"
                      :type="UiInputType.Text"
                      :placeholder="t('shared.paymentMethod')"
                      data-testid="client-service-payment-method"
                    />
                  </template>
                </UiField>
                <UiField :label="t('clients.clientServiceDetail.promotionCode')">
                  <template #default="{ id }">
                    <UiInput
                      :id="id"
                      v-model="promotionCode"
                      :type="UiInputType.Text"
                      :placeholder="t('shared.examples.promoCode')"
                      data-testid="client-service-promotion"
                    />
                  </template>
                </UiField>
              </UiGrid>
              <UiField :label="t('clients.clientServiceDetail.subscriptionId')">
                <template #default="{ id }">
                  <UiInput
                    :id="id"
                    v-model="subscriptionId"
                    :type="UiInputType.Text"
                    :placeholder="t('shared.examples.subscriptionId')"
                    data-testid="client-service-subscription"
                  />
                </template>
              </UiField>
              <UiButton :action="UiActionKind.Save"
                :type="UiButtonType.Submit"
                :variant="UiButtonVariant.Primary"
                :disabled="productIdRef === null"
                :aria-disabled="saving !== null"
                data-testid="client-service-save-billing"
              >
                {{ t('shared.save') }}
              </UiButton>
            </UiForm>
          </template>

          <template #card-automation>
            <UiForm
              stacked
              :aria-busy="saving === ServiceSection.Automation"
              data-testid="client-service-automation-form"
              @submit="saveAutomation"
            >
              <UiLabel v-if="!isOneTime" :variant="UiLabelVariant.Inline">
                <UiToggle v-model="autoRenew" data-testid="client-service-auto-renew" />
                {{ t('clients.clientServiceDetail.autoRenew') }}
              </UiLabel>
              <UiLabel :variant="UiLabelVariant.Inline">
                <UiToggle v-model="overrideAutoSuspend" data-testid="client-service-override-suspend" />
                {{ t('clients.clientServiceDetail.overrideAutoSuspend') }}
              </UiLabel>
              <UiField v-if="overrideAutoSuspend" :label="t('clients.clientServiceDetail.suspendUntil')">
                <UiDatePicker v-model="suspendUntil" />
              </UiField>
              <UiLabel v-if="!isOneTime" :variant="UiLabelVariant.Inline">
                <UiToggle v-model="autoTerminateEndOfCycle" data-testid="client-service-auto-terminate" />
                {{ t('clients.clientServiceDetail.autoTerminateEndOfCycle') }}
              </UiLabel>
              <UiField v-if="autoTerminateEndOfCycle" :label="t('clients.clientServiceDetail.terminationReason')">
                <template #default="{ id }">
                  <UiInput
                    :id="id"
                    v-model="autoTerminateReason"
                    :type="UiInputType.Text"
                    :placeholder="t('clients.clientServiceDetail.reasonForAutoTermination')"
                    data-testid="client-service-terminate-reason"
                  />
                </template>
              </UiField>
              <UiButton :action="UiActionKind.Save"
                :type="UiButtonType.Submit"
                :variant="UiButtonVariant.Primary"
                :aria-disabled="saving !== null"
                data-testid="client-service-save-automation"
              >
                {{ t('shared.save') }}
              </UiButton>
            </UiForm>
          </template>

          <template #card-addons>
            <UiText :tone="UiTextTone.Muted">{{ t('clients.clientServiceDetail.noAddonsFound') }}</UiText>
          </template>
        </UiDetailCards>

        <UiDetailCards v-else :columns="NOTES_COLUMNS" :loading="initialLoading">
          <template #card-notes>
            <UiForm
              stacked
              :aria-busy="saving === ServiceSection.Notes"
              data-testid="client-service-notes-form"
              @submit="saveNotes"
            >
              <UiTextarea
                v-model="adminNotes"
                rows="6"
                :placeholder="t('shared.internalNotesVisibleOnlyTo')"
                data-testid="client-service-admin-notes"
              />
              <UiButton :action="UiActionKind.Save"
                :type="UiButtonType.Submit"
                :variant="UiButtonVariant.Primary"
                :aria-disabled="saving !== null"
                data-testid="client-service-save-notes"
              >
                {{ t('shared.save') }}
              </UiButton>
            </UiForm>
          </template>
        </UiDetailCards>
      </UiStack>

      <PluginSlot v-if="service" :key="service.id" :slot-id="PluginSlotId.AdminServicePanels" :context="{ serviceId: service.id }" />

      <UiDialog
        v-if="showChangePasswordModal"
        :title="t('shared.changePassword')"
        @close="showChangePasswordModal = false"
      >
        <UiText :tone="UiTextTone.Secondary">{{ t('clients.clientServiceDetail.enterANewPasswordFor') }}</UiText>
        <UiField :label="t('clients.clientServiceDetail.newPassword')">
          <template #default="{ id }">
            <UiInput
              :id="id"
              v-model="newPassword"
              :type="UiInputType.Password"
              :placeholder="t('clients.clientServiceDetail.enterNewPassword')"
              data-testid="client-service-new-password"
            />
          </template>
        </UiField>
        <template #footer>
          <UiButton :action="UiActionKind.Cancel"
            :variant="UiButtonVariant.Secondary"
            data-testid="client-service-password-cancel"
            @click="showChangePasswordModal = false"
          >
            {{ t('shared.cancel') }}
          </UiButton>
          <UiButton :action="UiActionKind.Confirm"
            :variant="UiButtonVariant.Primary"
            :disabled="!newPassword.trim()"
            :loading="commandLoading"
            data-testid="client-service-password-confirm"
            @click="handleChangePassword"
          >
            {{ t('shared.confirm') }}
          </UiButton>
        </template>
      </UiDialog>

      <UiDialog
        v-if="showChangePackageModal"
        :title="t('clients.clientServiceDetail.changePackage')"
        @close="showChangePackageModal = false"
      >
        <UiText :tone="UiTextTone.Secondary" data-testid="client-service-package-prompt">{{ packagePrompt }}</UiText>
        <UiField :label="t('clients.clientServiceDetail.packageName')">
          <template #default="{ id }">
            <UiSelect
              v-if="packageOptions.length > 0"
              :id="id"
              v-model="newPackage"
              :options="packageOptions"
              :placeholder="t('clients.clientServiceDetail.choosePackage')"
              searchable
              data-testid="client-service-package-select"
            />
            <UiInput
              v-else
              :id="id"
              v-model="newPackage"
              :type="UiInputType.Text"
              :placeholder="t('clients.clientServiceDetail.eGStarterPlan')"
              data-testid="client-service-new-package"
            />
          </template>
        </UiField>
        <template #footer>
          <UiButton :action="UiActionKind.Cancel"
            :variant="UiButtonVariant.Secondary"
            data-testid="client-service-package-cancel"
            @click="showChangePackageModal = false"
          >
            {{ t('shared.cancel') }}
          </UiButton>
          <UiButton :action="UiActionKind.Confirm"
            :variant="UiButtonVariant.Primary"
            :disabled="!newPackage.trim()"
            :loading="commandLoading"
            data-testid="client-service-package-confirm"
            @click="handleChangePackage"
          >
            {{ t('shared.confirm') }}
          </UiButton>
        </template>
      </UiDialog>

      <ServicePanelLoginDialog
        v-if="panelLoginDetails !== null"
        :details="panelLoginDetails"
        @close="panelLoginDetails = null"
      />

      <ServicePanelSyncDialog
        v-if="showSyncDialog"
        :loading="commandLoading"
        :result="store.syncResult"
        @confirm="handleSync"
        @close="showSyncDialog = false"
      />

      <UiDialog
        v-if="showConvertTrialModal"
        :variant="UiDialogVariant.Confirm"
        :title="t('clients.clientServiceDetail.convertTrialTitle')"
        :message="t('clients.clientServiceDetail.convertTrialWarning')"
        :confirm-label="t('clients.clientServiceDetail.convertTrial')"
        :loading="commandLoading"
        :tone="UiTone.Warning"
        @confirm="confirmConvertTrial"
        @close="showConvertTrialModal = false"
      />

      <UiDialog
        v-if="showSuspendModal"
        :variant="UiDialogVariant.Confirm"
        :title="t('clients.clientServiceDetail.suspendService')"
        :message="t('clients.clientServiceDetail.areYouSureYouWant')"
        :confirm-label="t('clients.clientServiceDetail.suspend')"
        :loading="commandLoading"
        :tone="UiTone.Warning"
        @confirm="handleSuspend"
        @close="showSuspendModal = false"
      />

      <UiDialog
        v-if="dangerConfirm !== null"
        :variant="UiDialogVariant.Confirm"
        :title="dangerTitle"
        :message="dangerMessage"
        :confirm-label="dangerConfirmLabel"
        :loading="dangerLoading"
        :tone="UiTone.Danger"
        @confirm="confirmDanger"
        @close="dismissDanger"
      />
    </template>
  </UiStack>
</template>
