<script setup lang="ts">
/**
 * Dialog for creating or editing a provisioning server.
 *
 * Organized in three tabs: General, Nameservers, Server Details. Emits `saved` with the payload on
 * submit and `close` on cancel. Validation belongs to the server: a refusal comes back through the
 * `error` and `fieldErrors` props as the sentences the API returned, and the dialog switches to the
 * tab that holds the first refused field.
 */
import { computed, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { moduleLabel, moduleOptionLabel } from '@/types/server'
import type { ServerDto, ServerModuleOptionDto, ServerPayload } from '@/types/server'
import type { UiTabItem } from '@/utils/ui/tabs'
import ServerPluginSettingsFields from '@/components/servers/ServerPluginSettingsFields.vue'
import UiSecretField from '@/components/ui/UiSecretField.vue'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiField from '@/components/ui/UiField.vue'
import UiForm from '@/components/ui/UiForm.vue'
import UiGrid from '@/components/ui/UiGrid.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiLabel from '@/components/ui/UiLabel.vue'
import UiLimitField from '@/components/ui/UiLimitField.vue'
import UiNumberInput from '@/components/ui/UiNumberInput.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiTabs from '@/components/ui/UiTabs.vue'
import UiText from '@/components/ui/UiText.vue'
import UiTextarea from '@/components/ui/UiTextarea.vue'
import UiToggle from '@/components/ui/UiToggle.vue'
import { UiActionKind } from '@/utils/ui/actions'
import { UiButtonType, UiButtonVariant } from '@/utils/ui/button'
import { UiDialogSize } from '@/utils/ui/dialog'
import { UiInputType } from '@/utils/ui/input'
import { UiDirection, UiGap } from '@/utils/ui/layout'
import { UiLabelVariant, UiTextSize, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'

/** Translation function. */
const { t } = useI18n()

/** Props for ServerFormModal. */
const props = withDefaults(defineProps<{
  /** Server to edit, or null when creating a new one. */
  server: ServerDto | null
  /** True while the save request is in flight. */
  saving: boolean
  /** Sentence for the last refused save, null when none. */
  error?: string | null
  /** Per-field sentences of the last refused save, keyed by camelCase field name. */
  fieldErrors?: Record<string, string>
  /** The control panel modules a server can be given, from the API. */
  moduleOptions: ServerModuleOptionDto[]
}>(), {
  error: null,
  /**
   * Default for the field errors.
   *
   * @returns A new empty map, so instances never share one.
   */
  fieldErrors: () => ({}),
})

/** Events emitted by ServerFormModal. */
const emit = defineEmits<{
  /** Emitted when the user submits the form. */
  saved: [payload: ServerPayload]
  /** Emitted when the user closes/cancels the dialog. */
  close: []
}>()

/** Closed set of the dialog's tabs. */
const ServerFormTab = {
  /** Name, addresses, limits and flags. */
  General: 'general',
  /** The five nameserver rows. */
  Nameservers: 'nameservers',
  /** Module and credentials. */
  Details: 'details',
} as const

/** One of the dialog's tabs. */
type ServerFormTab = (typeof ServerFormTab)[keyof typeof ServerFormTab]

/** Keys of the nameserver hostname and IP fields of the form (`ns1Hostname` to `ns5Ip`). */
type NameserverKey = `ns${1 | 2 | 3 | 4 | 5}${'Hostname' | 'Ip'}`

/** The form as the inputs hold it: text fields are strings (empty = not set), the rest as in the payload. */
interface ServerFormState {
  /** Display name. */
  name: string
  /** Hostname or IP used for API access. */
  hostname: string
  /** Address the panel's API is dialled at instead of the hostname; blank keeps the hostname. */
  apiHost: string
  /** Primary public IP address. */
  ipAddress: string
  /** Additional assigned IPs, one per line. */
  assignedIpAddresses: string
  /** Monthly cost in USD. */
  monthlyCost: number
  /** Datacenter or NOC provider name. */
  datacenter: string
  /** Account capacity limit, null for unlimited. */
  maxAccounts: number | null
  /** Status page URL. */
  serverStatusAddress: string
  /** Address clients open the webmail at; blank offers no webmail link. */
  webmailAddress: string
  /** Whether this server is disabled. */
  isDisabled: boolean
  /** Whether this is the default server for the module. */
  isDefault: boolean
  /** Control panel module id. */
  module: string
  /** API username. */
  username: string
  /** API password (empty keeps the stored one when editing). */
  password: string
  /** API token (empty keeps the stored one when editing). */
  apiToken: string
  /** Access hash (empty keeps the stored one when editing). */
  accessHash: string
  /** Remove the stored API password on save. */
  clearPassword: boolean
  /** Remove the stored API token on save. */
  clearApiToken: boolean
  /** Remove the stored access hash on save. */
  clearAccessHash: boolean
  /** Whether SSL is used for API connections. */
  useSSL: boolean
  /** Whether the self signed certificate of the server's API is trusted. */
  acceptsSelfSignedCertificate: boolean
  /** Nameserver hostnames and IPs. */
  nameservers: Record<NameserverKey, string>
}

/**
 * Module options of the select: a plugin's module is named by the plugin, the host's own by its label. The module the edited
 * server is stored with stays offered when no installed plugin serves it any more, so the server can still be edited.
 */
const moduleSelectOptions = computed(() => {
  const options = props.moduleOptions.map(option => ({
    value: option.id,
    label: moduleOptionLabel(option),
  }))
  const stored = props.server?.module
  if (stored && !options.some(option => option.value.toLowerCase() === stored.toLowerCase())) {
    options.push({ value: stored, label: moduleLabel(stored) })
  }
  return options
})

/** Tabs of the dialog. */
const tabItems = computed<UiTabItem[]>(() => [
  { value: ServerFormTab.General, label: t('servers.serverForm.tabGeneral'), testid: 'server-form-tab-general' },
  { value: ServerFormTab.Nameservers, label: t('servers.serverForm.tabNameservers'), testid: 'server-form-tab-nameservers' },
  { value: ServerFormTab.Details, label: t('servers.serverForm.tabDetails'), testid: 'server-form-tab-details' },
])

/** The five nameserver rows: caption and the form keys of the row's two inputs. */
const nameserverRows = computed<{ index: number; label: string; hostKey: NameserverKey; ipKey: NameserverKey }[]>(() => [
  { index: 1, label: t('servers.serverForm.primary'), hostKey: 'ns1Hostname', ipKey: 'ns1Ip' },
  { index: 2, label: t('servers.serverForm.secondary'), hostKey: 'ns2Hostname', ipKey: 'ns2Ip' },
  { index: 3, label: t('servers.serverForm.third'), hostKey: 'ns3Hostname', ipKey: 'ns3Ip' },
  { index: 4, label: t('servers.serverForm.fourth'), hostKey: 'ns4Hostname', ipKey: 'ns4Ip' },
  { index: 5, label: t('servers.serverForm.fifth'), hostKey: 'ns5Hostname', ipKey: 'ns5Ip' },
])

/**
 * Builds the form for a new server, or for an existing one with its secrets blanked.
 *
 * @param s - The server being edited, or null when creating.
 * @param options - The module options the API declares; a new server starts on the first of them.
 * @returns The initial form state.
 */
const initialForm = (s: ServerDto | null, options: readonly ServerModuleOptionDto[]): ServerFormState => ({
  name: s?.name ?? '',
  hostname: s?.endpoint.hostname ?? '',
  apiHost: s?.endpoint.apiHost ?? '',
  ipAddress: s?.endpoint.ipAddress ?? '',
  assignedIpAddresses: s?.endpoint.assignedIpAddresses ?? '',
  monthlyCost: s?.hosting.monthlyCost ?? 0,
  datacenter: s?.hosting.datacenter ?? '',
  maxAccounts: s?.limits.maxAccounts ?? null,
  serverStatusAddress: s?.hosting.serverStatusAddress ?? '',
  webmailAddress: s?.hosting.webmailAddress ?? '',
  isDisabled: s?.limits.isDisabled ?? false,
  isDefault: s?.limits.isDefault ?? false,
  module: s?.module ?? options[0]?.id ?? '',
  username: s?.username ?? '',
  password: '',
  apiToken: '',
  accessHash: '',
  clearPassword: false,
  clearApiToken: false,
  clearAccessHash: false,
  useSSL: s?.endpoint.useSSL ?? true,
  acceptsSelfSignedCertificate: s?.endpoint.acceptsSelfSignedCertificate ?? false,
  nameservers: {
    ns1Hostname: s?.nameServers.ns1Hostname ?? '',
    ns1Ip: s?.nameServers.ns1Ip ?? '',
    ns2Hostname: s?.nameServers.ns2Hostname ?? '',
    ns2Ip: s?.nameServers.ns2Ip ?? '',
    ns3Hostname: s?.nameServers.ns3Hostname ?? '',
    ns3Ip: s?.nameServers.ns3Ip ?? '',
    ns4Hostname: s?.nameServers.ns4Hostname ?? '',
    ns4Ip: s?.nameServers.ns4Ip ?? '',
    ns5Hostname: s?.nameServers.ns5Hostname ?? '',
    ns5Ip: s?.nameServers.ns5Ip ?? '',
  },
})

/** The form the inputs are bound to. */
const form = reactive<ServerFormState>(initialForm(props.server, props.moduleOptions))

/** Values of the per-server fields of the module's plugin, by key; filled by ServerPluginSettingsFields. */
const pluginSettings = ref<Record<string, string>>({})

/** Keys of per-server plugin fields whose stored value is removed. */
const clearedPluginSettings = ref<string[]>([])

/** Active tab. */
const tab = ref<ServerFormTab>(ServerFormTab.General)

// Loads the edited server into the form, or resets it when creating.
watch(() => props.server, (s) => {
  Object.assign(form, initialForm(s, props.moduleOptions))
})

// A new server whose module options arrive after the form opened starts on the first declared module.
watch(() => props.moduleOptions, (options) => {
  const first = options[0]
  if (form.module === '' && first !== undefined) {
    form.module = first.id
  }
})

// A refused save may concern a field on a hidden tab; show the tab of the first refused field.
watch(() => props.fieldErrors, (errors) => {
  if (errors.name || errors['endpoint.hostname']) {
    tab.value = ServerFormTab.General
  } else if (errors.username) {
    tab.value = ServerFormTab.Details
  }
})

/**
 * Turns an empty text field into null, as the API expects for "not set".
 *
 * @param value - The text typed.
 * @returns The text, or null when it is empty.
 */
const orNull = (value: string): string | null => (value === '' ? null : value)

/** Builds and emits the save payload. */
const handleSubmit = (): void => {
  const ns = form.nameservers
  emit('saved', {
    name: form.name,
    endpoint: {
      hostname: form.hostname,
      apiHost: orNull(form.apiHost),
      ipAddress: orNull(form.ipAddress),
      assignedIpAddresses: orNull(form.assignedIpAddresses),
      useSSL: form.useSSL,
      acceptsSelfSignedCertificate: form.useSSL && form.acceptsSelfSignedCertificate,
    },
    module: form.module,
    username: form.username,
    credentials: {
      password: orNull(form.password),
      apiToken: orNull(form.apiToken),
      accessHash: orNull(form.accessHash),
    },
    clears: {
      password: form.clearPassword,
      apiToken: form.clearApiToken,
      accessHash: form.clearAccessHash,
    },
    limits: {
      maxAccounts: form.maxAccounts,
      isDefault: form.isDefault,
      isDisabled: form.isDisabled,
    },
    hosting: {
      datacenter: orNull(form.datacenter),
      serverStatusAddress: orNull(form.serverStatusAddress),
      webmailAddress: orNull(form.webmailAddress),
      monthlyCost: form.monthlyCost,
    },
    nameServers: {
      ns1Hostname: orNull(ns.ns1Hostname),
      ns1Ip: orNull(ns.ns1Ip),
      ns2Hostname: orNull(ns.ns2Hostname),
      ns2Ip: orNull(ns.ns2Ip),
      ns3Hostname: orNull(ns.ns3Hostname),
      ns3Ip: orNull(ns.ns3Ip),
      ns4Hostname: orNull(ns.ns4Hostname),
      ns4Ip: orNull(ns.ns4Ip),
      ns5Hostname: orNull(ns.ns5Hostname),
      ns5Ip: orNull(ns.ns5Ip),
    },
    pluginSettings: { ...pluginSettings.value },
    clearedPluginSettings: [...clearedPluginSettings.value],
  })
}
</script>

<template>
  <UiDialog
    :title="props.server ? t('servers.serverForm.editServer') : t('servers.serverForm.addNewServer')"
    :size="UiDialogSize.Lg"
    @close="emit('close')"
  >
    <UiStack :gap="UiGap.Md">
      <UiAlert v-if="props.error" :variant="UiTone.Danger" data-testid="server-form-error">{{ props.error }}</UiAlert>

      <UiTabs v-model="tab" :items="tabItems" />

      <UiForm stacked @submit.prevent="handleSubmit">
        <!-- General tab -->
        <template v-if="tab === ServerFormTab.General">
          <UiGrid :columns="2" :gap="UiGap.Sm" container>
            <UiField
              :label="t('shared.name')"
              :hint="t('servers.serverForm.aFriendlyLabelShownIn')"
              :error="props.fieldErrors.name"
              required
            >
              <template #default="{ id, invalid, describedby }">
                <UiInput
                  :id="id"
                  v-model="form.name"
                  :type="UiInputType.Text"
                  :invalid="invalid"
                  :aria-describedby="describedby"
                  :placeholder="t('servers.serverForm.myProductionServer')"
                  data-testid="server-form-name"
                />
              </template>
            </UiField>
            <UiField
              :label="t('servers.serverForm.hostname')"
              :hint="t('servers.serverForm.usedForApiConnectionsTo')"
              :error="props.fieldErrors['endpoint.hostname']"
              required
            >
              <template #default="{ id, invalid, describedby }">
                <UiInput
                  :id="id"
                  v-model="form.hostname"
                  :type="UiInputType.Text"
                  :invalid="invalid"
                  :aria-describedby="describedby"
                  :placeholder="t('servers.serverForm.hostnamePlaceholder')"
                  data-testid="server-form-hostname"
                />
              </template>
            </UiField>
          </UiGrid>

          <UiField
            :label="t('servers.serverForm.apiHost')"
            :hint="t('servers.serverForm.apiHostHint')"
            :error="props.fieldErrors['endpoint.apiHost']"
          >
            <template #default="{ id, invalid, describedby }">
              <UiInput
                :id="id"
                v-model="form.apiHost"
                type="text"
                :invalid="invalid"
                :aria-describedby="describedby"
                :placeholder="t('servers.serverForm.apiHostPlaceholder')"
                data-testid="server-form-api-host"
              />
            </template>
          </UiField>

          <UiGrid :columns="2" :gap="UiGap.Sm" container>
            <UiField :label="t('shared.ipAddress')" :error="props.fieldErrors['endpoint.ipAddress']">
              <template #default="{ id, invalid }">
                <UiInput
                  :id="id"
                  v-model="form.ipAddress"
                  :type="UiInputType.Text"
                  :invalid="invalid"
                  :placeholder="t('servers.serverForm.ipPlaceholder')"
                  data-testid="server-form-ip"
                />
              </template>
            </UiField>
            <UiField :label="t('servers.serverForm.monthlyCostUsd')" :error="props.fieldErrors['hosting.monthlyCost']">
              <UiNumberInput
                v-model="form.monthlyCost"
                :min="0"
                :step="0.01"
                :placeholder="t('servers.serverForm.costPlaceholder')"
                data-testid="server-form-cost"
              />
            </UiField>
          </UiGrid>

          <UiField
            :label="`${t('servers.serverForm.assignedIpAddresses')} ${t('servers.serverForm.onePerLine')}`"
            :error="props.fieldErrors['endpoint.assignedIpAddresses']"
          >
            <template #default="{ id, invalid }">
              <UiTextarea
                :id="id"
                v-model="form.assignedIpAddresses"
                rows="3"
                :invalid="invalid"
                :placeholder="t('servers.serverForm.assignedIpPlaceholder')"
                data-testid="server-form-assigned-ips"
              />
            </template>
          </UiField>

          <UiGrid :columns="2" :gap="UiGap.Sm" container>
            <UiField :label="t('servers.serverForm.datacenterNoc')" :error="props.fieldErrors['hosting.datacenter']">
              <template #default="{ id, invalid }">
                <UiInput
                  :id="id"
                  v-model="form.datacenter"
                  :type="UiInputType.Text"
                  :invalid="invalid"
                  :placeholder="t('servers.serverForm.providerPlaceholder')"
                  data-testid="server-form-datacenter"
                />
              </template>
            </UiField>
            <UiField :label="t('servers.serverForm.maxAccounts')" :error="props.fieldErrors['limits.maxAccounts']">
              <template #default="{ id, invalid }">
                <UiLimitField
                  :id="id"
                  v-model="form.maxAccounts"
                  :unlimited-value="null"
                  :min="1"
                  :invalid="invalid"
                  :placeholder="t('servers.serverForm.unlimited')"
                  data-testid="server-form-max-accounts"
                />
              </template>
            </UiField>
          </UiGrid>

          <UiField
            :label="t('servers.serverForm.serverStatusAddress')"
            :hint="t('servers.serverForm.fullPathToServerStatus')"
            :error="props.fieldErrors['hosting.serverStatusAddress']"
          >
            <template #default="{ id, invalid, describedby }">
              <UiInput
                :id="id"
                v-model="form.serverStatusAddress"
                :type="UiInputType.Text"
                :invalid="invalid"
                :aria-describedby="describedby"
                :placeholder="t('servers.serverForm.statusPlaceholder')"
                data-testid="server-form-status-address"
              />
            </template>
          </UiField>

          <UiField
            :label="t('servers.serverForm.webmailAddress')"
            :hint="t('servers.serverForm.webmailAddressHint')"
            :error="props.fieldErrors['hosting.webmailAddress']"
          >
            <template #default="{ id, invalid, describedby }">
              <UiInput
                :id="id"
                v-model="form.webmailAddress"
                :type="UiInputType.Text"
                :invalid="invalid"
                :aria-describedby="describedby"
                :placeholder="t('servers.serverForm.webmailPlaceholder')"
                data-testid="server-form-webmail-address"
              />
            </template>
          </UiField>

          <UiStack :direction="UiDirection.Row" :gap="UiGap.Lg" wrap>
            <UiLabel :variant="UiLabelVariant.Inline">
              <UiToggle v-model="form.isDefault" data-testid="server-form-default" />
              {{ t('servers.serverForm.defaultServer') }}
            </UiLabel>
            <UiLabel :variant="UiLabelVariant.Inline">
              <UiToggle v-model="form.isDisabled" data-testid="server-form-disabled" />
              {{ t('servers.serverForm.disableThisServer') }}
            </UiLabel>
          </UiStack>
        </template>

        <!-- Nameservers tab -->
        <template v-else-if="tab === ServerFormTab.Nameservers">
          <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('servers.serverForm.enterNameserversThatWillBe') }}</UiText>

          <UiGrid v-for="row in nameserverRows" :key="row.index" :columns="2" :gap="UiGap.Sm" container>
            <UiInput
              v-model="form.nameservers[row.hostKey]"
              :type="UiInputType.Text"
              :label="t('servers.serverForm.labelNameserver', { label: row.label })"
              :placeholder="t('servers.serverForm.nsHostPlaceholder', { n: row.index })"
              :data-testid="`server-form-ns${row.index}-host`"
            />
            <UiInput
              v-model="form.nameservers[row.ipKey]"
              :type="UiInputType.Text"
              :label="`${row.label} ${t('servers.serverForm.ip')}`"
              :placeholder="t('servers.serverForm.nsIpPlaceholder')"
              :data-testid="`server-form-ns${row.index}-ip`"
            />
          </UiGrid>
        </template>

        <!-- Server details tab -->
        <template v-else>
          <UiField :label="t('servers.serverForm.module')" :error="props.fieldErrors.module">
            <UiSelect
              v-model="form.module"
              :options="moduleSelectOptions"
              :placeholder="t('servers.serverForm.module')"
              data-testid="server-form-module"
            />
          </UiField>

          <UiField :label="t('shared.username')" :error="props.fieldErrors.username" required>
            <template #default="{ id, invalid, describedby }">
              <UiInput
                :id="id"
                v-model="form.username"
                :type="UiInputType.Text"
                :invalid="invalid"
                :aria-describedby="describedby"
                :placeholder="t('servers.serverForm.usernamePlaceholder')"
                data-testid="server-form-username"
              />
            </template>
          </UiField>

          <UiGrid :columns="2" :gap="UiGap.Sm" container>
            <UiField
              :label="t('servers.serverForm.passwordValue', { value: props.server ? t('servers.serverForm.blankKeep') : '' })"
              :error="props.fieldErrors['credentials.password']"
            >
              <template #default="{ id, invalid }">
                <UiSecretField
                  :id="id"
                  v-model="form.password"
                  :has-value="props.server?.credentials.hasPassword === true"
                  :cleared="form.clearPassword"
                  :invalid="invalid"
                  :placeholder="t('servers.serverForm.secretPlaceholder')"
                  testid="server-form-password"
                  @clear="form.clearPassword = true"
                  @cancel-clear="form.clearPassword = false"
                />
              </template>
            </UiField>
            <UiField
              :label="t('servers.serverForm.apiTokenValue', { value: props.server ? t('servers.serverForm.blankKeep') : '' })"
              :error="props.fieldErrors['credentials.apiToken']"
            >
              <template #default="{ id, invalid }">
                <UiSecretField
                  :id="id"
                  v-model="form.apiToken"
                  :has-value="props.server?.credentials.hasApiToken === true"
                  :cleared="form.clearApiToken"
                  :invalid="invalid"
                  :placeholder="t('servers.serverForm.secretPlaceholder')"
                  testid="server-form-api-token"
                  @clear="form.clearApiToken = true"
                  @cancel-clear="form.clearApiToken = false"
                />
              </template>
            </UiField>
          </UiGrid>

          <UiField
            :label="t('servers.serverForm.accessHashValue', { value: props.server ? t('servers.serverForm.blankKeep') : '' })"
            :hint="t('servers.serverForm.accessHashHint')"
            :error="props.fieldErrors['credentials.accessHash']"
          >
            <template #default="{ id, invalid, describedby }">
              <UiSecretField
                :id="id"
                v-model="form.accessHash"
                multiline
                :has-value="props.server?.credentials.hasAccessHash === true"
                :cleared="form.clearAccessHash"
                :invalid="invalid"
                :describedby="describedby"
                :placeholder="t('servers.serverForm.accessHashPlaceholder')"
                testid="server-form-access-hash"
                @clear="form.clearAccessHash = true"
                @cancel-clear="form.clearAccessHash = false"
              />
            </template>
          </UiField>

          <UiLabel :variant="UiLabelVariant.Inline">
            <UiToggle v-model="form.useSSL" data-testid="server-form-ssl" />
            {{ t('servers.serverForm.useSslForConnections') }}
          </UiLabel>

          <UiLabel :variant="UiLabelVariant.Inline">
            <UiToggle
              v-model="form.acceptsSelfSignedCertificate"
              :disabled="!form.useSSL"
              data-testid="server-form-self-signed"
            />
            {{ t('servers.serverForm.acceptSelfSignedCertificate') }}
          </UiLabel>

          <ServerPluginSettingsFields
            v-model:values="pluginSettings"
            v-model:clears="clearedPluginSettings"
            :module="form.module"
            :server-id="props.server?.id ?? null"
            :field-errors="props.fieldErrors"
          />
        </template>
      </UiForm>
    </UiStack>

    <template #footer>
      <UiButton :action="UiActionKind.Cancel" :type="UiButtonType.Button" :variant="UiButtonVariant.Secondary" data-testid="server-form-cancel" @click="emit('close')">
        {{ t('shared.cancel') }}
      </UiButton>
      <UiButton :action="UiActionKind.Save"
        :type="UiButtonType.Button"
        :variant="UiButtonVariant.Primary"
        :loading="props.saving"
        data-testid="server-form-save"
        @click="handleSubmit"
      >
        {{ props.server ? t('shared.save') : t('servers.servers.createServer') }}
      </UiButton>
    </template>
  </UiDialog>
</template>
